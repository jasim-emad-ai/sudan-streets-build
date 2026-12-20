using UnityEngine;
using UnityEngine.UI;

public class MinimapController : MonoBehaviour
{
    [Header("References")]
    public MapCameraRig mapRig;
    public Transform player;
    public Transform target;

    [Header("UI")]
    public RawImage mapImage;
    public RectTransform mapArea;
    public RectTransform playerIcon;
    public RectTransform targetIcon;

    [Header("Zoom")]
    public float zoomStep = 20f;
    public float minimumZoom = 30f;
    public float maximumZoom = 300f;

    [Header("Refresh")]
    [Range(5f, 30f)] public float refreshRate = 15f;
    public float movementThreshold = 1f;

    private float timer;
    private float interval;
    private Vector3 previousPosition;

    private void Start()
    {
        interval = 1f / Mathf.Max(1f, refreshRate);

        if (mapRig != null)
            mapImage.texture = mapRig.mapTexture;

        if (player != null)
            previousPosition = player.position;

        if (playerIcon != null)
            playerIcon.anchoredPosition = Vector2.zero;
    }

    private void Update()
    {
        if (mapRig == null ||
            player == null ||
            mapArea == null ||
            targetIcon == null)
            return;

        if (mapRig.FullMapMode)
            return;

        timer += Time.unscaledDeltaTime;

        float movement =
            (player.position - previousPosition).sqrMagnitude;

        if (timer < interval &&
            movement < movementThreshold * movementThreshold)
            return;

        timer = 0f;
        previousPosition = player.position;

        UpdateTargetIcon();
    }

    private void UpdateTargetIcon()
    {
        if (target == null)
        {
            targetIcon.gameObject.SetActive(false);
            return;
        }

        Vector3 viewport =
            mapRig.WorldToMapViewport(target.position);

        Vector2 direction = new Vector2(
            viewport.x - 0.5f,
            viewport.y - 0.5f
        );

        bool outside = direction.sqrMagnitude > 0.20f;

        if (outside)
            direction = direction.normalized * 0.43f;

        Rect rect = mapArea.rect;

        Vector2 position = new Vector2(
            direction.x * rect.width,
            direction.y * rect.height
        );

        targetIcon.anchoredPosition = position;
        targetIcon.gameObject.SetActive(true);

        if (direction.sqrMagnitude > 0.001f)
        {
            float angle =
                Mathf.Atan2(direction.y, direction.x) *
                Mathf.Rad2Deg - 90f;

            targetIcon.localRotation =
                Quaternion.Euler(0f, 0f, angle);
        }
    }

    public void ZoomIn()
    {
        if (mapRig == null)
            return;

        mapRig.minimapZoom = Mathf.Clamp(
            mapRig.minimapZoom - zoomStep,
            minimumZoom,
            maximumZoom
        );
    }

    public void ZoomOut()
    {
        if (mapRig == null)
            return;

        mapRig.minimapZoom = Mathf.Clamp(
            mapRig.minimapZoom + zoomStep,
            minimumZoom,
            maximumZoom
        );
    }
}
