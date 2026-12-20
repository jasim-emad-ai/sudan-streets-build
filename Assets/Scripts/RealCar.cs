using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The hero car: a real modelled GTO from OpenGameArt (CC-BY 3.0, brightretro),
// with its own body, glass, chrome, lights, rims and tyres. The importer gives
// us one material per part; here those are turned into proper surfaces and the
// car is given a soft contact shadow so it sits on the road.
public static class RealCar
{
    const string Path = "Models/GTO/FireGTO";

    static GameObject source;
    static bool tried;
    static readonly Dictionary<string, Material> upgraded = new Dictionary<string, Material>();
    static readonly Dictionary<int, Material> bodyColours = new Dictionary<int, Material>();
    static Material bodyOverride;

    // A flat painted body for traffic: the model's own paint texture is red, so
    // traffic gets a solid colour instead, and never red.
    static Material MakeBodyColour(Color c)
    {
        int key = (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
        Material m;
        if (bodyColours.TryGetValue(key, out m) && m != null) return m;
        m = new Material(Shader.Find("Standard"));
        m.name = "Real_BodyColour";
        m.color = c;
        m.SetFloat("_Metallic", 0.3f);
        m.SetFloat("_Glossiness", 0.86f);
        bodyColours[key] = m;
        return m;
    }
    static Material shadowMat;

    public static GameObject Source()
    {
        if (tried) return source;
        tried = true;
        source = Resources.Load<GameObject>(Path);
        if (source == null) Debug.LogWarning("RealCar: " + Path + " did not import");
        return source;
    }

    public static bool Available { get { return Source() != null; } }

    static void Transparent(Material m)
    {
        m.SetFloat("_Mode", 3f);
        m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = 3000;
    }

    static Material Make(string name, Material src)
    {
        Material m;
        if (upgraded.TryGetValue(name, out m) && m != null) return m;
        m = new Material(Shader.Find("Standard"));
        m.name = "Real_" + name;
        var tex = src != null ? src.mainTexture : null;
        if (tex != null) m.mainTexture = tex;

        switch (name)
        {
            case "Body":
                // smooth, slightly metallic paint
                m.color = new Color(0.78f, 0.10f, 0.09f);
                m.SetFloat("_Metallic", 0.25f);
                m.SetFloat("_Glossiness", 0.88f);
                break;
            case "Glass":
                m.color = new Color(0.06f, 0.08f, 0.10f, 0.62f);
                m.mainTexture = null;
                m.SetFloat("_Metallic", 0.45f);
                m.SetFloat("_Glossiness", 0.96f);
                Transparent(m);
                break;
            case "Chrome":
                m.color = new Color(0.93f, 0.93f, 0.95f);
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Glossiness", 0.95f);
                break;
            case "Rim":
                m.color = new Color(0.85f, 0.86f, 0.88f);
                m.SetFloat("_Metallic", 0.95f);
                m.SetFloat("_Glossiness", 0.82f);
                break;
            case "Tyre":
                m.color = new Color(0.06f, 0.06f, 0.065f);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.18f);
                break;
            case "FrontLights":
                m.mainTexture = null;
                m.color = new Color(0.97f, 0.96f, 0.90f);
                m.SetFloat("_Metallic", 0.1f);
                m.SetFloat("_Glossiness", 0.95f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1.0f, 0.97f, 0.85f) * 1.15f);
                break;
            case "RearLights":
                m.mainTexture = null;
                m.color = new Color(0.78f, 0.08f, 0.06f);
                m.SetFloat("_Glossiness", 0.9f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.85f, 0.06f, 0.05f) * 0.9f);
                break;
            case "Grille":
            case "BlackPlastic":
            case "WheelViewBlocker":
                m.color = new Color(0.07f, 0.07f, 0.08f);
                m.SetFloat("_Metallic", 0.2f);
                m.SetFloat("_Glossiness", 0.45f);
                break;
            case "Underside":
            case "Interior":
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.15f);
                break;
            default:
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Glossiness", 0.35f);
                break;
        }
        upgraded[name] = m;
        return m;
    }

    // Soft dark ellipse under the car, faded at the edges.
    static Material ShadowMaterial()
    {
        if (shadowMat != null) return shadowMat;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d) * 0.85f;
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a * a));
            }
        tex.Apply();
        var m = new Material(Shader.Find("Standard"));
        m.name = "CarShadow";
        m.mainTexture = tex;
        m.color = new Color(1f, 1f, 1f, 1f);
        m.SetFloat("_Glossiness", 0f);
        m.SetFloat("_Metallic", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        Transparent(m);
        shadowMat = m;
        return m;
    }

    // Spawns the car centred on the parent origin, long axis along +Z, sitting on y = 0.
    public static GameObject Spawn(Transform parent, float length, bool withShadow, out Transform[] steerPivots, out Transform[] spinners, Color bodyColour = default(Color), bool useBodyColour = false)
    {
        steerPivots = new Transform[0];
        spinners = new Transform[0];
        var src = Source();
        if (src == null) return null;
        var root = new GameObject("GTO");
        root.transform.SetParent(parent, false);
        var inst = Object.Instantiate(src);
        inst.name = "Model";
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;

        bodyOverride = useBodyColour ? MakeBodyColour(bodyColour) : null;

        var rends = inst.GetComponentsInChildren<MeshRenderer>();
        if (rends.Length == 0) { Object.Destroy(root); return null; }

        // light the parts properly
        for (int i = 0; i < rends.Length; i++)
        {
            var mrs = rends[i];
            var src2 = mrs.sharedMaterial;
            string nm = src2 != null ? src2.name : "Body";
            int cut = nm.IndexOf(" (Instance)");
            if (cut > 0) nm = nm.Substring(0, cut);
            mrs.sharedMaterial = (nm == "Body" && bodyOverride != null) ? bodyOverride : Make(nm, src2);
            mrs.shadowCastingMode = ShadowCastingMode.On;
            mrs.receiveShadows = false;
        }

        // normalise: long axis to +Z, given length, base on the ground
        var b = WorldBounds(inst);
        Vector3 size = b.size;
        if (size.x > size.z)
        {
            inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            b = WorldBounds(inst);
            size = b.size;
        }
        // the model's nose points down -Z; the game drives along +Z
        inst.transform.localRotation = inst.transform.localRotation * Quaternion.Euler(0f, 180f, 0f);
        float s = length / Mathf.Max(size.z, 0.0001f);
        inst.transform.localScale = Vector3.one * s;
        b = WorldBounds(inst);
        Vector3 centre = b.center - root.transform.position;
        inst.transform.localPosition = -centre + Vector3.up * (b.size.y * 0.5f);

        // The model's own wheels are welded into the body, so the car gets real
        // round wheels mounted on pivots: the front pair steers, all four spin.
        float wheelR = 0.345f * s;
        float wheelW = 0.235f * s;
        float track = 0.865f * s;
        float wheelbase = 1.50f * s;
        var pivots = new Transform[2];
        var spins = new Transform[4];
        int k2 = 0;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int axle = -1; axle <= 1; axle += 2)
            {
                var pivot = new GameObject("WheelPivot").transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(side * track, wheelR, axle * wheelbase);
                var spin = new GameObject("Spin").transform;
                spin.SetParent(pivot, false);
                MakeWheel(spin, wheelR, wheelW);
                if (axle > 0) pivots[side > 0 ? 1 : 0] = pivot;
                spins[k2++] = spin;
            }
        }
        steerPivots = pivots;
        spinners = spins;

        if (withShadow)
        {
            var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sh.name = "ContactShadow";
            Object.Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(root.transform, false);
            sh.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sh.transform.localScale = new Vector3(2.6f, 5.2f, 1f);
            var mr = sh.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ShadowMaterial();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        return root;
    }

    static void MakeWheel(Transform parent, float radius, float width)
    {
        var tyre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tyre.name = "Tyre";
        Object.Destroy(tyre.GetComponent<Collider>());
        tyre.transform.SetParent(parent, false);
        tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        tyre.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
        var tm = new Material(Shader.Find("Standard"));
        tm.name = "Real_TyreRound";
        tm.color = new Color(0.055f, 0.055f, 0.06f);
        tm.SetFloat("_Metallic", 0f);
        tm.SetFloat("_Glossiness", 0.22f);
        tyre.GetComponent<MeshRenderer>().sharedMaterial = tm;

        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "Rim";
        Object.Destroy(rim.GetComponent<Collider>());
        rim.transform.SetParent(parent, false);
        rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        rim.transform.localScale = new Vector3(radius * 1.34f, width * 0.62f, radius * 1.34f);
        var rm = new Material(Shader.Find("Standard"));
        rm.name = "Real_RimRound";
        rm.color = new Color(0.78f, 0.79f, 0.81f);
        rm.SetFloat("_Metallic", 0.95f);
        rm.SetFloat("_Glossiness", 0.85f);
        rim.GetComponent<MeshRenderer>().sharedMaterial = rm;

        var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hub.name = "Hub";
        Object.Destroy(hub.GetComponent<Collider>());
        hub.transform.SetParent(parent, false);
        hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        hub.transform.localScale = new Vector3(radius * 0.5f, width * 0.56f, radius * 0.5f);
        hub.GetComponent<MeshRenderer>().sharedMaterial = rm;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<MeshRenderer>();
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
