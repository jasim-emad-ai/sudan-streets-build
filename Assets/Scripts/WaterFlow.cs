using UnityEngine;

// Drifts the ripple texture across the Nile so the water moves instead of sitting
// there as a painted sheet. Two offsets at different speeds, so the pattern never
// visibly repeats the same way twice.
public class WaterFlow : MonoBehaviour
{
    Renderer rd;
    Material mat;
    Vector2 a, b;

    void Start()
    {
        rd = GetComponent<Renderer>();
        if (rd != null) mat = rd.sharedMaterial;
        a = Vector2.zero; b = Vector2.zero;
    }

    void Update()
    {
        if (mat == null) return;
        a += new Vector2(0.008f, 0.005f) * Time.deltaTime;
        b += new Vector2(-0.005f, 0.009f) * Time.deltaTime;
        mat.mainTextureOffset = a + b;
        mat.mainTextureScale = new Vector2(1f + 0.02f * Mathf.Sin(Time.time * 0.3f), 1f);
    }
}
