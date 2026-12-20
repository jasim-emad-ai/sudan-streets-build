using UnityEngine;

// Renders the scene into a smaller offscreen buffer and stretches it to the
// screen. The fill-rate saving is the main win on a mid-range phone.
[DefaultExecutionOrder(-100)]
public class LowResRenderer : MonoBehaviour
{
    public static float Scale = 0.75f;
    public static RenderTexture Scene;

    Camera target;
    RenderTexture rt;
    int lastW, lastH;

    public static void Attach(Camera main)
    {
        var go = new GameObject("LowResBlit");
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 0;
        cam.depth = main.depth + 10f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = false;
        var lr = go.AddComponent<LowResRenderer>();
        lr.target = main;
        lr.Ensure();
    }

    void Ensure()
    {
        if (target == null) return;
        int w = Mathf.Max(2, Mathf.RoundToInt(Screen.width * Scale));
        int h = Mathf.Max(2, Mathf.RoundToInt(Screen.height * Scale));
        if (rt != null && lastW == w && lastH == h) return;
        if (rt != null)
        {
            target.targetTexture = null;
            rt.Release();
            Destroy(rt);
        }
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.Default);
        rt.name = "LowResScene";
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.Create();
        target.targetTexture = rt;
        Scene = rt;
        lastW = w;
        lastH = h;
    }

    void Update() { Ensure(); }

    void OnDestroy()
    {
        if (target != null) target.targetTexture = null;
        if (Scene == rt) Scene = null;
        if (rt != null) { rt.Release(); Destroy(rt); }
    }
}
