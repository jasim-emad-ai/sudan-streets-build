using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class RoadPolyline
{
    public Vector3[] points;
    [Min(1f)] public float width = 6f;
    public bool oneWay;
}

public class RoadNetwork : MonoBehaviour
{
    [Header("Road Data")]
    public RoadPolyline[] roads;

    [Header("Graph Settings")]
    [Min(0.1f)] public float nodeMergeDistance = 2f;
    public bool buildOnAwake = true;

    [Serializable]
    public struct Edge
    {
        public int to;
        public float cost;

        public Edge(int destination, float distance)
        {
            to = destination;
            cost = distance;
        }
    }

    public class Node
    {
        public Vector3 position;
        public readonly List<Edge> edges = new List<Edge>(4);
    }

    private readonly List<Node> nodes = new List<Node>(4096);

    private Dictionary<Vector2Int, List<int>> spatialHash;

    private float cellSize;
    private float mergeDistanceSquared;

    public IReadOnlyList<Node> Nodes => nodes;
    public int NodeCount => nodes.Count;

    private void Awake()
    {
        if (buildOnAwake)
            BuildGraph();
    }

    public void BuildGraph()
    {
        nodes.Clear();

        cellSize = Mathf.Max(0.1f, nodeMergeDistance);
        mergeDistanceSquared = nodeMergeDistance * nodeMergeDistance;

        spatialHash = new Dictionary<Vector2Int, List<int>>(4096);

        if (roads == null)
            return;

        for (int r = 0; r < roads.Length; r++)
        {
            RoadPolyline road = roads[r];

            if (road == null || road.points == null ||
                road.points.Length < 2)
                continue;

            int previous = -1;

            for (int p = 0; p < road.points.Length; p++)
            {
                int current = GetOrCreateNode(road.points[p]);

                if (previous >= 0 && current != previous)
                {
                    AddEdge(previous, current);

                    if (!road.oneWay)
                        AddEdge(current, previous);
                }

                previous = current;
            }
        }
    }

    private Vector2Int GetCell(Vector3 position)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / cellSize),
            Mathf.FloorToInt(position.z / cellSize)
        );
    }

    private int GetOrCreateNode(Vector3 position)
    {
        Vector2Int cell = GetCell(position);

        int bestIndex = -1;
        float bestDistance = mergeDistanceSquared;

        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                Vector2Int key = new Vector2Int(
                    cell.x + x,
                    cell.y + z
                );

                if (!spatialHash.TryGetValue(key, out List<int> bucket))
                    continue;

                for (int i = 0; i < bucket.Count; i++)
                {
                    int index = bucket[i];

                    float distance =
                        HorizontalDistanceSquared(
                            nodes[index].position,
                            position
                        );

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIndex = index;
                    }
                }
            }
        }

        if (bestIndex >= 0)
            return bestIndex;

        int newIndex = nodes.Count;

        Node node = new Node
        {
            position = position
        };

        nodes.Add(node);

        if (!spatialHash.TryGetValue(cell, out List<int> list))
        {
            list = new List<int>(4);
            spatialHash.Add(cell, list);
        }

        list.Add(newIndex);

        return newIndex;
    }

    private static float HorizontalDistanceSquared(
        Vector3 a,
        Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;

        return x * x + z * z;
    }

    private void AddEdge(int from, int to)
    {
        if (from == to)
            return;

        List<Edge> edges = nodes[from].edges;

        for (int i = 0; i < edges.Count; i++)
        {
            if (edges[i].to == to)
                return;
        }

        float distance = Vector3.Distance(
            nodes[from].position,
            nodes[to].position
        );

        edges.Add(new Edge(to, distance));
    }

    public int FindNearestNode(Vector3 position)
    {
        int bestIndex = -1;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < nodes.Count; i++)
        {
            float distance = HorizontalDistanceSquared(
                nodes[i].position,
                position
            );

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    public Vector3 GetNodePosition(int index)
    {
        if (index < 0 || index >= nodes.Count)
            return Vector3.zero;

        return nodes[index].position;
    }

    public List<Edge> GetEdges(int index)
    {
        if (index < 0 || index >= nodes.Count)
            return null;

        return nodes[index].edges;
    }
}
