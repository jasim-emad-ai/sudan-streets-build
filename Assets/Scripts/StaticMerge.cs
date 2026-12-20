using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The city is built as thousands of small objects. On a phone the draw call count
// hurts more than the vertex count, so everything static that shares a material is
// combined into one mesh per material.
public static class StaticMerge
{
    public static int Merge(Transform root, string name)
    {
        if (root == null) return 0;

        var mfs = root.GetComponentsInChildren<MeshFilter>(true);
        var groups = new Dictionary<Material, List<MeshFilter>>();
        int seen = 0, noRenderer = 0, multiMat = 0, multiSub = 0, unreadable = 0;

        for (int i = 0; i < mfs.Length; i++)
        {
            var mf = mfs[i];
            if (mf == null || mf.sharedMesh == null) continue;
            seen++;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) { noRenderer++; continue; }
            var mats = mr.sharedMaterials;
            if (mats.Length != 1 || mats[0] == null) { multiMat++; continue; }
            if (mf.sharedMesh.subMeshCount != 1) { multiSub++; continue; }
            if (!mf.sharedMesh.isReadable) { unreadable++; continue; }

            mats[0].enableInstancing = true;

            Material key = mats[0];
            List<MeshFilter> list;
            if (!groups.TryGetValue(key, out list)) { list = new List<MeshFilter>(); groups[key] = list; }
            list.Add(mf);
        }

        var holder = new GameObject(name);
        holder.transform.SetParent(root.parent, false);
        holder.transform.position = Vector3.zero;

        int merged = 0;
        foreach (var kv in groups)
        {
            var list = kv.Value;
            if (list.Count < 2) continue;   // not worth a separate draw call

            var combine = new CombineInstance[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                combine[i].mesh = list[i].sharedMesh;
                combine[i].transform = list[i].transform.localToWorldMatrix;
                combine[i].subMeshIndex = 0;
            }

            Mesh mesh;
            try
            {
                mesh = new Mesh();
                mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(combine, true, true);
                mesh.RecalculateBounds();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("MERGE skipped a group: " + e.Message);
                continue;
            }

            var child = new GameObject("Merged");
            child.transform.SetParent(holder.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr2 = child.AddComponent<MeshRenderer>();
            mr2.sharedMaterial = list[0].GetComponent<MeshRenderer>().sharedMaterial;
            mr2.shadowCastingMode = ShadowCastingMode.Off;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                Object.Destroy(list[i].gameObject);
                merged++;
            }
        }

        Debug.Log("MERGE objects merged=" + merged + " groups=" + groups.Count
                  + " seen=" + seen + " unreadable=" + unreadable + " multiMat=" + multiMat
                  + " multiSub=" + multiSub + " noRenderer=" + noRenderer);
        return merged;
    }
}
