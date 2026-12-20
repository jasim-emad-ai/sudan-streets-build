using UnityEngine;
using System.Collections.Generic;
using System.Text;

// One-shot startup report so the build's own console says how heavy the scene
// actually is (renderer count, material count, vertex count, frame time).
public class Diagnostics : MonoBehaviour
{
    float t;
    int frames;
    float acc;
    bool logged;

    void Update()
    {
        frames++;
        float dt = Time.unscaledDeltaTime;
        acc += dt;
        t += dt;
        if (logged || t < 5f) return;
        logged = true;

        var rends = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var mats = new HashSet<Material>();
        long verts = 0;
        int meshes = 0;
        foreach (var r in rends)
        {
            if (r.sharedMaterial != null) mats.Add(r.sharedMaterial);
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) { verts += mf.sharedMesh.vertexCount; meshes++; }
        }
        var sb = new StringBuilder();
        sb.Append("DIAG frames=").Append(frames)
          .Append(" avgMs=").Append(Mathf.RoundToInt(acc / frames * 1000f))
          .Append(" renderers=").Append(rends.Length)
          .Append(" meshes=").Append(meshes)
          .Append(" materials=").Append(mats.Count)
          .Append(" verts=").Append(verts)
          .Append(" transforms=").Append(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length)
          .Append(" gcKB=").Append(System.GC.GetTotalMemory(false) / 1024);
        Debug.Log(sb.ToString());
        ProbeScene();
    }

    // Which objects actually reach the screen, and with which material. Written because
    // a build showed the ground and the far city but no streets and no near buildings.
    static void ProbeScene()
    {
        var cam = Camera.main;
        if (cam != null)
            Debug.Log("PROBE cam=" + cam.transform.position.ToString("F1")
                      + " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane
                      + " mask=" + cam.cullingMask + " std=" + (Shader.Find("Standard") != null));
        var car = GameObject.Find("PlayerCar");
        Debug.Log("PROBE car=" + (car != null ? car.transform.position.ToString("F1") : "none"));
        Probe("ground", "OSMGround");
        Probe("roads", "OSMRoads");
        Probe("walks", "OSMWalks");
        Probe("buildings", "OSMBuildings");
        Probe("walls", "OSMWalls");
        Probe("kit", "KitBuildings");
        Probe("citymerged", "CityMerged");
        if (car == null) return;
        var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        int near150 = 0; float bd = 1e9f; string nearest = "";
        for (int i = 0; i < all.Length; i++)
        {
            var r = all[i];
            if (r == null) continue;
            float d = Vector3.Distance(r.bounds.center, car.transform.position);
            if (d < 150f) near150++;
            if (d < bd) { bd = d; nearest = r.name + "@" + Mathf.RoundToInt(d) + "m " + (r.sharedMaterial != null ? r.sharedMaterial.name : "?"); }
        }
        Debug.Log("PROBE near150=" + near150 + " of " + all.Length + " nearest=" + nearest);
        RaycastHit hit;
        if (Physics.Raycast(car.transform.position + Vector3.up * 30f, Vector3.down, out hit, 200f))
            Debug.Log("PROBE below=" + hit.collider.name + " y=" + hit.point.y.ToString("F2"));
        else
            Debug.Log("PROBE below=nothing");
    }

    static void Probe(string label, string find)
    {
        var go = GameObject.Find(find);
        if (go == null) { Debug.Log("PROBE " + label + " missing"); return; }
        var sb = new StringBuilder();
        sb.Append("PROBE ").Append(label)
          .Append(" pos=").Append(go.transform.position.ToString("F1"))
          .Append(" layer=").Append(go.layer)
          .Append(" active=").Append(go.activeInHierarchy);
        var r = go.GetComponent<Renderer>();
        if (r != null)
        {
            sb.Append(" visible=").Append(r.isVisible)
              .Append(" b=").Append(r.bounds.center.ToString("F1")).Append("/").Append(r.bounds.size.ToString("F0"));
            var m = r.sharedMaterial;
            sb.Append(" mat=").Append(m != null ? m.name : "null")
              .Append(" sh=").Append(m != null && m.shader != null ? m.shader.name : "null")
              .Append(" rq=").Append(m != null ? m.renderQueue : -1);
        }
        else
        {
            int kids = go.GetComponentsInChildren<Renderer>(true).Length;
            sb.Append(" noRenderer kids=").Append(kids);
            var kidsR = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < kidsR.Length && i < 3; i++)
            {
                var kr = kidsR[i];
                sb.Append(" | ").Append(kr.name)
                  .Append(" vis=").Append(kr.isVisible)
                  .Append(" b=").Append(kr.bounds.center.ToString("F0")).Append("/").Append(kr.bounds.size.ToString("F0"))
                  .Append(" mat=").Append(kr.sharedMaterial != null ? kr.sharedMaterial.name : "null");
            }
        }
        Debug.Log(sb.ToString());
    }

    void Start()
    {
        var mfs = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
        var byName = new System.Collections.Generic.Dictionary<string, int>();
        var cnt = new System.Collections.Generic.Dictionary<string, int>();
        int total = 0;
        for (int i = 0; i < mfs.Length; i++)
        {
            var m = mfs[i].sharedMesh;
            if (m == null) continue;
            string key = mfs[i].name;
            int k = key.IndexOf('(');
            if (k > 0) key = key.Substring(0, k);
            int vc = m.vertexCount;
            total += vc;
            if (!byName.ContainsKey(key)) { byName[key] = 0; cnt[key] = 0; }
            byName[key] += vc;
            cnt[key] += 1;
        }
        var keys = new System.Collections.Generic.List<string>(byName.Keys);
        keys.Sort(delegate (string a, string b) { return byName[b].CompareTo(byName[a]); });
        Debug.Log("VERTS total=" + total + " meshes=" + mfs.Length);
        for (int i = 0; i < keys.Count && i < 12; i++)
            Debug.Log("VERTS " + keys[i] + " verts=" + byName[keys[i]] + " meshes=" + cnt[keys[i]]);
    }
}
