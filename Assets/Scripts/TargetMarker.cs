using UnityEngine;
using UnityEngine.UI;

public class TargetMarker : MonoBehaviour
{
    [Header("References")]
    public Transform player;
    public Transform target;
    public Camera mainCamera;

    [Header("World Marker")]
    public Transform lightColumn;
    public Transform groundRing;
    public float columnHeight = 5f;
    public float ringHeight = 0.15f;

    [Header("UI")]
    public Text distanceText;
    public RectTransform offscreenArrow;
    public RectTransform screenArea;

    [Header("Settings")]
    public float updateInterval = 0.2f;
    public float screenMargin = 65f;
    public float heightOffset = 0.5f;

    private float timer;
    private int previousDistance = -1;

    private void Start()
    {
        if (target != null)
            SetTarget(target);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;

        if (target == null)
        {
            if (lightColumn != null)
                lightColumn.gameObject.SetActive(false);

            if (groundRing != null)
                groundRing.gameObject.SetActive(false);

            if (offscreenArrow != null)
                offscreenArrow.gameObject.SetActive(false);

            return;
        }

        if (lightColumn != null)
            lightColumn.gameObject.SetActive(true);

        if (groundRing != null)
            groundRing.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (player == null || target == null)
            return;

        UpdateWorldMarker();

        timer += Time.deltaTime;

        if (timer >= updateInterval)
        {
            timer = 0f;

            UpdateDistance();
            UpdateOffscreenArrow();
        }
    }

    private void UpdateWorldMarker()
    {
        Vector3 position = target.position;

        if (lightColumn != null)
        {
            lightColumn.position = position +
                Vector3.up * (columnHeight * 0.5f);

            lightColumn.localScale = new Vector3(
                lightColumn.localScale.x,
                columnHeight * 0.5f,
                lightColumn.localScale.z
            );
        }

        if (groundRing != null)
        {
            Vector3 ringPosition = position;
            ringPosition.y += ringHeight;

            groundRing.position = ringPosition;

            groundRing.Rotate(
                Vector3.up,
                35f * Time.deltaTime,
                Space.World
            );
        }
    }

    private void UpdateDistance()
    {
        if (distanceText == null)
            return;

        float distance = Vector3.Distance(
            player.position,
            target.position
        );

        int meters = Mathf.RoundToInt(distance);

        if (meters == previousDistance)
            return;

        previousDistance = meters;

        distanceText.text = meters.ToString() + " م";
    }

    private void UpdateOffscreenArrow()
    {
        if (mainCamera == null ||
            offscreenArrow == null ||
            screenArea == null)
            return;

        Vector3 viewport =
            mainCamera.WorldToViewportPoint(target.position);

        bool visible =
            viewport.z > 0f &&
            viewport.x >= 0f &&
            viewport.x <= 1f &&
            viewport.y >= 0f &&
            viewport.y <= 1f;

        offscreenArrow.gameObject.SetActive(!visible);

        if (visible)
            return;

        Vector3 screenPosition =
            mainCamera.WorldToScreenPoint(target.position);

        Vector2 center = new Vector2(
            Screen.width * 0.5f,
            Screen.height * 0.5f
        );

        Vector2 direction = new Vector2(
            screenPosition.x - center.x,
            screenPosition.y - center.y
        );

        if (viewport.z < 0f)
            direction = -direction;

        if (direction.sqrMagnitude < 0.001f)
            direction = Vector2.up;

        direction.Normalize();

        float halfWidth =
            Screen.width * 0.5f - screenMargin;

        float halfHeight =
            Screen.height * 0.5f - screenMargin;

        float scaleX = Mathf.Abs(direction.x) > 0.001f
            ? halfWidth / Mathf.Abs(direction.x)
            : float.MaxValue;

        float scaleY = Mathf.Abs(direction.y) > 0.001f
            ? halfHeight / Mathf.Abs(direction.y)
            : float.MaxValue;

        float scale = Mathf.Min(scaleX, scaleY);

        Vector2 screenPoint = center + direction * scale;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            screenArea,
            screenPoint,
            null,
            out Vector2 localPoint
        );

        offscreenArrow.anchoredPosition = localPoint;

        float angle =
            Mathf.Atan2(direction.y, direction.x) *
            Mathf.Rad2Deg - 90f;

        offscreenArrow.localRotation =
            Quaternion.Euler(0f, 0f, angle);
    }
}
