using UnityEngine;
using UnityEngine.UI;

public class FullMapController : MonoBehaviour
{
    [Header("References")]
    public MapCameraRig mapRig;
    public Transform player;
    public Transform target;

    [Header("UI")]
    public GameObject fullMapPanel;
    public RawImage fullMapImage;
    public RectTransform mapArea;

    public RectTransform playerIcon;
    public RectTransform targetIcon;

    public Button closeButton;

    [Header("Zoom")]
    public float mouseZoomSpeed = 25f;
    public float pinchZoomSpeed = 0.5f;
    public float buttonZoomStep = 30f;

    [Header("Controls")]
    public bool enableKeyboard = true;
    public bool enableMouse = true;
    public bool enableTouch = true;

    private bool isOpen;

    private Vector2 previousMousePosition;
    private bool mouseDragging;

    private float previousPinchDistance;
    private bool pinching;

    private void Start()
    {
        if (mapRig != null && fullMapImage != null)
            fullMapImage.texture = mapRig.mapTexture;

        if (fullMapPanel != null)
            fullMapPanel.SetActive(false);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        isOpen = false;
    }

    private void Update()
    {
        if (enableKeyboard && Input.GetKeyDown(KeyCode.M))
            Toggle();

        if (!isOpen)
            return;

        if (enableMouse)
            HandleMouse();

        if (enableTouch)
            HandleTouch();

        UpdateMapIcons();
    }

    public void Toggle()
    {
        if (isOpen)
            Close();
        else
            Open();
    }

    public void Open()
    {
        if (mapRig == null || fullMapPanel == null)
        {
            Debug.LogWarning(
                "FullMapController: MapRig or FullMapPanel is missing.",
                this
            );
            return;
        }

        isOpen = true;

        fullMapPanel.SetActive(true);

        mapRig.SetFullMapMode(true);
        mapRig.ResetToPlayer();

        mouseDragging = false;
        pinching = false;
    }

    public void Close()
    {
        isOpen = false;

        if (fullMapPanel != null)
            fullMapPanel.SetActive(false);

        if (mapRig != null)
            mapRig.SetFullMapMode(false);

        mouseDragging = false;
        pinching = false;
    }

    public void ZoomIn()
    {
        if (mapRig != null)
            mapRig.Zoom(buttonZoomStep);
    }

    public void ZoomOut()
    {
        if (mapRig != null)
            mapRig.Zoom(-buttonZoomStep);
    }

    public void CenterOnPlayer()
    {
        if (mapRig != null)
            mapRig.ResetToPlayer();
    }

    private void HandleMouse()
    {
        if (mapRig == null)
            return;

        if (Input.GetAxis("Mouse ScrollWheel") != 0f)
        {
            float wheel = Input.GetAxis("Mouse ScrollWheel");

            mapRig.Zoom(wheel * mouseZoomSpeed * 10f);
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (mapArea != null &&
                RectTransformUtility.RectangleContainsScreenPoint(
                    mapArea,
                    Input.mousePosition,
                    null))
            {
                previousMousePosition = Input.mousePosition;
                mouseDragging = true;
            }
        }

        if (Input.GetMouseButtonUp(0))
            mouseDragging = false;

        if (mouseDragging && Input.GetMouseButton(0))
        {
            Vector2 current = Input.mousePosition;
            Vector2 delta = current - previousMousePosition;

            mapRig.Pan(delta);

            previousMousePosition = current;
        }
    }

    private void HandleTouch()
    {
        if (mapRig == null || mapArea == null)
            return;

        if (Input.touchCount == 2)
        {
            Touch a = Input.GetTouch(0);
            Touch b = Input.GetTouch(1);

            float currentDistance = Vector2.Distance(
                a.position,
                b.position
            );

            if (pinching)
            {
                float difference =
                    currentDistance - previousPinchDistance;

                mapRig.Zoom(difference * pinchZoomSpeed);
            }

            previousPinchDistance = currentDistance;
            pinching = true;

            return;
        }

        pinching = false;

        if (Input.touchCount != 1)
            return;

        Touch touch = Input.GetTouch(0);

        if (!RectTransformUtility.RectangleContainsScreenPoint(
            mapArea,
            touch.position,
            null))
            return;

        if (touch.phase == TouchPhase.Moved)
            mapRig.Pan(touch.deltaPosition);
    }

    private void UpdateMapIcons()
    {
        if (player == null || mapRig == null)
            return;

        Vector3 playerViewport =
            mapRig.WorldToMapViewport(player.position);

        SetIconPosition(
            playerIcon,
            playerViewport
        );

        if (playerIcon != null)
        {
            Vector3 forward = player.forward;
            forward.y = 0f;

            float angle = Mathf.Atan2(
                forward.x,
                forward.z
            ) * Mathf.Rad2Deg;

            playerIcon.localRotation =
                Quaternion.Euler(0f, 0f, -angle);
        }

        if (target != null && targetIcon != null)
        {
            Vector3 targetViewport =
                mapRig.WorldToMapViewport(target.position);

            SetIconPosition(
                targetIcon,
                targetViewport
            );

            targetIcon.gameObject.SetActive(
                targetViewport.z > 0f
            );
        }
        else if (targetIcon != null)
        {
            targetIcon.gameObject.SetActive(false);
        }
    }

    private void SetIconPosition(
        RectTransform icon,
        Vector3 viewport)
    {
        if (icon == null || mapArea == null)
            return;

        Vector2 normalized = new Vector2(
            viewport.x,
            viewport.y
        );

        Rect rect = mapArea.rect;

        icon.anchoredPosition = new Vector2(
            (normalized.x - 0.5f) * rect.width,
            (normalized.y - 0.5f) * rect.height
        );
    }

    private void OnDestroy()
    {
        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);
    }
}
