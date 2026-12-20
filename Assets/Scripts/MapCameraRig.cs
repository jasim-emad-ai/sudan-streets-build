using UnityEngine;

public class MapCameraRig : MonoBehaviour
{
    [Header("References")]
    public Camera mapCamera;
    public Transform player;

    [Header("Render Settings")]
    public RenderTexture mapTexture;

    [Header("Zoom")]
    public float minimapZoom = 100f;
    public float fullMapZoom = 300f;
    public float minimumZoom = 20f;
    public float maximumZoom = 2000f;

    [Header("Update")]
    [Range(5f, 30f)] public float renderRate = 15f;

    public bool FullMapMode { get; private set; }

    public Vector3 FocusPosition { get; private set; }

    private float timer;
    private float interval;
    private float zoom;

    private void Awake()
    {
        interval = 1f / Mathf.Max(1f, renderRate);

        if (mapCamera != null)
        {
            mapCamera.targetTexture = mapTexture;
            mapCamera.enabled = false;
            mapCamera.orthographic = true;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            mapCamera.cullingMask = LayerMask.GetMask("MapRoads");
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = 5000f;
        }

        zoom = minimapZoom;
    }

    private void LateUpdate()
    {
        if (mapCamera == null || player == null)
            return;

        timer += Time.unscaledDeltaTime;

        if (timer < interval)
            return;

        timer = 0f;

        if (!FullMapMode)
        {
            FocusPosition = player.position;
            zoom = minimapZoom;

            Vector3 forward = player.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude < 0.001f)
                forward = Vector3.forward;

            forward.Normalize();

            mapCamera.transform.SetPositionAndRotation(
                FocusPosition + Vector3.up * 1000f,
                Quaternion.LookRotation(Vector3.down, forward)
            );
        }
        else
        {
            mapCamera.transform.position =
                FocusPosition + Vector3.up * 1000f;

            mapCamera.transform.rotation =
                Quaternion.Euler(90f, 0f, 0f);
        }

        mapCamera.orthographicSize = zoom;

        mapCamera.Render();
    }

    public void SetFullMapMode(bool enabled)
    {
        FullMapMode = enabled;

        if (enabled)
        {
            FocusPosition = player != null
                ? player.position
                : FocusPosition;

            zoom = fullMapZoom;
        }
        else
        {
            zoom = minimapZoom;
        }

        timer = interval;
    }

    public void Zoom(float amount)
    {
        zoom = Mathf.Clamp(
            zoom - amount,
            minimumZoom,
            maximumZoom
        );
    }

    public void SetZoom(float value)
    {
        zoom = Mathf.Clamp(value, minimumZoom, maximumZoom);
    }

    public void Pan(Vector2 screenDelta)
    {
        if (!FullMapMode)
            return;

        float worldUnitsPerPixel =
            (zoom * 2f) / Mathf.Max(1f, Screen.height);

        FocusPosition += new Vector3(
            -screenDelta.x * worldUnitsPerPixel,
            0f,
            -screenDelta.y * worldUnitsPerPixel
        );
    }

    public Vector3 WorldToMapViewport(Vector3 worldPosition)
    {
        return mapCamera.WorldToViewportPoint(worldPosition);
    }

    public float CurrentZoom => zoom;

    public void ResetToPlayer()
    {
        if (player == null)
            return;

        FocusPosition = player.position;
        timer = interval;
    }
}
