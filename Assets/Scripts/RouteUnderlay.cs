using UnityEngine;

// Copies the route line's points onto a second, thinner line drawn just above it, so
// the ribbon reads as a road to take and the thin line as the way along it.
public class RouteUnderlay : MonoBehaviour
{
    public LineRenderer source;
    public LineRenderer line;
    public float width = 0.22f;
    public float lift = 0.06f;

    Vector3[] buffer = new Vector3[256];

    void LateUpdate()
    {
        if (source == null || line == null) return;
        int n = source.positionCount;
        if (n <= 1) { line.positionCount = 0; return; }
        if (buffer.Length < n) buffer = new Vector3[Mathf.NextPowerOfTwo(n)];
        source.GetPositions(buffer);
        for (int i = 0; i < n; i++) buffer[i].y += lift;
        line.positionCount = n;
        line.SetPositions(buffer);
        line.startWidth = width;
        line.endWidth = width;
    }
}
