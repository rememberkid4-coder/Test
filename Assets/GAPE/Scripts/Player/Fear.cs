using UnityEngine;

namespace Gape
{
    /// Local dread. One fear level (0..1) drives everything you hear and feel: your heartbeat (in your ears and both
    /// controllers), a sub-bass throb and a thin beating whine that rise as it gets closer, wind that goes dead quiet
    /// near it, the vignette closing in, and the torch failing. Plus things in the forest that aren't (always) it.
    public class Fear : MonoBehaviour
    {
        public static float Interf;    // torch interference 0..1 (read by Flashlight)
        public static float Kill;      // seconds the torch stays fully dead
        public static float Value;
        float quiet, beat, hbT = 1, evT = 14;
        float lvDist = 99; bool lvInView;

        public static void KillTorch(float sec) { Kill = Mathf.Max(Kill, Mathf.Clamp(sec, 0, 2)); }

        void Update()
        {
            float dt = Time.deltaTime;
            var rig = PlayerRig.I; if (!rig) return;
            var cam = rig.Cam;
            var M = MonsterView.Cur;
            Vector3 E = cam.position, F = cam.forward;
            lvDist = M.Visible ? U.FlatDist(M.Pos, E) : 99;
            var to = M.Pos - E; float l = Mathf.Max(to.magnitude, 1e-3f);
            lvInView = M.Visible && lvDist < Mon.SightR && Vector3.Dot(to / l, F) > Mathf.Cos(Mon.ViewDeg * Mathf.Deg2Rad)
                       && (Forest.I == null || Forest.I.Blocked(E.x, E.z, M.Pos.x, M.Pos.z) == null);
            bool vicMe = M.VictimIsMe, tgtMe = M.TargetIsMe, cut = M.Cut && vicMe;
            float tgt = Target(M, vicMe, tgtMe);
            Value = U.Approach(Value, tgt, dt, tgt > Value ? 0.8f : 0.12f);   // rises fast, settles slowly
            bool vis = M.Visible && M.State != MState.Wait;
            Interf = vis ? Mathf.Clamp01((Dread.FlickerD - lvDist) / (Dread.FlickerD - 2)) : 0; if (M.State == MState.Grab && vicMe) Interf = 1;
            quiet = vis ? Mathf.Clamp01((Dread.QuietD.x - lvDist) / (Dread.QuietD.x - Dread.QuietD.y)) : 0;
            Kill = Mathf.Max(0, Kill - dt);
            // heartbeat
            hbT -= dt; beat = Mathf.Max(0, beat - dt * 4);
            if (hbT <= 0)
            {
                float f = Value; hbT = 60f / Mathf.Lerp(Dread.HbMin, Dread.HbMax, f);
                if (f > Dread.HbFrom && !cut)
                {
                    Sfx.Play(S.Heart, 0.25f + 0.75f * f); beat = 1;
                    if (f > Dread.HapticFrom) { float k = 0.12f + 0.35f * (f - Dread.HapticFrom); XRInput.Buzz(Side.Left, k, 0.035f); XRInput.Buzz(Side.Right, k, 0.035f); }
                }
            }
            // things in the forest
            evT -= dt;
            if (evT <= 0) { evT = U.R(Dread.EventEvery); if (M.State != MState.Grab && M.State != MState.Dead) ScareEvent(cam, M); }
            // the sound bed; a hard cut kills everything
            AudioListener.volume = cut ? 0 : 1;
            var sx = Sfx.I;
            if (sx)
            {
                float gust = 0.6f + 0.4f * Mathf.Sin(Time.time * 0.21f) * Mathf.Sin(Time.time * 0.073f);
                sx.Wind.volume = Mathf.Lerp(sx.Wind.volume, 0.55f * gust * (1 - quiet) * (M.State == MState.Dead ? 0 : 1), dt * 2);
                sx.Sub.volume = Mathf.Lerp(sx.Sub.volume, 0.9f * Value, dt * 3);
                sx.Whine.volume = Mathf.Lerp(sx.Whine.volume, 0.06f * Value * Value, dt * 3);
                bool chase = M.State == MState.Hunt || M.State == MState.Grab || M.State == MState.Dead;
                sx.Chase.volume = Mathf.Lerp(sx.Chase.volume, chase && (tgtMe || lvDist < 14) ? 0.32f : 0, dt * 6);
            }
            if (Overlay.I) Overlay.I.Fade = cut ? 1 : U.Approach(Overlay.I.Fade, 0, dt, 2.5f);
            if (Overlay.I) Overlay.I.FearV = Dread.Vignette * U.SStep(Value, 0.2f, 1) * (0.85f + 0.15f * beat);
        }

        float Target(MonsterView M, bool vicMe, bool tgtMe)
        {
            if (M.State == MState.Wait || !M.Visible) return M.State == MState.Wait && M.PhaseT < 2 && M.Night ? 0.3f : 0.08f;
            if ((M.State == MState.Grab || M.State == MState.Dead) && (vicMe || lvDist < 8)) return 1;
            float near = Mathf.Clamp01(1 - lvDist / 18), f = 0.12f + 0.6f * Mathf.Pow(near, 1.5f);
            if (lvInView) f += 0.3f;
            if (M.State == MState.Hunt) f = Mathf.Max(f, tgtMe ? 0.75f + 0.25f * near : 0.4f + 0.5f * near);
            if (M.Sub == MSub.Behind && tgtMe) f = Mathf.Max(f, 0.6f);
            return Mathf.Clamp01(f);
        }

        static Vector3 Around(Transform cam, float dist, float spreadDeg, bool behind)
        {
            var f = cam.forward; f.y = 0; if (f.sqrMagnitude < 1e-6f) f = Vector3.forward; f.Normalize(); if (behind) f = -f;
            f = Quaternion.Euler(0, U.R(-spreadDeg, spreadDeg), 0) * f;
            return new Vector3(cam.position.x, 0, cam.position.z) + f * dist;
        }

        static void ScareEvent(Transform cam, MonsterView M)
        {
            float r = Random.value;
            if (r < 0.4f) { var p = Around(cam, U.R(5, 11), 55, true); p.y = 0.1f; Sfx.At(S.Twig, p); }
            else if (r < 0.7f && M.State != MState.Wait) { var p = cam.position + cam.rotation * new Vector3(Random.value < 0.5f ? 0.45f : -0.45f, 0.05f, -0.25f); Sfx.At(S.Whisper, p, 0.9f); }
            else { var p = Around(cam, U.R(25, 40), 180, false); p.y = 2; Sfx.At(S.Wail, p); }
        }
    }
}
