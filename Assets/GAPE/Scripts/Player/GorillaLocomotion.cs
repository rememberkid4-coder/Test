using System.Collections.Generic;
using UnityEngine;

namespace Gape
{
    /// Gorilla-style arm locomotion. Each hand has a physical position that can't pass through the ground or trees.
    /// While a hand is planted the body moves so the hand stays put (push down to rise, sweep back to go forward, push
    /// off a trunk to climb). Letting go keeps the body's recent velocity, so a swing and release throws you.
    public class GorillaLocomotion
    {
        public class HandBody
        {
            public bool Init, Touch, NewTouch;
            public Vector3 Phys, T, TPrev, Vel, N, LocalCtrl;
            public float RealSpeed;
            public EnvHit Contact;
            public readonly List<Vector3> Recent = new List<Vector3>();
        }

        public readonly HandBody[] Hands = { new HandBody(), new HandBody() };
        public Vector3 Vel;
        public bool Grounded;
        public float BodyDrop = Loco.BodyDrop;
        readonly List<Vector3> hist = new List<Vector3>();
        Vector3 lastN = Vector3.up;
        bool wasTouch;

        /// rig: the tracking-space root. head(): eye position in world. palm(s): where the palm would be if it followed the
        /// controller; ctrlLocal(s): controller position in rig space (for the real hand speed). tracked[s] as read this frame.
        public void Step(Transform rig, System.Func<Vector3> head, System.Func<int, Vector3> palm, System.Func<int, Vector3> ctrlLocal, bool[] tracked, float dt)
        {
            dt = Mathf.Max(dt, 1e-3f);
            for (int s = 0; s < 2; s++)
            {
                var h = Hands[s]; if (!tracked[s]) { h.Init = false; h.Touch = false; continue; }
                h.T = palm(s); var lc = ctrlLocal(s);
                if (!h.Init) { h.Phys = h.T; h.TPrev = h.T; h.LocalCtrl = lc; h.Touch = false; h.Init = true; }
                h.RealSpeed = (lc - h.LocalCtrl).magnitude / dt; h.LocalCtrl = lc;
            }
            // 1. the body: planted hands hold and push it, otherwise it falls
            Vector3 mv = Vector3.zero, nsum = Vector3.zero; int n = 0; float real = 0;
            for (int s = 0; s < 2; s++)
            {
                var h = Hands[s]; if (!tracked[s] || !h.Touch) continue;
                var a = h.Phys - h.T; float dn = Vector3.Dot(a, h.N);
                if (dn < -Loco.Release) { h.Touch = false; continue; }
                a = (a - h.N * dn) * Loco.Strength + h.N * dn;   // stronger along the surface; into it stays 1:1 so the hand stays planted
                mv += a; nsum += h.N; n++; real = Mathf.Max(real, h.RealSpeed);
            }
            if (n > 0)
            {
                mv /= n; float lim = Loco.MaxFling * Loco.Strength * dt; if (mv.magnitude > lim) mv = mv.normalized * lim;
                rig.position += mv;
                var hv = mv / dt; float cap = real * Loco.Strength + 0.2f; if (hv.magnitude > cap) hv = hv.normalized * cap;   // climbing out of a buried hand is not a throw
                hist.Add(hv); if (hist.Count > Loco.VelFrames) hist.RemoveAt(0);
                Vel = Vector3.zero; foreach (var v in hist) Vel += v; Vel /= hist.Count;
                lastN = nsum.normalized;
            }
            else
            {
                if (wasTouch)
                {
                    float sp = Vel.magnitude;
                    if (sp > Loco.MinFling)
                    {
                        float vn = Vector3.Dot(Vel, lastN); if (vn > 0) Vel += lastN * vn * (Loco.Strength - 1);
                        Vel *= Loco.FlingMul; float mx = Loco.MaxFling * Loco.Strength; if (Vel.magnitude > mx) Vel = Vel.normalized * mx;
                    }
                    hist.Clear();
                }
                Vel.y -= Loco.Gravity * dt; Vel *= Mathf.Exp(-Loco.AirDrag * dt); rig.position += Vel * dt;
            }
            // the body is a torso sphere hanging under the head: it rests on the ground, roots and trunks
            var c = head() - Vector3.up * BodyDrop; bool grounded = false;
            for (int i = 0; i < 3; i++)
            {
                if (!EnvPhysics.Collide(c, Loco.BodyR, true, out var hit) || hit.Depth <= 0) break;
                rig.position += hit.Normal * hit.Depth; c += hit.Normal * hit.Depth;
                float vn = Vector3.Dot(Vel, hit.Normal); if (vn < 0) Vel -= hit.Normal * vn; if (hit.Normal.y > 0.6f) grounded = true;
            }
            Grounded = grounded;
            if (n == 0 && grounded) { float f = Mathf.Exp(-Loco.GroundFriction * dt); Vel.x *= f; Vel.z *= f; }
            // 2. the head can't go into trees or the ground, and the forest has an edge
            var hp = head();
            for (int i = 0; i < 2; i++)
            {
                if (!EnvPhysics.Collide(hp, Loco.HeadR, true, out var hit) || hit.Depth <= 0) break;
                rig.position += hit.Normal * hit.Depth; hp += hit.Normal * hit.Depth;
                float vn = Vector3.Dot(Vel, hit.Normal); if (vn < 0) Vel -= hit.Normal * vn;
            }
            float hr = U.Hyp(hp.x, hp.z);
            if (hr > Loco.WorldR) { float k = 1 - Loco.WorldR / hr; rig.position -= new Vector3(hp.x * k, 0, hp.z * k); Vel.x *= 0.3f; Vel.z *= 0.3f; }
            // 3. the hands: sweep each from where it was towards the controller, stopping on the first surface
            bool any = false;
            for (int s = 0; s < 2; s++)
            {
                var h = Hands[s]; if (!tracked[s]) continue;
                h.T = palm(s);
                var v = (h.T - h.TPrev) / dt; h.Vel = Vector3.Lerp(h.Vel, v, 0.6f); h.TPrev = h.T;
                h.Recent.Add(v); if (h.Recent.Count > 6) h.Recent.RemoveAt(0);
                var from = h.Phys; float dist = Vector3.Distance(from, h.T);
                int steps = Mathf.Min(16, Mathf.Max(1, Mathf.CeilToInt(dist / (Loco.HandR * 0.5f))));
                bool touched = false; EnvHit got = default; Vector3 p = h.T;
                for (int i = 1; i <= steps; i++)
                {
                    p = Vector3.Lerp(from, h.T, (float)i / steps);
                    if (EnvPhysics.Collide(p, Loco.HandR, true, out var hit) && hit.Depth > 0)
                    {
                        p += hit.Normal * hit.Depth;
                        if (EnvPhysics.Collide(p, Loco.HandR, true, out var hit2) && hit2.Depth > 0) p += hit2.Normal * hit2.Depth;
                        touched = true; got = hit; break;
                    }
                }
                if (touched) h.Phys = p;
                else { h.Phys = h.T; touched = EnvPhysics.Collide(h.Phys, Loco.HandR, true, out got, Loco.Skin); }
                if (Vector3.Distance(h.Phys, h.T) > Loco.MaxArm) { h.Phys = h.T; touched = false; }   // held too far from the real hand: let go
                bool was = h.Touch; h.Touch = touched; if (touched) { h.N = got.Normal; h.Contact = got; }
                h.NewTouch = h.Touch && !was; any |= h.Touch;
            }
            wasTouch = any;
        }

        public void Stop()
        {
            Vel = Vector3.zero; hist.Clear(); wasTouch = false;
            foreach (var h in Hands) { h.Init = false; h.Touch = false; h.NewTouch = false; }
        }
    }
}
