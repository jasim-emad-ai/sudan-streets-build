using UnityEngine;

public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public CarController car;

    public float baseBack = 10.6f;
    public float extraBack = 3.2f;
    public float baseHeight = 4.4f;
    public float extraHeight = 0.9f;
    public float lookHeight = 1.8f;
    public float stiffness = 5.5f;

    Camera cam;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (car == null) car = target.GetComponent<CarController>();

        float t = car != null ? Mathf.Clamp01(Mathf.Abs(car.speed) / 30f) : 0f;
        Vector3 offset = new Vector3(0f, baseHeight + extraHeight * t, -(baseBack + extraBack * t));

        Vector3 want = target.position + target.rotation * offset;
        float k = 1f - Mathf.Exp(-(stiffness - 1.6f * t) * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, want, k);

        // do not sit inside a building: walk back toward the car until clear
        if (OSMBuilder.Blocked(transform.position))
        {
            Vector3 from = target.position + Vector3.up * 1.6f;
            Vector3 best = from;
            for (int i = 1; i <= 8; i++)
            {
                Vector3 p2 = Vector3.Lerp(from, transform.position, i / 8f);
                if (OSMBuilder.Blocked(p2)) break;
                best = p2;
            }
            transform.position = best;
        }

        Vector3 look = target.position + Vector3.up * lookHeight + target.forward * (4f + 3f * t);
        Vector3 dirv = look - transform.position;
        if (dirv.sqrMagnitude > 0.001f)
        {
            float k2 = 1f - Mathf.Exp(-stiffness * 2.2f * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dirv), k2);
        }
        if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 62f + 7f * t, 1f - Mathf.Exp(-4f * Time.deltaTime));
    }
}
