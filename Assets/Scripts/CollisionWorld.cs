using System.Collections.Generic;
using UnityEngine;

// The build has no physics module, so vehicles collide with each other with a
// plain 2D box test in the ground plane. Bodies are oriented boxes in XZ.
public static class CollisionWorld
{
    public class Body
    {
        public Transform t;
        public float halfW;
        public float halfL;
    }

    static readonly List<Body> bodies = new List<Body>();

    public static Body Register(Transform t, float halfW, float halfL)
    {
        var b = new Body { t = t, halfW = halfW, halfL = halfL };
        bodies.Add(b);
        return b;
    }

    public static void Unregister(Transform t)
    {
        for (int i = bodies.Count - 1; i >= 0; i--)
            if (bodies[i].t == t) bodies.RemoveAt(i);
    }

    static Vector2 Forward(float yawDeg)
    {
        float r = yawDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
    }

    static Vector2 Right(float yawDeg)
    {
        float r = yawDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(r), -Mathf.Sin(r));
    }

    // Pushes 'self' out of any registered body it overlaps. Returns true when it hit something.
    public static bool Resolve(Transform self, float selfHalfW, float selfHalfL, ref float speed)
    {
        bool hit = false;
        Vector3 sp = self.position;
        Vector2 sf = Forward(self.eulerAngles.y);
        Vector2 sr = Right(self.eulerAngles.y);

        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (b.t == null || b.t == self) continue;

            Vector3 bp = b.t.position;
            Vector2 d = new Vector2(bp.x - sp.x, bp.z - sp.z);
            Vector2 bf = Forward(b.t.eulerAngles.y);
            Vector2 br = Right(b.t.eulerAngles.y);

            float overlap = float.MaxValue;
            Vector2 axisOut = Vector2.zero;
            bool separated = false;

            Vector2[] axes = { sf, sr, bf, br };
            for (int a = 0; a < 4; a++)
            {
                Vector2 ax = axes[a];
                float mine = Mathf.Abs(Vector2.Dot(sf, ax)) * selfHalfL + Mathf.Abs(Vector2.Dot(sr, ax)) * selfHalfW;
                float theirs = Mathf.Abs(Vector2.Dot(bf, ax)) * b.halfL + Mathf.Abs(Vector2.Dot(br, ax)) * b.halfW;
                float gap = Mathf.Abs(Vector2.Dot(d, ax));
                float ov = mine + theirs - gap;
                if (ov <= 0f) { separated = true; break; }
                if (ov < overlap)
                {
                    overlap = ov;
                    float dir = Vector2.Dot(d, ax) >= 0f ? 1f : -1f;
                    axisOut = ax * dir;
                }
            }
            if (separated) continue;

            hit = true;
            sp += new Vector3(axisOut.x, 0f, axisOut.y) * (overlap + 0.03f);
            self.position = sp;
            speed *= 0.2f;
        }
        return hit;
    }
}
