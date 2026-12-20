using UnityEngine;

// Moves the single navigation target onto whatever the active job points at, so the
// minimap, the route line, the marker and the distance all follow the job.
public class NavBinder : MonoBehaviour
{
    NavSetup nav;
    CarController car;
    MissionRunner missions;
    Vector3 last = new Vector3(9999f, 0f, 0f);

    public void Init(NavSetup n, CarController c, MissionRunner m)
    {
        nav = n; car = c; missions = m;
    }

    void Update()
    {
        if (nav == null || car == null || nav.navTarget == null) return;
        if (missions == null) missions = MissionRunner.Inst;
        if (missions == null || missions.Active == null) return;
        Vector3 t = missions.TargetOf(missions.Active);
        if ((t - last).sqrMagnitude > 4f)
        {
            last = t;
            nav.navTarget.position = new Vector3(t.x, t.y + 0.2f, t.z);
            if (nav.route != null) nav.route.RecalculateRoute();
        }
    }
}
