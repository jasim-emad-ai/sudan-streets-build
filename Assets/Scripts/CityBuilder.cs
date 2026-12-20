using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class CityBuilder
{
    public const float RoadHalf = 7f;
    public const float WalkW = 3.5f;
    public const float ZStart = -260f;
    public const float ZEnd = 170f;
    public const float NileStart = 170f;
    public const float NileEnd = 330f;

    static Transform root;
    static Texture2D[] facadeCache;
    static readonly System.Collections.Generic.List<Vector4> reserved = new System.Collections.Generic.List<Vector4>();

    static readonly string[] ShopNames = {
        "مطعم", "بقالة", "ورشة", "صيدلية", "شاي", "فول", "مخبز", "حلاق", "مكتبة", "بنك", "ملابس", "جزارة"
    };

    public static void Build(Transform r)
    {
        root = r;
        Random.InitState(20261211);
        reserved.Clear();
        reserved.Add(new Vector4(-1f, 40f, 90f, 0f));
        reserved.Add(new Vector4(1f, -175f, -115f, 0f));

        Ground();
        Road();
        Buildings();
        Mosque(new Vector3(-27f, 0f, 62f));
        Mosque(new Vector3(27f, 0f, -145f));
        River();
        Bridge();
        FarBankRoad();
        Landmarks();
        Props();
        // StaticBatchingUtility.Combine used to run here. It replaces every mesh
        // with a static-batch mesh that is not readable, so StaticMerge (which runs
        // straight after) could not touch a single object and the district stayed at
        // two thousand draw calls. Our own merge does the same job and keeps the
        // meshes readable, so this is gone.
    }

    static Texture2D LoadTex(string name)
    {
        var t = Resources.Load<Texture2D>("Textures/" + name);
        if (t != null) t.wrapMode = TextureWrapMode.Repeat;
        return t;
    }

    public static GameObject Box(Transform p, string name, Vector3 pos, Vector3 size, Material m)
    {
        return Box(p, name, pos, size, m, Quaternion.identity);
    }

    // our own cube, not the built-in primitive: the built-in mesh is not readable in
    // a build, so nothing built from it can be merged into a single static mesh
    static Mesh cubeMesh;

    public static Mesh CubeMesh()
    {
        if (cubeMesh != null) return cubeMesh;
        var m = new Mesh();
        m.name = "CubeR";
        m.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
            new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f),
            new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f),
            new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f)
        };
        m.uv = new Vector2[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
        };
        m.triangles = new int[]
        {
            6,5,4, 7,6,4, 1,2,0, 2,3,0,
            5,1,0, 4,5,0, 2,6,3, 6,7,3,
            7,4,0, 3,7,0, 6,2,1, 5,6,1
        };
        m.RecalculateNormals();
        m.RecalculateBounds();
        cubeMesh = m;
        return cubeMesh;
    }

    public static GameObject Box(Transform p, string name, Vector3 pos, Vector3 size, Material m, Quaternion rot)
    {
        var go = MeshObj(p, name, CubeMesh(), pos, m, rot);
        go.transform.localScale = size;
        return go;
    }

    static Mesh cylMesh;

    // our own cylinder (radius 0.5, height 2, like the built-in one) so it is readable and mergeable
    static Mesh CylMesh()
    {
        if (cylMesh != null) return cylMesh;
        const int n = 14;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= n; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f;
            float x = Mathf.Cos(a) * 0.5f, z = Mathf.Sin(a) * 0.5f;
            v.Add(new Vector3(x, -1f, z)); uv.Add(new Vector2(i / (float)n, 0f));
            v.Add(new Vector3(x, 1f, z)); uv.Add(new Vector2(i / (float)n, 1f));
        }
        for (int i = 0; i < n; i++)
        {
            int b = i * 2;
            t.Add(b); t.Add(b + 1); t.Add(b + 2);
            t.Add(b + 1); t.Add(b + 3); t.Add(b + 2);
        }
        int top = v.Count; v.Add(new Vector3(0f, 1f, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i < n; i++) { t.Add(top); t.Add(i * 2 + 3); t.Add(i * 2 + 1); }
        var m = new Mesh();
        m.name = "CylR";
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        cylMesh = m;
        return cylMesh;
    }

    public static GameObject Cyl(Transform p, string name, Vector3 pos, float radius, float height, Material m)
    {
        var go = MeshObj(p, name, CylMesh(), pos, m, Quaternion.identity);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        return go;
    }

    public static GameObject MeshObj(Transform p, string name, Mesh mesh, Vector3 pos, Material m, Quaternion rot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.On;
        return go;
    }

    static Material Tex(Material baseMat, Texture2D tex, Vector2 scale)
    {
        var inst = new Material(baseMat);
        inst.mainTexture = tex;
        inst.mainTextureScale = scale;
        return inst;
    }

    static void Ground()
    {
        var sandTex = LoadTex("sand");
        if (sandTex == null) sandTex = ProcTex.Noise(128, new Color(0.60f, 0.49f, 0.34f), new Color(0.75f, 0.63f, 0.45f), 0.04f, 3, 1.1f);
        var g = Box(root, "Ground", new Vector3(0f, -0.95f, -130f), new Vector3(900f, 1.2f, 600f), MatLib.Ground);
        g.GetComponent<MeshRenderer>().sharedMaterial = Tex(MatLib.Ground, sandTex, new Vector2(90f, 70f));

        var far = Box(root, "FarBank", new Vector3(0f, -0.9f, 665f), new Vector3(1400f, 1.2f, 670f), MatLib.Ground);
        far.GetComponent<MeshRenderer>().sharedMaterial = Tex(MatLib.Ground, sandTex, new Vector2(120f, 60f));
    }

    static void Road()
    {
        float len = ZEnd - ZStart;
        float zc = (ZStart + ZEnd) * 0.5f;

        var road = Box(root, "Road", new Vector3(0f, -0.06f, zc), new Vector3(RoadHalf * 2f, 0.12f, len), MatLib.Asphalt);
        road.GetComponent<MeshRenderer>().sharedMaterial =
            Tex(MatLib.Asphalt, LoadTex("asphalt") != null ? LoadTex("asphalt") : ProcTex.Asphalt(128, 7), new Vector2(3f, 110f));

        var kerbTex = ProcTex.KerbStripe(64, 16, new Color(0.16f, 0.32f, 0.62f), new Color(0.85f, 0.72f, 0.18f), 4);
        var kerbMat = Tex(MatLib.Concrete, kerbTex, new Vector2(140f, 1f));
        var walkTex = ProcTex.Noise(64, new Color(0.55f, 0.53f, 0.49f), new Color(0.68f, 0.66f, 0.61f), 0.1f, 11);
        var walkMat = Tex(MatLib.Concrete, walkTex, new Vector2(2f, 120f));

        for (int s = -1; s <= 1; s += 2)
        {
            Box(root, "Kerb", new Vector3(s * (RoadHalf + 0.15f), 0.14f, zc), new Vector3(0.3f, 0.28f, len), kerbMat);
            Box(root, "Sidewalk", new Vector3(s * (RoadHalf + 0.3f + WalkW * 0.5f), 0.1f, zc), new Vector3(WalkW, 0.2f, len), walkMat);
            Box(root, "EdgeLine", new Vector3(s * (RoadHalf - 0.4f), 0.008f, zc), new Vector3(0.14f, 0.02f, len), MatLib.White);
        }

        for (float z = ZStart + 4f; z < ZEnd - 4f; z += 9f)
            Box(root, "Dash", new Vector3(0f, 0.008f, z), new Vector3(0.16f, 0.02f, 3.4f), MatLib.White);

        var wear = new Material(MatLib.Asphalt);
        wear.color = new Color(0.115f, 0.112f, 0.11f);
        for (int s = -1; s <= 1; s += 2)
            for (int lane = 1; lane <= 2; lane++)
                Box(root, "Wear", new Vector3(s * (lane * 2.35f), 0.004f, zc),
                    new Vector3(1.1f, 0.006f, len), wear);
        for (int i = 0; i < 10; i++)
            Box(root, "Patch", new Vector3(Random.Range(-5f, 5f), 0.005f, Random.Range(ZStart + 10f, ZEnd - 10f)),
                new Vector3(Random.Range(0.8f, 2.0f), 0.006f, Random.Range(0.8f, 2.0f)), wear);
    }

    static bool IsReserved(int side, float z0, float z1)
    {
        foreach (var r in reserved)
        {
            if (Mathf.RoundToInt(r.x) != side) continue;
            if (z1 > r.y && z0 < r.z) return true;
        }
        return false;
    }

    static void Buildings()
    {
        var white = MatLib.White;
        Color[] palette = {
            new Color(0.86f, 0.78f, 0.62f), new Color(0.80f, 0.70f, 0.54f),
            new Color(0.90f, 0.84f, 0.72f), new Color(0.74f, 0.62f, 0.48f),
            new Color(0.68f, 0.58f, 0.47f), new Color(0.88f, 0.74f, 0.55f)
        };

        int seed = 100;
        for (int side = -1; side <= 1; side += 2)
        {
            float z = ZStart + 8f;
            int idx = 0;
            while (z < ZEnd - 10f)
            {
                float w = Random.Range(11f, 17f);
                float d = Random.Range(9f, 15f);
                float h = Random.Range(6.5f, idx % 5 == 3 ? 24f : 15.5f);
                float z0 = z, z1 = z + w;

                if (IsReserved(side, z0, z1)) { z = z1 + 2f; continue; }

                float x = side * (RoadHalf + 0.3f + WalkW + d * 0.5f + 0.5f);
                var center = new Vector3(x, h * 0.5f, (z0 + z1) * 0.5f);
                var wall = palette[(idx + seed) % palette.Length];

                int floors = Mathf.Max(2, Mathf.RoundToInt(h / 3.2f));
                if (facadeCache == null)
                {
                    facadeCache = new Texture2D[8];
                    var painted = LoadTex("facade");
                    for (int k = 0; k < facadeCache.Length; k++)
                        facadeCache[k] = (painted != null && k < 4)
                            ? painted
                            : ProcTex.Facade(96, 96, 4, 4, palette[k % palette.Length], 200 + k * 13, true);
                }
                var facade = facadeCache[(idx + seed) % facadeCache.Length];

                var b = Box(root, "Building", center, new Vector3(d, h, w - 0.6f), white);
                var bm = new Material(white);
                bm.mainTexture = facade;
                b.GetComponent<MeshRenderer>().sharedMaterial = bm;

                Box(root, "Parapet", new Vector3(x, h + 0.35f, (z0 + z1) * 0.5f),
                    new Vector3(d + 0.25f, 0.7f, w - 0.35f), MatLib.Concrete);

                if (idx % 3 == 0)
                    Cyl(root, "Tank", new Vector3(x + side * (d * 0.15f), h + 1.3f, (z0 + z1) * 0.5f), 0.9f, 1.6f, MatLib.Metal);

                float faceX = x - side * (d * 0.5f);
                float boardLen = Mathf.Min(w * 0.6f, 6.0f);
                float zc = (z0 + z1) * 0.5f;

                Box(root, "ShopFront", new Vector3(faceX - side * 0.08f, 1.3f, zc),
                    new Vector3(0.18f, 2.2f, boardLen * 0.92f), MatLib.Dark);
                Box(root, "Awning", new Vector3(faceX - side * 0.62f, 2.68f, zc),
                    new Vector3(1.15f, 0.1f, boardLen), MatLib.Sign(idx + 1));
                Box(root, "SignBoard", new Vector3(faceX - side * 0.11f, 3.78f, zc),
                    new Vector3(0.2f, 1.3f, boardLen), MatLib.Sign(idx));

                string shopName = ShopNames[(idx + seed / 7) % ShopNames.Length];
                AddSign(root, new Vector3(faceX - side * 0.24f, 3.78f, zc),
                    side, shopName, new Color(0.10f, 0.10f, 0.12f), boardLen * 0.8f);

                if (idx % 3 == 0)
                {
                    var proj = new Vector3(faceX - side * 0.75f, 4.6f, zc);
                    Box(root, "ProjSign", proj, new Vector3(1.5f, 0.9f, 0.1f), MatLib.Sign(idx + 2));
                    AddSignZ(root, proj + new Vector3(0f, 0f, 0.09f), shopName, new Color(0.10f, 0.10f, 0.12f), 1.3f);
                    AddSignZ(root, proj + new Vector3(0f, 0f, -0.09f), shopName, new Color(0.10f, 0.10f, 0.12f), 1.3f);
                }

                if (idx % 2 == 0 && floors >= 3)
                {
                    for (int f = 1; f < floors; f++)
                    {
                        float by = f * (h / floors) + 1.05f;
                        if (by > h - 1.2f) break;
                        Box(root, "Balcony", new Vector3(faceX - side * 0.5f, by, zc),
                            new Vector3(1.0f, 0.12f, w * 0.45f), MatLib.Concrete);
                        Box(root, "Rail", new Vector3(faceX - side * 0.98f, by + 0.45f, zc),
                            new Vector3(0.06f, 0.9f, w * 0.45f), MatLib.Metal);
                    }
                }

                if (idx % 3 == 1)
                    Box(root, "AC", new Vector3(faceX - side * 0.35f, h * 0.55f, zc + w * 0.22f),
                        new Vector3(0.55f, 0.42f, 0.62f), MatLib.Metal);
                if (idx % 4 == 2)
                    Cyl(root, "Dish", new Vector3(x + side * 0.3f, h + 0.85f, zc), 0.55f, 0.16f, MatLib.White);

                if (idx % 3 == 0)
                {
                    Cyl(root, "Barrel", new Vector3(faceX - side * 1.0f, 0.72f, zc + 2.1f), 0.33f, 1.0f, MatLib.Vehicle(6));
                    Box(root, "Crate", new Vector3(faceX - side * 1.35f, 0.62f, zc - 2.3f),
                        new Vector3(0.8f, 0.75f, 0.8f), MatLib.Wall(3));
                }

                idx++;
                seed++;
                z = z1 + Random.Range(1.5f, 3.5f);
            }
        }
    }

    public static void AddSign(Transform parent, Vector3 pos, int side, string text, Color color, float width)
    {
        var font = FontLibrary.Arabic;
        for (int k = 0; k < 2; k++)
        {
            int face = k == 0 ? side : -side;
            var go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            go.transform.position = pos + new Vector3(-face * 0.02f, 0f, 0f);
            go.transform.rotation = Quaternion.Euler(0f, face > 0 ? 90f : -90f, 0f);
            var tm = go.AddComponent<TextMesh>();
            if (font != null) tm.font = font;
            tm.fontSize = 72;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = ArabicText.Shape(text);
            var mr = go.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var fit = go.AddComponent<SignFitter>();
            fit.targetWidth = width;
            fit.targetHeight = 0.8f;
        }
    }

    public static void AddSignZ(Transform parent, Vector3 pos, string text, Color color, float width)
    {
        var font = FontLibrary.Arabic;
        var go = new GameObject("SignTextZ");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;
        var tm = go.AddComponent<TextMesh>();
        if (font != null) tm.font = font;
        tm.fontSize = 72;
        tm.characterSize = 0.045f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.text = ArabicText.Shape(text);
        var mr = go.GetComponent<MeshRenderer>();
        if (font != null) mr.sharedMaterial = font.material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var fit = go.AddComponent<SignFitter>();
        fit.targetWidth = width;
        fit.targetHeight = 0.62f;
    }

    static void Mosque(Vector3 p)
    {
        var g = new GameObject("Mosque");
        g.transform.SetParent(root, false);
        g.transform.position = p;

        Box(g.transform, "Body", p + new Vector3(0f, 3.5f, 0f), new Vector3(17f, 7f, 15f), MatLib.Wall(2));
        Box(g.transform, "Court", p + new Vector3(0f, 0.15f, 9f), new Vector3(17f, 0.3f, 6f), MatLib.Concrete);

        MeshObj(g.transform, "Dome", MeshUtil.Dome(6.2f, 4.6f, 24, 8), p + new Vector3(0f, 7f, 0f), MatLib.Wall(4), Quaternion.identity);

        float mx = p.x > 0 ? -8.6f : 8.6f;
        var basePos = p + new Vector3(mx, 0f, 9.5f);
        Box(g.transform, "MinaretBase", basePos + new Vector3(0f, 2f, 0f), new Vector3(2.6f, 4f, 2.6f), MatLib.Wall(4));
        Cyl(g.transform, "MinaretShaft", basePos + new Vector3(0f, 10f, 0f), 1.05f, 12f, MatLib.Wall(4));
        Box(g.transform, "Balcony", basePos + new Vector3(0f, 16.2f, 0f), new Vector3(2.8f, 0.4f, 2.8f), MatLib.Concrete);
        Cyl(g.transform, "MinaretTop", basePos + new Vector3(0f, 18.4f, 0f), 0.85f, 4f, MatLib.Wall(4));
        MeshObj(g.transform, "Spire", MeshUtil.Cone(1.1f, 3.4f, 12), basePos + new Vector3(0f, 20.4f, 0f), MatLib.Metal, Quaternion.identity);
    }

    static void River()
    {
        var water = Box(root, "Nile", new Vector3(0f, -0.45f, (NileStart + NileEnd) * 0.5f),
            new Vector3(1600f, 0.2f, NileEnd - NileStart), MatLib.Water);
        var wm = new Material(MatLib.Water);
        wm.mainTexture = ProcTex.Water(128, 5);
        wm.mainTextureScale = new Vector2(50f, 10f);
        water.GetComponent<MeshRenderer>().sharedMaterial = wm;

        for (int i = 0; i < 14; i++)
        {
            float x = -260f + i * 40f + Random.Range(-8f, 8f);
            var pp = new Vector3(x, 0f, NileEnd + Random.Range(6f, 40f));
            if (new Vector2(pp.x + 78f, pp.z - 372f).magnitude < 62f) continue;
            Palm(pp, Random.Range(0.9f, 1.4f));
        }
    }

    // road on the far bank, so the landmarks across the Nile can actually be reached
    static void FarBankRoad()
    {
        var asphalt = Tex(MatLib.Asphalt, LoadTex("asphalt") != null ? LoadTex("asphalt") : ProcTex.Asphalt(128, 7), new Vector2(3f, 60f));
        Box(root, "LandingApron", new Vector3(0f, -0.05f, NileEnd + 6f), new Vector3(34f, 0.12f, 34f), asphalt);
        float z0 = NileEnd + 14f, z1 = 545f;
        float zc = (z0 + z1) * 0.5f;
        Box(root, "FarRoad", new Vector3(0f, -0.06f, zc), new Vector3(RoadHalf * 2f, 0.12f, z1 - z0), asphalt);
        for (int s = -1; s <= 1; s += 2)
        {
            Box(root, "FarKerb", new Vector3(s * (RoadHalf + 0.15f), 0.14f, zc), new Vector3(0.3f, 0.28f, z1 - z0), MatLib.Concrete);
            Box(root, "FarWalk", new Vector3(s * (RoadHalf + 0.3f + WalkW * 0.5f), 0.1f, zc), new Vector3(WalkW, 0.2f, z1 - z0), MatLib.Concrete);
        }
        for (float z = z0 + 4f; z < z1 - 4f; z += 9f)
            Box(root, "FarDash", new Vector3(0f, 0.008f, z), new Vector3(0.16f, 0.02f, 3.4f), MatLib.White);

        // side road turning left toward the tower forecourt
        float lx0 = -78f, lx1 = 0f;
        Box(root, "SideRoad", new Vector3((lx0 + lx1) * 0.5f, -0.06f, 400f), new Vector3(lx1 - lx0, 0.12f, RoadHalf * 2f), asphalt);
        for (int s = -1; s <= 1; s += 2)
            Box(root, "SideKerb", new Vector3((lx0 + lx1) * 0.5f, 0.14f, 400f + s * (RoadHalf + 0.15f)), new Vector3(lx1 - lx0, 0.28f, 0.3f), MatLib.Concrete);
        for (float x = lx0 + 4f; x < lx1 - 4f; x += 9f)
            Box(root, "SideDash", new Vector3(x, 0.008f, 400f), new Vector3(3.4f, 0.02f, 0.16f), MatLib.White);

        for (float z = z0 + 20f; z < z1 - 10f; z += 34f)
            Palm(new Vector3(-(RoadHalf + 0.3f + WalkW * 0.75f), 0.24f, z + Random.Range(-4f, 4f)), Random.Range(0.85f, 1.2f));
    }

    static void Bridge()
    {
        // the suspension bridge from the reference frames: portal pylons,
        // shallow main cables, vertical hangers, sage plate-girder deck
        float z0 = NileStart - 16f;
        float z1 = NileEnd + 16f;
        float zc = (z0 + z1) * 0.5f;
        float len = z1 - z0;
        float pyA = NileStart + 34f;
        float pyB = NileEnd - 34f;
        const float top = 21.5f;
        const float sag = 7.5f;

        var deck = Box(root, "BridgeDeck", new Vector3(0f, -0.45f, zc), new Vector3(RoadHalf * 2f, 0.9f, len), MatLib.Asphalt);
        deck.GetComponent<MeshRenderer>().sharedMaterial =
            Tex(MatLib.Asphalt, LoadTex("asphalt") != null ? LoadTex("asphalt") : ProcTex.Asphalt(128, 7), new Vector2(3f, 70f));
        for (int s = -1; s <= 1; s += 2)
        {
            Box(root, "Girder", new Vector3(s * (RoadHalf - 0.1f), -0.55f, zc), new Vector3(0.5f, 1.5f, len), MatLib.Sage);
            Box(root, "Rail", new Vector3(s * (RoadHalf - 0.25f), 0.62f, zc), new Vector3(0.16f, 1.24f, len), MatLib.White);
            Box(root, "RailBase", new Vector3(s * (RoadHalf - 0.25f), 0.06f, zc), new Vector3(0.4f, 0.14f, len), MatLib.White);
        }
        for (float z = z0 + 2f; z < z1; z += 4f)
        {
            Box(root, "Stiffener", new Vector3(0f, -1.05f, z), new Vector3(RoadHalf * 2f - 0.4f, 0.34f, 0.5f), MatLib.Dark);
            for (int s = -1; s <= 1; s += 2)
                Box(root, "Post", new Vector3(s * (RoadHalf - 0.25f), 0.6f, z), new Vector3(0.18f, 1.2f, 0.18f), MatLib.White);
        }

        for (int k = 0; k < 2; k++)
        {
            float pz = k == 0 ? pyA : pyB;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(root, "PylonLeg", new Vector3(s * 9.4f, top * 0.5f, pz), new Vector3(1.7f, top, 1.7f), MatLib.Cream);
                Box(root, "PylonFoot", new Vector3(s * 9.4f, 0.3f, pz), new Vector3(2.6f, 1.2f, 2.6f), MatLib.Concrete);
            }
            Box(root, "PylonBeam", new Vector3(0f, top - 1.1f, pz), new Vector3(21.5f, 2.2f, 1.5f), MatLib.Cream);
            Box(root, "PylonBrace", new Vector3(0f, top * 0.52f, pz), new Vector3(20.6f, 1.1f, 1.1f), MatLib.Cream);
        }

        for (int s = -1; s <= 1; s += 2)
        {
            float cx = s * 9.4f;
            Vector3 prev = new Vector3(cx, 1.2f, z0);
            for (float z = z0 + 3f; z <= z1 + 0.1f; z += 3f)
            {
                var cur = new Vector3(cx, CableY(z, z0, z1, pyA, pyB, top, sag), z);
                LandmarkBuilder.Strut(root, "Cable", prev, cur, 0.34f, MatLib.Cream);
                prev = cur;
            }
            for (float z = z0 + 4f; z < z1 - 2f; z += 5f)
            {
                float y = CableY(z, z0, z1, pyA, pyB, top, sag);
                LandmarkBuilder.Strut(root, "Hanger", new Vector3(cx, 0.1f, z), new Vector3(cx, y, z), 0.12f, MatLib.White);
            }
        }

        for (float z = NileStart + 30f; z < NileEnd; z += 60f)
            Box(root, "Pier", new Vector3(0f, -2.2f, z), new Vector3(RoadHalf * 2f - 2f, 4.4f, 3f), MatLib.Concrete);
    }

    static float CableY(float z, float z0, float z1, float pyA, float pyB, float top, float sag)
    {
        if (z <= pyA) return Mathf.Lerp(1.2f, top, Mathf.InverseLerp(z0, pyA, z));
        if (z >= pyB) return Mathf.Lerp(top, 1.2f, Mathf.InverseLerp(pyB, z1, z));
        float mid = (pyA + pyB) * 0.5f;
        if (z <= mid) { float u = Mathf.InverseLerp(pyA, mid, z); return Mathf.Lerp(top, sag, u * u); }
        float v = Mathf.InverseLerp(mid, pyB, z);
        return Mathf.Lerp(sag, top, v * v);
    }

    static void Landmarks()
    {
        LandmarkBuilder.FatehTower(root, new Vector3(-78f, 0f, 372f));
        LandmarkBuilder.RiversideComplex(root, new Vector3(76f, 0f, 384f));
        LandmarkBuilder.TrussBridge(root, 168f, NileStart, NileEnd);
        OSMBuilder.Build(root, new Vector3(0f, 0f, 1150f));
    }

    static void Props()
    {
        for (int s = -1; s <= 1; s += 2)
        {
            float xWalk = s * (RoadHalf + 0.3f + WalkW * 0.75f);
            for (float z = ZStart + 20f; z < ZEnd - 10f; z += 34f)
                Palm(new Vector3(xWalk, 0.24f, z + Random.Range(-4f, 4f)), Random.Range(0.85f, 1.3f));
            for (float z = ZStart + 34f; z < ZEnd - 10f; z += 42f)
                Lamp(new Vector3(s * (RoadHalf + 0.6f), 0.24f, z), s);
        }

        for (int i = 0; i < 7; i++)
        {
            int s = i % 2 == 0 ? 1 : -1;
            float z = ZStart + 30f + i * 62f;
            VehicleFactory.ParkedCar(root, new Vector3(s * (RoadHalf - 1.5f), 0.02f, z), s > 0 ? 0f : 180f);
        }
    }

    public static void Palm(Vector3 pos, float scale)
    {
        var g = new GameObject("Palm");
        g.transform.SetParent(root, false);
        g.transform.position = pos;
        g.transform.localScale = Vector3.one * scale;
        Cyl(g.transform, "Trunk", pos + new Vector3(0f, 3.2f, 0f), 0.22f, 6.4f, MatLib.Greenery);
        int n = 7;
        for (int i = 0; i < n; i++)
        {
            float a = i * (360f / n);
            var frond = Box(g.transform, "Frond", pos + new Vector3(0f, 6.5f, 0f), new Vector3(2.6f, 0.09f, 0.55f), MatLib.Greenery,
                Quaternion.Euler(0f, a, -18f));
            frond.transform.position = pos + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.1f, 6.5f, Mathf.Sin(a * Mathf.Deg2Rad) * 1.1f);
        }
    }

    static void Lamp(Vector3 pos, int side)
    {
        var g = new GameObject("Lamp");
        g.transform.SetParent(root, false);
        Cyl(g.transform, "Pole", pos + new Vector3(0f, 3.5f, 0f), 0.11f, 7f, MatLib.Metal);
        Box(g.transform, "Arm", pos + new Vector3(-side * 0.8f, 6.9f, 0f), new Vector3(1.7f, 0.12f, 0.12f), MatLib.Metal);
        Box(g.transform, "Head", pos + new Vector3(-side * 1.6f, 6.75f, 0f), new Vector3(0.6f, 0.22f, 0.3f), MatLib.White);
    }
}

public class SignFitter : MonoBehaviour
{
    public float targetWidth = 3.6f;
    public float targetHeight = 0.82f;

    void Start()
    {
        var mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        var b = mf.sharedMesh.bounds.size;
        if (b.x <= 0.0001f || b.y <= 0.0001f) return;
        float k = Mathf.Min(targetHeight / b.y, targetWidth / b.x);
        transform.localScale = new Vector3(k, k, 1f);
    }
}

public static class FontLibrary
{
    static Font arabic;
    public static Font Arabic
    {
        get
        {
            if (arabic == null) arabic = Resources.Load<Font>("Amiri-Regular");
            return arabic;
        }
    }
}
