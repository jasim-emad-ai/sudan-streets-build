using System.Collections.Generic;
using UnityEngine;

// Loads the Kenney Car Kit models from Resources, normalises their size and
// orientation, and hands back any wheels that are separate objects.
public static class CarModels
{
    static Shader litShader;
    static Material litMaterial;
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly Dictionary<int, Material> byColour = new Dictionary<int, Material>();

    public static Material Lit
    {
        get
        {
            if (litMaterial == null)
            {
                if (litShader == null) litShader = Resources.Load<Shader>("VertexColor");
                if (litShader == null) litShader = Shader.Find("Standard");
                litMaterial = new Material(litShader);
                litMaterial.name = "ModelLit";
            }
            return litMaterial;
        }
    }

    // One cheap material per colour the kit uses, so the parts keep their colours
    static Material LitFor(Color c, Texture tex)
    {
        // colour-only key: the kit has no textures, and GetInstanceID is obsolete in Unity 6
        int key = (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
        Material m;
        if (byColour.TryGetValue(key, out m) && m != null) return m;
        m = new Material(Lit);
        m.name = "ModelColour";
        m.color = c;
        if (tex != null) m.mainTexture = tex;
        byColour[key] = m;
        return m;
    }


    // Keeps whatever the model already has (the kit's colour atlas, if it
    // resolved) and multiplies it by a tint, so body panels take the colour
    // while glass and tyres stay dark. With no texture the result is a flat
    // colour, which is still better than white.
    public static void Tint(GameObject root, Color c)
    {
        var mrs = root.GetComponentsInChildren<MeshRenderer>();
        if (mrs.Length == 0) return;
        MeshRenderer best = null;
        float bestVol = -1f;
        for (int i = 0; i < mrs.Length; i++)
        {
            var b = mrs[i].bounds.size;
            float v = b.x * b.y * b.z;
            if (v > bestVol) { bestVol = v; best = mrs[i]; }
        }
        if (best == null || best.sharedMaterial == null) return;
        var was = best.sharedMaterial;
        int key = (Mathf.RoundToInt(c.r * 255f) << 16) | (Mathf.RoundToInt(c.g * 255f) << 8) | Mathf.RoundToInt(c.b * 255f);
        int texKey = was.mainTexture != null ? was.mainTexture.name.GetHashCode() : 0;
        int full = key * 397 ^ texKey;
        Material m;
        if (!tintCache.TryGetValue(full, out m) || m == null)
        {
            m = new Material(was);
            m.name = "ModelTint";
            m.color = new Color(c.r, c.g, c.b, was.color.a);
            tintCache[full] = m;
        }
        for (int i = 0; i < mrs.Length; i++)
            if (mrs[i].sharedMaterial == was) mrs[i].sharedMaterial = m;
    }

    static readonly Dictionary<int, Material> tintCache = new Dictionary<int, Material>();

    public static GameObject Source(string name)
    {
        GameObject g;
        if (cache.TryGetValue(name, out g)) return g;
        g = Resources.Load<GameObject>("Models/" + name);
        cache[name] = g;
        return g;
    }

    // Spawns a model centred on the parent origin, its long axis along +Z,
    // 'length' metres long, sitting on y = 0.
    public static GameObject Spawn(Transform parent, string name, float length)
    {
        var src = Source(name);
        if (src == null) return null;

        var root = new GameObject(name);
        root.transform.SetParent(parent, false);

        var inner = Object.Instantiate(src);
        inner.name = name + "_model";
        inner.transform.SetParent(root.transform, false);
        inner.transform.localPosition = Vector3.zero;
        inner.transform.localRotation = Quaternion.identity;
        inner.transform.localScale = Vector3.one;

        var renderers = inner.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return root;

        // Kenney models are metres, Y up, but some face X; turn them onto Z
        Bounds b = WorldBounds(renderers);
        if (b.size.x > b.size.z)
        {
            inner.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            b = WorldBounds(renderers);
        }

        float s = length / Mathf.Max(b.size.z, 0.0001f);
        inner.transform.localScale = Vector3.one * s;
        b = WorldBounds(renderers);

        Vector3 centre = b.center - root.transform.position;
        inner.transform.localPosition = -centre + Vector3.up * (b.size.y * 0.5f);

        // keep the kit's own per-part colours, but draw them with the cheap shader
        var mr = inner.GetComponentsInChildren<MeshRenderer>();
        for (int i = 0; i < mr.Length; i++)
        {
            var src2 = mr[i].sharedMaterial;
            Color c = src2 != null ? src2.color : Color.white;
            Texture tex = src2 != null ? src2.mainTexture : null;
            mr[i].sharedMaterial = LitFor(c, tex);
        }

        return root;
    }

    static Bounds WorldBounds(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // Kenney models keep the wheels as separate objects when the kit splits them
    public static List<Transform> FindWheels(GameObject root)
    {
        var list = new List<Transform>();
        var all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name.ToLowerInvariant().Contains("wheel")) list.Add(all[i]);
        return list;
    }
}
