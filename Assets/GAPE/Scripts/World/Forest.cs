using System.Collections.Generic;
using UnityEngine;

namespace Gape
{
    /// One trunk as the monster sees it from above, at chest height.
    public class Trunk
    {
        public float X, Z, R;
        public bool Hide;          // big and clean enough to hide behind
        public Collider Solid;
    }

    /// The planted forest (placed by the editor builder) and the trunk geometry queries the monster's AI uses.
    public class Forest : MonoBehaviour
    {
        public static Forest I;
        public List<Collider> Solids = new List<Collider>();   // one per tree: trunk + woody branches
        public readonly List<Trunk> Trunks = new List<Trunk>();

        void Awake()
        {
            I = this;
            Physics.SyncTransforms();
            foreach (var c in Solids) if (c) Trunks.Add(Measure(c));
        }

        /// Trunk centre and radius at Mon.TrunkY, found by casting at the bark from 12 directions.
        static Trunk Measure(Collider c)
        {
            var o = c.transform.position; float y = Mon.TrunkY;
            var pts = new List<Vector3>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2 / 12;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var from = new Vector3(o.x, y, o.z) + dir * 4f;
                if (c.Raycast(new Ray(from, -dir), out var h, 4f)) pts.Add(h.point);
            }
            var t = new Trunk { Solid = c, X = o.x, Z = o.z, R = 0.2f };
            if (pts.Count >= 4)
            {
                Vector3 m = Vector3.zero; foreach (var p in pts) m += p; m /= pts.Count;
                var ds = new List<float>(); foreach (var p in pts) ds.Add(U.FlatDist(p, m)); ds.Sort();
                t.X = m.x; t.Z = m.z; t.R = Mathf.Clamp(ds[ds.Count / 2], 0.08f, 1.2f);
            }
            // low branches right at chest height would poke through the monster: those trees don't count as cover
            bool clutter = Physics.CheckSphere(new Vector3(t.X, y, t.Z), t.R + 0.5f, EnvPhysics.Mask, QueryTriggerInteraction.Ignore)
                           && !OnlySelf(new Vector3(t.X, y, t.Z), t.R + 0.5f, c);
            t.Hide = t.R >= 0.11f && !clutter && pts.Count >= 8;
            return t;
        }

        static readonly Collider[] ob = new Collider[8];
        static bool OnlySelf(Vector3 p, float r, Collider self)
        {
            int n = Physics.OverlapSphereNonAlloc(p, r, ob, EnvPhysics.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (ob[i] != self) return false;
            return true;
        }

        // ---- queries (all on the XZ plane) ----
        /// The first trunk standing between a and b.
        public Trunk Blocked(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az, L2 = dx * dx + dz * dz; if (L2 < 1e-6f) return null;
            foreach (var t in Trunks)
            {
                float ex = t.X - ax, ez = t.Z - az, u = (ex * dx + ez * dz) / L2; if (u < 0.02f || u > 0.98f) continue;
                float qx = ex - u * dx, qz = ez - u * dz; if (qx * qx + qz * qz < t.R * t.R * 0.85f) return t;
            }
            return null;
        }

        /// The nearest trunk a body of radius pad would hit going straight from a to b.
        public Trunk Obstacle(float ax, float az, float bx, float bz, float pad)
        {
            float dx = bx - ax, dz = bz - az, L2 = dx * dx + dz * dz; if (L2 < 1e-6f) return null;
            Trunk best = null; float bu = 2;
            foreach (var t in Trunks)
            {
                float ex = t.X - ax, ez = t.Z - az, u = (ex * dx + ez * dz) / L2; if (u < 0 || u > 1.05f || u >= bu) continue;
                float qx = ex - u * dx, qz = ez - u * dz, R = t.R + pad; if (qx * qx + qz * qz < R * R) { bu = u; best = t; }
            }
            return best;
        }

        public bool Crowded(Vector3 p, Trunk own)
        {
            foreach (var t in Trunks) if (t != own && U.Hyp(p.x - t.X, p.z - t.Z) < t.R + Mon.BodyR + 0.05f) return true;
            return false;
        }

        public Trunk NearestTreeTo(Vector3 p)
        {
            Trunk best = null; float bd = 1e9f;
            foreach (var t in Trunks) { if (!t.Hide) continue; float d = U.Hyp(t.X - p.x, t.Z - p.z) - t.R; if (d < bd) { bd = d; best = t; } }
            return best;
        }

        public void PushOut(ref Vector3 p, float r)
        {
            foreach (var t in Trunks)
            {
                float dx = p.x - t.X, dz = p.z - t.Z, dd = U.Hyp(dx, dz), m = t.R + r;
                if (dd < m && dd > 1e-4f) { p.x = t.X + dx / dd * m; p.z = t.Z + dz / dd * m; }
            }
            float rr = U.Hyp(p.x, p.z); if (rr > Loco.WorldR + 6) { p.x *= (Loco.WorldR + 6) / rr; p.z *= (Loco.WorldR + 6) / rr; }
        }

        /// A hand coming down next to a trunk takes hold of the bark instead of the ground.
        public bool OnBark(ref Vector3 p)
        {
            foreach (var t in Trunks)
            {
                float dx = p.x - t.X, dz = p.z - t.Z, dd = U.Hyp(dx, dz);
                if (dd < t.R + Gait.TreeGrab)
                {
                    float k = dd > 1e-4f ? 1 / dd : 0;
                    p = new Vector3(t.X + dx * k * (t.R + 0.02f), Gait.TreeY + U.R(-0.08f, 0.12f), t.Z + dz * k * (t.R + 0.02f));
                    return true;
                }
            }
            p.y = 0; return false;
        }
    }
}
