using UnityEngine;

// Drives one car up the review street and wraps it round, so the frame is not a still life.
public class MovingCar : MonoBehaviour
{
    public float speed = 7f;
    public float from = -120f;
    public float to = 120f;

    void Update()
    {
        var p = transform.position;
        p.z += speed * Time.deltaTime;
        if (p.z > to) p.z = from;
        transform.position = p;
    }
}
