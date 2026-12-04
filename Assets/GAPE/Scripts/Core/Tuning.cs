// All gameplay numbers in one place. Metres, seconds, m/s, degrees unless noted.
// Ported from the WebXR build (v14); every value is uncalibrated on a real headset until tested.
using UnityEngine;

namespace Gape
{
    public static class Loco
    {
        public const float Strength = 1.4f;      // planted-hand push multiplier along the surface
        public const float BodyR = 0.18f;        // torso sphere under the head
        public const float BodyDrop = 0.42f;     // torso centre below the eyes
        public const float HandR = 0.045f;       // palm sphere
        public const float Skin = 0.003f;        // still "touching" this far off a surface
        public const float Release = 0.004f;     // lift a hand this far off the surface and it lets go
        public const float HeadR = 0.16f;
        public const float Gravity = 9.8f;
        public const float AirDrag = 0.25f;
        public const float GroundFriction = 9f;
        public const int VelFrames = 5;
        public const float FlingMul = 1.15f;
        public const float MaxFling = 6.5f;
        public const float MinFling = 0.3f;
        public const float MaxArm = 0.9f;        // physical hand held this far from the real hand: let go
        public const float TurnDeg = 45f;
        public const float WorldR = 52f;         // the forest's edge
        public const float SpawnFloor = 1.0f;    // rig placed this far below 0 at spawn so standing eyes sit low like a gorilla
    }

    public static class Mon
    {
        public const float Scale = 1.25f, TrunkY = 1.3f, BodyR = 0.28f, Behind = 0.36f, PeekOut = 0.12f, Lean = 0.32f, HeadUp = 0.36f, HeadTilt = 0.45f;
        public const float StartDelay = 10f, SightR = 32f, LookDeg = 20f, ViewDeg = 55f, React = 0.15f, HideSec = 0.18f, SnapSpeed = 10f;
        public const float LurkSec = 45f, LurkLean = 0.55f, StareSec = 0.8f, FreezeSec = 1.2f, BackOff = 1.3f;
        public static readonly Vector2 LurkD = new Vector2(10, 15), WatchSec = new Vector2(5, 9), PeekD = new Vector2(5, 10);
        public const int PeeksToHunt = 6, CaughtToHunt = 4;
        public const float PeekMaxSec = 110f, WaitAwayDeg = 30f, GiveUpSec = 14f, PeekRate = 1.4f;
        public static readonly Vector2 WaitHidden = new Vector2(1.2f, 3f), PeekHold = new Vector2(2.5f, 6f);
        public const float Sneak = 3f, Dash = 7f, HuntRun = 5.2f, HuntCover = 3.5f, HuntAccel = 0.05f, HuntMaxBoost = 1.8f, Lead = 0.45f, RushD = 3.5f, LungeD = 2.6f;
        public const float GrabR = 1.0f, GrabDY = 1.0f, StandOff = 1.0f, HoldD = 0.62f, HoldY = 1.45f;
        public const float LiftSec = 0.6f, WindSec = 0.45f, SlamSec = 0.13f, RecoilSec = 0.55f; public const int Slams = 4;
        public const float FaceD = 0.4f, BiteStart = 0.7f, CutAt = 3.6f, CutSec = 0.9f;
        public static readonly Vector2 BiteEvery = new Vector2(0.28f, 0.5f);
        public const float LitDeg = 13f;
    }

    public static class Gait
    {
        public const float StandY = 0.95f, CrawlY = 0.84f, RearY = 1.1f, PeekRise = 0.15f;
        public const float PitchStand = 0.22f, PitchCrawl = 0.62f, PitchAir = 0.45f, PitchRear = -0.05f;
        public const float Accel = 25f, Decel = 14f, WalkMax = 1.8f, WalkFast = 3.0f, Spread = 0.28f, Ahead = 0.42f, Reach = 0.42f;
        public static readonly Vector2 StepSec = new Vector2(0.14f, 0.32f);
        public const float Lift = 0.12f, HandLen = 0.26f;
        public const float LeapVy = 2.4f, LeapMin = 1.2f, LeapMax = 3.8f, LeapSpeedMax = 9f, ContactSec = 0.14f, Gravity = 9.8f;
        public const float JumpVyMax = 7f, JumpDXZ = 2.4f, JumpDY = 0.7f, TreeY = 0.6f, TreeGrab = 0.14f;
    }

    public static class Dread
    {
        public const float HbMin = 58, HbMax = 150, HbFrom = 0.22f, HapticFrom = 0.45f, Vignette = 0.62f;
        public static readonly Vector2 QuietD = new Vector2(16, 6);
        public const float FlickerD = 9f, FlickerNear = 1.4f;
        public static readonly Vector2 EventEvery = new Vector2(12, 28), TwitchEvery = new Vector2(0.5f, 2.6f), TwitchHunt = new Vector2(0.15f, 0.8f);
        public const float BehindFirst = 18f, StrobeFirst = 28f;
        public static readonly Vector2 StrobeEvery = new Vector2(35, 60), StrobeD = new Vector2(3.5f, 5f), BehindEvery = new Vector2(28, 50), BehindD = new Vector2(4.2f, 5.2f);
        public const float BehindStare = 0.25f, BehindCreep = 0.35f, BehindStop = 3.3f, BehindMax = 9f;
    }

    public static class Torch
    {
        public const float Intensity = 9f;        // URP spot intensity (candela-ish); uncalibrated
        public const float Angle = 60f;           // full cone angle
        public const float InnerAngle = 22f;
        public const float Range = 28f;
        public const float FlickerOdds = 0.06f;
        public const float BeamLen = 8f, BeamAlpha = 0.09f;
    }

    public static class ForestCfg
    {
        public const int Seed = 1337, Count = 320;
        public const float MinR = 3f, MaxR = 55f, OldShare = 0.2f;
        public static readonly Vector2 PineH = new Vector2(12, 18), OldScale = new Vector2(1.1f, 1.5f);
        public const float GroundTile = 3f, GroundSize = 130f;
    }
}
