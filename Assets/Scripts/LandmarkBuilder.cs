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

    // ---------- the oval banded glass tower ----------

    const float TowerH = 92f;
    const float TowerR = 19f;
    const float TowerZS = 0.80f;   // oval footprint: narrower front to back

    static float Egg(float t)
    {
        return Mathf.Sin(Mathf.PI * (0.12f + 0.78f * t));
    }

    public static void FatehTower(Transform p, Vector3 c)
    {
        var root2 = new GameObject("FatehTower");
        root2.transform.SetParent(p, false);
        root2.transform.position = c;
        var t = root2.transform;

        var cream = MatLib.Cream;
        var teal = MatLib.TealGlass;
        var darkGlass = MatLib.Glass;

        // podium: wide low base with dark blue glass and a white curved skirt
        CityBuilder.Box(t, "Podium", c + new Vector3(0f, 6f, 0f), new Vector3(50f, 12f, 40f), darkGlass);
        Ellipse(t, "Skirt", c + new Vector3(0f, 1.6f, 0f), 30f, 25f, 3.2f, cream);
        Ellipse(t, "PodiumCap", c + new Vector3(0f, 12.2f, 0f), 26f, 21f, 1.2f, cream);

        // the egg: 15 banded storeys, cream parapet ring then teal glass strip
        const int N = 15;
        for (int i = 0; i < N; i++)
        {
            float t0 = (float)i / N;
            float t1 = (float)(i + 1) / N;
            float y0 = 12f + t0 * TowerH;
            float y1 = 12f + t1 * TowerH;
            float rm = Egg((t0 + t1) * 0.5f) * TowerR;

            Ellipse(t, "GlassBand", new Vector3(c.x, (y0 + y1) * 0.5f, c.z),
                rm * 0.97f, rm * 0.97f * TowerZS, (y1 - y0) * 0.70f, teal);
            Ellipse(t, "Parapet", new Vector3(c.x, y1 - (y1 - y0) * 0.15f, c.z),
                rm * 1.02f, rm * 1.02f * TowerZS, (y1 - y0) * 0.30f, cream);

            // dark recessed vertical slot on the front face, following the curve
            CityBuilder.Box(t, "Slot", new Vector3(c.x, (y0 + y1) * 0.5f, c.z + rm * TowerZS * 0.95f),
                new Vector3(2.4f, (y1 - y0) * 0.85f, 1.4f), darkGlass);
        }

        // crown: dark glazed drum, white cap, finial
        float topY = 12f + TowerH;
        float rt = Egg(1f) * TowerR;
        Ellipse(t, "CrownGlass", new Vector3(c.x, topY + 3f, c.z), rt * 1.02f, rt * 1.02f * TowerZS, 6f, darkGlass);
        var cap = CityBuilder.MeshObj(t, "Cap", MeshUtil.Dome(rt * 1.05f, 6.5f, 24, 6),
            new Vector3(c.x, topY + 6f, c.z), cream, Quaternion.identity);
        cap.transform.localScale = new Vector3(1f, 1f, TowerZS);
        Ellipse(t, "Finial", new Vector3(c.x, topY + 13f, c.z), 0.7f, 0.7f, 3.5f, cream);

        // white crescent hall wrapping the podium
        float cr = 38f;
        for (int i = 0; i < 15; i++)
        {
            float a = Mathf.Lerp(200f, 340f, i / 14f) * Mathf.Deg2Rad;
            var pos = c + new Vector3(Mathf.Cos(a) * cr, 5.5f, Mathf.Sin(a) * cr);
            var rot = Quaternion.Euler(0f, -Mathf.Rad2Deg * a + 90f, 0f);
            CityBuilder.Box(t, "Crescent", pos, new Vector3(4.2f, 11f, 15f), cream, rot);
        }

        // circular ribbed hall beside the tower
        var drum = c + new Vector3(-52f, 0f, 6f);
        Ellipse(t, "DrumHall", drum + new Vector3(0f, 5f, 0f), 13f, 13f, 10f, MatLib.Concrete);
        Ellipse(t, "DrumRoof", drum + new Vector3(0f, 10.4f, 0f), 14f, 14f, 1.2f, cream);
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * Mathf.PI * 2f;
            var lo = drum + new Vector3(Mathf.Cos(a) * 13.2f, 0.4f, Mathf.Sin(a) * 13.2f);
            var hi = drum + new Vector3(Mathf.Cos(a) * 13.2f, 9.6f, Mathf.Sin(a) * 13.2f);
            Strut(t, "Rib", lo, hi, 0.7f, cream);
        }

        // roundabout in front of the tower, with a planted centre
        var ra = c + new Vector3(0f, 0f, 58f);
        Ellipse(t, "RoundKerb", ra + new Vector3(0f, 0.15f, 0f), 17f, 17f, 0.3f, MatLib.Concrete);
        Ellipse(t, "RoundGarden", ra + new Vector3(0f, 0.35f, 0f), 15f, 15f, 0.4f, MatLib.Greenery);
        Ellipse(t, "Pool", ra + new Vector3(9f, 0.4f, 0f), 3.5f, 3.5f, 0.5f, MatLib.Water);
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f;
            CityBuilder.Palm(ra + new Vector3(Mathf.Cos(a) * 12f, 0.4f, Mathf.Sin(a) * 12f), Random.Range(0.8f, 1.1f));
        }

        // low white porticoed hall on the far side of the roundabout
        var hall = c + new Vector3(0f, 0f, -56f);
        CityBuilder.Box(t, "Hall", hall + new Vector3(0f, 5f, 0f), new Vector3(34f, 10f, 20f), cream);
        CityBuilder.Box(t, "HallRoof", hall + new Vector3(0f, 10.6f, 0f), new Vector3(38f, 1.2f, 24f), cream);
        for (int i = 0; i < 8; i++)
        {
            float x = -14f + i * 4f;
            Ellipse(t, "Column", hall + new Vector3(x, 5f, 9.6f), 0.5f, 0.5f, 10f, MatLib.White);
        }
    }

    // ---------- riverside institutional complex ----------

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
