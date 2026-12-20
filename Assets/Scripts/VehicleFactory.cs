using UnityEngine;
using UnityEngine.Rendering;

public static class VehicleFactory
{
    static GameObject Root(Transform parent, string name, Vector3 pos, float rotY)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        return go;
    }

    static GameObject Part(Transform p, string name, Vector3 localPos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(p, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = size;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.On;
        return go;
    }

    static void Wheel(Transform p, Vector3 localPos, float radius, float width, Material hub)
    {
        var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        w.name = "Wheel";
        w.transform.SetParent(p, false);
        w.transform.localPosition = localPos;
        w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        w.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
        var col = w.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        w.GetComponent<MeshRenderer>().sharedMaterial = MatLib.Rubber;
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = "Hub";
        cap.transform.SetParent(p, false);
        cap.transform.localPosition = localPos;
        cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        cap.transform.localScale = new Vector3(radius * 1.1f, width * 0.52f, radius * 1.1f);
        var c2 = cap.GetComponent<Collider>();
        if (c2 != null) Object.Destroy(c2);
        cap.GetComponent<MeshRenderer>().sharedMaterial = hub;
    }

    public static CarController CreatePlayer(Transform parent, Vector3 pos, float rotY)
    {
        var root = Root(parent, "PlayerCar", pos, rotY);
        var bodyT = new GameObject("Body").transform;
        bodyT.SetParent(root.transform, false);

        // the hero car: a properly modelled GTO with real glass, chrome, lights and tyres
        if (RealCar.Available)
        {
            Transform[] hp, hs;
            var hero = RealCar.Spawn(bodyT, 4.75f, true, out hp, out hs);
            if (hero != null)
            {
                var cc2 = root.gameObject.AddComponent<CarController>();
                cc2.body = bodyT;
                cc2.steerPivots = hp;
                cc2.spinners = hs;
                return cc2;
            }
        }

        var modelCar = CreateFromModel(root.transform, bodyT, "sedan", 4.4f, pos, rotY);
        if (modelCar != null)
        {
            CarModels.Tint(bodyT.gameObject, new Color(0.62f, 0.09f, 0.08f));
            return modelCar;
        }

        var paint = MatLib.Paint;
        var glass = MatLib.Glass;
        var trim = MatLib.Metal;

        var shell = MeshUtil.Loft(new[]
        {
            new MeshUtil.Section(-2.20f, 0.42f, 0.86f, 0.72f),
            new MeshUtil.Section(-2.05f, 0.34f, 0.95f, 0.86f),
            new MeshUtil.Section(-1.70f, 0.30f, 1.00f, 0.92f),
            new MeshUtil.Section(-1.20f, 0.28f, 1.02f, 0.93f),
            new MeshUtil.Section(-0.40f, 0.28f, 1.02f, 0.93f),
            new MeshUtil.Section(0.50f, 0.28f, 1.00f, 0.92f),
            new MeshUtil.Section(1.30f, 0.30f, 0.94f, 0.90f),
            new MeshUtil.Section(1.90f, 0.34f, 0.88f, 0.84f),
            new MeshUtil.Section(2.15f, 0.42f, 0.80f, 0.74f)
        });
        var shellGo = new GameObject("Shell");
        shellGo.transform.SetParent(bodyT, false);
        shellGo.AddComponent<MeshFilter>().sharedMesh = shell;
        shellGo.AddComponent<MeshRenderer>().sharedMaterial = paint;

        var cabin = MeshUtil.Loft(new[]
        {
            new MeshUtil.Section(-1.28f, 1.00f, 1.06f, 0.80f),
            new MeshUtil.Section(-1.05f, 1.00f, 1.40f, 0.82f),
            new MeshUtil.Section(-0.75f, 1.00f, 1.50f, 0.84f),
            new MeshUtil.Section(0.10f, 1.00f, 1.50f, 0.84f),
            new MeshUtil.Section(0.55f, 1.00f, 1.34f, 0.82f),
            new MeshUtil.Section(0.95f, 1.00f, 1.06f, 0.80f)
        });
        var cabinGo = new GameObject("Greenhouse");
        cabinGo.transform.SetParent(bodyT, false);
        cabinGo.AddComponent<MeshFilter>().sharedMesh = cabin;
        cabinGo.AddComponent<MeshRenderer>().sharedMaterial = glass;

        Part(bodyT, "RoofPanel", new Vector3(0f, 1.505f, -0.32f), new Vector3(1.62f, 0.05f, 1.62f), paint);
        Part(bodyT, "PillarL", new Vector3(-0.84f, 1.24f, 0.42f), new Vector3(0.08f, 0.5f, 0.12f), paint);
        Part(bodyT, "PillarR", new Vector3(0.84f, 1.24f, 0.42f), new Vector3(0.08f, 0.5f, 0.12f), paint);

        Part(bodyT, "TailL", new Vector3(-0.58f, 0.80f, -2.19f), new Vector3(0.44f, 0.18f, 0.06f), MatLib.TailLight);
        Part(bodyT, "TailR", new Vector3(0.58f, 0.80f, -2.19f), new Vector3(0.44f, 0.18f, 0.06f), MatLib.TailLight);
        Part(bodyT, "HeadL", new Vector3(-0.56f, 0.78f, 2.14f), new Vector3(0.42f, 0.16f, 0.06f), MatLib.White);
        Part(bodyT, "HeadR", new Vector3(0.56f, 0.78f, 2.14f), new Vector3(0.42f, 0.16f, 0.06f), MatLib.White);
        Part(bodyT, "PlateB", new Vector3(0f, 0.66f, -2.21f), new Vector3(0.48f, 0.14f, 0.03f), MatLib.White);
        Part(bodyT, "BumperB", new Vector3(0f, 0.50f, -2.23f), new Vector3(1.74f, 0.26f, 0.14f), MatLib.Dark);
        Part(bodyT, "BumperF", new Vector3(0f, 0.50f, 2.20f), new Vector3(1.68f, 0.26f, 0.14f), MatLib.Dark);
        Part(bodyT, "BootLid", new Vector3(0f, 0.96f, -2.06f), new Vector3(1.66f, 0.10f, 0.30f), paint);
        Part(bodyT, "ArchFL", new Vector3(-0.99f, 0.50f, 1.35f), new Vector3(0.10f, 0.24f, 0.90f), MatLib.Dark);
        Part(bodyT, "ArchFR", new Vector3(0.99f, 0.50f, 1.35f), new Vector3(0.10f, 0.24f, 0.90f), MatLib.Dark);
        Part(bodyT, "ArchBL", new Vector3(-0.99f, 0.50f, -1.35f), new Vector3(0.10f, 0.24f, 0.90f), MatLib.Dark);
        Part(bodyT, "ArchBR", new Vector3(0.99f, 0.50f, -1.35f), new Vector3(0.10f, 0.24f, 0.90f), MatLib.Dark);
        Part(bodyT, "DoorL", new Vector3(-1.035f, 0.72f, 0f), new Vector3(0.02f, 0.50f, 0.04f), MatLib.Dark);
        Part(bodyT, "DoorR", new Vector3(1.035f, 0.72f, 0f), new Vector3(0.02f, 0.50f, 0.04f), MatLib.Dark);
        Part(bodyT, "HandleL", new Vector3(-1.04f, 0.90f, -0.35f), new Vector3(0.04f, 0.06f, 0.20f), trim);
        Part(bodyT, "HandleR", new Vector3(1.04f, 0.90f, -0.35f), new Vector3(0.04f, 0.06f, 0.20f), trim);
        Part(bodyT, "Grille", new Vector3(0f, 0.66f, 2.16f), new Vector3(0.9f, 0.2f, 0.05f), trim);
        Part(bodyT, "MirrorL", new Vector3(-0.98f, 1.12f, 0.72f), new Vector3(0.2f, 0.1f, 0.08f), trim);
        Part(bodyT, "MirrorR", new Vector3(0.98f, 1.12f, 0.72f), new Vector3(0.2f, 0.1f, 0.08f), trim);
        Part(bodyT, "SillL", new Vector3(-0.93f, 0.34f, 0f), new Vector3(0.06f, 0.12f, 2.6f), trim);
        Part(bodyT, "SillR", new Vector3(0.93f, 0.34f, 0f), new Vector3(0.06f, 0.12f, 2.6f), trim);

        var pivots = new Transform[2];
        var spinners = new Transform[4];
        Transform sp;
        pivots[0] = MakeWheel(bodyT, new Vector3(-0.86f, 0.34f, 1.35f), out sp); spinners[0] = sp;
        pivots[1] = MakeWheel(bodyT, new Vector3(0.86f, 0.34f, 1.35f), out sp); spinners[1] = sp;
        MakeWheel(bodyT, new Vector3(-0.86f, 0.34f, -1.35f), out sp); spinners[2] = sp;
        MakeWheel(bodyT, new Vector3(0.86f, 0.34f, -1.35f), out sp); spinners[3] = sp;

        var cc = root.AddComponent<CarController>();
        cc.body = bodyT;
        cc.steerPivots = pivots;
        cc.spinners = spinners;
        return cc;
    }


    // Builds a car from a Kenney model: body, steering front wheels and rolling wheels.
    static CarController CreateFromModel(Transform root, Transform bodyT, string model, float length, Vector3 pos, float rotY)
    {
        var shell = CarModels.Spawn(bodyT, model, length);
        if (shell == null) return null;

        var cc = root.gameObject.AddComponent<CarController>();
        cc.body = bodyT;

        var spinners = new System.Collections.Generic.List<Transform>();
        var pivots = new System.Collections.Generic.List<Transform>();
        var wheels = CarModels.FindWheels(shell);
        for (int i = 0; i < wheels.Count; i++)
        {
            var w = wheels[i];
            if (w.name.ToLowerInvariant().Contains("front"))
            {
                var pivot = new GameObject("SteerPivot").transform;
                pivot.SetParent(w.parent, false);
                pivot.localPosition = w.localPosition;
                pivot.localRotation = w.localRotation;
                pivot.localScale = w.localScale;
                w.SetParent(pivot, false);
                w.localPosition = Vector3.zero;
                w.localRotation = Quaternion.identity;
                pivots.Add(pivot);
            }
            spinners.Add(w);
        }
        cc.steerPivots = pivots.ToArray();
        cc.spinners = spinners.ToArray();
        return cc;
    }

    // Traffic colours. Deliberately no red: the player's car is the only red
    // vehicle on the road, so he can always tell which one is his.
    static readonly Color[] Fleet = {
        new Color(0.88f, 0.88f, 0.86f), new Color(0.13f, 0.29f, 0.60f),
        new Color(0.87f, 0.70f, 0.16f), new Color(0.16f, 0.44f, 0.30f),
        new Color(0.82f, 0.44f, 0.13f), new Color(0.63f, 0.65f, 0.67f),
        new Color(0.22f, 0.24f, 0.27f), new Color(0.30f, 0.52f, 0.60f)
    };
    static int fleetNext;

    static GameObject ModelVehicle(Transform parent, string name, Vector3 pos, float rotY, string model, float length, float halfW, float halfL, bool obstacle)
    {
        var root = Root(parent, name, pos, rotY);
        var shell = CarModels.Spawn(root.transform, model, length);
        if (shell == null) return null;
        if (!obstacle) CarModels.Tint(shell, Fleet[fleetNext++ % Fleet.Length]);
        // moving vehicles register themselves through TrafficMover
        if (obstacle) CollisionWorld.Register(root.transform, halfW, halfL);
        return root;
    }

    static Transform MakeWheel(Transform parent, Vector3 localPos, out Transform spinner)
    {
        var pivot = new GameObject("WheelPivot").transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = localPos;

        var spin = new GameObject("Spin").transform;
        spin.SetParent(pivot, false);
        spinner = spin;

        var tyre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tyre.name = "Tyre";
        tyre.transform.SetParent(spin, false);
        tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        tyre.transform.localScale = new Vector3(0.68f, 0.12f, 0.68f);
        var c1 = tyre.GetComponent<Collider>();
        if (c1 != null) Object.Destroy(c1);
        tyre.GetComponent<MeshRenderer>().sharedMaterial = MatLib.Rubber;

        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "Rim";
        rim.transform.SetParent(spin, false);
        rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        rim.transform.localScale = new Vector3(0.44f, 0.125f, 0.44f);
        var c2 = rim.GetComponent<Collider>();
        if (c2 != null) Object.Destroy(c2);
        rim.GetComponent<MeshRenderer>().sharedMaterial = MatLib.Metal;

        return pivot;
    }

    public static GameObject ParkedCar(Transform parent, Vector3 pos, float rotY)
    {
        string[] kinds = { "sedan", "suv", "taxi", "sedan-sports" };
        var built = ModelVehicle(parent, "ParkedCar", pos, rotY, kinds[Random.Range(0, kinds.Length)], 4.4f, 0.95f, 2.15f, true);
        if (built != null)
        {
            Color[] parked = {
                new Color(0.72f, 0.16f, 0.15f), new Color(0.14f, 0.30f, 0.58f),
                new Color(0.85f, 0.68f, 0.15f), new Color(0.18f, 0.42f, 0.28f),
                new Color(0.62f, 0.64f, 0.66f), new Color(0.80f, 0.42f, 0.12f),
                new Color(0.20f, 0.20f, 0.22f)
            };
            CarModels.Tint(built, parked[Random.Range(0, parked.Length)]);
            return built;
        }

        var root = Root(parent, "ParkedCar", pos, rotY);
        var paint = MatLib.Vehicle(Random.Range(2, 8));
        Part(root.transform, "Chassis", new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 0.5f, 4.2f), paint);
        Part(root.transform, "Cabin", new Vector3(0f, 1.02f, -0.2f), new Vector3(1.66f, 0.58f, 2.0f), paint);
        Part(root.transform, "Glass", new Vector3(0f, 1.08f, -0.2f), new Vector3(1.7f, 0.4f, 1.6f), MatLib.Glass);
        Wheel(root.transform, new Vector3(-0.84f, 0.34f, 1.3f), 0.34f, 0.24f, MatLib.Metal);
        Wheel(root.transform, new Vector3(0.84f, 0.34f, 1.3f), 0.34f, 0.24f, MatLib.Metal);
        Wheel(root.transform, new Vector3(-0.84f, 0.34f, -1.3f), 0.34f, 0.24f, MatLib.Metal);
        Wheel(root.transform, new Vector3(0.84f, 0.34f, -1.3f), 0.34f, 0.24f, MatLib.Metal);
        CollisionWorld.Register(root.transform, 0.95f, 2.15f);
        return root;
    }

    public static GameObject Bus(Transform parent, Vector3 pos, float rotY, int colorIdx)
    {
        var built = ModelVehicle(parent, "Bus", pos, rotY, colorIdx % 2 == 0 ? "truck" : "van", 7.4f, 1.25f, 3.75f, false);
        if (built != null) return built;

        var root = Root(parent, "Bus", pos, rotY);
        Part(root.transform, "Body", new Vector3(0f, 1.6f, 0f), new Vector3(2.4f, 2.4f, 7.4f), MatLib.Vehicle(colorIdx));
        Part(root.transform, "WindowBand", new Vector3(0f, 2.2f, 0f), new Vector3(2.44f, 0.8f, 6.6f), MatLib.Glass);
        Part(root.transform, "Stripe", new Vector3(0f, 1.05f, 0f), new Vector3(2.45f, 0.3f, 7.42f), MatLib.Vehicle(colorIdx + 3));
        Part(root.transform, "Roof", new Vector3(0f, 2.86f, 0f), new Vector3(2.2f, 0.16f, 6.8f), MatLib.Concrete);
        Part(root.transform, "Windscreen", new Vector3(0f, 1.95f, 3.72f), new Vector3(2.1f, 1.0f, 0.08f), MatLib.Glass);
        Wheel(root.transform, new Vector3(-1.1f, 0.46f, 2.4f), 0.46f, 0.3f, MatLib.Metal);
        Wheel(root.transform, new Vector3(1.1f, 0.46f, 2.4f), 0.46f, 0.3f, MatLib.Metal);
        Wheel(root.transform, new Vector3(-1.1f, 0.46f, -2.3f), 0.46f, 0.3f, MatLib.Metal);
        Wheel(root.transform, new Vector3(1.1f, 0.46f, -2.3f), 0.46f, 0.3f, MatLib.Metal);
        return root;
    }

    public static GameObject Rickshaw(Transform parent, Vector3 pos, float rotY, int colorIdx)
    {
        var root = Root(parent, "Rickshaw", pos, rotY);
        Part(root.transform, "Body", new Vector3(0f, 0.72f, 0f), new Vector3(1.2f, 0.9f, 2.0f), MatLib.Vehicle(colorIdx));
        Part(root.transform, "Canopy", new Vector3(0f, 1.55f, -0.15f), new Vector3(1.24f, 0.1f, 1.5f), MatLib.Vehicle(colorIdx + 2));
        Part(root.transform, "PostL", new Vector3(-0.56f, 1.2f, -0.8f), new Vector3(0.08f, 0.7f, 0.08f), MatLib.Metal);
        Part(root.transform, "PostR", new Vector3(0.56f, 1.2f, -0.8f), new Vector3(0.08f, 0.7f, 0.08f), MatLib.Metal);
        Part(root.transform, "Nose", new Vector3(0f, 0.5f, 1.1f), new Vector3(0.7f, 0.5f, 0.5f), MatLib.Vehicle(colorIdx));
        Wheel(root.transform, new Vector3(0f, 0.3f, 1.15f), 0.3f, 0.16f, MatLib.Metal);
        Wheel(root.transform, new Vector3(-0.62f, 0.3f, -0.7f), 0.3f, 0.16f, MatLib.Metal);
        Wheel(root.transform, new Vector3(0.62f, 0.3f, -0.7f), 0.3f, 0.16f, MatLib.Metal);
        return root;
    }

    // A moving car built from the real model, painted a fleet colour (never red).
    static GameObject TrafficCar(Transform parent, Vector3 pos, float rotY, int colourIdx)
    {
        var root = Root(parent, "TrafficCar", pos, rotY);
        Transform[] piv, spin;
        var shell = RealCar.Spawn(root.transform, 4.8f, false, out piv, out spin,
            Fleet[colourIdx % Fleet.Length], true);
        if (shell == null) { Object.Destroy(root); return null; }
        return root;
    }

    public static void SpawnTraffic(Transform parent)
    {
        bool real = RealCar.Available;
        for (int i = 0; i < 3; i++)
        {
            GameObject b = real ? TrafficCar(parent, new Vector3(3.4f, 0.02f, -210f + i * 150f), 0f, i * 2)
                                : Bus(parent, new Vector3(3.4f, 0.02f, -210f + i * 150f), 0f, i * 2);
            if (b == null) continue;
            var m = b.AddComponent<TrafficMover>();
            m.speed = 7f + i * 1.2f;
            m.dir = 1f;
            m.halfW = real ? 0.92f : 1.25f; m.halfL = real ? 2.40f : 3.75f;
        }
        for (int i = 0; i < 2; i++)
        {
            GameObject b = real ? TrafficCar(parent, new Vector3(-3.4f, 0.02f, 60f - i * 190f), 180f, i * 2 + 1)
                                : Bus(parent, new Vector3(-3.4f, 0.02f, 60f - i * 190f), 180f, i * 2 + 1);
            if (b == null) continue;
            var m = b.AddComponent<TrafficMover>();
            m.speed = 8f + i;
            m.dir = -1f;
            m.halfW = real ? 0.92f : 1.25f; m.halfL = real ? 2.40f : 3.75f;
        }
        for (int i = 0; i < 3; i++)
        {
            float z = -160f + i * 130f;
            var r = Rickshaw(parent, new Vector3(5.1f, 0.02f, z), 0f, i + 4);
            var m = r.AddComponent<TrafficMover>();
            m.speed = 4.5f + i * 0.6f;
            m.dir = 1f;
            m.halfW = 0.68f; m.halfL = 1.15f;
        }
        var r2 = Rickshaw(parent, new Vector3(-5.1f, 0.02f, -40f), 180f, 6);
        var m2 = r2.AddComponent<TrafficMover>();
        m2.speed = 5.5f;
        m2.dir = -1f;
        m2.halfW = 0.68f; m2.halfL = 1.15f;
    }
}
