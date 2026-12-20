using System;
using System.Collections.Generic;
using UnityEngine;

public class RoadPathfinder : MonoBehaviour
{
    public RoadNetwork network;

    [Header("Path Settings")]
    [Min(0.1f)] public float simplificationTolerance = 3f;
    [Min(100)] public int maximumVisitedNodes = 50000;

    private float[] gScore;
    private float[] fScore;
    private int[] cameFrom;
    private bool[] closed;

    private readonly List<int> openSet = new List<int>(4096);
    private readonly List<Vector3> rawPath =
        new List<Vector3>(1024);

    private readonly List<Vector3> simplifiedPath =
        new List<Vector3>(256);

    private bool[] simplifyFlags;

    private int capacity;

    public IReadOnlyList<Vector3> CurrentPath => simplifiedPath;

    public bool FindPath(
        Vector3 startPosition,
        Vector3 targetPosition,
        out List<Vector3> result)
    {
        result = null;

        if (network == null || network.NodeCount == 0)
            return false;

        int start = network.FindNearestNode(startPosition);
        int goal = network.FindNearestNode(targetPosition);

        if (start < 0 || goal < 0)
            return false;

        if (start == goal)
        {
            simplifiedPath.Clear();
            simplifiedPath.Add(startPosition);
            simplifiedPath.Add(targetPosition);

            result = simplifiedPath;
            return true;
        }

        EnsureCapacity(network.NodeCount);

        Array.Clear(gScore, 0, capacity);
        Array.Clear(fScore, 0, capacity);
        Array.Clear(cameFrom, 0, capacity);
        Array.Clear(closed, 0, capacity);

        for (int i = 0; i < capacity; i++)
        {
            gScore[i] = float.MaxValue;
            fScore[i] = float.MaxValue;
            cameFrom[i] = -1;
        }

        openSet.Clear();
        rawPath.Clear();
        simplifiedPath.Clear();

        gScore[start] = 0f;

        fScore[start] = Vector3.Distance(
            network.GetNodePosition(start),
            network.GetNodePosition(goal)
        );

        openSet.Add(start);

        int visited = 0;
        bool found = false;

        while (openSet.Count > 0 &&
               visited < maximumVisitedNodes)
        {
            int bestPosition = 0;
            float bestScore = fScore[openSet[0]];

            for (int i = 1; i < openSet.Count; i++)
            {
                float score = fScore[openSet[i]];

                if (score < bestScore)
                {
                    bestScore = score;
                    bestPosition = i;
                }
            }

            int current = openSet[bestPosition];

            openSet.RemoveAt(bestPosition);

            if (closed[current])
                continue;

            if (current == goal)
            {
                found = true;
                break;
            }

            closed[current] = true;
            visited++;

            List<RoadNetwork.Edge> edges =
                network.GetEdges(current);

            if (edges == null)
                continue;

            for (int i = 0; i < edges.Count; i++)
            {
                RoadNetwork.Edge edge = edges[i];

                int neighbor = edge.to;

                if (closed[neighbor])
                    continue;

                float tentative =
                    gScore[current] + edge.cost;

                if (tentative >= gScore[neighbor])
                    continue;

                cameFrom[neighbor] = current;
                gScore[neighbor] = tentative;

                fScore[neighbor] =
                    tentative +
                    Vector3.Distance(
                        network.GetNodePosition(neighbor),
                        network.GetNodePosition(goal)
                    );

                if (!openSet.Contains(neighbor))
                    openSet.Add(neighbor);
            }
        }

        if (!found)
            return false;

        ReconstructPath(start, goal);

        simplifiedPath.Add(startPosition);

        for (int i = 1; i < rawPath.Count - 1; i++)
            simplifiedPath.Add(rawPath[i]);

        simplifiedPath.Add(targetPosition);

        SimplifyDouglasPeucker();

        result = simplifiedPath;

        return simplifiedPath.Count >= 2;
    }

    private void EnsureCapacity(int count)
    {
        if (capacity >= count)
            return;

        capacity = count;

        gScore = new float[capacity];
        fScore = new float[capacity];
        cameFrom = new int[capacity];
        closed = new bool[capacity];
        simplifyFlags = new bool[capacity + 2];
    }

    private void ReconstructPath(int start, int goal)
    {
        rawPath.Clear();

        int current = goal;
        int safety = 0;

        while (current != -1 && safety < capacity)
        {
            rawPath.Add(network.GetNodePosition(current));

            if (current == start)
                break;

            current = cameFrom[current];
            safety++;
        }

        rawPath.Reverse();
    }

    private void SimplifyDouglasPeucker()
    {
        int count = simplifiedPath.Count;

        if (count <= 2)
            return;

        if (simplifyFlags == null ||
            simplifyFlags.Length < count)
        {
            simplifyFlags = new bool[count];
        }

        Array.Clear(simplifyFlags, 0, count);

        simplifyFlags[0] = true;
        simplifyFlags[count - 1] = true;

        SimplifySection(
            0,
            count - 1,
            simplificationTolerance * simplificationTolerance
        );

        int write = 0;

        for (int i = 0; i < count; i++)
        {
            if (!simplifyFlags[i])
                continue;

            simplifiedPath[write] = simplifiedPath[i];
            write++;
        }

        if (write < simplifiedPath.Count)
            simplifiedPath.RemoveRange(
                write,
                simplifiedPath.Count - write
            );
    }

    private void SimplifySection(
        int first,
        int last,
        float toleranceSquared)
    {
        if (last <= first + 1)
            return;

        Vector3 a = simplifiedPath[first];
        Vector3 b = simplifiedPath[last];

        float maximumDistance = toleranceSquared;
        int selected = -1;

        for (int i = first + 1; i < last; i++)
        {
            float distance = DistanceToSegmentSquared(
                simplifiedPath[i],
                a,
                b
            );

            if (distance > maximumDistance)
            {
                maximumDistance = distance;
                selected = i;
            }
        }

        if (selected < 0)
            return;

        simplifyFlags[selected] = true;

        SimplifySection(
            first,
            selected,
            toleranceSquared
        );

        SimplifySection(
            selected,
            last,
            toleranceSquared
        );
    }

    private static float DistanceToSegmentSquared(
        Vector3 point,
        Vector3 a,
        Vector3 b)
    {
        Vector3 ab = b - a;

        float denominator = ab.sqrMagnitude;

        if (denominator < 0.0001f)
            return (point - a).sqrMagnitude;

        float t = Mathf.Clamp01(
            Vector3.Dot(point - a, ab) / denominator
        );

        Vector3 closest = a + ab * t;

        return (point - closest).sqrMagnitude;
    }
}
