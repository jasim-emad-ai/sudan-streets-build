using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// People and traffic on the real OSM streets: pedestrians walk the pavements, cars
// drive the lanes, both following the road polylines instead of a straight line.
public class RoadActor : MonoBehaviour
{
    public Vector3[] path;
    public float speed = 1.2f;
    public float startAt = 0f;

    float[] cum;
    float total;
    float dist;

    void Start()
    {
        if (path == null || path.Length < 2) { enabled = false; return; }
        cum = new float[path.Length];
        total = 0f;
        for (int i = 1; i < path.Length; i++)
        {
            total += Vector3.Distance(path[i - 1], path[i]);
            cum[i] = total;
        }
        if (total < 2f) { enabled = false; return; }
        dist = Mathf.Repeat(startAt * total, total);
    }

    void Update()
    {
        if (cum == null || total < 2f) return;
        dist += speed * Time.deltaTime;
        if (dist >= total) dist -= total;
        if (dist < 0f) dist += total;
        int i = 1;
        while (i < cum.Length - 1 && cum[i] < dist) i++;
        float seg = Mathf.Max(0.001f, cum[i] - cum[i - 1]);
        float t = Mathf.Clamp01((dist - cum[i - 1]) / seg);
        Vector3 a = path[i - 1], b = path[i];
        transform.position = Vector3.Lerp(a, b, t);
        Vector3 d = b - a;
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
    }
}

// The walk clip carries root motion, which would slide the figure out of its lane.
// The holder travels along the road and this keeps the model's own root pinned to it.
// If the walk clip does not reach the rig (paths that do not match the instance), the
// figure stands in a T-pose, which reads worse than an empty pavement: check a bone
// after half a second and hide the mannequin if nothing moved.
public class WalkCheck : MonoBehaviour
{
    Transform bone;
    Quaternion q0;
    float t;

    void Start()
    {
        var all = GetComponentsInChildren<Transform>();
        for (int i = all.Length - 1; i >= 0; i--)
        {
            var n = all[i].name.ToLowerInvariant();
            if (n.Contains("leg") || n.Contains("arm") || n.Contains("thigh"))
            {
                bone = all[i];
                q0 = bone.localRotation;
                break;
            }
        }
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t < 0.6f) return;
        if (bone == null || Quaternion.Angle(bone.localRotation, q0) < 0.5f)
            Debug.LogWarning("STREETLIFE bone=" + (bone != null ? bone.name : "none") + " angle="
                             + (bone != null ? Quaternion.Angle(bone.localRotation, q0).ToString("F1") : "0")
                             + " skinned=" + (GetComponentInChildren<SkinnedMeshRenderer>() != null));
        enabled = false;
    }
}

// A procedural walk: the pack's clip paths never bound to the instantiated rig, so the
// figure swings its own leg and arm bones instead. It reads as walking from the street.
public class SimpleWalk : MonoBehaviour
{
    Transform lUp, rUp, lKnee, rKnee, lArm, rArm, hips;
    Quaternion lUp0, rUp0, lKnee0, rKnee0, lArm0, rArm0, hips0;
    public float rate = 1f;
    float t;

    void Start()
    {
        var all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            string n = all[i].name.ToLowerInvariant();
            if (lUp == null && n.Contains("leftupleg")) lUp = all[i];
            else if (rUp == null && n.Contains("rightupleg")) rUp = all[i];
            else if (lKnee == null && n.Contains("leftleg")) lKnee = all[i];
            else if (rKnee == null && n.Contains("rightleg")) rKnee = all[i];
            else if (lArm == null && n.Contains("leftarm")) lArm = all[i];
            else if (rArm == null && n.Contains("rightarm")) rArm = all[i];
            else if (hips == null && n.Contains("hips")) hips = all[i];
        }
        if (gameObject.name.Contains("Clone") && lUp == null)
            Debug.LogWarning("STREETLIFE no leg bones found in " + gameObject.name);
        if (lUp != null) lUp0 = lUp.localRotation;
        if (rUp != null) rUp0 = rUp.localRotation;
        if (lKnee != null) lKnee0 = lKnee.localRotation;
        if (rKnee != null) rKnee0 = rKnee.localRotation;
        if (lArm != null) lArm0 = lArm.localRotation;
        if (rArm != null) rArm0 = rArm.localRotation;
        if (hips != null) hips0 = hips.localRotation;
    }

    bool rigged;

    void Update()
    {
        t += Time.deltaTime * 3.1f * rate;
        float s = Mathf.Sin(t), c = Mathf.Cos(t);
        rigged = lUp != null || rUp != null || lArm != null;
        if (!rigged)
        {
            // no usable bones: a body sway and a small bob still read as walking from
            // the street, and a figure that never moves reads as a mannequin
            transform.localRotation = Quaternion.Euler(0f, 0f, s * 4.5f);
            var lp = transform.localPosition;
            transform.localPosition = new Vector3(lp.x, lp.y + Mathf.Abs(s) * 0.035f, lp.z);
            return;
        }
        if (lUp != null) lUp.localRotation = lUp0 * Quaternion.Euler(s * 26f, 0f, 0f);
        if (rUp != null) rUp.localRotation = rUp0 * Quaternion.Euler(-s * 26f, 0f, 0f);
        if (lKnee != null) lKnee.localRotation = lKnee0 * Quaternion.Euler(Mathf.Max(0f, -s) * 32f, 0f, 0f);
        if (rKnee != null) rKnee.localRotation = rKnee0 * Quaternion.Euler(Mathf.Max(0f, s) * 32f, 0f, 0f);
        if (lArm != null) lArm.localRotation = lArm0 * Quaternion.Euler(-s * 22f, 0f, 0f);
        if (rArm != null) rArm.localRotation = rArm0 * Quaternion.Euler(s * 22f, 0f, 0f);
        if (hips != null) hips.localRotation = hips0 * Quaternion.Euler(0f, c * 4f, 0f);
    }
}

// A pedestrian built from boxes with real pivots: the pack's rig would not take a walk
// cycle, so the figure carries its own legs and arms and swings them.
public class BoxWalker : MonoBehaviour
{
    public Transform leftLeg, rightLeg, leftArm, rightArm;
    public float rate = 1f;
    float t;

    void Update()
    {
        t += Time.deltaTime * 3.2f * rate;
        float s = Mathf.Sin(t);
        if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(s * 30f, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-s * 30f, 0f, 0f);
        if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-s * 24f, 0f, 0f);
        if (rightArm != null) rightArm.localRotation = Quaternion.Euler(s * 24f, 0f, 0f);
        var lp = transform.localPosition;
        transform.localPosition = new Vector3(lp.x, Mathf.Abs(Mathf.Sin(t)) * 0.03f, lp.z);
    }
}

public class RootLock : MonoBehaviour
{
    void LateUpdate()
    {
        var lp = transform.localPosition;
        transform.localPosition = new Vector3(0f, lp.y, 0f);
        transform.localRotation = Quaternion.identity;
    }
}

public static class StreetLife
{
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

    static GameObject Model(string name)
    {
        GameObject go;
        if (cache.TryGetValue(name, out go) && go != null) return go;
        go = Resources.Load<GameObject>(name);
        if (go != null) cache[name] = go;
        return go;
    }

    static AnimationClip LongestClip(string path)
    {
        var clips = Resources.LoadAll<AnimationClip>(path);
        AnimationClip best = null;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null && (best == null || clips[i].length > best.length)) best = clips[i];
        return best;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static readonly Color[] Shirt = {
        new Color(0.88f, 0.86f, 0.80f), new Color(0.30f, 0.42f, 0.60f),
        new Color(0.72f, 0.30f, 0.24f), new Color(0.36f, 0.46f, 0.32f),
        new Color(0.92f, 0.88f, 0.72f), new Color(0.44f, 0.36f, 0.52f)
    };

    static readonly Color[] CarTint = {
        new Color(0.86f, 0.86f, 0.84f), new Color(0.58f, 0.14f, 0.12f),
        new Color(0.20f, 0.26f, 0.38f), new Color(0.30f, 0.34f, 0.30f),
        new Color(0.80f, 0.66f, 0.24f), new Color(0.62f, 0.60f, 0.58f)
    };

    // A sub-path of a road, offset sideways by 'off' metres (pavement, or a lane).
    static Vector3[] SidePath(Vector3[] road, int from, int count, float off, float y)
    {
        int n = Mathf.Min(count, road.Length - from);
        if (n < 2) return null;
        var outPts = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 p = road[from + i];
            Vector3 dir;
            if (i == 0) dir = road[from + 1] - road[from];
            else dir = road[from + i] - road[from + i - 1];
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
            var side = new Vector3(-dir.z, 0f, dir.x);
            outPts[i] = p + side * off + new Vector3(0f, y, 0f);
        }
        return outPts;
    }

    // One low-poly person from boxes: trousers, shirt, head, and four pivoting limbs.
    static GameObject BoxPerson(Transform parent, Vector3 pos, float height, Color shirt, Color trousers, Color skin)
    {
        var root = new GameObject("ped");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        float h = height;
        float legLen = h * 0.46f, torso = h * 0.34f, headH = h * 0.16f;
        var mShirt = new Material(CarModels.Lit); mShirt.color = shirt;
        var mTrousers = new Material(CarModels.Lit); mTrousers.color = trousers;
        var mSkin = new Material(CarModels.Lit); mSkin.color = skin;

        System.Func<string, Vector3, Vector3, Material, Transform> limb =
            delegate (string name, Vector3 pivot, Vector3 size, Material m)
            {
                var pv = new GameObject(name);
                pv.transform.SetParent(root.transform, false);
                pv.transform.localPosition = pivot;
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(pv.transform, false);
                box.transform.localPosition = new Vector3(0f, -size.y * 0.5f, 0f);
                box.transform.localScale = size;
                var rd = box.GetComponent<MeshRenderer>();
                rd.sharedMaterial = m;
                rd.shadowCastingMode = ShadowCastingMode.Off;
                var col = box.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
                return pv.transform;
            };

        var lLeg = limb("legL", new Vector3(-h * 0.07f, legLen, 0f), new Vector3(h * 0.10f, legLen, h * 0.10f), mTrousers);
        var rLeg = limb("legR", new Vector3(h * 0.07f, legLen, 0f), new Vector3(h * 0.10f, legLen, h * 0.10f), mTrousers);
        var lArm = limb("armL", new Vector3(-h * 0.17f, legLen + torso * 0.92f, 0f), new Vector3(h * 0.07f, torso * 0.92f, h * 0.07f), mShirt);
        var rArm = limb("armR", new Vector3(h * 0.17f, legLen + torso * 0.92f, 0f), new Vector3(h * 0.07f, torso * 0.92f, h * 0.07f), mShirt);

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, legLen + torso * 0.5f, 0f);
        body.transform.localScale = new Vector3(h * 0.30f, torso, h * 0.18f);
        body.GetComponent<MeshRenderer>().sharedMaterial = mShirt;
        body.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var bc = body.GetComponent<Collider>(); if (bc != null) Object.Destroy(bc);

        var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0f, legLen + torso + headH * 0.5f, 0f);
        head.transform.localScale = new Vector3(h * 0.15f, headH, h * 0.15f);
        head.GetComponent<MeshRenderer>().sharedMaterial = mSkin;
        head.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var hc = head.GetComponent<Collider>(); if (hc != null) Object.Destroy(hc);

        var walk = root.AddComponent<BoxWalker>();
        walk.leftLeg = lLeg; walk.rightLeg = rLeg; walk.leftArm = lArm; walk.rightArm = rArm;
        return root;
    }

    // A Khartoum tuk-tuk: three wheels, a green canopy and a boxy cab. Built from boxes
    // because the kit has no rickshaw and the street is not Khartoum without them.
    static GameObject TukTuk(Transform parent, Vector3 pos, float yaw, Color colour)
    {
        var root = new GameObject("tuktuk");
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var body = new Material(CarModels.Lit); body.color = colour;
        var roof = new Material(CarModels.Lit); roof.color = new Color(0.10f, 0.32f, 0.24f);
        var dark = new Material(CarModels.Lit); dark.color = new Color(0.10f, 0.10f, 0.11f);
        var rot = Quaternion.Euler(0f, yaw, 0f);
        System.Func<Vector3, Vector3> off = delegate (Vector3 l) { return pos + rot * l; };
        CityBuilder.Box(root.transform, "tukCab", off(new Vector3(0f, 0.70f, 0.75f)), new Vector3(1.15f, 1.05f, 0.95f), body, rot);
        CityBuilder.Box(root.transform, "tukCabin", off(new Vector3(0f, 0.78f, -0.55f)), new Vector3(1.30f, 1.20f, 1.45f), body, rot);
        CityBuilder.Box(root.transform, "tukRoof", off(new Vector3(0f, 1.42f, -0.55f)), new Vector3(1.42f, 0.10f, 1.62f), roof, rot);
        CityBuilder.Box(root.transform, "tukSeat", off(new Vector3(0f, 0.55f, -0.55f)), new Vector3(1.24f, 0.28f, 1.10f), dark, rot);
        CityBuilder.Box(root.transform, "tukWheelF", off(new Vector3(0f, 0.28f, 1.30f)), new Vector3(0.22f, 0.56f, 0.56f), dark, rot);
        CityBuilder.Box(root.transform, "tukWheelL", off(new Vector3(-0.62f, 0.28f, -0.55f)), new Vector3(0.20f, 0.56f, 0.56f), dark, rot);
        CityBuilder.Box(root.transform, "tukWheelR", off(new Vector3(0.62f, 0.28f, -0.55f)), new Vector3(0.20f, 0.56f, 0.56f), dark, rot);
        foreach (var rd in root.GetComponentsInChildren<Renderer>()) rd.shadowCastingMode = ShadowCastingMode.Off;
        return root;
    }

    public static int Build(Transform parent, Vector3 centre, int peds, int cars, int seed)
    {
        var roads = new List<OSMBuilder.RoadPath>();
        OSMBuilder.RoadsNear(centre, 240f, 7, roads);
        if (roads.Count == 0) { Debug.Log("STREETLIFE no roads near " + centre); return 0; }
        var rng = new System.Random(seed);

        int made = 0;

        if (true)
        {
            for (int i = 0; i < peds; i++)
            {
                var r = roads[rng.Next(roads.Count)];
                int from = rng.Next(Mathf.Max(1, r.pts.Length - 1));
                int count = Mathf.Min(r.pts.Length - from, 3 + rng.Next(4));
                if (count < 2) continue;
                float side = rng.Next(2) == 0 ? -1f : 1f;
                var path = SidePath(r.pts, from, count, side * (r.width * 0.5f + 1.6f), 0.05f);
                if (path == null) continue;

                var trousers = new Color(0.22f, 0.24f, 0.30f);
                var skin = new Color(0.55f, 0.38f, 0.26f);
                var go = BoxPerson(parent, path[0], 1.62f + (float)rng.NextDouble() * 0.16f,
                                   Shirt[rng.Next(Shirt.Length)], trousers, skin);
                go.name = "ped-" + i;
                var walk = go.AddComponent<RoadActor>();
                walk.path = path;
                walk.speed = (rng.Next(2) == 0 ? -1f : 1f) * (0.95f + (float)rng.NextDouble() * 0.5f);
                walk.startAt = (float)rng.NextDouble();
                var bw = go.GetComponent<BoxWalker>();
                if (bw != null) bw.rate = 0.85f + 0.2f * (i % 3);
                made++;
            }
        }

        var carSrc = Model("Models/sedan");
        if (carSrc != null)
        {
            for (int i = 0; i < cars; i++)
            {
                var r = roads[rng.Next(roads.Count)];
                int from = rng.Next(Mathf.Max(1, r.pts.Length - 1));
                int count = Mathf.Min(r.pts.Length - from, 3 + rng.Next(5));
                if (count < 2) continue;
                float side = rng.Next(2) == 0 ? -1f : 1f;
                var path = SidePath(r.pts, from, count, side * (r.width * 0.24f), 0.12f);
                if (path == null) continue;

                if ((i % 3) == 1)
                {
                    var tuk = TukTuk(parent, path[0], 0f, new Color(0.16f, 0.42f, 0.34f));
                    tuk.name = "tuktuk-" + i;
                    var drive0 = tuk.AddComponent<RoadActor>();
                    drive0.path = path;
                    drive0.speed = (rng.Next(2) == 0 ? -1f : 1f) * (4.5f + (float)rng.NextDouble() * 2.5f);
                    drive0.startAt = (float)rng.NextDouble();
                    made++;
                    continue;
                }
                var go = Object.Instantiate(carSrc, path[0], Quaternion.identity, parent);
                go.name = "traffic-" + i;
                var tint = new Material(CarModels.Lit);
                tint.color = CarTint[rng.Next(CarTint.Length)];
                foreach (var rd in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = rd.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = tint;
                    rd.sharedMaterials = mats;
                    rd.shadowCastingMode = ShadowCastingMode.Off;
                }
                var cb = BoundsOf(go);
                if (cb.size.z > 0.01f)
                {
                    float k = 4.6f / cb.size.z;
                    go.transform.localScale = new Vector3(k, k, k);
                    cb = BoundsOf(go);
                    go.transform.position += new Vector3(0f, -cb.min.y + 0.04f, 0f);
                }
                var drive = go.AddComponent<RoadActor>();
                drive.path = path;
                drive.speed = (rng.Next(2) == 0 ? -1f : 1f) * (6.5f + (float)rng.NextDouble() * 5f);
                drive.startAt = (float)rng.NextDouble();
                made++;
            }
        }
        else Debug.LogWarning("STREETLIFE no car model");

        Debug.Log("STREETLIFE actors=" + made + " roads=" + roads.Count);
        return made;
    }
}
