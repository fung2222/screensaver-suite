using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using SaverSuite;

namespace StarWars
{
    // -------------------------------------------------------------------------
    //  Configuration: read from the shared SuiteSettings store (stable id
    //  "starwars").  Every value is clamped exactly as the manifest advertises.
    //  STARWARS_TEST_OVERRIDE="ships=24;fire=100" is a test-only hook that
    //  layers values on top of the stored settings so parameter sweeps can be
    //  rendered without touching the user's settings.xml.
    // -------------------------------------------------------------------------
    public sealed class Config
    {
        public int Ships;          // 6..24 total, split evenly between teams
        public double Pace;        // 0.4..1.4 battle rhythm multiplier
        public int Fire;           // 0..100
        public int CameraDrift;    // 0..100
        public int StarDensity;    // 0..100
        public int EngineGlow;     // 0..100
        public int Explosion;      // 0..100
        public int Nebula;         // 0..100
        public int Depth;          // 0..100
        public int Bloom;          // 0..100

        public int PerTeam { get { return Ships / 2; } }
        public double FireFactor { get { return Fire / 100.0; } }
        public double PaceFactor { get { return Pace; } }
        public double DepthFactor { get { return Depth / 100.0; } }
        public double BloomFactor { get { return Bloom / 100.0; } }
        public double NebulaFactor { get { return Nebula / 100.0; } }
        public double GlowFactor { get { return EngineGlow / 100.0; } }
        public double ExplosionFactor { get { return Explosion / 100.0; } }
        public double StarFactor { get { return StarDensity / 100.0; } }
        public double DriftFactor { get { return CameraDrift / 100.0; } }

        public static Config Load()
        {
            Dictionary<string, string> values = SuiteSettings.GetThemeValues("starwars");
            string ov = Environment.GetEnvironmentVariable("STARWARS_TEST_OVERRIDE");
            if (!string.IsNullOrEmpty(ov))
            {
                if (values == null) values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] parts = ov.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    int eq = parts[i].IndexOf('=');
                    if (eq <= 0) continue;
                    string k = parts[i].Substring(0, eq).Trim();
                    string v = parts[i].Substring(eq + 1).Trim();
                    if (k.Length > 0) values[k] = v;
                }
            }
            Config c = new Config();
            c.Ships = SuiteSettings.GetInt(values, "ships", 18, 6, 24);
            c.Ships = (c.Ships / 2) * 2;              // two equal teams
            if (c.Ships < 6) c.Ships = 6;
            c.Pace = SuiteSettings.GetDouble(values, "pace", 0.75, 0.4, 1.4);
            c.Fire = SuiteSettings.GetInt(values, "fire", 45, 0, 100);
            c.CameraDrift = SuiteSettings.GetInt(values, "cameraDrift", 30, 0, 100);
            c.StarDensity = SuiteSettings.GetInt(values, "starDensity", 35, 0, 100);
            c.EngineGlow = SuiteSettings.GetInt(values, "engineGlow", 55, 0, 100);
            c.Explosion = SuiteSettings.GetInt(values, "explosion", 45, 0, 100);
            c.Nebula = SuiteSettings.GetInt(values, "nebula", 30, 0, 100);
            c.Depth = SuiteSettings.GetInt(values, "depth", 60, 0, 100);
            c.Bloom = SuiteSettings.GetInt(values, "bloom", 30, 0, 100);
            return c;
        }

        public string Describe()
        {
            return string.Format("ships={0} pace={1:0.00} fire={2} cameraDrift={3} starDensity={4} engineGlow={5} explosion={6} nebula={7} depth={8} bloom={9}",
                Ships, Pace, Fire, CameraDrift, StarDensity, EngineGlow, Explosion, Nebula, Depth, Bloom);
        }
    }

    // Deterministic xorshift RNG (same seed => same battle on every run).
    public sealed class Rng
    {
        private uint s;
        public Rng(int seed)
        {
            s = (uint)seed;
            if (s == 0) s = 0x9E3779B9u;
            for (int i = 0; i < 8; i++) NextU();
        }
        public uint NextU()
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            return s;
        }
        public double Next01() { return (NextU() & 0xFFFFFF) / 16777216.0; }
        public double Range(double a, double b) { return a + (b - a) * Next01(); }
        public int Int(int max) { if (max <= 1) return 0; return (int)(NextU() % (uint)max); }
        public bool Chance(double p) { return Next01() < p; }
    }

    // -------------------------------------------------------------------------
    //  Small 3D math / geometry helpers used by the procedural ship models.
    // -------------------------------------------------------------------------
    public static class GeoMath
    {
        public static Vector3D V(Point3D p) { return new Vector3D(p.X, p.Y, p.Z); }
        public static Point3D P(Vector3D v) { return new Point3D(v.X, v.Y, v.Z); }

        public static Vector3D Cross(Vector3D a, Vector3D b) { return Vector3D.CrossProduct(a, b); }
        public static double Dot(Vector3D a, Vector3D b) { return Vector3D.DotProduct(a, b); }

        public static Vector3D Norm(Vector3D v)
        {
            double l = v.Length;
            if (l < 1e-9) return new Vector3D(0, 1, 0);
            return v / l;
        }

        public static Point3D Center4(Point3D a, Point3D b, Point3D c, Point3D d)
        {
            return new Point3D((a.X + b.X + c.X + d.X) * 0.25, (a.Y + b.Y + c.Y + d.Y) * 0.25, (a.Z + b.Z + c.Z + d.Z) * 0.25);
        }

        public static Color Mul(Color c, double k)
        {
            if (k < 0) k = 0;
            return Color.FromRgb((byte)Math.Min(255.0, c.R * k), (byte)Math.Min(255.0, c.G * k), (byte)Math.Min(255.0, c.B * k));
        }

        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0; if (t > 1) t = 1;
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }
    }

    // A flat-shaded indexed-free triangle soup for one material slot.
    public sealed class Geo
    {
        public readonly List<Point3D> P = new List<Point3D>();
        public readonly List<int> I = new List<int>();

        public void Tri(Point3D a, Point3D b, Point3D c, Vector3D hint)
        {
            Vector3D n = Vector3D.CrossProduct(b - a, c - a);
            if (n.LengthSquared < 1e-14) return;
            if (Vector3D.DotProduct(n, hint) < 0)
            {
                Point3D t = b; b = c; c = t;
            }
            int i = P.Count;
            P.Add(a); P.Add(b); P.Add(c);
            I.Add(i); I.Add(i + 1); I.Add(i + 2);
        }

        public void Quad(Point3D a, Point3D b, Point3D c, Point3D d, Vector3D hint)
        {
            Tri(a, b, c, hint);
            Tri(a, c, d, hint);
        }

        public MeshGeometry3D ToMesh()
        {
            MeshGeometry3D m = new MeshGeometry3D();
            for (int i = 0; i < P.Count; i++) m.Positions.Add(P[i]);
            for (int i = 0; i < I.Count; i++) m.TriangleIndices.Add(I[i]);
            return m;
        }
    }

    public static class GeoKit
    {
        public static void QuadAuto(Geo g, Point3D a, Point3D b, Point3D c, Point3D d, Point3D center)
        {
            Point3D fc = GeoMath.Center4(a, b, c, d);
            g.Quad(a, b, c, d, GeoMath.V(fc) - GeoMath.V(center));
        }

        private static void Cap(Geo g, Point3D[] ring, Vector3D hint)
        {
            double cx = 0, cy = 0, cz = 0;
            for (int i = 0; i < ring.Length; i++) { cx += ring[i].X; cy += ring[i].Y; cz += ring[i].Z; }
            Point3D c = new Point3D(cx / ring.Length, cy / ring.Length, cz / ring.Length);
            for (int i = 0; i < ring.Length; i++)
            {
                int j = (i + 1) % ring.Length;
                g.Tri(c, ring[i], ring[j], hint);
            }
        }

        private static void Loft(Geo g, Point3D[][] rings)
        {
            int m = rings[0].Length;
            for (int i = 0; i < rings.Length - 1; i++)
            {
                double ax = 0, ay = 0, az = 0;
                for (int k = 0; k < m; k++)
                {
                    ax += rings[i][k].X + rings[i + 1][k].X;
                    ay += rings[i][k].Y + rings[i + 1][k].Y;
                    az += rings[i][k].Z + rings[i + 1][k].Z;
                }
                Point3D axis = new Point3D(ax / (2 * m), ay / (2 * m), az / (2 * m));
                for (int k = 0; k < m; k++)
                {
                    int k2 = (k + 1) % m;
                    Point3D a = rings[i][k], b = rings[i][k2], c = rings[i + 1][k2], d = rings[i + 1][k];
                    QuadAuto(g, a, b, c, d, axis);
                }
            }
            int last = rings.Length - 1;
            Vector3D noseHint = new Vector3D(rings[0][0].X - rings[1][0].X, 0, 0);
            Cap(g, rings[0], noseHint);
            Vector3D tailHint = new Vector3D(rings[last][0].X - rings[last - 1][0].X, 0, 0);
            Cap(g, rings[last], tailHint);
        }

        // Loft of diamond cross-sections along X.  Each row: { x, centerY, halfHeight, halfWidth }.
        public static void Diamond(Geo g, double zOff, double[][] sec)
        {
            int n = sec.Length;
            Point3D[][] rings = new Point3D[n][];
            for (int i = 0; i < n; i++)
            {
                double x = sec[i][0], cy = sec[i][1], hy = sec[i][2], hz = sec[i][3];
                rings[i] = new Point3D[] {
                    new Point3D(x, cy + hy, zOff),
                    new Point3D(x, cy, zOff + hz),
                    new Point3D(x, cy - hy, zOff),
                    new Point3D(x, cy, zOff - hz)
                };
            }
            Loft(g, rings);
        }

        // Loft of faceted hex cross-sections along X.
        public static void Hex(Geo g, double zOff, double[][] sec)
        {
            int n = sec.Length;
            Point3D[][] rings = new Point3D[n][];
            for (int i = 0; i < n; i++)
            {
                double x = sec[i][0], cy = sec[i][1], hy = sec[i][2], hz = sec[i][3];
                rings[i] = new Point3D[] {
                    new Point3D(x, cy + hy, zOff),
                    new Point3D(x, cy + hy * 0.42, zOff + hz * 0.72),
                    new Point3D(x, cy - hy * 0.25, zOff + hz),
                    new Point3D(x, cy - hy, zOff),
                    new Point3D(x, cy - hy * 0.25, zOff - hz),
                    new Point3D(x, cy + hy * 0.42, zOff - hz * 0.72)
                };
            }
            Loft(g, rings);
        }

        // Tapered, faceted blade.  rLE/rTE = root leading/trailing edge, tLE/tTE = tip edges.
        public static void Wing(Geo g, Point3D rLE, Point3D rTE, Point3D tLE, Point3D tTE, double thick, Vector3D sideHint)
        {
            Vector3D n = Vector3D.CrossProduct(tLE - rLE, rTE - rLE);
            if (n.LengthSquared < 1e-12) return;
            n.Normalize();
            if (Vector3D.DotProduct(n, sideHint) < 0) n = -n;
            double ht = thick * 0.5, tt = thick * 0.32;
            Point3D rLT = rLE + n * ht, rTT = rTE + n * ht, tLT = tLE + n * tt, tTT = tTE + n * tt;
            Point3D rLB = rLE - n * ht, rTB = rTE - n * ht, tLB = tLE - n * tt, tTB = tTE - n * tt;
            Point3D c = GeoMath.Center4(rLE, rTE, tLE, tTE);
            g.Quad(rLT, rTT, tTT, tLT, n);
            g.Quad(rLB, rTB, tTB, tLB, -n);
            QuadAuto(g, rLT, rTT, rTB, rLB, c);
            QuadAuto(g, tLT, tTT, tTB, tLB, c);
            QuadAuto(g, rLT, tLT, tLB, rLB, c);
            QuadAuto(g, rTT, tTT, tTB, rTB, c);
        }

        public static void Cyl(Geo g, Point3D a, Point3D b, double ra, double rb, int sides)
        {
            Vector3D axis = b - a;
            double len = axis.Length;
            if (len < 1e-6) return;
            axis /= len;
            Vector3D refv = Math.Abs(axis.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
            Vector3D u = Vector3D.CrossProduct(axis, refv); u.Normalize();
            Vector3D v = Vector3D.CrossProduct(axis, u); v.Normalize();
            Point3D[] ra_ring = new Point3D[sides];
            Point3D[] rb_ring = new Point3D[sides];
            for (int i = 0; i < sides; i++)
            {
                double ang = i * 2.0 * Math.PI / sides;
                Vector3D o = u * Math.Cos(ang) + v * Math.Sin(ang);
                ra_ring[i] = a + o * ra;
                rb_ring[i] = b + o * rb;
            }
            Point3D mid = new Point3D((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5, (a.Z + b.Z) * 0.5);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                QuadAuto(g, ra_ring[i], ra_ring[j], rb_ring[j], rb_ring[i], mid);
            }
            Cap(g, ra_ring, -axis);
            Cap(g, rb_ring, axis);
        }

        public static void Box(Geo g, double cx, double cy, double cz, double sx, double sy, double sz)
        {
            Point3D c = new Point3D(cx, cy, cz);
            double hx = sx * 0.5, hy = sy * 0.5, hz = sz * 0.5;
            Point3D p000 = new Point3D(cx - hx, cy - hy, cz - hz);
            Point3D p001 = new Point3D(cx - hx, cy - hy, cz + hz);
            Point3D p010 = new Point3D(cx - hx, cy + hy, cz - hz);
            Point3D p011 = new Point3D(cx - hx, cy + hy, cz + hz);
            Point3D p100 = new Point3D(cx + hx, cy - hy, cz - hz);
            Point3D p101 = new Point3D(cx + hx, cy - hy, cz + hz);
            Point3D p110 = new Point3D(cx + hx, cy + hy, cz - hz);
            Point3D p111 = new Point3D(cx + hx, cy + hy, cz + hz);
            QuadAuto(g, p000, p001, p011, p010, c);
            QuadAuto(g, p100, p101, p111, p110, c);
            QuadAuto(g, p000, p001, p101, p100, c);
            QuadAuto(g, p010, p011, p111, p110, c);
            QuadAuto(g, p000, p010, p110, p100, c);
            QuadAuto(g, p001, p011, p111, p101, c);
        }

        // Faceted octahedron ("gem") - used for engine cores, canopy glass, nav lights.
        public static void Octa(Geo g, double cx, double cy, double cz, double rx, double ry, double rz)
        {
            Point3D c = new Point3D(cx, cy, cz);
            Point3D[] v = new Point3D[] {
                new Point3D(cx + rx, cy, cz), new Point3D(cx - rx, cy, cz),
                new Point3D(cx, cy + ry, cz), new Point3D(cx, cy - ry, cz),
                new Point3D(cx, cy, cz + rz), new Point3D(cx, cy, cz - rz)
            };
            int[][] faces = new int[][] {
                new int[]{0,2,4}, new int[]{0,4,3}, new int[]{0,3,5}, new int[]{0,5,2},
                new int[]{1,4,2}, new int[]{1,3,4}, new int[]{1,5,3}, new int[]{1,2,5}
            };
            for (int i = 0; i < faces.Length; i++)
            {
                Point3D a = v[faces[i][0]], b = v[faces[i][1]], d = v[faces[i][2]];
                Point3D fc = new Point3D((a.X + b.X + d.X) / 3.0, (a.Y + b.Y + d.Y) / 3.0, (a.Z + b.Z + d.Z) / 3.0);
                g.Tri(a, b, d, GeoMath.V(fc) - GeoMath.V(c));
            }
        }
    }

    // -------------------------------------------------------------------------
    //  Shared frozen materials.  Two fleet palettes: silver/ice-blue vs
    //  crimson/carbon with ember engines.
    // -------------------------------------------------------------------------
    public sealed class TeamMats
    {
        public const int Hull = 0, Dark = 1, Accent = 2, Glass = 3, Engine = 4, Nav = 5, Steel = 6, Count = 7;
        public Material[] Mats;
        public Color EngineGlow;
        public Color EngineCore;
        public Color ShieldColor;
        public Color LaserCore;
        public Color LaserHalo;
        public Color NavColor;
        public Color ExplosionHot;
        public Color ExplosionWarm;
    }

    public static class ShipFactory
    {
        public const int Light = 0, Medium = 1, Heavy = 2, Types = 3;

        public static TeamMats BuildMats(int team, Config cfg)
        {
            bool blue = team == 0;
            double glow = cfg.GlowFactor;
            TeamMats tm = new TeamMats();
            Material[] m = new Material[TeamMats.Count];

            Color hull = blue ? Color.FromRgb(150, 165, 187) : Color.FromRgb(168, 48, 44);
            Color dark = blue ? Color.FromRgb(32, 44, 62) : Color.FromRgb(30, 23, 26);
            Color accent = blue ? Color.FromRgb(80, 162, 228) : Color.FromRgb(226, 108, 46);
            Color steel = blue ? Color.FromRgb(94, 110, 132) : Color.FromRgb(94, 74, 68);

            m[TeamMats.Hull] = Metal(hull, Color.FromRgb(246, 250, 255), blue ? 26 : 24);
            m[TeamMats.Dark] = Metal(dark, Color.FromRgb(80, 100, 130), 14);
            m[TeamMats.Accent] = Metal(accent, Color.FromRgb(220, 238, 255), 22);
            m[TeamMats.Glass] = Metal(blue ? Color.FromRgb(10, 22, 40) : Color.FromRgb(34, 12, 12), Color.FromRgb(196, 228, 255), 96);
            m[TeamMats.Steel] = Metal(steel, Color.FromRgb(238, 242, 250), 18);

            Color engineColor = blue ? Color.FromRgb(120, 226, 255) : Color.FromRgb(255, 138, 66);
            Color navColor = blue ? Color.FromRgb(190, 240, 255) : Color.FromRgb(255, 176, 130);
            tm.EngineGlow = engineColor;
            tm.EngineCore = blue ? Color.FromRgb(236, 252, 255) : Color.FromRgb(255, 236, 204);
            tm.ShieldColor = blue ? Color.FromRgb(110, 200, 255) : Color.FromRgb(255, 120, 84);
            tm.LaserCore = Color.FromRgb(255, 250, 236);
            tm.LaserHalo = blue ? Color.FromRgb(110, 210, 255) : Color.FromRgb(255, 112, 58);
            tm.NavColor = navColor;
            tm.ExplosionHot = Color.FromRgb(255, 240, 206);
            tm.ExplosionWarm = blue ? Color.FromRgb(255, 170, 96) : Color.FromRgb(255, 128, 58);

            if (glow <= 0.001)
            {
                // engineGlow = 0 switches the engines off completely
                m[TeamMats.Engine] = Metal(Color.FromRgb(18, 22, 30), Color.FromRgb(50, 54, 62), 10);
            }
            else
            {
                Color em = GeoMath.Mul(engineColor, 0.30 + 0.70 * glow);
                Color hot = GeoMath.Mul(tm.EngineCore, 0.35 + 0.65 * glow);
                MaterialGroup eg = new MaterialGroup();
                eg.Children.Add(new EmissiveMaterial(new SolidColorBrush(em)));
                eg.Children.Add(new DiffuseMaterial(new SolidColorBrush(GeoMath.Mul(engineColor, 0.5))));
                eg.Freeze();
                m[TeamMats.Engine] = eg;
            }
            m[TeamMats.Nav] = Emissive(navColor);

            for (int i = 0; i < m.Length; i++) m[i].Freeze();
            tm.Mats = m;
            return tm;
        }

        public static Material Metal(Color diffuse, Color spec, double power)
        {
            MaterialGroup mg = new MaterialGroup();
            mg.Children.Add(new DiffuseMaterial(new SolidColorBrush(diffuse)));
            mg.Children.Add(new SpecularMaterial(new SolidColorBrush(spec), power));
            mg.Freeze();
            return mg;
        }

        public static Material Emissive(Color c)
        {
            EmissiveMaterial e = new EmissiveMaterial(new SolidColorBrush(c));
            e.Freeze();
            return e;
        }

        // Builds the shared frozen Model3DGroup for one team/class.  Geometry has
        // no supplied normals, so WPF uses crisp per-facet normals: faceted metal.
        public static Model3DGroup Build(int team, int type, TeamMats tm)
        {
            Geo[] gs = new Geo[TeamMats.Count];
            for (int i = 0; i < gs.Length; i++) gs[i] = new Geo();
            Geo hull = gs[TeamMats.Hull], dark = gs[TeamMats.Dark], accent = gs[TeamMats.Accent];
            Geo glass = gs[TeamMats.Glass], engine = gs[TeamMats.Engine], nav = gs[TeamMats.Nav], steel = gs[TeamMats.Steel];

            if (team == 0)
            {
                if (type == Light) BuildBlueLight(hull, dark, accent, glass, engine, nav, steel);
                else if (type == Medium) BuildBlueMedium(hull, dark, accent, glass, engine, nav, steel);
                else BuildBlueHeavy(hull, dark, accent, glass, engine, nav, steel);
            }
            else
            {
                if (type == Light) BuildRedLight(hull, dark, accent, glass, engine, nav, steel);
                else if (type == Medium) BuildRedMedium(hull, dark, accent, glass, engine, nav, steel);
                else BuildRedHeavy(hull, dark, accent, glass, engine, nav, steel);
            }

            Model3DGroup grp = new Model3DGroup();
            for (int i = 0; i < gs.Length; i++)
            {
                if (gs[i].P.Count == 0) continue;
                MeshGeometry3D mesh = gs[i].ToMesh();
                mesh.Freeze();
                GeometryModel3D gm = new GeometryModel3D(mesh, tm.Mats[i]);
                gm.Freeze();
                grp.Children.Add(gm);
            }
            grp.Freeze();
            return grp;
        }

        // ---- BLUE / SILVER FLEET: clean swept-back blades, white metal, ice glow ----

        private static void BuildBlueLight(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            GeoKit.Diamond(hull, 0, new double[][] {
                new double[]{4.45, 0.00, 0.05, 0.05},
                new double[]{3.40, 0.00, 0.24, 0.20},
                new double[]{1.70, 0.05, 0.52, 0.44},
                new double[]{-0.60, 0.08, 0.64, 0.58},
                new double[]{-2.60, 0.05, 0.58, 0.56},
                new double[]{-3.80, 0.02, 0.42, 0.42},
                new double[]{-4.25, 0.00, 0.34, 0.36}
            });
            // swept-back main blades, lifted tips
            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                GeoKit.Wing(accent,
                    new Point3D(1.35, 0.10, 0.45 * z), new Point3D(-2.55, 0.10, 0.48 * z),
                    new Point3D(-2.45, 0.62, 4.25 * z), new Point3D(-3.95, 0.58, 4.15 * z),
                    0.16, new Vector3D(0, 1, 0));
                // small forward canard
                GeoKit.Wing(hull,
                    new Point3D(2.85, 0.05, 0.25 * z), new Point3D(2.15, 0.05, 0.26 * z),
                    new Point3D(2.45, 0.28, 1.55 * z), new Point3D(1.85, 0.27, 1.50 * z),
                    0.10, new Vector3D(0, 1, 0));
                // canted tail fin
                GeoKit.Wing(accent,
                    new Point3D(-2.40, 0.35, 0.42 * z), new Point3D(-3.90, 0.30, 0.44 * z),
                    new Point3D(-3.40, 1.35, 0.95 * z), new Point3D(-4.20, 1.30, 0.90 * z),
                    0.12, new Vector3D(0, 0, 1));
                // twin under-nose light cannons
                GeoKit.Cyl(steel, new Point3D(2.2, -0.32, 0.52 * z), new Point3D(3.95, -0.32, 0.52 * z), 0.09, 0.065, 6);
                GeoKit.Octa(nav, -3.15, 0.63, 4.18 * z, 0.26, 0.13, 0.14);
            }
            // glass canopy
            GeoKit.Octa(glass, 1.30, 0.52, 0, 1.20, 0.36, 0.34);
            // single main engine
            GeoKit.Cyl(steel, new Point3D(-3.9, 0.03, 0), new Point3D(-4.58, 0.03, 0), 0.44, 0.36, 8);
            GeoKit.Octa(engine, -4.62, 0.03, 0, 0.16, 0.30, 0.30);
            // dorsal accent spine
            GeoKit.Diamond(accent, 0, new double[][] {
                new double[]{1.5, 0.50, 0.10, 0.12},
                new double[]{-0.6, 0.60, 0.14, 0.15},
                new double[]{-2.8, 0.48, 0.10, 0.12}
            });
        }

        private static void BuildRedLight(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            GeoKit.Diamond(hull, 0, new double[][] {
                new double[]{4.45, 0.00, 0.05, 0.06},
                new double[]{3.30, 0.00, 0.26, 0.24},
                new double[]{1.40, 0.04, 0.56, 0.50},
                new double[]{-0.80, 0.08, 0.70, 0.62},
                new double[]{-2.60, 0.12, 0.60, 0.58},
                new double[]{-3.70, 0.08, 0.44, 0.46},
                new double[]{-4.25, 0.04, 0.34, 0.38}
            });
            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                // forward-swept crimson claws
                GeoKit.Wing(hull,
                    new Point3D(1.20, 0.10, 0.50 * z), new Point3D(-1.90, 0.10, 0.52 * z),
                    new Point3D(2.60, 0.42, 3.90 * z), new Point3D(-0.90, 0.38, 3.95 * z),
                    0.20, new Vector3D(0, 1, 0));
                // hot leading-edge blade
                GeoKit.Wing(accent,
                    new Point3D(1.30, 0.20, 0.48 * z), new Point3D(0.72, 0.20, 0.50 * z),
                    new Point3D(2.78, 0.46, 3.86 * z), new Point3D(2.20, 0.46, 3.90 * z),
                    0.10, new Vector3D(0, 1, 0));
                // hooked claw tip
                GeoKit.Wing(accent,
                    new Point3D(2.55, 0.42, 3.85 * z), new Point3D(1.92, 0.42, 3.92 * z),
                    new Point3D(1.20, 0.30, 4.78 * z), new Point3D(0.45, 0.30, 4.72 * z),
                    0.11, new Vector3D(0, 1, 0));
                // split canted tail
                GeoKit.Wing(dark,
                    new Point3D(-2.30, 0.40, 0.45 * z), new Point3D(-3.90, 0.35, 0.48 * z),
                    new Point3D(-3.20, 1.50, 1.15 * z), new Point3D(-4.30, 1.45, 1.10 * z),
                    0.12, new Vector3D(0, 0, 1));
                GeoKit.Octa(nav, 0.95, 0.34, 4.55 * z, 0.20, 0.11, 0.12);
                // twin engines
                GeoKit.Cyl(steel, new Point3D(-3.80, 0.06, 0.45 * z), new Point3D(-4.55, 0.06, 0.45 * z), 0.34, 0.28, 8);
                GeoKit.Octa(engine, -4.60, 0.06, 0.45 * z, 0.14, 0.24, 0.24);
            }
            GeoKit.Octa(glass, 1.00, 0.55, 0, 1.05, 0.34, 0.32);
            // dorsal fin crest
            GeoKit.Wing(dark,
                new Point3D(-0.20, 0.68, 0), new Point3D(-2.60, 0.70, 0),
                new Point3D(-2.20, 1.55, 0), new Point3D(-3.40, 1.50, 0),
                0.12, new Vector3D(0, 0, 1));
            GeoKit.Wing(accent,
                new Point3D(-0.20, 0.72, 0), new Point3D(-0.75, 0.72, 0),
                new Point3D(-2.20, 1.59, 0), new Point3D(-2.65, 1.58, 0),
                0.06, new Vector3D(0, 0, 1));
        }

        private static void BuildBlueMedium(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            GeoKit.Diamond(hull, 0, new double[][] {
                new double[]{7.00, 0.00, 0.06, 0.06},
                new double[]{5.40, 0.00, 0.34, 0.26},
                new double[]{3.00, 0.04, 0.78, 0.58},
                new double[]{0.60, 0.08, 0.92, 0.72},
                new double[]{-2.20, 0.06, 0.82, 0.74},
                new double[]{-4.80, 0.02, 0.64, 0.62},
                new double[]{-6.30, 0.00, 0.50, 0.52},
                new double[]{-6.80, 0.00, 0.42, 0.46}
            });
            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                // two-stage swept wing
                GeoKit.Wing(accent,
                    new Point3D(2.20, 0.10, 0.62 * z), new Point3D(-2.60, 0.10, 0.66 * z),
                    new Point3D(-1.20, 0.45, 3.70 * z), new Point3D(-4.00, 0.42, 3.75 * z),
                    0.26, new Vector3D(0, 1, 0));
                GeoKit.Wing(accent,
                    new Point3D(-1.20, 0.45, 3.68 * z), new Point3D(-4.00, 0.42, 3.72 * z),
                    new Point3D(-4.15, 0.70, 6.60 * z), new Point3D(-5.30, 0.68, 6.55 * z),
                    0.16, new Vector3D(0, 1, 0));
                // hull-coloured wing-root plate
                GeoKit.Wing(hull,
                    new Point3D(2.35, 0.24, 0.55 * z), new Point3D(0.20, 0.24, 0.58 * z),
                    new Point3D(0.20, 0.36, 2.75 * z), new Point3D(-1.60, 0.34, 2.80 * z),
                    0.12, new Vector3D(0, 1, 0));
                // wingtip gun pods
                GeoKit.Cyl(dark, new Point3D(-2.90, 0.72, 6.28 * z), new Point3D(-5.20, 0.70, 6.28 * z), 0.24, 0.19, 8);
                GeoKit.Cyl(steel, new Point3D(-5.15, 0.70, 6.28 * z), new Point3D(-5.55, 0.70, 6.28 * z), 0.17, 0.12, 8);
                GeoKit.Cyl(accent, new Point3D(-2.96, 0.72, 6.28 * z), new Point3D(-2.66, 0.72, 6.28 * z), 0.27, 0.25, 8);
                GeoKit.Octa(nav, -4.6, 0.82, 6.28 * z, 0.2, 0.11, 0.12);
                // twin rear engine nacelles
                GeoKit.Cyl(accent, new Point3D(-4.80, 0.0, 1.15 * z), new Point3D(-5.20, 0.0, 1.15 * z), 0.66, 0.60, 8);
                GeoKit.Cyl(hull, new Point3D(-5.15, 0.0, 1.15 * z), new Point3D(-6.95, 0.0, 1.15 * z), 0.58, 0.52, 8);
                GeoKit.Cyl(steel, new Point3D(-6.90, 0.0, 1.15 * z), new Point3D(-7.25, 0.0, 1.15 * z), 0.50, 0.42, 8);
                GeoKit.Octa(engine, -7.32, 0.0, 1.15 * z, 0.20, 0.40, 0.40);
                // pylon
                GeoKit.Box(dark, -5.9, 0.0, 0.82 * z, 1.6, 0.24, 0.5);
                // nose cannon
                GeoKit.Cyl(steel, new Point3D(2.0, -0.42, 0.92 * z), new Point3D(4.70, -0.42, 0.92 * z), 0.13, 0.09, 6);
                GeoKit.Cyl(dark, new Point3D(1.3, -0.42, 0.92 * z), new Point3D(2.05, -0.42, 0.92 * z), 0.22, 0.19, 6);
            }
            // swept dorsal fin (ice blue)
            GeoKit.Wing(accent,
                new Point3D(-1.20, 0.88, 0), new Point3D(-4.60, 0.78, 0),
                new Point3D(-4.20, 2.90, 0), new Point3D(-5.70, 2.75, 0),
                0.18, new Vector3D(0, 0, 1));
            GeoKit.Wing(hull,
                new Point3D(-1.20, 0.90, 0), new Point3D(-2.10, 0.88, 0),
                new Point3D(-4.20, 2.92, 0), new Point3D(-4.62, 2.89, 0),
                0.20, new Vector3D(0, 0, 1));
            GeoKit.Octa(glass, 2.60, 0.82, 0, 1.90, 0.50, 0.42);
            // chin sensor
            GeoKit.Box(dark, 3.6, -0.55, 0, 1.5, 0.35, 0.7);
            GeoKit.Octa(nav, -5.85, 2.84, 0, 0.22, 0.13, 0.14);
        }

        private static void BuildRedMedium(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            GeoKit.Diamond(hull, 0, new double[][] {
                new double[]{7.00, 0.00, 0.06, 0.07},
                new double[]{5.40, 0.00, 0.36, 0.30},
                new double[]{3.00, 0.02, 0.84, 0.66},
                new double[]{0.40, 0.08, 0.98, 0.82},
                new double[]{-2.60, 0.10, 0.86, 0.80},
                new double[]{-5.00, 0.05, 0.66, 0.66},
                new double[]{-6.30, 0.00, 0.50, 0.56},
                new double[]{-6.80, 0.00, 0.42, 0.48}
            });
            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                // forward-swept crescent wings (carbon)
                GeoKit.Wing(dark,
                    new Point3D(1.80, 0.08, 0.68 * z), new Point3D(-2.60, 0.08, 0.72 * z),
                    new Point3D(2.20, 0.30, 3.90 * z), new Point3D(-1.80, 0.28, 4.00 * z),
                    0.24, new Vector3D(0, 1, 0));
                GeoKit.Wing(dark,
                    new Point3D(2.20, 0.30, 3.85 * z), new Point3D(-1.80, 0.28, 3.96 * z),
                    new Point3D(0.50, 0.14, 6.90 * z), new Point3D(-2.50, 0.12, 6.85 * z),
                    0.15, new Vector3D(0, 1, 0));
                // ember leading blade
                GeoKit.Wing(accent,
                    new Point3D(1.90, 0.20, 0.70 * z), new Point3D(1.33, 0.20, 0.72 * z),
                    new Point3D(2.36, 0.36, 3.90 * z), new Point3D(1.76, 0.36, 3.95 * z),
                    0.12, new Vector3D(0, 1, 0));
                // wingtip thruster pods
                GeoKit.Cyl(dark, new Point3D(0.20, 0.14, 6.60 * z), new Point3D(-1.50, 0.14, 6.60 * z), 0.26, 0.23, 8);
                GeoKit.Cyl(accent, new Point3D(0.26, 0.14, 6.60 * z), new Point3D(0.52, 0.14, 6.60 * z), 0.28, 0.26, 8);
                GeoKit.Cyl(steel, new Point3D(-1.45, 0.14, 6.60 * z), new Point3D(-1.80, 0.14, 6.60 * z), 0.22, 0.18, 8);
                GeoKit.Octa(engine, -1.86, 0.14, 6.60 * z, 0.10, 0.17, 0.17);
                GeoKit.Octa(nav, -0.3, 0.25, 6.60 * z, 0.22, 0.11, 0.12);
                // twin canted tail fins
                GeoKit.Wing(dark,
                    new Point3D(-2.60, 0.60, 0.95 * z), new Point3D(-5.40, 0.55, 0.98 * z),
                    new Point3D(-4.60, 2.40, 1.90 * z), new Point3D(-6.00, 2.30, 1.85 * z),
                    0.14, new Vector3D(0, 0, 1));
                GeoKit.Wing(accent,
                    new Point3D(-2.62, 0.66, 0.90 * z), new Point3D(-3.25, 0.65, 0.92 * z),
                    new Point3D(-4.62, 2.44, 1.84 * z), new Point3D(-5.06, 2.41, 1.83 * z),
                    0.08, new Vector3D(0, 0, 1));
                // main engine nacelles
                GeoKit.Cyl(dark, new Point3D(-4.90, 0.10, 1.25 * z), new Point3D(-7.05, 0.10, 1.25 * z), 0.62, 0.55, 8);
                GeoKit.Cyl(accent, new Point3D(-4.92, 0.10, 1.25 * z), new Point3D(-5.32, 0.10, 1.25 * z), 0.65, 0.60, 8);
                GeoKit.Cyl(steel, new Point3D(-7.00, 0.10, 1.25 * z), new Point3D(-7.36, 0.10, 1.25 * z), 0.53, 0.44, 8);
                GeoKit.Octa(engine, -7.43, 0.10, 1.25 * z, 0.20, 0.42, 0.42);
                // under-nose cannons
                GeoKit.Cyl(steel, new Point3D(1.8, -0.48, 1.00 * z), new Point3D(4.90, -0.48, 1.00 * z), 0.13, 0.09, 6);
                GeoKit.Cyl(dark, new Point3D(1.0, -0.48, 1.00 * z), new Point3D(1.85, -0.48, 1.00 * z), 0.22, 0.19, 6);
            }
            GeoKit.Octa(glass, 2.70, 0.85, 0, 1.80, 0.48, 0.42);
            // dorsal ridge
            GeoKit.Diamond(accent, 0, new double[][] {
                new double[]{1.4, 0.92, 0.16, 0.22},
                new double[]{-0.4, 1.00, 0.22, 0.26},
                new double[]{-2.6, 0.88, 0.16, 0.20}
            });
            GeoKit.Box(dark, 3.8, -0.58, 0, 1.5, 0.34, 0.8);
            GeoKit.Octa(nav, -5.72, 2.30, 1.86, 0.16, 0.10, 0.10);
            GeoKit.Octa(nav, -5.72, 2.30, -1.86, 0.16, 0.10, 0.10);
        }

        private static void BuildBlueHeavy(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            GeoKit.Hex(hull, 0, new double[][] {
                new double[]{11.00, 0.00, 0.35, 0.75},
                new double[]{9.00, 0.00, 1.05, 1.55},
                new double[]{5.20, 0.10, 2.00, 2.55},
                new double[]{1.20, 0.20, 2.55, 3.00},
                new double[]{-3.20, 0.20, 2.50, 3.05},
                new double[]{-7.00, 0.05, 2.20, 2.85},
                new double[]{-9.60, 0.00, 1.75, 2.45},
                new double[]{-10.60, 0.00, 1.35, 2.05}
            });
            // dorsal armour block + stripe
            GeoKit.Box(dark, -2.2, 2.62, 0, 6.4, 0.8, 3.2);
            GeoKit.Box(accent, -1.2, 3.06, 0, 3.4, 0.14, 1.3);
            GeoKit.Box(dark, -6.2, 2.20, 0, 2.4, 0.55, 2.4);
            // bridge tower
            GeoKit.Hex(dark, 0, new double[][] {
                new double[]{6.20, 3.00, 0.40, 1.00},
                new double[]{4.60, 3.28, 0.74, 1.35},
                new double[]{2.80, 3.08, 0.60, 1.20}
            });
            GeoKit.Octa(glass, 5.25, 3.52, 0, 1.25, 0.36, 0.95);
            GeoKit.Box(accent, 3.8, 3.72, 0, 0.3, 0.12, 1.4);
            // flank armour cheeks
            GeoKit.Box(dark, 0.6, 0.15, 2.95, 5.4, 2.1, 0.55);
            GeoKit.Box(dark, 0.6, 0.15, -2.95, 5.4, 2.1, 0.55);
            GeoKit.Box(accent, 3.2, 0.6, 2.98, 1.4, 0.28, 0.5);
            GeoKit.Box(accent, 3.2, 0.6, -2.98, 1.4, 0.28, 0.5);
            GeoKit.Box(dark, 8.2, 0.55, 0, 2.0, 0.3, 1.55);

            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                // stubby swept wing
                GeoKit.Wing(hull,
                    new Point3D(2.60, 0.25, 2.70 * z), new Point3D(-5.20, 0.20, 2.75 * z),
                    new Point3D(-2.40, 0.50, 8.20 * z), new Point3D(-6.60, 0.45, 8.10 * z),
                    0.65, new Vector3D(0, 1, 0));
                GeoKit.Wing(accent,
                    new Point3D(2.72, 0.62, 2.72 * z), new Point3D(2.10, 0.62, 2.76 * z),
                    new Point3D(-2.26, 0.86, 8.16 * z), new Point3D(-2.90, 0.86, 8.14 * z),
                    0.14, new Vector3D(0, 1, 0));
                GeoKit.Wing(dark,
                    new Point3D(-1.0, 0.40, 3.20 * z), new Point3D(-4.6, 0.38, 3.22 * z),
                    new Point3D(-2.4, 0.64, 7.9 * z), new Point3D(-5.4, 0.62, 7.85 * z),
                    0.10, new Vector3D(0, 1, 0));
                // big wing-root engine pods
                GeoKit.Hex(dark, 5.9 * z, new double[][] {
                    new double[]{1.40, 0.20, 0.80, 0.85},
                    new double[]{0.20, 0.20, 1.38, 1.32},
                    new double[]{-5.40, 0.20, 1.38, 1.32},
                    new double[]{-8.40, 0.20, 1.18, 1.22},
                    new double[]{-9.20, 0.20, 0.92, 1.05}
                });
                GeoKit.Cyl(accent, new Point3D(0.95, 0.20, 5.9 * z), new Point3D(1.38, 0.20, 5.9 * z), 1.18, 1.08, 8);
                GeoKit.Cyl(hull, new Point3D(1.42, 0.20, 5.9 * z), new Point3D(2.30, 0.20, 5.9 * z), 1.02, 0.72, 8);
                GeoKit.Box(accent, -2.6, 1.68, 5.9 * z, 3.6, 0.16, 0.9);
                GeoKit.Cyl(steel, new Point3D(-8.85, 0.20, 5.9 * z), new Point3D(-9.72, 0.20, 5.9 * z), 1.16, 1.02, 10);
                GeoKit.Octa(engine, -9.82, 0.20, 5.9 * z, 0.42, 0.86, 0.86);
                // tail fins on pods
                GeoKit.Wing(accent,
                    new Point3D(-5.60, 1.45, 5.40 * z), new Point3D(-8.60, 1.35, 5.50 * z),
                    new Point3D(-7.40, 3.40, 6.60 * z), new Point3D(-9.00, 3.30, 6.50 * z),
                    0.22, new Vector3D(0, 0, 1));
                GeoKit.Octa(nav, -6.2, 1.78, 5.9 * z, 0.30, 0.16, 0.18);
                // forward heavy cannons under the cheeks
                GeoKit.Cyl(dark, new Point3D(2.6, -1.55, 2.25 * z), new Point3D(5.6, -1.55, 2.25 * z), 0.58, 0.50, 8);
                GeoKit.Cyl(steel, new Point3D(5.4, -1.55, 2.25 * z), new Point3D(11.3, -1.55, 2.25 * z), 0.34, 0.30, 8);
                GeoKit.Cyl(accent, new Point3D(11.0, -1.55, 2.25 * z), new Point3D(11.85, -1.55, 2.25 * z), 0.42, 0.40, 8);
                // bulky side intake greeble
                GeoKit.Box(dark, 5.4, -1.1, 2.55 * z, 1.6, 0.8, 0.6);
                GeoKit.Box(accent, 5.4, -0.65, 2.57 * z, 1.2, 0.14, 0.55);
            }
            // central main engine
            GeoKit.Cyl(steel, new Point3D(-10.1, 0.0, 0), new Point3D(-11.2, 0.0, 0), 0.98, 0.86, 10);
            GeoKit.Octa(engine, -11.3, 0.0, 0, 0.42, 0.70, 0.70);
            GeoKit.Octa(nav, 9.6, 0.82, 0, 0.26, 0.13, 0.16);
        }

        private static void BuildRedHeavy(Geo hull, Geo dark, Geo accent, Geo glass, Geo engine, Geo nav, Geo steel)
        {
            // twin armoured booms (catamaran)
            for (int s = -1; s <= 1; s += 2)
            {
                double z = s;
                GeoKit.Hex(hull, 3.35 * z, new double[][] {
                    new double[]{11.00, 0.00, 0.40, 0.85},
                    new double[]{9.40, 0.05, 1.15, 1.55},
                    new double[]{6.60, 0.15, 1.80, 1.95},
                    new double[]{2.00, 0.20, 2.10, 2.05},
                    new double[]{-3.00, 0.20, 2.05, 2.00},
                    new double[]{-7.40, 0.10, 1.85, 1.90},
                    new double[]{-10.00, 0.05, 1.50, 1.70},
                    new double[]{-10.80, 0.00, 1.15, 1.40}
                });
                // carbon flank armour & ram plates
                GeoKit.Box(dark, 0.4, 0.20, 5.35 * z, 10.6, 2.3, 0.55);
                GeoKit.Box(dark, 8.6, 0.40, 4.55 * z, 2.8, 1.7, 0.7);
                GeoKit.Box(accent, 4.6, 1.82, 3.55 * z, 3.6, 0.22, 0.8);
                GeoKit.Box(dark, 8.2, 1.35, 3.35 * z, 2.2, 0.36, 1.25);
                GeoKit.Box(accent, 9.2, 1.55, 3.35 * z, 0.5, 0.2, 1.35);
                GeoKit.Octa(nav, 9.3, 1.32, 5.5 * z, 0.28, 0.13, 0.16);

                // forward-swept outer wing blade
                GeoKit.Wing(dark,
                    new Point3D(2.20, 0.40, 5.15 * z), new Point3D(-2.80, 0.35, 5.20 * z),
                    new Point3D(4.40, 0.20, 8.90 * z), new Point3D(0.60, 0.18, 9.10 * z),
                    0.42, new Vector3D(0, 1, 0));
                GeoKit.Wing(accent,
                    new Point3D(2.30, 0.64, 5.15 * z), new Point3D(1.55, 0.64, 5.18 * z),
                    new Point3D(4.52, 0.44, 8.88 * z), new Point3D(3.78, 0.44, 8.92 * z),
                    0.13, new Vector3D(0, 1, 0));
                GeoKit.Octa(nav, 3.95, 0.30, 8.92 * z, 0.28, 0.13, 0.15);

                // twin ion engines per boom
                for (int e = -1; e <= 1; e += 2)
                {
                    double ez = 3.35 * z + 0.95 * e * z;
                    GeoKit.Cyl(dark, new Point3D(-8.6, 0.25, ez), new Point3D(-10.7, 0.25, ez), 0.78, 0.70, 8);
                    GeoKit.Cyl(accent, new Point3D(-8.58, 0.25, ez), new Point3D(-8.98, 0.25, ez), 0.82, 0.76, 8);
                    GeoKit.Cyl(steel, new Point3D(-10.65, 0.25, ez), new Point3D(-11.05, 0.25, ez), 0.68, 0.56, 8);
                    GeoKit.Octa(engine, -11.14, 0.25, ez, 0.26, 0.54, 0.54);
                }
                // tall split fins
                GeoKit.Wing(dark,
                    new Point3D(-5.20, 1.90, 4.05 * z), new Point3D(-8.60, 1.70, 4.15 * z),
                    new Point3D(-7.40, 4.20, 4.95 * z), new Point3D(-9.40, 4.00, 4.85 * z),
                    0.22, new Vector3D(0, 0, 1));
                GeoKit.Wing(accent,
                    new Point3D(-5.24, 1.96, 4.00 * z), new Point3D(-5.95, 1.95, 4.02 * z),
                    new Point3D(-7.44, 4.25, 4.88 * z), new Point3D(-8.0, 4.22, 4.86 * z),
                    0.10, new Vector3D(0, 0, 1));
                GeoKit.Octa(nav, -8.5, 4.12, 4.88 * z, 0.22, 0.12, 0.13);
            }

            // central bridge / core block
            GeoKit.Hex(hull, 0, new double[][] {
                new double[]{4.80, 0.80, 0.70, 2.20},
                new double[]{2.80, 0.95, 1.05, 3.25},
                new double[]{-2.50, 0.95, 1.05, 3.25},
                new double[]{-5.50, 0.80, 0.80, 2.60},
                new double[]{-7.00, 0.70, 0.50, 1.80}
            });
            GeoKit.Box(dark, 1.0, 1.85, 0, 4.6, 0.5, 2.8);
            GeoKit.Hex(dark, 0, new double[][] {
                new double[]{4.20, 2.15, 0.45, 0.95},
                new double[]{2.60, 2.55, 0.80, 1.35},
                new double[]{0.80, 2.45, 0.60, 1.20}
            });
            GeoKit.Octa(glass, 3.55, 2.72, 0, 0.95, 0.30, 0.95);
            GeoKit.Box(accent, 1.3, 3.02, 0, 0.3, 0.10, 1.5);
            // central super-cannon between the booms
            GeoKit.Cyl(dark, new Point3D(2.2, 0.45, 0), new Point3D(6.0, 0.45, 0), 1.05, 0.85, 10);
            GeoKit.Cyl(steel, new Point3D(5.8, 0.45, 0), new Point3D(12.0, 0.45, 0), 0.62, 0.52, 10);
            GeoKit.Cyl(accent, new Point3D(11.5, 0.45, 0), new Point3D(12.45, 0.45, 0), 0.78, 0.74, 10);
            GeoKit.Cyl(dark, new Point3D(11.9, 0.45, 0), new Point3D(12.7, 0.45, 0), 0.42, 0.36, 10);
            for (int s = -1; s <= 1; s += 2)
            {
                GeoKit.Cyl(steel, new Point3D(5.8, 0.35, 1.0 * s), new Point3D(10.6, 0.35, 1.0 * s), 0.22, 0.16, 8);
                GeoKit.Cyl(dark, new Point3D(10.4, 0.35, 1.0 * s), new Point3D(10.95, 0.35, 1.0 * s), 0.27, 0.23, 8);
            }
            // rear central engine
            GeoKit.Cyl(steel, new Point3D(-6.8, 0.75, 0), new Point3D(-8.3, 0.75, 0), 0.92, 0.80, 10);
            GeoKit.Octa(engine, -8.42, 0.75, 0, 0.40, 0.66, 0.66);
        }
    }
}
