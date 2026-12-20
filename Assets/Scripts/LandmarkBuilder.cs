using UnityEngine;

// Khartoum landmarks, modelled from the drone frames of the reference video:
// the oval banded glass tower with its crescent podium, the riverside
// institutional complex, and a steel truss bridge upstream of the crossing.
public static class LandmarkBuilder
{
    // ---------- helpers ----------

    public static void Strut(Transform p, string name, Vector3 a, Vector3 b, float t, Material m)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.02f) return;
        var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        CityBuilder.Box(p, name, (a + b) * 0.5f, new Vector3(t, t, len), m, rot);
    }

    static void Ellipse(Transform p, string name, Vector3 pos, float rx, float rz, float h, Material m)
    {
        var go = CityBuilder.Cyl(p, name, pos, 1f, h, m);
        go.transform.localScale = new Vector3(rx * 2f, h * 0.5f, rz * 2f);
    }

    // ---------- Burj Al Fateh (the Corinthia) ----------
    // Modelled from licensed photographs on Wikimedia Commons (File:Corinthia Burj
    // AlFatih Hotel (33232862443).jpg, CC BY-SA 2.0; File:Corinthia Khartoum 02.jpg,
    // CC BY 2.0, Christopher Michel; the Tuti Island views, CC BY-SA 3.0 cz / 4.0).
    // The real building is an egg: widest a third of the way up, tapering to a rounded
    // crown under a flat white cap, with a white and blue band at every one of its 21
    // floors and a solid blue glass crown over the top four. 81 m, per the Skyscraper
    // Center. The old model was a smooth teal drum, which read as a screw, not a tower.
    const float FatehPodium = 11f;
    const float FatehH = 70f;          // tower body above the podium: 11 + 70 = 81 m
    const float FatehR = 17f;          // long radius at the widest point
    const float FatehZS = 0.78f;       // narrow axis / long axis: a real oval, not a drum
    const int FatehFloors = 21;
    const int FatehSeg = 48;

    static float FatehProfile(float t)
    {
        float[] ts = { 0f, 0.08f, 0.20f, 0.35f, 0.50f, 0.65f, 0.78f, 0.87f, 0.94f, 1f };
        float[] rs = { 0.74f, 0.93f, 1.00f, 1.00f, 0.97f, 0.88f, 0.74f, 0.58f, 0.40f, 0.31f };
        for (int i = 1; i < ts.Length; i++)
            if (t <= ts[i])
            {
                float u = (t - ts[i - 1]) / (ts[i] - ts[i - 1]);
                return Mathf.Lerp(rs[i - 1], rs[i], u);
            }
        return rs[rs.Length - 1];
    }

    public static void FatehTower(Transform p, Vector3 c)
    {
        var root = new GameObject("FatehTower");
        root.transform.SetParent(p, false);
        root.transform.position = c;
        var t = root.transform;

        var cream = MatLib.Cream;
        var glass = MatLib.GlassBlue;

        // podium: a wide low base with a white skirt, as the real one has
        CityBuilder.Box(t, "Podium", c + new Vector3(0f, FatehPodium * 0.5f, 0f),
                        new Vector3(72f, FatehPodium, 58f), MatLib.Dark);
        Ellipse(t, "Skirt", c + new Vector3(0f, 1.4f, 0f), 40f, 32f, 2.8f, cream);
        Ellipse(t, "PodiumCap", c + new Vector3(0f, FatehPodium, 0f), 36f, 28f, 1.1f, cream);

        // the egg: one lofted skin in two submeshes. Every floor is a wide white band
        // with a narrow blue glass band above it, and the top four floors are solid
        // glass, as the photographs show. Bands are built from the same loft, so their
        // edges follow the surface instead of stepping across a separate mesh.
        var bounds = new System.Collections.Generic.List<float>();
        var isGlass = new System.Collections.Generic.List<bool>();
        for (int f = 0; f < FatehFloors; f++)
        {
            float t0 = (float)f / FatehFloors;
            float t1 = (float)(f + 1) / FatehFloors;
            if (f >= FatehFloors - 4) { bounds.Add(t0); isGlass.Add(true); }
            else
            {
                bounds.Add(t0); isGlass.Add(false);
                bounds.Add(Mathf.Lerp(t0, t1, 0.62f)); isGlass.Add(true);
            }
        }
        bounds.Add(1f);

        const int Sub = 2;                      // rows inside each band, for a smooth curve
        int bands = isGlass.Count;
        int rows = bands * Sub;
        var v = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        for (int i = 0; i <= rows; i++)
        {
            int b = Mathf.Min(i / Sub, bands - 1);
            float ty = Mathf.Lerp(bounds[b], bounds[b + 1], (i - b * Sub) / (float)Sub);
            float y = FatehPodium + ty * FatehH;
            float r = FatehProfile(ty) * FatehR;
            for (int k = 0; k <= FatehSeg; k++)
            {
                float a = k * Mathf.PI * 2f / FatehSeg;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * FatehZS));
                uvs.Add(new Vector2(k / (float)FatehSeg, ty));
            }
        }
        var creamT = new System.Collections.Generic.List<int>();
        var glassT = new System.Collections.Generic.List<int>();
        int row = FatehSeg + 1;
        for (int i = 0; i < rows; i++)
        {
            var list = isGlass[Mathf.Min(i / Sub, bands - 1)] ? glassT : creamT;
            for (int k = 0; k < FatehSeg; k++)
            {
                int a0 = i * row + k, b0 = a0 + 1, a1 = a0 + row, b1 = a1 + 1;
                list.Add(a0); list.Add(a1); list.Add(b0);
                list.Add(b0); list.Add(a1); list.Add(b1);
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(creamT, 0);
        mesh.SetTriangles(glassT, 1);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var bodyGo = new GameObject("Skin");
        bodyGo.transform.SetParent(t, false);
        bodyGo.transform.position = c;
        bodyGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = bodyGo.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new Material[] { cream, glass };
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // the flat white cap on top, with its lip
        float topR = FatehProfile(1f) * FatehR;
        Ellipse(t, "CapLip", c + new Vector3(0f, FatehPodium + FatehH, 0f), topR * 1.12f, topR * 1.12f * FatehZS, 1.5f, cream);
        Ellipse(t, "Cap", c + new Vector3(0f, FatehPodium + FatehH + 1.6f, 0f), topR * 0.86f, topR * 0.86f * FatehZS, 2.6f, cream);
        Ellipse(t, "CapTop", c + new Vector3(0f, FatehPodium + FatehH + 3.6f, 0f), topR * 0.55f, topR * 0.55f * FatehZS, 1.6f, cream);

        // the entrance canopy on the river side
        CityBuilder.Box(t, "Canopy", c + new Vector3(0f, 5.2f, 24f), new Vector3(26f, 0.5f, 9f), cream);
    }

    public static void RiversideComplex(Transform p, Vector3 c)
    {
        var g = new GameObject("RiversideComplex");
        g.transform.SetParent(p, false);
        g.transform.position = c;
        var t = g.transform;

        var cream = MatLib.Cream;
        var glass = MatLib.GlassBlue;

        // central block with a wide overhanging flat roof and deep eaves
        CityBuilder.Box(t, "Core", c + new Vector3(0f, 11f, 0f), new Vector3(26f, 22f, 22f), glass);
        CityBuilder.Box(t, "Eaves", c + new Vector3(0f, 22.8f, 0f), new Vector3(36f, 1.6f, 32f), cream);
        CityBuilder.Box(t, "EavesLip", c + new Vector3(0f, 21.9f, 0f), new Vector3(34f, 0.8f, 30f), cream);
        // strong vertical mullions on the river face
        for (int i = 0; i < 12; i++)
        {
            float x = -12f + i * 2.2f;
            CityBuilder.Box(t, "Mullion", c + new Vector3(x, 11f, 11.2f), new Vector3(0.5f, 22f, 0.6f), cream);
        }
        CityBuilder.Box(t, "CoreBand", c + new Vector3(0f, 16.5f, 11.1f), new Vector3(26f, 1.4f, 0.5f), cream);

        // two long four-storey wings with regular window grids
        for (int s = -1; s <= 1; s += 2)
        {
            var w = c + new Vector3(s * 40f, 0f, 0f);
            CityBuilder.Box(t, "Wing", w + new Vector3(0f, 8f, 0f), new Vector3(44f, 16f, 18f), cream);
            for (int f = 0; f < 4; f++)
            {
                float y = 2.5f + f * 3.6f;
                CityBuilder.Box(t, "WinBand", w + new Vector3(0f, y, 9.1f), new Vector3(42f, 1.9f, 0.4f), glass);
            }
            // colonnaded top floor
            for (int i = 0; i < 11; i++)
            {
                float x = -20f + i * 4f;
                Ellipse(t, "Colonnade", w + new Vector3(x, 16.5f, 8.6f), 0.5f, 0.5f, 3.4f, MatLib.White);
            }
            CityBuilder.Box(t, "WingRoof", w + new Vector3(0f, 18.4f, 0f), new Vector3(46f, 1.2f, 20f), cream);
        }
    }

    // ---------- steel truss bridge upstream ----------

    public static void TrussBridge(Transform p, float x, float zStart, float zEnd)
    {
        var g = new GameObject("TrussBridge");
        g.transform.SetParent(p, false);
        g.transform.position = Vector3.zero;
        var t = g.transform;

        float zc = (zStart + zEnd) * 0.5f;
        float len = zEnd - zStart;
        var steel = MatLib.Metal;

        CityBuilder.Box(t, "TrussDeck", new Vector3(x, -0.35f, zc), new Vector3(12f, 0.8f, len), MatLib.Concrete);

        int spans = 4;
        float span = len / spans;
        for (int s = 0; s < spans; s++)
        {
            float a = zStart + s * span;
            float b = a + span;
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = x + side * 6.2f;
                // chords
                Strut(t, "TopChord", new Vector3(sx, 8f, a), new Vector3(sx, 8f, b), 0.7f, steel);
                Strut(t, "BotChord", new Vector3(sx, 0.4f, a), new Vector3(sx, 0.4f, b), 0.7f, steel);
                // verticals and diagonals
                int bays = 6;
                for (int i = 0; i <= bays; i++)
                {
                    float z = a + span * i / bays;
                    Strut(t, "Vert", new Vector3(sx, 0.4f, z), new Vector3(sx, 8f, z), 0.45f, steel);
                }
                for (int i = 0; i < bays; i++)
                {
                    float z0 = a + span * i / bays;
                    float z1 = a + span * (i + 1) / bays;
                    if (i % 2 == 0) Strut(t, "Diag", new Vector3(sx, 0.4f, z0), new Vector3(sx, 8f, z1), 0.4f, steel);
                    else Strut(t, "Diag", new Vector3(sx, 8f, z0), new Vector3(sx, 0.4f, z1), 0.4f, steel);
                }
                // top lateral ties
                Strut(t, "Tie", new Vector3(x - 6.2f, 8f, a), new Vector3(x + 6.2f, 8f, a), 0.4f, steel);
            }
            // pier under each span joint
            if (s > 0)
                CityBuilder.Box(t, "Pier", new Vector3(x, -2.5f, a), new Vector3(11f, 6f, 2.6f), MatLib.Concrete);
        }
        CityBuilder.Box(t, "Pier", new Vector3(x, -2.5f, zStart), new Vector3(11f, 6f, 2.6f), MatLib.Concrete);
        CityBuilder.Box(t, "Pier", new Vector3(x, -2.5f, zEnd), new Vector3(11f, 6f, 2.6f), MatLib.Concrete);
    }
}
