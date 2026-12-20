using UnityEngine;

// Walks a pedestrian along the pavement and turns them round at the ends,
// so the street has people moving through it instead of mannequins.
public class Pedestrian : MonoBehaviour
{
    public float speed = 1.25f;
    public float from = -100f;
    public float to = 100f;

    void Update()
    {
        var p = transform.position;
        p.z += speed * Time.deltaTime;
        if (p.z > to) { p.z = from; }
        transform.position = p;
        transform.rotation = Quaternion.Euler(0f, speed > 0f ? 0f : 180f, 0f);
    }
}
