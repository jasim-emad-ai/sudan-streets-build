using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the real Khartoum street grid and building footprints from the
// OpenStreetMap extract baked into Resources/city.txt.
// Data (c) OpenStreetMap contributors, ODbL 1.0.
public static class OSMBuilder
{
    public struct Road { public int width; public Vector2[] pts; }
    public struct Bld { public float h; public Vector2[] pts; }

    struct Box2 { public float minX, minZ, maxX, maxZ, h; }

    const float Cell = 40f;

    static bool loaded;
    static readonly List<Road> roads = new List<Road>();
    static readonly List<Bld> blds = new List<Bld>();
    static readonly List<Vector2> bldC = new List<Vector2>();
    static readonly List<Box2> boxes = new List<Box2>();
    static readonly List<Vector3> nodes = new List<Vector3>();
    static readonly List<int> nodeW = new List<int>();
    static readonly List<int> nodeWay = new List<int>();
    static bool[] wayReach;
    static Vector3 originW;
    static readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
    static bool ready;

    static long Key(int cx, int cz) { return ((long)cx << 32) ^ (uint)cz; }

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        var ta = Resources.Load<TextAsset>("city");
        if (ta == null) { Debug.LogWarning("OSM: Resources/city.txt missing"); return; }
        var lines = ta.text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length < 4) continue;
            var parts = line.Split(' ');
            if (parts[0] == "R")
            {
                var r = new Road();
                r.width = int.Parse(parts[1], CultureInfo.InvariantCulture);
                r.pts = ReadPts(parts, 2);
                if (r.pts.Length >= 2) roads.Add(r);
            }
            else if (parts[0] == "B")
            {
                var b = new Bld();
                b.h = float.Parse(parts[1], CultureInfo.InvariantCulture);
                b.pts = ReadPts(parts, 2);
                if (b.pts.Length >= 3) blds.Add(b);
            }
        }
        Debug.Log("OSM: " + roads.Count + " roads, " + blds.Count + " buildings");
        DiagRoads = roads.Count; DiagBuildings = blds.Count;
    }

    static Vector2[] ReadPts(string[] parts, int from)
    {
        var list = new Vector2[parts.Length - from];
        for (int i = from; i < parts.Length; i++)
        {
            var xz = parts[i].Split(',');
            if (xz.Length != 2) continue;
            list[i - from] = new Vector2(
                float.Parse(xz[0], CultureInfo.InvariantCulture),
                float.Parse(xz[1], CultureInfo.InvariantCulture));
        }
        return list;
    }

    public static void Build(Transform parent, Vector3 origin)
    {
        Load();
        if (roads.Count == 0 && blds.Count == 0) return;

        // one centroid per footprint, so the spawn search can tell a real street
        // from a road running across open ground
        bldC.Clear();
        for (int i = 0; i < blds.Count; i++)
        {
            var pts = blds[i].pts;
            float sx = 0f, sz = 0f;
            for (int k = 0; k < pts.Length; k++) { sx += pts[k].x; sz += pts[k].y; }
            bldC.Add(new Vector2(sx / Mathf.Max(1, pts.Length), sz / Mathf.Max(1, pts.Length)));
        }

        // Start the player where the city is thickest: the wide-road node with the most
        // buildings around it, so the first frame is a street between buildings and not
        // the empty ground near the river. Everything is shifted so that node sits at
        // the world origin.
        var dense = FindDenseSpawn();
        origin = origin - new Vector3(dense.x, 0f, dense.y);

        {
            float mnx = float.MaxValue, mxx = float.MinValue, mnz = float.MaxValue, mxz = float.MinValue;
            for (int i = 0; i < roads.Count; i++)
                for (int k = 0; k < roads[i].pts.Length; k++)
                {
                    var q = roads[i].pts[k];
                    if (q.x < mnx) mnx = q.x; if (q.x > mxx) mxx = q.x;
                    if (q.y < mnz) mnz = q.y; if (q.y > mxz) mxz = q.y;
                }
            DistrictMinX = mnx + origin.x; DistrictMaxX = mxx + origin.x;
            DistrictMinZ = mnz + origin.z; DistrictMaxZ = mxz + origin.z;
            Debug.Log("DISTRICT x=" + Mathf.RoundToInt(DistrictMinX) + ".." + Mathf.RoundToInt(DistrictMaxX)
                      + " z=" + Mathf.RoundToInt(DistrictMinZ) + ".." + Mathf.RoundToInt(DistrictMaxZ));
        }

        var g = new GameObject("OSMCity");
        g.transform.SetParent(parent, false);
        g.transform.position = origin;
        originW = origin;

        // compacted earth, not open desert: everywhere in the district the
        // surface is street, pavement or building
        var groundMat = new Material(MatLib.Ground);
        // compacted earth with grit and tyre marks, not a flat desert: the ground between
        // the asphalt and the buildings is most of what the eye sees from the car
        // Khartoum is a city at the meeting of the two Niles, not open desert: the
        // ground between the asphalt and the buildings is packed earth and grit in the
        // city's own grey-brown, and the sand stays at the far edge of the map
        var gtex = ProcTex.Noise(256, new Color(0.31f, 0.29f, 0.26f), new Color(0.50f, 0.48f, 0.43f), 12f, 11, 1.5f);
        gtex.wrapMode = TextureWrapMode.Repeat;
        gtex.filterMode = FilterMode.Bilinear;
        groundMat.mainTexture = gtex;
        groundMat.mainTextureScale = new Vector2(120f, 120f);
        groundMat.color = new Color(0.86f, 0.85f, 0.80f);
        groundMat.renderQueue = 1990;
        var ground = CityBuilder.Box(g.transform, "OSMGround", origin + new Vector3(0f, -2.55f, 0f),
            new Vector3(3200f, 1.2f, 3200f), groundMat);
        ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        BuildRoadMask();
        Roads(g.transform, origin);
        // every road vertex, in world space, so missions can put a marker on the street
        nodes.Clear();
        nodeW.Clear();
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            for (int k = 0; k < r.pts.Length; k++)
            {
                nodes.Add(origin + new Vector3(r.pts[k].x, 0.13f, r.pts[k].y));
                nodeW.Add(r.width);
                nodeWay.Add(i);
            }
        }
        // real kit buildings on the footprints near the spawn, then the extruded boxes
        // for everything further out: the near city reads like a street, the far city
        // stays cheap
        KitBuildings(g.transform, origin);
        Buildings(g.transform, origin);
        Walls(g.transform, origin);
        // the street network is complete now, so the junction, the landmark and the
        // market can query it (NearestRoadPoint refuses to answer before this)
        ready = true;
        Water(g.transform, origin);
        BankTrees(g.transform, origin);
        Markings(g.transform, origin);
        Bridges(g.transform, origin);
        Corniche(g.transform, origin);
        JunctionDressing(g.transform, origin);
        Landmarks(g.transform, origin);
        Market(g.transform, origin);
    }

    // A random point on the street network between minD and maxD from 'near'.
    // Street vertices only, and never inside a building footprint.
    public static bool TryRoadPoint(Vector3 near, float minD, float maxD, ref Vector3 result, System.Random rng,
                                    float preferBearing = -999f)
    {
        if (!ready || nodes.Count == 0) return false;
        int start = rng.Next(nodes.Count);
        int found = 0;
        float bestScore = float.MaxValue;
        Vector3 best = result;
        for (int n = 0; n < nodes.Count; n++)
        {
            var p = nodes[(start + n * 7) % nodes.Count];
            float dx = p.x - near.x, dz = p.z - near.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < minD || d > maxD) continue;
            if (Blocked(p)) continue;
            int idx = (start + n * 7) % nodes.Count;
            if (wayReach != null && !wayReach[nodeWay[idx]]) continue;
            if (nodeW[idx] < 10 && found < 25) continue;

            float score;
            if (preferBearing > -900f)
                score = Mathf.Abs(Mathf.DeltaAngle(preferBearing, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg));
            else
                score = (float)rng.NextDouble() * 1000f;   // scatter, do not take the first hit
            if (score < bestScore) { bestScore = score; best = p; }
            found++;
            if (found >= 60) break;
        }
        if (found == 0) return false;
        result = best;
        return true;
    }

    // Which streets are reachable from a point by following connected ways. A job
    // beacon picked by straight-line distance can sit on the far side of a block with
    // no road between, which is what kept putting jobs behind walls.
    // World-space polylines for the navigation graph, from the same OSM ways the city
    // is built from. The extract does not carry oneway tags this far, so every street
    // is two-way here.
    public static void BuildRoadPolylines(List<RoadPolyline> outList, float maxRadius = 0f)
    {
        if (outList == null) return;
        outList.Clear();
        if (roads.Count == 0) Load();
        float r2 = maxRadius > 0f ? maxRadius * maxRadius : 0f;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            if (r.pts == null || r.pts.Length < 2) continue;
            var pts = new Vector3[r.pts.Length];
            bool keep = maxRadius <= 0f;
            for (int k = 0; k < r.pts.Length; k++)
            {
                pts[k] = originW + new Vector3(r.pts[k].x, 0f, r.pts[k].y);
                if (!keep)
                {
                    float dx = pts[k].x - originW.x, dz = pts[k].z - originW.z;
                    if (dx * dx + dz * dz < r2) keep = true;
                }
            }
            if (!keep) continue;
            var poly = new RoadPolyline();
            poly.points = pts;
            poly.width = Mathf.Clamp(r.width, 4f, 12f);
            poly.oneWay = false;
            outList.Add(poly);
        }
    }

    // World-space street segments around a point, for the map layer. The map has to
    // show the streets the car is actually on, so it reads the same polylines the
    // city is built from.
    public static void NearbySegments(Vector3 world, float radius, List<Vector3[]> outList, int max = 500)
    {
        if (outList == null) return;
        outList.Clear();
        if (roads.Count == 0) return;
        float r2 = radius * radius;
        for (int i = 0; i < roads.Count; i++)
        {
            var p = roads[i].pts;
            for (int k = 0; k < p.Length - 1; k++)
            {
                Vector3 a = originW + new Vector3(p[k].x, 0f, p[k].y);
                Vector3 b = originW + new Vector3(p[k + 1].x, 0f, p[k + 1].y);
                if ((a - world).sqrMagnitude > r2 && (b - world).sqrMagnitude > r2) continue;
                outList.Add(new[] { a, b });
                if (outList.Count >= max) return;
            }
        }
    }

    public static void BuildReachability(Vector3 worldFrom)
    {
        int n = roads.Count;
        wayReach = new bool[n];
        if (n == 0) return;
        Vector3 from = worldFrom - originW;
        int start = -1; float bd = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var r = roads[i];
            for (int k = 0; k < r.pts.Length; k++)
            {
                float dx = r.pts[k].x - from.x, dz = r.pts[k].y - from.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; start = i; }
            }
        }
        if (start < 0) return;

        var queue = new Queue<int>();
        wayReach[start] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            for (int j = 0; j < n; j++)
            {
                if (wayReach[j]) continue;
                if (!WaysTouch(roads[i], roads[j], 20f)) continue;
                wayReach[j] = true;
                queue.Enqueue(j);
            }
        }
    }

    static bool WaysTouch(Road a, Road b, float tol)
    {
        if (a.pts.Length < 2 || b.pts.Length < 2) return false;
        float t2 = tol * tol;
        for (int i = 0; i < a.pts.Length; i += a.pts.Length - 1)
            for (int j = 0; j < b.pts.Length; j += b.pts.Length - 1)
            {
                float dx = a.pts[i].x - b.pts[j].x, dz = a.pts[i].y - b.pts[j].y;
                if (dx * dx + dz * dz < t2) return true;
            }
        return false;
    }

    // nearest point on the street network, with the direction of the street there
    public static bool NearestRoadPoint(Vector3 p, out Vector3 pos, out Vector3 dir, float minDist = 0f)
    {
        pos = p; dir = Vector3.forward;
        if (!ready || nodes.Count == 0) return false;
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            float dx = nodes[i].x - p.x, dz = nodes[i].z - p.z;
            float d = dx * dx + dz * dz;
            if (d < bd) { bd = d; best = i; }
        }
        // prefer a wide carriageway, measured from the nearest node: the hint can be
        // hundreds of metres outside the district, so a window around it finds nothing
        if (best >= 0)
        {
            Vector3 np = nodes[best];
            int wide2 = -1; int widest = 0; float wd2 = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].x - np.x, dz = nodes[i].z - np.z;
                float d = dx * dx + dz * dz;
                if (d > 40000f) continue;
                if (nodeW[i] > widest || (nodeW[i] == widest && d < wd2))
                {
                    widest = nodeW[i]; wd2 = d; wide2 = i;
                }
            }
            if (wide2 >= 0 && nodeW[wide2] >= 7) best = wide2;
        }

        // when unsticking a car, land it somewhere it can drive out of: skip the
        // spot it is already stuck on
        if (minDist > 0f && best >= 0 && bd < minDist * minDist)
        {
            int away = -1; float ad = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].x - p.x, dz = nodes[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < minDist * minDist || d > 6400f) continue;
                if (d < ad) { ad = d; away = i; }
            }
            if (away >= 0) best = away;
        }
        if (best < 0) return false;
        pos = nodes[best];

        int nb = -1; float nd = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i == best) continue;
            float dx = nodes[i].x - pos.x, dz = nodes[i].z - pos.z;
            float d = dx * dx + dz * dz;
            if (d < nd && d < 3600f) { nd = d; nb = i; }
        }
        if (nb >= 0)
        {
            var v = nodes[nb] - pos; v.y = 0f;
            if (v.sqrMagnitude > 0.01f) dir = v.normalized;
        }
        return true;
    }

    // a road point where a car can actually stand and drive away: clear of every
    // building and wall box, with clearance ahead along the street
    public static bool ClearRoadPoint(Vector3 p, out Vector3 pos, out Vector3 dir)
    {
        pos = p; dir = Vector3.forward;
        if (!ready || nodes.Count == 0) return false;
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            float dx = n.x - p.x, dz = n.z - p.z;
            float d = dx * dx + dz * dz;
            if (d < 400f || d > 10000f) continue;          // between 20 m and 100 m away
            if (Overlaps(n, 1.8f, 2.8f)) continue;          // the car would clip a building or wall
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0) return false;
        Vector3 tmp, dd;
        if (!NearestRoadPoint(nodes[best], out tmp, out dd)) return false;
        if (Overlaps(tmp + dd * 8f, 1.8f, 2.8f)) return false;   // the way ahead must be clear too
        pos = tmp; dir = dd;
        return true;
    }

    // put the car on the widest carriageway nearby, facing along it: the arterials
    // are where the game lives, the alleys are scenery


    // true when the point is on a carriageway (the strip the road mesh draws)
    public static bool OnCarriageway(Vector3 w)
    {
        if (!ready) return true;
        Vector2 q = new Vector2(w.x - originW.x, w.z - originW.z);
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            float hw = r.width * 0.5f - 0.35f;
            float ext = r.width * 0.3f;
            for (int k = 0; k < r.pts.Length - 1; k++)
            {
                Vector2 a = r.pts[k], b = r.pts[k + 1];
                Vector2 ab = b - a;
                float len = ab.magnitude;
                if (len < 0.5f) continue;
                Vector2 d = ab / len;
                Vector2 aq = q - a;
                float along = Vector2.Dot(aq, d);
                if (along < -ext || along > len + ext) continue;
                float across = Mathf.Abs(aq.x * d.y - aq.y * d.x);
                if (across < hw) return true;
            }
        }
        return false;
    }

    // startup log: how far the given world point is from the nearest road centreline
    public static void DebugAt(Vector3 w)
    {
        Vector2 q = new Vector2(w.x - originW.x, w.z - originW.z);
        float best = float.MaxValue; int bw = 0; int near = 0;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            for (int k = 0; k < r.pts.Length - 1; k++)
            {
                Vector2 a = r.pts[k], b = r.pts[k + 1];
                Vector2 ab = b - a;
                float l2 = ab.sqrMagnitude;
                float u = l2 > 0.0001f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2) : 0f;
                float d = (a + ab * u - q).magnitude;
                if (d < 25f) near++;
                if (d < best) { best = d; bw = r.width; }
            }
        }
        Debug.Log("SPAWNROAD local=" + q + " nearestRoadDist=" + best + " width=" + bw + " segmentsWithin25m=" + near
                  + " originW=" + originW + " ready=" + ready);
    }

    public static bool SpawnOnRoad(Vector3 near, out Vector3 pos, out Quaternion rot)
    {
        pos = near; rot = Quaternion.identity;
        if (!ready || nodes.Count == 0) return false;

        // A wide road is not automatically a street: the widest carriageway in this
        // extract runs across open ground at the edge of the district. Score every
        // wide node by how many buildings stand within 150 m of it and start on the
        // busiest one, so the player opens the game on a proper street.
        const float radius = 150f;
        float r2 = radius * radius;
        int best = -1;
        int bestScore = -1;
        float bestD = float.MaxValue;
        const float nearR = 260f;   // the kit-built streets; outside this the city is plain boxes
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodeW[i] < 9) continue;
            float nx = nodes[i].x - near.x, nz = nodes[i].z - near.z;
            if (nx * nx + nz * nz > nearR * nearR) continue;
            Vector2 lp = new Vector2(nodes[i].x - originW.x, nodes[i].z - originW.z);
            int count = 0;
            for (int k = 0; k < bldC.Count; k++)
            {
                float dx = bldC[k].x - lp.x, dz = bldC[k].y - lp.y;
                if (dx * dx + dz * dz < r2) count++;
            }
            if (count == 0) continue;
            int score = count * 100 + nodeW[i];
            float dx2 = nodes[i].x - near.x, dz2 = nodes[i].z - near.z;
            float d = dx2 * dx2 + dz2 * dz2;
            if (score > bestScore || (score == bestScore && d < bestD))
            {
                bestScore = score; bestD = d; best = i;
            }
        }
        if (best < 0)
        {
            int bestW = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].x - near.x, dz = nodes[i].z - near.z;
                float d = dx * dx + dz * dz;
                if (d > 4000000f) continue;
                if (nodeW[i] > bestW || (nodeW[i] == bestW && d < bestD))
                {
                    bestW = nodeW[i]; bestD = d; best = i;
                }
            }
        }
        if (best < 0) return false;

        Vector3 dir;
        Vector3 p2;
        if (!NearestRoadPoint(nodes[best], out p2, out dir)) return false;
        pos = p2;
        rot = Quaternion.LookRotation(dir, Vector3.up);
        return true;
    }

    // ---- courtyard walls --------------------------------------------------
    // In Khartoum the gaps between buildings are plots behind low walls, not
    // open ground. Each footprint gets a walled yard with a gate on the side
    // that faces a street, and the odd shed inside it.
    static bool[] roadMask;
    static int maskN, maskRows;
    const float MaskCell = 4f;
    static float MaskX0 = -720f, MaskZ0 = -720f;

    static void BuildRoadMask()
    {
        float mnx = float.MaxValue, mxx = float.MinValue, mnz = float.MaxValue, mxz = float.MinValue;
        for (int i = 0; i < roads.Count; i++)
            for (int k = 0; k < roads[i].pts.Length; k++)
            {
                var q = roads[i].pts[k];
                if (q.x < mnx) mnx = q.x; if (q.x > mxx) mxx = q.x;
                if (q.y < mnz) mnz = q.y; if (q.y > mxz) mxz = q.y;
            }
        MaskX0 = mnx - 30f; MaskZ0 = mnz - 30f;
        maskN = Mathf.CeilToInt((mxx - mnx + 60f) / MaskCell);
        maskRows = Mathf.CeilToInt((mxz - mnz + 60f) / MaskCell);
        roadMask = new bool[maskN * maskRows];
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            float pad = DrawWidth(r) * 0.5f + 0.4f;
            int cells = Mathf.CeilToInt(pad / MaskCell);
            for (int s = 0; s < r.pts.Length - 1; s++)
            {
                Vector2 a = r.pts[s], b = r.pts[s + 1];
                int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 1.5f));
                for (int k = 0; k <= steps; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)steps);
                    int cx = Mathf.FloorToInt((p.x - MaskX0) / MaskCell);
                    int cz = Mathf.FloorToInt((p.y - MaskZ0) / MaskCell);
                    for (int dz = -cells; dz <= cells; dz++)
                        for (int dx = -cells; dx <= cells; dx++)
                        {
                            int gx = cx + dx, gz = cz + dz;
                            if (gx < 0 || gz < 0 || gx >= maskN || gz >= maskRows) continue;
                            roadMask[gz * maskN + gx] = true;
                        }
                }
            }
        }
    }

    static bool OnRoad(float x, float z)
    {
        if (roadMask == null) return false;
        int gx = Mathf.FloorToInt((x - MaskX0) / MaskCell);
        int gz = Mathf.FloorToInt((z - MaskZ0) / MaskCell);
        if (gx < 0 || gz < 0 || gx >= maskN || gz >= maskRows) return true;
        return roadMask[gz * maskN + gx];
    }

    // axis-aligned box, appended to a shared mesh buffer
    static void AddBox(List<Vector3> v, List<int> t, List<Vector2> uv,
                       float cx, float cz, float sx, float sz, float h, float y0)
    {
        float x0 = cx - sx * 0.5f, x1 = cx + sx * 0.5f;
        float z0 = cz - sz * 0.5f, z1 = cz + sz * 0.5f;
        float y1 = y0 + h;
        int i0 = v.Count;
        v.Add(new Vector3(x0, y0, z0)); v.Add(new Vector3(x1, y0, z0));
        v.Add(new Vector3(x1, y0, z1)); v.Add(new Vector3(x0, y0, z1));
        v.Add(new Vector3(x0, y1, z0)); v.Add(new Vector3(x1, y1, z0));
        v.Add(new Vector3(x1, y1, z1)); v.Add(new Vector3(x0, y1, z1));
        for (int k = 0; k < 8; k++) uv.Add(new Vector2(v[i0 + k].x * 0.25f, v[i0 + k].z * 0.25f));
        int[] tri =
        {
            6,5,4, 7,6,4,      // top
            1,2,0, 2,3,0,      // bottom
            5,1,0, 4,5,0,      // -z
            2,6,3, 6,7,3,      // +z
            7,4,0, 3,7,0,      // -x
            6,2,1, 5,6,1       // +x
        };
        for (int k = 0; k < tri.Length; k++) t.Add(i0 + tri[k]);
    }

    static float[] bx0, bz0, bx1, bz1;

    static void BuildingBoxes()
    {
        int n = blds.Count;
        bx0 = new float[n]; bz0 = new float[n]; bx1 = new float[n]; bz1 = new float[n];
        for (int i = 0; i < n; i++)
        {
            var o = blds[i];
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int k = 0; k < o.pts.Length; k++)
            {
                x0 = Mathf.Min(x0, o.pts[k].x); x1 = Mathf.Max(x1, o.pts[k].x);
                z0 = Mathf.Min(z0, o.pts[k].y); z1 = Mathf.Max(z1, o.pts[k].y);
            }
            bx0[i] = x0; bx1[i] = x1; bz0[i] = z0; bz1[i] = z1;
        }
    }

    static bool OverlapsOther(float x0, float z0, float x1, float z1, int self)
    {
        if (bx0 == null) return false;
        for (int j = 0; j < bx0.Length; j++)
        {
            if (j == self) continue;
            if (x0 < bx1[j] && x1 > bx0[j] && z0 < bz1[j] && z1 > bz0[j]) return true;
        }
        return false;
    }

    static void Walls(Transform parent, Vector3 origin)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        const float pad = 5.0f, wallH = 2.5f, th = 0.34f, gate = 3.8f;
        BuildingBoxes();

        for (int i = 0; i < blds.Count; i++)
        {
            float px0 = bx0[i] - pad, px1 = bx1[i] + pad, pz0 = bz0[i] - pad, pz1 = bz1[i] + pad;
            if (px1 - px0 < 7f || pz1 - pz0 < 7f) continue;
            if (OverlapsOther(px0, pz0, px1, pz1, i)) continue;

            float cx = (px0 + px1) * 0.5f, cz = (pz0 + pz1) * 0.5f;
            float ox = origin.x, oz = origin.z;

            // the side that faces a street gets the gate
            int gateSide = -1;
            for (int side = 0; side < 4; side++)
            {
                float mx = side < 2 ? cx : (side == 2 ? px0 - 1.4f : px1 + 1.4f);
                float mz = side == 0 ? pz0 - 1.4f : (side == 1 ? pz1 + 1.4f : cz);
                if (OnRoad(mx, mz)) { gateSide = side; break; }
            }

            for (int side = 0; side < 4; side++)
            {
                bool horizontal = side < 2;
                float z = side == 0 ? pz0 : pz1;
                float x = side == 2 ? px0 : px1;
                if (horizontal ? OnRoad(cx, z) : OnRoad(x, cz)) continue;

                float a0, a1;
                if (horizontal) { a0 = px0; a1 = px1; } else { a0 = pz0; a1 = pz1; }

                bool gated = side == gateSide;
                float mid = (a0 + a1) * 0.5f;
                for (int run = 0; run < (gated ? 2 : 1); run++)
                {
                    float r0 = a0, r1 = a1;
                    if (gated)
                    {
                        if (run == 0) r1 = mid - gate * 0.5f;
                        else r0 = mid + gate * 0.5f;
                    }
                    if (r1 - r0 < 0.6f) continue;
                    float rc = (r0 + r1) * 0.5f, rl = r1 - r0;

                    if (horizontal)
                    {
                        AddBox(v, t, uv, rc, z, rl, th, wallH, 0.02f);
                        AddWallBox(r0 + ox, z + oz - th * 0.5f, r1 + ox, z + oz + th * 0.5f, wallH);
                    }
                    else
                    {
                        AddBox(v, t, uv, x, rc, th, rl, wallH, 0.02f);
                        AddWallBox(x + ox - th * 0.5f, r0 + oz, x + ox + th * 0.5f, r1 + oz, wallH);
                    }
                }
            }

            // the odd shed inside the yard
            if (i % 4 == 0)
            {
                float sx = px0 + 2.8f, sz = pz0 + 3.2f;
                if (!OnRoad(sx, sz))
                {
                    AddBox(v, t, uv, sx, sz, 3.2f, 4.0f, 2.6f, 0.02f);
                    AddWallBox(sx + ox - 1.6f, sz + oz - 2f, sx + ox + 1.6f, sz + oz + 2f, 2.6f);
                }
            }
        }

        MeshObj(parent, "OSMWalls", v, t, uv, MatLib.Concrete, ShadowCastingMode.On);
    }

    static void AddWallBox(float x0, float z0, float x1, float z1, float h)
    {
        var b = new Box2();
        b.minX = x0; b.maxX = x1; b.minZ = z0; b.maxZ = z1; b.h = h;
        int idx = boxes.Count;
        boxes.Add(b);
        int cx = Mathf.FloorToInt((x0 + x1) * 0.5f / Cell);
        int cz = Mathf.FloorToInt((z0 + z1) * 0.5f / Cell);
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                long k = Key(cx + dx, cz + dz);
                List<int> list;
                if (!grid.TryGetValue(k, out list)) { list = new List<int>(); grid[k] = list; }
                list.Add(idx);
            }
    }

    static Material Textured(string resourceName, Material basis)
    {
        var m = new Material(basis);
        m.renderQueue = 2010;
        var tex = Resources.Load<Texture2D>("Textures/" + resourceName);
        if (tex != null) { tex.wrapMode = TextureWrapMode.Repeat; m.mainTexture = tex; }
        return m;
    }

    // OSM width tags in this extract run wide (many default to 11 m). Drawn a little
    // narrower so the street reads like a Khartoum street and not a runway.
    static float DrawWidth(Road r)
    {
        float w = r.width;
        if (w > 9f) w = 9f;
        if (w < 5f) w = 5f;
        return w;
    }

    static void Roads(Transform parent, Vector3 origin)
    {
        var rv = new List<Vector3>(); var rt = new List<int>(); var ru = new List<Vector2>();
        var wv = new List<Vector3>(); var wt = new List<int>(); var wu = new List<Vector2>();

        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            float hw = DrawWidth(r) * 0.5f;
            // the carriageway, mitred at every node and filled with a disc there, so a
            // junction has no wedge of bare ground between two roads
            Thick(rv, rt, ru, r.pts, 0f, hw, 0.10f, true, 0f, 0f);
            // a raised pavement with a kerb face: the step is what makes it read as a
            // walk instead of more ground
            Thick(wv, wt, wu, r.pts, hw + 1.3f, 1.3f, 0.20f, false, 9f, 0.10f, i);
            Thick(wv, wt, wu, r.pts, -(hw + 1.3f), 1.3f, 0.20f, false, 9f, 0.10f, i);
        }
        MeshObj(parent, "OSMRoads", rv, rt, ru, Textured("asphalt", MatLib.Asphalt), ShadowCastingMode.Off);
        var walkMat = new Material(MatLib.Concrete);
        walkMat.color = new Color(0.44f, 0.44f, 0.43f);
        walkMat.renderQueue = 2010;
        MeshObj(parent, "OSMWalks", wv, wt, wu, walkMat, ShadowCastingMode.Off);
    }

    // A polyline drawn as a solid band: mitred joints along the way, and (for the
    // carriageway) a disc at each node so two ways meeting at an angle leave no gap.
    static void Thick(List<Vector3> v, List<int> t, List<Vector2> uv, Vector2[] p,
                      float centreOff, float halfWidth, float y, bool discs, float maxSeg = 0f,
                      float kerbH = 0f, int ownRoad = -1)
    {
        int n = p.Length;
        if (n < 2) return;
        var dirs = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 d;
            if (i == 0) d = p[1] - p[0];
            else if (i == n - 1) d = p[n - 1] - p[n - 2];
            else d = p[i + 1] - p[i - 1];
            if (d.sqrMagnitude < 0.000001f) d = Vector2.right;
            dirs[i] = d.normalized;
        }
        for (int i = 0; i < n - 1; i++)
        {
            Vector2 n0 = new Vector2(-dirs[i].y, dirs[i].x);
            Vector2 n1 = new Vector2(-dirs[i + 1].y, dirs[i + 1].x);
            // a long straight run is cut into short pieces so the pavement can stop
            // where it would otherwise run straight across another street's asphalt
            int pieces = maxSeg > 0f ? Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(p[i], p[i + 1]) / maxSeg), 1, 24) : 1;
            for (int pc = 0; pc < pieces; pc++)
            {
            float t0 = pc / (float)pieces, t1 = (pc + 1) / (float)pieces;
            Vector2 q0 = Vector2.Lerp(p[i], p[i + 1], t0), q1 = Vector2.Lerp(p[i], p[i + 1], t1);
            Vector2 a0 = q0 + n0 * (centreOff - halfWidth), b0 = q0 + n0 * (centreOff + halfWidth);
            Vector2 a1 = q1 + n1 * (centreOff - halfWidth), b1 = q1 + n1 * (centreOff + halfWidth);
            if (maxSeg > 0f)
            {
                float mx = (a0.x + b0.x + a1.x + b1.x) * 0.25f;
                float mz = (a0.y + b0.y + a1.y + b1.y) * 0.25f;
                if (ownRoad >= 0 && NearOtherRoad(new Vector2(mx, mz), ownRoad, 0.3f)) continue;
            }
            int i0 = v.Count;
            v.Add(new Vector3(a0.x, y, a0.y));
            v.Add(new Vector3(b0.x, y, b0.y));
            v.Add(new Vector3(b1.x, y, b1.y));
            v.Add(new Vector3(a1.x, y, a1.y));
            float u0 = (p[i].x + p[i].y) * 0.08f, u1 = (p[i + 1].x + p[i + 1].y) * 0.08f;
            uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u0, 1f));
            uv.Add(new Vector2(u1, 1f)); uv.Add(new Vector2(u1, 0f));
            t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0);
            t.Add(i0 + 2); t.Add(i0 + 3); t.Add(i0);
            if (kerbH > 0f)
            {
                float inner = centreOff > 0f ? centreOff - halfWidth : centreOff + halfWidth;
                Vector2 k0 = q0 + n0 * inner, k1 = q1 + n1 * inner;
                int j0 = v.Count;
                v.Add(new Vector3(k0.x, y, k0.y));
                v.Add(new Vector3(k0.x, y - kerbH, k0.y));
                v.Add(new Vector3(k1.x, y - kerbH, k1.y));
                v.Add(new Vector3(k1.x, y, k1.y));
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f));
                uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
                t.Add(j0); t.Add(j0 + 1); t.Add(j0 + 2);
                t.Add(j0); t.Add(j0 + 2); t.Add(j0 + 3);
            }
            }
        }
        if (!discs) return;
        for (int i = 0; i < n; i++) Disc(v, t, uv, p[i], halfWidth, y);
    }

    static void Disc(List<Vector3> v, List<int> t, List<Vector2> uv, Vector2 c, float r, float y)
    {
        const int seg = 10;
        int i0 = v.Count;
        v.Add(new Vector3(c.x, y, c.y));
        uv.Add(new Vector2(0.5f, 0.5f));
        for (int k = 0; k <= seg; k++)
        {
            float a = k * Mathf.PI * 2f / seg;
            v.Add(new Vector3(c.x + Mathf.Cos(a) * r, y, c.y + Mathf.Sin(a) * r));
            uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int k = 0; k < seg; k++)
        {
            t.Add(i0);
            t.Add(i0 + 2 + k);
            t.Add(i0 + 1 + k);
        }
    }

    static void Strip(List<Vector3> v, List<int> t, List<Vector2> uv, Vector2 a, Vector2 b, Vector2 n,
                      float centreOff, float halfWidth, float y, float len)
    {
        Vector2 lo = a + n * (centreOff - halfWidth), hi = b + n * (centreOff - halfWidth);
        Vector2 lo2 = a + n * (centreOff + halfWidth), hi2 = b + n * (centreOff + halfWidth);
        int i0 = v.Count;
        v.Add(new Vector3(lo.x, y, lo.y));
        v.Add(new Vector3(lo2.x, y, lo2.y));
        v.Add(new Vector3(hi2.x, y, hi2.y));
        v.Add(new Vector3(hi.x, y, hi.y));
        float u0 = (a.x + a.y) * 0.08f, u1 = u0 + len * 0.08f;
        uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u0, 1f));
        uv.Add(new Vector2(u1, 1f)); uv.Add(new Vector2(u1, 0f));
        t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0);
        t.Add(i0 + 2); t.Add(i0 + 3); t.Add(i0);
    }

    static GameObject MeshObj(Transform parent, string name, List<Vector3> v, List<int> t, List<Vector2> uv, Material mat, ShadowCastingMode shadows)
    {
        if (v.Count == 0) return null;
        var m = new Mesh();
        m.indexFormat = IndexFormat.UInt32;
        m.vertices = v.ToArray();
        m.uv = uv.ToArray();
        m.triangles = t.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows;
        Debug.Log("OSMMESH " + name + " verts=" + v.Count + " boundsCenter=" + m.bounds.center + " size=" + m.bounds.size + " y0=" + (v.Count > 0 ? v[0].y : 0f));
        return go;
    }

    static void Buildings(Transform parent, Vector3 origin)
    {
        // Khartoum is not one orange colour: four facade palettes, mixed by footprint
        // index, each with its own painted tile. Height varies with them too, so the
        // skyline breaks instead of running level along every street.
        var walls = new Color[] {
            new Color(0.90f, 0.88f, 0.82f),   // white
            new Color(0.86f, 0.76f, 0.60f),   // sand
            new Color(0.82f, 0.74f, 0.66f),   // beige
            new Color(0.72f, 0.78f, 0.80f)    // pale blue-grey
        };
        var mats = new Material[walls.Length];
        for (int b = 0; b < walls.Length; b++)
        {
            var m = new Material(MatLib.Wall(b % 4));
            m.renderQueue = 2010;
            var tex = ProcTex.Facade(128, 128, 4, 4, walls[b], 7 + b * 13, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            m.mainTexture = tex;
            mats[b] = m;
        }

        var heights = new float[blds.Count];
        for (int i = 0; i < blds.Count; i++)
        {
            var r = new System.Random(9001 + i * 37);
            float k = 0.75f + (float)r.NextDouble() * 0.6f;
            heights[i] = Mathf.Clamp(blds[i].h * k, 6.4f, 27f);
        }

        // collision first, once, whatever colour the building ends up
        for (int i = 0; i < blds.Count; i++)
        {
            var p = blds[i].pts;
            float h = heights[i];
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int k = 0; k < p.Length; k++)
            {
                minX = Mathf.Min(minX, p[k].x); maxX = Mathf.Max(maxX, p[k].x);
                minZ = Mathf.Min(minZ, p[k].y); maxZ = Mathf.Max(maxZ, p[k].y);
            }
            var bx = new Box2 {
                minX = minX + origin.x, maxX = maxX + origin.x,
                minZ = minZ + origin.z, maxZ = maxZ + origin.z, h = h };
            int idx = boxes.Count;
            boxes.Add(bx);
            int cx0 = Mathf.FloorToInt(bx.minX / Cell), cx1 = Mathf.FloorToInt(bx.maxX / Cell);
            int cz0 = Mathf.FloorToInt(bx.minZ / Cell), cz1 = Mathf.FloorToInt(bx.maxZ / Cell);
            for (int cx = cx0; cx <= cx1; cx++)
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    long k2 = Key(cx, cz);
                    List<int> list;
                    if (!grid.TryGetValue(k2, out list)) { list = new List<int>(); grid[k2] = list; }
                    list.Add(idx);
                }
        }

        int built = 0;
        for (int bkt = 0; bkt < mats.Length; bkt++)
        {
            var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
            for (int i = 0; i < blds.Count; i++)
            {
                if (i % mats.Length != bkt) continue;
                var b = blds[i];
                var p = b.pts;

                // a warehouse-sized slab on the river bank reads as a wall, not a
                // riverside. Test the footprint before anything is drawn.
                {
                    var mid = Vector2.zero;
                    for (int k = 0; k < p.Length; k++) mid += p[k];
                    mid /= Mathf.Max(1, p.Length);
                    float span = 0f;
                    for (int k = 0; k < p.Length; k++)
                        span = Mathf.Max(span, (p[(k + 1) % p.Length] - p[k]).magnitude);
                    if (span > 20f || b.h > 40f)
                    {
                        bool shore = IsWaterLocal(mid.x, mid.y);
                        for (int k = 0; k < p.Length && !shore; k++)
                            if (IsWaterLocal(p[k].x, p[k].y)) shore = true;
                        for (int a = 0; a < 8 && !shore; a++)
                        {
                            float ang = a * Mathf.PI / 4f;
                            if (IsWaterLocal(mid.x + Mathf.Cos(ang) * 60f, mid.y + Mathf.Sin(ang) * 60f)) shore = true;
                        }
                        if (shore) continue;
                    }
                }
                float area = 0f;
                for (int k = 0; k < p.Length; k++)
                {
                    var q = p[(k + 1) % p.Length];
                    area += p[k].x * q.y - q.x * p[k].y;
                }
                if (area < 0f) System.Array.Reverse(p);
                float h = heights[i];

                for (int k = 0; k < p.Length; k++)
                {
                    Vector2 a = p[k], c = p[(k + 1) % p.Length];
                    float len = (c - a).magnitude;
                    if (len < 0.3f) continue;
                    int v0 = verts.Count;
                    verts.Add(new Vector3(a.x, 0f, a.y));
                    verts.Add(new Vector3(a.x, h, a.y));
                    verts.Add(new Vector3(c.x, h, c.y));
                    verts.Add(new Vector3(c.x, 0f, c.y));
                    float u0 = (a.x + a.y) * 0.078f, u1 = u0 + len * 0.078f;
                    float v1 = Mathf.Max(1f, Mathf.Round(h / 3.2f) / 4f);
                    uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u0, v1));
                    uvs.Add(new Vector2(u1, v1)); uvs.Add(new Vector2(u1, 0f));
                    tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
                    tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 3);
                }
                var centre = Vector2.zero;
                for (int k = 0; k < p.Length; k++) centre += p[k];
                centre /= p.Length;

                if (kitUsed && (centre - kitCentre).sqrMagnitude < KitRadius * KitRadius) continue;


                int cv = verts.Count;
                verts.Add(new Vector3(centre.x, h, centre.y));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int k = 0; k < p.Length; k++)
                {
                    Vector2 a = p[k], c = p[(k + 1) % p.Length];
                    int v0 = verts.Count;
                    verts.Add(new Vector3(a.x, h, a.y));
                    verts.Add(new Vector3(c.x, h, c.y));
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    tris.Add(cv); tris.Add(v0); tris.Add(v0 + 1);
                }

                // rooftop furniture on the buildings close enough to see it: a water
                // tank, a dish, an AC box, and a low parapet around the edge
                if ((centre - kitCentre).sqrMagnitude < 420f * 420f)
                {
                    var r = new System.Random(3300 + i);
                    float w = Mathf.Max(4f, (p.Length > 1 ? (p[1] - p[0]).magnitude : 6f));
                    float d = w * 0.6f;
                    RoofBox(verts, tris, uvs, centre.x, h + 0.45f, centre.y, 1.9f, 0.9f, 1.4f);
                    RoofBox(verts, tris, uvs, centre.x + w * 0.22f, h + 1.1f, centre.y - d * 0.2f, 0.9f, 0.9f, 0.9f);
                    RoofBox(verts, tris, uvs, centre.x - w * 0.25f, h + 0.35f, centre.y + d * 0.25f, 1.2f, 0.7f, 0.8f);
                    if (r.Next(0, 100) < 55)
                        RoofBox(verts, tris, uvs, centre.x + w * 0.1f, h + 0.6f, centre.y + d * 0.3f, 0.8f, 0.15f, 0.8f);
                }
                built++;
            }
            if (tris.Count > 0)
                MeshObj(parent, "OSMBuildings" + bkt, verts, tris, uvs, mats[bkt], ShadowCastingMode.On);
        }
        Debug.Log("OSMBLD variants=" + mats.Length + " built=" + built);
    }

    // a plain box added straight into the city mesh, for rooftop clutter
    static void RoofBox(List<Vector3> v, List<int> t, List<Vector2> uv, float cx, float cy, float cz,
                        float sx, float sy, float sz)
    {
        float x0 = cx - sx * 0.5f, x1 = cx + sx * 0.5f;
        float y0 = cy - sy * 0.5f, y1 = cy + sy * 0.5f;
        float z0 = cz - sz * 0.5f, z1 = cz + sz * 0.5f;
        int i0 = v.Count;
        v.Add(new Vector3(x0, y0, z0)); v.Add(new Vector3(x1, y0, z0));
        v.Add(new Vector3(x1, y0, z1)); v.Add(new Vector3(x0, y0, z1));
        v.Add(new Vector3(x0, y1, z0)); v.Add(new Vector3(x1, y1, z0));
        v.Add(new Vector3(x1, y1, z1)); v.Add(new Vector3(x0, y1, z1));
        for (int k = 0; k < 8; k++) uv.Add(new Vector2(0.5f, 0.5f));
        int[] faces = { 4,5,6, 4,6,7,  0,2,1, 0,3,2,  1,2,6, 1,6,5,  0,4,7, 0,7,3,  3,7,6, 3,6,2 };
        for (int k = 0; k < faces.Length; k++) t.Add(i0 + faces[k]);
    }

    // ---- real buildings on the OSM footprints, near the player ----

    // one line of numbers the HUD prints, so a build tells us what it built without
    // needing a development build or a console
    public struct RoadPath { public int width; public Vector3[] pts; }

    // Road polylines in world space, for anyone who needs to move something along a
    // real street (people, traffic, job markers).
    public static void RoadsNear(Vector3 world, float radius, int minWidth, List<RoadPath> outList)
    {
        outList.Clear();
        float r2 = radius * radius;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            if (r.width < minWidth) continue;
            bool near = false;
            for (int k = 0; k < r.pts.Length && !near; k++)
            {
                float dx = r.pts[k].x + originW.x - world.x, dz = r.pts[k].y + originW.z - world.z;
                if (dx * dx + dz * dz < r2) near = true;
            }
            if (!near) continue;
            var arr = new Vector3[r.pts.Length];
            for (int k = 0; k < r.pts.Length; k++)
                arr[k] = new Vector3(r.pts[k].x + originW.x, 0f, r.pts[k].y + originW.z);
            var rp = new RoadPath();
            rp.width = r.width; rp.pts = arr;
            outList.Add(rp);
        }
    }

    // The wide-road node with the most building centroids around it. Counted on a
    // 120 m grid so the search costs nothing at startup.
    static Vector2 FindDenseSpawn()
    {
        const float cell = 120f;
        var counts = new Dictionary<long, int>();
        for (int j = 0; j < bldC.Count; j++)
        {
            long key = Key(Mathf.FloorToInt(bldC[j].x / cell), Mathf.FloorToInt(bldC[j].y / cell));
            int v; counts.TryGetValue(key, out v);
            counts[key] = v + 1;
        }
        Vector2 best = Vector2.zero;
        int bestScore = -1, bestW = 0;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            if (r.width < 9) continue;
            for (int k = 0; k < r.pts.Length; k++)
            {
                var p = r.pts[k];
                int cx = Mathf.FloorToInt(p.x / cell), cz = Mathf.FloorToInt(p.y / cell);
                int c = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int v;
                        if (counts.TryGetValue(Key(cx + dx, cz + dz), out v)) c += v;
                    }
                if (c > bestScore || (c == bestScore && r.width > bestW))
                {
                    bestScore = c; bestW = r.width; best = p;
                }
            }
        }
        Debug.Log("DENSESPAWN local=" + best.ToString("F1") + " buildings=" + bestScore + " width=" + bestW);
        return best;
    }

    // the district's real extent in world space, so the car is held inside the city
    // instead of inside a hard-coded box that belonged to the old invented street
    public static float DistrictMinX, DistrictMaxX, DistrictMinZ, DistrictMaxZ;

    public static Vector3 ClampToDistrict(Vector3 p)
    {
        if (DistrictMaxX <= DistrictMinX) return p;
        const float m = 30f;
        p.x = Mathf.Clamp(p.x, DistrictMinX + m, DistrictMaxX - m);
        p.z = Mathf.Clamp(p.z, DistrictMinZ + m, DistrictMaxZ - m);
        return p;
    }

    public static string Diag = "osm: none";
    public static int DiagRoads, DiagBuildings, DiagKitPlaced, DiagKitMerged;
    public static string DiagError = "";

    public static float KitRadius { get { return PerfProfile.Current.kitRadius; } }   // metres around the spawn that get kit buildings
    static bool kitUsed;
    static Vector2 kitCentre;
    static readonly string[] KitModels = {
        "City/building-a", "City/building-b", "City/building-c", "City/building-d",
        "City/building-e", "City/building-f", "City/building-g", "City/building-h",
        "City/building-i", "City/building-j", "City/building-k", "City/building-l",
        "City/building-type-a", "City/building-type-b", "City/building-type-c",
        "City/building-type-d", "City/building-type-e", "City/building-type-f",
    };
    static readonly Dictionary<string, GameObject> kitCache = new Dictionary<string, GameObject>();
    static Material kitMat;

    static GameObject KitModel(string name)
    {
        GameObject go;
        if (kitCache.TryGetValue(name, out go) && go != null) return go;
        go = Resources.Load<GameObject>(name);
        if (go != null) kitCache[name] = go;
        return go;
    }

    static Material subMat;
    static Material SubMaterial()
    {
        if (subMat == null)
        {
            subMat = new Material(Shader.Find("Standard"));
            subMat.name = "KitSuburban";
            var tex = Resources.Load<Texture2D>("City/colormap-sub");
            if (tex != null) { tex.filterMode = FilterMode.Point; subMat.mainTexture = tex; }
            subMat.color = new Color(1.00f, 0.96f, 0.88f);
            subMat.SetFloat("_Glossiness", 0.08f);
        }
        return subMat;
    }

    static Material KitMaterial()
    {
        if (kitMat == null)
        {
            kitMat = new Material(Shader.Find("Standard"));
            kitMat.name = "KitCity";
            var tex = Resources.Load<Texture2D>("City/colormap");
            if (tex != null) { tex.filterMode = FilterMode.Point; kitMat.mainTexture = tex; }
            kitMat.color = new Color(1.00f, 0.95f, 0.86f);
            kitMat.SetFloat("_Glossiness", 0.08f);
        }
        return kitMat;
    }

    static Bounds KitBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // Puts a kit building on every footprint near the spawn, scaled to the footprint and
    // turned to face the street, then merges the lot into a few meshes so a phone can draw it.
    static Vector2[] bldShift;   // per footprint: how far it was pulled toward its street

    static void KitBuildings(Transform parent, Vector3 origin)
    {
        kitUsed = true;
        kitCentre = new Vector2(-origin.x, -origin.z);
        var root = new GameObject("KitBuildings").transform;
        root.SetParent(parent, false);
        var mat = KitMaterial();
        bldShift = new Vector2[blds.Count];
        int placed = 0;
        for (int i = 0; i < blds.Count; i++)
        {
            var b = blds[i];
            var p = b.pts;
            if (p.Length < 3) continue;
            var c = Vector2.zero;
            for (int ci = 0; ci < p.Length; ci++) c += p[ci];
            c /= p.Length;
            if ((c - kitCentre).sqrMagnitude > KitRadius * KitRadius) continue;

            // footprint size and the direction of its longest edge
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            float bestLen = 0f, bestAng = 0f;
            for (int ei = 0; ei < p.Length; ei++)
            {
                var a = p[ei]; var q = p[(ei + 1) % p.Length];
                minX = Mathf.Min(minX, a.x); maxX = Mathf.Max(maxX, a.x);
                minZ = Mathf.Min(minZ, a.y); maxZ = Mathf.Max(maxZ, a.y);
                float len = (q - a).magnitude;
                if (len > bestLen) { bestLen = len; bestAng = Mathf.Atan2(q.y - a.y, q.x - a.x) * Mathf.Rad2Deg; }
            }
            float fw = Mathf.Max(3f, maxX - minX);
            float fd = Mathf.Max(3f, maxZ - minZ);

            // Pull the block toward its street: mapped footprints in this extract sit well
            // back from the road, which leaves a wide bare verge and makes the street look
            // like a clearing. The move is capped at 9 m so the block stays where it belongs.
            Vector2 near = c, dir = Vector2.zero;
            float bd = float.MaxValue; int nearW = 11;
            for (int k = 0; k < nodes.Count; k++)
            {
                float dx = nodes[k].x - origin.x - c.x, dz = nodes[k].z - origin.z - c.y;
                float d2 = dx * dx + dz * dz;
                if (d2 < bd) { bd = d2; near = new Vector2(c.x + dx, c.y + dz); nearW = nodeW[k]; }
            }
            // Never closer to the street than a real block: half the carriageway, the
            // 3.5 m pavement, and a 2.5 m setback, measured to the building's own edge.
            // A footprint that is closer than that is pushed back; nothing is pulled in.
            float gap = Mathf.Sqrt(bd);
            float roadHw = Mathf.Min(nearW, 9) * 0.5f;
            // a tall block gets a deeper setback: a fifteen metre wall two metres behind
            // the kerb fills half the screen from the car and reads as a canyon Khartoum
            // does not have. The street the player opens on stays low for its first 50 m.
            bool tall = (Mathf.Abs(i * 7 + Mathf.RoundToInt(c.x * 3f)) % 10) == 0
                        && (c - kitCentre).sqrMagnitude > 50f * 50f;
            // measured from the footprint's nearest EDGE to the street centreline: the
            // block has to clear the carriageway, the 3.5 m pavement and a setback
            float nearestEdge = float.MaxValue;
            for (int vi = 0; vi < p.Length; vi++)
            {
                float d2 = (p[vi] - near).sqrMagnitude;
                if (d2 < nearestEdge) nearestEdge = d2;
            }
            nearestEdge = Mathf.Sqrt(nearestEdge);
            float need = roadHw + 3.5f + (tall ? 9f : 2.5f);
            float move = Mathf.Clamp(need - nearestEdge, 0f, 22f);
            if (gap > 0.01f) dir = (near - c) / gap;
            Vector2 centre = c - dir * move;
            bldShift[i] = -dir * move;

            // four styles, chosen from the footprint, with the height varied so the
            // skyline is not one repeated block
            // Khartoum is low: most blocks are one or two storeys, a handful are four to
            // six. One repeated tall block per street was what made a wall of the city.
            float maxH;
            if (tall) maxH = Mathf.Clamp(b.h * 1.6f, 10f, 20f);
            else maxH = Mathf.Clamp(b.h, 3.5f, 7.5f);

            // low blocks use the one and two storey house models, tall ones the multi
            // storey blocks: squashing a four storey model into six metres was what made
            // the low city look like a row of thin slabs
            int style = Mathf.Abs(i * 7 + Mathf.RoundToInt(c.x * 3f)) % 4;
            int idx;
            if (tall) idx = (style < 2) ? Mathf.Abs(i) % 12 : 12 + (Mathf.Abs(i) % 6);
            else idx = 12 + (Mathf.Abs(i * 5 + style) % 6);
            var src = KitModel(KitModels[idx]);
            if (src == null) continue;

            // A long footprint becomes one long slab if it takes a single model, which is
            // what made the street read as a wall. Cut it into three or four separate
            // buildings with an alley between them.
            float longLen = Mathf.Max(fw, fd), depLen = Mathf.Min(fw, fd);
            int parts = Mathf.Clamp(Mathf.RoundToInt(longLen / 11f), 1, 4);
            float gapW = parts > 1 ? 3.4f : 0f;
            while (parts > 1 && (longLen - gapW * (parts - 1)) / parts < 5.5f) parts--;
            if (parts == 1) gapW = 0f;
            float partLen = (longLen - gapW * (parts - 1)) / parts;
            Vector2 axis = new Vector2(Mathf.Cos(bestAng * Mathf.Deg2Rad), Mathf.Sin(bestAng * Mathf.Deg2Rad));
            for (int pi = 0; pi < parts; pi++)
            {
                Vector2 pc = centre + axis * ((pi - (parts - 1) * 0.5f) * (partLen + gapW));
                var go = Object.Instantiate(src, new Vector3(pc.x + origin.x, 0f, pc.y + origin.z),
                                            Quaternion.Euler(0f, -bestAng, 0f), root);
                go.name = "kit-" + i + "-" + pi;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int mi = 0; mi < mats.Length; mi++) mats[mi] = mat;
                    r.sharedMaterials = mats;
                }
                var bb = KitBounds(go);
                float kx = partLen / Mathf.Max(0.01f, bb.size.x);
                float kz = depLen / Mathf.Max(0.01f, bb.size.z);
                float kk = Mathf.Min(kx, kz);
                if (bb.size.y * kk > maxH) kk = maxH / Mathf.Max(0.01f, bb.size.y);
                go.transform.localScale = new Vector3(kk, kk, kk);
                bb = KitBounds(go);
                go.transform.position += new Vector3(0f, -bb.min.y, 0f);
                placed++;
            }
        }
        int tight = 0;
        for (int i = 0; i < blds.Count && i < bldShift.Length; i++)
        {
            var pp = blds[i].pts;
            if (pp.Length < 3) continue;
            var cc = Vector2.zero;
            for (int ci = 0; ci < pp.Length; ci++) cc += pp[ci];
            cc = cc / pp.Length + bldShift[i];
            if ((cc - kitCentre).sqrMagnitude > KitRadius * KitRadius) continue;
            float bd2 = float.MaxValue; int nw = 11;
            for (int k = 0; k < nodes.Count; k++)
            {
                float dx = nodes[k].x - origin.x - cc.x, dz = nodes[k].z - origin.z - cc.y;
                float d2 = dx * dx + dz * dz;
                if (d2 < bd2) { bd2 = d2; nw = nodeW[k]; }
            }
            float edge = Mathf.Sqrt(bd2);
            for (int vi = 0; vi < pp.Length; vi++)
                edge = Mathf.Min(edge, (pp[vi] + bldShift[i] - cc).magnitude + 0f);
            if (Mathf.Sqrt(bd2) < Mathf.Min(nw, 9) * 0.5f + 3.0f) tight++;
        }
        Debug.Log("OSMSETBACK tight=" + tight + " of " + placed);

        StreetProps(root, origin);
        StreetFill(root, origin);
        ShopSigns(root, origin);
        DiagKitPlaced = placed; DiagKitMerged = placed;
        Debug.Log("OSMKIT placed=" + placed + " (merged later with the rest of the city)");
    }

    static readonly string[] PropModels = {
        "City/electricity-pole", "City/light-square", "City/dumpster",
        "City/construction-cone", "City/road-sign-street",
        "City/tree-large", "City/tree-small", "City/planter"
    };
    static readonly float[] PropHeight = { 7.5f, 6.0f, 1.3f, 0.55f, 2.6f, 6.5f, 4.2f, 0.9f };
    static readonly int[] PropKind = { 5, 0, 6, 1, 5, 2, 7, 0, 6, 4, 5, 1 };

    // Street furniture along the pavements: poles and lights at a steady rhythm, and
    // odds and ends between them. Shares the kit material, so it merges with the city.
    // Shop boards with Arabic names on the walls that face the street, so the kit
    // buildings read as shops rather than blank blocks. Only the street the player
    // starts on gets them; further out the city stays cheap.
    static readonly string[] ShopNames = {
        "\u0641\u0648\u0644 \u0627\u0644\u0628\u0631\u0643\u0629",
        "\u062f\u0643\u0627\u0646 \u0627\u0644\u0623\u0633\u0631\u0629",
        "\u0635\u064a\u062f\u0644\u064a\u0629 \u0627\u0644\u0646\u064a\u0644",
        "\u0643\u0627\u0641\u062a\u064a\u0631\u064a\u0627 \u0627\u0644\u0645\u0642\u0631\u0646",
        "\u0628\u0642\u0627\u0644\u0629 \u0648\u062f \u0646\u0648\u0628\u0627\u0648\u064a",
        "\u0645\u062e\u0628\u0632 \u0627\u0644\u0635\u0628\u0627\u062d",
        "\u062d\u0644\u0627\u0642 \u0627\u0644\u0633\u0644\u0627\u0645",
        "\u0642\u0637\u0639 \u063a\u064a\u0627\u0631",
        "\u062a\u0645\u0627\u0645 \u0627\u0644\u0634\u0627\u064a",
        "\u0648\u0631\u0634\u0629 \u0627\u0644\u0646\u064a\u0644",
        "\u0645\u0637\u0639\u0645 \u0627\u0644\u0634\u0639\u0628",
        "\u0639\u0637\u0627\u0631 \u0627\u0644\u062e\u0631\u0637\u0648\u0645"
    };

    // Painted markings: a broken centre line down every street near the spawn. Bare
    // asphalt was most of what the junction in front of the car was made of.
    // The Blue Nile, the White Nile and Tuti island between them, from a water mask
    // read off the OpenStreetMap tiles at zoom 15: the real course, not a drawn band.
    // Data (c) OpenStreetMap contributors, ODbL 1.0.
    public static Vector3 TowerWorld;   // where Burj Al Fateh was placed

    static byte[] waterMask;
    static float waterCell = 16f, waterHalf = 1800f;
    static int waterN = 225;

    // Is this local point (metres from the confluence) in the river?
    public static bool IsWaterLocal(float x, float z)
    {
        if (waterMask == null) return false;
        int gx = Mathf.FloorToInt((x + waterHalf) / waterCell);
        int gz = Mathf.FloorToInt((z + waterHalf) / waterCell);
        if (gx < 0 || gz < 0 || gx >= waterN || gz >= waterN) return false;
        return waterMask[gz * waterN + gx] != 0;
    }

    public static bool IsWaterWorld(Vector3 w)
    {
        return IsWaterLocal(w.x - originW.x, w.z - originW.z);
    }

    static bool RoadNearLocal(float x, float z, float r)
    {
        float r2 = r * r;
        for (int i = 0; i < roads.Count; i++)
        {
            var rp = roads[i].pts;
            for (int k = 0; k < rp.Length; k++)
            {
                float dx = rp[k].x - x, dz = rp[k].y - z;
                if (dx * dx + dz * dz < r2) return true;
            }
        }
        return false;
    }

    static void Water(Transform parent, Vector3 origin)
    {
        var ta = Resources.Load<TextAsset>("water");
        if (ta == null) { Debug.LogWarning("OSMWATER water.txt missing"); return; }

        const float cell = 16f, half = 1800f;
        const int n = 225;
        waterMask = new byte[n * n];
        waterCell = cell; waterHalf = half; waterN = n;
        var wv = new List<Vector3>(); var wt = new List<int>(); var wu = new List<Vector2>();
        var bv = new List<Vector3>(); var bt = new List<int>(); var bu = new List<Vector2>();
        var sv = new List<Vector3>(); var st2 = new List<int>(); var su = new List<Vector2>();

        // The water is one mesh on a shared vertex grid: every cell reuses its
        // neighbours' corners, so there are no internal edges and no seams. Built row by
        // row before, it read as stripes every 16 m.
        int gside = n + 1;
        for (int gz = 0; gz <= n; gz++)
            for (int gx = 0; gx <= n; gx++)
            {
                float x = -half + gx * cell;
                float z = -half + gz * cell;
                wv.Add(new Vector3(x, -1.77f, z));
                wu.Add(new Vector2(x * 0.055f, z * 0.055f));
            }
        int runs = 0;
        var lines = ta.text.Split('\n');
        for (int li = 0; li < lines.Length; li++)
        {
            var ln = lines[li].Trim();
            if (ln.Length == 0 || ln[0] == '#') continue;
            var parts = ln.Split(' ');
            if (parts.Length < 2) continue;
            int row;
            if (!int.TryParse(parts[0], out row)) continue;
            if (row < 0 || row >= n) continue;
            for (int k = 1; k < parts.Length; k++)
            {
                var ab = parts[k].Split(':');
                if (ab.Length != 2) continue;
                int st0, len;
                if (!int.TryParse(ab[0], out st0) || !int.TryParse(ab[1], out len)) continue;
                for (int wx = st0; wx < st0 + len && wx < n; wx++)
                {
                    waterMask[row * n + wx] = 1;
                    int v00 = row * gside + wx;
                    int v10 = v00 + 1;
                    int v01 = v00 + gside;
                    int v11 = v01 + 1;
                    wt.Add(v00); wt.Add(v01); wt.Add(v10);
                    wt.Add(v10); wt.Add(v01); wt.Add(v11);

                    // a sloped bank from the water up to street level, so the river sits
                    // below the city instead of at the same height as the asphalt
                    float x0 = -half + wx * cell, z0b = -half + row * cell;
                    float x1 = x0 + cell, z1 = z0b + cell;
                    for (int side = 0; side < 4; side++)
                    {
                        int nx = wx + (side == 0 ? -1 : side == 1 ? 1 : 0);
                        int nz = row + (side == 2 ? -1 : side == 3 ? 1 : 0);
                        if (nx < 0 || nz < 0 || nx >= n || nz >= n) continue;
                        if (waterMask[nz * n + nx] != 0) continue;
                        int q0 = sv.Count;
                        if (side == 0 || side == 1)
                        {
                            float xe = side == 0 ? x0 : x1;
                            float xo = side == 0 ? x0 - 2.5f : x1 + 2.5f;
                            sv.Add(new Vector3(xe, -1.86f, z0b));
                            sv.Add(new Vector3(xe, -1.86f, z1));
                            sv.Add(new Vector3(xo, -0.34f, z1));
                            sv.Add(new Vector3(xo, -0.34f, z0b));
                        }
                        else
                        {
                            float ze = side == 2 ? z0b : z1;
                            float zo = side == 2 ? z0b - 2.5f : z1 + 2.5f;
                            sv.Add(new Vector3(x0, -1.86f, ze));
                            sv.Add(new Vector3(x1, -1.86f, ze));
                            sv.Add(new Vector3(x1, -0.34f, zo));
                            sv.Add(new Vector3(x0, -0.34f, zo));
                        }
                        su.Add(new Vector2(0f, 0f)); su.Add(new Vector2(1f, 0f));
                        su.Add(new Vector2(1f, 1f)); su.Add(new Vector2(0f, 1f));
                        st2.Add(q0); st2.Add(q0 + 2); st2.Add(q0 + 1);
                        st2.Add(q0); st2.Add(q0 + 3); st2.Add(q0 + 2);
                    }
                }
                runs++;
            }
        }

        var wm = new Material(MatLib.Water);
        // the Nile through Khartoum is green-grey, not turquoise, and it catches the sky
        wm.color = new Color(0.30f, 0.36f, 0.33f);
        var ripple = ProcTex.Water(256, 11);
        ripple.wrapMode = TextureWrapMode.Repeat;
        ripple.filterMode = FilterMode.Bilinear;
        wm.mainTexture = ripple;
        wm.mainTextureScale = new Vector2(6f, 6f);
        wm.SetFloat("_Glossiness", 0.82f);
        wm.SetFloat("_Metallic", 0.25f);
        wm.renderQueue = 1995;
        var waterGo = MeshObj(parent, "OSMWater", wv, wt, wu, wm, ShadowCastingMode.Off);
        if (waterGo != null) waterGo.AddComponent<WaterFlow>();

        // the city floor: paving over every land cell, built from the same grid so it
        // stops exactly at the water instead of covering the river
        var pv = new List<Vector3>(); var pt = new List<int>(); var pu = new List<Vector2>();
        for (int gz = 0; gz <= n; gz++)
            for (int gx = 0; gx <= n; gx++)
            {
                float x = -half + gx * cell;
                float z = -half + gz * cell;
                pv.Add(new Vector3(x, -0.32f, z));
                pu.Add(new Vector2(x * 0.02f, z * 0.02f));
            }
        for (int gz = 0; gz < n; gz++)
            for (int gx = 0; gx < n; gx++)
            {
                if (waterMask[gz * n + gx] != 0) continue;
                int v00 = gz * gside + gx;
                int v10 = v00 + 1;
                int v01 = v00 + gside;
                int v11 = v01 + 1;
                pt.Add(v00); pt.Add(v01); pt.Add(v10);
                pt.Add(v10); pt.Add(v01); pt.Add(v11);
            }
        var pmat = new Material(MatLib.Asphalt);
        var ptex2 = ProcTex.Asphalt(256, 5);
        ptex2.wrapMode = TextureWrapMode.Repeat;
        pmat.mainTexture = ptex2;
        pmat.color = new Color(0.78f, 0.77f, 0.74f);
        pmat.SetFloat("_Glossiness", 0.08f);
        pmat.renderQueue = 1992;
        MeshObj(parent, "OSMPaving", pv, pt, pu, pmat, ShadowCastingMode.Off);

        var gm = new Material(MatLib.Greenery);
        gm.color = new Color(0.30f, 0.42f, 0.24f);
        gm.renderQueue = 1996;
        MeshObj(parent, "OSMBanks", bv, bt, bu, gm, ShadowCastingMode.Off);

        var sm = new Material(MatLib.Greenery);
        sm.color = new Color(0.78f, 0.72f, 0.56f);
        var stex = ProcTex.Noise(128, new Color(0.70f, 0.64f, 0.50f), new Color(0.86f, 0.81f, 0.66f), 8f, 21, 1.2f);
        stex.wrapMode = TextureWrapMode.Repeat;
        sm.mainTexture = stex;
        sm.mainTextureScale = new Vector2(40f, 40f);
        sm.SetFloat("_Glossiness", 0.05f);
        sm.renderQueue = 1994;
        // the sloped bank between street level and the water
        MeshObj(parent, "OSMBankSlope", sv, st2, su, sm, ShadowCastingMode.Off);

        // a few boats on the water near the confluence, so the river is a working river
        if (TowerWorld.sqrMagnitude > 1f)
        {
            var rnd = new System.Random(777);
            int boats = 0;
            for (int i = 0; i < 400 && boats < 5; i++)
            {
                Vector3 c = TowerWorld + new Vector3((float)(rnd.NextDouble() - 0.5) * 110f, 0f,
                                                     (float)(rnd.NextDouble() - 0.5) * 110f);
                if (!IsWaterWorld(c)) continue;
                var rot = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
                CityBuilder.Box(parent, "boat-hull", c + Vector3.up * (-1.77f + 0.35f),
                                new Vector3(2.2f, 0.9f, 6.5f), MatLib.White, rot);
                CityBuilder.Box(parent, "boat-cabin", c + Vector3.up * (-1.77f + 1.1f),
                                new Vector3(1.7f, 0.9f, 2.4f), MatLib.Dark, rot);
                boats++;
            }
            Debug.Log("OSMBOATS boats=" + boats);
        }

        Debug.Log("OSMWATER runs=" + runs + " waterVerts=" + wv.Count + " bankVerts=" + bv.Count);
    }


    // Roads that cross the Nile get a bridge: a raised deck with railings over the
    // water, so the street runs above the river instead of the river through the street.
    static void Bridges(Transform parent, Vector3 origin)
    {
        if (waterMask == null) return;
        int built = 0;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            var p = r.pts;
            if (p.Length < 2) continue;
            float hw = DrawWidth(r) * 0.5f;
            for (int k = 0; k < p.Length - 1; k++)
            {
                Vector2 a = p[k], b = p[k + 1];
                float len = (b - a).magnitude;
                if (len < 2f) continue;
                // sample along the segment: a bridge deck's ends sit on the banks, so
                // testing only the vertices misses every crossing
                bool wa = false;
                int steps = Mathf.Max(2, Mathf.CeilToInt(len / 8f));
                for (int q = 0; q <= steps && !wa; q++)
                {
                    Vector2 pt = Vector2.Lerp(a, b, q / (float)steps);
                    if (IsWaterLocal(pt.x, pt.y)) wa = true;
                }
                if (!wa) continue;
                Vector2 mid = (a + b) * 0.5f;
                Vector2 d = (b - a) / len;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                Vector3 w = new Vector3(mid.x + origin.x, 0f, mid.y + origin.z);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                CityBuilder.Box(parent, "BridgeDeck", w + Vector3.up * 1.35f,
                                new Vector3(hw * 2f + 3f, 0.7f, len + 1f), MatLib.Concrete, rot);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 off = new Vector3(Mathf.Cos(yaw * Mathf.Deg2Rad), 0f, -Mathf.Sin(yaw * Mathf.Deg2Rad))
                                  * side * (hw + 1.4f);
                    CityBuilder.Box(parent, "BridgeRail", w + off + Vector3.up * 2.4f,
                                    new Vector3(0.25f, 1.1f, len + 1f), MatLib.White, rot);
                }
                built++;
            }
        }
        Debug.Log("OSMBRIDGE spans=" + built);
    }


    // The corniche: a paved embankment road along the Nile with a low wall and a rail on
    // the water side. No street in Khartoum runs into the river; the bank is a road you
    // can drive along, and that is what the eye should see.
    static void Corniche(Transform parent, Vector3 origin)
    {
        if (waterMask == null) return;
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        var fv = new List<Vector3>(); var ft = new List<int>(); var fu = new List<Vector2>();
        int cells = 0;
        for (int gz = 1; gz < waterN - 1; gz++)
            for (int gx = 1; gx < waterN - 1; gx++)
            {
                if (waterMask[gz * waterN + gx] != 0) continue;
                bool wW = waterMask[gz * waterN + gx - 1] != 0;      // water to the west
                bool wE = waterMask[gz * waterN + gx + 1] != 0;
                bool wN = waterMask[(gz - 1) * waterN + gx] != 0;
                bool wS = waterMask[(gz + 1) * waterN + gx] != 0;
                if (!(wW || wE || wN || wS)) continue;
                float x0 = gx * waterCell - waterHalf, z0 = gz * waterCell - waterHalf;
                float x1 = x0 + waterCell, z1 = z0 + waterCell;
                int i0 = v.Count;
                v.Add(new Vector3(x0 + origin.x, 0.14f, z0 + origin.z));
                v.Add(new Vector3(x1 + origin.x, 0.14f, z0 + origin.z));
                v.Add(new Vector3(x1 + origin.x, 0.14f, z1 + origin.z));
                v.Add(new Vector3(x0 + origin.x, 0.14f, z1 + origin.z));
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(2f, 0f));
                uv.Add(new Vector2(2f, 2f)); uv.Add(new Vector2(0f, 2f));
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 1);
                t.Add(i0); t.Add(i0 + 3); t.Add(i0 + 2);

                // a kerbed footway along the inland edge, so the carriageway has a
                // pavement between the car and the buildings behind it
                const float pw = 3.5f, py = 0.22f;
                if (!wW)
                {
                    int q = fv.Count;
                    fv.Add(new Vector3(x1 - pw + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z1 + origin.z));
                    fv.Add(new Vector3(x1 - pw + origin.x, py, z1 + origin.z));
                    fu.Add(new Vector2(0f, 0f)); fu.Add(new Vector2(1f, 0f));
                    fu.Add(new Vector2(1f, 1f)); fu.Add(new Vector2(0f, 1f));
                    ft.Add(q); ft.Add(q + 2); ft.Add(q + 1);
                    ft.Add(q); ft.Add(q + 3); ft.Add(q + 2);
                }
                if (!wE)
                {
                    int q = fv.Count;
                    fv.Add(new Vector3(x0 + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x0 + pw + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x0 + pw + origin.x, py, z1 + origin.z));
                    fv.Add(new Vector3(x0 + origin.x, py, z1 + origin.z));
                    fu.Add(new Vector2(0f, 0f)); fu.Add(new Vector2(1f, 0f));
                    fu.Add(new Vector2(1f, 1f)); fu.Add(new Vector2(0f, 1f));
                    ft.Add(q); ft.Add(q + 2); ft.Add(q + 1);
                    ft.Add(q); ft.Add(q + 3); ft.Add(q + 2);
                }
                if (!wN)
                {
                    int q = fv.Count;
                    fv.Add(new Vector3(x0 + origin.x, py, z1 - pw + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z1 - pw + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z1 + origin.z));
                    fv.Add(new Vector3(x0 + origin.x, py, z1 + origin.z));
                    fu.Add(new Vector2(0f, 0f)); fu.Add(new Vector2(1f, 0f));
                    fu.Add(new Vector2(1f, 1f)); fu.Add(new Vector2(0f, 1f));
                    ft.Add(q); ft.Add(q + 2); ft.Add(q + 1);
                    ft.Add(q); ft.Add(q + 3); ft.Add(q + 2);
                }
                if (!wS)
                {
                    int q = fv.Count;
                    fv.Add(new Vector3(x0 + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z0 + origin.z));
                    fv.Add(new Vector3(x1 + origin.x, py, z0 + pw + origin.z));
                    fv.Add(new Vector3(x0 + origin.x, py, z0 + pw + origin.z));
                    fu.Add(new Vector2(0f, 0f)); fu.Add(new Vector2(1f, 0f));
                    fu.Add(new Vector2(1f, 1f)); fu.Add(new Vector2(0f, 1f));
                    ft.Add(q); ft.Add(q + 2); ft.Add(q + 1);
                    ft.Add(q); ft.Add(q + 3); ft.Add(q + 2);
                }

                // a wall and rail on every side that faces the water
                Vector3 c = new Vector3((x0 + x1) * 0.5f + origin.x, 0.7f, (z0 + z1) * 0.5f + origin.z);
                if (wW)
                    CityBuilder.Box(parent, "corniche-wall", c + new Vector3(-waterCell * 0.5f, 0f, 0f),
                                    new Vector3(0.4f, 1.1f, waterCell), MatLib.Concrete);
                if (wE)
                    CityBuilder.Box(parent, "corniche-wall", c + new Vector3(waterCell * 0.5f, 0f, 0f),
                                    new Vector3(0.4f, 1.1f, waterCell), MatLib.Concrete);
                if (wN)
                    CityBuilder.Box(parent, "corniche-wall", c + new Vector3(0f, 0f, -waterCell * 0.5f),
                                    new Vector3(waterCell, 1.1f, 0.4f), MatLib.Concrete);
                if (wS)
                    CityBuilder.Box(parent, "corniche-wall", c + new Vector3(0f, 0f, waterCell * 0.5f),
                                    new Vector3(waterCell, 1.1f, 0.4f), MatLib.Concrete);
                cells++;
            }
        var cm = new Material(MatLib.Asphalt);
        var ctex = ProcTex.Asphalt(256, 9);
        ctex.wrapMode = TextureWrapMode.Repeat;
        cm.mainTexture = ctex;
        // Khartoum asphalt is a faded grey; the old 0.80 read as beach sand
        cm.color = new Color(0.60f, 0.59f, 0.56f);
        cm.SetFloat("_Glossiness", 0.08f);
        cm.renderQueue = 1993;
        MeshObj(parent, "OSMCorniche", v, t, uv, cm, ShadowCastingMode.Off);

        var fm = new Material(MatLib.Asphalt);
        fm.mainTexture = ctex;
        fm.color = new Color(0.76f, 0.75f, 0.71f);
        fm.SetFloat("_Glossiness", 0.05f);
        fm.renderQueue = 1993;
        MeshObj(parent, "OSMCornichePavement", fv, ft, fu, fm, ShadowCastingMode.Off);
        Debug.Log("OSMCORNICHE cells=" + cells);
    }

    static void Markings(Transform parent, Vector3 origin)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        float r2 = 900f * 900f;
        int dashes = 0;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            if (DrawWidth(r) < 5.5f) continue;
            var p = r.pts;
            for (int k = 0; k < p.Length - 1; k++)
            {
                Vector2 a = p[k], b = p[k + 1];
                float len = (b - a).magnitude;
                if (len < 1f) continue;
                Vector2 d = (b - a) / len;
                Vector2 n = new Vector2(-d.y, d.x);
                for (float st = 2f; st + 3.2f < len; st += 7.5f)
                {
                    Vector2 q0 = a + d * st;
                    if ((q0 - kitCentre).sqrMagnitude > r2) continue;
                    Strip(v, t, uv, q0, q0 + d * 3.2f, n, 0f, 0.10f, 0.125f, 3.2f);
                    dashes++;
                }
            }
        }
        var m = new Material(MatLib.White);
        m.color = new Color(0.90f, 0.88f, 0.80f);
        m.renderQueue = 2020;
        MeshObj(parent, "OSMMarkings", v, t, uv, m, ShadowCastingMode.Off);
        Debug.Log("OSMMARK dashes=" + dashes);
    }

    // The junction the player opens on: a zebra crossing and a stop line on every
    // approach, a traffic light on the corner, and a raised island on a crossing
    // street. An empty apron of asphalt is what the junction was.
    static void JunctionDressing(Transform parent, Vector3 origin)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        int zebras = 0, lights = 0, islands = 0;
        for (int i = 0; i < roads.Count; i++)
        {
            var r = roads[i];
            var p = r.pts;
            for (int k = 0; k < p.Length; k++)
            {
                if ((p[k] - kitCentre).sqrMagnitude > 22f * 22f) continue;
                Vector2 d;
                if (k + 1 < p.Length) d = p[k + 1] - p[k];
                else d = p[k] - p[k - 1];
                if (d.sqrMagnitude < 0.01f) continue;
                d.Normalize();
                Vector2 n = new Vector2(-d.y, d.x);
                float hw = DrawWidth(r) * 0.5f;
                for (float off = -hw + 0.4f; off + 0.6f < hw; off += 1.2f)
                    Strip(v, t, uv, p[k] + d * 6f + n * off, p[k] + d * 8.4f + n * off, n, 0f, 0.28f, 0.13f, 2.4f);
                Strip(v, t, uv, p[k] + d * 9.4f, p[k] + d * 9.9f, n, 0f, hw, 0.13f, 0.5f);
                zebras++;
                if (lights < 3)
                {
                    Vector2 corner = p[k] + n * (hw + 1.7f) - d * 2.5f;
                    TrafficLight(parent, origin + new Vector3(corner.x, 0f, corner.y),
                                 Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
                    lights++;
                }
            }
        }
        // a raised island on the street that crosses the one the player opens on
        Vector2 spawnAt, spawnDir;
        if (SpawnDir(out spawnAt, out spawnDir))
        {
            for (int i = 0; i < roads.Count && islands < 1; i++)
            {
                var p = roads[i].pts;
                for (int k = 0; k < p.Length - 1 && islands < 1; k++)
                {
                    Vector2 a = p[k], b = p[k + 1];
                    Vector2 dd = b - a;
                    if (dd.magnitude < 14f) continue;
                    dd.Normalize();
                    if (Mathf.Abs(Vector2.Dot(dd, spawnDir)) > 0.45f) continue;
                    Vector2 mid = (a + b) * 0.5f;
                    float dist = (mid - kitCentre).magnitude;
                    if (dist < 16f || dist > 60f) continue;
                    if (DrawWidth(roads[i]) < 7f) continue;
                    MedianIsland(parent, origin, mid, dd);
                    islands++;
                }
            }
        }
        var mm = new Material(MatLib.White);
        mm.color = new Color(0.90f, 0.88f, 0.80f);
        mm.renderQueue = 2020;
        MeshObj(parent, "OSMJunction", v, t, uv, mm, ShadowCastingMode.Off);
        Debug.Log("OSMJUNCTION zebras=" + zebras + " lights=" + lights + " islands=" + islands);
    }

    static void TrafficLight(Transform parent, Vector3 basePos, float yaw)
    {
        var q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 fwd = q * Vector3.forward;
        CityBuilder.Box(parent, "SignalPole", basePos + Vector3.up * 2.1f, new Vector3(0.16f, 4.2f, 0.16f), MatLib.Metal, q);
        CityBuilder.Box(parent, "SignalHead", basePos + Vector3.up * 4.35f, new Vector3(0.40f, 1.15f, 0.28f), MatLib.Dark, q);
        Color[] lamps = { new Color(0.78f, 0.12f, 0.10f), new Color(0.88f, 0.64f, 0.12f), new Color(0.18f, 0.64f, 0.28f) };
        for (int i = 0; i < 3; i++)
        {
            var m = new Material(Shader.Find("Standard"));
            m.color = lamps[i];
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", lamps[i] * 0.7f);
            m.renderQueue = 2010;
            CityBuilder.Box(parent, "SignalLamp" + i, basePos + Vector3.up * (4.78f - i * 0.33f) + fwd * 0.16f,
                            new Vector3(0.26f, 0.26f, 0.06f), m, q);
        }
    }

    static void MedianIsland(Transform parent, Vector3 origin, Vector2 mid, Vector2 d)
    {
        float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        var q = Quaternion.Euler(0f, yaw, 0f);
        var w = origin + new Vector3(mid.x, 0f, mid.y);
        CityBuilder.Box(parent, "MedianKerb", w + Vector3.up * 0.14f, new Vector3(1.3f, 0.28f, 11f), MatLib.KerbB, q);
        CityBuilder.Box(parent, "MedianTop", w + Vector3.up * 0.31f, new Vector3(1.0f, 0.10f, 10.6f), MatLib.Greenery, q);
        CityBuilder.Box(parent, "MedianPost", w + Vector3.up * 1.3f, new Vector3(0.09f, 2.2f, 0.09f), MatLib.Metal, q);
    }

    // The node the player opens on, worked out the same way SpawnOnRoad does it, so a
    // landmark can be put on the street the camera is actually looking down.
    static bool SpawnDir(out Vector2 at, out Vector2 dir)
    {
        at = Vector2.zero; dir = Vector2.up;
        int best = -1; int bestScore = -1;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodeW[i] < 9) continue;
            Vector2 lp = new Vector2(nodes[i].x - originW.x, nodes[i].z - originW.z);
            if ((lp - kitCentre).sqrMagnitude > 260f * 260f) continue;
            int count = 0;
            for (int k = 0; k < bldC.Count; k++)
                if ((bldC[k] - lp).sqrMagnitude < 150f * 150f) count++;
            if (count == 0) continue;
            int score = count * 100 + nodeW[i];
            if (score > bestScore) { bestScore = score; best = i; }
        }
        if (best < 0) return false;
        Vector3 p2, d3;
        if (!NearestRoadPoint(nodes[best], out p2, out d3)) return false;
        at = new Vector2(nodes[best].x - originW.x, nodes[best].z - originW.z);
        dir = new Vector2(d3.x, d3.z).normalized;
        return true;
    }

    // One landmark down the street the game opens on, so the city has a shape and not
    // only rows of blocks, and the far end of the road is not empty sky.

    // The tower belongs on the bank, so find the water nearest the confluence in the
    // OSM water mask and step off it onto the land behind it. Placing it by hand put it
    // half a kilometre inland, which is why the river never appeared beside it.
    static Vector2 BankSpot(Vector2 anchor)
    {
        if (waterMask == null) return anchor;
        Vector2 water = anchor;
        float bd = float.MaxValue;
        for (int gz = 0; gz < waterN; gz++)
            for (int gx = 0; gx < waterN; gx++)
            {
                if (waterMask[gz * waterN + gx] == 0) continue;
                var p = new Vector2(gx * waterCell - waterHalf + waterCell * 0.5f,
                                    gz * waterCell - waterHalf + waterCell * 0.5f);
                float d = (p - anchor).sqrMagnitude;
                if (d < bd) { bd = d; water = p; }
            }
        for (int a = 0; a < 24; a++)
        {
            var dir = new Vector2(Mathf.Cos(a * Mathf.PI / 12f), Mathf.Sin(a * Mathf.PI / 12f));
            for (float d = 8f; d < 300f; d += 6f)
            {
                var q = water + dir * d;
                if (IsWaterLocal(q.x, q.y)) continue;
                var back = q + dir * 40f;
                if (IsWaterLocal(back.x, back.y)) back = q + dir * 20f;
                for (int k = 0; k < 12 && IsWaterLocal(back.x, back.y); k++) back += dir * 10f;
                Debug.Log("OSMBANK water=" + Mathf.RoundToInt(water.x) + "," + Mathf.RoundToInt(water.y)
                          + " land=" + Mathf.RoundToInt(back.x) + "," + Mathf.RoundToInt(back.y)
                          + " off=" + Mathf.RoundToInt(d));
                return back;
            }
        }
        return anchor;
    }

    static void Landmarks(Transform parent, Vector3 origin)
    {
        Vector2 at, dir;
        if (!SpawnDir(out at, out dir)) { Debug.Log("OSMLANDMARK none: no spawn street"); return; }
        // Burj Al Fateh stands on the south bank of the Blue Nile at the confluence,
        // next to the Friendship Hall, with Tuti island and its bridge across the water.
        // Walk out from the confluence until the spot is on land, not in the river.
        Vector2 spot = BankSpot(new Vector2(0f, 0f));
        Vector3 w = origin + new Vector3(spot.x, 0f, spot.y);
        LandmarkBuilder.FatehTower(parent, w);
        TowerWorld = w;
        Debug.Log("OSMLANDMARK tower at " + Mathf.RoundToInt(w.x) + "," + Mathf.RoundToInt(w.z)
                  + " spawnBearing=" + Mathf.RoundToInt(Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg));
    }

    // The empty side of the opening street: a market. Small stalls with fabric roofs
    // along the pavement, and a low wall behind them, so the ground beside the car is
    // a place and not bare dirt.
    static void Market(Transform parent, Vector3 origin)
    {
        Vector2 at, dir;
        if (!SpawnDir(out at, out dir)) return;
        Vector2 side = new Vector2(-dir.y, dir.x);
        // which side of the street has fewer buildings: that is the one to fill
        int left = 0, right = 0;
        for (int k = 0; k < bldC.Count; k++)
        {
            Vector2 v = bldC[k] - at;
            float along = Vector2.Dot(v, dir);
            if (along < 4f || along > 70f) continue;
            if (Vector2.Dot(v, side) > 6f) left++;
            else if (Vector2.Dot(v, side) < -6f) right++;
        }
        Vector2 sd = left <= right ? side : -side;
        var cloth = new Material(Shader.Find("Standard"));
        cloth.color = new Color(0.72f, 0.30f, 0.22f);
        cloth.SetFloat("_Glossiness", 0.05f);
        cloth.renderQueue = 2010;
        var cloth2 = new Material(Shader.Find("Standard"));
        cloth2.color = new Color(0.30f, 0.42f, 0.50f);
        cloth2.SetFloat("_Glossiness", 0.05f);
        cloth2.renderQueue = 2010;
        int n = 0;
        for (int i = 0; i < 9; i++)
        {
            float along = 10f + i * 6.5f;
            Vector2 p2 = at + dir * along + sd * 13.5f;
            Vector3 w = origin + new Vector3(p2.x, 0f, p2.y);
            if (Blocked(w)) continue;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            var q = Quaternion.Euler(0f, yaw, 0f);
            CityBuilder.Box(parent, "StallTable", w + Vector3.up * 0.45f, new Vector3(2.6f, 0.9f, 1.4f), MatLib.Wall(i), q);
            for (int l = 0; l < 4; l++)
            {
                float sx = (l < 2 ? -1f : 1f) * 1.2f, sz = (l % 2 == 0 ? -1f : 1f) * 0.6f;
                CityBuilder.Box(parent, "StallLeg", w + Vector3.up * 1.05f + q * new Vector3(sx, 0f, sz),
                                new Vector3(0.07f, 2.1f, 0.07f), MatLib.Metal, q);
            }
            CityBuilder.Box(parent, "StallRoof", w + Vector3.up * 2.2f, new Vector3(3.0f, 0.08f, 2.0f),
                            (i % 2 == 0) ? cloth : cloth2, q);
            n++;
        }
        // a low boundary wall behind the stalls, so the plot reads as a plot
        var wall = MatLib.Wall(3);
        for (int i = 0; i < 10; i++)
        {
            float along = 8f + i * 7f;
            Vector2 p2 = at + dir * along + sd * 19f;
            Vector3 w = origin + new Vector3(p2.x, 0f, p2.y);
            if (Blocked(w)) continue;
            CityBuilder.Box(parent, "YardWall", w + Vector3.up * 0.6f, new Vector3(0.25f, 1.2f, 7.0f), wall,
                            Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f));
        }
        Debug.Log("OSMMARKET stalls=" + n + " side=" + (left <= right ? "left" : "right"));
    }

    static void ShopSigns(Transform parent, Vector3 origin)
    {
        var font = FontLibrary.Arabic;
        int placed = 0;
        for (int i = 0; i < blds.Count && placed < 150; i++)
        {
            var p = blds[i].pts;
            if (p.Length < 3) continue;
            var c = Vector2.zero;
            for (int ci = 0; ci < p.Length; ci++) c += p[ci];
            c /= p.Length;
            if ((c - kitCentre).sqrMagnitude > 400f * 400f) continue;
            if ((i % 3) == 2) continue;
            Vector2 shift = (bldShift != null && i < bldShift.Length) ? bldShift[i] : Vector2.zero;
            c += shift;

            // the street this building fronts: the nearest road node
            Vector2 near = c;
            float bd = float.MaxValue;
            for (int k = 0; k < nodes.Count; k++)
            {
                float dx = nodes[k].x - origin.x - c.x, dz = nodes[k].z - origin.z - c.y;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; near = new Vector2(c.x + dx, c.y + dz); }
            }
            Vector2 toRoad = near - c;
            if (toRoad.sqrMagnitude < 0.01f) continue;
            toRoad.Normalize();

            // the footprint edge whose outward normal points most at the street
            int bestE = -1; float bestScore = -2f;
            Vector2 bestN = Vector2.zero; Vector2 bestMid = Vector2.zero; float bestLen = 0f;
            for (int ei = 0; ei < p.Length; ei++)
            {
                Vector2 a = p[ei], b = p[(ei + 1) % p.Length];
                Vector2 e = b - a;
                float len = e.magnitude;
                if (len < 2f) continue;
                Vector2 nrm = new Vector2(e.y, -e.x) / len;
                Vector2 mid = (a + b) * 0.5f;
                if (Vector2.Dot(nrm, mid - c) < 0f) nrm = -nrm;
                float sc = Vector2.Dot(nrm, toRoad);
                if (sc > bestScore) { bestScore = sc; bestE = ei; bestN = nrm; bestMid = mid; bestLen = len; }
            }
            if (bestE < 0 || bestScore < 0.25f) continue;

            float maxH = Mathf.Max(4f, blds[i].h * 1.35f);
            float w = Mathf.Min(bestLen * 0.8f, 5.8f);
            if (w < 2.2f) continue;

            bestMid += shift;   // the block was pulled toward the street, so the wall moved with it
            Vector3 basePos = new Vector3(bestMid.x + origin.x, 0f, bestMid.y + origin.z);
            Vector3 outward = new Vector3(bestN.x, 0f, bestN.y);
            float yaw = Mathf.Atan2(-bestN.x, -bestN.y) * Mathf.Rad2Deg;

            // shopfront: a dark plinth along the wall, then the board above it
            float plinthH = Mathf.Min(2.5f, maxH * 0.45f);
            var pm = PlinthMat();
            var plinth = CityBuilder.Box(parent, "ShopFront", basePos + outward * 0.10f + Vector3.up * (plinthH * 0.5f),
                                         new Vector3(w, plinthH, 0.22f), pm, Quaternion.Euler(0f, yaw, 0f));
            plinth.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // a door and an awning, each at a different place on the wall, so a row of
            // shopfronts stops reading as the same drawing repeated
            Vector3 along = new Vector3(-outward.z, 0f, outward.x);
            float doorOff = ((i % 3) - 1) * (w * 0.30f);
            var doorMat = AwningMat(Mathf.Abs(i * 3 + Mathf.RoundToInt(c.y)));
            CityBuilder.Box(parent, "ShopDoor", basePos + outward * 0.24f + Vector3.up * (plinthH * 0.5f) + along * doorOff,
                            new Vector3(1.05f, plinthH * 0.92f, 0.10f), doorMat, Quaternion.Euler(0f, yaw, 0f));
            float aw = w * (0.55f + 0.25f * ((i * 7) % 3));
            CityBuilder.Box(parent, "Awning", basePos + outward * 0.62f + Vector3.up * (plinthH + 0.12f),
                            new Vector3(aw, 0.12f, 1.25f), AwningMat(Mathf.Abs(i * 5 + 2)), Quaternion.Euler(0f, yaw, 0f));

            float sy = plinthH + 0.55f;
            if (sy + 0.5f > maxH) sy = Mathf.Max(1.6f, maxH - 0.6f);
            string name = ShopNames[Mathf.Abs(i * 5 + Mathf.RoundToInt(c.x)) % ShopNames.Length];
            Board(parent, basePos + outward * 0.16f + Vector3.up * sy, yaw, w, name, font);
            placed++;
        }
        Debug.Log("OSMSIGNS placed=" + placed);
    }

    static Material[] awnMats;
    static Material AwningMat(int i)
    {
        if (awnMats == null)
        {
            Color[] cols = {
                new Color(0.18f, 0.32f, 0.24f), new Color(0.46f, 0.16f, 0.14f),
                new Color(0.22f, 0.28f, 0.42f), new Color(0.62f, 0.55f, 0.40f),
                new Color(0.30f, 0.26f, 0.22f)
            };
            awnMats = new Material[cols.Length];
            for (int k = 0; k < cols.Length; k++)
            {
                var m = new Material(Shader.Find("Standard"));
                m.color = cols[k];
                m.SetFloat("_Glossiness", 0.08f);
                m.renderQueue = 2010;
                awnMats[k] = m;
            }
        }
        return awnMats[Mathf.Abs(i) % awnMats.Length];
    }

    static Material plinthMat;
    static Material PlinthMat()
    {
        if (plinthMat == null)
        {
            plinthMat = new Material(Shader.Find("Standard"));
            plinthMat.color = new Color(0.20f, 0.18f, 0.16f);
            plinthMat.SetFloat("_Glossiness", 0.05f);
            plinthMat.renderQueue = 2010;
        }
        return plinthMat;
    }


    // Street furniture along the pavements: poles and lights at a steady rhythm, and
    // odds and ends between them. Shares the kit material, so it merges with the city.
    // The street the player drives is never bare: cars parked along the kerb, kiosks
    // and carts in the gaps between buildings, low walls closing the plots, and trees
    // where the ground would otherwise be a grey patch.

    // Trees and shrubs along the water, both banks and the island. The bank strip on its
    // own read as a band of paint; the Nile through Khartoum is thick with green.
    static void BankTrees(Transform parent, Vector3 origin)
    {
        if (waterMask == null) return;
        // three greens, not one: the riverside in Khartoum is dark acacia, olive scrub
        // and lighter neem, and it grows in clumps rather than an even row
        var greens = new Material[3];
        var cols = new Color[] {
            new Color(0.20f, 0.30f, 0.16f),
            new Color(0.28f, 0.34f, 0.18f),
            new Color(0.34f, 0.44f, 0.24f)
        };
        for (int i = 0; i < 3; i++)
        {
            var m = new Material(MatLib.Greenery);
            m.color = cols[i];
            m.SetFloat("_Glossiness", 0.02f);
            m.SetFloat("_Metallic", 0f);
            greens[i] = m;
        }
        string[] trees = { "City/tree-large", "City/tree-small" };
        int placed = 0;
        int budget = 600;
        var rnd = new System.Random(4211);
        for (int gz = 1; gz < waterN - 1 && placed < budget; gz++)
            for (int gx = 1; gx < waterN - 1 && placed < budget; gx++)
            {
                if (waterMask[gz * waterN + gx] != 0) continue;
                bool shore = waterMask[gz * waterN + gx - 1] != 0 || waterMask[gz * waterN + gx + 1] != 0
                          || waterMask[(gz - 1) * waterN + gx] != 0 || waterMask[(gz + 1) * waterN + gx] != 0;
                if (!shore) continue;
                float lx = gx * waterCell - waterHalf + waterCell * 0.5f;
                float lz = gz * waterCell - waterHalf + waterCell * 0.5f;
                if ((new Vector2(lx, lz) - kitCentre).sqrMagnitude > 2000f * 2000f) continue;
                if (rnd.Next(0, 100) > 70) continue;
                // every fourth clump is a house rather than trees
                if (placed % 2 == 1)
                {
                    // the houses line the inland side of the corniche, not the water
                    // itself, so the road has a city behind it
                    float ox = 0f, oz = 0f;
                    if (waterMask[gz * waterN + gx - 1] != 0) ox = 34f;
                    else if (waterMask[gz * waterN + gx + 1] != 0) ox = -34f;
                    else if (waterMask[(gz - 1) * waterN + gx] != 0) oz = 34f;
                    else if (waterMask[(gz + 1) * waterN + gx] != 0) oz = -34f;
                    float bh = 7f + (float)rnd.NextDouble() * 9f;
                    float bw = 7f + (float)rnd.NextDouble() * 6f;
                    var bq = Quaternion.Euler(0f, (float)rnd.NextDouble() * 90f, 0f);
                    CityBuilder.Box(parent, "bank-house-" + placed,
                                    new Vector3(lx + origin.x + ox, bh * 0.5f, lz + origin.z + oz),
                                    new Vector3(bw, bh, bw * 0.8f), MatLib.Wall(placed % 4), bq);
                    placed++;
                    continue;
                }
                // trees stand behind the corniche, not in it: a clump in the road cell
                // put a tree in the middle of the carriageway
                float tox = 0f, toz = 0f;
                if (waterMask[gz * waterN + gx - 1] != 0) tox = 14f;
                else if (waterMask[gz * waterN + gx + 1] != 0) tox = -14f;
                else if (waterMask[(gz - 1) * waterN + gx] != 0) toz = 14f;
                else if (waterMask[(gz + 1) * waterN + gx] != 0) toz = -14f;
                int clump = 2 + rnd.Next(0, 2);
                for (int c = 0; c < clump && placed < budget; c++)
                {
                    var model = KitModel(trees[placed % trees.Length]);
                    if (model == null) break;
                    Vector3 w = new Vector3(lx + origin.x + tox + (float)(rnd.NextDouble() - 0.5) * 8f, 0f,
                                            lz + origin.z + toz + (float)(rnd.NextDouble() - 0.5) * 8f);
                    if (IsWaterWorld(w)) continue;
                    var go = Object.Instantiate(model, w, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), parent);
                    go.name = "bank-tree-" + placed;
                    var gm2 = greens[rnd.Next(0, 3)];
                    foreach (var rd in go.GetComponentsInChildren<Renderer>())
                    {
                        var mats = rd.sharedMaterials;
                        for (int mi = 0; mi < mats.Length; mi++) mats[mi] = gm2;
                        rd.sharedMaterials = mats;
                        rd.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var bb = KitBounds(go);
                    if (bb.size.y > 0.01f)
                    {
                        float kk = (4f + (float)rnd.NextDouble() * 3.5f) / bb.size.y;
                        go.transform.localScale = new Vector3(kk, kk * (0.85f + (float)rnd.NextDouble() * 0.4f), kk);
                        bb = KitBounds(go);
                        // a model whose bounds came back wrong scaled to a tower of
                        // green that swallowed the street; cap the height at 9.5 m
                        if (bb.size.y > 9.5f && bb.size.y > 0.01f)
                        {
                            go.transform.localScale *= 9.5f / bb.size.y;
                            bb = KitBounds(go);
                        }
                        go.transform.position += new Vector3(0f, -bb.min.y, 0f);
                    }
                    placed++;
                }
            }
        Debug.Log("OSMBANKS trees=" + placed);
    }

    static void StreetFill(Transform parent, Vector3 origin)
    {
        var mat = KitMaterial();
        int placed = 0;
        int budget = Mathf.Max(240, PerfProfile.Current.maxProps * 3);
        string[] cars = { "Models/sedan", "Models/van", "Models/taxi", "Models/suv" };
        string[] trees = { "City/tree-large", "City/tree-small" };

        for (int i = 0; i < roads.Count && placed < budget; i++)
        {
            var r = roads[i];
            if (r.width < 7) continue;
            float hw = DrawWidth(r) * 0.5f;
            // the fill runs over the whole play area now, not a ring around the old
            // spawn: the tower bank and the far streets were bare before this

            int side = 1;
            int step = 0;
            for (int k = 0; k < r.pts.Length - 1 && placed < budget; k++)
            {
                Vector2 a = r.pts[k], b = r.pts[k + 1];
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.5f) continue;
                d /= len;
                var n = new Vector2(-d.y, d.x);
                for (float t = 3f; t < len && placed < budget; t += 13f)
                {
                    Vector2 p = a + d * t + n * side * (hw + 1.1f);
                    if (NearOtherRoad(p, i, 1.2f)) { side = -side; continue; }
                    if ((p - kitCentre).sqrMagnitude < 18f * 18f) { side = -side; continue; }

                    // how far the nearest building is: a gap means a plot to fill
                    float nearest = float.MaxValue;
                    for (int bi = 0; bi < bldC.Count; bi++)
                    {
                        float dx = bldC[bi].x - p.x, dz = bldC[bi].y - p.y;
                        float dd = dx * dx + dz * dz;
                        if (dd < nearest) nearest = dd;
                    }
                    nearest = Mathf.Sqrt(nearest);

                    float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                    Vector3 w = new Vector3(p.x + origin.x, 0f, p.y + origin.z);
                    if (nearest > 16f)
                    {
                        // open ground: a kiosk with a fabric roof and a tree beside it
                        var roof = (step % 2 == 0) ? AwningMat(step) : AwningMat(step + 2);
                        CityBuilder.Box(parent, "Kiosk", w + Vector3.up * 1.1f, new Vector3(2.6f, 2.2f, 2.2f),
                                        MatLib.Wall(step), Quaternion.Euler(0f, yaw, 0f));
                        CityBuilder.Box(parent, "KioskRoof", w + Vector3.up * 2.35f, new Vector3(3.2f, 0.12f, 2.8f),
                                        roof, Quaternion.Euler(0f, yaw, 0f));
                        var tr = KitModel(trees[step % trees.Length]);
                        if (tr != null)
                        {
                            var tgo = Object.Instantiate(tr, w + new Vector3(d.x * 4f, 0f, d.y * 4f),
                                                         Quaternion.Euler(0f, yaw + 35f, 0f), parent);
                            foreach (var rd in tgo.GetComponentsInChildren<Renderer>())
                            {
                                var mats = rd.sharedMaterials;
                                for (int mi = 0; mi < mats.Length; mi++) mats[mi] = SubMaterial();
                                rd.sharedMaterials = mats;
                                rd.shadowCastingMode = ShadowCastingMode.Off;
                            }
                            var tb = KitBounds(tgo);
                            if (tb.size.y > 0.01f)
                            {
                                float kk = 6.5f / tb.size.y;
                                tgo.transform.localScale = new Vector3(kk, kk, kk);
                                tb = KitBounds(tgo);
                                tgo.transform.position += new Vector3(0f, -tb.min.y, 0f);
                            }
                        }
                        placed += 2;
                    }
                    else if (step % 2 == 1)
                    {
                        // a shopfront on the pavement: a dark glass band at ground level,
                        // a fabric awning over it and a board above, so the buildings have
                        // something to walk into instead of a blank wall
                        Vector3 face = new Vector3(p.x + origin.x - d.x * 0f, 0f, p.y + origin.z);
                        Vector3 inward = new Vector3(n.x * side, 0f, n.y * side);
                        var rot = Quaternion.Euler(0f, yaw, 0f);
                        CityBuilder.Box(parent, "ShopGlass", face + inward * 1.6f + Vector3.up * 1.6f,
                                        new Vector3(2.6f, 2.8f, 0.18f), MatLib.Dark, rot);
                        CityBuilder.Box(parent, "Awning", face + inward * 1.1f + Vector3.up * 3.35f,
                                        new Vector3(3.1f, 0.1f, 1.5f), AwningMat(step), rot);
                        CityBuilder.Box(parent, "ShopBoard", face + inward * 1.75f + Vector3.up * 4.15f,
                                        new Vector3(2.4f, 0.8f, 0.14f), MatLib.Sign(step), rot);
                        placed += 3;
                    }
                    else
                    {
                        // a car parked along the kerb, facing the way the street runs
                        var car = KitModel(cars[step % cars.Length]);
                        if (car == null) { side = -side; continue; }
                        var go = Object.Instantiate(car, w, Quaternion.Euler(0f, yaw + 90f, 0f), parent);
                        go.name = "parked-" + placed;
                        foreach (var rd in go.GetComponentsInChildren<Renderer>())
                        {
                            var mats = rd.sharedMaterials;
                            for (int mi = 0; mi < mats.Length; mi++) mats[mi] = mat;
                            rd.sharedMaterials = mats;
                            rd.shadowCastingMode = ShadowCastingMode.Off;
                        }
                        var bb = KitBounds(go);
                        if (bb.size.y > 0.01f)
                        {
                            float kk = 1.5f / bb.size.y;
                            go.transform.localScale = new Vector3(kk, kk, kk);
                            bb = KitBounds(go);
                            go.transform.position += new Vector3(0f, -bb.min.y, 0f);
                        }
                        placed++;
                    }
                    step++;
                    side = -side;
                }
            }
        }
        Debug.Log("OSMFILL placed=" + placed);
    }

    static void StreetProps(Transform parent, Vector3 origin)
    {
        var mat = KitMaterial();
        int placed = 0;
        int maxProps = PerfProfile.Current.maxProps;
        for (int i = 0; i < roads.Count && placed < maxProps; i++)
        {
            var r = roads[i];
            if (r.width < 7) continue;
            float hw = r.width * 0.5f;
            bool near = false;
            for (int k = 0; k < r.pts.Length && !near; k++)
                if ((r.pts[k] - kitCentre).sqrMagnitude < 190f * 190f) near = true;
            if (!near) continue;

            int side = 1;
            int step = 0;
            for (int k = 0; k < r.pts.Length - 1; k++)
            {
                Vector2 a = r.pts[k], b = r.pts[k + 1];
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 0.5f) continue;
                d /= len;
                var n = new Vector2(-d.y, d.x);
                for (float t = 0f; t < len; t += 26f)
                {
                    Vector2 p = a + d * t + n * side * (hw + 2.4f);
                    // never on the carriageway, and never in the first metres of the
                    // player's view: a pole in the middle of the road ruins the frame
                    if (NearOtherRoad(p, i, 1.5f)) { step++; side = -side; continue; }
                    if ((p - kitCentre).sqrMagnitude < 30f * 30f) { step++; side = -side; continue; }
                    int kind = PropKind[step % PropKind.Length];
                    var src = KitModel(PropModels[kind]);
                    if (src == null) { step++; side = -side; continue; }
                    var go = Object.Instantiate(src, new Vector3(p.x + origin.x, 0f, p.y + origin.z),
                                                Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f), parent);
                    go.name = "prop-" + placed;
                    var useMat = (kind >= 5) ? SubMaterial() : mat;
                    foreach (var rd in go.GetComponentsInChildren<Renderer>())
                    {
                        var mats = rd.sharedMaterials;
                        for (int mi = 0; mi < mats.Length; mi++) mats[mi] = useMat;
                        rd.sharedMaterials = mats;
                        rd.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    var bb = KitBounds(go);
                    if (bb.size.y > 0.01f)
                    {
                        float kk = PropHeight[kind] / bb.size.y;
                        go.transform.localScale = new Vector3(kk, kk, kk);
                        bb = KitBounds(go);
                        go.transform.position += new Vector3(0f, -bb.min.y, 0f);
                    }
                    placed++;
                    step++;
                    side = -side;
                    if (placed >= maxProps) break;
                }
                if (placed >= maxProps) break;
            }
        }
        Debug.Log("OSMPROPS placed=" + placed);
    }

    // True when a point sits on some other street's carriageway (the road mask is too
    // coarse for furniture placement, so this measures the segments themselves).
    static bool NearOtherRoad(Vector2 p, int ownRoad, float clearance)
    {
        for (int i = 0; i < roads.Count; i++)
        {
            if (i == ownRoad) continue;
            var r = roads[i];
            float need = DrawWidth(r) * 0.5f + clearance;
            float need2 = need * need;
            for (int k = 0; k < r.pts.Length - 1; k++)
            {
                Vector2 a = r.pts[k], b = r.pts[k + 1];
                Vector2 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                Vector2 c = a + ab * t;
                if ((p - c).sqrMagnitude < need2) return true;
            }
        }
        return false;
    }

    static Material boardMat;
    static Material BoardMat()
    {
        if (boardMat == null)
        {
            boardMat = new Material(Shader.Find("Standard"));
            boardMat.color = new Color(0.16f, 0.34f, 0.26f);
            boardMat.SetFloat("_Glossiness", 0.05f);
            boardMat.renderQueue = 2010;
        }
        return boardMat;
    }

    static void Board(Transform parent, Vector3 pos, float yaw, float w, string text, Font font)
    {
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var mat = BoardMat();
        var board = CityBuilder.Box(parent, "ShopBoard", pos, new Vector3(w, 0.92f, 0.16f), mat, rot);
        board.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        var go = new GameObject("ShopName");
        go.transform.SetParent(parent, false);
        // a TextMesh is read from its own -Z side, and 'rot' points its +Z into the
        // wall, so the letters sit just in front of the board, facing the street
        go.transform.position = pos - rot * new Vector3(0f, 0f, 0.11f);
        go.transform.rotation = rot;
        var tm = go.AddComponent<TextMesh>();
        if (font != null) tm.font = font;
        tm.fontSize = 72;
        tm.characterSize = 0.045f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.98f, 0.95f, 0.88f);
        tm.text = ArabicText.Shape(text);
        var mr = go.GetComponent<MeshRenderer>();
        if (font != null) mr.sharedMaterial = font.material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var fit = go.AddComponent<SignFitter>();
        fit.targetWidth = w * 0.86f;
        fit.targetHeight = 0.60f;
    }

    // ---- collision against the district's buildings ----

    static void Near(Vector3 p, List<int> outIdx)
    {
        outIdx.Clear();
        int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                List<int> list;
                if (grid.TryGetValue(Key(cx + dx, cz + dz), out list)) outIdx.AddRange(list);
            }
    }

    static readonly List<int> scratch = new List<int>();

    // Pushes a car out of any building it has driven into. Returns true on contact.
    public static bool ResolveCar(Transform self, float halfW, float halfL, ref float speed)
    {
        if (!ready) return false;
        Vector3 p = self.position;
        if (Mathf.Abs(p.x) > 760f || p.z < 420f || p.z > 1900f) return false;
        Near(p, scratch);
        bool hit = false;
        Vector3 push = Vector3.zero;
        // three passes: a corner between two buildings needs both axes resolved,
        // one pass leaves the car oscillating between them and pinned in place
        for (int pass = 0; pass < 3; pass++)
        {
            bool moved = false;
            Near(p, scratch);
            for (int i = 0; i < scratch.Count; i++)
            {
                var b = boxes[scratch[i]];
                if (p.y > b.h) continue;
                float cx = (b.minX + b.maxX) * 0.5f, cz = (b.minZ + b.maxZ) * 0.5f;
                float ex = (b.maxX - b.minX) * 0.5f + halfW, ez = (b.maxZ - b.minZ) * 0.5f + halfL;
                float dx = p.x - cx, dz = p.z - cz;
                float ox = ex - Mathf.Abs(dx), oz = ez - Mathf.Abs(dz);
                if (ox <= 0f || oz <= 0f) continue;
                hit = true;
                if (ox < oz) p.x += (dx >= 0f ? 1f : -1f) * (ox + 0.03f);
                else p.z += (dz >= 0f ? 1f : -1f) * (oz + 0.03f);
                moved = true;
            }
            if (!moved) break;
        }
        if (hit)
        {
            // a corner between two boxes can resolve back to the same spot every
            // pass; back the car out along its own axis so it is never trapped
            for (int k = 0; k < 10 && Overlaps(p, halfW, halfL); k++)
                p -= self.forward * 0.35f;

            push = p - self.position;
            self.position = p;
            // slide rather than stop: lose only the part of the travel that goes
            // into the wall, keep the part that runs along it. Killing all speed
            // is what pinned the car in corners.
            Vector3 travel = self.forward * Mathf.Sign(speed);
            if (push.sqrMagnitude > 0.000001f)
            {
                Vector3 n = push.normalized;
                float into = Vector3.Dot(travel, n);
                if (into < 0f)
                {
                    Vector3 tangent = travel - n * into;
                    if (tangent.magnitude < 0.35f)
                    {
                        // straight on into a wall: bounce back off it instead of
                        // grinding there. The player never has to work out that the
                        // car is pinned, and reverse is always available.
                        speed = -Mathf.Clamp(Mathf.Abs(speed) * 0.35f, 1.5f, 4f);
                    }
                    else speed *= Mathf.Clamp(Mathf.Max(0.4f, tangent.magnitude), 0.4f, 1f);
                }
            }
        }
        return hit;
    }

    // pure test, no mutation: is this position inside any building box?
    static bool Overlaps(Vector3 p, float halfW, float halfL)
    {
        Near(p, scratch);
        for (int i = 0; i < scratch.Count; i++)
        {
            var b = boxes[scratch[i]];
            if (p.y > b.h) continue;
            float cx = (b.minX + b.maxX) * 0.5f, cz = (b.minZ + b.maxZ) * 0.5f;
            float ex = (b.maxX - b.minX) * 0.5f + halfW, ez = (b.maxZ - b.minZ) * 0.5f + halfL;
            if (Mathf.Abs(p.x - cx) < ex && Mathf.Abs(p.z - cz) < ez) return true;
        }
        return false;
    }

    // True when a point sits inside a building footprint below its roof.
    // A building at this point, with no window: the camera needs this answer anywhere
    // on the map, while Blocked() keeps its old bounds for car collision.
    public static bool BuildingAt(Vector3 p)
    {
        if (!ready) return false;
        Near(p, scratch);
        for (int i = 0; i < scratch.Count; i++)
        {
            var b = boxes[scratch[i]];
            if (p.y > b.h) continue;
            if (p.x > b.minX && p.x < b.maxX && p.z > b.minZ && p.z < b.maxZ) return true;
        }
        return false;
    }

    public static bool Blocked(Vector3 p)
    {
        if (!ready) return false;
        if (Mathf.Abs(p.x) > 760f || p.z < 420f || p.z > 1900f) return false;
        Near(p, scratch);
        for (int i = 0; i < scratch.Count; i++)
        {
            var b = boxes[scratch[i]];
            if (p.y > b.h) continue;
            if (p.x > b.minX && p.x < b.maxX && p.z > b.minZ && p.z < b.maxZ) return true;
        }
        return false;
    }
}
