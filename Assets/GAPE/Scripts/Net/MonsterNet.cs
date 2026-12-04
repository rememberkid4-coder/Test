using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Gape
{
    /// The monster on the network. The host runs the brain and publishes a snapshot every tick; everyone smooths it,
    /// poses the model locally and plays the effects it announces. Also holds the night flag.
    public class MonsterNet : NetworkBehaviour, IMonsterEvents
    {
        public static MonsterNet I;
        public MonsterRig Rig;

        readonly NetworkVariable<MonsterSnap> snap = new NetworkVariable<MonsterSnap>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        public readonly NetworkVariable<bool> Night = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        MonsterBrain brain;
        MonsterSnap cur; bool have;
        readonly List<PView> views = new List<PView>();
        Renderer[] rends; bool shown = true;

        public override void OnNetworkSpawn()
        {
            I = this;
            if (Rig) { Rig.Build(); rends = Rig.GetComponentsInChildren<Renderer>(true); }
            if (IsServer) brain = new MonsterBrain(Forest.I, Rig, this);
            Show(false);
        }

        public override void OnNetworkDespawn()
        {
            if (I == this) I = null;
            MonsterView.Cur = new MonsterView();
            have = false; brain = null;
        }

        [Rpc(SendTo.Server)]
        public void SetNightRpc(bool on) { Night.Value = on; }

        void Update()
        {
            if (!IsSpawned || !Rig || !Rig.Built) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (IsServer && brain != null && Forest.I)
            {
                views.Clear();
                foreach (var p in NetPlayer.All) if (p.HasPose) views.Add(p.View());
                brain.Tick(dt, views, Night.Value);
                var s = brain.Snapshot(dt);
                snap.Value = s; cur = s; have = true;
            }
            else
            {
                var t = snap.Value;
                if (!have || (t.Root - cur.Root).sqrMagnitude > 9 || t.Visible != cur.Visible) { cur = t; have = true; }
                else Smooth(ref cur, t, 1 - Mathf.Exp(-dt * 14));
            }
            Publish(cur);
            Show(cur.Visible);
            if (cur.Visible) Rig.Pose(cur);
        }

        static float LerpRad(float a, float b, float k) => a + Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg) * Mathf.Deg2Rad * k;

        static void Smooth(ref MonsterSnap c, in MonsterSnap t, float k)
        {
            var o = t;   // discrete fields straight from the target
            o.Root = Vector3.Lerp(c.Root, t.Root, k);
            o.Yaw = LerpRad(c.Yaw, t.Yaw, k); o.Pitch = LerpRad(c.Pitch, t.Pitch, k); o.Roll = LerpRad(c.Roll, t.Roll, k);
            o.ArmL = Vector3.Lerp(c.ArmL, t.ArmL, k); o.ArmR = Vector3.Lerp(c.ArmR, t.ArmR, k);
            o.PoleL = Vector3.Lerp(c.PoleL, t.PoleL, k); o.PoleR = Vector3.Lerp(c.PoleR, t.PoleR, k);
            o.Look = Vector3.Lerp(c.Look, t.Look, k); o.Tilt = Mathf.Lerp(c.Tilt, t.Tilt, k);
            o.H = Vector3.Lerp(c.H, t.H, Mathf.Min(1, k * 1.5f));
            o.Peek = Mathf.Lerp(c.Peek, t.Peek, k);
            c = o;
        }

        static void Publish(in MonsterSnap s)
        {
            var v = MonsterView.Cur;
            v.Visible = s.Visible; v.Cut = s.Cut; v.Night = s.Night; v.Pos = s.Root; v.H = s.H; v.State = s.State; v.Sub = s.Sub;
            v.Hp = s.Hp; v.PhaseT = s.PhaseT; v.Victim = s.Victim; v.Target = s.Target;
        }

        void Show(bool on)
        {
            if (on == shown || rends == null) return;
            shown = on; foreach (var r in rends) if (r) r.enabled = on;
        }

        // ---- effects (host calls these from the brain; everyone plays them) ----
        public void Emit(Ev e, Vector3 p, Vector3 n, ulong who, float f) { if (IsSpawned) EvRpc(e, p, n, who, f); }
        public void Sound(S s, Vector3 p) { if (IsSpawned) SoundRpc(s, p); }

        [Rpc(SendTo.Everyone)]
        void SoundRpc(S s, Vector3 p) { Sfx.At(s, p); }

        [Rpc(SendTo.Everyone)]
        void EvRpc(Ev e, Vector3 p, Vector3 n, ulong who, float f)
        {
            bool me = who == MonsterView.Me; var ov = Overlay.I; var torch = Flashlight.Local;
            switch (e)
            {
                case Ev.Grab:
                    if (me) { Sfx.Play(S.Grabbed); Sfx.Play(S.Scream, 0.8f); if (ov) ov.Flash = Mathf.Max(ov.Flash, 0.8f); if (torch) torch.Burst(1.2f); Buzz(1, 0.4f); }
                    else Sfx.At(S.ScreamAt, p);
                    break;
                case Ev.Slam:
                    if (me) { Sfx.Play(S.Slam); if (ov) { ov.Flash = 1; ov.BloodScreen(2 + Mathf.RoundToInt((1 - f) * 4)); } Buzz(1, 0.25f); }
                    else Sfx.At(S.SlamAt, p);
                    Gore.Spray(p, n, 40, 2.2f);
                    break;
                case Ev.Die:
                    if (me) { Sfx.Play(S.Death); Sfx.Play(S.Scream); } else Sfx.At(S.ScreamAt, p);
                    break;
                case Ev.Bite:
                    if (me) { Sfx.Play(S.Bite); if (ov) { ov.Flash = Mathf.Max(ov.Flash, 0.75f); ov.BloodScreen(2); } if (torch) torch.Burst(0.3f); Buzz(0.8f, 0.12f); }
                    else Sfx.At(S.BiteAt, p);
                    Gore.Spray(p, Vector3.up, 25, 1.4f);
                    break;
                case Ev.Hunt: if (me) Fear.KillTorch(0.35f); break;
                case Ev.Flee: if (me && torch) torch.Burst(0.7f); break;
                case Ev.Kill: if (me) Fear.KillTorch(f > 0 ? f : 0.4f); break;
                case Ev.Stab: if (me) { Sfx.Play(S.Stab); Buzz(0.6f, 0.1f); } break;
                case Ev.Respawn: if (me && PlayerRig.I) PlayerRig.I.Respawn(); break;
            }
        }

        static void Buzz(float a, float s) { XRInput.Buzz(Side.Left, a, s); XRInput.Buzz(Side.Right, a, s); }
    }
}
