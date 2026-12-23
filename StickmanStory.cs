using System;
using System.Collections.Generic;

namespace StickmanSaver
{
    // =====================================================================
    //  Stickman 2.0 — story director: causal mini-stories instead of random
    //  clips.  Each story is a list of beats; beats run as a coroutine that
    //  directs the actors (anticipation → action → reaction → recovery).
    // =====================================================================

    class Beat
    {
        public float Dur = 1f;
        public float MinTime = 0f;
        public float HardCap = 0f;
        public Action Enter;
        public Action<float> Tick;
        public Func<bool> Until;
    }

    class Story
    {
        public List<Beat> Beats = new List<Beat>();
        public List<Actor> Cast = new List<Actor>();
        public int Kind;
        public int Idx;
        public float BeatT;
        public float TotalT;
        public bool Done;
        public Beat Cur;

        public void Add(Beat b) { Beats.Add(b); }

        public void Update(Scene sc, float dt)
        {
            if (Done) return;
            TotalT += dt;
            if (Cur == null)
            {
                if (Idx >= Beats.Count) { Done = true; return; }
                Cur = Beats[Idx];
                if (Cur.Enter != null) Cur.Enter();
            }
            BeatT += dt;
            if (Cur.Tick != null) Cur.Tick(BeatT);
            bool end;
            if (Cur.Until != null)
            {
                end = (BeatT >= Cur.MinTime && Cur.Until()) || (Cur.HardCap > 0f && BeatT >= Cur.HardCap);
            }
            else
            {
                end = BeatT >= Cur.Dur;
            }
            if (end)
            {
                Idx++;
                BeatT = 0f;
                Cur = null;
                if (Idx >= Beats.Count) Done = true;
            }
        }
    }

    static class StoryFactory
    {
        private static float Sin(float v) { return (float)Math.Sin(v); }
        private static float Sign(float v) { return v < 0f ? -1f : 1f; }
        private static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }

        private static Beat Timed(float dur, Action enter, Action<float> tick)
        {
            return new Beat { Dur = dur, Enter = enter, Tick = tick };
        }

        private static Beat UntilBeat(float minTime, float hardCap, Func<bool> until, Action enter, Action<float> tick)
        {
            return new Beat { MinTime = minTime, HardCap = hardCap, Until = until, Enter = enter, Tick = tick };
        }

        private static Actor RandomOther(Scene sc, List<Actor> free, Actor a, Actor b)
        {
            List<Actor> rest = new List<Actor>();
            foreach (Actor x in free) if (x != a && x != b) rest.Add(x);
            if (rest.Count == 0) return null;
            return rest[(int)(sc.Rand(0f, rest.Count - 0.001f))];
        }

        // -----------------------------------------------------------------
        public static Story TryCreate(Scene sc)
        {
            List<Actor> free = new List<Actor>();
            foreach (Actor a in sc.Actors)
            {
                if (a.Busy || a.Gone || a.Mode == Mode.Offstage) continue;
                free.Add(a);
            }
            if (free.Count < 2) return null;

            double wp = Cfg.Doodle > 0 ? 3.4 * (0.25 + 0.75 * Cfg.Doodle / 100.0) : 0.0;
            double wb = Cfg.Doodle > 0 ? 2.0 * (0.20 + 0.80 * Cfg.Doodle / 100.0) : 0.0;
            double wk = Cfg.Coop > 0 ? 2.6 * (0.25 + 0.75 * Cfg.Coop / 100.0) : 0.0;
            double ws = Cfg.Splat > 0 ? 2.2 * (0.20 + 0.80 * Cfg.Splat / 100.0) : 0.0;
            double total = wp + wb + wk + ws;

            if (sc.ForceNextKind >= 0)
            {
                int fk = sc.ForceNextKind;
                sc.ForceNextKind = -1;
                Story fs = null;
                if (fk == 0) fs = BuildPrank(sc, free, false);
                else if (fk == 1) fs = BuildPeek(sc, free);
                else if (fk == 2) fs = BuildSlip(sc, free);
                else if (fk == 3) fs = BuildPrank(sc, free, true);
                if (fs != null) return fs;
            }
            if (total <= 0.0) return null;

            double r = sc.Rand(0f, (float)total);
            Story st = null;
            if (r < wp) st = BuildPrank(sc, free, false);
            else if (r < wp + wb) st = BuildPrank(sc, free, true);
            else if (r < wp + wb + wk) st = BuildPeek(sc, free);
            else st = BuildSlip(sc, free);

            if (st == null)
            {
                st = BuildSlip(sc, free);
                if (st == null) st = BuildPeek(sc, free);
                if (st == null) st = BuildPrank(sc, free, false);
            }
            return st;
        }

        // Choose two on-stage actors on the same row, ideally 1.5–4.3 character
        // heights apart, preferring pairs whose "behind the victim" spot and
        // staging spot are not already occupied by bystanders.
        private static Actor[] PickPair(Scene sc, List<Actor> free)
        {
            List<Actor[]> cands = new List<Actor[]>();
            List<float> scores = new List<float>();
            List<Actor[]> any = new List<Actor[]>();
            for (int row = 0; row < 3; row++)
            {
                List<Actor> list = new List<Actor>();
                foreach (Actor a in free) if (a.Row == row) list.Add(a);
                if (list.Count < 2) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        Actor x = list[i], y = list[j];
                        if (x.X > y.X) { Actor tmp = x; x = y; y = tmp; }
                        float dist = y.X - x.X;
                        float hh = 0.5f * (x.Hc + y.Hc);
                        any.Add(new Actor[] { x, y });
                        if (dist < 1.50f * hh || dist > 4.3f * hh) continue;
                        float behindSpot = y.X - 0.90f * y.Hc;
                        float stagingSpot = behindSpot - 0.93f * y.Hc;
                        float score = 1e9f;
                        foreach (Actor o in free)
                        {
                            if (o == x || o == y) continue;
                            float w = (o.Row == y.Row) ? 1.0f : 1.55f;
                            float d1 = w * Math.Abs(o.X - behindSpot);
                            float d2 = w * Math.Abs(o.X - stagingSpot);
                            if (d1 < score) score = d1;
                            if (d2 < score) score = d2;
                        }
                        cands.Add(new Actor[] { x, y });
                        scores.Add(score);
                    }
                }
            }
            if (cands.Count > 0)
            {
                // pick randomly among the three cleanest pairs
                int pick = 0;
                List<int> idxs = new List<int>();
                for (int i = 0; i < cands.Count; i++) idxs.Add(i);
                idxs.Sort(delegate(int a, int b) { return scores[b].CompareTo(scores[a]); });
                int top = Math.Min(3, idxs.Count);
                pick = idxs[(int)(sc.Rand(0f, top - 0.001f))];
                return cands[pick];
            }
            if (any.Count > 0) return any[(int)(sc.Rand(0f, any.Count - 0.001f))];
            Actor p = free[(int)(sc.Rand(0f, free.Count - 0.001f))];
            Actor q = null;
            foreach (Actor x in free) { if (x != p) { q = x; break; } }
            if (q == null) return null;
            return p.X <= q.X ? new Actor[] { p, q } : new Actor[] { q, p };
        }

        private static float NudgeTarget(Scene sc, float target, float y, Actor who, float preferDir)
        {
            float step = 0.14f * sc.W;
            float t = target;
            for (int i = 0; i < 8; i++)
            {
                if (!sc.IsCrowded(t, y, 0.62f * who.Hc, who)) break;
                float k = ((i / 2) + 1) * step;
                t = target + (((i % 2) == 0) ? k : -k);
                t = Clamp(t, 0.10f * sc.W, 0.90f * sc.W);
            }
            return t;
        }

        private static Actor PickWitness(Scene sc, List<Actor> free, Actor a, Actor b, float chance)
        {
            if (free.Count < 3 || Cfg.Coop <= 0) return null;
            if (sc.Rand(0f, 1f) > chance) return null;
            return RandomOther(sc, free, a, b);
        }

        // =================================================================
        //  Story A — 「偷襲」: bored → notices → peeks around → sneak →
        //  anticipation → push → victim reacts → flee → peek back →
        //  return all-innocent (spread hands, whistle, saunter away).
        //  Also used with a "bored → sit → yawn → idea → evil grin" prelude.
        // =================================================================
        private static Story BuildPrank(Scene sc, List<Actor> free, bool boredPrelude)
        {
            Actor[] pair = PickPair(sc, free);
            if (pair == null) return null;
            Actor a = pair[0], b = pair[1];
            Actor c = PickWitness(sc, free, a, b, 0.22f + 0.5f * Cfg.Coop / 100f);
            if (c != null && (c.X < 0.075f * sc.W || c.X > 0.925f * sc.W)) c = null;

            a.Busy = true; b.Busy = true;
            if (c != null) c.Busy = true;
            a.ForceStand(); b.ForceStand();
            if (c != null) c.ForceStand();
            a.Innocent = false; b.Innocent = false;
            a.Expr = Expr.Relaxed; b.Expr = Expr.Relaxed;
            a.GazeX = 0f; a.GazeY = 0f; a.GazeCX = 0f; a.GazeCY = 0f;
            b.GazeX = 0f; b.GazeY = 0f; b.GazeCX = 0f; b.GazeCY = 0f;
            if (c != null) { c.GazeX = 0.2f; c.GazeY = 0f; c.GazeCX = 0f; c.GazeCY = 0f; }

            Story st = new Story();
            st.Kind = boredPrelude ? 3 : 0;
            st.Cast.Add(a); st.Cast.Add(b);
            if (c != null) st.Cast.Add(c);

            float hb = b.Hc;
            float approach = 0.90f * hb;
            float behindX = b.X - approach;
            if (behindX < 0.52f * hb) behindX = 0.52f * hb;
            float stagingX = Math.Max(0.46f * hb, behindX - 0.93f * hb);

            float r = sc.Rand(0f, 1f);
            float failP = 0.08f + 0.28f * Cfg.Splat / 100f;
            float fallP = 0.08f + 0.28f * Cfg.Splat / 100f;
            int outcome = r < failP ? 2 : (r < failP + fallP ? 1 : 0);
            bool hit = false;
            bool fell = false;
            bool noticed = false;

            // ---- optional prelude: 無聊 → 坐下 → 打呵欠 → 突然想到鬼主意 ----
            if (boredPrelude)
            {
                st.Add(Timed(1.35f,
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Bored; a.GazeX = 0.35f; a.GazeY = 0.35f; a.Facing = 1f;
                        b.Expr = Expr.Relaxed; b.GazeX = 0.25f; b.GazeY = -0.1f;
                    },
                    delegate(float t)
                    {
                        a.GazeX = (t < 0.7f) ? 0.4f : -0.35f; a.GazeY = 0.32f;
                        a.Expr = (t < 0.9f) ? Expr.Bored : Expr.Sleepy;
                    }));
                st.Add(Timed(3.7f,
                    delegate
                    {
                        a.Sit(sc, Expr.Bored, 8f); a.IdleT = 0f; a.GazeX = 0f; a.GazeY = 0f; a.ModeT = 0f;
                    },
                    delegate(float t)
                    {
                        if (t > 1.15f && t < 2.25f) a.Expr = Expr.Yawn;
                        else if (t < 1.15f) a.Expr = Expr.Bored;
                        else a.Expr = Expr.Sleepy;
                        a.GazeX = (t > 2.4f && t < 3.2f) ? 0.7f : 0f; a.GazeY = 0.05f;
                    }));
                st.Add(UntilBeat(0.35f, 2.0f,
                    delegate { return a.Mode == Mode.Stand; },
                    delegate
                    {
                        a.PlayOnce(Mode.Idea, Expr.Proud); a.SparkleT = 0.95f;
                        sc.Fx(FxKind.Spark, a.X + 0.22f * a.Hc, a.Y - 0.98f * a.Hc, 10f, -28f, 0.9f, 0.13f * a.Hc, a.Seed);
                    },
                    null));
                st.Add(Timed(0.72f,
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Smug; a.GazeX = 0.95f; a.GazeY = 0.06f; a.SparkleT = 0.6f;
                        a.Facing = 1f;
                    },
                    delegate(float t) { a.GazeX = 0.95f; }));
            }

            // ---- walk over to a casual spot, behind the victim ----
            st.Add(UntilBeat(0.18f, 9.0f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.ForceStand(); a.Expr = Expr.Relaxed; a.Facing = 1f; a.GazeX = 0.3f; a.GazeY = 0f; a.Innocent = false;
                    b.ForceStand(); b.Facing = 1f; b.Expr = Expr.Relaxed; b.GazeX = 0.25f; b.GazeY = -0.1f;
                    if (c != null) { c.ForceStand(); c.Expr = Expr.Relaxed; c.GazeX = 0.15f; c.GazeY = 0f; }
                    if (a.X < stagingX - 0.15f * a.Hc) a.GoWalk(sc, stagingX, Expr.Relaxed);
                    else a.ForceStand();
                },
                delegate(float t) { a.GazeX = 0.3f; }));

            // ---- notice + glance left / right + evil grin ----
            if (boredPrelude)
            {
                st.Add(Timed(1.22f,
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Peek; a.Facing = 1f; a.GazeX = 0.95f; a.GazeY = 0.04f;
                        b.Expr = Expr.Relaxed; b.GazeX = 0.25f;
                    },
                    delegate(float t)
                    {
                        if (t < 0.42f) { a.Expr = Expr.Peek; a.GazeX = 0.92f; }
                        else if (t < 0.82f) { a.Expr = Expr.Smug; a.GazeX = -0.9f; a.GazeY = 0.02f; }
                        else { a.Expr = Expr.Smug; a.GazeX = 0.95f; a.GazeY = 0.06f; }
                        if (c != null) c.GazeX = Sign(b.X - c.X) * 0.85f;
                    }));
            }
            else
            {
                float noticeDur = sc.Rand(2.5f, 3.2f);
                st.Add(Timed(noticeDur,
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Relaxed; a.Facing = 1f; a.GazeX = 0.25f; a.GazeY = 0f;
                        b.Expr = Expr.Relaxed; b.GazeX = 0.25f;
                        noticed = false;
                    },
                    delegate(float t)
                    {
                        if (t < 0.5f) { a.Expr = Expr.Relaxed; a.GazeX = 0.25f; }
                        else if (t < 0.98f)
                        {
                            a.Expr = Expr.Surprised; a.GazeX = 0.95f; a.GazeY = 0.05f;
                            if (!noticed)
                            {
                                noticed = true;
                                sc.Fx(FxKind.Spark, a.X + 0.22f * a.Hc, a.Y - 0.94f * a.Hc, 12f, -26f, 0.7f, 0.12f * a.Hc, a.Seed);
                            }
                        }
                        else if (t < noticeDur - 0.62f)
                        {
                            a.Expr = Expr.Peek;
                            float s = (((int)((t - 0.98f) / 0.42f)) % 2 == 0) ? -1f : 1f;
                            a.GazeX = s * 0.9f; a.GazeY = 0.03f;
                        }
                        else { a.Expr = Expr.Smug; a.GazeX = 0.95f; a.GazeY = 0.08f; }
                        b.Expr = (t > noticeDur * 0.55f) ? Expr.Bored : Expr.Relaxed;
                        b.GazeX = 0.25f;
                        if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = (t > noticeDur * 0.6f) ? Expr.Peek : Expr.Relaxed; }
                    }));
            }

            // ---- sneak (tiptoe, lean, constantly scanning) ----
            st.Add(UntilBeat(0.25f, 9.5f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.ForceStand(); a.Expr = Expr.Peek; a.Facing = 1f;
                    a.GazeX = 0.9f; a.GazeY = 0.05f;
                    a.GoSneak(sc, behindX, Expr.Peek);
                },
                delegate(float t)
                {
                    float s = (((int)(t / 0.72f)) % 2 == 0) ? 1f : -1f;
                    a.GazeX = 0.60f + 0.30f * s; a.GazeY = 0.02f;
                    b.Expr = (t > 0.55f && t < 1.55f) ? Expr.Yawn : Expr.Bored;
                    b.GazeX = 0.25f + 0.08f * Sin(t * 1.1f);
                    if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = Expr.Peek; }
                }));

            // ---- anticipation: hand-rubbing grin, then the lunge's wind-up ----
            st.Add(Timed(0.66f,
                delegate
                {
                    a.ForceStand(); a.Expr = Expr.Smug; a.GazeX = 0.97f; a.GazeY = 0.08f; a.SparkleT = 0.5f;
                    b.Expr = Expr.Bored; b.GazeX = 0.25f;
                },
                delegate(float t)
                {
                    a.Expr = Expr.Smug;
                    if (t > 0.45f) a.Expr = Expr.Laugh;
                }));

            // ---- push ----
            st.Add(Timed(Actor.PushDur + 0.22f,
                delegate { a.PlayOnce(Mode.Push, Expr.Smug); hit = false; },
                delegate(float t)
                {
                    if (!hit && t >= Actor.PushDur * 0.30f)
                    {
                        hit = true;
                        float ix = b.X - b.Facing * 0.02f * b.Hc;
                        float iy = b.Y - 0.26f * b.Hc;
                        sc.Burst(ix, iy, 0.205f * b.Hc);
                        sc.Fx(FxKind.Spark, ix, iy - 0.20f * b.Hc, -18f, -40f, 0.75f, 0.12f * b.Hc, a.Seed);
                        if (sc.TraceOn) Program.Trace("push hit outcome=" + outcome + " t=" + sc.Time.ToString("0.0"));
                        if (outcome != 2) b.X = Math.Max(0.06f * sc.W, Math.Min(0.94f * sc.W, b.X + b.Facing * 0.11f * b.Hc));
                        // cheeky "mischief was here" ink doodle near the victim
                        if (outcome != 2 && sc.Rand(0f, 1f) < 0.30f + 0.45f * Cfg.Doodle / 100f)
                        {
                            int mk = (int)(sc.Rand(0f, 5.99f));
                            float msz = 0.30f * b.Hc * sc.Rand(0.9f, 1.15f);
                            float mx = Math.Max(msz, Math.Min(sc.W - msz, b.X + b.Facing * 0.28f * b.Hc));
                            float my = Math.Max(msz + 0.1f * b.Hc, b.Y - 0.98f * b.Hc);
                            my = Math.Min(sc.H - msz, my);
                            sc.AddMark(mk, mx, my, msz, sc.Rand(0f, 10f));
                        }
                        if (outcome == 2)
                        {
                            a.PlayOnce(Mode.Slip, Expr.Panic);
                            b.Facing = -1f;
                            b.PlayOnce(Mode.Startle, Expr.Surprised);
                        }
                        else
                        {
                            b.PlayOnce(Mode.Startle, Expr.Surprised);
                        }
                        if (c != null)
                        {
                            if (c.Mode == Mode.Stand) c.PlayOnce(Mode.Startle, Expr.Surprised);
                            else c.Expr = Expr.Surprised;
                        }
                    }
                }));

            if (outcome == 0)
            {
                // ---- victim stumbles; culprit flees; victim turns, fumes, huffs ----
                st.Add(UntilBeat(1.5f, 3.6f,
                    delegate { return a.Mode == Mode.Offstage && st.BeatT > 1.5f; },
                    delegate
                    {
                        a.RunOff(sc, false, Expr.Laugh);
                        b.Expr = Expr.Surprised;
                    },
                    delegate(float t)
                    {
                        if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = (t > 0.6f) ? Expr.Laugh : Expr.Surprised; }
                        if (t < 0.9f) b.Expr = Expr.Surprised;
                        else if (t < 1.35f) { b.Facing = -1f; b.Expr = Expr.Surprised; b.GazeX = 0.85f; b.GazeY = 0f; }
                        else if (t < 2.05f) { b.Expr = Expr.Angry; b.GazeX = 0.85f; }
                        else if (t < 2.5f) { b.Expr = Expr.Disdain; b.GazeX = ((int)((t - 2.05f) / 0.15f) % 2 == 0) ? 0.7f : -0.7f; }
                        else { b.Expr = Expr.Disdain; b.GazeX = 0.1f; }
                    }));
                AppendInnocentEnding(st, sc, a, b, c);
            }
            else if (outcome == 1)
            {
                // ---- victim is knocked over (slapstick); villain flees ----
                st.Add(UntilBeat(1.2f, 3.8f,
                    delegate { return b.Mode == Mode.Down && st.BeatT > 1.7f; },
                    delegate { a.RunOff(sc, false, Expr.Laugh); b.Expr = Expr.Surprised; },
                    delegate(float t)
                    {
                        if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = (t > 0.6f) ? Expr.Laugh : Expr.Surprised; }
                        if (!fell && t > 0.30f) { fell = true; b.PlayOnce(Mode.Slip, Expr.Panic); }
                        if (b.Mode == Mode.Down) b.Expr = Expr.Dazed;
                    }));
                st.Add(UntilBeat(0.75f, 2.4f,
                    delegate { return b.Mode == Mode.Stand; },
                    delegate
                    {
                        b.Facing = -1f;
                        b.GetUp(Expr.Angry);
                    },
                    delegate(float t)
                    {
                        b.Expr = (t < 0.5f) ? Expr.Dazed : Expr.Angry;
                        b.GazeX = 0.8f;
                    }));
                st.Add(Timed(1.7f,
                    null,
                    delegate(float t)
                    {
                        if (t < 0.6f) { b.Expr = Expr.Angry; b.GazeX = 0.8f; }
                        else if (t < 1.2f) { b.Expr = Expr.Disdain; b.GazeX = ((int)(t / 0.14f) % 2 == 0) ? 0.7f : -0.7f; }
                        else { b.Expr = Expr.Disdain; b.GazeX = 0.1f; }
                        if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = (t < 0.8f) ? Expr.Laugh : Expr.Smug; }
                    }));
                AppendInnocentEnding(st, sc, a, b, c);
            }
            else
            {
                // ---- prank fail: the villain slips himself; victim turns & laughs ----
                st.Add(Timed(2.15f,
                    delegate { b.Expr = Expr.Surprised; },
                    delegate(float t)
                    {
                        if (t < 0.75f) b.Expr = Expr.Surprised;
                        else if (t < 1.6f) b.Expr = Expr.Laugh;
                        else b.Expr = Expr.Smug;
                        b.GazeX = -0.85f; b.GazeY = 0.18f;
                        if (a.Mode == Mode.Down) a.Expr = (t < 1.2f) ? Expr.Dazed : Expr.Panic;
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = (t > 0.5f) ? Expr.Laugh : Expr.Surprised; }
                    }));
                st.Add(UntilBeat(0.6f, 2.6f,
                    delegate { return a.Mode == Mode.Stand; },
                    delegate { a.GetUp(Expr.Guilty); b.Expr = Expr.Disdain; },
                    delegate(float t)
                    {
                        a.Expr = (t < 0.55f) ? Expr.Panic : Expr.Guilty;
                        a.GazeX = 0.85f; a.GazeY = 0.05f;
                        b.Expr = Expr.Disdain; b.GazeX = -0.85f;
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = Expr.Smug; }
                    }));
                st.Add(Timed(1.85f,
                    delegate
                    {
                        a.ForceStand(); a.Innocent = true; a.Expr = Expr.Innocent;
                        a.GazeX = 0.38f; a.GazeY = -0.55f;
                        b.Expr = Expr.Disdain; b.GazeX = -0.85f;
                    },
                    delegate(float t)
                    {
                        a.GazeX = (t > 1.0f) ? 0.8f : 0.35f;
                        b.Expr = (t < 0.9f) ? Expr.Disdain : Expr.Bored;
                    }));
                st.Add(UntilBeat(0.6f, 5.0f,
                    delegate { return a.Mode == Mode.Stand; },
                    delegate
                    {
                        a.Innocent = false;
                        float target = a.X - 2.2f * a.Hc;
                        if (target < 0.10f * sc.W) target = Math.Min(sc.W * 0.84f, a.X + 2.6f * a.Hc);
                        if (Math.Abs(target - b.X) < 0.6f * b.Hc) target = b.X + 1.4f * b.Hc;
                        target = Clamp(target, 0.10f * sc.W, 0.90f * sc.W);
                        target = NudgeTarget(sc, target, a.Y, a, 0f);
                        a.GoWalk(sc, target, Expr.Relaxed);
                        b.Expr = Expr.Disdain;
                    },
                    delegate(float t)
                    {
                        a.Expr = (t < 1.0f) ? Expr.Innocent : Expr.Relaxed;
                        b.GazeX = Sign(a.X - b.X) * 0.8f;
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = Expr.Smug; }
                    }));
            }

            return st;
        }

        // common "looks back → all-innocent whistle → saunter away" ending
        private static void AppendInnocentEnding(Story st, Scene sc, Actor a, Actor b, Actor c)
        {

            // peek back from the left edge: curious → guilty → duck → quick re-peek
            st.Add(Timed(2.55f,
                delegate { a.Gone = false; a.PeekAmt = 0f; a.PeekAt(sc, true, 1f, Expr.Peek); },
                delegate(float t)
                {
                    if (t < 0.95f) { a.Expr = Expr.Peek; a.GazeX = 0.85f; a.GazeY = 0.04f; }
                    else if (t < 1.5f) { a.Expr = Expr.Guilty; a.GazeX = 0.85f; a.GazeY = 0.06f; }
                    else if (t < 2.1f) { a.PeekTarget = 0f; a.Expr = Expr.Guilty; }
                    else { a.PeekTarget = 1f; a.Expr = Expr.Peek; a.GazeX = 0.85f; }
                    b.Expr = (t < 1.15f) ? Expr.Disdain : Expr.Bored;
                    b.GazeX = -0.3f;
                    if (c != null) { c.GazeX = Sign(b.X - c.X) * 0.85f; c.Expr = Expr.Laugh; }
                }));

            // pop out from the left edge, hands spread, whistling, and stroll a
            // moderate way onto the stage (not right under the victim's nose)
            float edgeInner = Math.Max(0.12f * sc.W, Math.Min(b.X - 1.30f * b.Hc, 0.44f * sc.W));
            edgeInner = NudgeTarget(sc, edgeInner, a.Y, a, 1f);
            float saunterTo = Math.Min(0.72f * sc.W, edgeInner + 0.15f * sc.W);
            saunterTo = NudgeTarget(sc, saunterTo, a.Y, a, 1f);

            st.Add(UntilBeat(0.5f, 5.0f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.Gone = false; a.PeekAmt = 0f; a.Mode = Mode.Stand; a.ModeT = 0f;
                    a.X = -0.30f * a.Hc; a.Facing = 1f;
                    a.Innocent = true; a.Expr = Expr.Innocent; a.GazeX = 0.36f; a.GazeY = -0.55f;
                    a.GoWalk(sc, edgeInner, Expr.Innocent);
                    a.MoveSpeed *= 1.28f;
                    b.Facing = (a.X < b.X) ? -1f : 1f;
                    b.Expr = Expr.Disdain; b.GazeX = -0.8f; b.GazeY = 0.05f;
                },
                delegate(float t)
                {
                    b.Expr = (t < 0.55f) ? Expr.Surprised : Expr.Disdain;
                    b.GazeX = (a.X < b.X) ? -0.85f : 0.85f;
                    if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = Expr.Peek; }
                }));

            // whistle & guilty sideways glance (eyes up → glance at B → up)
            st.Add(Timed(2.15f,
                delegate
                {
                    a.ForceStand();
                    a.Innocent = true; a.Expr = Expr.Innocent; a.GazeX = 0.35f; a.GazeY = -0.55f;
                    b.Expr = Expr.Disdain; b.GazeX = Sign(a.X - b.X) * 0.85f; b.GazeY = 0.04f;
                },
                delegate(float t)
                {
                    bool glance = (t > 1.05f && t < 1.55f);
                    a.GazeX = glance ? 0.82f : 0.35f;
                    a.GazeY = glance ? 0.1f : -0.55f;
                    b.GazeX = Sign(a.X - b.X) * 0.85f;
                    if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = Expr.Smug; }
                }));

            // saunter a few steps away, still pretending nothing happened
            st.Add(UntilBeat(0.6f, 4.5f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.Innocent = false; a.Expr = Expr.Relaxed; a.GazeX = 0.2f; a.GazeY = 0f;
                    a.GoWalk(sc, saunterTo, Expr.Relaxed);
                    a.MoveSpeed *= 1.12f;
                    b.Expr = Expr.Disdain; b.GazeX = Sign(a.X - b.X) * 0.8f;
                },
                delegate(float t)
                {
                    a.Expr = (t < 1.1f) ? Expr.Innocent : Expr.Relaxed;
                    b.GazeX = Sign(a.X - b.X) * 0.7f;
                    if (t > 1.2f) b.Expr = Expr.Bored;
                    if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = Expr.Smug; }
                }));
        }

        // =================================================================
        //  Story B — 「偷看」: peek at the edge → sees someone → ducks back →
        //  waits → peeks again → spotted → freezes → pops out whistling.
        // =================================================================
        private static Story BuildPeek(Scene sc, List<Actor> free)
        {
            Actor a = null; bool leftEdge = true; float best = 1e18f;
            foreach (Actor x in free)
            {
                float dl = x.X, dr = sc.W - x.X;
                float d = Math.Min(dl, dr);
                if (d < best) { best = d; a = x; leftEdge = dl <= dr; }
            }
            if (a == null) return null;
            Actor b = null;
            foreach (Actor x in free) { if (x != a) { b = x; break; } }
            if (b == null) return null;

            a.Busy = true; b.Busy = true;
            a.ForceStand(); b.ForceStand();
            a.Innocent = false; b.Innocent = false;
            a.GazeX = 0f; a.GazeY = 0f; a.GazeCX = 0f; a.GazeCY = 0f;
            b.GazeX = 0f; b.GazeY = 0f; b.GazeCX = 0f; b.GazeCY = 0f;

            Story st = new Story();
            st.Kind = 1;
            st.Cast.Add(a); st.Cast.Add(b);

            float gxEdge = leftEdge ? 0.86f : -0.86f;
            float hideWait = sc.Rand(1.15f, 1.85f);
            bool saw = false;

            // scamper to the edge & slip off-screen
            st.Add(UntilBeat(0.4f, 4.5f,
                delegate { return a.Mode == Mode.Offstage; },
                delegate
                {
                    a.ForceStand(); a.Expr = Expr.Relaxed; a.GazeX = 0.2f; a.GazeY = 0f;
                    a.GoRun(sc, leftEdge ? -0.65f * a.Hc : sc.W + 0.65f * a.Hc, Expr.Relaxed);
                    b.ForceStand(); b.Expr = Expr.Relaxed; b.GazeX = leftEdge ? 0.2f : -0.15f; b.GazeY = 0.05f;
                    b.Facing = leftEdge ? 1f : -1f;
                },
                null));

            // first peek
            st.Add(Timed(2.15f,
                delegate
                {
                    a.Gone = false; a.PeekAmt = 0f; a.PeekAt(sc, leftEdge, 1f, Expr.Peek);
                    a.GazeX = gxEdge; a.GazeY = 0.05f;
                },
                delegate(float t)
                {
                    if (t < 1.0f) { a.Expr = Expr.Peek; a.GazeX = gxEdge; a.GazeY = 0.04f; }
                    else if (t < 1.45f) { a.Expr = Expr.Smug; a.GazeX = gxEdge; }
                    else { a.PeekTarget = 0f; a.Expr = Expr.Guilty; }
                    b.GazeX = (leftEdge ? 0.25f : -0.2f) + 0.08f * Sin(t * 1.3f);
                    b.Expr = Expr.Relaxed;
                }));

            // hide & wait (quiet beat, B alone on stage doing very little)
            st.Add(Timed(hideWait, null,
                delegate(float t)
                {
                    a.Expr = Expr.Guilty;
                    b.GazeX = (leftEdge ? 0.2f : -0.15f) + 0.15f * Sin(t * 1.7f);
                    b.Expr = (t > hideWait * 0.5f) ? Expr.Bored : Expr.Relaxed;
                }));

            // second peek → B notices → A freezes → retreats
            st.Add(Timed(3.05f,
                delegate
                {
                    a.Gone = false; a.PeekAmt = 0f; a.PeekAt(sc, leftEdge, 1f, Expr.Peek);
                    a.GazeX = gxEdge; a.GazeY = 0.05f;
                    saw = false;
                },
                delegate(float t)
                {
                    if (t < 1.05f) { a.Expr = Expr.Peek; a.GazeX = gxEdge; a.GazeY = 0.04f; b.Expr = Expr.Relaxed; b.GazeX = leftEdge ? 0.2f : -0.15f; }
                    else if (t < 1.45f)
                    {
                        b.Expr = Expr.Peek; b.GazeX = gxEdge; b.GazeY = 0.02f;
                        if (!saw)
                        {
                            saw = true;
                            sc.Fx(FxKind.Spark, b.X + 0.18f * b.Hc, b.Y - 0.98f * b.Hc, 8f, -24f, 0.7f, 0.11f * b.Hc, b.Seed);
                        }
                        a.Expr = Expr.Peek;
                    }
                    else if (t < 1.95f) { b.Expr = Expr.Surprised; b.Facing = leftEdge ? -1f : 1f; b.GazeX = gxEdge; a.Expr = Expr.Guilty; }
                    else if (t < 2.55f) { b.Expr = Expr.Disdain; b.GazeX = gxEdge; a.Expr = Expr.Guilty; a.GazeY = 0.12f; }
                    else { a.PeekTarget = 0f; b.Expr = Expr.Peek; b.GazeX = gxEdge; }
                }));

            // pop out with spread hands & whistle
            st.Add(UntilBeat(0.5f, 6.5f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.Gone = false; a.PeekAmt = 0f; a.Mode = Mode.Stand; a.ModeT = 0f;
                    a.X = leftEdge ? -0.46f * a.Hc : sc.W + 0.46f * a.Hc;
                    a.Facing = leftEdge ? 1f : -1f;
                    a.Innocent = true; a.Expr = Expr.Innocent; a.GazeX = leftEdge ? 0.35f : -0.35f; a.GazeY = -0.55f;
                    a.GoWalk(sc, leftEdge ? sc.W * 0.27f : sc.W * 0.73f, Expr.Innocent);
                    b.Facing = leftEdge ? -1f : 1f;
                    b.Expr = Expr.Disdain; b.GazeX = leftEdge ? -0.8f : 0.8f;
                },
                delegate(float t)
                {
                    b.Expr = (t < 0.6f) ? Expr.Peek : Expr.Disdain;
                    b.GazeX = leftEdge ? -0.85f : 0.85f;
                }));

            // whistle + guilty little glance; B keeps staring
            st.Add(Timed(2.2f,
                delegate
                {
                    a.ForceStand();
                    a.Innocent = true; a.Expr = Expr.Innocent;
                    a.GazeX = leftEdge ? 0.35f : -0.35f; a.GazeY = -0.55f;
                    b.Expr = Expr.Disdain; b.GazeX = leftEdge ? -0.85f : 0.85f;
                },
                delegate(float t)
                {
                    a.GazeX = (t > 1.05f && t < 1.55f) ? (leftEdge ? 0.82f : -0.82f) : (leftEdge ? 0.35f : -0.35f);
                    a.GazeY = (t > 1.05f && t < 1.55f) ? 0.12f : -0.55f;
                    b.GazeX = leftEdge ? -0.85f : 0.85f;
                    b.Expr = (t < 1.25f) ? Expr.Disdain : Expr.Bored;
                }));

            // saunter away, still pretending nothing happened
            st.Add(UntilBeat(0.6f, 5.0f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.Innocent = false; a.Expr = Expr.Relaxed;
                    float target = leftEdge ? sc.W * 0.15f : sc.W * 0.85f;
                    if (Math.Abs(target - b.X) < 0.6f * b.Hc) target = leftEdge ? sc.W * 0.36f : sc.W * 0.64f;
                    target = NudgeTarget(sc, target, a.Y, a, 0f);
                    a.GoWalk(sc, target, Expr.Relaxed);
                    b.GazeX = Sign(a.X - b.X) * 0.7f;
                },
                delegate(float t)
                {
                    a.Expr = (t < 1.1f) ? Expr.Innocent : Expr.Relaxed;
                    b.Expr = (t < 1.0f) ? Expr.Disdain : Expr.Bored;
                }));

            return st;
        }

        // =================================================================
        //  Story C — 「滑倒 / 撞邊」: stroll → slip (or klonk into the screen
        //  edge) → flail → thud → panic check → relief / sheepish whistle →
        //  dust off → act like nothing happened.
        // =================================================================
        private static Story BuildSlip(Scene sc, List<Actor> free)
        {
            if (free.Count < 1) return null;
            Actor a = free[(int)(sc.Rand(0f, free.Count - 0.001f))];
            Actor c = null;
            if (free.Count >= 3 && Cfg.Coop > 0 && sc.Rand(0f, 1f) < 0.18f + 0.5f * Cfg.Coop / 100f)
                c = RandomOther(sc, free, a, null);

            a.Busy = true;
            a.ForceStand(); a.Innocent = false;
            a.Expr = Expr.Relaxed; a.GazeX = 0f; a.GazeY = 0f; a.GazeCX = 0f; a.GazeCY = 0f;
            if (c != null)
            {
                c.Busy = true; c.ForceStand(); c.Innocent = false;
                c.Expr = Expr.Relaxed; c.GazeX = 0f; c.GazeY = 0f; c.GazeCX = 0f; c.GazeCY = 0f;
            }

            Story st = new Story();
            st.Kind = 2;
            st.Cast.Add(a);
            if (c != null) st.Cast.Add(c);

            bool bump = sc.Rand(0f, 1f) < 0.28f;
            if (bump)
            {
                float de = Math.Min(a.X, sc.W - a.X);
                if (de > 0.22f * sc.W) bump = false;   // only bump when the edge is close
            }
            float dir;
            if (bump)
            {
                dir = (a.X < sc.W * 0.5f) ? -1f : 1f;
            }
            else
            {
                dir = (a.X < sc.W * 0.5f) ? 1f : -1f;
                if (sc.Rand(0f, 1f) < 0.35f) dir = -dir;
            }
            float walkX = bump ? (dir < 0f ? sc.W * 0.02f : sc.W * 0.98f) : a.X + dir * sc.W * 0.24f;
            walkX = Clamp(walkX, 0.06f * sc.W, 0.94f * sc.W);
            bool inSlip = false;
            bool cReacted = false;

            if (bump)
            {
                st.Add(UntilBeat(0.4f, 7.0f,
                    delegate { return a.Mode == Mode.Stand; },
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Smug; a.GazeX = -dir * 0.5f; a.GazeY = 0.05f;
                        a.GoWalk(sc, walkX, Expr.Smug);
                    },
                    delegate(float t)
                    {
                        a.GazeX = -dir * 0.55f + 0.1f * Sin(t * 2f);
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.GazeY = 0f; c.Expr = (t > 0.8f) ? Expr.Peek : Expr.Relaxed; }
                    }));
                st.Add(Timed(0.46f,
                    delegate
                    {
                        a.PlayOnce(Mode.Startle, Expr.Surprised);
                        sc.Burst(dir < 0f ? 0.025f * sc.W : 0.975f * sc.W, a.Y - 0.5f * a.Hc, 0.24f * a.Hc);
                    },
                    delegate(float t)
                    {
                        if (!inSlip && t > 0.21f && a.Mode == Mode.Stand)
                        {
                            inSlip = true;
                            a.PlayOnce(Mode.Slip, Expr.Panic);
                        }
                    }));
            }
            else
            {
                float strollDur = sc.Rand(1.55f, 2.1f);
                st.Add(Timed(strollDur,
                    delegate
                    {
                        a.ForceStand(); a.Expr = Expr.Smug; a.GazeX = dir * 0.3f; a.GazeY = -0.35f;
                        a.GoWalk(sc, walkX, Expr.Smug);
                    },
                    delegate(float t)
                    {
                        a.GazeX = dir * 0.25f + 0.12f * Sin(t * 2.1f);
                        a.GazeY = -0.32f;
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; c.Expr = (t > 0.7f) ? Expr.Peek : Expr.Relaxed; }
                    }));
                st.Add(UntilBeat(0.5f, 3.0f,
                    delegate { return a.Mode == Mode.Down; },
                    delegate { if (sc.TraceOn) Program.Trace("slip start t=" + sc.Time.ToString("0.0")); a.PlayOnce(Mode.Slip, Expr.Panic); },
                    delegate(float t)
                    {
                        if (c != null && !cReacted && t > 0.28f)
                        {
                            cReacted = true;
                            c.Facing = Sign(a.X - c.X);
                            c.PlayOnce(Mode.Startle, Expr.Surprised);
                        }
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; }
                    }));
            }

            if (bump)
            {
                st.Add(UntilBeat(0.5f, 3.0f,
                    delegate { return a.Mode == Mode.Down; },
                    null,
                    delegate(float t)
                    {
                        if (c != null && !cReacted && t > 0.15f)
                        {
                            cReacted = true;
                            c.Facing = Sign(a.X - c.X);
                            c.PlayOnce(Mode.Startle, Expr.Surprised);
                        }
                        if (c != null) { c.GazeX = Sign(a.X - c.X) * 0.85f; }
                    }));
            }

            // down, dazed → panic scan for witnesses → sheepish if seen
            st.Add(Timed(c != null ? 2.15f : 2.05f,
                delegate
                {
                    if (c != null)
                    {
                        c.Facing = Sign(a.X - c.X);
                        c.Expr = Expr.Surprised;
                    }
                },
                delegate(float t)
                {
                    if (c != null)
                    {
                        c.GazeX = Sign(a.X - c.X) * 0.85f;
                        c.Expr = (t < 0.95f) ? Expr.Surprised : Expr.Laugh;
                    }
                    if (t < 0.45f) a.Expr = Expr.Dazed;
                    else if (c != null)
                    {
                        if (t < 1.25f) { a.Expr = Expr.Panic; a.GazeX = Sign(c.X - a.X) * 0.85f; }
                        else { a.Expr = Expr.Guilty; a.GazeX = Sign(c.X - a.X) * 0.85f; a.GazeY = 0.05f; a.SweatT = 9f; }
                    }
                    else
                    {
                        a.Expr = (t < 0.45f) ? Expr.Dazed : Expr.Panic;
                        if (t > 0.45f && t < 0.95f) a.GazeX = -0.9f;
                        else if (t >= 0.95f && t < 1.4f) a.GazeX = 0.9f;
                        else if (t >= 1.4f) { a.Expr = Expr.Relaxed; a.GazeX = 0f; a.GazeY = 0f; }
                        a.GazeY = 0.05f;
                    }
                }));

            // get up
            st.Add(UntilBeat(0.65f, 2.6f,
                delegate { return a.Mode == Mode.Stand; },
                delegate { a.GetUp(c != null ? Expr.Guilty : Expr.Relaxed); },
                delegate(float t)
                {
                    a.Expr = (c != null) ? Expr.Guilty : ((t < 0.65f) ? Expr.Guilty : Expr.Relaxed);
                    if (c != null)
                    {
                        a.GazeX = Sign(c.X - a.X) * 0.85f;
                        c.GazeX = Sign(a.X - c.X) * 0.85f;
                        c.Expr = (t < 0.85f) ? Expr.Laugh : Expr.Smug;
                    }
                }));

            // sheepish whistle (seen) or relived sigh (unseen)
            if (c != null)
            {
                st.Add(Timed(1.85f,
                    delegate
                    {
                        a.ForceStand(); a.Innocent = true; a.Expr = Expr.Innocent;
                        a.GazeX = Sign(c.X - a.X) * 0.7f; a.GazeY = -0.45f;
                        c.Expr = Expr.Smug; c.GazeX = Sign(a.X - c.X) * 0.85f;
                    },
                    delegate(float t)
                    {
                        a.GazeX = (t > 1.0f) ? Sign(c.X - a.X) * 0.85f : Sign(c.X - a.X) * 0.6f;
                    }));
            }
            else
            {
                st.Add(Timed(1.2f,
                    delegate { a.Expr = Expr.Relaxed; a.GazeX = 0.4f; a.GazeY = 0f; },
                    delegate(float t)
                    {
                        a.GazeX = (t < 0.5f) ? -0.7f : 0.7f;
                        a.Expr = (t < 0.6f) ? Expr.Sleepy : Expr.Relaxed;
                    }));
            }

            // straighten up & walk off nonchalantly
            st.Add(UntilBeat(0.6f, 5.5f,
                delegate { return a.Mode == Mode.Stand; },
                delegate
                {
                    a.Innocent = false; a.Expr = Expr.Relaxed;
                    float target = a.X + dir * 2.0f * a.Hc;
                    if (target < 0.10f * sc.W || target > 0.90f * sc.W) target = a.X - dir * 2.0f * a.Hc;
                    target = Clamp(target, 0.10f * sc.W, 0.90f * sc.W);
                    target = NudgeTarget(sc, target, a.Y, a, 0f);
                    a.GoWalk(sc, target, Expr.Relaxed);
                    if (c != null) c.Expr = Expr.Smug;
                },
                delegate(float t)
                {
                    a.Expr = (t < 0.9f && c != null) ? Expr.Innocent : Expr.Relaxed;
                    if (c != null)
                    {
                        c.GazeX = Sign(a.X - c.X) * 0.85f;
                        c.Expr = (t > 1.2f) ? Expr.Laugh : Expr.Smug;
                    }
                }));

            return st;
        }
    }
}
