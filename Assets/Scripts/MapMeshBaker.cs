using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class MapMeshBaker : MonoBehaviour
{
    public RoadNetwork network;

    [Header("Mesh Settings")]
    public float verticalOffset = 0.08f;
    public float minimumRoadWidth = 2f;

    private Mesh roadMesh;

    private readonly List<Vector3> vertices =
        new List<Vector3>(32768);

    private readonly List<int> triangles =
        new List<int>(65536);

    private readonly List<Vector2> uv =
        new List<Vector2>(32768);

    private void Start()
    {
        BuildMesh();
    }

    public void BuildMesh()
    {
        if (network == null)
            return;

        vertices.Clear();
        triangles.Clear();
        uv.Clear();

        RoadPolyline[] roads = network.roads;

        for (int r = 0; r < roads.Length; r++)
        {
            RoadPolyline road = roads[r];

            if (road == null ||
                road.points == null ||
                road.points.Length < 2)
                continue;

            float halfWidth =
                Mathf.Max(minimumRoadWidth, road.width) * 0.5f;

            for (int i = 0; i < road.points.Length - 1; i++)
            {
                Vector3 a = road.points[i];
                Vector3 b = road.points[i + 1];

                Vector3 direction = b - a;
                direction.y = 0f;

                if (direction.sqrMagnitude < 0.001f)
                    continue;

                direction.Normalize();

                Vector3 side =
                    Vector3.Cross(Vector3.up, direction) *
                    halfWidth;

                a.y += verticalOffset;
                b.y += verticalOffset;

                Vector3 v0 = a - side;
                Vector3 v1 = a + side;
                Vector3 v2 = b - side;
                Vector3 v3 = b + side;

                int index = vertices.Count;

                vertices.Add(v0);
                vertices.Add(v1);
                vertices.Add(v2);
                vertices.Add(v3);

                uv.Add(new Vector2(0, 0));
                uv.Add(new Vector2(1, 0));
                uv.Add(new Vector2(0, 1));
                uv.Add(new Vector2(1, 1));

                triangles.Add(index);
                triangles.Add(index + 2);
                triangles.Add(index + 1);

                triangles.Add(index + 2);
                triangles.Add(index + 3);
                triangles.Add(index + 1);
            }
        }

        if (roadMesh != null)
        {
            if (Application.isPlaying)
                Destroy(roadMesh);
            else
                DestroyImmediate(roadMesh);
        }

        roadMesh = new Mesh
        {
            name = "Baked_Road_Network",
            indexFormat = vertices.Count > 65535
                ? IndexFormat.UInt32
                : IndexFormat.UInt16
        };

        roadMesh.SetVertices(vertices);
        roadMesh.SetTriangles(triangles, 0);
        roadMesh.SetUVs(0, uv);

        roadMesh.RecalculateBounds();

        MeshFilter filter = GetComponent<MeshFilter>();
        filter.sharedMesh = roadMesh;

        MeshRenderer renderer = GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void OnDestroy()
    {
        if (roadMesh != null)
            Destroy(roadMesh);
    }
}
