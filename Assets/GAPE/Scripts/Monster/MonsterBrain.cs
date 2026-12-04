using System.Collections.Generic;
using UnityEngine;

namespace Gape
{
    public interface IMonsterEvents
    {
        void Emit(Ev e, Vector3 p, Vector3 n, ulong who, float f);
        void Sound(S s, Vector3 p);
    }

    /// Gape's mind and body, run only by the host.
    /// It has no legs: it walks on its hands like you, grabs trunks as it passes and throws itself forward in long leaps
    /// when it's in a hurry. It lurks far off behind trunks and only crosses between trees where you aren't looking.
    /// Then it peeks round the edge of a trunk: it waits until you look elsewhere, leans out, and the moment you look
    /// straight at it (or put the torch on it) it snaps back and later picks another tree, closer, off to your side.
    /// After enough peeks it hunts: sprints while you look away, darts trunk to trunk while you watch, aiming where
    /// you're heading. Get within arm's reach and it grabs you, lifts you and slams you into the nearest tree until
    /// you're dead - then pins you to the bark, pulls its face to yours and bites until the picture cuts to black.
    public class MonsterBrain
    {
        readonly Forest W; readonly MonsterRig Rig; readonly IMonsterEvents Out;
        public MonsterBrain(Forest w, MonsterRig rig, IMonsterEvents ev) { W = w; Rig = rig; Out = ev; Reset(); }

        // ---- state ----
        public MState St; public MSub Sub;
        public float T, PhaseT, SubT, SndT, Peek, Hold, LookT, SeenT, HuntT, Reach, Hp = 1, CoverT, GoalD, BiteT, BiteK;
        public int Side = 1, Caught, Peeks;
        public Vector3 Pos = new Vector3(0, 0, -40), Mv, Want, Uv, Mp, Hh, Hfrom, Pvel, Plast;
        public float Yaw, Speed; public float? Face;
        public Trunk Tree;
        public bool Visible, Direct, Cut, Night, Stuck;
        float gx = 1e9f, gz = 1e9f, bestD = 1e9f, stuckT;
        public ulong Victim = ulong.MaxValue, Target = ulong.MaxValue; float pickT;
        // senses
        Vector3 E, F; public float Dist = 99; public bool LookedAt, InView, Lit;
        // dread (host-side parts: the thing behind you, the strobe, the twitch)
        float behindT = Dread.BehindFirst, strobeT = Dread.StrobeFirst, twT = 1, twHold, behindLook;
        Vector3 tw; struct Strobe { public float t; public Vector3 save, p; public bool shown, stung, off; }
        Strobe? strobe;
        // gait
        public class GHand { public int Side; public Vector3 P, From, To; public bool Swing, OnTree; public float Tt, Dur; }
        public bool GInit, Air; public float Gy = Gait.StandY, Vy, LandY = Gait.CrawlY, ContactT, Pitch = 0.3f; public Vector3 GVel; public int Leaps;
        public readonly GHand[] Hands = { new GHand { Side = 1 }, new GHand { Side = -1 } };

        public void Reset()
        {
            Hp = 1; Caught = 0; Peeks = 0; HuntT = 0; Reach = 0; Peek = 0; Tree = null; Face = null; Speed = 0; BiteK = 0; Cut = false;
            Victim = ulong.MaxValue; strobe = null; GInit = false; Air = false; Pos = new Vector3(0, 0, -40); Visible = false; SetState(MState.Wait);
        }

        void SetState(MState s) { St = s; PhaseT = 0; Sub = MSub.None; SubT = 0; }

        // ---------- targeting ----------
        List<PView> players;
        PView? Tgt() { foreach (var p in players) if (p.Id == Target) return p; return null; }

        void PickTarget(float dt)
        {
            if (players.Count == 0) { Target = ulong.MaxValue; return; }
            if (St == MState.Grab || St == MState.Dead) { Target = Victim; return; }
            bool alive = false; foreach (var p in players) if (p.Id == Target) alive = true;
            if (!alive) Target = ulong.MaxValue;
            if (Visible) foreach (var p in players) if (p.Id != Target && U.FlatDist(p.Eye, Pos) < Mon.GrabR) { Target = p.Id; return; }
            pickT -= dt; if (pickT > 0 && Target != ulong.MaxValue) return;
            pickT = 3;
            float bd = 1e9f; foreach (var p in players) { float d = U.FlatDist(p.Eye, Pos); if (d < bd) { bd = d; Target = p.Id; } }
        }

        // ---------- senses ----------
        float Gaze(Vector3 p) { var g = p - E; float l = g.magnitude; if (l < 1e-4f) return 0; return Mathf.Acos(Mathf.Clamp(Vector3.Dot(g / l, F), -1, 1)) * Mathf.Rad2Deg; }

        void Sense(float dt)
        {
            var t = Tgt();
            if (t.HasValue) { E = t.Value.Eye; F = t.Value.Fwd; } else { E = new Vector3(0, 0.6f, 0); F = Vector3.forward; }
            Pvel = (E - Plast) / Mathf.Max(dt, 1e-3f); if (Pvel.magnitude > 15) Pvel = Vector3.zero; Plast = E;
            Vector3 mH = Rig.HeadPoint, mC = Rig.ChestPoint;
            Dist = U.Hyp(Pos.x - E.x, Pos.z - E.z);
            if (!Visible) { LookedAt = InView = Lit = false; return; }
            bool visH = W.Blocked(E.x, E.z, mH.x, mH.z) == null, visC = W.Blocked(E.x, E.z, mC.x, mC.z) == null;
            float aH = Gaze(mH), aC = Gaze(mC);
            LookedAt = visH && aH < Mon.LookDeg && Dist < Mon.SightR;
            InView = ((visH && aH < Mon.ViewDeg) || (visC && aC < Mon.ViewDeg)) && Dist < Mon.SightR;
            Lit = false;
            if (t.HasValue && t.Value.TorchOn)
            {
                var m = mC - t.Value.TorchPos; float d = m.magnitude;
                Lit = d < 15 && d > 1e-3f && Vector3.Dot(m / d, t.Value.TorchDir) > Mathf.Cos(Mon.LitDeg * Mathf.Deg2Rad) && W.Blocked(t.Value.TorchPos.x, t.Value.TorchPos.z, mC.x, mC.z) == null;
            }
        }

        // ---------- places ----------
        Vector3 TreeDir(Trunk t) { var o = new Vector3(t.X - E.x, 0, t.Z - E.z); float l = o.magnitude; return l > 1e-5f ? o / l : Vector3.forward; }
        Vector3 HideSpot(Trunk t) { var d = TreeDir(t); return new Vector3(t.X + d.x * (t.R + Mon.Behind), 0, t.Z + d.z * (t.R + Mon.Behind)); }
        Vector3 PeekSpot(Trunk t, int side, float amt)
        {
            var d = TreeDir(t); float lat = (t.R + Mon.PeekOut) * amt, back = t.R + Mon.Behind - 0.1f * amt;
            return new Vector3(t.X + d.x * back - d.z * side * lat, 0, t.Z + d.z * back + d.x * side * lat);
        }
        bool SeenAt(float x, float z, float y) => U.Hyp(x - E.x, z - E.z) < Mon.SightR && Gaze(new Vector3(x, y, z)) < Mon.ViewDeg && W.Blocked(E.x, E.z, x, z) == null;
        bool RouteSeen(Vector3 a, Vector3 b) { for (int k = 1; k <= 5; k++) if (SeenAt(Mathf.Lerp(a.x, b.x, k / 6f), Mathf.Lerp(a.z, b.z, k / 6f), 1.2f)) return true; return false; }

        Trunk PickTree(float dmin, float dmax, bool closer)
        {
            Trunk best = null; float bs = -1e9f; var T = W.Trunks; if (T.Count == 0) return null;
            for (int i = 0; i < 90; i++)
            {
                var t = T[Random.Range(0, T.Count)]; if (t == Tree || !t.Hide) continue;
                float d = U.Hyp(t.X - E.x, t.Z - E.z); if (d < dmin || d > dmax) continue;
                var hs = HideSpot(t); if (W.Crowded(hs, t)) continue;
                float ga = Gaze(new Vector3(t.X, 1.3f, t.Z)), travel = U.Hyp(hs.x - Pos.x, hs.z - Pos.z);
                float s = Mathf.Min(ga, 140) * 0.035f - travel * 0.07f + Mathf.Min(t.R, 0.5f) * 3 + Random.value * 0.8f;
                if (closer) s -= d * 0.25f; if (RouteSeen(Pos, hs)) s -= 5;
                if (s > bs) { bs = s; best = t; }
            }
            return best;
        }
        Trunk NearestCover(float maxD)
        {
            Trunk best = null; float bd = 1e9f;
            foreach (var t in W.Trunks) { if (!t.Hide) continue; float d = U.Hyp(t.X - Pos.x, t.Z - Pos.z); if (d < bd && d < maxD && U.Hyp(t.X - E.x, t.Z - E.z) > 2.5f) { bd = d; best = t; } }
            return best;
        }
        Trunk CoverToward()
        {
            Trunk best = null; float bs = -1e9f;
            foreach (var t in W.Trunks)
            {
                if (!t.Hide || t == Tree) continue; float dm = U.Hyp(t.X - Pos.x, t.Z - Pos.z), dp = U.Hyp(t.X - E.x, t.Z - E.z);
                if (dm > 6 || dp > Dist - 1.2f || dp < 1.5f) continue;
                float s = -dm * 0.5f - dp * 0.3f + Gaze(new Vector3(t.X, 1.3f, t.Z)) * 0.02f; if (s > bs) { bs = s; best = t; }
            }
            return best;
        }

        /// Sets the velocity it wants: towards goal, round trunks in the way along their tangent. True once there.
        bool Steer(Vector3 goal, float speed, float dt)
        {
            if (U.Hyp(goal.x - gx, goal.z - gz) > 0.5f) { gx = goal.x; gz = goal.z; bestD = 1e9f; stuckT = 0; Stuck = false; }
            float d = U.Hyp(goal.x - Pos.x, goal.z - Pos.z); GoalD = d; Want = Vector3.zero;
            if (d < 0.06f) return true;
            var g = new Vector3(goal.x - Pos.x, 0, goal.z - Pos.z);
            var bt = W.Obstacle(Pos.x, Pos.z, goal.x, goal.z, Mon.BodyR);
            if (bt != null && U.Hyp(goal.x - bt.X, goal.z - bt.Z) > bt.R + Mon.BodyR * 0.5f)
            {
                float R = bt.R + Mon.BodyR + 0.06f, ox = Pos.x - bt.X, oz = Pos.z - bt.Z, od = Mathf.Max(U.Hyp(ox, oz), 1e-4f), a0 = Mathf.Atan2(oz, ox), ag = Mathf.Atan2(goal.z - bt.Z, goal.x - bt.X);
                float side = Mathf.Sign(Mathf.Atan2(Mathf.Sin(ag - a0), Mathf.Cos(ag - a0))); if (side == 0) side = 1;
                if (od > R + 0.02f) { float a = a0 + side * Mathf.Acos(R / od); g = new Vector3(bt.X + Mathf.Cos(a) * R - Pos.x, 0, bt.Z + Mathf.Sin(a) * R - Pos.z); }
                else g = new Vector3(-oz * side, 0, ox * side);
            }
            float L = Mathf.Max(g.magnitude, 1e-4f), v = Mathf.Min(speed, Mathf.Sqrt(2 * Gait.Decel * d) + 0.2f); Want = g * (v / L);
            if (d < bestD - 0.02f) { bestD = d; stuckT = 0; } else stuckT += dt;
            Stuck = stuckT > 1.2f; if (Stuck && d < 0.6f) return true;
            return d < 0.1f;
        }

        Vector3 HeadOut(Trunk t, int side)
        {
            var o = PeekSpot(t, side, 1); var d = TreeDir(t); float k = Mathf.Sin(Mon.Lean) * Mon.HeadUp;
            return new Vector3(o.x - d.z * side * k, Gait.StandY + Gait.PeekRise + Mon.HeadUp, o.z + d.x * side * k);
        }
        int PickSide(Trunk t)
        {
            var ok = new List<int>();
            foreach (int sd in new[] { 1, -1 }) { var h = HeadOut(t, sd); if (W.Blocked(E.x, E.z, h.x, h.z) == null && !W.Crowded(PeekSpot(t, sd, 1), t)) ok.Add(sd); }
            return ok.Count > 0 ? ok[Random.Range(0, ok.Count)] : 0;
        }

        void PlaceFar()
        {
            Trunk best = null; float bd = -1;
            for (int i = 0; i < 60 && W.Trunks.Count > 0; i++)
            {
                var t = W.Trunks[Random.Range(0, W.Trunks.Count)]; float d = U.Hyp(t.X - E.x, t.Z - E.z);
                if (d < 18 || d > 30 || !t.Hide) continue; float a = Gaze(new Vector3(t.X, 1.3f, t.Z)); if (a > bd) { bd = a; best = t; }
            }
            Tree = best; Pos = best != null ? HideSpot(best) : new Vector3(E.x, 0, E.z + 25); Visible = true; GInit = false;
        }

        // ---------- phases ----------
        void Lurk(float dt)
        {
            if (Tree == null && Sub != MSub.None && Sub != MSub.Behind && Sub != MSub.Strobe) Sub = MSub.None;
            if (Sub == MSub.Strobe) { StrobeTick(dt); return; }
            if (Sub == MSub.Behind) { BehindTick(dt); return; }
            if (Sub == MSub.Go && !InView && behindT <= 0 && Dist > 6 && TryBehind()) return;
            if (Sub == MSub.None)
            {
                var t = PickTree(Mon.LurkD.x, Mon.LurkD.y, false); if (t != null) Tree = t; if (Tree == null) return;
                Side = Random.value < 0.5f ? 1 : -1; Sub = MSub.Go; SubT = 0; SeenT = 0;
            }
            if (Sub == MSub.Go)
            {
                Peek = U.Approach(Peek, 0, dt, 4);
                if (InView) { SeenT += dt; if (SeenT > Mon.FreezeSec) { var c = NearestCover(8); if (c != null) Tree = c; Steer(HideSpot(Tree), Mon.BackOff, dt); } }   // seen in the open: freezes, then backs into cover
                else
                {
                    SeenT = 0;
                    if (Steer(HideSpot(Tree), Mon.Dash, dt)) { Sub = MSub.Watch; SubT = 0; Hold = U.R(Mon.WatchSec); LookT = 0; int sd = PickSide(Tree); if (sd != 0) Side = sd; }
                    else if (Stuck && SubT > 3) Sub = MSub.None;
                }
            }
            else if (Sub == MSub.Watch)
            {
                Peek = U.Approach(Peek, Mon.LurkLean, dt, 0.5f); Steer(PeekSpot(Tree, Side, Peek), 2, dt);
                if (LookedAt || Lit) { LookT += dt; if (LookT > Mon.StareSec) { Sub = MSub.Back; SubT = 0; } } else LookT = Mathf.Max(0, LookT - dt);
                if (SubT > Hold) { Sub = MSub.Back; SubT = 0; }
            }
            else if (Sub == MSub.Back) { Peek = U.Approach(Peek, 0, dt, 0.9f); Steer(PeekSpot(Tree, Side, Peek), 2, dt); if (Peek <= 0 && !InView) Sub = MSub.None; }
            if (PhaseT > Mon.LurkSec && Sub != MSub.Watch && !InView) SetState(MState.Peek);
        }

        void PeekPhase(float dt)
        {
            if (Tree == null && Sub != MSub.None && Sub != MSub.Behind && Sub != MSub.Strobe) Sub = MSub.None;
            bool done = Peeks + Caught >= Mon.PeeksToHunt || Caught >= Mon.CaughtToHunt || PhaseT > Mon.PeekMaxSec;
            if (done && Peek < 0.05f && (Sub == MSub.None || Sub == MSub.Hidden || Sub == MSub.Hidden2)) { StartHunt(); return; }
            switch (Sub)
            {
                case MSub.Behind: BehindTick(dt); break;
                case MSub.Strobe: StrobeTick(dt); break;
                case MSub.None:
                    {
                        if (behindT <= 0 && !InView && Dist > 6 && TryBehind()) break;
                        float k = Mathf.Clamp01((Peeks + Caught) / (float)Mon.PeeksToHunt), dmax = Mathf.Lerp(Mon.PeekD.y, Mon.PeekD.x + 1.5f, k);
                        var t = PickTree(Mathf.Max(3, dmax - 3.5f), dmax, true); if (t != null) Tree = t; if (Tree == null) break;
                        Side = Random.value < 0.5f ? 1 : -1; Sub = MSub.Go; SubT = 0; break;
                    }
                case MSub.Go:
                    {
                        Peek = U.Approach(Peek, 0, dt, 6);
                        if (InView && SubT > 0.1f) { var c = NearestCover(6); if (c != null && c != Tree) { Tree = c; SubT = 0; } }   // spotted crossing: darts behind the nearest trunk
                        if (Steer(HideSpot(Tree), Mon.Dash, dt) && !InView) { Sub = MSub.Hidden; SubT = 0; Hold = U.R(Mon.WaitHidden); }
                        else if (Stuck && SubT > 3) Sub = MSub.None;
                        break;
                    }
                case MSub.Hidden:
                    {
                        Steer(HideSpot(Tree), Mon.Sneak, dt); Peek = U.Approach(Peek, 0, dt, 6);   // keeps the trunk between you as you move
                        bool away = Gaze(new Vector3(Tree.X, 1.3f, Tree.Z)) > Mon.WaitAwayDeg;   // only leans out once you look elsewhere
                        if (SubT > Hold && away)
                        {
                            int sd = PickSide(Tree); if (sd == 0) { Sub = MSub.None; break; }
                            Side = sd; Sub = MSub.Out; SubT = 0; Hold = U.R(Mon.PeekHold); LookT = 0; if (Random.value < 0.5f) Out.Sound(S.Creak, Rig.HeadPoint);
                        }
                        else if (SubT > Mon.GiveUpSec) Sub = MSub.None;   // you keep watching its tree: it goes elsewhere
                        break;
                    }
                case MSub.Out:
                    {
                        Peek = U.Approach(Peek, 1, dt, Mon.PeekRate); Steer(PeekSpot(Tree, Side, Peek), 3, dt);
                        if (LookedAt || Lit) { LookT += dt; if (LookT > Mon.React) { Sub = MSub.Snap; SubT = 0; Caught++; Out.Sound(S.Hide, Rig.HeadPoint); } } else LookT = 0;
                        if (Sub == MSub.Out && SubT > Hold) { Peeks++; Sub = MSub.Retreat; SubT = 0; if (Dist < 9) Out.Sound(S.Breath, Rig.HeadPoint); }
                        break;
                    }
                case MSub.Snap:
                    Peek = U.Approach(Peek, 0, dt, 1 / Mon.HideSec); Steer(PeekSpot(Tree, Side, Peek), Mon.SnapSpeed, dt);
                    if (Peek <= 0 && SubT > Mon.HideSec) { Sub = MSub.Hidden2; SubT = 0; Hold = U.R(1.5f, 3); }
                    break;
                case MSub.Retreat:
                    Peek = U.Approach(Peek, 0, dt, 1.1f); Steer(PeekSpot(Tree, Side, Peek), 3, dt);
                    if (Peek <= 0) { Sub = MSub.Hidden2; SubT = 0; Hold = U.R(0.8f, 2); }
                    break;
                case MSub.Hidden2:
                    Steer(HideSpot(Tree), Mon.Sneak, dt); if (SubT > Hold && !InView) Sub = MSub.None; break;
            }
        }

        void StartHunt()
        {
            Out.Emit(Ev.Hunt, Rig.HeadPoint, Vector3.zero, Target, 0);
            SetState(MState.Hunt); HuntT = 0; CoverT = 0; Tree = null; Peek = Mathf.Min(Peek, 0.5f);
            Out.Sound(S.Shriek, Rig.HeadPoint);
        }

        void Hunt(float dt)
        {
            HuntT += dt; CoverT -= dt; float boost = Mathf.Min(Mon.HuntMaxBoost, 1 + HuntT * Mon.HuntAccel); Peek = U.Approach(Peek, 0, dt, 5);
            var lead = E + Pvel * Mon.Lead; lead.y = 0;   // where you're going, not where you are
            if ((LookedAt || Lit) && Dist > Mon.RushD)
            {   // watched: bound from trunk to trunk towards you
                if (Tree == null || CoverT <= 0) { Tree = CoverToward(); CoverT = 0.8f; }
                if (Tree != null) Steer(HideSpot(Tree), Mon.HuntCover * boost, dt); else Steer(lead, Mon.HuntCover * boost, dt);
            }
            else Steer(lead, Mon.HuntRun * boost, dt);
            Reach = Mathf.Clamp01(1 - Dist / 4);
            if (SndT <= 0) { SndT = U.R(0.25f, 0.5f); Out.Sound(S.Chatter, Rig.HeadPoint); }
            if (!Air && ContactT <= 0 && Dist < Gait.JumpDXZ && E.y - (Gy + 0.35f) > Gait.JumpDY) JumpAt(E);   // you climbed: it jumps for you
        }

        void StartGrab(ulong who, Vector3 eye)
        {
            Victim = who; Target = who; E = eye;
            SetState(MState.Grab); Air = false; Vy = 0; GVel = Vector3.zero;
            Tree = W.NearestTreeTo(E); var t = Tree;
            if (t == null) { Tree = t = new Trunk { X = E.x + 1, Z = E.z, R = 0.3f }; }
            Uv = new Vector3(E.x - t.X, 0, E.z - t.Z); if (Uv.sqrMagnitude < 1e-4f) Uv = Vector3.right; Uv.Normalize();
            Mp = new Vector3(t.X + Uv.x * (t.R + Mon.StandOff), 0, t.Z + Uv.z * (t.R + Mon.StandOff));
            Hfrom = E; Hh = E; Sub = MSub.Lift; SubT = 0;
            Out.Emit(Ev.Grab, Hh, Vector3.zero, Victim, 0);
        }

        Vector3 HoldPoint() => new Vector3(Mp.x - Uv.x * Mon.HoldD, Mon.HoldY, Mp.z - Uv.z * Mon.HoldD);

        void Grab(float dt)
        {
            var t = Tree; var u = Uv; Steer(Mp, 4, dt); Direct = true; Face = Mathf.Atan2(-u.x, -u.z); Reach = 1;
            var hold = HoldPoint();
            if (Sub == MSub.Lift) { Hh = Vector3.Lerp(Hfrom, hold, U.SStep(SubT / Mon.LiftSec, 0, 1)); if (SubT > Mon.LiftSec) { Sub = MSub.Wind; SubT = 0; Hfrom = Hh; } }
            else if (Sub == MSub.Wind)
            {
                var w = new Vector3(Mp.x - u.x * (Mon.HoldD - 0.22f), Mon.HoldY + 0.12f, Mp.z - u.z * (Mon.HoldD - 0.22f));
                Hh = Vector3.Lerp(Hfrom, w, U.SStep(SubT / Mon.WindSec, 0, 1)); if (SubT > Mon.WindSec) { Sub = MSub.Slam; SubT = 0; Hfrom = Hh; }
            }
            else if (Sub == MSub.Slam)
            {
                var x = new Vector3(t.X + u.x * (t.R + Loco.HeadR * 0.85f), Mon.HoldY - 0.1f, t.Z + u.z * (t.R + Loco.HeadR * 0.85f));
                float k = Mathf.Min(1, SubT / Mon.SlamSec); Hh = Vector3.Lerp(Hfrom, x, k * k);
                if (k >= 1) { Impact(); if (Hp <= 0.001f) { Die(); return; } Sub = MSub.Recoil; SubT = 0; Hfrom = Hh; }
            }
            else if (Sub == MSub.Recoil) { float k = U.SStep(SubT / Mon.RecoilSec, 0, 1); Hh = Vector3.Lerp(Hfrom, hold, k); if (k >= 1) { Sub = MSub.Wind; SubT = 0; Hfrom = Hh; } }
        }

        void Impact()
        {
            Hp -= 1f / Mon.Slams; var t = Tree; var u = Uv;
            var p = new Vector3(t.X + u.x * t.R, Mon.HoldY - 0.1f, t.Z + u.z * t.R);
            Out.Emit(Ev.Slam, p, u, Victim, Hp);
        }

        void Die() { SetState(MState.Dead); Hfrom = Hh; BiteT = Mon.BiteStart; Cut = false; Out.Emit(Ev.Die, Hh, Vector3.zero, Victim, 0); }

        void Dead(float dt)
        {
            var t = Tree; var u = Uv; float T0 = PhaseT; Reach = 1; Face = Mathf.Atan2(-u.x, -u.z);
            var x = new Vector3(t.X + u.x * (t.R + Loco.HeadR * 0.9f), Mon.HoldY - 0.06f - Mathf.Min(T0, Mon.CutAt) * 0.05f, t.Z + u.z * (t.R + Loco.HeadR * 0.9f));   // pinned, sagging
            Hh = Vector3.Lerp(Hfrom, x, U.SStep(T0 / 0.3f, 0, 1));
            Steer(new Vector3(Hh.x + u.x * Mon.FaceD, 0, Hh.z + u.z * Mon.FaceD), 3, dt);   // its face to yours
            if (T0 < Mon.CutAt) { BiteT -= dt; if (BiteT <= 0) { BiteT = U.R(Mon.BiteEvery); BiteK = 1; Out.Emit(Ev.Bite, Hh, Vector3.zero, Victim, 0); } }
            else if (!Cut) Cut = true;   // hard cut: black, silent (on the victim's headset)
            if (T0 >= Mon.CutAt + Mon.CutSec) { Out.Emit(Ev.Respawn, Vector3.zero, Vector3.zero, Victim, 0); Reset(); }
        }

        // ---------- the thing behind you, and the strobe ----------
        Vector3 Around(float dist, float spreadDeg, bool behind)
        {
            var f = F; f.y = 0; if (f.sqrMagnitude < 1e-6f) f = Vector3.forward; f.Normalize(); if (behind) f = -f;
            f = Quaternion.Euler(0, U.R(-spreadDeg, spreadDeg), 0) * f;
            return new Vector3(E.x + f.x * dist, 0, E.z + f.z * dist);
        }

        bool TryBehind()
        {
            for (int i = 0; i < 8; i++)
            {
                var p = Around(U.R(Dread.BehindD), 40, true);
                if (W.Crowded(p, null) || SeenAt(p.x, p.z, 1.2f)) continue;
                Pos = p; GInit = false; Tree = null; Peek = 0; Sub = MSub.Behind; SubT = 0; behindLook = 0; behindT = U.R(Dread.BehindEvery);
                Out.Sound(S.Breath, new Vector3(p.x, 1.3f, p.z)); return true;
            }
            return false;
        }

        void BehindTick(float dt)
        {   // edges closer while you don't turn round; turn and see it, and it bolts for cover with the torch dying
            if (InView || Lit)
            {
                behindLook += dt;
                if (behindLook > Dread.BehindStare)
                {
                    var c = NearestCover(10) ?? PickTree(4, 16, false); Tree = c; Sub = c != null ? MSub.Go : MSub.None; SubT = 0; SeenT = 0;
                    if (St == MState.Peek) Caught++;
                    Out.Sound(S.Hiss, Rig.HeadPoint); Out.Emit(Ev.Flee, Rig.HeadPoint, Vector3.zero, Target, 0); return;
                }
            }
            else if (Dist > Dread.BehindStop) Steer(new Vector3(E.x, 0, E.z), Dread.BehindCreep, dt);
            if (SubT > Dread.BehindMax) Sub = MSub.None;
        }

        bool TryStrobe()
        {   // the torch dies; when it comes back on it's standing right there in the beam. Dark again, and it's gone.
            var t = Tgt(); if (!t.HasValue || !t.Value.TorchOn) return false;
            var lp = t.Value.TorchPos; var ld = t.Value.TorchDir; if (Mathf.Abs(ld.y) > 0.5f) return false;
            if (Vector3.Dot(F, ld) < Mathf.Cos(35 * Mathf.Deg2Rad)) return false;   // you're looking where the light points
            ld.y = 0; ld.Normalize();
            for (int i = 0; i < 10; i++)
            {
                float d = U.R(Dread.StrobeD); var dir = Quaternion.Euler(0, U.R(-12, 12), 0) * ld;
                var p = new Vector3(lp.x + dir.x * d, 0, lp.z + dir.z * d);
                if (W.Crowded(p, null) || W.Obstacle(E.x, E.z, p.x, p.z, 0.45f) != null) continue;   // a clear view of all of it
                strobe = new Strobe { t = 0, save = Pos, p = p };
                Out.Emit(Ev.Kill, Vector3.zero, Vector3.zero, Target, 0.4f);
                Sub = MSub.Strobe; SubT = 0; strobeT = U.R(Dread.StrobeEvery); return true;
            }
            return false;
        }

        void StrobeTick(float dt)
        {
            if (!strobe.HasValue) { Sub = MSub.None; return; }
            var s = strobe.Value; s.t += dt;
            if (!s.shown && s.t > 0.2f) { s.shown = true; Pos = s.p; GInit = false; Peek = 0; Tree = null; Yaw = Mathf.Atan2(E.x - s.p.x, E.z - s.p.z); twT = 0; }
            if (!s.stung && s.t > 0.4f) { s.stung = true; Out.Emit(Ev.Stab, Rig.HeadPoint, Vector3.zero, Target, 0); }
            if (!s.off && s.t > 1.3f) { s.off = true; Out.Emit(Ev.Kill, Vector3.zero, Vector3.zero, Target, 0.4f); }
            strobe = s;
            if (s.t > 1.5f) { Pos = s.save; GInit = false; Sub = MSub.None; strobe = null; }
        }

        // ---------- hand-walking and leaps ----------
        Vector3 gf, gr;
        void Axes(float yaw) { gf = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); gr = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); }   // forward, its right
        Vector3 HandHome(GHand h, float ahead) { var o = Pos + gf * ahead + gr * (h.Side * Gait.Spread); o.y = 0; return o; }
        void PlantHand(GHand h, float soft) { h.Swing = false; h.P = h.To; if (soft > 0 && Dist < 22) Out.Sound(h.OnTree ? S.ThumpBark : S.ThumpGround, h.P); }
        void SwingHand(GHand h, Vector3 to, float dur) { h.From = h.P; h.To = to; h.OnTree = W.OnBark(ref h.To); h.Swing = true; h.Tt = 0; h.Dur = dur; }
        void InitGait()
        {
            Axes(Yaw); GVel = Vector3.zero; Gy = Gait.StandY; Vy = 0; Air = false; ContactT = 0; Pitch = Gait.PitchStand;
            foreach (var h in Hands) { h.P = HandHome(h, Gait.Ahead); h.OnTree = W.OnBark(ref h.P); h.To = h.P; h.Swing = false; }
            GInit = true;
        }
        void LeapTo(Vector3 dir, float L, float vy, float landY)
        {
            float g = Gait.Gravity, dy = landY - Gy, T0 = (vy + Mathf.Sqrt(Mathf.Max(0, vy * vy - 2 * g * dy))) / g;
            GVel = dir * (L / T0); Vy = vy; Air = true; LandY = landY; Leaps++;
            Axes(Mathf.Atan2(dir.x, dir.z)); var land = Pos + dir * L;
            foreach (var h in Hands) SwingHand(h, land + gf * Gait.Ahead + gr * (h.Side * Gait.Spread), T0 * 0.92f);
            if (Dist < 22) Out.Sound(S.ThumpGround, Pos);
        }
        bool TryLeap(float ws)
        {
            float vy = Gait.LeapVy, T0 = 2 * vy / Gait.Gravity, s = Mathf.Min(ws, Gait.LeapSpeedMax);
            float L = Mathf.Clamp(s * (T0 + Gait.ContactSec), Gait.LeapMin, Mathf.Min(Gait.LeapMax, GoalD));
            var d = Want / ws;
            var t = W.Obstacle(Pos.x, Pos.z, Pos.x + d.x * L, Pos.z + d.z * L, Mon.BodyR);
            if (t != null) { float u = (t.X - Pos.x) * d.x + (t.Z - Pos.z) * d.z; L = Mathf.Min(L, u - t.R - Mon.BodyR - 0.1f); }   // stops short of a trunk
            if (L < Gait.LeapMin * 0.8f) return false;
            if (W.Crowded(Pos + d * L, null)) return false;
            LeapTo(d, L, vy, Gait.CrawlY); return true;
        }
        void JumpAt(Vector3 p)
        {
            float dy = p.y - 0.35f - Gy, vy = Mathf.Min(Gait.JumpVyMax, Mathf.Sqrt(2 * Gait.Gravity * Mathf.Max(0.3f, dy + 0.25f)));
            var d = new Vector3(p.x - Pos.x, 0, p.z - Pos.z); float L = d.magnitude; d = L < 1e-3f ? Vector3.forward : d / L;
            LeapTo(d, Mathf.Max(0.3f, L - 0.4f), vy, Gait.CrawlY);
        }
        void Posture(out float y, out float p)
        {
            float m = Mathf.Clamp01(U.Hyp(GVel.x, GVel.z) / 1.5f);
            if (St == MState.Grab || St == MState.Dead) { y = Gait.RearY; p = Gait.PitchRear; return; }
            if (Peek > 0.02f && m < 0.6f) { y = Gait.StandY + Gait.PeekRise * Peek; p = Gait.PitchStand - 0.1f * Peek; return; }
            y = Mathf.Lerp(Gait.StandY, Gait.CrawlY, m); p = Mathf.Lerp(Gait.PitchStand, Gait.PitchCrawl, m);
        }
        void GaitStep(float dt)
        {
            if (!GInit) InitGait();
            float ws = Want.magnitude;
            if (Air)
            {
                Vy -= Gait.Gravity * dt; Gy += Vy * dt; Pos += GVel * dt; W.PushOut(ref Pos, Mon.BodyR);
                Pitch = U.Approach(Pitch, Gait.PitchAir, dt, 2);
                if (Vy < 0 && Gy <= LandY)
                {
                    Gy = LandY; Vy = 0; Air = false; ContactT = Gait.ContactSec; GVel *= 0.35f;
                    foreach (var h in Hands) if (h.Swing) PlantHand(h, 0);
                    if (Dist < 22) Out.Sound(S.ThumpGround, Pos);
                }
            }
            else
            {
                if (!(!Direct && ContactT <= 0 && ws > Gait.WalkMax + 0.2f && GoalD >= Gait.LeapMin && TryLeap(ws)))
                {
                    float cap = Direct ? ws : Mathf.Min(ws, Gait.WalkFast); var d = Want; if (ws > cap) d *= cap / ws;
                    float a = (Direct ? 3 : 1) * Gait.Accel * dt; var dv = d - GVel; float l = dv.magnitude; if (l > a) dv *= a / l; GVel += dv;
                    Pos += GVel * dt; W.PushOut(ref Pos, Mon.BodyR);
                    Posture(out float y, out float p); Gy = U.Approach(Gy, y, dt, 1.6f); Pitch = U.Approach(Pitch, p, dt, 2.2f);
                }
                ContactT -= dt;
            }
            Speed = U.Hyp(GVel.x, GVel.z); Mv = Speed > 1e-3f ? new Vector3(GVel.x / Speed, 0, GVel.z / Speed) : Vector3.zero;
            StepHands(dt);
        }
        void StepHands(float dt)
        {
            Axes(Yaw); float sp = Speed, dur = Mathf.Clamp(0.34f - sp * 0.06f, Gait.StepSec.x, Gait.StepSec.y);
            foreach (var h in Hands)
            {
                if (h.Swing)
                {
                    h.Tt += dt; float k = Mathf.Min(1, h.Tt / h.Dur); h.P = Vector3.Lerp(h.From, h.To, U.SStep(k, 0, 1));
                    h.P.y += Mathf.Sin(Mathf.PI * k) * (Gait.Lift + 0.08f * Vector3.Distance(h.From, h.To));
                    if (k >= 1 && !Air) PlantHand(h, Mathf.Clamp(sp / 3, 0.15f, 0.6f));
                    continue;
                }
                if (Air) continue;
                var other = Hands[h.Side > 0 ? 1 : 0]; var home = HandHome(h, Gait.Ahead); float off = U.Hyp(h.P.x - home.x, h.P.z - home.z);
                bool behind = (h.P.x - Pos.x) * gf.x + (h.P.z - Pos.z) * gf.z < -0.15f;
                if ((off > Gait.Reach || behind) && (!other.Swing || off > Gait.Reach * 2.2f)) SwingHand(h, home + GVel * (dur * 1.6f), dur);
            }
        }

        // ---------- per frame ----------
        public void Tick(float dt, List<PView> ps, bool night)
        {
            players = ps; Night = night;
            T += dt; PhaseT += dt; SubT += dt; SndT -= dt; if (St != MState.Grab) Face = null; Want = Vector3.zero; GoalD = 0; Direct = false;
            behindT -= dt; strobeT -= dt; BiteK = Mathf.Max(0, BiteK - dt * 4);
            if (!night && St != MState.Wait) Reset();
            PickTarget(dt);
            Sense(dt);
            if ((St == MState.Lurk || St == MState.Peek) && Visible && Dist < Mon.LungeD) StartHunt();   // you came too close: it goes for you
            switch (St)
            {
                case MState.Wait: Visible = false; GInit = false; if (PhaseT > Mon.StartDelay && night && ps.Count > 0) { PlaceFar(); SetState(MState.Lurk); } break;
                case MState.Lurk: Lurk(dt); break;
                case MState.Peek: PeekPhase(dt); break;
                case MState.Hunt: Hunt(dt); break;
                case MState.Grab: Grab(dt); break;
                case MState.Dead: Dead(dt); Direct = true; break;
            }
            if (Visible)
            {
                GaitStep(dt); Dist = U.Hyp(Pos.x - E.x, Pos.z - E.z); GrabCheck();
                Twitch(dt);
                if (St != MState.Wait && strobeT <= 0 && (St == MState.Lurk || St == MState.Peek) && !InView && Dist > 8 && (Sub == MSub.Go || Sub == MSub.Hidden || Sub == MSub.Hidden2 || Sub == MSub.None))
                    if (!TryStrobe()) strobeT = 1;
            }
            if ((St == MState.Lurk || St == MState.Peek) && SndT <= 0) { SndT = U.R(5, 11); Out.Sound(Dist < 9 ? S.Breath : S.Creak, Rig.HeadPoint); }   // twigs, breathing
        }

        void GrabCheck()
        {   // anyone close enough to touch: it has them
            if (!(St == MState.Lurk || St == MState.Peek || St == MState.Hunt) || !Visible) return;
            foreach (var p in players)
                if (U.FlatDist(p.Eye, Pos) < Mon.GrabR && Mathf.Abs(p.Eye.y - (Gy + 0.35f)) < Mon.GrabDY) { StartGrab(p.Id, p.Eye); return; }
        }

        void Twitch(float dt)
        {   // its head jerks to a new angle and holds it
            twT -= dt; twHold -= dt;
            if (twT <= 0)
            {
                twT = U.R(St == MState.Hunt ? Dread.TwitchHunt : Dread.TwitchEvery); twHold = U.R(0.08f, 0.35f);
                tw = new Vector3(U.R(-0.2f, 0.25f), U.R(-0.45f, 0.45f), U.R(-0.6f, 0.6f));
                if (Dist < 12 && Random.value < 0.35f) Out.Sound(S.Click2, Rig.HeadPoint);
            }
        }

        /// Facing, lean and arm targets for this frame (the root must already be placed for shoulder positions).
        public void Facing(float dt, out float yaw, out float pitch, out float roll, out float tilt, out int grip)
        {
            float want = Face ?? Mathf.Atan2(E.x - Pos.x, E.z - Pos.z);
            if (Face == null && (Air || Speed > 0.9f) && Mv.sqrMagnitude > 0.5f) want = Mathf.Atan2(Mv.x, Mv.z);
            Yaw = U.AngTo(Yaw, want, dt, Air ? 4 : St == MState.Peek ? 9 : 6); yaw = Yaw;
            pitch = Pitch + (St == MState.Dead ? 0.25f + 0.55f * BiteK : 0);
            Vector3 R = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw)); roll = 0; tilt = 0; grip = 0;
            if (Tree != null && Peek > 0)
            {
                var d = TreeDir(Tree); float sx = -d.z * Side, sz = d.x * Side; int s = (sx * R.x + sz * R.z) >= 0 ? 1 : -1;
                roll = -Mon.Lean * Peek * s; tilt = -Mon.HeadTilt * Peek * s; grip = s;
            }
            if (St == MState.Dead && PhaseT > 0.8f) tilt = 0.5f;
        }

        public MonsterSnap Snapshot(float dt)
        {
            var s = new MonsterSnap { State = St, Sub = Sub, Visible = Visible, Cut = Cut, Night = Night, Hp = Hp, PhaseT = PhaseT, Peek = Peek, Victim = Victim, Target = Target, H = Hh };
            Facing(dt, out s.Yaw, out s.Pitch, out s.Roll, out s.Tilt, out int grip);
            s.Root = new Vector3(Pos.x, Gy + Mathf.Sin(T * 1.4f) * 0.012f, Pos.z);
            if (BiteK > 0) s.Root += new Vector3(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw)) * (0.12f * BiteK);
            s.Look = E; s.Twitch = twHold > 0 ? tw : Vector3.zero;
            if (!Rig.Built) return s;
            Rig.transform.SetPositionAndRotation(s.Root, Quaternion.Euler(s.Pitch * Mathf.Rad2Deg, s.Yaw * Mathf.Rad2Deg, s.Roll * Mathf.Rad2Deg));
            Axes(Yaw); Vector3 R = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));
            for (int side = -1; side <= 1; side += 2)
            {
                var h = Hands[side > 0 ? 0 : 1]; var lat = R * side;
                var S0 = Rig.ShoulderOf(side);
                var ta = (S0 - h.P).normalized * (Gait.HandLen * 0.85f) + h.P;   // wrist above the planted palm
                var pole = lat * 0.6f - gf * 0.8f;
                if (St == MState.Grab || St == MState.Dead) { var tp = Hh + lat * 0.15f; tp.y -= 0.22f; ta = Vector3.Lerp(ta, tp, Reach); if (Reach > 0.5f) pole = Vector3.down + lat * 0.6f; }
                else if (Reach > 0) { var tp = E + lat * 0.22f; tp.y -= 0.12f; ta = Vector3.Lerp(ta, tp, Reach * 0.85f); }
                else if (grip != 0 && Tree != null && side == grip)
                {   // fingers curled round the bark
                    var d = TreeDir(Tree); float sx = -d.z * Side, sz = d.x * Side;
                    var tp = new Vector3(Tree.X + sx * Tree.R * 0.92f - d.x * Tree.R * 0.25f, Gy + 0.2f, Tree.Z + sz * Tree.R * 0.92f - d.z * Tree.R * 0.25f);
                    ta = Vector3.Lerp(ta, tp, Mathf.Clamp01(Peek * 1.5f));
                }
                if (side > 0) { s.ArmR = ta; s.PoleR = pole; } else { s.ArmL = ta; s.PoleL = pole; }
            }
            return s;
        }
    }
}
