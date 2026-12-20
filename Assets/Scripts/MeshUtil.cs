using System.Collections.Generic;
using UnityEngine;

public static class MeshUtil
{
    public struct Section
    {
        public float z, y0, y1, hw;
        public Section(float z, float y0, float y1, float hw) { this.z = z; this.y0 = y0; this.y1 = y1; this.hw = hw; }
    }

    // Closed lofted solid through a list of rectangular cross sections.
    public static Mesh Loft(Section[] s)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < s.Length; i++)
        {
            verts.Add(new Vector3(-s[i].hw, s[i].y0, s[i].z));
            verts.Add(new Vector3(-s[i].hw, s[i].y1, s[i].z));
            verts.Add(new Vector3(s[i].hw, s[i].y1, s[i].z));
            verts.Add(new Vector3(s[i].hw, s[i].y0, s[i].z));
        }
        for (int i = 0; i < s.Length - 1; i++)
        {
            int a = i * 4, b = (i + 1) * 4;
            Quad(tris, a + 0, a + 1, b + 1, b + 0); // -x
            Quad(tris, a + 1, a + 2, b + 2, b + 1); // +y
            Quad(tris, a + 2, a + 3, b + 3, b + 2); // +x
            Quad(tris, a + 3, a + 0, b + 0, b + 3); // -y
        }
        Quad(tris, 0, 3, 2, 1);
        int last = (s.Length - 1) * 4;
        Quad(tris, last + 0, last + 1, last + 2, last + 3);

        var m = new Mesh();
        m.vertices = verts.ToArray();
        m.triangles = tris.ToArray();
        FixWinding(m);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void Quad(List<int> t, int a, int b, int c, int d)
    {
        t.Add(a); t.Add(b); t.Add(c);
        t.Add(a); t.Add(c); t.Add(d);
    }

    // Signed volume test: if the mesh is inside out, flip every triangle.
    public static void FixWinding(Mesh m)
    {
        var v = m.vertices;
        var t = m.triangles;
        float vol = 0f;
        for (int i = 0; i < t.Length; i += 3)
            vol += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]])) / 6f;
        if (vol < 0f)
        {
            for (int i = 0; i < t.Length; i += 3)
            {
                int tmp = t[i + 1];
                t[i + 1] = t[i + 2];
                t[i + 2] = tmp;
            }
            m.triangles = t;
        }
    }

    public static Mesh Cone(float radius, float height, int segments)
    {
        var verts = new Vector3[segments + 2];
        var uvs = new Vector2[segments + 2];
        var tris = new int[segments * 6];
        verts[0] = new Vector3(0f, height, 0f);
        uvs[0] = new Vector2(0.5f, 1f);
        for (int i = 0; i < segments; i++)
        {
            float a = (float)i / segments * Mathf.PI * 2f;
            verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            uvs[i + 1] = new Vector2((float)i / segments, 0f);
        }
        verts[segments + 1] = Vector3.zero;
        uvs[segments + 1] = new Vector2(0.5f, 0f);
        int t = 0;
        for (int i = 0; i < segments; i++)
        {
            int a = i + 1;
            int b = (i + 1) % segments + 1;
            tris[t++] = 0; tris[t++] = b; tris[t++] = a;
            tris[t++] = segments + 1; tris[t++] = a; tris[t++] = b;
        }
        var m = new Mesh();
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    public static Mesh TaperedBox(float bx, float bz, float tx, float tz, float h)
    {
        var v = new Vector3[8];
        v[0] = new Vector3(-bx, 0f, -bz);
        v[1] = new Vector3(bx, 0f, -bz);
        v[2] = new Vector3(bx, 0f, bz);
        v[3] = new Vector3(-bx, 0f, bz);
        v[4] = new Vector3(-tx, h, -tz);
        v[5] = new Vector3(tx, h, -tz);
        v[6] = new Vector3(tx, h, tz);
        v[7] = new Vector3(-tx, h, tz);
        int[] t = {
            0,1,5, 0,5,4,
            1,2,6, 1,6,5,
            2,3,7, 2,7,6,
            3,0,4, 3,4,7,
            4,5,6, 4,6,7,
            3,2,1, 3,1,0
        };
        var m = new Mesh();
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    public static Mesh Dome(float radius, float height, int segments, int rings)
    {
        int n = (rings + 1) * (segments + 1);
        var verts = new Vector3[n];
        var uvs = new Vector2[n];
        var tris = new int[rings * segments * 6];
        for (int r = 0; r <= rings; r++)
        {
            float phi = (float)r / rings * Mathf.PI * 0.5f;
            float y = Mathf.Sin(phi) * height;
            float rr = Mathf.Cos(phi) * radius;
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                int i = r * (segments + 1) + s;
                verts[i] = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                uvs[i] = new Vector2((float)s / segments, (float)r / rings);
            }
        }
        int t = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int i0 = r * (segments + 1) + s;
                int i1 = i0 + 1;
                int i2 = i0 + segments + 1;
                int i3 = i2 + 1;
                tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
            }
        }
        var m = new Mesh();
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
