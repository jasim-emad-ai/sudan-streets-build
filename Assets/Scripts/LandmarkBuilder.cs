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
    // Real figures, from the Skyscraper Center: 21 floors, about 81 m tall. The tower
    // is one smooth oval drum of glass with a floor line at every storey, standing on
    // a wide podium on the Blue Nile bank. The old model stacked separate rings, which
    // read as a spiral rather than a building.
    const float FatehPodium = 11f;
    const float FatehH = 70f;          // tower body above the podium: 11 + 70 = 81 m
    const float FatehR = 18f;          // long radius at the base
    const float FatehZS = 0.62f;       // narrow axis / long axis: a real oval, not a drum
    const int FatehFloors = 21;
    const int FatehSeg = 28;

    static float FatehRadius(float t)
    {
        // a slight taper with a gentle waist: the real silhouette is widest just above
        // the podium and narrows towards the crown
        return Mathf.Lerp(1.0f, 0.74f, Mathf.Pow(t, 0.85f)) * (1f + 0.05f * Mathf.Sin(t * Mathf.PI));
    }

    public static void FatehTower(Transform p, Vector3 c)
    {
        var root = new GameObject("FatehTower");
        root.transform.SetParent(p, false);
        root.transform.position = c;
        var t = root.transform;

        var cream = MatLib.Cream;
        var glass = MatLib.TealGlass;

        // podium: a wide low base with a white skirt, as the real one has
        CityBuilder.Box(t, "Podium", c + new Vector3(0f, FatehPodium * 0.5f, 0f),
                        new Vector3(58f, FatehPodium, 44f), MatLib.Dark);
        Ellipse(t, "Skirt", c + new Vector3(0f, 1.4f, 0f), 34f, 27f, 2.8f, cream);
        Ellipse(t, "PodiumCap", c + new Vector3(0f, FatehPodium, 0f), 30f, 23f, 1.1f, cream);

        // the glass drum: one lofted skin from the podium to the crown
        var v = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        for (int i = 0; i <= FatehFloors; i++)
        {
            float f = (float)i / FatehFloors;
            float y = FatehPodium + f * FatehH;
            float r = FatehRadius(f) * FatehR;
            for (int k = 0; k <= FatehSeg; k++)
            {
                float a = k * Mathf.PI * 2f / FatehSeg;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * FatehZS));
                uvs.Add(new Vector2(k / (float)FatehSeg, f));
            }
        }
        int row = FatehSeg + 1;
        for (int i = 0; i < FatehFloors; i++)
            for (int k = 0; k < FatehSeg; k++)
            {
                int a0 = i * row + k, b0 = a0 + 1, a1 = a0 + row, b1 = a1 + 1;
                tris.Add(a0); tris.Add(a1); tris.Add(b0);
                tris.Add(b0); tris.Add(a1); tris.Add(b1);
            }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var bodyGo = new GameObject("Glass");
        bodyGo.transform.SetParent(t, false);
        bodyGo.transform.position = c;
        bodyGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = bodyGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = glass;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // a thin white floor line at every storey, so the drum reads as 21 floors
        for (int i = 1; i <= FatehFloors; i++)
        {
            float f = (float)i / FatehFloors;
            float y = FatehPodium + f * FatehH;
            float r = FatehRadius(f) * FatehR;
            Ellipse(t, "Floor", new Vector3(c.x, y, c.z), r * 1.01f, r * 1.01f * FatehZS, 0.34f, cream);
        }

        // crown: a white rim over the top, and the plant room inside it
        float topR = FatehRadius(1f) * FatehR;
        Ellipse(t, "Crown", c + new Vector3(0f, FatehPodium + FatehH, 0f), topR * 1.04f, topR * 1.04f * FatehZS, 1.6f, cream);
        Ellipse(t, "Plant", c + new Vector3(0f, FatehPodium + FatehH + 2.2f, 0f), topR * 0.72f, topR * 0.72f * FatehZS, 2.4f, cream);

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
