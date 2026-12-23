using System;
using System.Collections.Generic;
using System.Windows.Media.Media3D;

namespace StarWars
{
    public sealed class Ship
    {
        public int Index, Team, Type;
        public bool Alive;
        public Vector3D Pos, Vel, Fwd;
        public double Bank;                 // visual roll, radians
        public double HP, Shield, MaxHP, MaxShield;
        public double ShieldDelay, Invuln, FireTimer, StateTimer, RespawnTimer, TargetTimer;
        public int State;                   // 0 = attack / pursue, 1 = break off
        public Vector3D BreakDir;
        public int Target;
        public double JinkPhase, JinkAmp, EngineLoad, HitGlow, SpawnAge, Age;
        public int Kills, Deaths;
        public int GunSide;
    }

    public sealed class Bolt
    {
        public int Team, Owner, Kind;
        public Vector3D Pos, Dir;
        public double Speed, Age, Life, Length, Thickness, Damage;
    }

    public sealed class SimEvent
    {
        public int Kind;          // 0 shield hit, 1 hull hit, 2 kill, 3 spawn, 4 shield break
        public int Ship, Other;
        public Vector3D Pos, Dir, Local;
        public double Value, Value2;
        public int Team, Type;
    }

    // -------------------------------------------------------------------------
    //  Pure gameplay simulation: steering / inertia, banking, AI target
    //  selection, attack runs, break-offs and re-engagement, lead shooting,
    //  local shield hits, damage, death and respawn.  No WPF visuals here so
    //  /sim can hammer it headlessly.
    // -------------------------------------------------------------------------
    public sealed class Simulation
    {
        public const int EvShieldHit = 0, EvHullHit = 1, EvKill = 2, EvSpawn = 3, EvShieldBreak = 4;

        private static readonly Vector3D WorldUp = new Vector3D(0, 1, 0);
        private static readonly Vector3D ArenaCenter = new Vector3D(0, 0, -5);

        public static readonly double[] BaseSpeed = { 44.0, 33.0, 21.0 };
        public static readonly double[] TurnRate = { 2.05, 1.35, 0.62 };
        public static readonly double[] AccelRate = { 2.8, 2.0, 1.05 };
        public static readonly double[] HitRadius = { 2.9, 4.1, 6.3 };
        public static readonly double[] MaxHPArr = { 44.0, 76.0, 180.0 };
        public static readonly double[] MaxShieldArr = { 30.0, 48.0, 95.0 };
        public static readonly double[] ShieldRegen = { 7.0, 8.0, 10.0 };
        public static readonly double[] BoltSpeed = { 215.0, 185.0, 155.0 };
        public static readonly double[] BoltDamage = { 8.5, 7.0, 32.0 };   // medium fires two barrels
        public static readonly double[] FireBase = { 0.36, 0.56, 1.05 };
        public static readonly double[] BreakDist = { 24.0, 32.0, 44.0 };
        public static readonly double[] MaxRange = { 100.0, 130.0, 165.0 };
        public static readonly double[] AttackMin = { 2.7, 3.4, 4.8 };
        public static readonly double[] AttackMax = { 4.4, 5.2, 7.2 };
        public static readonly double[] BreakMin = { 1.4, 1.4, 1.8 };
        public static readonly double[] BreakMax = { 2.2, 2.1, 2.8 };
        public static readonly double[] JinkAmp = { 6.5, 4.5, 2.2 };
        public static readonly double[] BoltLength = { 4.6, 5.6, 8.6 };
        public static readonly double[] BoltThickness = { 0.30, 0.36, 0.66 };
        public static readonly double[] SpreadRad = { 0.030, 0.022, 0.014 };

        // muzzle offsets in ship-local space (x = forward, y = up, z = right)
        private static readonly Point3D[][] Muzzles = new Point3D[][] {
            new Point3D[] { new Point3D(3.98, -0.32, 0.52), new Point3D(3.98, -0.32, -0.52) },
            new Point3D[] { new Point3D(4.80, -0.42, 0.92), new Point3D(4.80, -0.42, -0.92) },
            new Point3D[] { new Point3D(11.90, -1.55, 2.25), new Point3D(11.90, -1.55, -2.25) }
        };
        private static readonly Point3D[][] MuzzlesRed = new Point3D[][] {
            new Point3D[] { new Point3D(3.96, -0.29, 0.52), new Point3D(3.96, -0.29, -0.52) },
            new Point3D[] { new Point3D(5.00, -0.48, 1.00), new Point3D(5.00, -0.48, -1.00) },
            new Point3D[] { new Point3D(12.78, 0.45, 0.0), new Point3D(12.78, 0.45, 0.0) }
        };

        // lower = preferred target class (class affinity), keeps fights varied
        private static readonly double[][] Pref = new double[][] {
            new double[] { -12, 0, 16 },
            new double[] { 4, -8, 4 },
            new double[] { 18, 4, -12 }
        };

        public readonly Config Cfg;
        public readonly Rng Rng;
        public readonly List<Ship> Ships = new List<Ship>();
        public readonly List<Bolt> Bolts = new List<Bolt>();
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly double ArenaRx = 68.0;
        public readonly double ArenaRy = 34.0;
        public readonly double ArenaRz;
        public readonly int MaxBolts;
        public double Time;

        public int ShotsFired, ShotsHit, KillsBlue, KillsRed, Respawns, ShieldHits, HullHits, ShieldBreaks;
        public double DamageBlue, DamageRed;

        public Simulation(Config cfg, int seed)
        {
            Cfg = cfg;
            Rng = new Rng(seed);
            ArenaRz = 38.0 + 57.0 * cfg.DepthFactor;   // depth=0 -> thin plane, 100 -> deep arena
            int cap = 40 + cfg.Ships * 2 + (int)(cfg.Fire * 0.8);
            if (cap > 180) cap = 180;
            if (cap < 24) cap = 24;
            MaxBolts = cap;
            BuildShips();
            InitBattle();
        }

        private void BuildShips()
        {
            int n = Cfg.PerTeam;
            int heavy = (int)Math.Round(n * 0.22);
            if (heavy < 1) heavy = 1;
            int light = (int)Math.Round(n * 0.45);
            if (light < 1) light = 1;
            int med = n - light - heavy;
            if (med < 1)
            {
                med = 1;
                if (light > 1) light = n - heavy - 1;
                else heavy = n - light - 1;
            }
            for (int team = 0; team < 2; team++)
            {
                for (int k = 0; k < light; k++) AddShip(team, 0);
                for (int k = 0; k < med; k++) AddShip(team, 1);
                for (int k = 0; k < heavy; k++) AddShip(team, 2);
            }
        }

        private void AddShip(int team, int type)
        {
            Ship s = new Ship();
            s.Index = Ships.Count;
            s.Team = team;
            s.Type = type;
            s.MaxHP = MaxHPArr[type];
            s.MaxShield = MaxShieldArr[type];
            s.HP = s.MaxHP;
            s.Shield = s.MaxShield;
            s.Invuln = 0;
            s.EngineLoad = 0.7;
            s.JinkPhase = Rng.Range(0, 6.2832);
            s.JinkAmp = JinkAmp[type];
            s.Target = -1;
            s.State = 0;
            s.GunSide = Rng.Int(2);
            Ships.Add(s);
        }

        // Each pair starts in its own sector around the arena so the battle is
        // spread across depth instead of one central furball.
        private void InitBattle()
        {
            int n = Cfg.PerTeam;
            int[] perTeam = new int[2];
            for (int i = 0; i < Ships.Count; i++) perTeam[Ships[i].Team]++;
            // ships are grouped by team, ordered light..heavy; pair k-th of each team
            for (int k = 0; k < n; k++)
            {
                double ang = k * (2.0 * Math.PI / Math.Max(1, n)) + 0.55 + Rng.Range(-0.18, 0.18);
                double rad = Rng.Range(0.42, 0.86);
                double cx = ArenaRx * rad * Math.Cos(ang);
                double cz = ArenaCenter.Z + ArenaRz * rad * Math.Sin(ang);
                double cy = Rng.Range(-ArenaRy * 0.55, ArenaRy * 0.55);
                Vector3D tang = new Vector3D(-Math.Sin(ang), 0, Math.Cos(ang));
                Vector3D cc = new Vector3D(cx, cy, cz);
                for (int team = 0; team < 2; team++)
                {
                    int idx = team == 0 ? k : n + k;
                    if (idx >= Ships.Count) continue;
                    Ship s = Ships[idx];
                    int sign = team == 0 ? -1 : 1;
                    Vector3D pos = cc + tang * (sign * Rng.Range(12.0, 17.0))
                        + new Vector3D(Rng.Range(-3.5, 3.5), Rng.Range(-5.0, 5.0), Rng.Range(-3.5, 3.5));
                    ClampPoint(ref pos);
                    s.Pos = pos;
                    Vector3D fwd = tang * (-sign * 1.0)
                        + new Vector3D(Rng.Range(-0.28, 0.28), Rng.Range(-0.16, 0.16), Rng.Range(-0.28, 0.28));
                    s.Fwd = GeoMath.Norm(fwd);
                    s.Vel = s.Fwd * (BaseSpeed[s.Type] * 0.72);
                    s.Alive = true;
                    s.State = 0;
                    s.StateTimer = Rng.Range(1.9, 4.4);
                    s.Target = -1;
                    s.TargetTimer = 0;
                    s.FireTimer = Rng.Range(0.35, 1.2);
                    s.Age = 0;
                    s.SpawnAge = 1.0;
                    s.Bank = 0;
                    s.HitGlow = 0;
                }
            }
            // safety: anything not placed (odd cases) -> random spot
            for (int i = 0; i < Ships.Count; i++)
            {
                Ship s = Ships[i];
                if (!s.Alive)
                {
                    s.Alive = true;
                    s.Pos = new Vector3D(Rng.Range(-40, 40), Rng.Range(-15, 15), Rng.Range(-30, 30));
                    s.Fwd = new Vector3D(s.Team == 0 ? 1 : -1, 0, 0);
                    s.Vel = s.Fwd * BaseSpeed[s.Type] * 0.7;
                    s.StateTimer = Rng.Range(2, 4);
                    s.FireTimer = Rng.Range(0.4, 1.2);
                }
            }
        }

        public void Update(double realDt)
        {
            double dt = realDt * Cfg.Pace;
            if (dt <= 0) return;
            if (dt > 0.1) dt = 0.1;
            Time += dt;
            Events.Clear();

            // 1. flight, AI, firing
            for (int i = 0; i < Ships.Count; i++)
            {
                Ship s = Ships[i];
                if (!s.Alive)
                {
                    s.RespawnTimer -= dt;
                    if (s.RespawnTimer <= 0) Respawn(s);
                    continue;
                }
                StepShip(s, dt);
            }

            // 2. bolts + hit tests
            StepBolts(dt);
        }

        private void StepShip(Ship s, double dt)
        {
            s.Age += dt;
            s.Invuln -= dt; if (s.Invuln < 0) s.Invuln = 0;
            s.ShieldDelay -= dt;
            s.HitGlow -= dt * 2.6; if (s.HitGlow < 0) s.HitGlow = 0;
            s.TargetTimer -= dt;
            s.StateTimer -= dt;
            s.FireTimer -= dt;

            if (s.ShieldDelay <= 0 && s.Shield < s.MaxShield)
                s.Shield = Math.Min(s.MaxShield, s.Shield + ShieldRegen[s.Type] * dt);

            if (s.Target < 0 || s.Target >= Ships.Count || !Ships[s.Target].Alive || Ships[s.Target].Team == s.Team || s.TargetTimer <= 0)
                PickTarget(s);

            Ship tgt = (s.Target >= 0 && s.Target < Ships.Count) ? Ships[s.Target] : null;
            if (tgt != null && !tgt.Alive) tgt = null;
            double dist = 1e9;
            if (tgt != null) dist = (tgt.Pos - s.Pos).Length;

            // ---- state transitions: attack run <-> break off / re-engage ----
            if (s.State == 0)
            {
                bool low = s.Shield <= 0.01 && s.HP < s.MaxHP * 0.42;
                if (tgt == null || dist < BreakDist[s.Type] || s.StateTimer <= 0 || low || s.Age > 30 && s.StateTimer < 0.5)
                    EnterBreak(s, tgt);
            }
            else if (s.State == 1)
            {
                if (s.StateTimer <= 0)
                {
                    s.State = 0;
                    s.StateTimer = Rng.Range(AttackMin[s.Type], AttackMax[s.Type]);
                    s.TargetTimer = 0;
                    PickTarget(s);
                    tgt = (s.Target >= 0 && s.Target < Ships.Count) ? Ships[s.Target] : null;
                    dist = tgt != null ? (tgt.Pos - s.Pos).Length : 1e9;
                }
            }

            // ---- desired direction ----
            Vector3D desired;
            double angleOff = 0;
            if (s.State == 0 && tgt != null)
            {
                double tof = dist / BoltSpeed[s.Type];
                if (tof > 1.4) tof = 1.4;
                Vector3D lead = tgt.Pos + tgt.Vel * (tof * 0.82);
                desired = lead - s.Pos;
                Vector3D right = Vector3D.CrossProduct(s.Fwd, WorldUp);
                if (right.LengthSquared < 1e-5) right = new Vector3D(0, 0, 1);
                right.Normalize();
                double j = Math.Sin(s.JinkPhase + Time * (1.0 + 0.12 * s.Type)) * s.JinkAmp;
                desired += right * j;
                desired.Y += Math.Sin(s.JinkPhase * 1.7 + Time * 1.3) * s.JinkAmp * 0.35;
            }
            else if (s.State == 1)
            {
                desired = s.BreakDir;
                Vector3D inward = ArenaCenter - s.Pos;
                if (inward.LengthSquared > 1e-6) { inward.Normalize(); desired += inward * 0.30; }
            }
            else
            {
                desired = s.Fwd;
            }

            // ---- soft separation from other ships ----
            for (int j = 0; j < Ships.Count; j++)
            {
                if (j == s.Index) continue;
                Ship o = Ships[j];
                if (!o.Alive) continue;
                Vector3D d = s.Pos - o.Pos;
                double dd = d.LengthSquared;
                if (dd < 121.0 && dd > 1e-6)
                {
                    double dl = Math.Sqrt(dd);
                    desired += d * ((11.0 - dl) / dl * 0.55);
                }
            }

            // ---- soft ellipsoid boundary (keeps the fight in frame) ----
            double ex = s.Pos.X / ArenaRx, ey = s.Pos.Y / ArenaRy, ez = (s.Pos.Z - ArenaCenter.Z) / ArenaRz;
            double e = ex * ex + ey * ey + ez * ez;
            if (e > 0.70)
            {
                Vector3D inward = ArenaCenter - s.Pos;
                if (inward.LengthSquared > 1e-6) { inward.Normalize(); desired += inward * ((e - 0.70) * 5.0); }
            }
            // Wingmen loosely escort the nearest lower-index friendly ship.
            // The leader still chooses targets and flies the attack run; its
            // wingmen keep a staggered trail until they close on an enemy.
            if (s.State == 0 && tgt != null && dist > 26.0)
            {
                Ship leader = null;
                double leaderDist = 1e18;
                for (int wi = 0; wi < Ships.Count; wi++)
                {
                    Ship candidate = Ships[wi];
                    if (!candidate.Alive || candidate.Team != s.Team || candidate.Index >= s.Index) continue;
                    double ld = (candidate.Pos - s.Pos).LengthSquared;
                    if (ld < leaderDist) { leaderDist = ld; leader = candidate; }
                }
                if (leader != null && leaderDist < 3600.0)
                {
                    Vector3D wingRight = Vector3D.CrossProduct(leader.Fwd, WorldUp);
                    if (wingRight.LengthSquared < 1e-6) wingRight = new Vector3D(0, 0, 1);
                    wingRight.Normalize();
                    double slot = ((s.Index % 3) - 1) * 8.5;
                    Vector3D slotPoint = leader.Pos - leader.Fwd * 15.0 + wingRight * slot;
                    Vector3D formation = slotPoint - s.Pos;
                    desired += formation * 0.16;
                }
            }

            if (desired.LengthSquared < 1e-8) desired = s.Fwd;
            desired.Normalize();
            // keep dogfights readable: cap the climb/dive component
            if (desired.Y > 0.52) desired.Y = 0.52;
            else if (desired.Y < -0.52) desired.Y = -0.52;
            desired.Normalize();

            // ---- turn toward desired with class turn rate ----
            angleOff = Math.Acos(ClampD(Vector3D.DotProduct(s.Fwd, desired), -1, 1));
            Vector3D axis = Vector3D.CrossProduct(s.Fwd, desired);
            double maxTurn = TurnRate[s.Type] * dt;
            double turnApplied = Math.Min(angleOff, maxTurn);
            if (turnApplied > 1e-6)
            {
                if (axis.LengthSquared < 1e-8) axis = new Vector3D(0, 1, 0);
                else axis.Normalize();
                s.Fwd = RotateAround(s.Fwd, axis, turnApplied);
                s.Fwd.Normalize();
            }

            // ---- banking: roll into the turn ----
            double sideSign = 0;
            if (angleOff > 1e-4)
            {
                Vector3D rightNow = Vector3D.CrossProduct(s.Fwd, WorldUp);
                if (rightNow.LengthSquared > 1e-6)
                {
                    rightNow.Normalize();
                    sideSign = Vector3D.DotProduct(desired, rightNow) / Math.Max(0.12, angleOff);
                    if (sideSign > 1) sideSign = 1;
                    if (sideSign < -1) sideSign = -1;
                }
            }
            double bankTarget = sideSign * 0.95 * Math.Min(1.0, angleOff / 0.70);
            s.Bank += (bankTarget - s.Bank) * Math.Min(1.0, 4.2 * dt);
            if (s.Bank > 1.05) s.Bank = 1.05;
            if (s.Bank < -1.05) s.Bank = -1.05;

            // ---- inertia: velocity chases the nose, never snaps ----
            double speedTarget = BaseSpeed[s.Type] * (s.State == 1 ? 1.26 : 1.0);
            double k = 1.0 - Math.Exp(-AccelRate[s.Type] * dt);
            s.Vel += (s.Fwd * speedTarget - s.Vel) * k;
            s.Pos += s.Vel * dt;

            // engine load drives plume/glow brightness (throttle, accel, break burn)
            double sp = s.Vel.Length / BaseSpeed[s.Type];
            double loadT = 0.52 + 0.48 * Math.Min(1.25, sp) + (s.State == 1 ? 0.18 : 0.0) + 0.10 * Math.Min(1.0, angleOff / 0.6);
            if (loadT > 1.45) loadT = 1.45;
            s.EngineLoad += (loadT - s.EngineLoad) * Math.Min(1.0, 3.5 * dt);

            ClampToArena(s);

            if (s.State == 0 && tgt != null && Cfg.Fire > 0) TryFire(s, tgt, dist);
        }

        private void EnterBreak(Ship s, Ship tgt)
        {
            Vector3D away;
            if (tgt != null) away = s.Pos - tgt.Pos;
            else away = s.Vel;
            if (away.LengthSquared < 1e-6) away = s.Fwd;
            away.Normalize();
            Vector3D right = Vector3D.CrossProduct(s.Fwd, WorldUp);
            if (right.LengthSquared < 1e-6) right = new Vector3D(1, 0, 0);
            right.Normalize();
            double side = Rng.Chance(0.5) ? 1 : -1;
            Vector3D dir = away * 0.62 + right * (side * 0.72) + WorldUp * Rng.Range(-0.15, 0.35);
            s.BreakDir = GeoMath.Norm(dir);
            s.State = 1;
            s.StateTimer = Rng.Range(BreakMin[s.Type], BreakMax[s.Type]);
        }

        private void PickTarget(Ship s)
        {
            int[] attackers = new int[Ships.Count];
            for (int j = 0; j < Ships.Count; j++)
            {
                Ship o = Ships[j];
                if (o.Alive && o.Team == s.Team && o.Target >= 0 && o.Target < Ships.Count && o.Target != s.Index)
                    attackers[o.Target]++;
            }
            double best = 1e18;
            int bestI = -1;
            for (int j = 0; j < Ships.Count; j++)
            {
                Ship o = Ships[j];
                if (!o.Alive || o.Team == s.Team || j == s.Index) continue;
                double dist = (o.Pos - s.Pos).Length;
                double score = dist;
                score += attackers[j] * 22.0;
                score += Pref[s.Type][o.Type];
                if (o.Invuln > 0.5) score += 90.0;
                if (j == s.Target) score -= 16.0;
                if (o.Shield <= 0.01) score -= 12.0;
                if (o.HP < o.MaxHP * 0.35) score -= 8.0;
                score += Rng.Range(0.0, 12.0);
                if (score < best) { best = score; bestI = j; }
            }
            s.Target = bestI;
            s.TargetTimer = Rng.Range(4.0, 8.0);
            if (s.Target >= 0) s.JinkPhase = Rng.Range(0, 6.2832);
        }

        private void TryFire(Ship s, Ship tgt, double dist)
        {
            if (s.FireTimer > 0) return;
            if (tgt == null || !tgt.Alive || tgt.Invuln > 0.2) return;
            if (dist > MaxRange[s.Type]) return;
            if (Bolts.Count >= MaxBolts) { s.FireTimer = 0.06; return; }

            Vector3D right = Vector3D.CrossProduct(s.Fwd, WorldUp);
            if (right.LengthSquared < 1e-6) right = new Vector3D(0, 0, 1);
            right.Normalize();
            Vector3D up = Vector3D.CrossProduct(right, s.Fwd);
            up.Normalize();

            double bs = BoltSpeed[s.Type];
            double tof = dist / bs;
            if (tof > 1.35) tof = 1.35;
            Vector3D lead = tgt.Pos + tgt.Vel * (tof * 0.86);

            Point3D[] mz = s.Team == 0 ? Muzzles[s.Type] : MuzzlesRed[s.Type];
            int[] use;
            if (s.Type == 1)
            {
                use = new int[] { 0, 1 };                 // twin cannons fire together
            }
            else
            {
                use = new int[] { s.GunSide };
                s.GunSide = 1 - s.GunSide;
            }

            int fired = 0;
            for (int m = 0; m < use.Length; m++)
            {
                Point3D l = mz[use[m]];
                Vector3D muzzle = s.Pos + s.Fwd * l.X + up * l.Y + right * l.Z;
                Vector3D dir = lead - muzzle;
                if (dir.LengthSquared < 1e-6) continue;
                dir.Normalize();
                if (Vector3D.DotProduct(s.Fwd, dir) < 0.86) continue;
                dir = SpreadDir(dir, SpreadRad[s.Type], right, up);

                Bolt b = new Bolt();
                b.Team = s.Team; b.Owner = s.Index; b.Kind = s.Type;
                b.Pos = muzzle; b.Dir = dir;
                b.Speed = bs;
                b.Life = (MaxRange[s.Type] + 25.0) / bs;
                b.Length = BoltLength[s.Type];
                b.Thickness = BoltThickness[s.Type];
                b.Damage = BoltDamage[s.Type];
                b.Age = 0;
                Bolts.Add(b);
                fired++;
                ShotsFired++;
            }
            if (fired > 0)
            {
                s.FireTimer = FireBase[s.Type] * (1.55 - 1.1 * Cfg.FireFactor) * Rng.Range(0.86, 1.18);
            }
            else
            {
                s.FireTimer = 0.10;
            }
        }

        private Vector3D SpreadDir(Vector3D dir, double spread, Vector3D right, Vector3D up)
        {
            double a = Rng.Range(-spread, spread);
            double b = Rng.Range(-spread, spread) * 0.7;
            Vector3D u = Vector3D.CrossProduct(dir, WorldUp);
            if (u.LengthSquared < 1e-6) u = right;
            u.Normalize();
            Vector3D v = Vector3D.CrossProduct(u, dir);   // roughly "up" relative to dir
            v.Normalize();
            Vector3D d = dir + u * Math.Tan(a) + v * Math.Tan(b);
            d.Normalize();
            return d;
        }

        private void StepBolts(double dt)
        {
            for (int bi = Bolts.Count - 1; bi >= 0; bi--)
            {
                Bolt b = Bolts[bi];
                b.Age += dt;
                Vector3D old = b.Pos;
                Vector3D move = b.Dir * (b.Speed * dt);
                Vector3D now = old + move;
                b.Pos = now;
                bool dead = b.Age >= b.Life;

                if (!dead)
                {
                    double moveLen2 = move.LengthSquared;
                    for (int si = 0; si < Ships.Count; si++)
                    {
                        Ship s = Ships[si];
                        if (!s.Alive || s.Team == b.Team || s.Invuln > 0.25) continue;
                        double r = HitRadius[s.Type];
                        Vector3D rel = s.Pos - old;
                        double t = moveLen2 > 1e-9 ? Vector3D.DotProduct(rel, move) / moveLen2 : 0;
                        if (t < 0) t = 0; else if (t > 1) t = 1;
                        Vector3D closest = old + move * t;
                        Vector3D diff = closest - s.Pos;
                        if (diff.LengthSquared > r * r) continue;

                        Vector3D local = closest - s.Pos;
                        ApplyHit(s, b, closest, local);
                        dead = true;
                        break;
                    }
                }
                if (dead) Bolts.RemoveAt(bi);
            }
        }

        private void ApplyHit(Ship s, Bolt b, Vector3D hitPos, Vector3D local)
        {
            ShotsHit++;
            if (b.Team == 0) DamageBlue += b.Damage; else DamageRed += b.Damage;
            s.ShieldDelay = 2.6;
            s.HitGlow = 1.0;
            double remaining = b.Damage;

            if (s.Shield > 0)
            {
                double absorbed = Math.Min(s.Shield, remaining);
                s.Shield -= absorbed;
                remaining -= absorbed;
                ShieldHits++;
                SimEvent ev = new SimEvent();
                ev.Kind = EvShieldHit; ev.Ship = s.Index; ev.Other = b.Owner;
                ev.Pos = hitPos; ev.Local = local; ev.Dir = b.Dir;
                ev.Value = absorbed; ev.Team = s.Team; ev.Type = s.Type;
                Events.Add(ev);
                if (s.Shield <= 0.001)
                {
                    s.Shield = 0;
                    ShieldBreaks++;
                    SimEvent sb = new SimEvent();
                    sb.Kind = EvShieldBreak; sb.Ship = s.Index; sb.Other = b.Owner;
                    sb.Pos = hitPos; sb.Local = local; sb.Dir = b.Dir;
                    sb.Team = s.Team; sb.Type = s.Type;
                    Events.Add(sb);
                }
            }
            if (remaining > 0.01)
            {
                s.HP -= remaining;
                HullHits++;
                SimEvent ev = new SimEvent();
                ev.Kind = EvHullHit; ev.Ship = s.Index; ev.Other = b.Owner;
                ev.Pos = hitPos; ev.Local = local; ev.Dir = b.Dir;
                ev.Value = remaining; ev.Team = s.Team; ev.Type = s.Type;
                Events.Add(ev);
            }
            if (s.HP <= 0)
            {
                s.HP = 0;
                Kill(s, b.Owner);
            }
        }

        private void Kill(Ship s, int killer)
        {
            if (!s.Alive) return;
            s.Alive = false;
            s.Deaths++;
            s.RespawnTimer = Rng.Range(2.2, 3.4) * (s.Type == 2 ? 1.35 : 1.0);
            s.EngineLoad = 0;
            if (killer >= 0 && killer < Ships.Count) Ships[killer].Kills++;
            if (s.Team == 0) KillsRed++; else KillsBlue++;
            SimEvent ev = new SimEvent();
            ev.Kind = EvKill; ev.Ship = s.Index; ev.Other = killer;
            ev.Pos = s.Pos; ev.Dir = s.Fwd; ev.Team = s.Team; ev.Type = s.Type;
            ev.Value = s.Vel.Length;
            Events.Add(ev);
        }

        private void Respawn(Ship s)
        {
            double sign = s.Team == 0 ? -1 : 1;
            Vector3D pos = ArenaCenter;
            for (int tries = 0; tries < 12; tries++)
            {
                Vector3D cand = new Vector3D(
                    sign * Rng.Range(ArenaRx * 0.42, ArenaRx * 0.92),
                    Rng.Range(-ArenaRy * 0.72, ArenaRy * 0.72),
                    ArenaCenter.Z + Rng.Range(-0.85, 0.85) * ArenaRz);
                bool ok = true;
                for (int j = 0; j < Ships.Count; j++)
                {
                    if (j == s.Index || !Ships[j].Alive) continue;
                    if ((Ships[j].Pos - cand).LengthSquared < 17 * 17) { ok = false; break; }
                }
                if (ok) { pos = cand; break; }
            }
            s.Pos = pos;
            s.Alive = true;
            s.HP = s.MaxHP;
            s.Shield = s.MaxShield;
            s.ShieldDelay = 0;
            s.Invuln = 1.8;
            s.Bank = 0;
            s.State = 0;
            s.StateTimer = Rng.Range(AttackMin[s.Type], AttackMax[s.Type]) * 0.7;
            s.Target = -1;
            s.TargetTimer = 0;
            s.FireTimer = Rng.Range(0.5, 1.4);
            s.RespawnTimer = 0;
            s.Age = 0;
            s.SpawnAge = 0;
            s.EngineLoad = 0.7;
            s.HitGlow = 0;
            s.JinkPhase = Rng.Range(0, 6.2832);
            Vector3D aim = new Vector3D(-sign * Rng.Range(0.55, 1.0), Rng.Range(-0.24, 0.24), Rng.Range(-0.5, 0.5));
            s.Fwd = GeoMath.Norm(aim);
            s.Vel = s.Fwd * (BaseSpeed[s.Type] * 0.72);
            Respawns++;
            SimEvent ev = new SimEvent();
            ev.Kind = EvSpawn; ev.Ship = s.Index; ev.Pos = s.Pos; ev.Team = s.Team; ev.Type = s.Type;
            Events.Add(ev);
        }

        private void ClampPoint(ref Vector3D p)
        {
            double ex = p.X / (ArenaRx * 0.96), ey = p.Y / (ArenaRy * 0.98), ez = (p.Z - ArenaCenter.Z) / (ArenaRz * 0.96);
            double e = ex * ex + ey * ey + ez * ez;
            if (e > 1.0)
            {
                double f = 1.0 / Math.Sqrt(e);
                p = new Vector3D(p.X * f, p.Y * f, ArenaCenter.Z + (p.Z - ArenaCenter.Z) * f);
            }
        }

        private void ClampToArena(Ship s)
        {
            double ex = s.Pos.X / (ArenaRx * 1.06), ey = s.Pos.Y / (ArenaRy * 1.10), ez = (s.Pos.Z - ArenaCenter.Z) / (ArenaRz * 1.04);
            double e = ex * ex + ey * ey + ez * ez;
            if (e > 1.0)
            {
                double f = 1.0 / Math.Sqrt(e);
                s.Pos = new Vector3D(s.Pos.X * f, s.Pos.Y * f, ArenaCenter.Z + (s.Pos.Z - ArenaCenter.Z) * f);
                double outward = Vector3D.DotProduct(s.Vel, new Vector3D(s.Pos.X, s.Pos.Y, s.Pos.Z - ArenaCenter.Z));
                if (outward > 0) s.Vel -= new Vector3D(s.Pos.X, s.Pos.Y, s.Pos.Z - ArenaCenter.Z) * (outward / Math.Max(1.0, (s.Pos - ArenaCenter).LengthSquared) * 0.8);
            }
        }

        public static double ClampD(double v, double a, double b)
        {
            if (v < a) return a;
            if (v > b) return b;
            return v;
        }

        public static Vector3D RotateAround(Vector3D v, Vector3D axis, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            double d = Vector3D.DotProduct(axis, v);
            Vector3D cross = Vector3D.CrossProduct(axis, v);
            return v * c + cross * s + axis * (d * (1 - c));
        }

        // ---- diagnostics used by /sim --------------------------------------
        public string Dossier()
        {
            int blue = 0, red = 0, attack = 0, brk = 0;
            int distinctTargets = 0;
            int[] atk = new int[Ships.Count];
            Vector3D mean = new Vector3D(0, 0, 0);
            int alive = 0;
            for (int i = 0; i < Ships.Count; i++)
            {
                Ship s = Ships[i];
                if (!s.Alive) continue;
                alive++;
                if (s.Team == 0) blue++; else red++;
                if (s.State == 0) attack++; else brk++;
                if (s.Target >= 0 && s.Target < Ships.Count && Ships[s.Target].Alive) { atk[s.Target]++; }
                mean += s.Pos;
            }
            int maxAtk = 0;
            for (int i = 0; i < Ships.Count; i++)
            {
                if (atk[i] > 0) distinctTargets++;
                if (atk[i] > maxAtk) maxAtk = atk[i];
            }
            if (alive > 0) mean = mean / alive;
            double spread = 0;
            for (int i = 0; i < Ships.Count; i++)
            {
                if (!Ships[i].Alive) continue;
                spread += (Ships[i].Pos - mean).LengthSquared;
            }
            spread = alive > 1 ? Math.Sqrt(spread / (alive - 1)) : 0;
            int blueKills = 0, redKills = 0;
            for (int i = 0; i < Ships.Count; i++) { if (Ships[i].Team == 0) blueKills += Ships[i].Kills; else redKills += Ships[i].Kills; }
            return string.Format("alive={0} (B{1}/R{2}) attack={3} break={4} targetSpread={5} maxOnOne={6} rmsSpread={7:0.0} bolts={8} kills B{9}/R{10} respawns={11}",
                alive, blue, red, attack, brk, distinctTargets, maxAtk, spread, Bolts.Count, blueKills, redKills, Respawns);
        }
    }
}
