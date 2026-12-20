using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class RouteGuidance : MonoBehaviour
{
    [Header("References")]
    public RoadPathfinder pathfinder;
    public Transform player;
    public Transform target;

    [Header("Route")]
    public float routeHeight = 0.18f;
    public float turnDetectionDistance = 25f;
    public float turnAngleThreshold = 30f;
    public float passedTurnDistance = 8f;

    [Header("Turn Arrow")]
    public Transform turnArrow;
    public float arrowHeight = 1.5f;
    public float arrowDistanceBeforeTurn = 8f;

    [Header("Update")]
    public float routeRefreshDistance = 15f;

    private LineRenderer routeLine;

    private Vector3[] routePoints;
    private int routeCount;

    private Vector3 lastStart;
    private Vector3 lastTarget;

    private int activeTurnIndex = -1;
    private Vector3 activeTurnPosition;

    private bool routeValid;

    private void Awake()
    {
        routeLine = GetComponent<LineRenderer>();

        routeLine.useWorldSpace = true;
        routeLine.positionCount = 0;
        routeLine.startWidth = 0.7f;
        routeLine.endWidth = 0.7f;
        routeLine.numCapVertices = 2;
        routeLine.numCornerVertices = 2;

        if (turnArrow != null)
            turnArrow.gameObject.SetActive(false);
    }

    private void Start()
    {
        RecalculateRoute();
    }

    private void Update()
    {
        if (player == null || target == null)
            return;

        if (!routeValid)
            return;

        float moved =
            (player.position - lastStart).sqrMagnitude;

        float targetMoved =
            (target.position - lastTarget).sqrMagnitude;

        if (moved > routeRefreshDistance * routeRefreshDistance ||
            targetMoved > 1f)
        {
            RecalculateRoute();
        }

        UpdateTurnArrow();
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        RecalculateRoute();
    }

    public void RecalculateRoute()
    {
        if (pathfinder == null ||
            player == null ||
            target == null)
        {
            routeValid = false;
            routeLine.positionCount = 0;
            return;
        }

        if (!pathfinder.FindPath(
            player.position,
            target.position,
            out List<Vector3> path))
        {
            routeValid = false;
            routeLine.positionCount = 0;
            HideArrow();
            return;
        }

        // The path starts at the graph node nearest the car, not at the car, so the
        // first leg of the route used to begin at the junction and the turn the driver
        // had to make was never part of the route at all. Put the car's own position in
        // front, so the line starts under the car and the first corner is real.
        routeCount = path.Count + 1;

        if (routePoints == null ||
            routePoints.Length < routeCount)
        {
            routePoints = new Vector3[routeCount];
        }

        Vector3 start = player.position;
        start.y += routeHeight;
        routePoints[0] = start;

        for (int i = 0; i < path.Count; i++)
        {
            Vector3 point = path[i];
            point.y += routeHeight;

            routePoints[i + 1] = point;
        }

        routeLine.positionCount = routeCount;
        routeLine.SetPositions(routePoints);

        lastStart = player.position;
        lastTarget = target.position;

        routeValid = true;

        FindNextTurn();
    }

    private void FindNextTurn()
    {
        activeTurnIndex = -1;

        // temporary: the numbers behind the turn arrow, so the reason it does or does
        // not show is a measurement and not a guess
        if (player != null && routeCount >= 2)
        {
            Vector3 leg = routePoints[1] - routePoints[0];
            Vector3 hd = player.forward; hd.y = 0f;
            leg.y = 0f;
            float a0 = (leg.sqrMagnitude > 0.01f && hd.sqrMagnitude > 0.01f)
                ? Vector3.SignedAngle(hd.normalized, leg.normalized, Vector3.up) : -999f;
            Debug.Log("TURNDBG count=" + routeCount
                      + " d0=" + Mathf.RoundToInt(Vector3.Distance(player.position, routePoints[0]))
                      + " d1=" + Mathf.RoundToInt(Vector3.Distance(player.position, routePoints[1]))
                      + " d2=" + (routeCount > 2 ? Mathf.RoundToInt(Vector3.Distance(player.position, routePoints[2])) : -1)
                      + " a0=" + Mathf.RoundToInt(a0));
        }

        if (routeCount < 3)
        {
            HideArrow();
            return;
        }

        // The first corner is often the junction the car is standing at: the route
        // leaves the car's own heading immediately, so the leg from the car to the
        // first route point is the turn to show, and the loop below would never see it
        // because it only compares two route points with each other.
        if (player != null && routeCount >= 2)
        {
            // routePoints[0] is the car itself, so the first real corner is routePoints[1].
            // When the car is standing on the junction node the first leg has no length at
            // all, and the corner that matters is the next one: the direction the route
            // leaves the junction in. The measured numbers were count=3, d1=0, a0=undefined.
            Vector3 firstLeg = routePoints[1] - routePoints[0];
            firstLeg.y = 0f;
            if (firstLeg.sqrMagnitude < 4f && routeCount >= 3)
            {
                firstLeg = routePoints[2] - routePoints[1];
                firstLeg.y = 0f;
            }
            Vector3 heading = player.forward;
            heading.y = 0f;
            if (firstLeg.sqrMagnitude > 1f && heading.sqrMagnitude > 0.01f)
            {
                float approach = Vector3.SignedAngle(heading.normalized, firstLeg.normalized, Vector3.up);
                float dist0 = Vector3.Distance(player.position, routePoints[1]);
                if (Mathf.Abs(approach) >= turnAngleThreshold && dist0 <= turnDetectionDistance)
                {
                    activeTurnIndex = 1;
                    activeTurnPosition = routePoints[1];
                    if (turnArrow != null) turnArrow.gameObject.SetActive(true);
                    return;
                }
            }
        }

        for (int i = 1; i < routeCount - 1; i++)
        {
            Vector3 incoming =
                routePoints[i] - routePoints[i - 1];

            Vector3 outgoing =
                routePoints[i + 1] - routePoints[i];

            incoming.y = 0f;
            outgoing.y = 0f;

            if (incoming.sqrMagnitude < 0.001f ||
                outgoing.sqrMagnitude < 0.001f)
                continue;

            incoming.Normalize();
            outgoing.Normalize();

            float angle = Vector3.SignedAngle(
                incoming,
                outgoing,
                Vector3.up
            );

            if (Mathf.Abs(angle) < turnAngleThreshold)
                continue;

            float distance = Vector3.Distance(
                player.position,
                routePoints[i]
            );

            if (distance > turnDetectionDistance)
                continue;

            activeTurnIndex = i;
            activeTurnPosition = routePoints[i];

            if (turnArrow != null)
                turnArrow.gameObject.SetActive(true);

            return;
        }

        HideArrow();
    }

    private void UpdateTurnArrow()
    {
        if (activeTurnIndex < 0 || turnArrow == null)
            return;

        float distance = Vector3.Distance(
            player.position,
            activeTurnPosition
        );

        if (distance <= passedTurnDistance)
        {
            HideArrow();
            FindNextTurn();
            return;
        }

        Vector3 direction =
            activeTurnPosition - player.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        direction.Normalize();

        Vector3 position =
            activeTurnPosition -
            direction * arrowDistanceBeforeTurn;

        position.y += arrowHeight;

        turnArrow.position = position;

        Vector3 outgoing =
            routePoints[activeTurnIndex + 1] -
            routePoints[activeTurnIndex];

        outgoing.y = 0f;

        if (outgoing.sqrMagnitude > 0.001f)
        {
            turnArrow.rotation =
                Quaternion.LookRotation(outgoing.normalized);
        }
    }

    private void HideArrow()
    {
        if (turnArrow != null)
            turnArrow.gameObject.SetActive(false);
    }

    public void ClearRoute()
    {
        routeValid = false;
        routeCount = 0;

        routeLine.positionCount = 0;

        HideArrow();
    }
}
