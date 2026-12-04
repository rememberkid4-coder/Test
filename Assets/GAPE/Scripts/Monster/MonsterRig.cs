using UnityEngine;

namespace Gape
{
    /// Gape's body: the model's rigid parts chained into two-bone arms (shoulder pivot, elbow pivot, wrist) under a
    /// root that sits at its shoulders. Pose() takes a snapshot and places everything; the same code runs on every machine.
    public class MonsterRig : MonoBehaviour
    {
        public Transform Model;     // the imported model instance (child of this): Gape, or the Survivor for remote players
        public float Scale = Mon.Scale;
        public class Arm { public Transform U, F, H; public Quaternion QU, QF; public int Side; }
        public Arm[] Arms;
        public Transform Head; Quaternion qHead; Vector3 headLocal;
        public bool Built { get; private set; }

        public Vector3 HeadPoint => Head ? Head.TransformPoint(0, 0.15f, 0.05f) : transform.position + Vector3.up * 0.4f;
        public Vector3 ChestPoint => Model ? Model.TransformPoint(0, -0.25f, 0) : transform.position;

        static Transform Find(Transform r, string n)
        {
            if (r.name == n) return r;
            foreach (Transform c in r) { var f = Find(c, n); if (f) return f; }
            return null;
        }

        /// The file stores each arm part as a separate mesh node, squashed by a non-uniform node scale. Each part gets a
        /// uniform-scale pivot at its joint so the parts can be chained without skewing.
        public void Build()
        {
            if (Built || !Model) return;
            Model.localPosition = Vector3.zero; Model.localRotation = Quaternion.identity; Model.localScale = Vector3.one * Scale;
            Arms = new Arm[2]; int i = 0;
            foreach (var s in new[] { "L", "R" })
            {
                var u = Find(Model, s + "_UpperArm"); var f = Find(Model, s + "_Forearm"); var h = Find(Model, s + "_Hand");
                if (!u || !f || !h) { Debug.LogError("[GAPE] " + Model.name + " is missing arm part " + s); return; }
                var pu = Pivot(u, "Shoulder_" + s); var pf = Pivot(f, "Elbow_" + s); var ph = Pivot(h, "Wrist_" + s);
                pf.SetParent(pu, true); ph.SetParent(pf, true);
                Arms[i++] = new Arm { U = pu, F = pf, H = ph, QU = pu.localRotation, QF = pf.localRotation };
            }
            Head = Find(Model, "Head"); if (!Head) { Debug.LogError("[GAPE] " + Model.name + " has no Head node"); return; }
            qHead = Head.localRotation; headLocal = Head.localPosition;
            // which side each arm is on, in the model's own frame (+1 = its right)
            foreach (var a in Arms) a.Side = Model.InverseTransformPoint(a.U.position).x >= 0 ? 1 : -1;
            float shoulderY = Model.InverseTransformPoint(Arms[0].U.position).y;
            Model.localPosition = new Vector3(0, -shoulderY * Scale, 0);
            foreach (var r in Model.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }
            Built = true;
        }

        static Transform Pivot(Transform part, string name)
        {
            var p = new GameObject(name).transform;
            p.SetParent(part.parent, false);
            p.SetPositionAndRotation(part.position, part.rotation);
            part.SetParent(p, true);
            return p;
        }

        public int ArmIndexForSide(int side) => Arms[0].Side == side ? 0 : 1;

        /// Two-bone reach: elbow bent towards pole.
        static void ArmTo(Arm A, Vector3 target, Vector3 pole)
        {
            A.U.localRotation = A.QU; A.F.localRotation = A.QF;
            Vector3 S = A.U.position, E0 = A.F.position, W0 = A.H.position;
            float a = Vector3.Distance(S, E0), b = Vector3.Distance(E0, W0);
            if (a < 1e-4f || b < 1e-4f || !U.Finite(target)) return;
            var d = target - S; float L = Mathf.Clamp(d.magnitude, 0.05f, (a + b) * 0.995f); d = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.down;
            float x = (a * a - b * b + L * L) / (2 * L), h = Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
            var pv = pole - d * Vector3.Dot(pole, d); if (pv.sqrMagnitude < 1e-6f) pv = Vector3.down; pv.Normalize();
            var E = S + d * x + pv * h;
            A.U.rotation = Quaternion.FromToRotation(E0 - S, E - S) * A.U.rotation;
            E0 = A.F.position; W0 = A.H.position; var tp = S + d * L;
            A.F.rotation = Quaternion.FromToRotation(W0 - E0, tp - E0) * A.F.rotation;
        }

        public void Pose(in MonsterSnap s)
        {
            if (!Built) return;
            transform.SetPositionAndRotation(s.Root, Quaternion.Euler(s.Pitch * Mathf.Rad2Deg, s.Yaw * Mathf.Rad2Deg, s.Roll * Mathf.Rad2Deg));
            // head turned to its target
            Head.localRotation = qHead;
            var l = Model.InverseTransformPoint(s.Look) - headLocal;
            float yaw = Mathf.Clamp(Mathf.Atan2(l.x, l.z), -1.2f, 1.2f), pitch = Mathf.Clamp(Mathf.Atan2(l.y, U.Hyp(l.x, l.z)), -0.8f, 0.7f);
            Head.localRotation = qHead * Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, s.Tilt * Mathf.Rad2Deg);
            if (s.Twitch != Vector3.zero) Head.localRotation *= Quaternion.Euler(s.Twitch * Mathf.Rad2Deg);
            foreach (var a in Arms)
            {
                bool right = a.Side > 0;
                ArmTo(a, right ? s.ArmR : s.ArmL, right ? s.PoleR : s.PoleL);
            }
        }

        public Vector3 ShoulderOf(int side) => Arms[ArmIndexForSide(side)].U.position;
    }
}
