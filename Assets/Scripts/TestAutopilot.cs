using UnityEngine;

// Test only, switched on by ?turn=1 in the page address: follows the route line the
// way a player would, so a headless run can reach the junction and photograph the turn
// arrow. It drives with the same inputs a thumb gives; nothing in the game uses it.
public class TestAutopilot : MonoBehaviour
{
    public CarController car;
    public LineRenderer route;

    void Update()
    {
        if (car == null || route == null || route.positionCount < 2) return;
        CarController.Autopilot = true;

        // aim at the route point about twelve metres ahead of the car
        Vector3 p = car.transform.position;
        int target = 1;
        float best = float.MaxValue;
        for (int i = 1; i < route.positionCount; i++)
        {
            float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(route.GetPosition(i).x, 0f, route.GetPosition(i).z));
            if (d < best && d > 10f) { best = d; target = i; }
        }
        Vector3 want = route.GetPosition(target);
        Vector3 to = want - p; to.y = 0f;
        Vector3 fwd = car.transform.forward; fwd.y = 0f;
        float ang = Vector3.SignedAngle(fwd, to, Vector3.up);

        CarController.AutoSteer = Mathf.Clamp(ang / 20f, -1f, 1f);
        // slow down for a turn, speed up on a straight
        CarController.AutoGas = Mathf.Abs(ang) > 12f ? 0.2f : 1f;
    }

    void OnDestroy()
    {
        CarController.Autopilot = false;
    }
}
