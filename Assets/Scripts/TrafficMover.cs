using UnityEngine;

public class TrafficMover : MonoBehaviour
{
    public float speed = 8f;
    public float dir = 1f;
    public float minZ = -250f;
    public float maxZ = 230f;
    public float halfW = 1.2f;
    public float halfL = 3.7f;

    float cur;
    bool registered;

    void OnEnable()
    {
        cur = speed;
        CollisionWorld.Register(transform, halfW, halfL);
        registered = true;
    }

    void OnDisable()
    {
        if (registered) { CollisionWorld.Unregister(transform); registered = false; }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float target = speed;

        // don't drive through the player: queue up behind them instead
        var player = CarController.Player;
        if (player != null)
        {
            Vector3 toP = player.transform.position - transform.position;
            float ahead = Vector3.Dot(toP, transform.forward);
            float side = Vector3.Dot(toP, transform.right);
            if (ahead > 0f && ahead < 18f && Mathf.Abs(side) < 2.8f)
                target = Mathf.Min(target, Mathf.Max(0f, Mathf.Abs(player.speed) * 0.8f));
        }

        cur = Mathf.MoveTowards(cur, target, (target < cur ? 12f : 4f) * dt);
        transform.position += transform.forward * cur * dt;

        var p = transform.position;
        if (dir > 0f && p.z > maxZ) p.z = minZ;
        else if (dir < 0f && p.z < minZ) p.z = maxZ;
        transform.position = p;
    }
}
