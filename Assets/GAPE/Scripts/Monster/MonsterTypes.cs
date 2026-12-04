using Unity.Netcode;
using UnityEngine;

namespace Gape
{
    public enum MState : byte { Wait, Lurk, Peek, Hunt, Grab, Dead }
    public enum MSub : byte { None, Go, Watch, Back, Hidden, Out, Snap, Retreat, Hidden2, Behind, Strobe, Lift, Wind, Slam, Recoil }

    /// What every machine needs to draw and feel the monster: written by the host ~30x a second.
    public struct MonsterSnap : INetworkSerializable
    {
        public Vector3 Root;              // shoulders: x, gait height, z
        public float Yaw, Pitch, Roll;    // radians
        public Vector3 ArmL, ArmR, PoleL, PoleR;   // IK targets for the wrists, elbow poles
        public Vector3 Look; public float Tilt; public Vector3 Twitch;
        public Vector3 H;                 // where it holds its victim's eyes
        public float Hp, PhaseT, Peek;
        public ulong Victim, Target;
        public MState State; public MSub Sub;
        public bool Visible, Cut, Night;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Root); s.SerializeValue(ref Yaw); s.SerializeValue(ref Pitch); s.SerializeValue(ref Roll);
            s.SerializeValue(ref ArmL); s.SerializeValue(ref ArmR); s.SerializeValue(ref PoleL); s.SerializeValue(ref PoleR);
            s.SerializeValue(ref Look); s.SerializeValue(ref Tilt); s.SerializeValue(ref Twitch); s.SerializeValue(ref H);
            s.SerializeValue(ref Hp); s.SerializeValue(ref PhaseT); s.SerializeValue(ref Peek);
            s.SerializeValue(ref Victim); s.SerializeValue(ref Target);
            s.SerializeValue(ref State); s.SerializeValue(ref Sub);
            s.SerializeValue(ref Visible); s.SerializeValue(ref Cut); s.SerializeValue(ref Night);
        }
    }

    public enum Ev : byte { Grab, Slam, Die, Bite, Hunt, Flee, Kill, Stab, Respawn, Sound }

    /// The monster as this machine sees it right now (smoothed), for fear, overlays and being held.
    public class MonsterView
    {
        public static MonsterView Cur = new MonsterView();
        public bool Visible, Cut, Night;
        public Vector3 Pos, H;
        public MState State; public MSub Sub;
        public float Hp = 1, PhaseT;
        public ulong Victim = ulong.MaxValue, Target = ulong.MaxValue;
        public static ulong Me => NetworkManager.Singleton && NetworkManager.Singleton.IsListening ? NetworkManager.Singleton.LocalClientId : 0;
        public bool VictimIsMe => Victim == Me;
        public bool TargetIsMe => Target == Me || Target == ulong.MaxValue;
    }

    /// One player as the monster perceives them.
    public struct PView
    {
        public ulong Id;
        public Vector3 Eye, Fwd, TorchPos, TorchDir;
        public bool TorchOn;
    }
}
