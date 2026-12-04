using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Gape
{
    public enum Side { Left = 0, Right = 1 }

    public struct HandState
    {
        public bool Tracked;
        public Vector3 Pos;        // tracking space (rig local)
        public Quaternion Rot;
        public float Grip, Trigger;
        public bool Primary, Secondary, StickClick;   // Quest: X/A primary, Y/B secondary
        public Vector2 Stick;
    }

    /// Reads the headset and controllers through UnityEngine.XR.InputDevices (works with the OpenXR plugin,
    /// no Input System actions to set up). Positions are in tracking space, floor origin.
    public static class XRInput
    {
        static readonly List<XRInputSubsystem> subs = new List<XRInputSubsystem>();
        static bool floorSet;

        public static bool Active => XRSettings.isDeviceActive;

        public static void EnsureFloorOrigin()
        {
            if (floorSet) return;
            SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs)
                if (s.running && s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) floorSet = true;
        }

        public static bool Head(out Vector3 pos, out Quaternion rot)
        {
            var d = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            pos = default; rot = Quaternion.identity;
            if (!d.isValid) return false;
            bool ok = d.TryGetFeatureValue(CommonUsages.devicePosition, out pos) & d.TryGetFeatureValue(CommonUsages.deviceRotation, out rot);
            if (d.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) ok = false;
            return ok && U.Finite(pos);
        }

        public static HandState Hand(Side s)
        {
            var d = InputDevices.GetDeviceAtXRNode(s == Side.Left ? XRNode.LeftHand : XRNode.RightHand);
            var h = new HandState { Rot = Quaternion.identity };
            if (!d.isValid) return h;
            bool p = d.TryGetFeatureValue(CommonUsages.devicePosition, out h.Pos);
            bool r = d.TryGetFeatureValue(CommonUsages.deviceRotation, out h.Rot);
            h.Tracked = p && r && U.Finite(h.Pos);
            if (d.TryGetFeatureValue(CommonUsages.isTracked, out bool tr) && !tr) h.Tracked = false;
            d.TryGetFeatureValue(CommonUsages.grip, out h.Grip);
            d.TryGetFeatureValue(CommonUsages.trigger, out h.Trigger);
            d.TryGetFeatureValue(CommonUsages.primaryButton, out h.Primary);
            d.TryGetFeatureValue(CommonUsages.secondaryButton, out h.Secondary);
            d.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out h.StickClick);
            d.TryGetFeatureValue(CommonUsages.primary2DAxis, out h.Stick);
            return h;
        }

        public static void Buzz(Side s, float amp, float seconds)
        {
            var d = InputDevices.GetDeviceAtXRNode(s == Side.Left ? XRNode.LeftHand : XRNode.RightHand);
            if (d.isValid && d.TryGetHapticCapabilities(out var cap) && cap.supportsImpulse)
                d.SendHapticImpulse(0, Mathf.Clamp01(amp), Mathf.Max(0.005f, seconds));
        }
    }
}
