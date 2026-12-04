using UnityEngine;

namespace Gape
{
    /// The local player: XR rig (tracking-space root), head camera, gloved hands, the torch, gorilla locomotion, snap turn.
    /// Works in a headset; without one it falls back to mouse-look + WASD for testing in the editor.
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig I;
        public Transform Cam;
        public Transform[] HandVis = new Transform[2];     // glove models; their origin is the controller grip pose
        public Flashlight Torch;
        public Vector3 PalmOffset = new Vector3(0, -0.015f, 0.03f);   // palm centre from the grip pose, uncalibrated
        public Vector3 SpawnPoint = new Vector3(0, -Gape.Loco.SpawnFloor, 0);

        public readonly GorillaLocomotion Loco = new GorillaLocomotion();
        public readonly HandState[] In = new HandState[2];
        readonly bool[] tracked = new bool[2];
        bool prevY, prevB, prevStick;
        public bool Held { get; private set; }
        public float Eye = Gape.Loco.BodyDrop + Gape.Loco.BodyR;
        public bool XR { get; private set; }
        float yawDesk, pitchDesk;
        Vector3 headLocal = new Vector3(0, 1.6f, 0); Quaternion headRot = Quaternion.identity;

        void Awake()
        {
            I = this;
            Eye = Mathf.Clamp(PlayerPrefs.GetFloat("gape.eye", Eye), 0.35f, 1.5f);
            ApplyEye();
            transform.position = SpawnPoint;
        }

        void OnEnable() { Application.onBeforeRender += BeforeRender; }
        void OnDisable() { Application.onBeforeRender -= BeforeRender; }

        public void SetEye(float e) { Eye = Mathf.Clamp(Mathf.Round(e * 100) / 100, 0.35f, 1.5f); ApplyEye(); PlayerPrefs.SetFloat("gape.eye", Eye); }
        void ApplyEye() { Loco.BodyDrop = Eye - Gape.Loco.BodyR; }

        void ReadHead()
        {
            XR = XRInput.Active;
            if (XR) { XRInput.EnsureFloorOrigin(); if (XRInput.Head(out var p, out var r)) { headLocal = p; headRot = r; } }
            Cam.localPosition = headLocal; Cam.localRotation = headRot;
        }

        void BeforeRender()
        {
            if (!XR) return;
            if (XRInput.Head(out var p, out var r)) { Cam.localPosition = p; Cam.localRotation = r; }
            for (int s = 0; s < 2; s++) PlaceHand(s, XRInput.Hand((Side)s));
        }

        Vector3 PalmWorld(int s) => transform.TransformPoint(In[s].Pos + In[s].Rot * Mirror(PalmOffset, s));
        static Vector3 Mirror(Vector3 v, int s) => s == 0 ? new Vector3(-v.x, v.y, v.z) : v;

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            ReadHead();
            var M = MonsterView.Cur;
            Held = M.VictimIsMe && (M.State == MState.Grab || M.State == MState.Dead);
            if (XR) XrUpdate(dt); else DesktopUpdate(dt);
            if (Held) HoldAt(M.H);
            if (Overlay.I) Overlay.I.Hurt = Held ? (1 - M.Hp) * 0.45f : 0;
        }

        void XrUpdate(float dt)
        {
            for (int s = 0; s < 2; s++) { In[s] = XRInput.Hand((Side)s); tracked[s] = In[s].Tracked; }
            // torch: Y or B
            bool y = In[0].Secondary, b = In[1].Secondary;
            if ((y && !prevY) || (b && !prevB)) { if (Torch) Torch.Toggle(); XRInput.Buzz(y && !prevY ? Side.Left : Side.Right, 0.3f, 0.02f); }
            prevY = y; prevB = b;
            // snap turn round the head
            float sx = In[1].Stick.x; bool st = Mathf.Abs(sx) > 0.7f;
            if (st && !prevStick && !Held) transform.RotateAround(Cam.position, Vector3.up, Mathf.Sign(sx) * Gape.Loco.TurnDeg);
            if (Mathf.Abs(sx) < 0.3f) prevStick = false; else if (st) prevStick = true;
            if (!Held) Loco.Step(transform, () => Cam.position, PalmWorld, s => In[s].Pos, tracked, dt);
            for (int s = 0; s < 2; s++)
            {
                PlaceHand(s, In[s]);
                var h = Loco.Hands[s];
                if (h.NewTouch && h.Contact.Kind == HitKind.Ground && h.Vel.magnitude > 0.8f) Sfx.At(S.Slap, h.Phys, 0.6f);
                if (h.NewTouch && h.Contact.Kind == HitKind.Tree) { float sp = 0; foreach (var v in h.Recent) sp = Mathf.Max(sp, -Vector3.Dot(v, h.N)); if (sp > 0.6f) { Sfx.At(S.ThumpBark, h.Phys, Mathf.Clamp01(sp / 3)); XRInput.Buzz((Side)s, Mathf.Clamp01(sp / 3), 0.04f); } }
            }
        }

        void PlaceHand(int s, HandState st)
        {
            var v = HandVis[s]; if (!v) return;
            v.gameObject.SetActive(st.Tracked || !XR);
            if (!st.Tracked) return;
            var held = Loco.Hands[s].Init ? Loco.Hands[s].Phys - PalmWorld(s) : Vector3.zero;   // a surface holds the glove back
            v.position = transform.TransformPoint(st.Pos) + held; v.rotation = transform.rotation * st.Rot;
        }

        void DesktopUpdate(float dt)
        {
            // test mode: right mouse looks, WASD walks on the ground, F torch
            if (DesktopInput.Look) { var md = DesktopInput.MouseDelta; yawDesk += md.x * 3; pitchDesk = Mathf.Clamp(pitchDesk - md.y * 3, -80, 80); }
            headLocal = new Vector3(0, 1.6f, 0); headRot = Quaternion.Euler(pitchDesk, yawDesk, 0);
            Cam.localPosition = headLocal; Cam.localRotation = headRot;
            if (DesktopInput.TorchPressed && Torch) Torch.Toggle();
            if (!Held)
            {
                var f = Cam.forward; f.y = 0; f.Normalize(); var r = Vector3.Cross(Vector3.up, f);
                var mi = DesktopInput.Move; var mv = (f * mi.y + r * mi.x) * (DesktopInput.Run ? 5f : 2.2f) * dt;
                transform.position += mv;
                var c = Cam.position - Vector3.up * Loco.BodyDrop;
                for (int i = 0; i < 3; i++) { if (!EnvPhysics.Collide(c, Gape.Loco.BodyR, true, out var h) || h.Depth <= 0) break; transform.position += h.Normal * h.Depth; c += h.Normal * h.Depth; }
                float down = c.y - Gape.Loco.BodyR; if (down > 0.01f) transform.position -= Vector3.up * Mathf.Min(down, 4 * dt);
            }
            // gloves float in front so the torch works
            for (int s = 0; s < 2; s++)
            {
                In[s] = new HandState { Tracked = true, Pos = headLocal + headRot * new Vector3(s == 0 ? -0.2f : 0.2f, -0.25f, 0.35f), Rot = headRot };
                PlaceHand(s, In[s]);
            }
            if (DesktopInput.Click) LobbyTerminal.DesktopClick(Cam.GetComponent<Camera>(), DesktopInput.MousePos);
        }

        /// The monster has you: your body goes where it holds you.
        public void HoldAt(Vector3 h)
        {
            if (!U.Finite(h)) return;
            transform.position += h - Cam.position;
            Loco.Stop();
        }

        public void Respawn()
        {
            transform.SetPositionAndRotation(SpawnPoint + new Vector3(U.R(-1.5f, 1.5f), 0, U.R(-0.5f, 0.5f)), Quaternion.identity);
            Loco.Stop(); Fear.Kill = 0;
            if (Overlay.I) { Overlay.I.ClearBlood(); Overlay.I.Fade = 1; }
        }
    }
}
