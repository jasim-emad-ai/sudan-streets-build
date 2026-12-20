using System.Collections.Generic;
using UnityEngine;

// Five jobs live on the map at once. No menu: each job is a pair of beacons in
// the world plus a line on the HUD, and finishing one puts a fresh one up.
public class MissionRunner : MonoBehaviour
{
    public static MissionRunner Inst;

    public const int Passenger = 0;
    public const int Parcel = 1;
    public const int Timed = 2;

    public class Mission
    {
        public int type;
        public Vector3 pickup;
        public Vector3 drop;
        public int fare;
        public int state;          // 0 = go to pickup, 1 = go to drop
        public float timeLimit;    // timed runs only
        public float timeLeft;
        public GameObject pickBeacon;
        public GameObject dropBeacon;
        public bool isLong;
    }

    public List<Mission> missions = new List<Mission>();

    // the one job the map and the arrow point at
    public Mission Active { get { return missions.Count > 0 ? missions[0] : null; } }
    public int earnings;
    public string flash = "";
    float flashUntil;

    CarController car;
    System.Random rng;
    Transform beaconRoot;
    Material matPick, matDrop, matTimed, matPassenger, matParcel;
    float nextSampleTime;

    void Awake()
    {
        Inst = this;
        rng = new System.Random(20261212);
    }

    public void Init(Transform parent, CarController c)
    {
        car = c;
        beaconRoot = new GameObject("Missions").transform;
        beaconRoot.SetParent(parent, false);

        matPick = Beacon(new Color(0.15f, 0.85f, 1f));
        matPassenger = Beacon(new Color(0.25f, 0.55f, 1f));
        matParcel = Beacon(new Color(1f, 0.62f, 0.12f));
        matTimed = Beacon(new Color(1f, 0.22f, 0.18f));
        matDrop = Beacon(new Color(0.2f, 1f, 0.35f));

        // One job at a time: five beacons on the map at once read as noise, and the
        // player could not tell which one the arrow meant.
        var first = new Mission();
        first.pickBeacon = MakeBeacon("Pick", beaconRoot);
        first.dropBeacon = MakeBeacon("Drop", beaconRoot);
        missions.Add(first);
        // A test switch, off in the game: with ?turn=1 in the page address the first job
        // is put on a street at right angles to the car, so the route has to turn and
        // the turn arrow can be checked before a real junction.
        if (Application.absoluteURL != null && Application.absoluteURL.Contains("turn=1"))
        {
            float bearing = Mathf.Atan2(car.transform.forward.x, car.transform.forward.z) * Mathf.Rad2Deg + 90f;
            Respawn(first, false, Parcel, bearing, 22f);
            Debug.Log("MISSION test turn job bearing=" + Mathf.RoundToInt(bearing));
        }
        else
        {
            Respawn(first, false, Parcel, 0f);
        }
    }

    static Material Beacon(Color c)
    {
        var m = new Material(MatLib.White);
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * 1.6f);
        return m;
    }

    static GameObject MakeBeacon(string name, Transform parent)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        Part(g.transform, "Post", new Vector3(0f, 3.75f, 0f), new Vector3(0.45f, 7.5f, 0.45f), Quaternion.identity);
        Part(g.transform, "Ring", new Vector3(0f, 0.08f, 0f), new Vector3(5.4f, 0.14f, 5.4f), Quaternion.identity);
        Part(g.transform, "Top", new Vector3(0f, 8.3f, 0f), new Vector3(1.4f, 1.4f, 1.4f), Quaternion.Euler(0f, 45f, 45f));
        g.SetActive(false);
        return g;
    }

    // local-space primitive: CityBuilder.Box positions in world space, which is
    // wrong for a beacon that gets moved around the map
    static void Part(Transform parent, string name, Vector3 localPos, Vector3 size, Quaternion rot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = MatLib.White;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void Paint(GameObject g, Material m)
    {
        var rs = g.GetComponentsInChildren<MeshRenderer>();
        for (int i = 0; i < rs.Length; i++) rs[i].sharedMaterial = m;
    }

    Material PickMaterial(int type)
    {
        if (type == Passenger) return matPassenger;
        if (type == Parcel) return matParcel;
        return matTimed;
    }

    void Respawn(Mission m, bool forceLong, int typeHint = -1, float bearingHint = -999f, float minBand = 60f)
    {
        if (car == null) return;
        Vector3 from = car.transform.position;
        // only streets the car can actually drive to are eligible for a job
        OSMBuilder.BuildReachability(from);

        // the street network may not reach the car's current spot, so widen the
        // search until a real street turns up rather than inventing a point
        Vector3 pickup = from;
        bool ok = false;
        float[] reach = { 320f, 900f, 2400f };
        for (int band = 0; band < reach.Length && !ok; band++)
            for (int t = 0; t < 6 && !ok; t++)
                ok = OSMBuilder.TryRoadPoint(from, minBand, reach[band], ref pickup, rng, bearingHint);

        m.isLong = forceLong || (rng.NextDouble() < 0.25);
        float minDrop = m.isLong ? 520f : 180f;
        float maxDrop = m.isLong ? 900f : 460f;

        Vector3 drop = pickup;
        bool ok2 = false;
        for (int band = 0; band < reach.Length && !ok2; band++)
            for (int t = 0; t < 6 && !ok2; t++)
                ok2 = OSMBuilder.TryRoadPoint(pickup, minDrop * (band == 0 ? 1f : 0.5f), maxDrop * (1f + band), ref drop, rng);

        if (!ok || !ok2)
        {
            // fall back to a straight offset along the street if the sampler misses
            pickup = from + new Vector3(0f, 0.05f, 140f);
            drop = from + new Vector3(0f, 0.05f, m.isLong ? 760f : 340f);
        }

        m.pickup = pickup;
        m.drop = drop;
        m.state = 0;
        m.type = typeHint >= 0 ? typeHint
            : (m.isLong && rng.NextDouble() < 0.55 ? Timed : (rng.NextDouble() < 0.5 ? Passenger : Parcel));

        float dist = Flat(pickup, drop);
        if (m.type == Passenger) m.fare = 600 + Mathf.RoundToInt(dist * 9f);
        else if (m.type == Parcel) m.fare = 400 + Mathf.RoundToInt(dist * 6f);
        else m.fare = 900 + Mathf.RoundToInt(dist * 12f);

        m.timeLimit = m.type == Timed ? dist / 8.5f + 25f : 0f;
        m.timeLeft = m.timeLimit;

        m.pickBeacon.transform.position = pickup;
        Paint(m.pickBeacon, PickMaterial(m.type));
        m.pickBeacon.SetActive(true);

        m.dropBeacon.transform.position = drop;
        Paint(m.dropBeacon, matDrop);
        m.dropBeacon.SetActive(false);
    }

    static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public Vector3 TargetOf(Mission m)
    {
        return m.state == 0 ? m.pickup : m.drop;
    }

    public float DistanceTo(Mission m)
    {
        return car == null ? 0f : Flat(car.transform.position, TargetOf(m));
    }

    void Update()
    {
        if (car == null) return;
        float dt = Time.deltaTime;

        for (int i = 0; i < missions.Count; i++)
        {
            var m = missions[i];
            Vector3 t = TargetOf(m);
            float d = Flat(car.transform.position, t);

            if (m.state == 1 && m.type == Timed)
            {
                m.timeLeft -= dt;
                if (m.timeLeft <= 0f)
                {
                    Flash(ArabicText.Shape("\u0627\u0646\u062A\u0647\u0649 \u0627\u0644\u0648\u0642\u062A"));
                    m.pickBeacon.SetActive(false);
                    m.dropBeacon.SetActive(false);
                    Respawn(m, false);
                    continue;
                }
            }

            float reach = m.state == 0 ? 9f : 11f;
            if (d > reach) continue;

            if (m.state == 0)
            {
                m.state = 1;
                m.pickBeacon.SetActive(false);
                m.dropBeacon.SetActive(true);
                if (m.type == Passenger) Flash(ArabicText.Shape("\u0627\u0644\u0631\u0627\u0643\u0628 \u0631\u0643\u0628"));
                else if (m.type == Parcel) Flash(ArabicText.Shape("\u0627\u0644\u0637\u0631\u062F \u0645\u0639\u0643"));
                else Flash(ArabicText.Shape("\u0627\u0628\u062F\u0623 \u0627\u0644\u0639\u062F"));
            }
            else
            {
                earnings += m.fare;
                // the words the player asked for on arrival, then the reward, then a
                // fresh job on the same map
                Flash(ArabicText.Shape("\u0648\u0635\u0644\u062A") + "  +" + m.fare.ToString());
                m.pickBeacon.SetActive(false);
                m.dropBeacon.SetActive(false);
                Respawn(m, false);
            }
        }
    }

    void Flash(string s)
    {
        flash = s;
        flashUntil = Time.time + 3.5f;
    }

    public bool FlashActive { get { return Time.time < flashUntil; } }

    // nearest job, the one the HUD arrow points at
    public Mission Nearest()
    {
        Mission best = null;
        float bd = float.MaxValue;
        for (int i = 0; i < missions.Count; i++)
        {
            float d = DistanceTo(missions[i]);
            if (d < bd) { bd = d; best = missions[i]; }
        }
        return best;
    }

    public static string TypeWord(int type)
    {
        if (type == Passenger) return ArabicText.Shape("\u0631\u0627\u0643\u0628");
        if (type == Parcel) return ArabicText.Shape("\u0637\u0631\u062F");
        return ArabicText.Shape("\u0648\u0642\u062A");
    }
}
