using System.Collections.Generic;
using UnityEngine;

// A single review street: one avenue lined with the Kenney city kit buildings,
// pavements and kerbs from the road kit, a car and a GTA-style camera.
// This is a look test, not the game: nothing here touches the mission or physics code.
public static class HeroScene
{
    static readonly string[] Commercial = {
        "City/building-a", "City/building-b", "City/building-c", "City/building-d",
        "City/building-e", "City/building-f", "City/building-g", "City/building-h",
        "City/building-i", "City/building-j", "City/building-k", "City/building-l",
        "City/building-m", "City/building-n",
    };
    static readonly string[] Suburban = {
        "City/building-type-a", "City/building-type-b", "City/building-type-c",
        "City/building-type-d", "City/building-type-e", "City/building-type-f",
        "City/building-type-g", "City/building-type-h",
    };

    static Texture2D colormap;
    static RuntimeAnimatorController pedestrianController;
    static bool pedestrianControllerTried;

    static RuntimeAnimatorController PedestrianController()
    {
        if (!pedestrianControllerTried)
        {
            pedestrianControllerTried = true;
            pedestrianController = Resources.Load<RuntimeAnimatorController>("HeroPedestrian");
            if (pedestrianController == null) Debug.LogWarning("Hero: HeroPedestrian.controller missing");
        }
        return pedestrianController;
    }
    static Material kitMaterial;
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

    static Texture2D Colormap()
    {
        if (colormap == null)
        {
            colormap = Resources.Load<Texture2D>("City/colormap");
            if (colormap != null)
            {
                colormap.filterMode = FilterMode.Point;
                colormap.wrapMode = TextureWrapMode.Clamp;
            }
        }
        return colormap;
    }

    static Material KitMaterial()
    {
        if (kitMaterial == null)
        {
            var sh = Shader.Find("Standard");
            kitMaterial = new Material(sh);
            kitMaterial.name = "KenneyCity";
            var tex = Colormap();
            if (tex != null) kitMaterial.mainTexture = tex;
            kitMaterial.color = new Color(1.00f, 0.95f, 0.86f);   // warm the kit whites towards Khartoum sand
            kitMaterial.SetFloat("_Glossiness", 0.08f);
            kitMaterial.SetFloat("_Metallic", 0f);
        }
        return kitMaterial;
    }

    static GameObject Model(string name)
    {
        GameObject go;
        if (cache.TryGetValue(name, out go) && go != null) return go;
        go = Resources.Load<GameObject>(name);
        if (go == null) return null;
        cache[name] = go;
        return go;
    }

    // instantiate, drop it on the ground, scale so it is `targetHeight` tall
    static GameObject Place(string name, Vector3 pos, float yaw, float targetHeight, Transform parent)
    {
        var src = Model(name);
        if (src == null) return null;
        var go = Object.Instantiate(src, pos, Quaternion.Euler(0f, yaw, 0f), parent);
        go.name = name;
        var rs = go.GetComponentsInChildren<Renderer>();
        var mat = KitMaterial();
        foreach (var r in rs)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
        var b = Bounds(go);
        if (targetHeight > 0f && b.size.y > 0.001f)
        {
            float k = targetHeight / b.size.y;
            go.transform.localScale = new Vector3(k, k, k);
            b = Bounds(go);
        }
        // sit the lowest point on the ground plane
        go.transform.position += new Vector3(0f, -b.min.y, 0f);
        return go;
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    public static void Build(Transform parent)
    {
        var road = new GameObject("Road").transform;
        road.SetParent(parent, false);

        // carriageway: a plain asphalt surface with painted lines. The kit's road tiles
        // are 1 m squares with markings baked in, and stretching them to a lane width
        // turned the markings into giant stripes, so the surface is built directly.
        const float roadW = 14f, len = 240f;
        var asphalt = GameObject.CreatePrimitive(PrimitiveType.Plane);
        asphalt.name = "asphalt";
        asphalt.transform.SetParent(road, false);
        asphalt.transform.localScale = new Vector3(roadW / 10f, 1f, len / 10f);
        asphalt.transform.position = new Vector3(0f, 0.01f, 0f);
        var asphaltMat = new Material(MatLib.Asphalt);
        var asphaltTex = Resources.Load<Texture2D>("Textures/asphalt");
        if (asphaltTex == null) asphaltTex = ProcTex.Asphalt(128, 7);
        if (asphaltTex != null) { asphaltTex.wrapMode = TextureWrapMode.Repeat; asphaltMat.mainTexture = asphaltTex; asphaltMat.mainTextureScale = new Vector2(3f, 110f); }
        asphalt.GetComponent<Renderer>().sharedMaterial = asphaltMat;

        var paint = new GameObject("lines").transform;
        paint.SetParent(road, false);
        var lineMat = MatLib.White;
        for (float z = -len * 0.5f + 3f; z < len * 0.5f - 3f; z += 7f)
        {
            var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dash.name = "dash";
            dash.transform.SetParent(paint, false);
            dash.transform.localScale = new Vector3(0.18f, 0.02f, 3.2f);
            dash.transform.position = new Vector3(0f, 0.03f, z);
            dash.GetComponent<Renderer>().sharedMaterial = lineMat;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.name = "edge-line";
            edge.transform.SetParent(paint, false);
            edge.transform.localScale = new Vector3(0.15f, 0.02f, len);
            edge.transform.position = new Vector3(side * (roadW * 0.5f - 0.5f), 0.03f, 0f);
            edge.GetComponent<Renderer>().sharedMaterial = lineMat;
        }

        // pavements with a kerb: two slabs, 4 m wide, raised 15 cm, along both sides
        var pave = new GameObject("Pavements").transform;
        pave.SetParent(parent, false);
        for (int side = -1; side <= 1; side += 2)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = side < 0 ? "pavement-left" : "pavement-right";
            slab.transform.SetParent(pave, false);
            slab.transform.localScale = new Vector3(4f, 0.15f, len);
            slab.transform.position = new Vector3(side * (roadW * 0.5f + 2f), 0.075f, 0f);
            var mr = slab.GetComponent<Renderer>();
            mr.sharedMaterial = MatLib.Concrete;
            var kerb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kerb.name = "kerb";
            kerb.transform.SetParent(pave, false);
            kerb.transform.localScale = new Vector3(0.28f, 0.2f, len);
            kerb.transform.position = new Vector3(side * (roadW * 0.5f + 0.14f), 0.1f, 0f);
            kerb.GetComponent<Renderer>().sharedMaterial = MatLib.White;
        }

        // a few street props, so the street is not a diorama of buildings only
        var props = new GameObject("Props").transform;
        props.SetParent(parent, false);
        var propsParent = props;

        // buildings on both sides, standing on the pavement edge
        var city = new GameObject("Buildings").transform;
        city.SetParent(parent, false);
        float zpos = -len * 0.5f + 6f;
        int idx = 0;
        while (zpos < len * 0.5f - 6f)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                bool commercial = (idx % 3) != 1;
                var pool = commercial ? Commercial : Suburban;
                string name = pool[(idx * 7 + (side > 0 ? 3 : 0)) % pool.Length];
                float h = commercial ? Random.Range(9f, 26f) : Random.Range(6f, 11f);
                float x = side * (roadW * 0.5f + 4f + Random.Range(5f, 9f));
                float yaw = side < 0 ? 90f : -90f;
                var bgo = Place(name, new Vector3(x, 0f, zpos + Random.Range(-2f, 2f)), yaw, h, city);
                if (bgo != null) ShopSign(bgo, side, x, zpos, propsParent);
            }
            zpos += Random.Range(13f, 19f);
        }

        for (int i = 0; i < 10; i++)
        {
            float z = -len * 0.5f + 12f + i * 22f;
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * (roadW * 0.5f + 3.2f);
            string prop = (i % 3 == 0) ? "City/electricity-pole"
                        : (i % 3 == 1) ? "City/light-square" : "City/road-sign-street";
            Place(prop, new Vector3(x, 0.15f, z), side < 0 ? 90f : -90f, i % 3 == 2 ? 3.2f : 0f, props);
        }
        Place("City/dumpster", new Vector3(-(roadW * 0.5f + 5.5f), 0.15f, 8f), 0f, 1.4f, props);
        Place("City/construction-cone", new Vector3(4.2f, 0f, 14f), 0f, 0.9f, props);

        // the player car: the modelled GTO the game already uses (CC-BY 3.0, brightretro),
        // not the toy hatchback from the car kit
        if (RealCar.Available)
        {
            Transform[] steer, spin;
            var car = RealCar.Spawn(parent, 4.55f, true, out steer, out spin);
            if (car != null)
            {
                car.name = "hero-car";
                car.transform.position = new Vector3(-3.2f, 0f, -12f);
                car.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }
        }

        // parked cars along both kerbs, from the kit the game already ships
        var parked = new GameObject("Parked").transform;
        parked.SetParent(parent, false);
        string[] parkModels = { "Models/sedan", "Models/van", "Models/taxi", "Models/suv", "Models/truck" };
        int pc = 0;
        for (float z = -len * 0.5f + 14f; z < len * 0.5f - 14f; z += 26f)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                if (((pc + (side > 0 ? 1 : 0)) % 3) == 0) continue;
                var pm = parkModels[(pc * 3 + (side > 0 ? 1 : 0)) % parkModels.Length];
                var pgo = Model(pm);
                if (pgo == null) continue;
                var car = Object.Instantiate(pgo, new Vector3(side * (roadW * 0.5f - 1.5f), 0f, z + Random.Range(-4f, 4f)),
                                             Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f), parked);
                car.name = "parked";
                var rs = car.GetComponentsInChildren<Renderer>();
                foreach (var r in rs)
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = CarModels.Lit;
                    r.sharedMaterials = mats;
                }
                var b = Bounds(car);
                float k2 = 4.6f / Mathf.Max(0.01f, b.size.z);
                car.transform.localScale = new Vector3(k2, k2, k2);
                b = Bounds(car);
                car.transform.position += new Vector3(0f, -b.min.y, 0f);
                pc++;
            }
        }

        // people on the pavements: one properly modelled low-poly character (Kenney
        // Animated Characters, CC0), repeated with robe colour and pose variation
        var people = new GameObject("People").transform;
        people.SetParent(parent, false);
        Color[] robes = { new Color(0.95f, 0.95f, 0.92f), new Color(0.22f, 0.30f, 0.52f),
                          new Color(0.58f, 0.55f, 0.46f), new Color(0.80f, 0.76f, 0.64f),
                          new Color(0.42f, 0.24f, 0.20f) };
        var personSrc = Model("City/characterMedium");
        if (personSrc != null)
        {
            for (int i = 0; i < 16; i++)
            {
                int side = (i % 2 == 0) ? -1 : 1;
                float x = side * (roadW * 0.5f + Random.Range(1.6f, 3.2f));
                float z = Random.Range(-len * 0.44f, len * 0.44f);
                var per = Object.Instantiate(personSrc, new Vector3(x, 0.15f, z),
                                             Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), people);
                per.name = "person";
                var tint = new Material(Shader.Find("Standard"));
                tint.color = robes[i % robes.Length];
                tint.SetFloat("_Glossiness", 0.06f);
                foreach (var r in per.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = tint;
                    r.sharedMaterials = mats;
                }
                var pb = Bounds(per);
                if (pb.size.y > 0.01f)
                {
                    float k = 1.75f / pb.size.y;
                    per.transform.localScale = new Vector3(k, k, k);
                    pb = Bounds(per);
                    per.transform.position += new Vector3(0f, 0.15f - pb.min.y, 0f);
                }

                // Mecanim, root motion off: the walk cycle plays where the figure stands,
                // and the script does the travelling along the pavement.
                var ctrl = PedestrianController();
                if (ctrl != null)
                {
                    var an = per.AddComponent<Animator>();
                    an.runtimeAnimatorController = ctrl;
                    an.applyRootMotion = false;
                    an.speed = 0.9f + 0.2f * (i % 3);
                    an.Play(0, 0, Random.value);
                }
                if ((i % 2) == 0)
                {
                    var ped = per.AddComponent<Pedestrian>();
                    ped.speed = (i % 4 == 0) ? -1.15f : 1.15f;
                    ped.from = -len * 0.42f;
                    ped.to = len * 0.42f;
                }
            }
        }

        // one car actually driving up the street
        var mover = Model("Models/sedan");
        if (mover != null)
        {
            var mv = Object.Instantiate(mover, new Vector3(3.2f, 0f, -40f), Quaternion.Euler(0f, 0f, 0f), parent);
            mv.name = "moving-car";
            var mrs = mv.GetComponentsInChildren<Renderer>();
            foreach (var r in mrs)
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) mats[k] = CarModels.Lit;
                r.sharedMaterials = mats;
            }
            var mb = Bounds(mv);
            float mk = 4.6f / Mathf.Max(0.01f, mb.size.z);
            mv.transform.localScale = new Vector3(mk, mk, mk);
            mb = Bounds(mv);
            mv.transform.position += new Vector3(0f, -mb.min.y, 0f);
            mv.AddComponent<MovingCar>().speed = 8f;
        }

        // sky, sun and fog: late afternoon over Khartoum
        var sky = MatLib.Skybox;
        if (sky != null)
        {
            sky.SetTexture("_MainTex", ProcTex.Sky(512, 256));
            RenderSettings.skybox = sky;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.006f;
        RenderSettings.fogColor = new Color(0.86f, 0.78f, 0.64f);
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.88f, 0.72f);
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.45f;
        sunGo.transform.rotation = Quaternion.Euler(46f, 155f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
        RenderSettings.ambientEquatorColor = new Color(0.60f, 0.55f, 0.46f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.29f, 0.22f);
        DynamicGI.UpdateEnvironment();

        // GTA-style camera: behind, above, looking down the street
        var cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
        }
        cam.transform.position = new Vector3(-3.2f, 8.6f, -26f);
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(0.8f, 1.8f, 22f) - cam.transform.position);
        cam.fieldOfView = 58f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.Skybox;
    }

    // a shopfront on the building's road-facing wall: a shuttered bay, a door, and an
    // Arabic sign board above it, sized to be read from the street
    static void ShopSign(GameObject building, int side, float x, float z, Transform parent)
    {
        string[] names = { "\u0641\u0648\u0644 \u0627\u0644\u0628\u0631\u0643\u0629", "\u062f\u0643\u0627\u0646 \u0627\u0644\u0623\u0633\u0631\u0629",
                           "\u0635\u064a\u062f\u0644\u064a\u0629 \u0627\u0644\u0646\u064a\u0644", "\u0643\u0627\u0641\u062a\u064a\u0631\u064a\u0627 \u0627\u0644\u0645\u0642\u0631\u0646",
                           "\u0628\u0642\u0627\u0644\u0629 \u0648\u062f \u0646\u0648\u0628\u0627\u0648\u064a", "\u0645\u062e\u0628\u0632 \u0627\u0644\u0635\u0628\u0627\u062d",
                           "\u062d\u0644\u0627\u0642 \u0627\u0644\u0633\u0644\u0627\u0645", "\u0642\u0637\u0639 \u063a\u064a\u0627\u0631",
                           "\u062a\u0645\u0627\u0645 \u0627\u0644\u0634\u0627\u064a", "\u0648\u0631\u0634\u0629 \u0627\u0644\u0646\u064a\u0644" };
        Color[] boards = { new Color(0.10f, 0.40f, 0.24f), new Color(0.74f, 0.18f, 0.12f),
                           new Color(0.96f, 0.94f, 0.87f), new Color(0.10f, 0.22f, 0.52f),
                           new Color(0.90f, 0.72f, 0.18f) };
        int k = Mathf.Abs(Mathf.RoundToInt(x * 3f + z)) % names.Length;
        var b = Bounds(building);
        float face = side < 0 ? b.max.x : b.min.x;
        float zc = building.transform.position.z;
        var board = boards[k % boards.Length];

        // shopfront: a recessed dark bay with a door, on the pavement side of the wall
        var bay = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bay.name = "shopfront";
        bay.transform.SetParent(parent, false);
        bay.transform.localScale = new Vector3(0.10f, 2.9f, 5.4f);
        bay.transform.position = new Vector3(face + side * -0.06f, 1.45f, zc);
        var bayMat = new Material(Shader.Find("Standard"));
        bayMat.color = new Color(0.16f, 0.17f, 0.18f);
        bayMat.SetFloat("_Glossiness", 0.25f);
        bay.GetComponent<Renderer>().sharedMaterial = bayMat;

        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.name = "shop-door";
        door.transform.SetParent(parent, false);
        door.transform.localScale = new Vector3(0.12f, 2.2f, 1.0f);
        door.transform.position = new Vector3(face + side * -0.12f, 1.1f, zc - 1.6f);
        var doorMat = new Material(Shader.Find("Standard"));
        doorMat.color = new Color(0.30f, 0.22f, 0.14f);
        doorMat.SetFloat("_Glossiness", 0.35f);
        door.GetComponent<Renderer>().sharedMaterial = doorMat;

        var shutter = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shutter.name = "shop-shutter";
        shutter.transform.SetParent(parent, false);
        shutter.transform.localScale = new Vector3(0.10f, 2.2f, 3.2f);
        shutter.transform.position = new Vector3(face + side * -0.10f, 1.1f, zc + 1.1f);
        var shutMat = new Material(Shader.Find("Standard"));
        shutMat.color = new Color(0.55f, 0.56f, 0.55f);
        shutMat.SetFloat("_Metallic", 0.35f);
        shutMat.SetFloat("_Glossiness", 0.45f);
        shutter.GetComponent<Renderer>().sharedMaterial = shutMat;

        // the sign board above the shopfront, wide and low so it reads from the road
        var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sign.name = "sign-board";
        sign.transform.SetParent(parent, false);
        sign.transform.localScale = new Vector3(0.14f, 1.15f, 5.6f);
        sign.transform.position = new Vector3(face + side * -0.18f, 3.55f, zc);
        var signMat = new Material(Shader.Find("Standard"));
        signMat.color = board;
        signMat.SetFloat("_Glossiness", 0.18f);
        sign.GetComponent<Renderer>().sharedMaterial = signMat;

        Color ink = board.grayscale > 0.6f ? new Color(0.07f, 0.07f, 0.07f) : new Color(0.99f, 0.97f, 0.92f);
        CityBuilder.AddSign(parent, new Vector3(face + side * -0.26f, 3.55f, zc), side, names[k], ink, 4.9f);
    }
}
