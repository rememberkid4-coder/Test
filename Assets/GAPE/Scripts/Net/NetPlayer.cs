using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Gape
{
    public struct PlayerPose : INetworkSerializable
    {
        public Vector3 Head, HandL, HandR, TorchPos, TorchDir;
        public Quaternion HeadRot;
        public bool TorchOn, Valid;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Head); s.SerializeValue(ref HandL); s.SerializeValue(ref HandR);
            s.SerializeValue(ref TorchPos); s.SerializeValue(ref TorchDir); s.SerializeValue(ref HeadRot);
            s.SerializeValue(ref TorchOn); s.SerializeValue(ref Valid);
        }
    }

    /// One per connected player. The owner publishes where its head, hands and torch are; everyone else sees a
    /// Survivor body hanging under that head with arms reaching for those hands, and the beam of that torch.
    public class NetPlayer : NetworkBehaviour
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();
        public MonsterRig Avatar;          // the Survivor model, built with the same arm IK as the monster
        public TextMesh Label;

        readonly NetworkVariable<PlayerPose> pose = new NetworkVariable<PlayerPose>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        public readonly NetworkVariable<FixedString32Bytes> Name = new NetworkVariable<FixedString32Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        PlayerPose sm; bool smHave;
        Light spot; float yaw;
        const int MaxRemoteBeams = 3;

        public bool HasPose => pose.Value.Valid;
        public PlayerPose Pose => pose.Value;

        public PView View()
        {
            var p = pose.Value;
            return new PView { Id = OwnerClientId, Eye = p.Head, Fwd = p.HeadRot * Vector3.forward, TorchPos = p.TorchPos, TorchDir = p.TorchDir, TorchOn = p.TorchOn };
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            if (IsOwner)
            {
                string n = PlayerPrefs.GetString("gape.name", "");
                if (string.IsNullOrEmpty(n)) { n = "SURVIVOR " + Random.Range(100, 999); PlayerPrefs.SetString("gape.name", n); }
                Name.Value = new FixedString32Bytes(n.Length > 28 ? n.Substring(0, 28) : n);
                if (Avatar) Avatar.gameObject.SetActive(false);
                if (Label) Label.gameObject.SetActive(false);
            }
            else
            {
                if (Avatar) { Avatar.Scale = 1f; Avatar.Build(); }
                var go = new GameObject("RemoteTorch"); go.transform.SetParent(transform, false);
                spot = go.AddComponent<Light>(); spot.type = LightType.Spot; spot.spotAngle = Torch.Angle; spot.innerSpotAngle = Torch.InnerAngle;
                spot.range = Torch.Range; spot.intensity = Torch.Intensity * 0.8f; spot.color = new Color(1f, 0.93f, 0.8f);
                spot.shadows = LightShadows.None; spot.cookie = Flashlight.Cookie(); spot.enabled = false;
            }
        }

        public override void OnNetworkDespawn() { All.Remove(this); }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) { Publish(); return; }
            var t = pose.Value; if (!t.Valid) { Hide(); return; }
            float k = 1 - Mathf.Exp(-Time.deltaTime * 16);
            if (!smHave || (t.Head - sm.Head).sqrMagnitude > 4) { sm = t; smHave = true; }
            else
            {
                sm.Head = Vector3.Lerp(sm.Head, t.Head, k); sm.HandL = Vector3.Lerp(sm.HandL, t.HandL, k); sm.HandR = Vector3.Lerp(sm.HandR, t.HandR, k);
                sm.TorchPos = Vector3.Lerp(sm.TorchPos, t.TorchPos, k); sm.TorchDir = Vector3.Slerp(sm.TorchDir, t.TorchDir, k);
                sm.HeadRot = Quaternion.Slerp(sm.HeadRot, t.HeadRot, k); sm.TorchOn = t.TorchOn; sm.Valid = true;
            }
            PoseAvatar();
        }

        void Publish()
        {
            var rig = PlayerRig.I; if (!rig || !rig.Cam) return;
            var p = new PlayerPose { Valid = true, Head = rig.Cam.position, HeadRot = rig.Cam.rotation };
            p.HandL = rig.HandVis[0] ? rig.HandVis[0].position : p.Head + rig.Cam.rotation * new Vector3(-0.2f, -0.3f, 0.3f);
            p.HandR = rig.HandVis[1] ? rig.HandVis[1].position : p.Head + rig.Cam.rotation * new Vector3(0.2f, -0.3f, 0.3f);
            var t = Flashlight.Local;
            if (t && t.Spot) { p.TorchPos = t.Spot.transform.position; p.TorchDir = t.Spot.transform.forward; p.TorchOn = t.On && t.Level > 0.05f; }
            else { p.TorchPos = p.Head; p.TorchDir = rig.Cam.forward; }
            pose.Value = p;
        }

        void Hide()
        {
            if (Avatar && Avatar.gameObject.activeSelf) Avatar.gameObject.SetActive(false);
            if (spot) spot.enabled = false;
            if (Label) Label.gameObject.SetActive(false);
        }

        void PoseAvatar()
        {
            if (Avatar && !Avatar.gameObject.activeSelf) Avatar.gameObject.SetActive(true);
            var f = sm.HeadRot * Vector3.forward; f.y = 0;
            if (f.sqrMagnitude > 1e-4f) yaw = Mathf.Atan2(f.x, f.z);
            var fw = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var R = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
            if (Avatar && Avatar.Built)
            {
                var s = new MonsterSnap
                {
                    Root = sm.Head - Vector3.up * 0.2f - fw * 0.06f, Yaw = yaw, Look = sm.Head + sm.HeadRot * Vector3.forward * 3,
                    ArmL = sm.HandL, ArmR = sm.HandR, PoleL = Vector3.down - R * 0.6f - fw * 0.3f, PoleR = Vector3.down + R * 0.6f - fw * 0.3f, Visible = true
                };
                Avatar.Pose(s);
            }
            if (Label)
            {
                Label.gameObject.SetActive(true);
                Label.text = Name.Value.ToString();
                Label.transform.position = sm.Head + Vector3.up * 0.35f;
                var cam = PlayerRig.I ? PlayerRig.I.Cam : null;
                if (cam) Label.transform.rotation = Quaternion.LookRotation(Label.transform.position - cam.position);
            }
            if (spot)
            {
                spot.transform.SetPositionAndRotation(sm.TorchPos, Quaternion.LookRotation(sm.TorchDir.sqrMagnitude > 1e-4f ? sm.TorchDir : fw));
                spot.enabled = sm.TorchOn && NearestRemoteRank() < MaxRemoteBeams;
            }
        }

        int NearestRemoteRank()
        {   // only the closest few remote beams are real lights, to keep the Quest's per-pixel light count sane
            var me = PlayerRig.I ? PlayerRig.I.Cam.position : Vector3.zero; float d = (sm.Head - me).sqrMagnitude; int rank = 0;
            foreach (var o in All) if (o != this && !o.IsOwner && o.HasPose && (o.sm.Head - me).sqrMagnitude < d) rank++;
            return rank;
        }
    }
}
