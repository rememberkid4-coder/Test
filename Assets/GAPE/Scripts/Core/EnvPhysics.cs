using UnityEngine;

namespace Gape
{
    public enum HitKind { None, Ground, Tree, Other }

    public struct EnvHit
    {
        public float Depth;      // > 0 overlapping; down to -skin counts as touching
        public Vector3 Normal;   // pushes the sphere out
        public Vector3 Point;
        public HitKind Kind;
        public Collider Collider;
    }

    /// Sphere-vs-world contact queries for hand and body locomotion: the flat ground at y = 0 plus every
    /// collider on the Environment layer mask (tree MeshColliders, rocks, the lobby terminal).
    public static class EnvPhysics
    {
        public static int Mask = 1 << 0;   // Default layer holds the environment
        static readonly Collider[] buf = new Collider[24];
        static SphereCollider probe;

        static SphereCollider Probe()
        {
            if (probe) return probe;
            var go = new GameObject("EnvPhysicsProbe") { hideFlags = HideFlags.HideAndDontSave, layer = 2 };
            go.transform.position = new Vector3(0, -5000, 0);
            probe = go.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            Object.DontDestroyOnLoad(go);
            return probe;
        }

        /// Deepest contact of the sphere (p, r). Returns false when nothing is within skin.
        public static bool Collide(Vector3 p, float r, bool withGround, out EnvHit hit, float skin = 0f)
        {
            hit = default; hit.Depth = float.NegativeInfinity;
            if (withGround)
            {
                float d = r - p.y;
                if (d > -skin) { hit.Depth = d; hit.Normal = Vector3.up; hit.Point = new Vector3(p.x, 0, p.z); hit.Kind = HitKind.Ground; }
            }
            float R = r + skin;
            int n = Physics.OverlapSphereNonAlloc(p, R, buf, Mask, QueryTriggerInteraction.Ignore);
            if (n > 0)
            {
                var s = Probe(); s.radius = R;
                for (int i = 0; i < n; i++)
                {
                    var c = buf[i]; if (!c || c.isTrigger) continue;
                    var t = c.transform;
                    if (!Physics.ComputePenetration(s, p, Quaternion.identity, c, t.position, t.rotation, out Vector3 dir, out float dist)) continue;
                    float depth = dist - skin;
                    if (depth <= hit.Depth) continue;
                    hit.Depth = depth; hit.Normal = dir; hit.Point = p - dir * r; hit.Collider = c;
                    hit.Kind = c.GetComponentInParent<TreeTag>() ? HitKind.Tree : HitKind.Other;
                }
            }
            return hit.Depth > float.NegativeInfinity;
        }
    }

    /// Marks a tree root (bark hits hurt, the monster can hide behind its trunk).
    public class TreeTag : MonoBehaviour { }
}
