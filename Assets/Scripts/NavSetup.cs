using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Builds the navigation layer from code: the road graph from the OSM streets the city
// is made of, the baked map mesh, the map camera, the route line, the target marker
// and the whole map/minimap UI. The ChatGPT navigation scripts expect a scene wired in
// the editor; this project builds its scene from code, so this file does the wiring.
public class NavSetup : MonoBehaviour
{
    public static NavSetup Inst;

    public RoadNetwork network;
    public MapMeshBaker baker;
    public RoadPathfinder pathfinder;
    public MapCameraRig rig;
    public RouteGuidance route;
    public TargetMarker marker;
    public MinimapController minimap;
    public FullMapController fullMap;
    public Transform navTarget;
    public RenderTexture mapTexture;

    CarController car;
    MissionRunner missions;
    Transform targetOwner;

    public static NavSetup Build(Transform world, CarController c, MissionRunner m)
    {
        var go = new GameObject("NavSystem");
        go.transform.SetParent(world, false);
        var nav = go.AddComponent<NavSetup>();
        nav.car = c;
        nav.missions = m;
        nav.Construct();
        return nav;
    }

    void Construct()
    {
        var layer = LayerMask.NameToLayer("MapRoads");
        if (layer < 0) layer = 8;

        // ---- the road graph, from the same OSM polylines the city is built from ----
        var roadRoot = new GameObject("RoadSystem");
        roadRoot.transform.SetParent(transform, false);
        roadRoot.SetActive(false);                 // so Awake does not run before the data is in

        network = roadRoot.AddComponent<RoadNetwork>();
        var polylines = new List<RoadPolyline>();
        OSMBuilder.BuildRoadPolylines(polylines);
        network.roads = polylines.ToArray();
        network.buildOnAwake = true;

        // ---- the mesh the map camera draws ----
        var meshGo = new GameObject("RoadMesh");
        meshGo.transform.SetParent(roadRoot.transform, false);
        meshGo.layer = layer;
        meshGo.AddComponent<MeshFilter>();
        var mr = meshGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Unlit(new Color(0.62f, 0.60f, 0.55f), false);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        baker = meshGo.AddComponent<MapMeshBaker>();
        baker.network = network;

        pathfinder = roadRoot.AddComponent<RoadPathfinder>();
        pathfinder.network = network;
        // keep the corners: a 3 m simplification flattens the turn at a junction into
        // one straight run, and then the turn arrow has no corner to point at
        pathfinder.simplificationTolerance = 1f;

        // ---- the map camera, rendering the road mesh into one shared texture ----
        mapTexture = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
        mapTexture.name = "RT_Map";
        mapTexture.filterMode = FilterMode.Bilinear;
        mapTexture.wrapMode = TextureWrapMode.Clamp;
        mapTexture.Create();

        var camGo = new GameObject("MapCamera");
        camGo.transform.SetParent(roadRoot.transform, false);
        var mapCam = camGo.AddComponent<Camera>();
        mapCam.orthographic = true;
        mapCam.clearFlags = CameraClearFlags.SolidColor;
        mapCam.backgroundColor = new Color(0.10f, 0.10f, 0.11f, 1f);
        int mapMask = LayerMask.GetMask("MapRoads");
        if (mapMask == 0)
        {
            // the layer is missing from TagManager: fall back to the layer the road mesh
            // is actually on, so the map is never a blank square
            mapMask = 1 << layer;
            Debug.LogWarning("NAV MapRoads layer missing from TagManager, using layer " + layer);
        }
        mapCam.cullingMask = mapMask;
        mapCam.depth = -50f;
        mapCam.allowHDR = false;
        mapCam.allowMSAA = false;
        rig = roadRoot.AddComponent<MapCameraRig>();
        rig.mapCamera = mapCam;
        rig.player = car.transform;
        rig.mapTexture = mapTexture;

        // ---- the moving navigation target: one object the whole system points at ----
        var targetGo = new GameObject("NavigationTarget");
        targetGo.tag = "NavigationTarget";
        targetGo.transform.SetParent(transform, false);
        navTarget = targetGo.transform;
        marker = targetGo.AddComponent<TargetMarker>();
        marker.player = car.transform;
        marker.target = navTarget;
        marker.mainCamera = Camera.main;
        marker.lightColumn = Column(targetGo.transform, new Color(1f, 0.85f, 0.2f));
        marker.groundRing = Ring(targetGo.transform, new Color(1f, 0.9f, 0.35f));

        // ---- the route line and the turn arrow ----
        var routeGo = new GameObject("RouteSystem");
        routeGo.transform.SetParent(roadRoot.transform, false);
        var line = routeGo.AddComponent<LineRenderer>();
        // a calm translucent blue, the way a sat-nav ribbon looks in GTA: it shows
        // the road without glowing over the scene
        line.sharedMaterial = Unlit(new Color(0.16f, 0.34f, 0.78f, 0.55f), true);
        line.useWorldSpace = true;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        route = routeGo.AddComponent<RouteGuidance>();
        route.pathfinder = pathfinder;
        route.player = car.transform;
        route.target = navTarget;
        // No turn arrow. Measured: the route's first node is the junction the car stands
        // on, so the corner is nought to six metres away, inside the arrow's own minimum
        // distance, and the arrow either sat inside the car or flickered on and off. The
        // route line and the minimap already show the way; a stray marker is worse than
        // none. The arrow code stays in RouteGuidance for the day the route is anchored
        // to the car's own road segment.
        route.turnArrow = null;
        // a bright thin line riding on top of the ribbon: the ribbon shows the road to
        // take, the thin line shows which way along it
        var underGo = new GameObject("RouteEdge");
        underGo.transform.SetParent(routeGo.transform, false);
        var edge = underGo.AddComponent<LineRenderer>();
        edge.sharedMaterial = Unlit(new Color(0.42f, 0.62f, 0.95f, 0.85f), false);
        edge.useWorldSpace = true;
        edge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        edge.receiveShadows = false;
        var under = underGo.AddComponent<RouteUnderlay>();
        under.source = line;
        under.line = edge;

        network.buildOnAwake = false;              // built below, once, in order
        roadRoot.SetActive(true);                  // Awake runs now, with every field set
        // built in order and by hand: the pathfinder needs the graph, the map needs the
        // mesh, and the route needs both
        network.BuildGraph();
        baker.BuildMesh();
        route.RecalculateRoute();
        Debug.Log("NAV graph nodes=" + network.NodeCount + " roads=" + (network.roads != null ? network.roads.Length : 0)
                  + " mapLayer=" + LayerMask.GetMask("MapRoads"));

        BuildUI();
    }

    // ---- world marker pieces ---------------------------------------------
    Transform Column(Transform parent, Color c)
    {
        var go = new GameObject("LightColumn");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 12f, 0f);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = CylinderMesh(0.45f, 24f, 10);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Unlit(c, true);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    Transform Ring(Transform parent, Color c)
    {
        var go = new GameObject("GroundRing");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = CylinderMesh(4.2f, 0.12f, 24);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Unlit(c, true);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    void Arrow(Transform parent, Color c)
    {
        var go = new GameObject("Mesh");
        go.transform.SetParent(parent, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = ConeMesh(1.4f, 3.2f, 12);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Unlit(c, true);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---- simple meshes so nothing depends on the built-in primitives (not readable
    // in a build) -----------------------------------------------------------
    static Mesh CylinderMesh(float radius, float height, int segments)
    {
        var m = new Mesh();
        var v = new List<Vector3>();
        var t = new List<int>();
        float h = height * 0.5f;
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            float x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
            v.Add(new Vector3(x, -h, z));
            v.Add(new Vector3(x, h, z));
        }
        for (int i = 0; i < segments; i++)
        {
            int b = i * 2;
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
            t.Add(b + 2); t.Add(b + 1); t.Add(b + 3);
        }
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh ConeMesh(float radius, float height, int segments)
    {
        // tip along +Z, not +Y: RouteGuidance aims the arrow with LookRotation(outgoing),
        // so a cone standing up would read as a spike instead of a turn arrow
        var m = new Mesh();
        var v = new List<Vector3>();
        var t = new List<int>();
        v.Add(new Vector3(0f, 0f, height));            // tip
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            v.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
        for (int i = 0; i < segments; i++)
        {
            t.Add(0); t.Add(i + 1); t.Add(i + 2);
        }
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // A tinted, self-lit material built from one the game already ships. Shader.Find
    // fails in a build when the shader is not referenced by any material (Unity strips
    // it), and new Material(null) throws: the whole navigation layer died on that once.
    static Material Unlit(Color c, bool transparent)
    {
        var m = new Material(MatLib.White);
        m.color = c;
        m.SetFloat("_Glossiness", 0f);
        m.SetFloat("_Metallic", 0f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * 0.6f);
        m.SetInt("_Cull", 0);            // visible from both sides: the turn arrow is a
                                         // cone seen from any angle, and a single-sided
                                         // mesh disappears when the camera is behind it
        if (transparent)
        {
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000;
        }
        return m;
    }

    // ---- UI ---------------------------------------------------------------
    RectTransform canvasRect;
    Font font;
    Texture2D circleSprite;
    Sprite dot, disc;

    void BuildUI()
    {
        font = FontLibrary.Arabic;

        // the scene itself now lives on a canvas image instead of an OnGUI blit, so the
        // navigation canvas can draw above it
        var sceneGo = new GameObject("SceneCanvas");
        sceneGo.transform.SetParent(transform, false);
        var sceneCanvas = sceneGo.AddComponent<Canvas>();
        sceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        sceneCanvas.sortingOrder = -100;
        var sceneImg = new GameObject("SceneImage").AddComponent<RawImage>();
        sceneImg.transform.SetParent(sceneGo.transform, false);
        Stretch(sceneImg.rectTransform);
        sceneImg.raycastTarget = false;
        var mirror = sceneImg.gameObject.AddComponent<SceneMirror>();
        mirror.image = sceneImg;

        var canvasGo = new GameObject("NavCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasRect = canvasGo.GetComponent<RectTransform>();

        // a Canvas built from code has no EventSystem, and without one no touch ever
        // reaches a button: the map would open for nobody
        if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var esGo = new GameObject("EventSystem");
            esGo.transform.SetParent(transform, false);
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        disc = DiscSprite(128, out circleSprite);
        dot = DiscSprite(32, out _);

        // ---- minimap, bottom left ----
        // above the touch strip: the bottom quarter of the screen is the steering pad,
        // and a map laid over it would swallow the presses
        var miniPanel = Panel(canvasRect, "MinimapPanel", new Vector2(0f, 0f), new Vector2(28f, 470f), new Vector2(300f, 300f));
        var maskImg = miniPanel.gameObject.AddComponent<Image>();
        maskImg.sprite = disc;
        // the mask graphic used to be a black disc drawn over the scene; with the map
        // texture inside it, that disc showed as a dark patch at the edge of the frame
        maskImg.color = new Color(0f, 0f, 0f, 0f);
        maskImg.raycastTarget = false;                 // let the steering presses through
        var mask = miniPanel.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var mapImgGo = new GameObject("MapImage").AddComponent<RawImage>();
        mapImgGo.transform.SetParent(miniPanel, false);
        Stretch(mapImgGo.rectTransform);
        mapImgGo.raycastTarget = false;

        var playerIcon = Icon(miniPanel, "PlayerArrow", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f), new Color(1f, 0.95f, 0.5f));
        var targetIcon = Icon(miniPanel, "TargetIcon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), new Color(1f, 0.75f, 0.15f));

        var zoomIn = MakeButton(canvasRect, "ZoomIn", new Vector2(0f, 0f), new Vector2(340f, 470f), new Vector2(80f, 80f), "+");
        var zoomOut = MakeButton(canvasRect, "ZoomOut", new Vector2(0f, 0f), new Vector2(340f, 560f), new Vector2(80f, 80f), "-");

        // ---- distance text and the off-screen arrow ----
        var distText = MakeText(canvasRect, "DistanceText", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(420f, 60f), 34, TextAnchor.MiddleCenter);
        var offArrow = Icon(canvasRect, "OffscreenArrow", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f), new Color(1f, 0.8f, 0.2f));
        offArrow.gameObject.SetActive(false);

        var openBtn = MakeButton(canvasRect, "OpenMapButton", new Vector2(1f, 1f), new Vector2(-60f, -60f), new Vector2(240f, 84f), "الخريطة");

        // ---- the full map panel ----
        var fullPanel = Panel(canvasRect, "FullMapPanel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 900f), true);
        var fullBg = fullPanel.gameObject.AddComponent<Image>();
        fullBg.color = new Color(0.03f, 0.03f, 0.04f, 0.96f);
        var fullImgGo = new GameObject("FullMapImage").AddComponent<RawImage>();
        fullImgGo.transform.SetParent(fullPanel, false);
        fullImgGo.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        fullImgGo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        fullImgGo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        fullImgGo.rectTransform.sizeDelta = new Vector2(760f, 760f);
        fullImgGo.rectTransform.anchoredPosition = Vector2.zero;
        fullImgGo.raycastTarget = false;
        var fullPlayer = Icon(fullPanel, "PlayerIcon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f), new Color(1f, 0.95f, 0.5f));
        var fullTarget = Icon(fullPanel, "TargetIcon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f), new Color(1f, 0.75f, 0.15f));
        var fIn = MakeButton(fullPanel, "ZoomIn", new Vector2(1f, 0f), new Vector2(-40f, 150f), new Vector2(90f, 90f), "+");
        var fOut = MakeButton(fullPanel, "ZoomOut", new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(90f, 90f), "-");
        var fCenter = MakeButton(fullPanel, "Center", new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(200f, 90f), "أنا");
        var fClose = MakeButton(fullPanel, "Close", new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(240f, 90f), "رجوع");

        // ---- controllers ----
        minimap = gameObject.AddComponent<MinimapController>();
        minimap.mapRig = rig;
        minimap.player = car.transform;
        minimap.target = navTarget;
        minimap.mapImage = mapImgGo;
        minimap.mapArea = miniPanel;
        minimap.playerIcon = playerIcon.rectTransform;
        minimap.targetIcon = targetIcon.rectTransform;

        marker.distanceText = distText;
        marker.offscreenArrow = offArrow.rectTransform;
        marker.screenArea = canvasRect;

        fullMap = gameObject.AddComponent<FullMapController>();
        fullMap.mapRig = rig;
        fullMap.player = car.transform;
        fullMap.target = navTarget;
        fullMap.fullMapPanel = fullPanel.gameObject;
        fullMap.fullMapImage = fullImgGo;
        fullMap.mapArea = fullImgGo.rectTransform;
        fullMap.playerIcon = fullPlayer.rectTransform;
        fullMap.targetIcon = fullTarget.rectTransform;
        fullMap.closeButton = fClose;

        zoomIn.onClick.AddListener(delegate { minimap.ZoomIn(); });
        zoomOut.onClick.AddListener(delegate { minimap.ZoomOut(); });
        openBtn.onClick.AddListener(delegate { fullMap.Open(); });
        fIn.onClick.AddListener(delegate { fullMap.ZoomIn(); });
        fOut.onClick.AddListener(delegate { fullMap.ZoomOut(); });
        fCenter.onClick.AddListener(delegate { fullMap.CenterOnPlayer(); });
        fClose.onClick.AddListener(delegate { fullMap.Close(); });

        fullPanel.gameObject.SetActive(false);

        // the moving target is what the whole system points at
        gameObject.AddComponent<NavBinder>().Init(this, car, missions);

    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    RectTransform Panel(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool centered = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = centered ? new Vector2(0.5f, 0.5f) : anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Image Icon(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = dot;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Button MakeButton(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, string label)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.55f);
        var b = go.AddComponent<Button>();
        var t = MakeText(rt, "Label", new Vector2(0.5f, 0.5f), Vector2.zero, size, 32, TextAnchor.MiddleCenter);
        t.text = label;
        t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.rectTransform.anchoredPosition = Vector2.zero;
        return b;
    }

    Text MakeText(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        if (font != null) t.font = font;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static Sprite DiscSprite(int n, out Texture2D tex)
    {
        tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - r + 0.5f, dy = y - r + 0.5f;
                bool inside = dx * dx + dy * dy <= (r - 1f) * (r - 1f);
                px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        tex.SetPixels32(px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
    }
}
