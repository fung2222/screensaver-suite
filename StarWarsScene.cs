using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace StarWars
{
    // -------------------------------------------------------------------------
    //  Pre-rendered soft glow / streak sprites (premultiplied BGRA bitmaps).
    // -------------------------------------------------------------------------
    public static class Fx
    {
        private static readonly Dictionary<int, BitmapSource> cache = new Dictionary<int, BitmapSource>();

        public static BitmapSource Glow(byte r, byte g, byte b)
        {
            int key = (r << 16) | (g << 8) | b;
            BitmapSource bs;
            if (cache.TryGetValue(key, out bs)) return bs;
            int n = 96;
            byte[] px = new byte[n * n * 4];
            double half = n * 0.5;
            for (int y = 0; y < n; y++)
            {
                double dy = (y + 0.5 - half) / half;
                for (int x = 0; x < n; x++)
                {
                    double dx = (x + 0.5 - half) / half;
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= 1.0) continue;
                    double d = Math.Sqrt(d2);
                    double core = Math.Exp(-d2 * 26.0);
                    double halo = Math.Exp(-d2 * 4.2) * 0.42;
                    double edge = 1.0 - d; edge = edge * edge;
                    double a = (core * 0.95 + halo * 0.70) * edge;
                    if (a > 1.0) a = 1.0;
                    double wmix = core * 0.55;
                    double R = r + (255.0 - r) * wmix;
                    double G = g + (255.0 - g) * wmix;
                    double B = b + (255.0 - b) * wmix;
                    int o = (y * n + x) * 4;
                    px[o] = (byte)(B * a);
                    px[o + 1] = (byte)(G * a);
                    px[o + 2] = (byte)(R * a);
                    px[o + 3] = (byte)(255.0 * a);
                }
            }
            bs = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, px, n * 4);
            bs.Freeze();
            cache[key] = bs;
            return bs;
        }

        public static BitmapSource Streak(byte r, byte g, byte b)
        {
            int key = 0x40000000 | (r << 16) | (g << 8) | b;
            BitmapSource bs;
            if (cache.TryGetValue(key, out bs)) return bs;
            int w = 192, h = 40;
            byte[] px = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                double uy = (y + 0.5) / h * 2.0 - 1.0;
                for (int x = 0; x < w; x++)
                {
                    double ux = (x + 0.5) / w * 2.0 - 1.0;
                    double along = Math.Max(0.0, 1.0 - Math.Pow(Math.Abs(ux), 3.2));
                    along = Math.Pow(along, 1.15);
                    double across = Math.Exp(-uy * uy * 5.5);
                    double coreAcross = Math.Exp(-uy * uy * 26.0);
                    double a = along * (across * 0.80 + coreAcross * 0.55);
                    a *= Math.Max(0.0, 1.0 - Math.Pow(Math.Abs(uy), 6.0));
                    if (a > 1.0) a = 1.0;
                    double wmix = coreAcross * 0.80;
                    double R = r + (255.0 - r) * wmix;
                    double G = g + (255.0 - g) * wmix;
                    double B = b + (255.0 - b) * wmix;
                    int o = (y * w + x) * 4;
                    px[o] = (byte)(B * a);
                    px[o + 1] = (byte)(G * a);
                    px[o + 2] = (byte)(R * a);
                    px[o + 3] = (byte)(255.0 * a);
                }
            }
            bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
            bs.Freeze();
            cache[key] = bs;
            return bs;
        }
    }

    public sealed class FxLayer : FrameworkElement
    {
        private readonly Action<DrawingContext> draw;
        public FxLayer(Action<DrawingContext> draw)
        {
            this.draw = draw;
            IsHitTestVisible = false;
        }
        protected override void OnRender(DrawingContext dc)
        {
            if (draw != null) draw(dc);
        }
    }

    public struct GlowAnchor
    {
        public Point3D Local;
        public double Radius;
        public GlowAnchor(double x, double y, double z, double r) { Local = new Point3D(x, y, z); Radius = r; }
    }

    // -------------------------------------------------------------------------
    //  Scene: owns the WPF visual tree (Viewport3D + 2D WPF layers), the
    //  simulation, camera drift, gameplay FX, and hyperspace exit animation.
    // -------------------------------------------------------------------------
    public sealed class Scene
    {
        public const double HyperDuration = 1.10;
        public readonly Config Cfg;
        public readonly int Seed;
        public readonly Simulation Sim;
        public Grid Root;
        public double W;
        public double H;
        public double RealTime;
        public bool Hyperspace;
        public double HyperTime;

        // --- camera / projection ---
        private PerspectiveCamera camMain, camPlanet;
        private Vector3D camPos, camF, camR, camU, focus;
        private double camFocal;
        private const double BaseFov = 40.0;
        private static readonly Vector3D BaseCam = new Vector3D(0, 14, 226);
        private static readonly Vector3D BaseLook = new Vector3D(0, -2, -16);
        private static readonly Vector3D WorldUp = new Vector3D(0, 1, 0);

        // --- layers ---
        private Image bgImage, vignetteImage;
        private Canvas starCanvas;
        private Image starFar, starMid, starNear;
        private TranslateTransform starFarT, starMidT, starNearT;
        private FxLayer twinkleLayer, planetFxLayer, glowLayer;
        private Viewport3D planetVp, mainVp;

        // --- ships ---
        private ModelVisual3D[] shipVisuals;
        private MatrixTransform3D[] shipXforms;
        private Model3DGroup[][] shipModels;
        private TeamMats[] mats;

        // --- pools ---
        private ModelVisual3D[] boltVisuals;
        private MatrixTransform3D[] boltXforms;
        private int[] boltPoolTeam;
        private Model3DGroup[] boltGroups;
        private ModelVisual3D[] shardVisuals;
        private MatrixTransform3D[] shardXforms;
        private bool[] shardUsed;
        private ModelVisual3D[] coreVisuals;
        private MatrixTransform3D[] coreXforms;
        private SolidColorBrush[] coreBrushes;
        private bool[] coreUsed;

        private static readonly Matrix3D HiddenMatrix = MakeHidden();

        // --- planet ---
        private static readonly Vector3D PlanetCenter = new Vector3D(-173.6, -11.5, -333.7);
        private const double PlanetRadius = 85.0;
        private double planetSX, planetSY, planetR;
        private bool planetVisible;

        // --- stars / background ---
        private const int StarMargin = 100;
        private readonly List<StarDot> twinkles = new List<StarDot>();
        private readonly List<StreakStar> streakStars = new List<StreakStar>();
        private readonly double[] starBaseX = new double[3];
        private readonly double[] starBaseY = new double[3];
        private readonly double[] starOffX = new double[3];
        private readonly double[] starOffY = new double[3];
        private static readonly double[] StarDist = { 6000.0, 2200.0, 850.0 };

        // --- fx lists ---
        private readonly List<FlashFx> flashes = new List<FlashFx>();
        private readonly List<SparkFx> sparks = new List<SparkFx>();
        private readonly List<SmokeFx> smokes = new List<SmokeFx>();
        private readonly List<RippleFx> ripples = new List<RippleFx>();
        private readonly List<SpawnFx> spawns = new List<SpawnFx>();
        private readonly List<DebrisFx> debris = new List<DebrisFx>();
        private readonly List<CoreFx> cores = new List<CoreFx>();
        private readonly List<DustFx> dust = new List<DustFx>();
        private Rng fxRng;

        // --- glow anchors (ship-local x=nose, y=up, z=right) ---
        private static readonly GlowAnchor[][] EngineAnchors = new GlowAnchor[][] {
            // team 0: blue
            new GlowAnchor[] { new GlowAnchor(-4.74, 0.03, 0, 0.40) },
            new GlowAnchor[] { new GlowAnchor(-7.48, 0, 1.15, 0.48), new GlowAnchor(-7.48, 0, -1.15, 0.48) },
            new GlowAnchor[] { new GlowAnchor(-9.98, 0.20, 5.9, 0.86), new GlowAnchor(-9.98, 0.20, -5.9, 0.86), new GlowAnchor(-11.42, 0, 0, 0.70) },
            // team 1: red
            new GlowAnchor[] { new GlowAnchor(-4.74, 0.06, 0.45, 0.32), new GlowAnchor(-4.74, 0.06, -0.45, 0.32) },
            new GlowAnchor[] { new GlowAnchor(-7.60, 0.10, 1.25, 0.56), new GlowAnchor(-7.60, 0.10, -1.25, 0.56), new GlowAnchor(-2.0, 0.14, 6.6, 0.22), new GlowAnchor(-2.0, 0.14, -6.6, 0.22) },
            new GlowAnchor[] { new GlowAnchor(-11.22, 0.25, 2.40, 0.68), new GlowAnchor(-11.22, 0.25, 4.30, 0.68), new GlowAnchor(-11.22, 0.25, -2.40, 0.68), new GlowAnchor(-11.22, 0.25, -4.30, 0.68), new GlowAnchor(-8.50, 0.75, 0, 0.72) }
        };
        private static readonly GlowAnchor[][] NavAnchors = new GlowAnchor[][] {
            new GlowAnchor[] { new GlowAnchor(-3.15, 0.63, 4.18, 0.10), new GlowAnchor(-3.15, 0.63, -4.18, 0.10) },
            new GlowAnchor[] { new GlowAnchor(-4.6, 0.82, 6.28, 0.10), new GlowAnchor(-4.6, 0.82, -6.28, 0.10), new GlowAnchor(-5.85, 2.84, 0, 0.09) },
            new GlowAnchor[] { new GlowAnchor(-6.2, 1.78, 5.9, 0.11), new GlowAnchor(-6.2, 1.78, -5.9, 0.11), new GlowAnchor(9.6, 0.82, 0, 0.09) },
            new GlowAnchor[] { new GlowAnchor(0.95, 0.34, 4.55, 0.10), new GlowAnchor(0.95, 0.34, -4.55, 0.10) },
            new GlowAnchor[] { new GlowAnchor(-0.3, 0.25, 6.6, 0.10), new GlowAnchor(-0.3, 0.25, -6.6, 0.10), new GlowAnchor(-5.72, 2.30, 1.86, 0.09), new GlowAnchor(-5.72, 2.30, -1.86, 0.09) },
            new GlowAnchor[] { new GlowAnchor(9.3, 1.32, 5.5, 0.11), new GlowAnchor(9.3, 1.32, -5.5, 0.11), new GlowAnchor(3.95, 0.30, 8.92, 0.10), new GlowAnchor(3.95, 0.30, -8.92, 0.10), new GlowAnchor(-8.5, 4.12, 4.88, 0.09), new GlowAnchor(-8.5, 4.12, -4.88, 0.09) }
        };
        private static readonly double[] ShipLength = { 8.8, 14.0, 22.0 };

        private struct StarDot { public double X, Y, Size, Alpha, Phase, Speed; }
        private struct StreakStar { public double NX, NY, Alpha; public int Layer; }
        private struct DustFx { public double NX, NY, Size, Alpha, Phase, SpeedX, SpeedY; }

        private sealed class FlashFx { public Vector3D Pos; public double Age, Life, Size; public int Team; }
        private sealed class SparkFx { public Vector3D Pos, Vel; public double Age, Life, Size; public bool Warm; }
        private sealed class SmokeFx { public Vector3D Pos, Vel; public double Age, Life, Size, Seed; }
        private sealed class RippleFx { public int Ship; public Vector3D Local; public double Age, Life, Strength; public bool Hull; public double Rot; }
        private sealed class SpawnFx { public Vector3D Pos; public double Age, Life; public int Team; }
        private sealed class DebrisFx { public Vector3D Pos, Vel, Axis; public double Age, Life, Size, Spin, Angle, Drag; public int Slot; }
        private sealed class CoreFx { public Vector3D Pos; public double Age, Life, Size; public int Team; public int Slot; }

        public bool HyperDone { get { return Hyperspace && HyperTime >= HyperDuration; } }

        public Scene(Config cfg, double width, double height, int seed)
        {
            Cfg = cfg;
            Seed = seed;
            fxRng = new Rng((seed ^ 0x2F6E2B1) + 17);
            W = Math.Max(64.0, width);
            H = Math.Max(64.0, height);
            Sim = new Simulation(cfg, seed);
            focus = new Vector3D(0, 0, -10);
            BuildRoot();
            SetSize(W, H);
            Root.SizeChanged += Root_SizeChanged;
            Step(0.0);
        }

        private static Matrix3D MakeHidden()
        {
            Matrix3D m = Matrix3D.Identity;
            m.M11 = 0; m.M22 = 0; m.M33 = 0;
            m.OffsetX = 0; m.OffsetY = 0; m.OffsetZ = -2000;
            return m;
        }

        private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double w = e.NewSize.Width, h = e.NewSize.Height;
            if (w < 32 || h < 32) return;
            if (Math.Abs(w - W) > 0.6 || Math.Abs(h - H) > 0.6) SetSize(w, h);
        }

        // =====================================================================
        //  Visual tree construction
        // =====================================================================
        private void BuildRoot()
        {
            Root = new Grid();
            Root.Background = new SolidColorBrush(Color.FromRgb(3, 5, 11));
            Root.ClipToBounds = true;
            Root.IsHitTestVisible = false;

            bgImage = new Image();
            bgImage.Stretch = Stretch.Fill;
            bgImage.IsHitTestVisible = false;
            Root.Children.Add(bgImage);

            starCanvas = new Canvas();
            starCanvas.IsHitTestVisible = false;
            starCanvas.ClipToBounds = true;
            Root.Children.Add(starCanvas);
            starFarT = new TranslateTransform();
            starMidT = new TranslateTransform();
            starNearT = new TranslateTransform();
            starFar = MakeStarImage(starFarT);
            starMid = MakeStarImage(starMidT);
            starNear = MakeStarImage(starNearT);
            starCanvas.Children.Add(starFar);
            starCanvas.Children.Add(starMid);
            starCanvas.Children.Add(starNear);

            twinkleLayer = new FxLayer(delegate(DrawingContext dc) { DrawTwinkles(dc); });
            Root.Children.Add(twinkleLayer);

            mats = new TeamMats[] { ShipFactory.BuildMats(0, Cfg), ShipFactory.BuildMats(1, Cfg) };

            // ---- planet viewport: isolated lighting so only a thin cool limb glows ----
            planetVp = new Viewport3D();
            planetVp.IsHitTestVisible = false;
            planetVp.ClipToBounds = true;
            camPlanet = new PerspectiveCamera(new Point3D(0, 14, 226), new Vector3D(0, -16, -242), new Vector3D(0, 1, 0), BaseFov);
            camPlanet.NearPlaneDistance = 1.0; camPlanet.FarPlaneDistance = 3000.0;
            planetVp.Camera = camPlanet;
            BuildPlanet(planetVp);
            Root.Children.Add(planetVp);

            planetFxLayer = new FxLayer(delegate(DrawingContext dc) { DrawPlanetFx(dc); });
            Root.Children.Add(planetFxLayer);

            // ---- main 3D viewport: ships, bolts, debris, explosion cores ----
            mainVp = new Viewport3D();
            mainVp.IsHitTestVisible = false;
            mainVp.ClipToBounds = true;
            camMain = new PerspectiveCamera(new Point3D(0, 14, 226), new Vector3D(0, -16, -242), new Vector3D(0, 1, 0), BaseFov);
            camMain.NearPlaneDistance = 0.8; camMain.FarPlaneDistance = 3000.0;
            mainVp.Camera = camMain;
            BuildMain(mainVp);
            Root.Children.Add(mainVp);
            BuildMainItems();

            glowLayer = new FxLayer(delegate(DrawingContext dc) { DrawGlowLayer(dc); });
            Root.Children.Add(glowLayer);

            vignetteImage = new Image();
            vignetteImage.Stretch = Stretch.Fill;
            vignetteImage.IsHitTestVisible = false;
            Root.Children.Add(vignetteImage);
        }

        private Image MakeStarImage(TranslateTransform t)
        {
            Image im = new Image();
            im.Stretch = Stretch.Fill;
            im.IsHitTestVisible = false;
            im.RenderTransform = t;
            im.SnapsToDevicePixels = false;
            Canvas.SetLeft(im, -StarMargin);
            Canvas.SetTop(im, -StarMargin);
            return im;
        }

        private static void AddLights(Viewport3D vp, params Light[] lights)
        {
            Model3DGroup g = new Model3DGroup();
            for (int i = 0; i < lights.Length; i++) g.Children.Add(lights[i]);
            g.Freeze();
            ModelVisual3D mv = new ModelVisual3D();
            mv.Content = g;
            vp.Children.Add(mv);
        }

        private static void BuildMain(Viewport3D vp)
        {
            AddLights(vp,
                new AmbientLight(Color.FromRgb(30, 36, 52)),
                new DirectionalLight(Color.FromRgb(226, 233, 248), new Vector3D(0.42, -0.62, -0.66)),
                new DirectionalLight(Color.FromRgb(88, 142, 235), new Vector3D(-0.82, -0.12, 0.34)),
                new DirectionalLight(Color.FromRgb(36, 30, 26), new Vector3D(0.25, 0.50, -0.80)));
        }

        private void BuildPlanet(Viewport3D vp)
        {
            AddLights(vp,
                new AmbientLight(Color.FromRgb(8, 11, 17)),
                new DirectionalLight(Color.FromRgb(118, 175, 246), new Vector3D(-0.86, -0.18, 0.18)),
                new DirectionalLight(Color.FromRgb(14, 20, 30), new Vector3D(0.55, -0.30, -0.80)));

            MeshGeometry3D mesh = BuildSphere(new Point3D(PlanetCenter.X, PlanetCenter.Y, PlanetCenter.Z), PlanetRadius, 28, 18);
            mesh.Freeze();
            MaterialGroup mg = new MaterialGroup();
            mg.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(74, 94, 122))));
            mg.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(110, 140, 180)), 30));
            mg.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(2, 4, 7))));
            mg.Freeze();
            GeometryModel3D gm = new GeometryModel3D(mesh, mg);
            gm.Freeze();
            Model3DGroup grp = new Model3DGroup();
            grp.Children.Add(gm);
            grp.Freeze();
            ModelVisual3D mv = new ModelVisual3D();
            mv.Content = grp;
            vp.Children.Add(mv);
        }

        private static MeshGeometry3D BuildSphere(Point3D c, double r, int lon, int lat)
        {
            MeshGeometry3D m = new MeshGeometry3D();
            for (int i = 0; i <= lat; i++)
            {
                double phi = -Math.PI * 0.5 + Math.PI * i / lat;
                double y = Math.Sin(phi), rr = Math.Cos(phi);
                for (int j = 0; j <= lon; j++)
                {
                    double th = 2.0 * Math.PI * j / lon;
                    double x = rr * Math.Cos(th), z = rr * Math.Sin(th);
                    m.Positions.Add(new Point3D(c.X + x * r, c.Y + y * r, c.Z + z * r));
                    m.Normals.Add(new Vector3D(x, y, z));
                }
            }
            for (int i = 0; i < lat; i++)
            {
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j;
                    int b = a + 1;
                    int cc = a + lon + 1;
                    int d = cc + 1;
                    Point3D pa = m.Positions[a], pb = m.Positions[b], pc = m.Positions[cc], pd = m.Positions[d];
                    Vector3D na = m.Normals[a];
                    Vector3D n1 = Vector3D.CrossProduct(pb - pa, pc - pa);
                    if (Vector3D.DotProduct(n1, na) < 0) { m.TriangleIndices.Add(a); m.TriangleIndices.Add(cc); m.TriangleIndices.Add(b); }
                    else { m.TriangleIndices.Add(a); m.TriangleIndices.Add(b); m.TriangleIndices.Add(cc); }
                    Vector3D n2 = Vector3D.CrossProduct(pc - pb, pd - pb);
                    if (Vector3D.DotProduct(n2, m.Normals[b]) < 0) { m.TriangleIndices.Add(b); m.TriangleIndices.Add(d); m.TriangleIndices.Add(cc); }
                    else { m.TriangleIndices.Add(b); m.TriangleIndices.Add(cc); m.TriangleIndices.Add(d); }
                }
            }
            return m;
        }

        private void BuildMainItems()
        {
            // ships: shared frozen geometry per team/class; one ModelVisual3D per ship
            shipModels = new Model3DGroup[2][];
            for (int t = 0; t < 2; t++)
            {
                shipModels[t] = new Model3DGroup[3];
                for (int c = 0; c < 3; c++) shipModels[t][c] = ShipFactory.Build(t, c, mats[t]);
            }
            int n = Sim.Ships.Count;
            shipVisuals = new ModelVisual3D[n];
            shipXforms = new MatrixTransform3D[n];
            for (int i = 0; i < n; i++)
            {
                Ship s = Sim.Ships[i];
                ModelVisual3D mv = new ModelVisual3D();
                mv.Content = shipModels[s.Team][s.Type];
                MatrixTransform3D mt = new MatrixTransform3D();
                mt.Matrix = HiddenMatrix;
                mv.Transform = mt;
                shipXforms[i] = mt;
                shipVisuals[i] = mv;
                mainVp.Children.Add(mv);
            }

            // bolts: pooled model visuals; content switches between two frozen team groups
            boltGroups = new Model3DGroup[] { BuildBoltGroup(0), BuildBoltGroup(1) };
            int bp = Sim.MaxBolts;
            boltVisuals = new ModelVisual3D[bp];
            boltXforms = new MatrixTransform3D[bp];
            boltPoolTeam = new int[bp];
            for (int i = 0; i < bp; i++)
            {
                ModelVisual3D mv = new ModelVisual3D();
                mv.Content = boltGroups[0];
                MatrixTransform3D mt = new MatrixTransform3D();
                mt.Matrix = HiddenMatrix;
                mv.Transform = mt;
                boltVisuals[i] = mv; boltXforms[i] = mt; boltPoolTeam[i] = -1;
                mainVp.Children.Add(mv);
            }

            // debris shards: pooled tetrahedra
            int sp = 96;
            Model3DGroup shardGroup = BuildShardGroup();
            shardVisuals = new ModelVisual3D[sp];
            shardXforms = new MatrixTransform3D[sp];
            shardUsed = new bool[sp];
            for (int i = 0; i < sp; i++)
            {
                ModelVisual3D mv = new ModelVisual3D();
                mv.Content = shardGroup;
                MatrixTransform3D mt = new MatrixTransform3D();
                mt.Matrix = HiddenMatrix;
                mv.Transform = mt;
                shardVisuals[i] = mv; shardXforms[i] = mt;
                mainVp.Children.Add(mv);
            }

            // explosion cores: pooled icosahedra with per-core emissive material (animated colour)
            int cp = 12;
            MeshGeometry3D icoMesh = BuildIcosa();
            icoMesh.Freeze();
            coreVisuals = new ModelVisual3D[cp];
            coreXforms = new MatrixTransform3D[cp];
            coreBrushes = new SolidColorBrush[cp];
            coreUsed = new bool[cp];
            for (int i = 0; i < cp; i++)
            {
                SolidColorBrush br = new SolidColorBrush(Colors.Black);
                EmissiveMaterial em = new EmissiveMaterial(br);
                GeometryModel3D gm = new GeometryModel3D(icoMesh, em);
                Model3DGroup g = new Model3DGroup();
                g.Children.Add(gm);
                ModelVisual3D mv = new ModelVisual3D();
                mv.Content = g;
                MatrixTransform3D mt = new MatrixTransform3D();
                mt.Matrix = HiddenMatrix;
                mv.Transform = mt;
                coreVisuals[i] = mv; coreXforms[i] = mt; coreBrushes[i] = br;
                mainVp.Children.Add(mv);
            }
        }

        private Model3DGroup BuildBoltGroup(int team)
        {
            TeamMats tm = mats[team];
            Geo coreG = new Geo();
            GeoKit.Octa(coreG, 0, 0, 0, 0.52, 0.16, 0.16);
            MeshGeometry3D coreMesh = coreG.ToMesh(); coreMesh.Freeze();
            Geo sheathG = new Geo();
            GeoKit.Octa(sheathG, 0, 0, 0, 0.42, 0.50, 0.50);
            MeshGeometry3D sheathMesh = sheathG.ToMesh(); sheathMesh.Freeze();

            Material coreMat = ShipFactory.Emissive(tm.LaserCore);
            MaterialGroup sg = new MaterialGroup();
            sg.Children.Add(new EmissiveMaterial(new SolidColorBrush(tm.LaserHalo)));
            sg.Children.Add(new DiffuseMaterial(new SolidColorBrush(GeoMath.Mul(tm.LaserHalo, 0.45))));
            sg.Freeze();

            Model3DGroup g = new Model3DGroup();
            g.Children.Add(new GeometryModel3D(coreMesh, coreMat));
            g.Children.Add(new GeometryModel3D(sheathMesh, sg));
            g.Freeze();
            return g;
        }

        private static Model3DGroup BuildShardGroup()
        {
            Geo g = new Geo();
            Point3D[] v = new Point3D[] {
                new Point3D(0.62, 0.05, 0.08), new Point3D(-0.38, 0.42, 0.16),
                new Point3D(-0.22, -0.36, 0.38), new Point3D(0.02, -0.08, -0.62)
            };
            Point3D c = new Point3D((v[0].X + v[1].X + v[2].X + v[3].X) / 4, (v[0].Y + v[1].Y + v[2].Y + v[3].Y) / 4, (v[0].Z + v[1].Z + v[2].Z + v[3].Z) / 4);
            int[][] f = new int[][] { new int[] { 0, 1, 2 }, new int[] { 0, 3, 1 }, new int[] { 1, 3, 2 }, new int[] { 2, 3, 0 } };
            for (int i = 0; i < 4; i++)
            {
                Point3D a = v[f[i][0]], b = v[f[i][1]], d = v[f[i][2]];
                Point3D fc = new Point3D((a.X + b.X + d.X) / 3, (a.Y + b.Y + d.Y) / 3, (a.Z + b.Z + d.Z) / 3);
                g.Tri(a, b, d, GeoMath.V(fc) - GeoMath.V(c));
            }
            MeshGeometry3D m = g.ToMesh(); m.Freeze();
            MaterialGroup mg = new MaterialGroup();
            mg.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(255, 150, 74))));
            mg.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(170, 90, 45))));
            mg.Freeze();
            Model3DGroup grp = new Model3DGroup();
            grp.Children.Add(new GeometryModel3D(m, mg));
            grp.Freeze();
            return grp;
        }

        private static MeshGeometry3D BuildIcosa()
        {
            double p = (1.0 + Math.Sqrt(5.0)) * 0.5;
            double[] raw = new double[] {
                -1, p, 0,   1, p, 0,   -1, -p, 0,   1, -p, 0,
                0, -1, p,   0, 1, p,   0, -1, -p,  0, 1, -p,
                p, 0, -1,   p, 0, 1,   -p, 0, -1,  -p, 0, 1
            };
            double len = Math.Sqrt(1 + p * p);
            Point3D[] v = new Point3D[12];
            for (int i = 0; i < 12; i++) v[i] = new Point3D(raw[i * 3] / len, raw[i * 3 + 1] / len, raw[i * 3 + 2] / len);
            int[][] f = new int[][] {
                new int[]{0,11,5}, new int[]{0,5,1}, new int[]{0,1,7}, new int[]{0,7,10}, new int[]{0,10,11},
                new int[]{1,5,9}, new int[]{5,11,4}, new int[]{11,10,2}, new int[]{10,7,6}, new int[]{7,1,8},
                new int[]{3,9,4}, new int[]{3,4,2}, new int[]{3,2,6}, new int[]{3,6,8}, new int[]{3,8,9},
                new int[]{4,9,5}, new int[]{2,4,11}, new int[]{6,2,10}, new int[]{8,6,7}, new int[]{9,8,1}
            };
            Geo g = new Geo();
            for (int i = 0; i < f.Length; i++)
            {
                Point3D a = v[f[i][0]], b = v[f[i][1]], d = v[f[i][2]];
                Point3D fc = new Point3D((a.X + b.X + d.X) / 3, (a.Y + b.Y + d.Y) / 3, (a.Z + b.Z + d.Z) / 3);
                g.Tri(a, b, d, GeoMath.V(fc));
            }
            return g.ToMesh();
        }

        // =====================================================================
        //  Sizing: background, stars, dust, vignette; star layer parallax bases
        // =====================================================================
        public void SetSize(double w, double h)
        {
            W = Math.Max(64.0, w);
            H = Math.Max(64.0, h);
            RebuildBackground();
            RebuildStars();
            RebuildVignette();
            RebuildDust();
            ComputeStarBases();
            UpdateCamera();
            InvalidateAll();
        }

        private void InvalidateAll()
        {
            if (twinkleLayer != null) twinkleLayer.InvalidateVisual();
            if (planetFxLayer != null) planetFxLayer.InvalidateVisual();
            if (glowLayer != null) glowLayer.InvalidateVisual();
        }

        private static BitmapSource RenderBitmap(int w, int h, Action<DrawingContext> draw)
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen()) draw(dc);
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private static Color WithA(Color c, double a)
        {
            int v = (int)Math.Round(Math.Max(0, Math.Min(1, a)) * 255.0);
            return Color.FromArgb((byte)v, c.R, c.G, c.B);
        }

        private static RadialGradientBrush SoftBlob(double cx, double cy, double rx, double ry, Color c, double peak)
        {
            RadialGradientBrush b = new RadialGradientBrush();
            b.Center = new Point(cx, cy);
            b.GradientOrigin = new Point(cx, cy);
            b.RadiusX = Math.Max(1, rx);
            b.RadiusY = Math.Max(1, ry);
            b.MappingMode = BrushMappingMode.Absolute;
            GradientStopCollection gs = new GradientStopCollection();
            gs.Add(new GradientStop(WithA(c, peak), 0.0));
            gs.Add(new GradientStop(WithA(c, peak * 0.62), 0.42));
            gs.Add(new GradientStop(WithA(c, peak * 0.22), 0.72));
            gs.Add(new GradientStop(WithA(c, 0.0), 1.0));
            b.GradientStops = gs;
            b.Freeze();
            return b;
        }

        private static void Blob(DrawingContext dc, double cx, double cy, double rx, double ry, double rot, Color c, double peak)
        {
            dc.PushTransform(new RotateTransform(rot, cx, cy));
            dc.DrawEllipse(SoftBlob(cx, cy, rx, ry, c, peak), null, new Point(cx, cy), rx, ry);
            dc.Pop();
        }

        private void RebuildBackground()
        {
            int w = (int)Math.Round(W), h = (int)Math.Round(H);
            if (w < 8 || h < 8) return;
            double nf = Cfg.NebulaFactor;
            double na = nf <= 0 ? 0 : 0.30 + 0.70 * nf;
            bgImage.Source = RenderBitmap(w, h, delegate(DrawingContext dc)
            {
                LinearGradientBrush bg = new LinearGradientBrush();
                bg.StartPoint = new Point(0, 0); bg.EndPoint = new Point(0, 1);
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(6, 9, 18), 0.0));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(7, 10, 20), 0.42));
                bg.GradientStops.Add(new GradientStop(Color.FromRgb(4, 6, 13), 1.0));
                dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));

                // broad ink-blue ambient washes
                Blob(dc, w * 0.26, h * 0.40, w * 0.46, h * 0.55, 0, Color.FromRgb(10, 22, 38), 0.55);
                Blob(dc, w * 0.78, h * 0.32, w * 0.42, h * 0.52, 0, Color.FromRgb(14, 16, 34), 0.48);
                Blob(dc, w * 0.56, h * 0.88, w * 0.50, h * 0.34, 0, Color.FromRgb(6, 14, 26), 0.5);

                if (na > 0.001)
                {
                    // very faint milky band, then muted blue/teal/plum clouds
                    Blob(dc, w * 0.50, h * 0.52, w * 0.95, h * 0.13, -0.34, Color.FromRgb(24, 38, 60), 0.34 * na);
                    Blob(dc, w * 0.30, h * 0.34, w * 0.34, h * 0.22, -0.32, Color.FromRgb(28, 60, 94), 0.60 * na);
                    Blob(dc, w * 0.69, h * 0.23, w * 0.30, h * 0.18, 0.38, Color.FromRgb(48, 34, 78), 0.48 * na);
                    Blob(dc, w * 0.58, h * 0.62, w * 0.27, h * 0.20, -0.52, Color.FromRgb(16, 68, 78), 0.44 * na);
                    Blob(dc, w * 0.82, h * 0.50, w * 0.19, h * 0.11, 0.20, Color.FromRgb(82, 44, 40), 0.34 * na);
                    Blob(dc, w * 0.15, h * 0.67, w * 0.30, h * 0.22, 0.14, Color.FromRgb(24, 42, 84), 0.42 * na);
                    Blob(dc, w * 0.47, h * 0.87, w * 0.36, h * 0.17, 0.02, Color.FromRgb(17, 34, 58), 0.46 * na);
                    // small brighter knots
                    Blob(dc, w * 0.235, h * 0.335, w * 0.13, h * 0.075, -0.30, Color.FromRgb(64, 112, 152), 0.30 * na);
                    Blob(dc, w * 0.705, h * 0.205, w * 0.09, h * 0.055, 0.36, Color.FromRgb(112, 72, 132), 0.26 * na);
                    Blob(dc, w * 0.615, h * 0.64, w * 0.08, h * 0.05, -0.42, Color.FromRgb(52, 122, 132), 0.24 * na);
                    // dust lanes carve depth through the clouds
                    Blob(dc, w * 0.42, h * 0.41, w * 0.30, h * 0.030, -0.46, Color.FromRgb(2, 4, 9), 0.62 * na);
                    Blob(dc, w * 0.63, h * 0.39, w * 0.26, h * 0.026, 0.16, Color.FromRgb(2, 4, 9), 0.58 * na);
                    Blob(dc, w * 0.55, h * 0.72, w * 0.32, h * 0.028, 0.12, Color.FromRgb(2, 4, 9), 0.55 * na);
                }
            });
        }

        private void RebuildVignette()
        {
            int w = (int)Math.Round(W), h = (int)Math.Round(H);
            if (w < 8 || h < 8) return;
            vignetteImage.Source = RenderBitmap(w, h, delegate(DrawingContext dc)
            {
                RadialGradientBrush v = new RadialGradientBrush();
                v.Center = new Point(w * 0.5, h * 0.47);
                v.GradientOrigin = new Point(w * 0.5, h * 0.47);
                v.RadiusX = w * 0.74;
                v.RadiusY = h * 0.84;
                v.MappingMode = BrushMappingMode.Absolute;
                v.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0));
                v.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.56));
                v.GradientStops.Add(new GradientStop(Color.FromArgb(70, 1, 2, 6), 0.82));
                v.GradientStops.Add(new GradientStop(Color.FromArgb(176, 1, 2, 6), 1.0));
                dc.DrawRectangle(v, null, new Rect(0, 0, w, h));
                LinearGradientBrush top = new LinearGradientBrush();
                top.StartPoint = new Point(0, 0); top.EndPoint = new Point(0, 1);
                top.GradientStops.Add(new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.0));
                top.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1.0));
                dc.DrawRectangle(top, null, new Rect(0, 0, w, h * 0.14));
                LinearGradientBrush bot = new LinearGradientBrush();
                bot.StartPoint = new Point(0, 0); bot.EndPoint = new Point(0, 1);
                bot.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.0));
                bot.GradientStops.Add(new GradientStop(Color.FromArgb(120, 0, 0, 0), 1.0));
                dc.DrawRectangle(bot, null, new Rect(0, h * 0.82, w, h * 0.18));
            });
        }

        private void RebuildDust()
        {
            dust.Clear();
            double df = Cfg.DepthFactor;
            if (df <= 0.001) return;
            int count = (int)Math.Round(30 * df);
            Rng r = new Rng(0x0D057);
            for (int i = 0; i < count; i++)
            {
                DustFx d = new DustFx();
                d.NX = r.Next01(); d.NY = r.Next01();
                d.Size = r.Range(5.0, 16.0) * (0.55 + 0.9 * r.Next01());
                d.Alpha = r.Range(0.035, 0.10) * (0.4 + 0.6 * df);
                d.Phase = r.Range(0, 6.2832);
                d.SpeedX = r.Range(-0.035, 0.035);
                d.SpeedY = r.Range(-0.018, 0.018);
                dust.Add(d);
            }
        }

        private void RebuildStars()
        {
            int bw = (int)Math.Round(W) + StarMargin * 2;
            int bh = (int)Math.Round(H) + StarMargin * 2;
            twinkles.Clear();
            streakStars.Clear();
            double sf = Cfg.StarFactor;
            if (sf <= 0.001)
            {
                starFar.Source = null; starMid.Source = null; starNear.Source = null;
                return;
            }
            double area = (W * H) / (1440.0 * 860.0);
            double sc = Math.Pow(sf, 0.9);
            int[] counts = new int[3];
            counts[0] = (int)Math.Round(560 * sc * area);
            counts[1] = (int)Math.Round(230 * sc * area);
            counts[2] = (int)Math.Round(72 * sc * area);
            double bloomF = Cfg.BloomFactor;
            double pxScale = Math.Max(0.75, W / 1440.0);
            byte[][] colors = new byte[][] {
                new byte[]{236, 240, 255}, new byte[]{204, 222, 255}, new byte[]{188, 232, 255},
                new byte[]{255, 238, 214}, new byte[]{224, 214, 255}, new byte[]{255, 255, 255}
            };
            Rng[] rngs = new Rng[] { new Rng(0x51A7F0), new Rng(0x51A7F1), new Rng(0x51A7F2) };
            Image[] imgs = new Image[] { starFar, starMid, starNear };
            for (int layer = 0; layer < 3; layer++)
            {
                Rng r = rngs[layer];
                int n = counts[layer];
                int finalLayer = layer;
                BitmapSource bmp = RenderBitmap(bw, bh, delegate(DrawingContext dc)
                {
                    for (int i = 0; i < n; i++)
                    {
                        double x = r.Range(0, bw), y = r.Range(0, bh);
                        double pick = r.Next01();
                        double alphaBase, radBase;
                        if (finalLayer == 0) { alphaBase = 0.10 + 0.40 * r.Next01() * r.Next01(); radBase = 0.42 + 0.40 * r.Next01(); }
                        else if (finalLayer == 1) { alphaBase = 0.16 + 0.55 * r.Next01() * r.Next01(); radBase = 0.50 + 0.62 * r.Next01(); }
                        else { alphaBase = 0.34 + 0.60 * r.Next01(); radBase = 0.72 + 0.85 * r.Next01(); if (pick > 0.92) radBase = 1.9; }
                        int ci = (int)(r.Next01() * colors.Length); if (ci >= colors.Length) ci = colors.Length - 1;
                        byte[] c = colors[ci];
                        double rad = radBase * pxScale;
                        double a = alphaBase * (0.78 + 0.22 * r.Next01());
                        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(a * 255), c[0], c[1], c[2])), null, new Point(x, y), rad, rad);
                        bool bright = (finalLayer == 2 && alphaBase > 0.72) || (finalLayer == 1 && alphaBase > 0.62);
                        if (bright && bloomF > 0.01)
                        {
                            double hr = rad * (2.2 + 4.2 * bloomF);
                            double ha = (0.10 + 0.22 * bloomF) * alphaBase;
                            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(ha * 255), c[0], c[1], c[2])), null, new Point(x, y), hr, hr);
                        }
                        if (finalLayer == 2 && twinkles.Count < 26 && r.Next01() < 0.35)
                        {
                            StarDot sd = new StarDot();
                            sd.X = x; sd.Y = y; sd.Size = Math.Max(1.6, rad); sd.Alpha = Math.Min(1.0, alphaBase + 0.15);
                            sd.Phase = r.Range(0, 6.2832); sd.Speed = r.Range(0.7, 1.9);
                            twinkles.Add(sd);
                        }
                        if (streakStars.Count < 170 && r.Next01() < (finalLayer == 0 ? 0.14 : 0.26))
                        {
                            StreakStar ss = new StreakStar();
                            ss.NX = (x - StarMargin) / W;
                            ss.NY = (y - StarMargin) / H;
                            ss.Alpha = Math.Min(1.0, 0.35 + alphaBase);
                            ss.Layer = finalLayer;
                            streakStars.Add(ss);
                        }
                    }
                });
                imgs[layer].Source = bmp;
                imgs[layer].Width = bw;
                imgs[layer].Height = bh;
            }
        }

        private void ComputeStarBases()
        {
            // reference points far along the base view direction, used for the
            // parallax translation of each pre-rendered star layer
            Vector3D bf = GeoMath.Norm(BaseLook - BaseCam);
            Vector3D br = GeoMath.Norm(Vector3D.CrossProduct(bf, WorldUp));
            Vector3D bu = Vector3D.CrossProduct(br, bf);
            double f = (W * 0.5) / Math.Tan(BaseFov * Math.PI / 360.0);
            for (int i = 0; i < 3; i++)
            {
                Vector3D p = BaseCam + bf * StarDist[i];
                Vector3D d = p - BaseCam;
                starBaseX[i] = W * 0.5 + Vector3D.DotProduct(d, br) / Vector3D.DotProduct(d, bf) * f;
                starBaseY[i] = H * 0.5 - Vector3D.DotProduct(d, bu) / Vector3D.DotProduct(d, bf) * f;
            }
        }

        // =====================================================================
        //  Camera, projection, parallax
        // =====================================================================
        private Vector3D LayerRefPoint(int layer)
        {
            return BaseCam + GeoMath.Norm(BaseLook - BaseCam) * StarDist[layer];
        }

        private void UpdateCamera()
        {
            double drift = Cfg.DriftFactor;
            double a = RealTime * 0.112;
            Vector3D off = new Vector3D(
                16.0 * (Math.Sin(a + 0.6) + 0.30 * Math.Sin(a * 2.1 + 2.2)),
                7.0 * (Math.Sin(a * 0.83 + 2.3) + 0.35 * Math.Sin(a * 1.7 + 0.4)),
                9.0 * Math.Sin(a * 0.67 + 1.1)) * drift;
            Vector3D track = new Vector3D(
                Simulation.ClampD(focus.X * 0.42, -11, 11),
                Simulation.ClampD(focus.Y * 0.38, -6, 6),
                Simulation.ClampD(focus.Z * 0.28, -9, 9)) * drift;
            camPos = BaseCam + off;
            Vector3D look = BaseLook + track;
            camF = GeoMath.Norm(look - camPos);
            camR = GeoMath.Norm(Vector3D.CrossProduct(camF, WorldUp));
            camU = Vector3D.CrossProduct(camR, camF);
            double fov = BaseFov + drift * 1.1 * Math.Sin(a * 0.51 + 0.9);
            double hyperU = 0;
            if (Hyperspace)
            {
                hyperU = Simulation.ClampD(HyperTime / HyperDuration, 0, 1);
                double e = hyperU * hyperU * (3.0 - 2.0 * hyperU);
                fov = fov + (58.0 - fov) * e;
            }
            camFocal = (W * 0.5) / Math.Tan(fov * Math.PI / 360.0);
            Point3D cp = new Point3D(camPos.X, camPos.Y, camPos.Z);
            Vector3D ld = look - camPos;
            if (camMain != null)
            {
                camMain.Position = cp; camMain.LookDirection = ld; camMain.UpDirection = WorldUp; camMain.FieldOfView = fov;
                camPlanet.Position = cp; camPlanet.LookDirection = ld; camPlanet.UpDirection = WorldUp; camPlanet.FieldOfView = fov;
            }

            // planet projection (for the 2D atmosphere rim & ice-dust arcs)
            Vector3D pd = PlanetCenter - camPos;
            double pdepth = Vector3D.DotProduct(pd, camF);
            planetVisible = pdepth > 40;
            if (planetVisible)
            {
                planetSX = W * 0.5 + Vector3D.DotProduct(pd, camR) / pdepth * camFocal;
                planetSY = H * 0.5 - Vector3D.DotProduct(pd, camU) / pdepth * camFocal;
                double dist = pd.Length;
                double ang = Math.Asin(Math.Min(0.95, PlanetRadius / Math.Max(1.0, dist)));
                planetR = Math.Tan(ang) * camFocal * (pdepth / Math.Max(1.0, Math.Sqrt(Math.Max(1.0, dist * dist - PlanetRadius * PlanetRadius))));
                if (planetR < 4) planetVisible = false;
            }

            // star layer parallax translation
            for (int i = 0; i < 3; i++)
            {
                Vector3D p = LayerRefPoint(i);
                Vector3D d = p - camPos;
                double z = Vector3D.DotProduct(d, camF);
                if (z < 1) z = 1;
                double sx = W * 0.5 + Vector3D.DotProduct(d, camR) / z * camFocal;
                double sy = H * 0.5 - Vector3D.DotProduct(d, camU) / z * camFocal;
                double gain;
                double df = Cfg.DepthFactor;
                if (i == 0) gain = 0.55 + 0.45 * df;
                else if (i == 1) gain = 0.45 + 0.65 * df;
                else gain = 0.30 + 1.00 * df;
                double ox = Simulation.ClampD((sx - starBaseX[i]) * gain, -(StarMargin - 8), StarMargin - 8);
                double oy = Simulation.ClampD((sy - starBaseY[i]) * gain, -(StarMargin - 8), StarMargin - 8);
                starOffX[i] = ox; starOffY[i] = oy;
            }
            starFarT.X = starOffX[0]; starFarT.Y = starOffY[0];
            starMidT.X = starOffX[1]; starMidT.Y = starOffY[1];
            starNearT.X = starOffX[2]; starNearT.Y = starOffY[2];

            // large-scale fade during the hyperspace exit
            double so = 1.0;
            if (Hyperspace && hyperU > 0)
            {
                so = Math.Max(0.0, 1.0 - 0.75 * hyperU);
                bgImage.Opacity = 1.0 - 0.45 * hyperU;
            }
            else
            {
                bgImage.Opacity = 1.0;
            }
            starCanvas.Opacity = so;
            twinkleLayer.Opacity = so;
            planetVp.Opacity = so;
            planetFxLayer.Opacity = so;
        }

        private bool Project(Vector3D p, out double sx, out double sy, out double depth)
        {
            Vector3D d = p - camPos;
            depth = Vector3D.DotProduct(d, camF);
            sx = 0; sy = 0;
            if (depth < 2.0) return false;
            sx = W * 0.5 + Vector3D.DotProduct(d, camR) / depth * camFocal;
            sy = H * 0.5 - Vector3D.DotProduct(d, camU) / depth * camFocal;
            return true;
        }

        // =====================================================================
        //  Simulation step, transform sync, FX update
        // =====================================================================
        public void Step(double dtReal)
        {
            double dt = dtReal;
            if (dt < 0) dt = 0;
            if (dt > 0.1) dt = 0.1;
            RealTime += dt;
            if (!Hyperspace)
            {
                Sim.Update(dt);
                HandleEvents();
                UpdateFocus(dt);
                UpdateFx(dt);
            }
            else
            {
                HyperTime += dt;
            }
            UpdateCamera();
            UpdateShipVisuals();
            UpdateBoltVisuals();
            if (!Hyperspace) { UpdateFxVisuals(); }
            InvalidateAll();
        }

        private void UpdateFocus(double dt)
        {
            Vector3D sum = new Vector3D(0, 0, 0);
            int n = 0;
            for (int i = 0; i < Sim.Ships.Count; i++)
            {
                Ship s = Sim.Ships[i];
                if (!s.Alive) continue;
                sum += s.Pos; n++;
            }
            if (n == 0) return;
            Vector3D target = sum / n;
            target.X = Simulation.ClampD(target.X, -28, 28);
            target.Y = Simulation.ClampD(target.Y, -14, 14);
            target.Z = Simulation.ClampD(target.Z, -30, 20);
            double k = 1.0 - Math.Exp(-0.26 * dt);
            focus += (target - focus) * k;
        }

        public static Matrix3D ShipMatrix(Ship s, double scaleX, double scaleY, double scaleZ, Vector3D pos)
        {
            Vector3D f = s.Fwd; f.Normalize();
            Vector3D right0 = Vector3D.CrossProduct(f, WorldUp);
            if (right0.LengthSquared < 1e-6) right0 = new Vector3D(0, 0, 1);
            right0.Normalize();
            Vector3D up0 = Vector3D.CrossProduct(right0, f); up0.Normalize();
            double cb = Math.Cos(s.Bank), sb = Math.Sin(s.Bank);
            Vector3D up = up0 * cb + right0 * sb;
            Vector3D right = Vector3D.CrossProduct(f, up); right.Normalize();
            Matrix3D m = Matrix3D.Identity;
            m.M11 = f.X * scaleX; m.M12 = f.Y * scaleX; m.M13 = f.Z * scaleX;
            m.M21 = up.X * scaleY; m.M22 = up.Y * scaleY; m.M23 = up.Z * scaleY;
            m.M31 = right.X * scaleZ; m.M32 = right.Y * scaleZ; m.M33 = right.Z * scaleZ;
            m.OffsetX = pos.X; m.OffsetY = pos.Y; m.OffsetZ = pos.Z;
            return m;
        }

        private void UpdateShipVisuals()
        {
            int n = Sim.Ships.Count;
            double hu = 0;
            if (Hyperspace) hu = Simulation.ClampD(HyperTime / HyperDuration, 0, 1);
            for (int i = 0; i < n; i++)
            {
                Ship s = Sim.Ships[i];
                if (!s.Alive)
                {
                    shipXforms[i].Matrix = HiddenMatrix;
                    continue;
                }
                if (Hyperspace)
                {
                    Vector3D dir = s.Pos - new Vector3D(0, 0, 20);
                    if (dir.LengthSquared < 1e-6) dir = s.Fwd;
                    dir.Normalize();
                    dir = GeoMath.Norm(dir * 0.82 + s.Fwd * 0.35);
                    double dist = 470.0 * hu * hu + 55.0 * hu;
                    Vector3D pos = s.Pos + dir * dist;
                    double stretch = 1.0 + 7.0 * hu * hu;
                    Matrix3D m = Matrix3D.Identity;
                    Vector3D right0 = Vector3D.CrossProduct(dir, WorldUp);
                    if (right0.LengthSquared < 1e-6) right0 = new Vector3D(0, 0, 1);
                    right0.Normalize();
                    Vector3D up = Vector3D.CrossProduct(right0, dir); up.Normalize();
                    m.M11 = dir.X * stretch; m.M12 = dir.Y * stretch; m.M13 = dir.Z * stretch;
                    m.M21 = up.X; m.M22 = up.Y; m.M23 = up.Z;
                    m.M31 = right0.X; m.M32 = right0.Y; m.M33 = right0.Z;
                    m.OffsetX = pos.X; m.OffsetY = pos.Y; m.OffsetZ = pos.Z;
                    shipXforms[i].Matrix = m;
                }
                else
                {
                    shipXforms[i].Matrix = ShipMatrix(s, 1, 1, 1, s.Pos);
                }
            }
        }

        private void UpdateBoltVisuals()
        {
            int bp = boltVisuals.Length;
            if (Hyperspace)
            {
                for (int i = 0; i < bp; i++) boltXforms[i].Matrix = HiddenMatrix;
                return;
            }
            int count = Sim.Bolts.Count;
            int used = Math.Min(count, bp);
            for (int i = 0; i < used; i++)
            {
                Bolt b = Sim.Bolts[i];
                int team = b.Team;
                if (boltPoolTeam[i] != team)
                {
                    boltVisuals[i].Content = boltGroups[team];
                    boltPoolTeam[i] = team;
                }
                Vector3D dir = b.Dir; dir.Normalize();
                Vector3D right0 = Vector3D.CrossProduct(dir, WorldUp);
                if (right0.LengthSquared < 1e-6) right0 = new Vector3D(0, 0, 1);
                right0.Normalize();
                Vector3D up = Vector3D.CrossProduct(right0, dir); up.Normalize();
                Vector3D center = b.Pos - dir * (b.Length * 0.5);
                Matrix3D m = Matrix3D.Identity;
                m.M11 = dir.X * b.Length; m.M12 = dir.Y * b.Length; m.M13 = dir.Z * b.Length;
                m.M21 = up.X * b.Thickness; m.M22 = up.Y * b.Thickness; m.M23 = up.Z * b.Thickness;
                m.M31 = right0.X * b.Thickness; m.M32 = right0.Y * b.Thickness; m.M33 = right0.Z * b.Thickness;
                m.OffsetX = center.X; m.OffsetY = center.Y; m.OffsetZ = center.Z;
                boltXforms[i].Matrix = m;
            }
            for (int i = used; i < bp; i++) boltXforms[i].Matrix = HiddenMatrix;
        }

        private void HandleEvents()
        {
            List<SimEvent> evs = Sim.Events;
            for (int i = 0; i < evs.Count; i++)
            {
                SimEvent ev = evs[i];
                if (ev.Kind == Simulation.EvShieldHit)
                {
                    AddRipple(ev.Ship, ev.Local, 1.0, false);
                }
                else if (ev.Kind == Simulation.EvShieldBreak)
                {
                    AddRipple(ev.Ship, ev.Local, 1.5, false);
                }
                else if (ev.Kind == Simulation.EvHullHit)
                {
                    AddRipple(ev.Ship, ev.Local, 1.1, true);
                    AddSparks(ev.Pos, GeoMath.Norm(ev.Dir), 4 + RngInt(4), 12.0, 34.0, 0.7, 1.8, true);
                }
                else if (ev.Kind == Simulation.EvKill)
                {
                    SpawnExplosion(ev);
                }
                else if (ev.Kind == Simulation.EvSpawn)
                {
                    AddSpawn(ev.Pos, ev.Team);
                }
            }
        }

        private int RngInt(int max)
        {
            return fxRng.Int(max);
        }

        private void AddRipple(int shipIndex, Vector3D local, double strength, bool hull)
        {
            if (shipIndex < 0 || shipIndex >= Sim.Ships.Count) return;
            if (ripples.Count >= 28) ripples.RemoveAt(0);
            RippleFx r = new RippleFx();
            r.Ship = shipIndex;
            r.Local = local;
            r.Age = 0;
            r.Life = hull ? 0.26 : 0.34 + 0.05 * (strength - 1.0);
            r.Strength = strength;
            r.Hull = hull;
            r.Rot = fxRng.Range(0, 6.2832);
            ripples.Add(r);
        }

        private void AddSparks(Vector3D pos, Vector3D dir, int count, double speedMin, double speedMax, double sizeMin, double sizeMax, bool warm)
        {
            for (int i = 0; i < count; i++)
            {
                if (sparks.Count >= 170) sparks.RemoveAt(0);
                SparkFx sp = new SparkFx();
                Vector3D rnd = new Vector3D(fxRng.Range(-1, 1), fxRng.Range(-1, 1), fxRng.Range(-1, 1));
                if (rnd.LengthSquared < 1e-6) rnd = new Vector3D(0, 1, 0);
                rnd.Normalize();
                sp.Pos = pos + rnd * fxRng.Range(0.0, 0.7);
                sp.Vel = rnd * fxRng.Range(speedMin, speedMax) + dir * fxRng.Range(4.0, 16.0);
                sp.Age = 0;
                sp.Life = fxRng.Range(0.22, 0.62);
                sp.Size = fxRng.Range(sizeMin, sizeMax);
                sp.Warm = warm || fxRng.Chance(0.6);
                sparks.Add(sp);
            }
        }

        private void AddSmoke(Vector3D pos, Vector3D dir, int count, double baseSize)
        {
            for (int i = 0; i < count; i++)
            {
                if (smokes.Count >= 110) smokes.RemoveAt(0);
                SmokeFx s = new SmokeFx();
                Vector3D rnd = new Vector3D(fxRng.Range(-1, 1), fxRng.Range(-1, 1), fxRng.Range(-1, 1));
                if (rnd.LengthSquared < 1e-6) rnd = new Vector3D(0, 1, 0);
                rnd.Normalize();
                s.Pos = pos + rnd * fxRng.Range(0.2, baseSize * 0.5);
                s.Vel = rnd * fxRng.Range(2.5, 11.0) + dir * fxRng.Range(2.0, 9.0);
                s.Age = 0;
                s.Life = fxRng.Range(0.50, 1.05);
                s.Size = baseSize * fxRng.Range(0.55, 1.25);
                s.Seed = fxRng.Range(0, 100);
                smokes.Add(s);
            }
        }

        private void AddFlash(Vector3D pos, double size, int team)
        {
            if (flashes.Count >= 12) flashes.RemoveAt(0);
            FlashFx f = new FlashFx();
            f.Pos = pos; f.Size = size; f.Team = team; f.Age = 0; f.Life = 0.36;
            flashes.Add(f);
        }

        private void AddSpawn(Vector3D pos, int team)
        {
            if (spawns.Count >= 16) spawns.RemoveAt(0);
            SpawnFx s = new SpawnFx();
            s.Pos = pos; s.Team = team; s.Age = 0; s.Life = 0.85;
            spawns.Add(s);
        }

        private void SpawnExplosion(SimEvent ev)
        {
            double ex = Cfg.ExplosionFactor;
            if (ex <= 0.001) return;                        // explosion=0 -> no explosion visuals
            int type = ev.Type;
            double baseSize = type == 0 ? 2.3 : (type == 1 ? 3.4 : 5.6);
            Vector3D dir = ev.Dir; if (dir.LengthSquared < 1e-6) dir = new Vector3D(0, 0, -1); dir.Normalize();
            Vector3D pos = ev.Pos;

            AddFlash(pos, baseSize * 4.4 * (0.65 + 0.6 * ex), ev.Team);

            int smokeN = 4 + type * 4 + (int)Math.Round(3 * ex);
            if (smokeN > 14) smokeN = 14;
            AddSmoke(pos, dir, smokeN, baseSize * (1.15 + 0.35 * ex));

            int sparkN = (int)Math.Round((10 + type * 9) * (0.35 + 0.65 * ex));
            if (sparkN > 1) AddSparks(pos, dir, sparkN, 22.0, 68.0, 1.1, 2.8, true);

            int debrisN = (int)Math.Round((7 + type * 6) * (0.30 + 0.70 * ex));
            Vector3D side = Vector3D.CrossProduct(dir, WorldUp);
            if (side.LengthSquared < 1e-6) side = new Vector3D(1, 0, 0);
            side.Normalize();
            Vector3D upv = Vector3D.CrossProduct(side, dir); upv.Normalize();
            for (int i = 0; i < debrisN; i++)
            {
                int slot = -1;
                for (int j = 0; j < shardUsed.Length; j++) { if (!shardUsed[j]) { slot = j; break; } }
                if (slot < 0) break;
                DebrisFx d = new DebrisFx();
                double ang = fxRng.Range(0, 6.2832);
                double lat = fxRng.Range(-0.8, 0.8);
                Vector3D rnd = GeoMath.Norm(side * Math.Cos(ang) + upv * Math.Sin(ang) * 0.7 + dir * lat * 0.6);
                d.Pos = pos + rnd * fxRng.Range(0.1, baseSize * 0.55);
                d.Vel = rnd * fxRng.Range(13.0, 46.0) + dir * fxRng.Range(6.0, 26.0) + new Vector3D(0, fxRng.Range(0, 8), 0);
                d.Axis = GeoMath.Norm(new Vector3D(fxRng.Range(-1, 1), fxRng.Range(-1, 1), fxRng.Range(-1, 1)));
                d.Age = 0;
                d.Life = fxRng.Range(0.45, 1.05);
                d.Size = fxRng.Range(0.35, 0.95) * (0.75 + 0.35 * type);
                d.Angle = fxRng.Range(0, 6.2832);
                d.Spin = fxRng.Range(-7.0, 7.0);
                d.Drag = fxRng.Range(0.7, 1.5);
                d.Slot = slot;
                shardUsed[slot] = true;
                debris.Add(d);
            }

            int coreSlot = -1;
            for (int j = 0; j < coreUsed.Length; j++) { if (!coreUsed[j]) { coreSlot = j; break; } }
            if (coreSlot >= 0)
            {
                coreUsed[coreSlot] = true;
                CoreFx c = new CoreFx();
                c.Pos = pos; c.Slot = coreSlot; c.Age = 0; c.Life = 0.30;
                c.Size = baseSize * (1.05 + 0.80 * ex);
                c.Team = ev.Team;
                cores.Add(c);
            }
        }

        private void UpdateFx(double dt)
        {
            for (int i = flashes.Count - 1; i >= 0; i--) { flashes[i].Age += dt; if (flashes[i].Age >= flashes[i].Life) flashes.RemoveAt(i); }
            for (int i = ripples.Count - 1; i >= 0; i--) { ripples[i].Age += dt; if (ripples[i].Age >= ripples[i].Life) ripples.RemoveAt(i); }
            for (int i = spawns.Count - 1; i >= 0; i--) { spawns[i].Age += dt; if (spawns[i].Age >= spawns[i].Life) spawns.RemoveAt(i); }
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                SparkFx s = sparks[i]; s.Age += dt;
                if (s.Age >= s.Life) { sparks.RemoveAt(i); continue; }
                s.Pos += s.Vel * dt;
                s.Vel *= (1.0 - 2.6 * dt);
            }
            for (int i = smokes.Count - 1; i >= 0; i--)
            {
                SmokeFx s = smokes[i]; s.Age += dt;
                if (s.Age >= s.Life) { smokes.RemoveAt(i); continue; }
                s.Pos += s.Vel * dt;
                s.Vel *= (1.0 - 1.3 * dt);
            }
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                DebrisFx d = debris[i]; d.Age += dt;
                if (d.Age >= d.Life)
                {
                    shardUsed[d.Slot] = false;
                    shardXforms[d.Slot].Matrix = HiddenMatrix;
                    debris.RemoveAt(i);
                    continue;
                }
                d.Pos += d.Vel * dt;
                d.Vel *= (1.0 - d.Drag * dt);
                d.Angle += d.Spin * dt;
            }
            for (int i = cores.Count - 1; i >= 0; i--)
            {
                CoreFx c = cores[i]; c.Age += dt;
                if (c.Age >= c.Life)
                {
                    coreUsed[c.Slot] = false;
                    coreXforms[c.Slot].Matrix = HiddenMatrix;
                    cores.RemoveAt(i);
                    continue;
                }
            }
        }

        private void UpdateFxVisuals()
        {
            // debris shard transforms
            for (int i = 0; i < debris.Count; i++)
            {
                DebrisFx d = debris[i];
                double u = d.Age / d.Life;
                double s = d.Size * (1.0 - 0.72 * u);
                Quaternion q = new Quaternion(d.Axis, d.Angle * 180.0 / Math.PI);
                Matrix3D r = Matrix3D.Identity;
                r.Rotate(q);
                Matrix3D m = Matrix3D.Identity;
                m.M11 = r.M11 * s; m.M12 = r.M12 * s; m.M13 = r.M13 * s;
                m.M21 = r.M21 * s; m.M22 = r.M22 * s; m.M23 = r.M23 * s;
                m.M31 = r.M31 * s; m.M32 = r.M32 * s; m.M33 = r.M33 * s;
                m.OffsetX = d.Pos.X; m.OffsetY = d.Pos.Y; m.OffsetZ = d.Pos.Z;
                shardXforms[d.Slot].Matrix = m;
            }
            // explosion cores
            for (int i = 0; i < cores.Count; i++)
            {
                CoreFx c = cores[i];
                double u = c.Age / c.Life;
                double e = 1.0 - (1.0 - u) * (1.0 - u);
                double s = c.Size * (0.32 + 1.55 * e);
                Quaternion q = new Quaternion(new Vector3D(0.3, 1.0, 0.15), (c.Age * 260.0 + c.Slot * 37.0));
                Matrix3D r = Matrix3D.Identity;
                r.Rotate(q);
                Matrix3D m = Matrix3D.Identity;
                m.M11 = r.M11 * s; m.M12 = r.M12 * s; m.M13 = r.M13 * s;
                m.M21 = r.M21 * s; m.M22 = r.M22 * s; m.M23 = r.M23 * s;
                m.M31 = r.M31 * s; m.M32 = r.M32 * s; m.M33 = r.M33 * s;
                m.OffsetX = c.Pos.X; m.OffsetY = c.Pos.Y; m.OffsetZ = c.Pos.Z;
                coreXforms[c.Slot].Matrix = m;
                Color hot = Color.FromRgb(255, 246, 222);
                Color warm = Color.FromRgb(255, 150, 70);
                Color dark = Color.FromRgb(70, 22, 8);
                Color col;
                if (u < 0.30) col = GeoMath.Mix(hot, warm, u / 0.30);
                else col = GeoMath.Mix(warm, dark, (u - 0.30) / 0.70);
                coreBrushes[c.Slot].Color = col;
            }
        }

        // =====================================================================
        //  Hyperspace
        // =====================================================================
        public void BeginHyperspace()
        {
            if (Hyperspace) return;
            Hyperspace = true;
            HyperTime = 0;
            flashes.Clear(); sparks.Clear(); smokes.Clear(); ripples.Clear(); spawns.Clear();
            for (int i = 0; i < debris.Count; i++) { shardUsed[debris[i].Slot] = false; shardXforms[debris[i].Slot].Matrix = HiddenMatrix; }
            debris.Clear();
            for (int i = 0; i < cores.Count; i++) { coreUsed[cores[i].Slot] = false; coreXforms[cores[i].Slot].Matrix = HiddenMatrix; }
            cores.Clear();
        }

        // =====================================================================
        //  2D overlay: star twinkles (behind 3D) and planet rim + ring (between)
        // =====================================================================
        private void DrawTwinkles(DrawingContext dc)
        {
            if (twinkles.Count == 0) return;
            double bf = Cfg.BloomFactor;
            for (int i = 0; i < twinkles.Count; i++)
            {
                StarDot s = twinkles[i];
                double sx = s.X - StarMargin + starOffX[2];
                double sy = s.Y - StarMargin + starOffY[2];
                if (sx < -10 || sy < -10 || sx > W + 10 || sy > H + 10) continue;
                double pulse = 0.55 + 0.45 * Math.Sin(RealTime * s.Speed + s.Phase);
                double a = s.Alpha * (0.35 + 0.65 * pulse);
                double r = s.Size * (2.0 + 3.2 * bf) * (0.7 + 0.5 * pulse);
                DrawGlow(dc, Color.FromRgb(190, 216, 255), sx, sy, r, a * (0.20 + 0.38 * bf));
                DrawGlow(dc, Color.FromRgb(255, 255, 255), sx, sy, Math.Max(1.2, s.Size * 1.5), a * 0.85);
            }
        }

        private void DrawPlanetFx(DrawingContext dc)
        {
            if (!planetVisible) return;
            double cx = planetSX, cy = planetSY, r = planetR;
            double bf = Cfg.BloomFactor;

            // soft cool limb haze
            DrawGlow(dc, Color.FromRgb(72, 132, 224), cx + r * 0.84, cy - r * 0.04, r * 0.78, 0.16 + 0.10 * bf);
            DrawGlow(dc, Color.FromRgb(120, 178, 250), cx + r * 0.93, cy - r * 0.10, r * 0.46, 0.16 + 0.08 * bf);

            // thin atmosphere rim, arcs on the lit (right) limb
            DrawArc(dc, cx, cy, r * 1.012, r * 1.012, 0, -0.98, 0.98, 1.0, Color.FromRgb(70, 130, 225), 0.14, r * 0.060);
            DrawArc(dc, cx, cy, r * 1.006, r * 1.006, 0, -0.95, 0.92, 1.0, Color.FromRgb(108, 172, 250), 0.42, Math.Max(2.4, r * 0.020));
            DrawArc(dc, cx, cy, r * 1.000, r * 1.000, 0, -0.72, 0.68, 1.0, Color.FromRgb(210, 235, 255), 0.72, Math.Max(1.3, r * 0.006));
            DrawArc(dc, cx, cy, r * 1.030, r * 1.030, 0, -0.60, 0.45, 1.0, Color.FromRgb(130, 186, 255), 0.22, Math.Max(1.0, r * 0.004));
            // faint all-round airglow
            DrawArc(dc, cx, cy, r * 1.004, r * 1.004, 0, 0, 2 * Math.PI, 1.0, Color.FromRgb(42, 86, 150), 0.20, Math.Max(1.0, r * 0.006));

            // sparse icy ring arcs (thin, low contrast, mostly off the lit limb)
            double rot = -0.26;
            double rx = r * 1.62, ry = r * 0.30;
            double[][] segs = new double[][] {
                new double[]{ -1.20, -0.86 }, new double[]{ -0.68, -0.34 }, new double[]{ -0.06, 0.30 },
                new double[]{ 0.46, 0.74 }, new double[]{ 0.92, 1.18 }
            };
            for (int k = 0; k < segs.Length; k++)
            {
                DrawEllipseArc(dc, cx, cy, rx, ry, rot, segs[k][0], segs[k][1], 1.0, Color.FromRgb(150, 190, 220), 0.20 + 0.05 * (k % 2), 1.5);
                DrawEllipseArc(dc, cx, cy, rx * 1.035, ry * 1.045, rot, segs[k][0] + 0.02, segs[k][1] - 0.02, 1.0, Color.FromRgb(110, 150, 190), 0.10, 1.0);
            }
            for (int k = 0; k < 34; k++)
            {
                double h1 = Frac(Math.Sin(k * 12.9898 + 4.1) * 43758.5453);
                double h2 = Frac(Math.Sin(k * 78.233 + 1.7) * 12543.123);
                double a = -1.22 + 2.44 * h1;
                double x = rx * Math.Cos(a) * (0.985 + 0.05 * h2);
                double y = ry * Math.Sin(a) * (0.985 + 0.05 * h2);
                double ca = Math.Cos(rot), sa = Math.Sin(rot);
                double px = cx + x * ca - y * sa, py = cy + x * sa + y * ca;
                double dd = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                if (dd < r * 1.035) continue;
                double sz = 0.7 + 1.3 * h2;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)((0.10 + 0.22 * h1) * 255), 168, 198, 225)), null, new Point(px, py), sz, sz);
            }
        }

        private static double Frac(double x) { return x - Math.Floor(x); }

        private static double EaseOut(double u) { return 1.0 - (1.0 - u) * (1.0 - u); }

        private static void DrawArc(DrawingContext dc, double cx, double cy, double rx, double ry, double rot, double a0, double a1, double alphaMul, Color c, double alpha, double width)
        {
            DrawEllipseArc(dc, cx, cy, rx, ry, rot, a0, a1, alphaMul, c, alpha, width);
        }

        private static void DrawEllipseArc(DrawingContext dc, double cx, double cy, double rx, double ry, double rot, double a0, double a1, double alphaMul, Color c, double alpha, double width)
        {
            if (width <= 0.05 || alpha <= 0.002) return;
            int n = 20;
            double ca = Math.Cos(rot), sa = Math.Sin(rot);
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                for (int i = 0; i <= n; i++)
                {
                    double a = a0 + (a1 - a0) * i / n;
                    double x = rx * Math.Cos(a), y = ry * Math.Sin(a);
                    double px = cx + x * ca - y * sa, py = cy + x * sa + y * ca;
                    if (i == 0) ctx.BeginFigure(new Point(px, py), false, false);
                    else ctx.LineTo(new Point(px, py), true, true);
                }
            }
            sg.Freeze();
            Pen pen = new Pen(new SolidColorBrush(WithA(c, alpha * alphaMul)), width);
            pen.StartLineCap = PenLineCap.Round; pen.EndLineCap = PenLineCap.Round; pen.LineJoin = PenLineJoin.Round;
            dc.DrawGeometry(null, pen, sg);
        }

        private void DrawGlow(DrawingContext dc, Color c, double x, double y, double radius, double alpha)
        {
            if (alpha <= 0.003 || radius <= 0.3) return;
            BitmapSource s = Fx.Glow(c.R, c.G, c.B);
            dc.PushOpacity(Math.Min(1.0, alpha));
            dc.DrawImage(s, new Rect(x - radius, y - radius, radius * 2.0, radius * 2.0));
            dc.Pop();
        }

        private void DrawStreak(DrawingContext dc, Color c, double x, double y, double length, double width, double angle, double alpha)
        {
            if (alpha <= 0.003 || length < 1 || width < 0.4) return;
            BitmapSource s = Fx.Streak(c.R, c.G, c.B);
            dc.PushOpacity(Math.Min(1.0, alpha));
            dc.PushTransform(new RotateTransform(angle * 180.0 / Math.PI, x, y));
            dc.DrawImage(s, new Rect(x - length * 0.5, y - width * 0.5, length, width));
            dc.Pop();
            dc.Pop();
        }

        // =====================================================================
        //  2D glow overlay: engines, nav lights, lasers, explosions, shields,
        //  spawn rings, hyperspace streaks, exit fade.
        // =====================================================================
        private void DrawGlowLayer(DrawingContext dc)
        {
            double bf = Cfg.BloomFactor;
            double df = Cfg.DepthFactor;

            if (Hyperspace)
            {
                DrawHyperspace(dc);
                return;
            }

            // ---- foreground dust motes (depth layer) --------------------------
            if (df > 0.001)
            {
                for (int i = 0; i < dust.Count; i++)
                {
                    DustFx d = dust[i];
                    double x = d.NX * W + Math.Sin(RealTime * 0.071 + d.Phase) * 26.0 + starOffX[2] * 1.3;
                    double y = d.NY * H + Math.Cos(RealTime * 0.053 + d.Phase * 1.7) * 16.0 + starOffY[2] * 1.3;
                    double tw = 0.72 + 0.28 * Math.Sin(RealTime * 0.23 + d.Phase * 2.3);
                    DrawGlow(dc, Color.FromRgb(150, 176, 214), x, y, d.Size * 2.2, d.Alpha * tw * 0.9);
                }
            }

            // ---- ship glows: nav lights, shield bubble, hit flash -------------
            for (int i = 0; i < Sim.Ships.Count; i++)
            {
                Ship s = Sim.Ships[i];
                if (!s.Alive) continue;
                Matrix3D m = ShipMatrix(s, 1, 1, 1, s.Pos);
                double cx, cy, dep;
                bool vis = Project(s.Pos, out cx, out cy, out dep);
                if (!vis) continue;
                double pxPer = camFocal / dep;
                TeamMats tm = mats[s.Team];
                double shipPx = ShipLength[s.Type] * pxPer;

                if (s.Invuln > 0)
                {
                    double a = Math.Min(0.30, s.Invuln * 0.16);
                    DrawEllipseArc(dc, cx, cy, shipPx * 0.62, shipPx * 0.58, 0, 0, 2 * Math.PI, 1, tm.ShieldColor, a, 1.3);
                    DrawEllipseArc(dc, cx, cy, shipPx * 0.68, shipPx * 0.64, 0, 0, 2 * Math.PI, 1, tm.ShieldColor, a * 0.55, 1.0);
                }
                if (s.HitGlow > 0.01)
                {
                    double a = Math.Min(1.0, s.HitGlow) * (0.20 + 0.24 * bf);
                    Color hc = s.Shield > 0 ? tm.ShieldColor : Color.FromRgb(255, 168, 104);
                    DrawGlow(dc, hc, cx, cy, shipPx * (0.55 + 0.25 * s.Type), a);
                }

                // nav lights: blink softly, small, tied to bloom pass
                if (bf > 0.005)
                {
                    GlowAnchor[] navs = NavAnchors[s.Team * 3 + s.Type];
                    for (int j = 0; j < navs.Length; j++)
                    {
                        Point3D wp = m.Transform(navs[j].Local);
                        double nx, ny, nd;
                        if (!Project(new Vector3D(wp.X, wp.Y, wp.Z), out nx, out ny, out nd)) continue;
                        double phase = s.JinkPhase + j * 1.9 + s.Index * 0.63;
                        double blink = Math.Pow(0.5 + 0.5 * Math.Sin(RealTime * (1.7 + 0.35 * j) + phase), 5.0);
                        double a = (0.16 + 0.84 * blink) * (0.45 + 0.55 * bf);
                        double r = Math.Max(2.2, navs[j].Radius * camFocal / nd * (5.0 + 5.0 * bf));
                        DrawGlow(dc, tm.NavColor, nx, ny, r, a * 0.85);
                        DrawGlow(dc, Color.FromRgb(255, 255, 255), nx, ny, r * 0.36, a * 0.9);
                    }
                }
            }

            // ---- engine plumes (engineGlow controls existence & scale) -------
            double gf = Cfg.GlowFactor;
            if (gf > 0.002)
            {
                Color smokeCol = Color.FromRgb(96, 92, 102);
                for (int i = 0; i < Sim.Ships.Count; i++)
                {
                    Ship s = Sim.Ships[i];
                    if (!s.Alive) continue;
                    Matrix3D m = ShipMatrix(s, 1, 1, 1, s.Pos);
                    TeamMats tm = mats[s.Team];
                    double flick = 0.84 + 0.16 * Math.Sin(RealTime * (9.0 + 0.7 * s.Index) + s.JinkPhase * 3.0);
                    double load = s.EngineLoad + 0.10;
                    GlowAnchor[] engs = EngineAnchors[s.Team * 3 + s.Type];
                    for (int j = 0; j < engs.Length; j++)
                    {
                        Point3D wp = m.Transform(engs[j].Local);
                        Vector3D wv = new Vector3D(wp.X, wp.Y, wp.Z);
                        double gx, gy, gd;
                        if (!Project(wv, out gx, out gy, out gd)) continue;
                        double pxPer = camFocal / gd;
                        double baseR = engs[j].Radius * pxPer;
                        double rGlow = baseR * (2.4 + 2.1 * load) * (0.55 + 0.55 * gf) * flick;
                        double alpha = Math.Min(1.0, (0.42 + 0.50 * load) * (0.45 + 0.75 * gf) * flick);
                        // outer bloom halo
                        if (bf > 0.005)
                            DrawGlow(dc, tm.EngineGlow, gx, gy, rGlow * (1.55 + 1.45 * bf), alpha * (0.10 + 0.28 * bf));
                        DrawGlow(dc, tm.EngineGlow, gx, gy, rGlow, alpha * 0.82);
                        DrawGlow(dc, tm.EngineCore, gx, gy, rGlow * 0.42, Math.Min(1.0, alpha * 1.25));
                        // exhaust glow trail (3 soft samples behind the nozzle)
                        for (int k = 1; k <= 3; k++)
                        {
                            double back = engs[j].Radius * (1.6 + 3.2 * k) * (0.45 + 0.75 * gf) * load;
                            Vector3D tp = wv - s.Fwd * back;
                            double tx, ty, td;
                            if (!Project(tp, out tx, out ty, out td)) continue;
                            double tr = rGlow * (0.82 - 0.16 * k) * (1.0 + 0.25 * k * gf);
                            DrawGlow(dc, tm.EngineGlow, tx, ty, tr, alpha * (0.30 - 0.06 * k));
                            if (bf > 0.01) DrawGlow(dc, tm.EngineGlow, tx, ty, tr * 1.8, alpha * 0.07 * bf);
                        }
                    }
                }
            }

            // ---- laser glow halos (3D core+sheath exists regardless) ---------
            if (bf > 0.005)
            {
                for (int i = 0; i < Sim.Bolts.Count; i++)
                {
                    Bolt b = Sim.Bolts[i];
                    TeamMats tm = mats[b.Team];
                    Vector3D tail = b.Pos - b.Dir * b.Length;
                    double hx, hy, hd, tx, ty, td;
                    if (!Project(b.Pos, out hx, out hy, out hd)) continue;
                    if (!Project(tail, out tx, out ty, out td)) continue;
                    double mx = (hx + tx) * 0.5, my = (hy + ty) * 0.5;
                    double dx = hx - tx, dy = hy - ty;
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 0.8) continue;
                    double ang = Math.Atan2(dy, dx);
                    double pxPer = camFocal / hd;
                    double wid = Math.Max(2.4, b.Thickness * pxPer * (2.4 + 4.2 * bf));
                    double alpha = 0.24 + 0.60 * bf;
                    DrawStreak(dc, tm.LaserHalo, mx, my, len * (1.45 + 0.5 * bf), wid, ang, alpha * 0.72);
                    DrawStreak(dc, tm.LaserCore, mx, my, len * 1.12, wid * 0.36, ang, Math.Min(1.0, alpha * 1.15));
                }
            }

            // ---- smoke & sparks & explosion flashes ----------------------------
            if (smokes.Count > 0)
            {
                Color sm1 = Color.FromRgb(112, 104, 112);
                Color sm2 = Color.FromRgb(74, 78, 94);
                for (int i = 0; i < smokes.Count; i++)
                {
                    SmokeFx s = smokes[i];
                    double u = s.Age / s.Life;
                    double sx, sy, dep;
                    if (!Project(s.Pos, out sx, out sy, out dep)) continue;
                    double pxPer = camFocal / dep;
                    double r = s.Size * pxPer * (0.45 + 1.15 * u) * 1.25;
                    double a = (1.0 - u) * (1.0 - u) * 0.34;
                    double ox = Math.Sin(s.Seed) * r * 0.35, oy = Math.Cos(s.Seed * 1.7) * r * 0.3;
                    DrawGlow(dc, sm1, sx + ox, sy + oy, r, a);
                    DrawGlow(dc, sm2, sx - ox * 0.7, sy - oy * 0.6, r * 0.75, a * 0.75);
                }
            }
            if (sparks.Count > 0)
            {
                for (int i = 0; i < sparks.Count; i++)
                {
                    SparkFx s = sparks[i];
                    double u = s.Age / s.Life;
                    double sx, sy, dep;
                    if (!Project(s.Pos, out sx, out sy, out dep)) continue;
                    double pxPer = camFocal / dep;
                    double a = (1.0 - u) * (1.0 - u) * 0.95;
                    Color c = s.Warm ? Color.FromRgb(255, 196, 120) : Color.FromRgb(255, 240, 210);
                    double r = Math.Max(1.2, s.Size * pxPer * (0.9 + 0.8 * (1 - u)));
                    DrawGlow(dc, c, sx, sy, r * (2.0 + 2.6 * bf), a * 0.75);
                    DrawGlow(dc, Color.FromRgb(255, 250, 235), sx, sy, r * 0.8, a);
                }
            }
            for (int i = 0; i < flashes.Count; i++)
            {
                FlashFx f = flashes[i];
                double u = f.Age / f.Life;
                double sx, sy, dep;
                if (!Project(f.Pos, out sx, out sy, out dep)) continue;
                double pxPer = camFocal / dep;
                double e = EaseOut(u);
                double r = f.Size * pxPer * (0.30 + 1.55 * e);
                double a = (1.0 - u) * (1.0 - u);
                TeamMats tm = mats[f.Team];
                if (bf > 0.005) DrawGlow(dc, tm.ExplosionWarm, sx, sy, r * (1.9 + 1.2 * bf), a * (0.28 + 0.34 * bf));
                DrawGlow(dc, tm.ExplosionWarm, sx, sy, r, a * 0.92);
                DrawGlow(dc, tm.ExplosionHot, sx, sy, r * 0.52, a * 1.0);
                DrawStreak(dc, Color.FromRgb(255, 226, 186), sx, sy, r * (3.4 + 1.6 * bf), r * 0.17, 0, a * (0.38 + 0.3 * bf));
                DrawEllipseArc(dc, sx, sy, r * 1.05, r * 1.05, 0, 0, 2 * Math.PI, 1, Color.FromRgb(255, 190, 130), a * 0.30, 1.6);
            }

            // ---- local shield ripples at the hit point ------------------------
            for (int i = 0; i < ripples.Count; i++)
            {
                RippleFx rp = ripples[i];
                Ship s = Sim.Ships[rp.Ship];
                if (!s.Alive) continue;
                Vector3D world = s.Pos + rp.Local;
                double sx, sy, dep;
                if (!Project(world, out sx, out sy, out dep)) continue;
                double u = rp.Age / rp.Life;
                double e = EaseOut(u);
                double pxPer = camFocal / dep;
                TeamMats tm = mats[s.Team];
                double shipPx = ShipLength[s.Type] * pxPer;
                double rad = shipPx * (0.16 + 0.62 * e) * (rp.Strength > 1.2 ? 1.25 : 1.0);
                double fade = (1.0 - u) * (1.0 - u);
                Color col = rp.Hull ? Color.FromRgb(255, 176, 110) : tm.ShieldColor;
                Color hot = rp.Hull ? Color.FromRgb(255, 236, 200) : Color.FromRgb(226, 246, 255);
                // partial arcs on a slightly flattened bubble = local arc surface
                for (int k = 0; k < 2; k++)
                {
                    double a0 = rp.Rot + k * 2.1 + 0.4 * e;
                    double a1 = a0 + (0.85 + 0.45 * (k == 0 ? 1 : 0));
                    double rx = rad, ry = rad * 0.72;
                    DrawEllipseArc(dc, sx, sy, rx, ry, 0, a0, a1, 1, col, fade * (rp.Strength > 1.2 ? 0.95 : 0.80), (rp.Hull ? 1.5 : 2.3));
                    DrawEllipseArc(dc, sx, sy, rx * 1.09, ry * 1.04, 0, a0 + 0.15, a1 - 0.1, 1, col, fade * 0.30, 1.1);
                }
                if (rp.Strength > 1.2)
                    DrawEllipseArc(dc, sx, sy, rad * 0.82, rad * 0.6, 0, rp.Rot + 0.5, rp.Rot + 4.4, 1, hot, fade * 0.55, 1.5);
                DrawGlow(dc, col, sx, sy, rad * 1.15, fade * (0.22 + 0.26 * bf));
                DrawGlow(dc, hot, sx, sy, rad * 0.34, fade * 0.95);
            }

            // ---- respawn rings ------------------------------------------------
            for (int i = 0; i < spawns.Count; i++)
            {
                SpawnFx sp = spawns[i];
                double u = sp.Age / sp.Life;
                double sx, sy, dep;
                if (!Project(sp.Pos, out sx, out sy, out dep)) continue;
                double pxPer = camFocal / dep;
                TeamMats tm = mats[sp.Team];
                double r = (9.0 + 24.0 * EaseOut(u)) * pxPer;
                double a = (1.0 - u) * (1.0 - u);
                DrawEllipseArc(dc, sx, sy, r, r * 0.66, 0, 0, 2 * Math.PI, 1, tm.ShieldColor, a * 0.65, 2.0);
                DrawEllipseArc(dc, sx, sy, r * 0.66, r * 0.44, 0, 0.4, 5.6, 1, tm.ShieldColor, a * 0.4, 1.3);
                DrawGlow(dc, tm.ShieldColor, sx, sy, r * 0.8, a * 0.35);
            }
        }

        private void DrawHyperspace(DrawingContext dc)
        {
            double u = Simulation.ClampD(HyperTime / HyperDuration, 0, 1);
            double bf = Cfg.BloomFactor;
            double cx = W * 0.5, cy = H * 0.48;

            // radial star streaks from the real star-layer sample points
            if (Cfg.StarDensity > 0 && streakStars.Count > 0)
            {
                for (int i = 0; i < streakStars.Count; i++)
                {
                    StreakStar ss = streakStars[i];
                    double bx = ss.NX * W, by = ss.NY * H;
                    double dx = bx - cx, dy = by - cy;
                    double rr = Math.Sqrt(dx * dx + dy * dy);
                    if (rr < 3) continue;
                    double ux = dx / rr, uy = dy / rr;
                    double rt = rr * (1.0 + (5.0 + 1.7 * ss.Layer) * u * u + 1.4 * u);
                    double r0 = rt * (0.74 - 0.2 * u);
                    double ax = cx + ux * r0, ay = cy + uy * r0;
                    double ex = cx + ux * rt, ey = cy + uy * rt;
                    Pen pen = new Pen(new SolidColorBrush(WithA(Color.FromRgb(190, 224, 255), Math.Min(1.0, (0.16 + 0.9 * u) * ss.Alpha))), 0.9 + 1.7 * u + ss.Layer * 0.45);
                    pen.StartLineCap = PenLineCap.Round; pen.EndLineCap = PenLineCap.Round;
                    dc.DrawLine(pen, new Point(ax, ay), new Point(ex, ey));
                }
            }

            // ship streaks & engine flares accelerating outward
            for (int i = 0; i < Sim.Ships.Count; i++)
            {
                Ship s = Sim.Ships[i];
                if (!s.Alive) continue;
                Vector3D dir = s.Pos - new Vector3D(0, 0, 20);
                if (dir.LengthSquared < 1e-6) dir = s.Fwd;
                dir.Normalize();
                dir = GeoMath.Norm(dir * 0.82 + s.Fwd * 0.35);
                double dist = 470.0 * u * u + 55.0 * u;
                Vector3D pos = s.Pos + dir * dist;
                double sx, sy, dep;
                if (!Project(pos, out sx, out sy, out dep)) continue;
                double pxPer = camFocal / dep;
                TeamMats tm = mats[s.Team];
                double shipPx = ShipLength[s.Type] * pxPer;
                // direction on screen from ship velocity
                Vector3D p2 = pos + dir * 30.0;
                double ex2, ey2, d2;
                if (!Project(p2, out ex2, out ey2, out d2))
                {
                    ex2 = sx + (sx - cx) * 0.2; ey2 = sy + (sy - cy) * 0.2;
                }
                double ang = Math.Atan2(ey2 - sy, ex2 - sx);
                double len = shipPx * (2.4 + 13.0 * u);
                double a = Math.Min(1.0, 0.25 + 1.3 * u);
                DrawStreak(dc, tm.EngineGlow, sx, sy, len, Math.Max(2.0, shipPx * (0.16 + 0.28 * u)), ang, a * 0.62);
                if (Cfg.EngineGlow > 0)
                {
                    DrawGlow(dc, tm.EngineGlow, sx, sy, shipPx * (0.28 + 0.7 * u), a * 0.85);
                    DrawGlow(dc, tm.EngineCore, sx, sy, shipPx * (0.12 + 0.24 * u), a);
                }
            }

            // soft jump flash
            double fl = Simulation.ClampD((u - 0.05) / 0.32, 0, 1);
            double fa = Math.Sin(fl * Math.PI) * 0.11 * (0.5 + 0.7 * bf);
            if (fa > 0.002) DrawGlow(dc, Color.FromRgb(170, 214, 255), cx, cy, W * (0.35 + 0.55 * u), fa);

            // fade to black over the final 22% so the window can close cleanly
            double fd = Simulation.ClampD((u - 0.78) / 0.22, 0, 1);
            if (fd > 0)
            {
                double k = fd * fd * (3.0 - 2.0 * fd);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(k * 255), 1, 2, 5)), null, new Rect(0, 0, W, H));
            }
        }
    }
}
