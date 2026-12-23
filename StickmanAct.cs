using System;
using System.Collections.Generic;
using System.Drawing;

namespace StickmanSaver
{
    // =====================================================================
    //  Stickman 2.0 — actor model, pose channels, animation "acting"
    //  A layered 2D cartoon actor (not a joint-rotation skeleton): every
    //  frame we compose a pose from animation beats (anticipation, squash
    //  & stretch, follow-through, overlapping action) and the renderer
    //  draws it as hand-inked 2D cel layers.
    // =====================================================================

    enum Expr
    {
        Relaxed, Peek, Smug, Innocent, Guilty, Surprised, Proud, Panic, Disdain, Sleepy,
        Laugh, Bored, Dazed, Angry, Yawn
    }

    enum MouthKind { Smile, Smirk, Flat, Wavy, O, Whistle, Grin, Yawn, Pout, Grit, SmallOpen }

    enum Mode
    {
        Stand, WalkTo, SneakTo, RunTo, Offstage, Peek, Sit, Down,
        Push, Slip, Startle, Idea, GetUp, Laugh, Panic, Emerge, DropIn
    }

    enum IdleKind
    {
        None, LookAround, Stretch, Yawn, HandsBehind, PlayHands, Daydream,
        ScratchHead, Balance, Bored, SitDown, Giggle, Walk
    }

    enum FxKind { Dust, Spark, Note, Star, Impact, Sweat, Zzz }

    // ---------------------------------------------------------------------

    class Pose
    {
        public float Rot;               // whole-body rotation (deg) about hip pivot
        public float JumpY;             // px, up positive
        public float SquashX = 1f, SquashY = 1f;
        public float Crouch;            // 0..1 (drops the hips, bends knees)
        public float Bob;               // body bob in h units, +up
        public float Lean;              // torso lean (deg) forward
        public float HeadDX, HeadDY;    // h units offset
        public float HeadRot;           // deg
        public float ArmLX = -0.17f, ArmLY = 0.19f, ArmRX = 0.17f, ArmRY = 0.19f;
        public float FootLX = -0.075f, FootLY = 0f, FootRX = 0.075f, FootRY = 0f;
        public float Tiptoe;
        public float RunAmt;
        public float WalkPhase;
        public float GazeX, GazeY;
        public float Blink;
        public float Dizzy;
        public float Sweat;
        public float Sparkle;
        public float Whistle;
        public float HeadLook;
        public float Sway;
        public float ArmsBehind;
        public float HairSway;
        public Expr Expr;
    }

    class FxParticle
    {
        public FxKind Kind;
        public float X, Y, VX, VY, Life, MaxLife, Size, Rot, VRot, Seed, Gravity;
    }

    class InkMark
    {
        public float X, Y, Size, Rot, Life, MaxLife, Seed;
        public int Kind;             // 0 spiral, 1 star, 2 zigzag, 3 crown, 4 arrow, 5 dash smile
        public float AreaPx;         // rough opaque footprint for the coverage budget
    }

    // A torn-paper hole in the wallpaper that a prankster crawls out of.
    class Tear
    {
        public float X, Y, W, H, Seed, Age;
    }

    // ---------------------------------------------------------------------

    class Actor
    {
        public int Id;
        public int Row;
        public float X, Y;              // feet / stage point (world px)
        public float Hc;                // character height (px)
        public float Facing = 1f;
        public float Seed, Seed2;

        public Expr Expr = Expr.Relaxed;
        public Mode Mode = Mode.Stand;
        public float ModeT;
        public float TargetX;
        public float MoveSpeed;
        public bool Busy;
        public bool Gone;
        public bool Arrived;
        public bool Innocent;
        public int Completed;

        public float PeekAmt, PeekTarget;
        public bool PeekLeft;

        // entrance choreography (0 = tear wallpaper & crawl out, 1 = stroll in,
        // 2 = drop in from top, 3 = sneaky crawl in)
        public int EnterKind;
        public int EnterState;          // 0 waiting, 1 active, 2 done
        public float EnterAt, EnterT, EnterDur;
        public float EnterHomeX, EnterHomeY;
        public float EnterSide;         // -1 from left edge, +1 from right edge
        public bool EnterLanded;

        public float GazeX, GazeY, GazeCX, GazeCY;
        public float WalkPhase;
        public float DizzyT, SparkleT, SweatT;

        public float BlinkWait = 2.4f, BlinkT = -1f, BlinkDur = 0.13f, BlinkAmt;

        public float IdleTimer = 2f, IdleT, IdleDur;
        public IdleKind Idle = IdleKind.None;

        public float DustT, NextNote;

        public Pose P = new Pose();

        public const float PushDur = 0.66f;
        public const float SlipDur = 1.20f;
        public const float StartleDur = 0.86f;
        public const float IdeaDur = 0.96f;
        public const float GetUpDur = 1.08f;

        public bool IsBusy
        {
            get { return Busy || Gone || Mode == Mode.Offstage; }
        }

        // ---------------- commands used by the story director ----------

        public void ForceStand()
        {
            Mode = Mode.Stand;
            ModeT = 0f;
            Idle = IdleKind.None;
            IdleT = 0f;
            IdleTimer = 1.8f;
            Innocent = false;
            DizzyT = 0f;
            SparkleT = 0f;
            SweatT = 0f;
            Arrived = false;
            PeekAmt = 0f;
            WalkPhase = 0f;
            if (Gone) Gone = false;
        }

        public void GoWalk(Scene sc, float x, Expr e)
        {
            Mode = Mode.WalkTo;
            TargetX = x;
            MoveSpeed = 94f * (Hc / 190f) * sc.WalkSpeedMul;
            Facing = (x >= X) ? 1f : -1f;
            Expr = e;
            ModeT = 0f;
            Idle = IdleKind.None;
            IdleT = 0f;
            Arrived = false;
            DizzyT = 0f;
        }

        public void GoSneak(Scene sc, float x, Expr e)
        {
            Mode = Mode.SneakTo;
            TargetX = x;
            MoveSpeed = 58f * (Hc / 190f) * sc.WalkSpeedMul;
            Facing = (x >= X) ? 1f : -1f;
            Expr = e;
            ModeT = 0f;
            Idle = IdleKind.None;
            IdleT = 0f;
            Arrived = false;
        }

        public void GoRun(Scene sc, float x, Expr e)
        {
            Mode = Mode.RunTo;
            TargetX = x;
            MoveSpeed = 400f * (Hc / 190f) * sc.WalkSpeedMul;
            Facing = (x >= X) ? 1f : -1f;
            Expr = e;
            ModeT = 0f;
            Idle = IdleKind.None;
            IdleT = 0f;
            Arrived = false;
        }

        public void RunOff(Scene sc, bool rightEdge, Expr e)
        {
            float target = rightEdge ? sc.W + 0.62f * Hc : -0.62f * Hc;
            GoRun(sc, target, e);
        }

        public void PeekAt(Scene sc, bool left, float target, Expr e)
        {
            Gone = false;
            Mode = Mode.Peek;
            PeekLeft = left;
            PeekTarget = target;
            if (PeekAmt <= 0.01f && target > 0.5f && X > sc.W * 0.5f && !left) PeekAmt = 0f;
            Facing = left ? 1f : -1f;
            Expr = e;
            ModeT = 0f;
            Idle = IdleKind.None;
            IdleT = 0f;
            SparkleT = 0f;
        }

        public void Sit(Scene sc, Expr e, float dur)
        {
            Mode = Mode.Sit;
            ModeT = 0f;
            Expr = e;
            Idle = IdleKind.None;
            IdleT = 0f;
            IdleDur = dur;
            GazeX = 0f;
            GazeY = 0f;
        }

        public void PlayOnce(Mode m, Expr e)
        {
            Mode = m;
            ModeT = 0f;
            Expr = e;
            Idle = IdleKind.None;
            IdleT = 0f;
            DizzyT = 0f;
            SweatT = 0f;
            Arrived = false;
        }

        public void GetUp(Expr e)
        {
            Mode = Mode.GetUp;
            ModeT = 0f;
            Expr = e;
            Idle = IdleKind.None;
            IdleT = 0f;
            DizzyT = 0f;
        }

        // ---------------- simulation ----------------

        public void Update(Scene sc, float dt)
        {
            if (Gone || Mode == Mode.Offstage)
            {
                Gone = true;
                return;
            }
            ModeT += dt;

            // blinking: independent per actor, sleepy = slow, alert = rare
            if (BlinkT >= 0f)
            {
                BlinkT += dt;
                float u = BlinkT / BlinkDur;
                if (u >= 1f)
                {
                    BlinkT = -1f;
                    BlinkAmt = 0f;
                    BlinkWait = sc.Rand(2.0f, 5.4f);
                }
                else
                {
                    BlinkAmt = (float)Math.Sin(Math.PI * u);
                }
            }
            else
            {
                BlinkWait -= dt;
                if (BlinkWait <= 0f)
                {
                    BlinkT = 0f;
                    BlinkDur = (Expr == Expr.Sleepy ? 0.30f : (Expr == Expr.Surprised || Expr == Expr.Panic ? 0.11f : 0.13f));
                }
            }

            if (DizzyT > 0f) DizzyT -= dt;
            if (SparkleT > 0f) SparkleT -= dt;
            if (SweatT > 0f) SweatT -= dt;

            switch (Mode)
            {
                case Mode.WalkTo:
                    StepMove(sc, dt, 0.52f, false);
                    break;
                case Mode.SneakTo:
                    StepMove(sc, dt, 0.55f, false);
                    break;
                case Mode.RunTo:
                    StepMove(sc, dt, 0.83f, true);
                    break;
                case Mode.Peek:
                    PeekAmt += (PeekTarget - PeekAmt) * Math.Min(1f, dt * 7.5f);
                    if (PeekLeft)
                    {
                        Facing = 1f;
                        X = -0.44f * Hc + PeekAmt * 0.52f * Hc;
                    }
                    else
                    {
                        Facing = -1f;
                        X = sc.W + 0.44f * Hc - PeekAmt * 0.52f * Hc;
                    }
                    break;
                case Mode.Push:
                    // the lunge actually travels forward (anticipation → thrust → recover)
                    {
                        float uu = ModeT / PushDur;
                        if (uu >= 0.30f && uu <= 0.62f) X += Facing * (0.16f * Hc / (0.32f * PushDur)) * dt;
                    }
                    if (ModeT >= PushDur)
                    {
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.8f;
                    }
                    break;
                case Mode.Startle:
                    if (ModeT >= StartleDur)
                    {
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.4f;
                    }
                    break;
                case Mode.Idea:
                    if (ModeT >= IdeaDur)
                    {
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.4f;
                    }
                    break;
                case Mode.Slip:
                    if (ModeT >= SlipDur)
                    {
                        Mode = Mode.Down;
                        ModeT = 0f;
                        Completed++;
                        DizzyT = 4.2f;
                    }
                    break;
                case Mode.GetUp:
                    if (ModeT >= GetUpDur)
                    {
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.6f;
                    }
                    break;
                case Mode.Emerge:
                {
                    EnterT += dt;
                    float eu = EnterT / Math.Max(0.01f, EnterDur);
                    Expr = eu < 0.28f ? Expr.Peek : (eu < 0.56f ? Expr.Smug : (eu < 0.86f ? Expr.Proud : Expr.Relaxed));
                    if (EnterT >= EnterDur)
                    {
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.6f;
                    }
                    break;
                }
                case Mode.DropIn:
                {
                    EnterT += dt;
                    float u = EnterT / Math.Max(0.01f, EnterDur);
                    float fallU = Math.Min(1f, u / 0.68f);
                    float fall = fallU;   // mostly steady fall so the drop is actually visible
                    Y = EnterHomeY - (1f - fall) * (EnterHomeY + 0.90f * Hc);
                    Expr = u < 0.80f ? Expr.Surprised : Expr.Relaxed;
                    if (u >= 0.68f && !EnterLanded)
                    {
                        EnterLanded = true;
                        Y = EnterHomeY;
                        for (int i = 0; i < 5; i++)
                            sc.Fx(FxKind.Dust, X + (i - 2) * 0.085f * Hc, Y - 0.01f * Hc, (i - 2) * 0.55f, 26f, 0.45f, 0.085f * Hc, Seed + i);
                        sc.Fx(FxKind.Star, X + 0.16f * Hc, Y - 0.60f * Hc, 18f, -44f, 0.55f, 0.11f * Hc, Seed + 5f);
                    }
                    if (u >= 1f)
                    {
                        Y = EnterHomeY;
                        Mode = Mode.Stand;
                        ModeT = 0f;
                        Completed++;
                        IdleTimer = 1.5f;
                    }
                    break;
                }
                case Mode.Panic:
                    X += Facing * 520f * (Hc / 190f) * dt;
                    WalkPhase += dt * 21f;
                    break;
            }

            if (!Busy)
            {
                if (Mode == Mode.Stand || Mode == Mode.Sit || Mode == Mode.Laugh)
                    IdleUpdate(sc, dt);
            }

            // gaze follows its target with a soft lag (eyes lead, head follows)
            float gk = Math.Min(1f, dt * 8f);
            GazeCX += (GazeX - GazeCX) * gk;
            GazeCY += (GazeY - GazeCY) * gk;

            BuildPose(sc, dt);

            // ---- scene effects emitted from the body ----
            if (Mode == Mode.RunTo || (Mode == Mode.Panic))
            {
                DustT -= dt;
                if (DustT <= 0f)
                {
                    DustT = 0.085f;
                    sc.Fx(FxKind.Dust, X - Facing * 0.10f * Hc, Y - 0.015f * Hc, -Facing, 24f, 0.34f, 0.075f * Hc, Seed);
                }
            }
            if (Mode == Mode.Slip && ModeT >= SlipDur * 0.56f && DustT <= 0f)
            {
                DustT = 9f;
                for (int i = 0; i < 5; i++)
                    sc.Fx(FxKind.Dust, X + (i - 2) * 0.07f * Hc, Y - 0.01f * Hc, (i - 2) * 0.5f, 26f, 0.42f, 0.08f * Hc, Seed + i);
            }
            if (Mode == Mode.Startle && ModeT >= StartleDur * 0.63f && DustT <= 0f)
            {
                DustT = 9f;
                sc.Fx(FxKind.Dust, X, Y - 0.01f * Hc, 0f, 20f, 0.3f, 0.075f * Hc, Seed + 3f);
            }
            if (P.Whistle > 0.5f)
            {
                NextNote -= dt;
                if (NextNote <= 0f)
                {
                    NextNote = 0.62f;
                    sc.Fx(FxKind.Note, X + Facing * 0.19f * Hc, Y - 0.66f * Hc - P.JumpY, Facing * 12f, -30f, 1.35f, 0.14f * Hc, Seed + sc.Time);
                }
            }
        }

        private void StepMove(Scene sc, float dt, float cycleFactor, bool run)
        {
            if (MoveSpeed <= 0f) MoveSpeed = 90f * (Hc / 190f);
            float step = MoveSpeed * dt;
            float d = TargetX - X;
            if (Math.Abs(d) <= step + 0.01f)
            {
                X = TargetX;
                WalkPhase += step / (Hc * cycleFactor) * 6.2831853f;
                if (run && (TargetX < -0.30f * Hc || TargetX > sc.W + 0.30f * Hc))
                {
                    Gone = true;
                    Mode = Mode.Offstage;
                    Completed++;
                }
                else
                {
                    Mode = Mode.Stand;
                    ModeT = 0f;
                    Completed++;
                    Arrived = true;
                    IdleTimer = sc.Rand(2.4f, 6.5f);
                }
            }
            else
            {
                X += (d > 0f ? step : -step);
                WalkPhase += step / (Hc * cycleFactor) * 6.2831853f;
                if (WalkPhase > 1000f) WalkPhase -= 6.2831853f * 100f;
            }
        }

        // ---------------- idle "life" brain (only when no story owns us) ----------------

        private void IdleUpdate(Scene sc, float dt)
        {
            if (Mode == Mode.Sit)
            {
                IdleT += dt;
                if (IdleT > IdleDur * 0.42f && IdleT < IdleDur * 0.64f) Expr = Expr.Yawn;
                else Expr = Expr.Sleepy;
                if (IdleT >= IdleDur)
                {
                    GetUp(Expr.Relaxed);
                    ModeT = 0f;
                }
                return;
            }
            if (Mode == Mode.Laugh)
            {
                IdleT += dt;
                if (IdleT >= IdleDur)
                {
                    Mode = Mode.Stand;
                    ModeT = 0f;
                    Expr = Expr.Relaxed;
                    Idle = IdleKind.None;
                    IdleT = 0f;
                    IdleTimer = sc.Rand(2.6f, 6.0f);
                    GazeX = 0f;
                    GazeY = 0f;
                }
                return;
            }

            // Mode.Stand idle watching
            if (Idle != IdleKind.None)
            {
                IdleT += dt;
                if (IdleT >= IdleDur)
                {
                    Idle = IdleKind.None;
                    IdleT = 0f;
                    IdleTimer = sc.Rand(2.6f, 7.0f);
                    GazeX = 0f;
                    GazeY = 0f;
                    Expr = Expr.Relaxed;
                }
                return;
            }
            IdleTimer -= dt;
            if (IdleTimer > 0f) return;
            StartIdleAct(sc);
        }

        private void StartIdleAct(Scene sc)
        {
            IdleT = 0f;
            double r = sc.Rand(0f, 1f);
            GazeX = 0f;
            GazeY = 0f;
            if (r < 0.12) { Idle = IdleKind.Daydream; IdleDur = 2.9f; Expr = Expr.Relaxed; }
            else if (r < 0.24) { Idle = IdleKind.LookAround; IdleDur = 2.3f; Expr = Expr.Relaxed; }
            else if (r < 0.34) { Idle = IdleKind.Bored; IdleDur = 2.4f; Expr = Expr.Bored; }
            else if (r < 0.44) { Idle = IdleKind.PlayHands; IdleDur = 2.5f; Expr = Expr.Relaxed; }
            else if (r < 0.53) { Idle = IdleKind.HandsBehind; IdleDur = 2.5f; Expr = Expr.Relaxed; GazeY = -0.5f; }
            else if (r < 0.61) { Idle = IdleKind.Stretch; IdleDur = 1.8f; Expr = Expr.Relaxed; }
            else if (r < 0.69) { Idle = IdleKind.Yawn; IdleDur = 1.7f; Expr = Expr.Yawn; }
            else if (r < 0.76) { Idle = IdleKind.ScratchHead; IdleDur = 1.7f; Expr = Expr.Peek; }
            else if (r < 0.82) { Idle = IdleKind.Balance; IdleDur = 2.0f; Expr = Expr.Smug; }
            else if (r < 0.88) { Mode = Mode.Laugh; ModeT = 0f; IdleT = 0f; IdleDur = 1.25f; Expr = Expr.Laugh; }
            else if (r < 0.93) { Sit(sc, Expr.Bored, sc.Rand(5.0f, 9.0f)); IdleT = 0f; }
            else
            {
                float dir = X < sc.W * 0.5f ? 1f : -1f;
                if (sc.Rand(0f, 1f) < 0.5f) dir = -dir;
                float nx = X + dir * sc.Rand(90f, Math.Min(sc.W * 0.16f, 230f));
                nx = Math.Max(sc.W * 0.10f, Math.Min(sc.W * 0.90f, nx));
                if (sc.IsCrowded(nx, Y, 0.72f * Hc, this))
                {
                    nx = X - dir * sc.Rand(90f, Math.Min(sc.W * 0.16f, 230f));
                    nx = Math.Max(sc.W * 0.10f, Math.Min(sc.W * 0.90f, nx));
                }
                if (sc.IsCrowded(nx, Y, 0.72f * Hc, this))
                {
                    // no room: just look around instead of wandering into someone
                    Idle = IdleKind.LookAround; IdleDur = 2.0f; Expr = Expr.Relaxed;
                    return;
                }
                IdleTimer = sc.Rand(3.5f, 7f);
                GoWalk(sc, nx, Expr.Relaxed);
            }
        }

        // ---------------- pose composition (the "acting") ----------------

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        private static float EaseOut(float t) { t = Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        private static float EaseIn(float t) { t = Clamp01(t); return t * t * t; }
        private static float Sin(float v) { return (float)Math.Sin(v); }
        private static float Cos(float v) { return (float)Math.Cos(v); }

        private void ResetPose()
        {
            Pose p = P;
            p.Rot = 0f; p.JumpY = 0f; p.SquashX = 1f; p.SquashY = 1f;
            p.Crouch = 0f; p.Bob = 0f; p.Lean = 0f;
            p.HeadDX = 0f; p.HeadDY = 0f; p.HeadRot = 0f;
            p.ArmLX = -0.17f; p.ArmLY = 0.19f; p.ArmRX = 0.17f; p.ArmRY = 0.19f;
            p.FootLX = -0.075f; p.FootLY = 0f; p.FootRX = 0.075f; p.FootRY = 0f;
            p.Tiptoe = 0f; p.RunAmt = 0f; p.WalkPhase = WalkPhase;
            p.GazeX = GazeCX; p.GazeY = GazeCY;
            p.Blink = BlinkAmt;
            p.Dizzy = (DizzyT > 0f) ? 1f : 0f;
            p.Sweat = 0f; p.Sparkle = 0f; p.Whistle = 0f;
            p.HeadLook = 0f; p.Sway = 0f; p.ArmsBehind = 0f; p.HairSway = 0f;
            p.Expr = Expr;
        }

        private void DownPose()
        {
            Pose p = P;
            p.Rot = -33f;
            p.Crouch = 0.56f;
            p.Lean = -10f;
            p.HeadRot = -7f;
            p.JumpY = 0f;
            p.SquashX = 1f; p.SquashY = 1f;
            p.FootLX = 0.10f; p.FootRX = 0.25f;
            p.FootLY = 0.05f; p.FootRY = 0.14f;
            p.ArmLX = -0.24f; p.ArmLY = 0.15f;
            p.ArmRX = 0.20f; p.ArmRY = 0.11f;
            p.Tiptoe = 0f; p.RunAmt = 0f;
        }

        public void BuildPose(Scene sc, float dt)
        {
            ResetPose();
            Pose p = P;
            float t = sc.Time + Seed * 9.1f;
            float u, e;
            switch (Mode)
            {
                case Mode.Stand:
                    // breathing, weight shift, tiny life in the shoulders
                    p.Sway = Sin(t * 0.85f) * 0.013f;
                    p.Lean = Sin(t * 0.62f) * 1.6f;
                    p.Bob = Sin(t * 1.55f) * 0.006f;
                    p.HeadRot = Sin(t * 1.15f + 0.6f) * 2.2f;
                    p.HeadDY = Sin(t * 1.55f) * 0.004f;
                    p.ArmLY += Sin(t * 1.55f + 0.4f) * 0.011f;
                    p.ArmRY += Sin(t * 1.55f + 1.1f) * 0.011f;
                    p.HairSway = Sin(t * 1.35f) * 0.35f;
                    break;

                case Mode.WalkTo:
                {
                    float ph = WalkPhase;
                    p.WalkPhase = ph;
                    p.Lean = 6.5f + Sin(ph) * 1.6f;
                    p.Crouch = 0.06f;
                    p.Bob = 0.012f * Cos(2f * ph);
                    float sw = 0.088f;
                    p.FootLX = -0.065f + sw * Sin(ph);
                    p.FootRX = 0.065f + sw * Sin(ph + 3.14159265f);
                    p.FootLY = Math.Max(0f, Cos(ph)) * 0.072f;
                    p.FootRY = Math.Max(0f, Cos(ph + 3.14159265f)) * 0.072f;
                    p.ArmLX = -0.165f - 0.075f * Sin(ph);
                    p.ArmRX = 0.165f + 0.075f * Sin(ph);
                    p.ArmLY = 0.19f - 0.012f * Math.Max(0f, Sin(ph));
                    p.ArmRY = 0.19f - 0.012f * Math.Max(0f, -Sin(ph));
                    p.HeadRot = Sin(2f * ph) * 2.4f;
                    p.HeadDY = Math.Abs(Sin(ph)) * 0.006f;
                    p.HairSway = Sin(2f * ph + 1.1f) * 0.5f;
                    break;
                }
                case Mode.SneakTo:
                {
                    float ph = WalkPhase;
                    p.WalkPhase = ph;
                    p.Crouch = 0.34f;
                    p.Lean = 15f;
                    p.Tiptoe = 1f;
                    p.Bob = 0.024f + 0.020f * Cos(2f * ph);
                    float sw = 0.118f;
                    p.FootLX = -0.055f + sw * Sin(ph);
                    p.FootRX = 0.055f + sw * Sin(ph + 3.14159265f);
                    p.FootLY = Math.Max(0f, Cos(ph)) * 0.105f;
                    p.FootRY = Math.Max(0f, Cos(ph + 3.14159265f)) * 0.105f;
                    // sneaky "paws" held up in front of the chest
                    float wig = Sin(ph * 2f) * 0.025f;
                    p.ArmLX = -0.08f + wig;
                    p.ArmLY = -0.03f + 0.02f * Sin(ph);
                    p.ArmRX = 0.19f - wig;
                    p.ArmRY = -0.05f - 0.02f * Sin(ph);
                    p.HeadRot = Sin(t * 1.7f) * 9f;
                    p.HeadLook = Sin(t * 1.7f) * 0.9f;
                    p.HeadDY = 0.008f;
                    p.HairSway = Sin(t * 2.2f + 0.7f) * 0.55f;
                    break;
                }
                case Mode.RunTo:
                {
                    float ph = WalkPhase;
                    p.WalkPhase = ph;
                    p.Lean = 27f;
                    p.Crouch = 0.09f;
                    p.RunAmt = 1f;
                    p.Bob = 0.026f * Cos(2f * ph) + 0.012f;
                    float sw = 0.155f;
                    p.FootLX = -0.06f + sw * Sin(ph);
                    p.FootRX = 0.06f + sw * Sin(ph + 3.14159265f);
                    p.FootLY = Math.Max(0f, Cos(ph)) * 0.135f;
                    p.FootRY = Math.Max(0f, Cos(ph + 3.14159265f)) * 0.135f;
                    p.ArmLX = -0.155f - 0.09f * Sin(ph);
                    p.ArmRX = 0.155f + 0.09f * Sin(ph);
                    p.ArmLY = 0.02f + 0.05f * Cos(ph);
                    p.ArmRY = 0.02f - 0.05f * Cos(ph);
                    p.HeadRot = Sin(2f * ph) * 3f - 4f;
                    p.SquashY = 1.035f;
                    p.SquashX = 0.975f;
                    p.HairSway = Sin(2f * ph + 0.4f) * 0.85f - 0.5f;
                    break;
                }
                case Mode.Peek:
                {
                    p.Crouch = 0.16f;
                    p.Lean = 11f;
                    p.Tiptoe = 0.4f;
                    p.Bob = 0.008f;
                    p.ArmLX = 0.25f;
                    p.ArmLY = 0.04f;
                    p.ArmRX = 0.17f;
                    p.ArmRY = 0.13f;
                    p.HeadLook = Sin(t * 1.35f + Seed) * 0.85f;
                    p.HeadRot = p.HeadLook * 7f + 2f;
                    p.Sway = Sin(t * 1.1f) * 0.008f;
                    break;
                }
                case Mode.Sit:
                {
                    p.Crouch = 1f;
                    p.Lean = 2.5f + Sin(t * 1.1f) * 1.4f;
                    p.HeadRot = Sin(t * 0.9f) * 3.5f;
                    p.HeadDY = Sin(t * 1.4f) * 0.005f;
                    p.Bob = 0f;
                    p.FootLX = 0.10f; p.FootRX = 0.24f;
                    p.FootLY = 0.015f + Math.Max(0f, Sin(t * 2.0f)) * 0.016f;
                    p.FootRY = 0.02f + Math.Max(0f, Sin(t * 2.0f + 2.1f)) * 0.016f;
                    p.ArmLX = -0.135f; p.ArmLY = 0.11f;
                    p.ArmRX = 0.145f; p.ArmRY = 0.10f;
                    p.HairSway = Sin(t * 1.15f) * 0.3f;
                    break;
                }
                case Mode.Down:
                {
                    DownPose();
                    p.HeadRot = -7f + Sin(t * 1.5f) * 4f;
                    p.HeadDY = Sin(t * 1.9f) * 0.006f;
                    p.Sway = Sin(t * 2.2f) * 0.01f;
                    p.GazeX = GazeCX * 0.75f;
                    break;
                }
                case Mode.Laugh:
                {
                    p.Crouch = 0.10f;
                    p.Bob = Math.Abs(Sin(ModeT * 11f)) * 0.022f;
                    p.Lean = -3f + Sin(ModeT * 11f) * 3.5f;
                    p.HeadRot = Sin(ModeT * 11f + 0.5f) * 6f;
                    p.HeadDY = -0.008f;
                    p.ArmLX = -0.055f; p.ArmLY = 0.055f;
                    p.ArmRX = 0.055f; p.ArmRY = 0.055f;
                    p.Sway = Sin(ModeT * 11f) * 0.014f;
                    p.HairSway = Sin(ModeT * 13f) * 0.8f;
                    break;
                }
                case Mode.Push:
                {
                    u = Clamp01(ModeT / PushDur);
                    if (u < 0.30f)
                    {
                        e = Smooth(u / 0.30f);
                        p.Crouch = 0.22f + 0.36f * e;
                        p.Lean = -7f - 7f * e;
                        p.Bob = -0.012f * e;
                        p.ArmLX = Lerp(-0.17f, -0.24f, e); p.ArmLY = Lerp(0.19f, 0.10f, e);
                        p.ArmRX = Lerp(0.17f, 0.05f, e); p.ArmRY = Lerp(0.19f, 0.12f, e);
                        p.HeadRot = 4f * e;
                        p.HairSway = 0.4f * e;
                    }
                    else if (u < 0.60f)
                    {
                        e = Smooth((u - 0.30f) / 0.30f);
                        p.Crouch = Lerp(0.58f, 0.20f, e);
                        p.Lean = Lerp(-14f, 24f, e);
                        p.ArmLX = Lerp(-0.24f, 0.20f, e); p.ArmLY = Lerp(0.10f, -0.10f, e);
                        p.ArmRX = Lerp(0.05f, 0.36f, e); p.ArmRY = Lerp(0.12f, -0.10f, e);
                        p.SquashX = Lerp(0.96f, 1.035f, e);
                        p.SquashY = Lerp(1.03f, 0.98f, e);
                        p.HeadRot = Lerp(4f, -6f, e);
                        p.HairSway = -0.7f * e;
                    }
                    else
                    {
                        e = Smooth((u - 0.60f) / 0.40f);
                        p.Crouch = Lerp(0.20f, 0f, e);
                        p.Lean = Lerp(24f, 0f, e);
                        p.ArmLX = Lerp(0.20f, -0.17f, e); p.ArmLY = Lerp(-0.10f, 0.19f, e);
                        p.ArmRX = Lerp(0.36f, 0.17f, e); p.ArmRY = Lerp(-0.10f, 0.19f, e);
                        p.HeadRot = Lerp(-6f, 0f, e);
                        p.Bob = Sin(e * 3.14159265f) * 0.012f;
                    }
                    break;
                }
                case Mode.Startle:
                {
                    u = Clamp01(ModeT / StartleDur);
                    if (u < 0.16f)
                    {
                        e = Smooth(u / 0.16f);
                        p.Crouch = 0.10f + 0.28f * e;
                        p.ArmLX = -0.17f - 0.03f * e; p.ArmLY = 0.19f - 0.08f * e;
                        p.ArmRX = 0.17f + 0.03f * e; p.ArmRY = 0.19f - 0.08f * e;
                        p.Lean = 3f * e;
                    }
                    else if (u < 0.64f)
                    {
                        float k = (u - 0.16f) / 0.48f;
                        e = Sin(k * 3.14159265f);
                        p.JumpY = e * 0.135f * Hc;
                        p.Crouch = 0.32f * (1f - 0.5f * e);
                        p.SquashY = 1f + 0.07f * Sin(k * 3.14159265f);
                        p.SquashX = 1f - 0.035f * Sin(k * 3.14159265f);
                        p.Lean = -7f;
                        p.ArmLX = -0.21f; p.ArmLY = -0.35f + 0.06f * e;
                        p.ArmRX = 0.21f; p.ArmRY = -0.35f + 0.06f * e;
                        p.FootLX = -0.065f; p.FootRX = 0.065f;
                        p.FootLY = 0.06f * e; p.FootRY = 0.09f * e;
                        p.HeadRot = -5f;
                        p.Bob = 0f;
                    }
                    else if (u < 0.84f)
                    {
                        e = (u - 0.64f) / 0.20f;
                        p.Crouch = 0.34f * (1f - 0.4f * e);
                        p.SquashY = 0.84f + 0.16f * e;
                        p.SquashX = 1.08f - 0.08f * e;
                        p.Lean = -7f + 7f * e;
                        p.ArmLX = Lerp(-0.21f, -0.17f, e); p.ArmLY = Lerp(-0.35f, 0.19f, e);
                        p.ArmRX = Lerp(0.21f, 0.17f, e); p.ArmRY = Lerp(-0.35f, 0.19f, e);
                        p.JumpY = 0f;
                        p.HeadRot = Lerp(-5f, 0f, e);
                    }
                    else
                    {
                        e = Smooth((u - 0.84f) / 0.16f);
                        p.Crouch = 0.34f * (1f - e);
                        p.SquashY = Lerp(0.84f, 1f, e);
                        p.SquashX = Lerp(1.08f, 1f, e);
                        p.Bob = Sin(e * 3.14159265f) * 0.008f;
                    }
                    break;
                }
                case Mode.Idea:
                {
                    u = Clamp01(ModeT / IdeaDur);
                    if (u < 0.34f)
                    {
                        e = Smooth(u / 0.34f);
                        p.Crouch = 0.10f * (1f - 0.6f * e);
                        p.Lean = -4f * (1f - e);
                        p.HeadRot = -3f + 3f * e;
                        p.ArmLX = -0.17f; p.ArmLY = 0.19f;
                        p.ArmRX = Lerp(0.17f, 0.10f, e); p.ArmRY = Lerp(0.19f, -0.34f, e);
                        p.Sparkle = e;
                    }
                    else
                    {
                        e = Smooth((u - 0.34f) / 0.66f);
                        p.Bob = Sin(e * 3.14159265f) * 0.03f;
                        p.Crouch = Lerp(0.04f, 0f, e);
                        p.Lean = Lerp(-1f, 3f, e);
                        p.SquashY = 1f + 0.04f * Sin(e * 3.14159265f);
                        p.SquashX = 1f - 0.02f * Sin(e * 3.14159265f);
                        p.ArmRX = Lerp(0.10f, 0.17f, e); p.ArmRY = Lerp(-0.34f, 0.19f, e);
                        p.Sparkle = 1f - e * 0.6f;
                        p.HeadRot = 3f * (1f - e);
                        p.HairSway = Sin(e * 6f) * 0.5f;
                    }
                    break;
                }
                case Mode.Slip:
                {
                    u = Clamp01(ModeT / SlipDur);
                    if (u < 0.22f)
                    {
                        e = Smooth(u / 0.22f);
                        p.FootRX = 0.075f + 0.26f * e;
                        p.FootRY = 0f;
                        p.Lean = -18f * e;
                        p.Crouch = 0.10f + 0.10f * e;
                        p.Rot = -8f * e;
                        p.ArmLX = -0.17f - 0.12f * e; p.ArmLY = 0.19f - 0.24f * e;
                        p.ArmRX = 0.17f + 0.12f * e; p.ArmRY = 0.19f - 0.24f * e;
                        p.SquashY = 1f - 0.04f * e; p.SquashX = 1f + 0.04f * e;
                    }
                    else if (u < 0.55f)
                    {
                        float k = (u - 0.22f) / 0.33f;
                        e = Smooth(k);
                        p.JumpY = Sin(k * 3.14159265f) * 0.10f * Hc;
                        p.Rot = -8f - 62f * e;
                        p.Crouch = 0.20f;
                        p.Lean = -22f;
                        p.FootLX = 0.10f + 0.10f * e; p.FootLY = 0.10f + 0.13f * e;
                        p.FootRX = 0.18f + 0.12f * e; p.FootRY = 0.16f + 0.13f * e;
                        float w = k * 13f;
                        p.ArmLX = -0.22f + 0.15f * Sin(w); p.ArmLY = -0.10f + 0.15f * Cos(w);
                        p.ArmRX = 0.22f + 0.15f * Sin(w + 2.2f); p.ArmRY = -0.08f + 0.15f * Cos(w + 2.2f);
                        p.SquashY = 1.05f; p.SquashX = 0.96f;
                    }
                    else if (u < 0.74f)
                    {
                        e = (u - 0.55f) / 0.19f;
                        DownPose();
                        p.Rot = Lerp(-70f, -42f, e);
                        p.SquashY = Lerp(0.82f, 1f, e);
                        p.SquashX = Lerp(1.12f, 1f, e);
                        p.Crouch = Lerp(0.42f, 0.54f, e);
                        p.Dizzy = e;
                    }
                    else
                    {
                        e = Smooth((u - 0.74f) / 0.26f);
                        DownPose();
                        p.Dizzy = 1f;
                        p.Rot = Lerp(-42f, -33f, e);
                        p.SquashY = 1f;
                        p.SquashX = 1f;
                    }
                    break;
                }
                case Mode.GetUp:
                {
                    u = Clamp01(ModeT / GetUpDur);
                    e = Smooth(u);
                    DownPose();
                    p.Rot = Lerp(-33f, 0f, e);
                    p.Crouch = Lerp(0.56f, 0f, e);
                    p.Lean = Lerp(-10f, 0f, e);
                    p.HeadRot = Lerp(-7f, 0f, e);
                    p.FootLX = Lerp(0.10f, -0.075f, e);
                    p.FootRX = Lerp(0.25f, 0.075f, e);
                    p.FootLY = Lerp(0.05f, 0f, e);
                    p.FootRY = Lerp(0.14f, 0f, e);
                    p.ArmLX = Lerp(-0.24f, -0.17f, e); p.ArmLY = Lerp(0.15f, 0.19f, e);
                    p.ArmRX = Lerp(0.20f, 0.17f, e); p.ArmRY = Lerp(0.11f, 0.19f, e);
                    p.Dizzy = 1f - e;
                    p.SquashY = 1f + 0.035f * Sin(u * 6.2831853f);
                    p.Bob = Sin(u * 3.14159265f) * 0.02f;
                    break;
                }
                case Mode.Emerge:
                {
                    u = Clamp01(EnterT / Math.Max(0.01f, EnterDur));
                    float rise = Smooth((u - 0.08f) / 0.52f);
                    e = 1f - rise;
                    p.Crouch = 0.34f * e + 0.04f;
                    p.Lean = 6f * e;
                    p.Bob = 0.03f * e;
                    p.SquashX = 1f + 0.08f * e;
                    p.SquashY = 1f - 0.06f * e;
                    p.ArmLX = -0.17f - 0.10f * e; p.ArmLY = 0.19f - 0.34f * e;
                    p.ArmRX = 0.17f + 0.10f * e; p.ArmRY = 0.19f - 0.34f * e;
                    p.HeadRot = Sin(t * 5.5f) * 4f * e;
                    p.HairSway = Sin(t * 6.5f) * 0.7f;
                    if (u >= 0.58f && u < 0.86f)
                    {
                        float k = (u - 0.58f) / 0.28f;
                        float s = Sin(k * 3.14159265f);
                        p.JumpY = 0.12f * Hc * s;
                        p.HeadRot += -8f * s;
                        p.SquashY = 1f + 0.08f * s;
                        p.SquashX = 1f - 0.04f * s;
                        p.ArmLX = -0.17f - 0.11f * s; p.ArmLY = 0.19f - 0.32f * s;
                        p.ArmRX = 0.17f + 0.11f * s; p.ArmRY = 0.19f - 0.32f * s;
                    }
                    else if (u >= 0.86f)
                    {
                        e = (u - 0.86f) / 0.14f;
                        p.Crouch = 0.08f * (1f - e);
                        p.SquashY = 1f - 0.05f * Sin(Clamp01(e) * 3.14159265f);
                    }
                    break;
                }
                case Mode.DropIn:
                {
                    u = Clamp01(EnterT / Math.Max(0.01f, EnterDur));
                    if (u < 0.68f)
                    {
                        float k = u / 0.68f;
                        p.Lean = -3f + 5f * k;
                        p.Crouch = 0.05f;
                        p.SquashY = 1f + 0.14f * k;
                        p.SquashX = 1f - 0.06f * k;
                        p.ArmLX = -0.18f - 0.05f * k; p.ArmLY = 0.19f - 0.55f * k;
                        p.ArmRX = 0.18f + 0.05f * k; p.ArmRY = 0.19f - 0.55f * k;
                        p.FootLX = -0.065f; p.FootRX = 0.065f;
                        p.FootLY = 0.04f * k; p.FootRY = 0.06f * k;
                        p.HeadRot = -4f * k;
                        p.HairSway = -0.9f * k;
                    }
                    else if (u < 0.80f)
                    {
                        e = (u - 0.68f) / 0.12f;
                        p.Crouch = 0.36f * e;
                        p.SquashY = 1f - 0.26f * e;
                        p.SquashX = 1f + 0.16f * e;
                        p.ArmLX = -0.23f; p.ArmLY = -0.30f + 0.20f * e;
                        p.ArmRX = 0.23f; p.ArmRY = -0.30f + 0.20f * e;
                        p.HeadRot = 5f * e;
                        p.Bob = -0.015f * e;
                    }
                    else
                    {
                        e = Smooth((u - 0.80f) / 0.20f);
                        p.Crouch = 0.36f * (1f - e);
                        p.SquashY = Lerp(0.74f, 1f, e);
                        p.SquashX = Lerp(1.16f, 1f, e);
                        p.Bob = Sin(e * 3.14159265f) * 0.01f;
                    }
                    break;
                }
                case Mode.Panic:
                {
                    float ph = WalkPhase;
                    p.Lean = 20f;
                    p.RunAmt = 1f;
                    p.Crouch = 0.06f;
                    p.Bob = 0.03f + 0.026f * Cos(2f * ph);
                    p.FootLX = -0.06f + 0.16f * Sin(ph);
                    p.FootRX = 0.06f + 0.16f * Sin(ph + 3.14159265f);
                    p.FootLY = Math.Max(0f, Cos(ph)) * 0.14f;
                    p.FootRY = Math.Max(0f, Cos(ph + 3.14159265f)) * 0.14f;
                    p.ArmLX = -0.20f + 0.06f * Sin(ph * 2f); p.ArmLY = -0.36f;
                    p.ArmRX = 0.20f - 0.06f * Sin(ph * 2f); p.ArmRY = -0.36f;
                    p.HeadRot = -6f + Sin(ph * 2f) * 4f;
                    p.HairSway = Sin(2f * ph) * 0.8f;
                    p.SquashY = 1.03f;
                    break;
                }
            }

            // ---- innocent flag: hands spread, eyes up, whistling ----
            if (Innocent)
            {
                p.ArmLX = -0.26f + Sin(t * 1.7f) * 0.015f;
                p.ArmLY = -0.015f;
                p.ArmRX = 0.27f - Sin(t * 1.7f) * 0.015f;
                p.ArmRY = -0.03f;
                p.Whistle = 1f;
                p.GazeX = 0.38f + Sin(t * 1.1f) * 0.12f;
                p.GazeY = -0.58f;
                p.HeadRot += 6f + Sin(t * 1.3f) * 2f;
                p.HeadLook = 0.4f;
                p.Sway += Sin(t * 1.7f) * 0.012f;
            }

            // ---- idle gestures: layered small acting on top of the base stand ----
            if (!Busy && Idle != IdleKind.None)
            {
                float k = IdleT;
                float uu = IdleDur > 0.01f ? Clamp01(k / IdleDur) : 0f;
                switch (Idle)
                {
                    case IdleKind.LookAround:
                    {
                        float s = Sin(k * 2.8f);
                        p.HeadLook = s * 0.95f;
                        p.HeadRot += s * 9f;
                        p.GazeX = s;
                        p.GazeY = -0.08f;
                        p.Lean = s * 3f;
                        break;
                    }
                    case IdleKind.Stretch:
                    {
                        float env = Sin(Min01(uu) * 3.14159265f);
                        p.ArmLX = -0.17f - 0.13f * env; p.ArmLY = 0.19f - 0.52f * env;
                        p.ArmRX = 0.17f + 0.13f * env; p.ArmRY = 0.19f - 0.52f * env;
                        p.Crouch = 0.12f * env;
                        p.SquashY = 1f + 0.055f * env;
                        p.SquashX = 1f - 0.025f * env;
                        p.HeadRot = -5f * env;
                        p.GazeY = -0.3f;
                        break;
                    }
                    case IdleKind.Yawn:
                    {
                        float env = Sin(Min01(uu) * 3.14159265f);
                        p.Crouch = 0.05f * env;
                        p.Lean = -4f * env;
                        p.HeadRot = -6f * env;
                        p.ArmRX = 0.17f + 0.02f * env; p.ArmRY = 0.19f - 0.28f * env;
                        p.ArmLX = -0.17f - 0.03f * env; p.ArmLY = 0.19f - 0.06f * env;
                        p.SquashY = 1f + 0.02f * env;
                        break;
                    }
                    case IdleKind.HandsBehind:
                    {
                        p.ArmsBehind = 1f;
                        p.ArmLX = -0.14f; p.ArmLY = 0.17f;
                        p.ArmRX = 0.14f; p.ArmRY = 0.17f;
                        p.Lean = -2f + Sin(k * 1.4f) * 2f;
                        p.HeadRot = -4f + Sin(k * 1.2f) * 4f;
                        p.GazeY = -0.5f;
                        p.Sway = Sin(k * 1.2f) * 0.018f;
                        break;
                    }
                    case IdleKind.PlayHands:
                    {
                        float wig = Sin(k * 7f) * 0.025f;
                        p.ArmLX = -0.045f + wig; p.ArmLY = 0.02f + Sin(k * 3.5f) * 0.03f;
                        p.ArmRX = 0.085f - wig; p.ArmRY = 0.01f - Sin(k * 3.5f) * 0.03f;
                        p.HeadRot = 7f + Sin(k * 1.8f) * 4f;
                        p.HeadDY = 0.008f;
                        p.GazeX = 0.25f; p.GazeY = 0.75f;
                        break;
                    }
                    case IdleKind.Daydream:
                    {
                        p.HeadRot = -7f + Sin(k * 0.9f) * 3f;
                        p.Lean = -3f;
                        p.GazeX = 0.35f + Sin(k * 0.8f) * 0.15f;
                        p.GazeY = -0.75f;
                        p.Sway = Sin(k * 0.9f) * 0.018f;
                        break;
                    }
                    case IdleKind.ScratchHead:
                    {
                        float w = Sin(k * 9f);
                        p.ArmRX = 0.07f + 0.012f * w; p.ArmRY = -0.315f + 0.012f * w;
                        p.HeadRot = 6f + Sin(k * 2f) * 3f;
                        p.GazeX = 0.3f; p.GazeY = -0.2f;
                        break;
                    }
                    case IdleKind.Balance:
                    {
                        float w = Sin(k * 3.2f);
                        p.FootRX = 0.02f + w * 0.01f; p.FootRY = 0.115f;
                        p.FootLX = -0.075f;
                        p.ArmLX = -0.28f; p.ArmLY = -0.02f + w * 0.02f;
                        p.ArmRX = 0.28f; p.ArmRY = -0.03f - w * 0.02f;
                        p.Lean = w * 5f;
                        p.Sway = w * 0.02f;
                        break;
                    }
                    case IdleKind.Bored:
                    {
                        p.Lean = 2f + Sin(k * 1.1f) * 1.5f;
                        p.HeadRot = 5f + Sin(k * 1.4f) * 3f;
                        p.HeadDY = 0.006f;
                        p.GazeX = Sin(k * 1.7f) * 0.8f;
                        p.GazeY = 0.25f;
                        p.FootRX = 0.085f + Math.Max(0f, Sin(k * 10f)) * 0.022f;
                        p.FootRY = Math.Max(0f, Sin(k * 10f)) * 0.03f;
                        p.SquashY = 1f - 0.02f * (0.5f + 0.5f * Sin(k * 2.2f));
                        break;
                    }
                }
            }

            // "gait" parameter = cartoon elasticity / acting exaggeration
            float gaitEx = 0.35f + 1.20f * Cfg.GaitN;
            if (Mode == Mode.Stand || Mode == Mode.WalkTo || Mode == Mode.SneakTo || Mode == Mode.RunTo || Mode == Mode.Laugh)
            {
                p.Bob *= gaitEx;
                p.Sway *= gaitEx;
                p.SquashY = 1f + (p.SquashY - 1f) * gaitEx;
                p.SquashX = 1f + (p.SquashX - 1f) * gaitEx;
                p.Lean *= (0.80f + 0.25f * gaitEx);
                p.HeadRot *= (0.85f + 0.20f * gaitEx);
            }

            p.WalkPhase = WalkPhase;
            p.HairSway += Sin(t * 1.9f + Seed) * 0.18f;
            p.Dizzy = (DizzyT > 0f) ? 1f : 0f;
            if (SparkleT > 0f) p.Sparkle = Math.Max(p.Sparkle, 0.4f + 0.6f * Math.Abs(Sin(sc.Time * 12f)));
            if (Mode == Mode.Down) p.Dizzy = 1f;
        }

        private float Min01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
    }
}
