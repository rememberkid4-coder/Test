using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace Gape
{
    /// A rotten wooden board at the spawn with physical keys you poke with a finger (or click on the desktop):
    /// a code keypad, QUICK JOIN, CREATE PRIVATE, JOIN, LEAVE, START/END NIGHT and the eye-height buttons.
    public class LobbyTerminal : MonoBehaviour
    {
        public static LobbyTerminal I;
        public TextMesh Screen, Players;
        public Transform KeyRoot;
        public const int KeyLayer = 2;   // Ignore Raycast: physics and locomotion never touch the keys

        class Key { public string Id; public Transform T; public Collider C; public Vector3 Rest; public float Press; public Renderer R; }
        readonly List<Key> keys = new List<Key>();
        readonly StringBuilder code = new StringBuilder();
        readonly float[] cool = new float[2];
        readonly bool[] inside = new bool[2];
        MaterialPropertyBlock mpb;

        void Awake()
        {
            I = this; mpb = new MaterialPropertyBlock();
            if (!KeyRoot) KeyRoot = transform;
            foreach (var c in KeyRoot.GetComponentsInChildren<Collider>(true))
                if (c.name.StartsWith("Key_")) keys.Add(new Key { Id = c.name.Substring(4), T = c.transform, C = c, Rest = c.transform.localPosition, R = c.GetComponentInChildren<Renderer>() });
        }

        /// Desktop: a click on a key.
        public static void DesktopClick(Camera cam, Vector2 screenPos)
        {
            if (!I || !cam) return;
            var ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out var hit, 6f, 1 << KeyLayer, QueryTriggerInteraction.Collide))
                foreach (var k in I.keys) if (k.C == hit.collider) { I.Press(k); return; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var rig = PlayerRig.I;
            if (rig && rig.XR)
                for (int s = 0; s < 2; s++)
                {   // fingertip a little ahead of the glove
                    cool[s] -= dt; var h = rig.HandVis[s]; if (!h || !h.gameObject.activeInHierarchy) { inside[s] = false; continue; }
                    var tip = h.TransformPoint(new Vector3(0, -0.02f, 0.09f));
                    Key hitKey = null;
                    foreach (var k in keys) if (k.C.enabled && (k.C.ClosestPoint(tip) - tip).sqrMagnitude < 1e-6f) { hitKey = k; break; }
                    if (hitKey != null && !inside[s] && cool[s] <= 0) { Press(hitKey); cool[s] = 0.25f; XRInput.Buzz((Side)s, 0.4f, 0.03f); }
                    inside[s] = hitKey != null;
                }
            foreach (var k in keys)
            {
                k.Press = Mathf.Max(0, k.Press - dt * 6);
                k.T.localPosition = k.Rest + Vector3.forward * (0.012f * k.Press);
                if (k.R) { k.R.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", Color.Lerp(new Color(0.05f, 0.012f, 0.008f), new Color(0.9f, 0.12f, 0.05f), k.Press)); k.R.SetPropertyBlock(mpb); }
            }
            Refresh();
        }

        void Press(Key k)
        {
            k.Press = 1; Sfx.At(S.KeyPress, k.T.position, 0.8f);
            var ss = SessionService.I; var id = k.Id;
            if (id.Length == 1) { if (code.Length < 8) code.Append(id); return; }
            switch (id)
            {
                case "DEL": if (code.Length > 0) code.Length--; break;
                case "JOIN": ss?.JoinCode(code.ToString()); break;
                case "QUICK": ss?.QuickJoin(); break;
                case "PRIVATE": ss?.CreatePrivate(); break;
                case "LEAVE": ss?.Leave(); break;
                case "NIGHT":
                    var mn = MonsterNet.I;
                    if (mn && mn.IsSpawned) { if (mn.IsServer) mn.SetNightRpc(!mn.Night.Value); else Sfx.Play(S.Nope); }
                    break;
                case "EYEUP": if (PlayerRig.I) PlayerRig.I.SetEye(PlayerRig.I.Eye + 0.05f); break;
                case "EYEDN": if (PlayerRig.I) PlayerRig.I.SetEye(PlayerRig.I.Eye - 0.05f); break;
            }
        }

        float refreshT;
        void Refresh()
        {
            refreshT -= Time.deltaTime; if (refreshT > 0) return; refreshT = 0.15f;
            var ss = SessionService.I; var mn = MonsterNet.I; var nm = NetworkManager.Singleton;
            bool night = mn && mn.IsSpawned && mn.Night.Value;
            bool host = nm && nm.IsServer;
            if (Screen)
            {
                var sb = new StringBuilder();
                sb.Append(ss ? ss.Status : "OFFLINE").Append('\n');
                sb.Append("CODE: ").Append(code.Length > 0 ? code.ToString() : "_").Append('\n');
                sb.Append(night ? "THE NIGHT HAS STARTED" : host ? "PRESS START NIGHT WHEN READY" : "WAITING FOR THE HOST").Append('\n');
                sb.Append("EYE HEIGHT ").Append(PlayerRig.I ? PlayerRig.I.Eye.ToString("0.00") : "-").Append(" M");
                Screen.text = sb.ToString();
            }
            if (Players)
            {
                var sb = new StringBuilder("IN THE FOREST:\n");
                foreach (var p in NetPlayer.All) sb.Append(p.Name.Value.ToString()).Append(p.IsOwner ? " (YOU)" : "").Append('\n');
                Players.text = sb.ToString();
            }
            foreach (var k in keys) if (k.Id == "NIGHT") { var t = k.T.GetComponentInChildren<TextMesh>(); if (t) t.text = night ? "END NIGHT" : "START NIGHT"; }
        }
    }
}
