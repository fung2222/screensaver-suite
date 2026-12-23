using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CoalSoot
{
    // =========================================================================
    //  Entry point
    // =========================================================================
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }

            string raw = args.Length > 0 ? args[0].Trim() : "/s";
            string lower = raw.ToLowerInvariant();

            if (lower.StartsWith("/c") || lower.StartsWith("-c"))
            {
                ShowHelp();
                return 0;
            }

            if (lower.StartsWith("/p") || lower.StartsWith("-p"))
            {
                long h = 0;
                if (args.Length > 1) long.TryParse(args[1], out h);
                Application.EnableVisualStyles();
                try
                {
                    Application.Run(new ScreensaverForm(h == 0 ? IntPtr.Zero : new IntPtr(h)));
                    return 0;
                }
                catch (Exception ex)
                {
                    LogError(ex);
                    return 1;
                }
            }

            if (lower.StartsWith("/shot") || lower.StartsWith("-shot"))
            {
                string path = args.Length > 1 && args[1].Trim().Length > 0 ? args[1] : "coal-shot.png";
                try
                {
                    RenderShot(path, ParseOverrides(args, 2));
                    return 0;
                }
                catch (Exception ex)
                {
                    LogError(ex);
                    try { Console.Error.WriteLine("coal /shot failed: " + ex.Message); } catch { }
                    return 1;
                }
            }

            if (lower.StartsWith("/moods") || lower.StartsWith("-moods"))
            {
                string path = args.Length > 1 && args[1].Trim().Length > 0 ? args[1] : "coal-moods.png";
                try
                {
                    RenderMoods(path, ParseOverrides(args, 2));
                    return 0;
                }
                catch (Exception ex)
                {
                    LogError(ex);
                    try { Console.Error.WriteLine("coal /moods failed: " + ex.Message); } catch { }
                    return 1;
                }
            }

            // /s or no arguments: full screen
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s2, System.Threading.ThreadExceptionEventArgs e2)
            {
                LogError(e2.Exception);
            };
            try
            {
                Application.Run(new ScreensaverForm(IntPtr.Zero));
                return 0;
            }
            catch (Exception ex)
            {
                LogError(ex);
                return 1;
            }
        }

        private static void ShowHelp()
        {
            MessageBox.Show(
                "煤炭屎鬼  ·  Coal Soot\n\n" +
                "你停低唔做嘢，佢哋就會由四邊慢慢爬出嚟：\n" +
                "食桌面、震一小塊、帶走橢圓圖塊、跳吓、發呆。\n" +
                "毛絨絨一團，大細有差距；表情多數係好奇、呆滯、得意、滿足、困倦，\n" +
                "驚青只會喺逃走或者突發時短暫出現，嬲嘅表情好少見。\n\n" +
                "一動滑鼠（超過 6px）、撳一下或者按任何鍵，佢哋就會全部驚走，約 1 秒後退出。\n" +
                "畫面唔會黑晒：覆蓋有上限，最盡 30%。\n\n" +
                "設定（數量、可愛度、毛絨、速度、食量、惡作劇、大小差異、覆蓋上限）：\n" +
                "開「螢幕保護程式.exe」小程式，揀「煤炭屎鬼」再調參數。\n" +
                "命令列：/s 全螢幕、/c 說明、/p <hwnd> 預覽、/shot <png>、/moods <png>。",
                "煤炭屎鬼", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // Optional test overrides appended after the output path, e.g.
        //   /shot out.png count=40 cute=100 eat=0
        // They use the same clamps as the saved settings; the normal /shot path
        // (with no overrides) reads only the saved "coal" theme (or defaults).
        private static Dictionary<string, string> ParseOverrides(string[] args, int start)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = start; i < args.Length; i++)
            {
                string a = args[i];
                if (a == null) continue;
                int eq = a.IndexOf('=');
                if (eq <= 0) continue;
                string k = a.Substring(0, eq).Trim();
                string v = a.Substring(eq + 1).Trim();
                if (k.Length > 0) d[k] = v;
            }
            return d;
        }

        internal static void Trace(string msg)
        {
            if (Environment.GetEnvironmentVariable("COAL_TRACE") == null) return;
            try
            {
                string dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                File.AppendAllText(Path.Combine(dir, "coal-trace.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        internal static void LogError(Exception ex)
        {
            try
            {
                string dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                File.AppendAllText(Path.Combine(dir, "coal-error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n");
            }
            catch { }
        }

        private static void SavePng(Bitmap bmp, string path)
        {
            string full = path;
            try { full = Path.GetFullPath(path); } catch { }
            string dir = null;
            try { dir = Path.GetDirectoryName(full); } catch { }
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            bmp.Save(full, ImageFormat.Png);
        }

        // 1440 x 860 deterministic preview. Uses the saved "coal" settings (defaults
        // when there are none); no real desktop is captured and no wall clock is used.
        private static void RenderShot(string path, Dictionary<string, string> overrides)
        {
            CoalParams p = CoalParams.Load(overrides);
            int w = 1440, h = 860;
            using (Bitmap backdrop = Album.ShotBackdrop(w, h))
            {
                using (Scene scene = new Scene(backdrop, p, 20261222, true))
                {
                    for (int i = 0; i < p.Count; i++) scene.SpawnAtEdge(true);
                    scene.PrepareShot();
                    scene.SimulateShot(330);
                    scene.ShotFinale();
                    Trace("shot params: " + p.Describe());
                    Trace("shot coverage: " + scene.CoveragePercent.ToString("0.00") + "% (" +
                          scene.CoverageCells + "/" + scene.BudgetCells + " cells)");
                    using (Bitmap frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(frame))
                        {
                            g.Clear(Color.FromArgb(235, 238, 244));
                            scene.Draw(g);
                        }
                        SavePng(frame, path);
                    }
                }
            }
        }

        // Mood sheet: 8 expressions with labels, same fur and eyes as the live saver.
        private static void RenderMoods(string path, Dictionary<string, string> overrides)
        {
            CoalParams p = CoalParams.Load(overrides);
            int w = 1440, h = 860;
            Mood[] moods = new Mood[] { Mood.Curious, Mood.Daze, Mood.Smug, Mood.Content, Mood.Sleepy, Mood.Giddy, Mood.Startled, Mood.Grumpy };
            float[] seeds = new float[] { 0.70f, 0.28f, 0.82f, 0.73f, 0.41f, 0.18f, 0.62f, 0.71f };
            float[] gx = new float[] { 0.52f, -0.24f, 0.68f, 0.06f, 0.02f, 0.00f, -0.16f, -0.52f };
            float[] gy = new float[] { -0.28f, 0.32f, 0.04f, 0.12f, 0.38f, -0.05f, -0.12f, 0.18f };

            using (Bitmap bg = Album.MoodsBackdrop(w, h))
            {
                using (Graphics g = Graphics.FromImage(bg))
                using (Bitmap dummy = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
                using (Scene scene = new Scene(dummy, p, 20261223, true))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;

                    for (int i = 0; i < 8; i++)
                    {
                        int col = i % 4, row = i / 4;
                        float x = 44f + col * 342f + 163f;
                        float y = 146f + row * 350f + 128f;
                        float r = 33f + ((i * 5 + 1) % 4) * 1.25f;

                        Sprite s = new Sprite();
                        s.X = x;
                        s.Y = y;
                        s.Size = r;
                        s.Pace = 1f;
                        s.Variant = (i * 5 + 2) % scene.Fur.VariantCount;
                        s.Seed = seeds[i];
                        s.Phase = 0.6f + i * 0.77f;
                        s.Mood = moods[i];
                        s.Action = Act.Wander;
                        s.HasFeet = (i == 3 || i == 5 || i == 7);
                        s.HasArms = (i == 2 || i == 6 || i == 1);
                        s.GazeX = gx[i];
                        s.GazeY = gy[i];
                        s.GazeTX = gx[i];
                        s.GazeTY = gy[i];
                        s.Startle = 0f;
                        s.BlinkWait = 999f;
                        s.HopY = (i == 5) ? 7f : 0f;
                        s.Poof = (i == 6) ? 0.55f : 0f;
                        s.Walk = 1.1f;
                        scene.DrawSpritePublic(g, s);
                    }
                }
                SavePng(bg, path);
            }
        }
    }

    // =========================================================================
    //  Parameters (stable id "coal")
    // =========================================================================
    class CoalParams
    {
        public int Count = 26;
        public int Cute = 88;
        public int Fuzzy = 80;
        public double Speed = 1.05;
        public int Eat = 35;
        public int Mischief = 55;
        public int SizeVariation = 80;
        public int CoverCap = 18;

        public static CoalParams Load(Dictionary<string, string> overrides)
        {
            Dictionary<string, string> v = SaverSuite.SuiteSettings.GetThemeValues("coal");
            if (overrides != null)
            {
                foreach (KeyValuePair<string, string> kv in overrides) v[kv.Key] = kv.Value;
            }
            CoalParams p = new CoalParams();
            p.Count = SaverSuite.SuiteSettings.GetInt(v, "count", 26, 8, 60);
            p.Cute = SaverSuite.SuiteSettings.GetInt(v, "cute", 88, 0, 100);
            p.Fuzzy = SaverSuite.SuiteSettings.GetInt(v, "fuzzy", 80, 0, 100);
            p.Speed = SaverSuite.SuiteSettings.GetDouble(v, "speed", 1.05, 0.4, 1.4);
            p.Eat = SaverSuite.SuiteSettings.GetInt(v, "eat", 35, 0, 100);
            p.Mischief = SaverSuite.SuiteSettings.GetInt(v, "mischief", 55, 0, 100);
            p.SizeVariation = SaverSuite.SuiteSettings.GetInt(v, "sizeVariation", 80, 0, 100);
            p.CoverCap = SaverSuite.SuiteSettings.GetInt(v, "coverCap", 18, 5, 30);
            return p;
        }

        public string Describe()
        {
            return "count=" + Count + " cute=" + Cute + " fuzzy=" + Fuzzy + " speed=" +
                   Speed.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                   " eat=" + Eat + " mischief=" + Mischief + " sizeVariation=" + SizeVariation + " coverCap=" + CoverCap;
        }
    }

    enum Mood { Curious, Daze, Smug, Content, Sleepy, Startled, Grumpy, Giddy }
    enum Act { Eat, Hop, Shake, Wander, Carry }

    class Sprite
    {
        public float X, Y, TX, TY, VX, VY;
        public float Size = 21f, Pace = 1f, Phase, Seed;
        public int Variant;
        public Mood Mood = Mood.Curious;
        public Act Action = Act.Wander;
        public float ActionTime = 2f, ActionT, State, PrevU;
        public float HopY, HopVy, WobX;
        public float Chew, BiteTimer, FootAccum, Walk;
        public float Jiggle, JiggleV, Poof, PoofV, LagX, LagY;
        public float GazeX, GazeY, GazeTX, GazeTY, GazeTimer;
        public bool Blinking, BlinkDouble, Scatter, HasFeet, HasArms;
        public float BlinkWait = 1f, BlinkT, BlinkDur = 0.15f;
        public float Startle;
        public Bitmap Carried;
        public float CarriedCX, CarriedCY;
    }

    class Crumb
    {
        public float X, Y, VX, VY, Life, MaxLife, Size;
        public bool Warm, Dust;
    }

    // =========================================================================
    //  Cached fur artwork
    // =========================================================================
    // Each variant is built ONCE into three 256x256 tiles:
    //   Body  : soft soot mass + layered clumps + short strands + sheen
    //   TipsA : medium-length fringe (moves a little behind the motion)
    //   TipsB : long wisps + cold rim light (moves most, puffs on landing)
    // During playback only DrawImage is used -- no per-frame pen strokes.
    class FurLibrary : IDisposable
    {
        public const int Tile = 256;
        public const float CoreR = 58f;
        public const float DestPerR = Tile / CoreR;

        public readonly int VariantCount;
        public readonly float Fuzz;          // 0..1
        public readonly Bitmap[] Body;
        public readonly Bitmap[] TipsA;
        public readonly Bitmap[] TipsB;
        public readonly Bitmap[] Shadow;     // 4 opacity levels
        public readonly Bitmap[] Bite;       // 6 irregular nibble stamps

        public FurLibrary(int fuzzy, int variants, int seed)
        {
            Fuzz = Math.Max(0, Math.Min(100, fuzzy)) / 100f;
            VariantCount = Math.Max(1, variants);
            Body = new Bitmap[VariantCount];
            TipsA = new Bitmap[VariantCount];
            TipsB = new Bitmap[VariantCount];
            for (int i = 0; i < VariantCount; i++)
            {
                Bitmap b, t1, t2;
                BuildVariant(seed + i * 7919 + 31, out b, out t1, out t2);
                Body[i] = b;
                TipsA[i] = t1;
                TipsB[i] = t2;
            }
            Shadow = BuildShadows();
            Bite = BuildBites(seed ^ 0x5bd1e995);
        }

        public void Dispose()
        {
            try { if (Body != null) for (int i = 0; i < Body.Length; i++) if (Body[i] != null) Body[i].Dispose(); } catch { }
            try { if (TipsA != null) for (int i = 0; i < TipsA.Length; i++) if (TipsA[i] != null) TipsA[i].Dispose(); } catch { }
            try { if (TipsB != null) for (int i = 0; i < TipsB.Length; i++) if (TipsB[i] != null) TipsB[i].Dispose(); } catch { }
            try { if (Shadow != null) for (int i = 0; i < Shadow.Length; i++) if (Shadow[i] != null) Shadow[i].Dispose(); } catch { }
            try { if (Bite != null) for (int i = 0; i < Bite.Length; i++) if (Bite[i] != null) Bite[i].Dispose(); } catch { }
        }

        // ---- small geometry helpers -----------------------------------------

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

        private static PointF Polar(float cx, float cy, float angle, float radius)
        {
            return new PointF(cx + (float)Math.Cos(angle) * radius, cy + (float)Math.Sin(angle) * radius);
        }

        private static GraphicsPath WobblePath(float cx, float cy, float rx, float ry, int lobes, float amp, float phase)
        {
            const int N = 64;
            PointF[] pts = new PointF[N];
            for (int i = 0; i < N; i++)
            {
                float a = (float)(i * Math.PI * 2.0 / N);
                float w = 1f + amp * (float)Math.Sin(lobes * a + phase) + amp * 0.45f * (float)Math.Sin((lobes * 2 + 1) * a + phase * 1.9f);
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rx * w, cy + (float)Math.Sin(a) * ry * w);
            }
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(pts);
            return p;
        }

        private static void FillWobble(Graphics g, float cx, float cy, float rx, float ry, int lobes, float amp, float phase, Color center, Color edge)
        {
            using (GraphicsPath path = WobblePath(cx, cy, rx, ry, lobes, amp, phase))
            using (PathGradientBrush br = new PathGradientBrush(path))
            {
                br.CenterPoint = new PointF(cx, cy);
                br.CenterColor = center;
                br.SurroundColors = new Color[] { edge };
                g.FillPath(br, path);
            }
        }

        private static void FillSolidWobble(Graphics g, float cx, float cy, float rx, float ry, int lobes, float amp, float phase, Color c)
        {
            using (GraphicsPath path = WobblePath(cx, cy, rx, ry, lobes, amp, phase))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, path);
        }

        private static void FillGlow(Graphics g, float cx, float cy, float radius, Color center, Color edge)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush br = new PathGradientBrush(path))
                {
                    br.CenterPoint = new PointF(cx, cy);
                    br.CenterColor = center;
                    br.SurroundColors = new Color[] { edge };
                    g.FillPath(br, path);
                }
            }
        }

        private static Bitmap NewTile()
        {
            return new Bitmap(Tile, Tile, PixelFormat.Format32bppPArgb);
        }

        private static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.Clear(Color.FromArgb(0, 0, 0, 0));
        }

        // Cold rim strongest on the upper-right arc (light from upper right).
        private static float RimAmount(float angle)
        {
            float c = (float)Math.Cos(angle + 0.95f);
            if (c <= 0f) return 0f;
            return (float)Math.Pow(c, 0.8f);
        }

        // Deterministic 0..1 hash so strands of the same lock share a comb direction.
        private static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        // ---- fur primitives --------------------------------------------------

        // One soft, tapered lock: root is wide and blends into the body, the tip
        // curls sideways. Drawn with a root->tip gradient so the tip dissolves.
        private static void DrawTuft(Graphics g, float cx, float cy, float angle, float rootR, float len, float bend, float baseW, Color rootCol, Color tipCol)
        {
            if (len < 0.6f) return;
            float dx = (float)Math.Cos(angle), dy = (float)Math.Sin(angle);
            float nx = -dy, ny = dx;
            PointF p0 = new PointF(cx + dx * rootR, cy + dy * rootR);
            float tipx = p0.X + dx * len + nx * bend;
            float tipy = p0.Y + dy * len + ny * bend;
            float ctrlx = p0.X + dx * len * 0.58f;
            float ctrly = p0.Y + dy * len * 0.58f;
            const int N = 7;
            PointF[] left = new PointF[N];
            PointF[] right = new PointF[N];
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                float u = 1f - t;
                float bx = u * u * p0.X + 2f * u * t * ctrlx + t * t * tipx;
                float by = u * u * p0.Y + 2f * u * t * ctrly + t * t * tipy;
                float tx = 2f * u * (ctrlx - p0.X) + 2f * t * (tipx - ctrlx);
                float ty = 2f * u * (ctrly - p0.Y) + 2f * t * (tipy - ctrly);
                float tl = (float)Math.Sqrt(tx * tx + ty * ty);
                if (tl < 0.0001f) tl = 1f;
                float px = -ty / tl, py = tx / tl;
                float profile = (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, 0.12f + 0.88f * t)), 0.72);
                float w = baseW * (0.50f + 0.50f * profile) * (float)Math.Pow(1f - t, 0.26f) * 0.5f;
                left[i] = new PointF(bx + px * w, by + py * w);
                right[i] = new PointF(bx - px * w, by - py * w);
            }
            PointF[] pts = new PointF[N * 2];
            for (int i = 0; i < N; i++) { pts[i] = left[i]; pts[N * 2 - 1 - i] = right[i]; }
            using (GraphicsPath path = new GraphicsPath())
            using (LinearGradientBrush br = new LinearGradientBrush(
                new PointF(p0.X - dx * 2f, p0.Y - dy * 2f), new PointF(tipx, tipy), rootCol, tipCol))
            {
                br.WrapMode = WrapMode.TileFlipXY;
                path.AddClosedCurve(pts, 0.35f);
                g.FillPath(br, path);
            }
        }

        private static void DrawHair(Graphics g, float cx, float cy, float angle, float rootR, float len, float dir, float turn, float width, Color col)
        {
            PointF p0 = Polar(cx, cy, angle, rootR);
            PointF p1 = new PointF(p0.X + (float)Math.Cos(dir) * len * 0.46f, p0.Y + (float)Math.Sin(dir) * len * 0.46f);
            float d2 = dir + turn;
            PointF p2 = new PointF(p1.X + (float)Math.Cos(d2) * len * 0.54f, p1.Y + (float)Math.Sin(d2) * len * 0.54f);
            using (Pen pen = new Pen(col, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawCurve(pen, new PointF[] { p0, p1, p2 }, 0.45f);
            }
        }

        private static void DrawWisp(Graphics g, float cx, float cy, float angle, float rootR, float len, float dir, float turn, float width, Color col)
        {
            PointF p0 = Polar(cx, cy, angle, rootR);
            PointF p1 = new PointF(p0.X + (float)Math.Cos(dir) * len * 0.36f, p0.Y + (float)Math.Sin(dir) * len * 0.36f);
            float d2 = dir + turn * 0.60f;
            PointF p2 = new PointF(p1.X + (float)Math.Cos(d2) * len * 0.32f, p1.Y + (float)Math.Sin(d2) * len * 0.32f);
            float d3 = dir + turn * 1.25f;
            PointF p3 = new PointF(p2.X + (float)Math.Cos(d3) * len * 0.32f, p2.Y + (float)Math.Sin(d3) * len * 0.32f);
            using (Pen pen = new Pen(col, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawCurve(pen, new PointF[] { p0, p1, p2, p3 }, 0.5f);
            }
        }

        // ---- variant builder -------------------------------------------------

        private void BuildVariant(int seed, out Bitmap body, out Bitmap tipsA, out Bitmap tipsB)
        {
            body = NewTile();
            tipsA = NewTile();
            tipsB = NewTile();
            Random r = new Random(seed);

            float f = Fuzz;
            float fuzzLen = 0.14f + 0.68f * f;
            float cx = Tile * 0.5f, cy = Tile * 0.5f;
            float core = CoreR;
            float warm = (float)r.NextDouble();
            float swirl = (r.NextDouble() < 0.5 ? -1f : 1f) * (0.16f + 0.30f * (float)r.NextDouble());
            float ph1 = (float)(r.NextDouble() * 6.2831853);
            float ph2 = (float)(r.NextDouble() * 6.2831853);
            float biasPh = (float)(r.NextDouble() * 6.2831853);

            using (Graphics gb = Graphics.FromImage(body))
            using (Graphics g1 = Graphics.FromImage(tipsA))
            using (Graphics g2 = Graphics.FromImage(tipsB))
            {
                Prepare(gb);
                Prepare(g1);
                Prepare(g2);

                // ---------- soft soot mass ----------
                FillWobble(gb, cx, cy, core * 1.16f, core * 1.14f, 4, 0.07f, ph2, Color.FromArgb(120, 10, 11, 14), Color.FromArgb(0, 8, 8, 11));
                FillWobble(gb, cx, cy, core * 1.03f, core * 1.02f, 5, 0.045f, ph1, Color.FromArgb(255, 13, 13, 17), Color.FromArgb(0, 9, 9, 12));
                FillSolidWobble(gb, cx, cy, core * 0.90f, core * 0.89f, 5, 0.035f, ph1, Color.FromArgb(255, 12, 12, 16));

                // restrained cool top-left / warm lower-right inside the body
                FillGlow(gb, cx - core * 0.30f, cy - core * 0.32f, core * 0.72f, Color.FromArgb(58, 78, 98, 126), Color.FromArgb(0, 70, 92, 118));
                FillGlow(gb, cx + core * 0.18f, cy + core * 0.36f, core * 0.58f, Color.FromArgb(58, 104, 68, 44), Color.FromArgb(0, 70, 44, 28));

                // ---------- layered tufts: two rings of soft locks ----------
                int clumps = Math.Max(12, (int)(18 + 56 * f));
                for (int ring = 0; ring < 2; ring++)
                {
                    for (int i = 0; i < clumps; i++)
                    {
                        float a = (float)((i + 0.5f + ((float)r.NextDouble() - 0.5f) * 0.85f) / clumps * Math.PI * 2.0);
                        float rr = (float)r.NextDouble();
                        float rootR = core * (ring == 0 ? 0.50f + 0.17f * rr : 0.64f + 0.17f * rr);
                        float bias = 1f + 0.15f * (float)Math.Sin(a + biasPh) + 0.07f * (float)Math.Sin(a * 2f + ph2);
                        float len = core * fuzzLen * (ring == 0 ? 0.74f + 0.56f * rr : 0.34f + 0.52f * rr) * bias;
                        float dir = a + swirl * (0.45f + 0.70f * (float)r.NextDouble());
                        float bend = swirl * len * (0.55f + 0.65f * (float)r.NextDouble()) + len * 0.28f * ((float)r.NextDouble() - 0.5f);
                        float bw = core * (0.19f + 0.17f * (float)r.NextDouble()) * (0.72f + 0.55f * f);
                        int kind = r.Next(100);
                        int cr = 13, cg = 13, cb = 17;
                        if (kind < 36) { cr = 24 + (int)(warm * 8); cg = 18 + (int)(warm * 5); cb = 16; }
                        else if (kind < 62) { cr = 16; cg = 21; cb = 30; }
                        int rootA = ring == 0 ? 196 : 242;
                        int tipA = ring == 0 ? 52 : 112;
                        float lift = 0.55f + 0.45f * (float)r.NextDouble();
                        Color rootC = Color.FromArgb(rootA, cr, cg, cb);
                        Color tipC = Color.FromArgb(tipA, Math.Min(255, cr + (int)(26 * lift)), Math.Min(255, cg + (int)(26 * lift)), Math.Min(255, cb + (int)(32 * lift)));
                        DrawTuft(gb, cx, cy, a, rootR, len, bend, bw, rootC, tipC);
                    }
                }

                // soft sheen across the tufts
                FillGlow(gb, cx - core * 0.22f, cy - core * 0.26f, core * 0.58f, Color.FromArgb(34, 82, 100, 128), Color.FromArgb(0, 82, 100, 128));
                FillGlow(gb, cx + core * 0.20f, cy + core * 0.34f, core * 0.52f, Color.FromArgb(28, 122, 80, 52), Color.FromArgb(0, 100, 66, 42));

                // ---------- fine strands, clustered around clump centres ----------
                int clumpsS = Math.Max(12, (int)(16 + 46 * f));
                float spacing = 2f * (float)Math.PI / clumpsS;
                int nStrands = (int)(60 + 300 * f);
                for (int i = 0; i < nStrands; i++)
                {
                    float aBase = (float)r.NextDouble() * 6.2831853f;
                    int clumpIdx = (int)Math.Floor(aBase / spacing);
                    float a = (clumpIdx + 0.5f + ((float)r.NextDouble() - 0.5f) * 0.8f) * spacing;
                    float rr = (float)r.NextDouble();
                    float rootR = core * (0.56f + 0.40f * rr);
                    float bias = 1f + 0.13f * (float)Math.Sin(a + biasPh);
                    float len = core * fuzzLen * (0.16f + 0.62f * (float)r.NextDouble()) * bias;
                    float dir = a + swirl * (0.42f + 0.55f * Hash01(clumpIdx, seed)) + ((float)r.NextDouble() - 0.5f) * 0.32f;
                    float turn = swirl * (0.42f + 0.55f * Hash01(clumpIdx, seed + 71)) + ((float)r.NextDouble() - 0.5f) * 0.22f;
                    float width = 0.9f + (float)r.NextDouble() * (1.1f + 1.4f * f);
                    int alpha = 46 + r.Next(126);
                    int cat = r.Next(100);
                    Color c;
                    if (cat < 56)
                        c = Color.FromArgb(alpha, 14 + r.Next(14), 14 + r.Next(14), 18 + r.Next(14));
                    else if (cat < 74)
                        c = Color.FromArgb((int)(alpha * 0.78f), 48 + r.Next(22), 35 + r.Next(16), 28 + r.Next(12));
                    else if (cat < 90)
                        c = Color.FromArgb((int)(alpha * 0.76f), 38 + r.Next(20), 52 + r.Next(18), 68 + r.Next(20));
                    else
                    {
                        float rim = RimAmount(a);
                        int ra = (int)((64 + r.Next(70)) * (0.45f + 0.65f * rim));
                        c = Color.FromArgb(ra, 124 + r.Next(46), 150 + r.Next(42), 182 + r.Next(42));
                    }
                    bool toTips = f > 0.18f && len > core * 0.20f;
                    if (!toTips)
                    {
                        DrawHair(gb, cx, cy, a, rootR, len, dir, turn, width, c);
                    }
                    else
                    {
                        float rel = len / Math.Max(1f, core * fuzzLen);
                        DrawHair(rel > 0.55f ? g2 : g1, cx, cy, a, rootR, len, dir, turn, width, c);
                    }
                }

                // ---------- long wispy outer hairs ----------
                int nWisp = (int)(f * f * 58);
                for (int i = 0; i < nWisp; i++)
                {
                    float aBase = (float)r.NextDouble() * 6.2831853f;
                    int widx = (int)Math.Floor(aBase / spacing);
                    float a = (widx + 0.5f + ((float)r.NextDouble() - 0.5f) * 0.8f) * spacing;
                    float rootR = core * (0.58f + 0.34f * (float)r.NextDouble());
                    float len = core * fuzzLen * (0.62f + 0.36f * (float)r.NextDouble());
                    float dir = a + swirl * (0.52f + 0.55f * Hash01(widx, seed + 113)) + ((float)r.NextDouble() - 0.5f) * 0.25f;
                    float turn = swirl * (0.55f + 0.60f * (float)r.NextDouble());
                    float width = 0.8f + (float)r.NextDouble() * 0.9f;
                    float rim = RimAmount(a);
                    int alpha = 34 + r.Next(62);
                    Color c;
                    if (rim > 0.35f && r.NextDouble() < 0.65)
                        c = Color.FromArgb((int)(alpha * (0.8f + 0.9f * rim)), 128 + r.Next(46), 156 + r.Next(40), 190 + r.Next(36));
                    else if (r.NextDouble() < 0.35)
                        c = Color.FromArgb(alpha, 52 + r.Next(22), 38 + r.Next(15), 30 + r.Next(12));
                    else
                        c = Color.FromArgb(alpha, 15 + r.Next(12), 15 + r.Next(12), 19 + r.Next(12));
                    DrawWisp(g2, cx, cy, a, rootR, len, dir, turn, width, c);
                }

                // ---------- cold rim light on the upper-right arc ----------
                float rimR = core * 1.02f;
                using (Pen rp = new Pen(Color.FromArgb(26, 118, 152, 194), core * 0.21f))
                {
                    rp.StartCap = LineCap.Round; rp.EndCap = LineCap.Round;
                    g2.DrawArc(rp, cx - rimR, cy - rimR, rimR * 2f, rimR * 2f, -130f, 104f);
                }
                using (Pen rp = new Pen(Color.FromArgb(54, 158, 188, 220), core * 0.085f))
                {
                    rp.StartCap = LineCap.Round; rp.EndCap = LineCap.Round;
                    g2.DrawArc(rp, cx - rimR, cy - rimR, rimR * 2f, rimR * 2f, -124f, 84f);
                }
                using (Pen rp = new Pen(Color.FromArgb(22, 140, 170, 206), core * 0.13f))
                {
                    rp.StartCap = LineCap.Round; rp.EndCap = LineCap.Round;
                    g2.DrawArc(rp, cx - rimR, cy - rimR, rimR * 2f, rimR * 2f, -190f, 46f);
                }

                int nRim = (int)(8 + 18 * f);
                for (int i = 0; i < nRim; i++)
                {
                    float a = -2.20f + (float)r.NextDouble() * 1.65f;
                    float rootR = core * (0.68f + 0.30f * (float)r.NextDouble());
                    float len = core * fuzzLen * (0.32f + 0.46f * (float)r.NextDouble());
                    float dir = a + swirl * (0.45f + 0.60f * (float)r.NextDouble());
                    float turn = swirl * (0.45f + 0.50f * (float)r.NextDouble());
                    float width = 0.8f + (float)r.NextDouble() * 0.8f;
                    Color c = Color.FromArgb(24 + r.Next(48), 150 + r.Next(44), 176 + r.Next(40), 206 + r.Next(34));
                    DrawWisp(g2, cx, cy, a, rootR, len, dir, turn, width, c);
                }
            }
        }

        // ---- soft shadow tiles & nibble stamps ------------------------------

        private static Bitmap[] BuildShadows()
        {
            int[] alphas = new int[] { 50, 82, 114, 148 };
            Bitmap[] res = new Bitmap[alphas.Length];
            for (int k = 0; k < alphas.Length; k++)
            {
                Bitmap bmp = new Bitmap(128, 48, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddEllipse(4f, 5f, 120f, 38f);
                        using (PathGradientBrush br = new PathGradientBrush(path))
                        {
                            br.CenterPoint = new PointF(64f, 24f);
                            br.CenterColor = Color.FromArgb(alphas[k], 8, 9, 12);
                            br.SurroundColors = new Color[] { Color.FromArgb(0, 8, 9, 12) };
                            g.FillPath(br, path);
                        }
                    }
                }
                res[k] = bmp;
            }
            return res;
        }

        private static Bitmap[] BuildBites(int seed)
        {
            Bitmap[] res = new Bitmap[6];
            for (int k = 0; k < res.Length; k++)
            {
                Random r = new Random(seed + k * 977 + 13);
                Bitmap bmp = new Bitmap(96, 96, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    Prepare(g);
                    float cx = 48f, cy = 48f;
                    float ph = (float)(r.NextDouble() * 6.2831853);
                    // soft outer shadow around the nibble
                    FillWobble(g, cx, cy, 43f, 42f, 6, 0.08f, ph, Color.FromArgb(67, 7, 7, 9), Color.FromArgb(0, 7, 7, 9));
                    // the dark bite itself, irregular scalloped edge
                    using (GraphicsPath p = WobblePath(cx, cy, 34f, 33f, 9, 0.11f, ph))
                    using (PathGradientBrush br = new PathGradientBrush(p))
                    {
                        br.CenterPoint = new PointF(cx - 3f, cy - 3f);
                        br.CenterColor = Color.FromArgb(255, 4, 4, 6);
                        br.SurroundColors = new Color[] { Color.FromArgb(232, 21, 18, 17) };
                        g.FillPath(br, p);
                    }
                    // crumbly soot flecks along the torn edge
                    for (int i = 0; i < 22; i++)
                    {
                        float a = (float)(r.NextDouble() * 6.2831853);
                        float rr = 29f + (float)r.NextDouble() * 9f;
                        float sz = 1.2f + (float)r.NextDouble() * 2.8f;
                        Color c = r.Next(2) == 0 ? Color.FromArgb(70 + r.Next(80), 38, 32, 28) : Color.FromArgb(70 + r.Next(70), 16, 14, 14);
                        using (SolidBrush b = new SolidBrush(c))
                            g.FillEllipse(b, cx + (float)Math.Cos(a) * rr - sz, cy + (float)Math.Sin(a) * rr - sz, sz * 2f, sz * 2f);
                    }
                    // faint warm bounce inside the hole
                    FillGlow(g, cx + 7f, cy + 9f, 22f, Color.FromArgb(34, 64, 44, 32), Color.FromArgb(0, 50, 34, 24));
                }
                res[k] = bmp;
            }
            return res;
        }
    }

    // =========================================================================
    //  Backgrounds / typography for /shot and /moods
    // =========================================================================
    static class Album
    {
        internal static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2f;
            p.AddArc(x, y, d, d, 180f, 90f);
            p.AddArc(x + w - d, y, d, d, 270f, 90f);
            p.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            p.AddArc(x, y + h - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }

        internal static Font MakeFont(string family, float size, FontStyle style)
        {
            try { return new Font(family, size, style, GraphicsUnit.Point); }
            catch { return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point); }
        }

        // A made-up blueprint sheet standing in for "desktop content" (never a real screenshot).
        internal static Bitmap ShotBackdrop(int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    Color.FromArgb(242, 243, 246), Color.FromArgb(199, 212, 230), 36f))
                    g.FillRectangle(lg, 0, 0, w, h);

                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddEllipse(-220, -260, 900, 720);
                    using (PathGradientBrush pg = new PathGradientBrush(p))
                    {
                        pg.CenterColor = Color.FromArgb(100, 255, 242, 224);
                        pg.SurroundColors = new Color[] { Color.FromArgb(0, 255, 242, 224) };
                        g.FillPath(pg, p);
                    }
                }
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddEllipse(w - 520, h - 440, 820, 660);
                    using (PathGradientBrush pg = new PathGradientBrush(p))
                    {
                        pg.CenterColor = Color.FromArgb(62, 170, 200, 238);
                        pg.SurroundColors = new Color[] { Color.FromArgb(0, 170, 200, 238) };
                        g.FillPath(pg, p);
                    }
                }

                // faint blueprint grid
                using (Pen gp = new Pen(Color.FromArgb(20, 74, 102, 136), 1f))
                {
                    for (int x = 36; x < w; x += 36) g.DrawLine(gp, x, 0, x, h);
                    for (int y = 20; y < h; y += 36) g.DrawLine(gp, 0, y, w, y);
                }

                using (Font f = MakeFont("Microsoft JhengHei UI", 10.5f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(165, 46, 76, 108)))
                    g.DrawString("煤炭屎鬼  ·  COAL SOOT", f, b, 72, 46);
                using (Font f = MakeFont("Microsoft JhengHei UI", 33f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 38, 54)))
                    g.DrawString("工程圖則  A0-102", f, b, 68, 72);
                using (Font f = MakeFont("Microsoft JhengHei UI", 14.5f, FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(84, 96, 114)))
                {
                    g.DrawString("呢個係桌面內容 — 煤炭屎鬼會慢慢食咗佢、震佢、跳嚟跳去……", f, b, 74, 150);
                    g.DrawString("動一動滑鼠，佢哋就會全部走晒。", f, b, 74, 182);
                }

                // drawing badge (top right)
                using (GraphicsPath badge = RoundRect(w - 356, 50, 284, 86, 12))
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(118, 255, 255, 255)))
                using (Pen bp = new Pen(Color.FromArgb(120, 100, 128, 158), 1.4f))
                {
                    g.FillPath(fb, badge);
                    g.DrawPath(bp, badge);
                }
                using (Font f = MakeFont("Segoe UI", 8.5f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(128, 66, 92, 118)))
                    g.DrawString("DRAWING  /  SHEET", f, b, w - 334, 62);
                using (Font f = MakeFont("Segoe UI", 15f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(58, 70, 88)))
                    g.DrawString("A0-102   ·   1 : 1", f, b, w - 334, 80);
                using (Font f = MakeFont("Microsoft JhengHei UI", 8.5f, FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(140, 92, 104, 122)))
                    g.DrawString("煤炭屎鬼  ·  工程圖則", f, b, w - 334, 110);

                // ruled drawing rows
                using (Pen ln = new Pen(Color.FromArgb(116, 112, 134, 160), 1.5f))
                using (Pen tick = new Pen(Color.FromArgb(130, 112, 134, 160), 1.7f))
                {
                    for (int i = 0; i < 8; i++)
                    {
                        int y = 286 + i * 68;
                        g.DrawLine(ln, 72, y, w - 72, y);
                        g.DrawLine(tick, 72, y - 7, 72, y + 7);
                        g.DrawLine(tick, w - 72, y - 7, w - 72, y + 7);
                        g.DrawLine(tick, w / 2, y - 4, w / 2, y + 4);
                    }
                    g.DrawLine(tick, 56, 286, 56, 762);
                    for (int y = 286; y <= 762; y += 68) g.DrawLine(tick, 52, y, 60, y);
                }

                // a few plan shapes on the right
                using (Pen plan = new Pen(Color.FromArgb(86, 92, 122, 154), 1.6f))
                {
                    using (GraphicsPath rr = RoundRect(885, 332, 372, 196, 20)) g.DrawPath(plan, rr);
                    g.DrawLine(plan, 885, 528, 1257, 332);
                    g.DrawLine(plan, 885, 332, 1257, 528);
                    g.DrawEllipse(plan, 965, 580, 190, 150);
                    g.DrawEllipse(plan, 1000, 610, 120, 90);
                    g.DrawLine(plan, 1060, 580, 1060, 730);
                    g.DrawLine(plan, 965, 655, 1155, 655);
                }

                using (Font f = MakeFont("Microsoft JhengHei UI", 8.5f, FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(125, 96, 112, 134)))
                    g.DrawString("PLAN  A0-102  ·  SOOT HABITAT  ·  DO NOT SCALE", f, b, 74, 804);
                using (Font f = MakeFont("Segoe UI", 8.5f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(135, 96, 112, 134)))
                    g.DrawString("SHEET 01 / 01", f, b, w - 152, 804);
            }
            return bmp;
        }

        // Card layout for the 8-expression mood sheet.
        internal static Bitmap MoodsBackdrop(int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            string[] zh = new string[] { "好奇", "呆滯", "得意", "滿足", "困倦", "傻笑", "驚青", "扭計" };
            string[] en = new string[] { "CURIOUS", "DAZED", "SMUG", "CONTENT", "SLEEPY", "GIDDY", "STARTLED", "GRUMPY" };
            string[] desc = new string[] {
                "眼仔碌碌，周圍望",
                "放空，慢半拍",
                "側眼偷笑，攞住戰利品",
                "瞇瞇笑，慢慢嘆",
                "半合眼，慢慢眨",
                "笑到見牙，彈吓彈吓",
                "豎毛、縮瞳、滴汗（逃走或突發）",
                "扁嘴，好少見嘅小脾氣"
            };
            Color[] accent = new Color[] {
                Color.FromArgb(118, 156, 180), Color.FromArgb(154, 158, 176), Color.FromArgb(196, 160, 132),
                Color.FromArgb(204, 160, 148), Color.FromArgb(136, 150, 184), Color.FromArgb(214, 174, 122),
                Color.FromArgb(126, 158, 188), Color.FromArgb(180, 134, 134)
            };

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    Color.FromArgb(244, 244, 246), Color.FromArgb(207, 216, 231), 24f))
                    g.FillRectangle(lg, 0, 0, w, h);

                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddEllipse(-180, -240, 860, 680);
                    using (PathGradientBrush pg = new PathGradientBrush(p))
                    {
                        pg.CenterColor = Color.FromArgb(95, 255, 243, 226);
                        pg.SurroundColors = new Color[] { Color.FromArgb(0, 255, 243, 226) };
                        g.FillPath(pg, p);
                    }
                }
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddEllipse(w - 520, h - 420, 800, 620);
                    using (PathGradientBrush pg = new PathGradientBrush(p))
                    {
                        pg.CenterColor = Color.FromArgb(58, 172, 200, 236);
                        pg.SurroundColors = new Color[] { Color.FromArgb(0, 172, 200, 236) };
                        g.FillPath(pg, p);
                    }
                }

                // quiet dotted paper
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(24, 88, 108, 136)))
                {
                    for (int y = 22; y < h; y += 34)
                    {
                        int off = ((y / 34) % 2) * 17;
                        for (int x = 22 + off; x < w; x += 34)
                            g.FillEllipse(dot, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
                    }
                }

                using (Font f = MakeFont("Microsoft JhengHei UI", 10.5f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(160, 46, 76, 108)))
                    g.DrawString("煤炭屎鬼  ·  COAL SOOT", f, b, 46, 25);
                using (Font f = MakeFont("Microsoft JhengHei UI", 30f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(32, 38, 54)))
                    g.DrawString("表情一覽", f, b, 42, 46);
                using (Font f = MakeFont("Segoe UI", 11f, FontStyle.Bold))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(136, 66, 92, 118)))
                    g.DrawString("MOOD SHEET  ·  8 EXPRESSIONS", f, b, 262, 68);
                using (Font f = MakeFont("Microsoft JhengHei UI", 11f, FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(124, 82, 96, 116)))
                    g.DrawString("以好奇、呆滯、得意、滿足、困倦為主；驚青只喺逃走或突發時短暫出現，扭計好罕見。", f, b, 48, 108);

                for (int i = 0; i < 8; i++)
                {
                    int col = i % 4, row = i / 4;
                    float x = 44f + col * 342f, y = 146f + row * 350f, cw = 326f, ch = 334f;

                    using (GraphicsPath sp = RoundRect(x + 2f, y + 5f, cw, ch, 22f))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(20, 30, 42, 60)))
                        g.FillPath(sb, sp);
                    using (GraphicsPath cp = RoundRect(x, y, cw, ch, 22f))
                    using (SolidBrush cb = new SolidBrush(Color.FromArgb(152, 255, 255, 255)))
                        g.FillPath(cb, cp);
                    using (GraphicsPath bp = RoundRect(x, y, cw, ch, 22f))
                    using (Pen pen = new Pen(Color.FromArgb(150, 255, 255, 255), 1.4f))
                        g.DrawPath(pen, bp);

                    using (GraphicsPath ap = RoundRect(x + 22f, y + 20f, 42f, 6f, 3f))
                    using (SolidBrush ab = new SolidBrush(accent[i]))
                        g.FillPath(ab, ap);
                    using (Font f = MakeFont("Segoe UI", 9.5f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(128, 112, 126, 146)))
                        g.DrawString((i + 1).ToString("00"), f, b, x + cw - 48f, y + 16f);

                    using (Font f = MakeFont("Microsoft JhengHei UI", 21f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(34, 40, 56)))
                        g.DrawString(zh[i], f, b, x + 21f, y + 198f);
                    using (Font f = MakeFont("Segoe UI", 8.5f, FontStyle.Bold))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(160, 92, 108, 130)))
                        g.DrawString(en[i], f, b, x + 23f, y + 240f);
                    using (Font f = MakeFont("Microsoft JhengHei UI", 10.2f, FontStyle.Regular))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 96, 108, 126)))
                        g.DrawString(desc[i], f, b, x + 22f, y + 266f);
                }
            }
            return bmp;
        }
    }

    // =========================================================================
    //  Simulation + rendering
    // =========================================================================
    class Scene : IDisposable
    {
        // Hard safety limit on how much of the sheet can ever be eaten/holed.
        // The user's coverCap is clamped to this; manifest allows up to 30%.
        public const int HardCoverCap = 30;
        public const int FurVariants = 14;

        public Bitmap Backdrop;
        public Graphics BackG;
        public int W, H;
        public float Elapsed;
        public float SpawnTimer;
        public float SpawnInterval = 0.78f;
        public bool Scattering;
        public bool AutoSpawn = true;
        public DateTime ScatterAt;
        public readonly List<Sprite> Sprites = new List<Sprite>();
        public readonly List<Crumb> Crumbs = new List<Crumb>();
        public CoalParams Params;
        public FurLibrary Fur;

        private readonly Random rnd;
        private readonly bool shotMode;

        // coverage budget grid (8px cells)
        private const int Cell = 8;
        private int gw, gh, budget, eatenCount, footprintCount;
        private bool[] eaten;

        // one local earthquake at a time
        private int carrying;
        private Sprite shaker;
        private Bitmap shakeClean;
        private Rectangle shakeRect;
        private int shakeDX, shakeDY;
        private float shakeTimer;
        private float shakeCooldown;

        public Scene(Bitmap backdrop, CoalParams p, int seed, bool shotMode)
        {
            Backdrop = backdrop;
            W = backdrop.Width;
            H = backdrop.Height;
            Params = p ?? new CoalParams();
            this.shotMode = shotMode;
            rnd = new Random(seed);
            Fur = new FurLibrary(Params.Fuzzy, FurVariants, seed + 97);

            BackG = Graphics.FromImage(backdrop);
            BackG.SmoothingMode = SmoothingMode.AntiAlias;
            BackG.InterpolationMode = InterpolationMode.HighQualityBicubic;
            BackG.PixelOffsetMode = PixelOffsetMode.HighQuality;
            BackG.CompositingQuality = CompositingQuality.HighQuality;

            gw = (W + Cell - 1) / Cell;
            gh = (H + Cell - 1) / Cell;
            eaten = new bool[gw * gh];
            int cap = Math.Min(HardCoverCap, Math.Max(0, Params.CoverCap));
            budget = (int)(gw * gh * (cap / 100.0));
        }

        public int CoverageCells { get { return eatenCount; } }
        public int BudgetCells { get { return budget; } }
        public int RemainingCells { get { return budget - eatenCount; } }
        public double CoveragePercent { get { return budget <= 0 ? 0.0 : eatenCount * 100.0 / (gw * gh); } }

        private float Fz { get { return Params.Fuzzy / 100f; } }

        private float FurReach(float r)
        {
            return r * (1.10f + 0.70f * Fz);
        }

        private float SizePace(float r)
        {
            float p = (float)Math.Pow(21f / Math.Max(4f, r), 0.42f);
            if (p < 0.62f) p = 0.62f;
            if (p > 1.66f) p = 1.66f;
            return p;
        }

        public void Dispose()
        {
            try { BackG.Dispose(); } catch { }
            try { if (Fur != null) Fur.Dispose(); } catch { }
            try { if (shakeClean != null) shakeClean.Dispose(); } catch { }
            try
            {
                for (int i = 0; i < Sprites.Count; i++)
                    if (Sprites[i].Carried != null) Sprites[i].Carried.Dispose();
            }
            catch { }
        }

        // ---- spawning & placement -------------------------------------------

        public void SpawnAtEdge(bool startInside)
        {
            if (Sprites.Count >= Params.Count) return;
            if (Sprites.Count >= 60) return;

            Sprite s = new Sprite();
            float sv = Params.SizeVariation / 100f;
            float lo = 21f - 12f * sv;
            float hi = 21f + 18f * sv;
            double roll = rnd.NextDouble();
            float t = (float)(roll * roll);          // many small, a few big
            s.Size = lo + (hi - lo) * t;
            s.Pace = SizePace(s.Size);
            s.Phase = (float)(rnd.NextDouble() * Math.PI * 2);
            s.Seed = (float)rnd.NextDouble();
            s.Variant = rnd.Next(Fur.VariantCount);
            s.Mood = Mood.Curious;
            s.Action = Act.Wander;
            s.ActionTime = 0.15f + (float)rnd.NextDouble() * 0.45f;
            s.HasFeet = rnd.NextDouble() < 0.34;
            s.HasArms = rnd.NextDouble() < 0.26;
            s.BlinkWait = 0.5f + (float)rnd.NextDouble() * 3.4f;
            s.GazeTimer = 0f;
            s.Startle = 0f;

            float margin = FurReach(s.Size) * 1.15f + 6f;
            if (startInside)
            {
                s.X = margin + (float)rnd.NextDouble() * Math.Max(1f, W - margin * 2f);
                s.Y = margin + (float)rnd.NextDouble() * Math.Max(1f, H - margin * 2f);
            }
            else
            {
                int edge = rnd.Next(4);
                if (edge == 0) { s.X = (float)rnd.NextDouble() * W; s.Y = -margin; }
                else if (edge == 1) { s.X = W + margin; s.Y = (float)rnd.NextDouble() * H; }
                else if (edge == 2) { s.X = (float)rnd.NextDouble() * W; s.Y = H + margin; }
                else { s.X = -margin; s.Y = (float)rnd.NextDouble() * H; }
            }
            PickTarget(s, startInside);
            float dx = s.TX - s.X, dy = s.TY - s.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) len = 1f;
            float sp = (15f + (float)rnd.NextDouble() * 15f) * (float)Params.Speed * s.Pace;
            s.VX = dx / len * sp;
            s.VY = dy / len * sp;
            Sprites.Add(s);
        }

        private void PickTarget(Sprite s, bool near)
        {
            float margin = FurReach(s.Size) * 1.02f + 8f;
            float cx = W * 0.48f, cy = H * 0.52f;
            float spread = near ? 0.52f : 0.28f;
            double ang = rnd.NextDouble() * Math.PI * 2.0;
            double rad = rnd.NextDouble() * spread;
            float tx = cx + (float)(Math.Cos(ang) * rad * W);
            float ty = cy + (float)(Math.Sin(ang) * rad * H);
            float maxX = Math.Max(margin + 1f, W - margin);
            float maxY = Math.Max(margin + 1f, H - margin);
            s.TX = Math.Max(margin, Math.Min(maxX, tx));
            s.TY = Math.Max(margin, Math.Min(maxY, ty));
        }

        private void AimAtTarget(Sprite s, float speed)
        {
            float dx = s.TX - s.X, dy = s.TY - s.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) { s.VX = speed; s.VY = 0f; return; }
            s.VX = dx / len * speed;
            s.VY = dy / len * speed;
        }

        // ---- action selection ------------------------------------------------

        private Act PickWeightedAction()
        {
            float m = Params.Mischief / 100f;
            float e = Params.Eat / 100f;
            // eat=0 => never eats; mischief=0 => no hops/carry/shake, only eating/dazing
            float wEat = 80f * e;
            float wHop = 45f * m;
            float wCarry = 30f * m;
            float wShake = 20f * m;
            float wWander = 26f;
            float total = wEat + wHop + wCarry + wShake + wWander;
            double roll = rnd.NextDouble() * total;
            if (roll < wEat) return Act.Eat;
            roll -= wEat;
            if (roll < wHop) return Act.Hop;
            roll -= wHop;
            if (roll < wCarry) return Act.Carry;
            roll -= wCarry;
            if (roll < wShake) return Act.Shake;
            return Act.Wander;
        }

        private Mood MoodForAction(Act a)
        {
            int roll = rnd.Next(100);
            switch (a)
            {
                case Act.Eat:
                    if (roll < 55) return Mood.Content;
                    if (roll < 76) return Mood.Giddy;
                    if (roll < 92) return Mood.Smug;
                    return Mood.Grumpy;                  // rare little grump
                case Act.Hop:
                    if (roll < 40) return Mood.Giddy;
                    if (roll < 70) return Mood.Curious;
                    if (roll < 88) return Mood.Smug;
                    return Mood.Content;
                case Act.Carry:
                    if (roll < 50) return Mood.Smug;
                    if (roll < 78) return Mood.Giddy;
                    return Mood.Curious;
                case Act.Shake:
                    if (roll < 55) return Mood.Smug;
                    if (roll < 78) return Mood.Curious;
                    if (roll < 90) return Mood.Grumpy;
                    return Mood.Content;
                default:
                    if (roll < 28) return Mood.Curious;
                    if (roll < 54) return Mood.Daze;
                    if (roll < 74) return Mood.Sleepy;
                    if (roll < 86) return Mood.Content;
                    if (roll < 96) return Mood.Smug;
                    return Mood.Giddy;
            }
        }

        private void NewAction(Sprite s)
        {
            Act next = PickWeightedAction();
            if (next == Act.Shake && (shaker != null || shakeClean != null || shakeCooldown > 0f || Elapsed < 2.0f))
                next = Act.Wander;
            if (next == Act.Carry && (carrying >= 4 || Elapsed < 3.0f || RemainingCells < 120))
                next = (Params.Mischief > 0 ? Act.Hop : Act.Wander);
            if (next == Act.Eat && (Params.Eat <= 0 || RemainingCells < 10))
                next = Act.Wander;
            StartAction(s, next, false);
        }

        private void StartAction(Sprite s, Act next, bool forced)
        {
            s.Action = next;
            s.ActionT = 0f;
            s.State = 0f;
            s.PrevU = 0f;
            s.HopY = 0f;
            s.HopVy = 0f;
            s.WobX = 0f;
            s.Chew = 0f;
            s.BiteTimer = 0f;
            float spd = (float)Params.Speed;
            float pace = s.Pace > 0.01f ? s.Pace : 1f;
            if (!forced) s.Mood = MoodForAction(next);

            switch (next)
            {
                case Act.Eat:
                    s.ActionTime = 2.6f + (float)rnd.NextDouble() * 3.4f;
                    PickTarget(s, true);
                    AimAtTarget(s, (32f + (float)rnd.NextDouble() * 32f) * spd * pace);
                    s.BiteTimer = 0.10f + (float)rnd.NextDouble() * 0.20f;
                    break;

                case Act.Hop:
                    s.ActionTime = 2.6f + (float)rnd.NextDouble() * 3.2f;
                    PickTarget(s, true);
                    AimAtTarget(s, (24f + (float)rnd.NextDouble() * 20f) * spd * pace);
                    break;

                case Act.Wander:
                    s.ActionTime = 3.4f + (float)rnd.NextDouble() * 3.8f;
                    PickTarget(s, true);
                    AimAtTarget(s, (13f + (float)rnd.NextDouble() * 13f) * spd * pace);
                    break;

                case Act.Shake:
                    s.ActionTime = 1.8f + (float)rnd.NextDouble() * 0.9f;
                    s.VX = 0f;
                    s.VY = 0f;
                    StartShake(s);
                    break;

                case Act.Carry:
                    s.ActionTime = 60f;
                    if (!GrabPiece(s))
                    {
                        StartAction(s, Act.Wander, forced);
                        return;
                    }
                    {
                        float dl = s.X, dr = W - s.X, dtp = s.Y, db = H - s.Y;
                        float dx = 0f, dy = 0f;
                        if (dl <= dr && dl <= dtp && dl <= db) dx = -1f;
                        else if (dr <= dl && dr <= dtp && dr <= db) dx = 1f;
                        else if (dtp <= db) dy = -1f;
                        else dy = 1f;
                        float csp = (18f + (float)rnd.NextDouble() * 14f) * spd * pace;
                        s.VX = dx * csp;
                        s.VY = dy * csp;
                    }
                    break;
            }
        }

        // ---- coverage helpers ------------------------------------------------

        private int CountCells(float cx, float cy, float rx, float ry)
        {
            if (rx <= 0.1f || ry <= 0.1f) return 0;
            int x0 = Math.Max(0, (int)Math.Floor((cx - rx) / Cell));
            int x1 = Math.Min(gw - 1, (int)Math.Floor((cx + rx) / Cell));
            int y0 = Math.Max(0, (int)Math.Floor((cy - ry) / Cell));
            int y1 = Math.Min(gh - 1, (int)Math.Floor((cy + ry) / Cell));
            float invx = 1f / rx, invy = 1f / ry;
            int n = 0;
            for (int gyi = y0; gyi <= y1; gyi++)
            {
                float py = (gyi + 0.5f) * Cell;
                float dy = (py - cy) * invy;
                float dy2 = dy * dy;
                if (dy2 > 1f) continue;
                int row = gyi * gw;
                for (int gxi = x0; gxi <= x1; gxi++)
                {
                    int idx = row + gxi;
                    if (eaten[idx]) continue;
                    float px = (gxi + 0.5f) * Cell;
                    float dx = (px - cx) * invx;
                    if (dx * dx + dy2 <= 1f) n++;
                }
            }
            return n;
        }

        private void MarkCells(float cx, float cy, float rx, float ry)
        {
            if (rx <= 0.1f || ry <= 0.1f) return;
            int x0 = Math.Max(0, (int)Math.Floor((cx - rx) / Cell));
            int x1 = Math.Min(gw - 1, (int)Math.Floor((cx + rx) / Cell));
            int y0 = Math.Max(0, (int)Math.Floor((cy - ry) / Cell));
            int y1 = Math.Min(gh - 1, (int)Math.Floor((cy + ry) / Cell));
            float invx = 1f / rx, invy = 1f / ry;
            for (int gyi = y0; gyi <= y1; gyi++)
            {
                float py = (gyi + 0.5f) * Cell;
                float dy = (py - cy) * invy;
                float dy2 = dy * dy;
                if (dy2 > 1f) continue;
                int row = gyi * gw;
                for (int gxi = x0; gxi <= x1; gxi++)
                {
                    int idx = row + gxi;
                    if (eaten[idx]) continue;
                    float px = (gxi + 0.5f) * Cell;
                    float dx = (px - cx) * invx;
                    if (dx * dx + dy2 <= 1f)
                    {
                        eaten[idx] = true;
                        eatenCount++;
                    }
                }
            }
        }

        // ---- eating ----------------------------------------------------------

        private static void DrawStampRotated(Graphics g, Bitmap bmp, float cx, float cy, float size, float rot)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(rot);
            g.DrawImage(bmp, new RectangleF(-size / 2f, -size / 2f, size, size));
            g.Restore(st);
        }

        private bool TryBite(Sprite s, float bx, float by, float baseR, float strength)
        {
            int avail = budget - eatenCount;
            if (avail < 8) return false;
            float drawR = baseR * (0.72f + 0.40f * strength);
            if (drawR < 4f) drawR = 4f;
            float markR = drawR * 1.25f;
            int est = (int)(Math.PI * markR * markR / (Cell * Cell)) + 1;
            if (est > avail)
            {
                float sc = (float)Math.Sqrt(avail * (double)(Cell * Cell) / Math.PI) / markR * 0.93f;
                if (sc < 0.35f) return false;
                drawR *= sc;
                markR *= sc;
                if (drawR < 4.5f) return false;
            }
            int n = CountCells(bx, by, markR, markR);
            if (n == 0) return false;
            if (n > avail)
            {
                float sc = (float)Math.Sqrt(avail / (double)n) * 0.93f;
                drawR *= sc;
                markR *= sc;
                if (drawR < 4.5f) return false;
                n = CountCells(bx, by, markR, markR);
                if (n == 0 || n > budget - eatenCount) return false;
            }
            MarkCells(bx, by, markR, markR);

            float stampScale = 96f / 34f;
            DrawStampRotated(BackG, Fur.Bite[rnd.Next(Fur.Bite.Length)], bx, by, drawR * stampScale, (float)(rnd.NextDouble() * 360.0));
            int extra = 1 + rnd.Next(2);
            for (int k = 0; k < extra; k++)
            {
                float ang = (float)(rnd.NextDouble() * 6.2831853);
                float off = drawR * (0.36f + 0.18f * (float)rnd.NextDouble());
                float er2 = drawR * (0.42f + 0.18f * (float)rnd.NextDouble());
                float ex = bx + (float)Math.Cos(ang) * off;
                float ey = by + (float)Math.Sin(ang) * off;
                DrawStampRotated(BackG, Fur.Bite[rnd.Next(Fur.Bite.Length)], ex, ey, er2 * stampScale, (float)(rnd.NextDouble() * 360.0));
            }
            return true;
        }

        private void EmitCrumbs(float x, float y, float radius, int count, float sprSize)
        {
            for (int k = 0; k < count; k++)
            {
                if (Crumbs.Count >= 140) Crumbs.RemoveAt(0);
                float ang = (float)(rnd.NextDouble() * 6.2831853);
                float rr = radius * (0.35f + 0.70f * (float)rnd.NextDouble());
                Crumb c = new Crumb();
                c.X = x + (float)Math.Cos(ang) * rr;
                c.Y = y + (float)Math.Sin(ang) * rr * 0.8f;
                c.VX = (float)Math.Cos(ang) * (20f + 55f * (float)rnd.NextDouble());
                c.VY = -24f - 66f * (float)rnd.NextDouble();
                c.Life = 0.45f + 0.55f * (float)rnd.NextDouble();
                c.MaxLife = c.Life;
                c.Size = Math.Max(1.1f, sprSize * (0.042f + 0.055f * (float)rnd.NextDouble()));
                c.Warm = rnd.NextDouble() < 0.38;
                Crumbs.Add(c);
            }
        }

        private void EmitDust(float x, float y, int count, float sprSize)
        {
            for (int k = 0; k < count; k++)
            {
                if (Crumbs.Count >= 140) Crumbs.RemoveAt(0);
                Crumb c = new Crumb();
                c.X = x + ((float)rnd.NextDouble() - 0.5f) * sprSize * 1.1f;
                c.Y = y + ((float)rnd.NextDouble() - 0.5f) * sprSize * 0.3f;
                c.VX = ((float)rnd.NextDouble() - 0.5f) * 50f;
                c.VY = -6f - 20f * (float)rnd.NextDouble();
                c.Life = 0.32f + 0.30f * (float)rnd.NextDouble();
                c.MaxLife = c.Life;
                c.Size = Math.Max(1.2f, sprSize * (0.045f + 0.045f * (float)rnd.NextDouble()));
                c.Dust = true;
                Crumbs.Add(c);
            }
        }

        // ---- oval pieces & local earthquake ----------------------------------

        private static GraphicsPath OvalPath(float cx, float cy, float rx, float ry, float phase)
        {
            const int N = 64;
            PointF[] pts = new PointF[N];
            for (int i = 0; i < N; i++)
            {
                float a = (float)(i * Math.PI * 2.0 / N);
                float w = 1f + 0.022f * (float)Math.Sin(a * 3f + phase) + 0.012f * (float)Math.Sin(a * 5f + phase * 2.1f);
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rx * w, cy + (float)Math.Sin(a) * ry * w);
            }
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(pts);
            return p;
        }

        // Takes an oval bite-shaped piece of the desktop (no square sticker), leaves a
        // matching soft-edged oval hole, and lets the sprite haul it away.
        private bool GrabPiece(Sprite s)
        {
            if (s.Carried != null) return false;
            float avail = budget - eatenCount;
            if (avail < 90) return false;

            float pwf = Math.Max(36f, Math.Min(104f, s.Size * 2.45f));
            float phf = pwf * (0.72f + 0.10f * (float)rnd.NextDouble());
            const float markScale = 1.16f;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                float ccx = s.X;
                float ccy = s.Y + s.Size * 0.18f;
                float left = Math.Max(3f, Math.Min(W - pwf - 3f, ccx - pwf / 2f));
                float top = Math.Max(3f, Math.Min(H - phf - 3f, ccy - phf / 2f));
                ccx = left + pwf / 2f;
                ccy = top + phf / 2f;

                int need = CountCells(ccx, ccy, pwf * 0.5f * markScale, phf * 0.5f * markScale);
                int leftAvail = budget - eatenCount;
                if (need == 0) return false;
                if (need <= leftAvail) break;
                float sc = (float)Math.Sqrt(Math.Max(0.05, leftAvail * 0.92 / need));
                pwf *= sc;
                phf *= sc;
                if (attempt == 2 || pwf < 30f || phf < 22f) return false;
            }

            int pwi = Math.Max(26, (int)Math.Round(pwf));
            int phi = Math.Max(20, (int)Math.Round(phf));
            float pcx = s.X;
            float pcy = s.Y + s.Size * 0.18f;
            float pl = Math.Max(3f, Math.Min(W - pwi - 3f, pcx - pwi / 2f));
            float pt = Math.Max(3f, Math.Min(H - phi - 3f, pcy - phi / 2f));
            pcx = pl + pwi / 2f;
            pcy = pt + phi / 2f;

            int finalNeed = CountCells(pcx, pcy, pwi * 0.5f * markScale, phi * 0.5f * markScale);
            if (finalNeed == 0 || finalNeed > budget - eatenCount) return false;

            float phase = 0.7f + s.Seed * 4.7f;
            Program.Trace("GrabPiece center=" + pcx.ToString("0") + "," + pcy.ToString("0") +
                          " size=" + pwi + "x" + phi + " eaten=" + eatenCount);

            // cut the wobbly oval piece out of the current desktop
            Bitmap piece = new Bitmap(pwi, phi, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(piece))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (GraphicsPath clip = OvalPath(pwi / 2f, phi / 2f, pwi / 2f - 1.2f, phi / 2f - 1.2f, phase))
                {
                    g.SetClip(clip);
                    g.DrawImage(Backdrop, new RectangleF(0, 0, pwi, phi), new RectangleF(pl, pt, pwi, phi), GraphicsUnit.Pixel);
                    g.ResetClip();
                    using (Pen edge = new Pen(Color.FromArgb(150, 8, 8, 11), Math.Max(2.0f, pwi * 0.026f)))
                    {
                        edge.LineJoin = LineJoin.Round;
                        g.DrawPath(edge, clip);
                    }
                    using (Pen hi = new Pen(Color.FromArgb(105, 250, 248, 240), Math.Max(1.0f, pwi * 0.014f)))
                    {
                        hi.StartCap = LineCap.Round;
                        hi.EndCap = LineCap.Round;
                        g.DrawArc(hi, 2.2f, 2.2f, pwi - 4.4f, phi - 4.4f, 195f, 80f);
                    }
                }
            }

            // the hole it left behind (soft irregular oval, never a square)
            using (GraphicsPath halo = OvalPath(pcx, pcy, pwi / 2f + 3f, phi / 2f + 3f, phase))
            using (PathGradientBrush hb = new PathGradientBrush(halo))
            {
                hb.CenterColor = Color.FromArgb(58, 6, 6, 8);
                hb.SurroundColors = new Color[] { Color.FromArgb(0, 6, 6, 8) };
                BackG.FillPath(hb, halo);
            }
            using (GraphicsPath hole = OvalPath(pcx, pcy, pwi / 2f, phi / 2f, phase))
            using (PathGradientBrush hb = new PathGradientBrush(hole))
            {
                hb.CenterPoint = new PointF(pcx - pwi * 0.06f, pcy - phi * 0.08f);
                hb.CenterColor = Color.FromArgb(255, 4, 4, 6);
                hb.SurroundColors = new Color[] { Color.FromArgb(255, 14, 12, 12) };
                BackG.FillPath(hb, hole);
                using (Pen rim = new Pen(Color.FromArgb(90, 64, 58, 54), Math.Max(1.2f, pwi * 0.018f)))
                {
                    rim.StartCap = LineCap.Round;
                    rim.EndCap = LineCap.Round;
                    BackG.DrawArc(rim, pcx - pwi / 2f + 2f, pcy - phi / 2f + 2f, pwi - 4f, phi - 4f, 25f, 90f);
                }
            }

            MarkCells(pcx, pcy, pwi * 0.5f * markScale, phi * 0.5f * markScale);
            s.Carried = piece;
            s.CarriedCX = pcx;
            s.CarriedCY = pcy;
            carrying++;
            return true;
        }

        private void StartShake(Sprite s)
        {
            if (shaker != null || shakeClean != null) return;
            int pw = Math.Min(400, (int)(280 + s.Size * 2.4f));
            int ph = Math.Min(270, (int)(190 + s.Size * 1.7f));
            if (pw > W) pw = W;
            if (ph > H) ph = H;
            pw = Math.Max(40, pw);
            ph = Math.Max(40, ph);
            int px = (int)Math.Max(0, Math.Min(W - pw, s.X - pw / 2f));
            int py = (int)Math.Max(0, Math.Min(H - ph, s.Y - ph / 2f));
            shakeRect = new Rectangle(px, py, pw, ph);
            shakeClean = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
            using (Graphics pg = Graphics.FromImage(shakeClean))
            {
                pg.DrawImage(Backdrop, new Rectangle(0, 0, pw, ph), shakeRect, GraphicsUnit.Pixel);
            }
            shaker = s;
            shakeTimer = 0f;
            shakeDX = 0;
            shakeDY = 0;

            // nearby sprites get a brief startle — a special event, not a permanent mood
            float radius = 220f + s.Size * 4f;
            for (int i = 0; i < Sprites.Count; i++)
            {
                Sprite o = Sprites[i];
                if (o == s) continue;
                float dx = o.X - s.X, dy = o.Y - s.Y;
                if (dx * dx + dy * dy < radius * radius) o.Startle = Math.Max(o.Startle, 0.55f);
            }
        }

        private void EndShake()
        {
            if (shakeClean == null) return;
            try { BackG.DrawImage(shakeClean, shakeRect); } catch { }
            shakeClean.Dispose();
            shakeClean = null;
            shaker = null;
            shakeDX = 0;
            shakeDY = 0;
            shakeCooldown = 2.2f + 1.2f * (1f - Params.Mischief / 100f);
        }

        // ---- movement helpers ------------------------------------------------

        private void MoveToward(Sprite s, float dt, float speedScale)
        {
            float dx = s.TX - s.X, dy = s.TY - s.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float reach = Math.Max(20f, s.Size * 1.25f);
            if (dist < reach)
            {
                PickTarget(s, true);
                return;
            }
            float spd = (float)Math.Sqrt(s.VX * s.VX + s.VY * s.VY);
            if (spd < 4f) spd = 26f * (float)Params.Speed * (s.Pace > 0.01f ? s.Pace : 1f);
            float targetSp = spd * speedScale;
            float wantX = dx / dist * targetSp;
            float wantY = dy / dist * targetSp;
            float steer = Math.Min(1f, dt * 3.2f);
            s.VX += (wantX - s.VX) * steer;
            s.VY += (wantY - s.VY) * steer;

            float wob = (float)Math.Sin(s.Phase * 1.25f + s.Seed * 6f) * (3.5f + s.Size * 0.09f);
            float px = -dy / dist, py = dx / dist;
            s.X += (s.VX + px * wob) * dt;
            s.Y += (s.VY + py * wob) * dt;
        }

        private void OnHopLand(Sprite s)
        {
            float big = Math.Min(1f, s.Size / 30f);
            s.JiggleV -= 1.7f + big * 0.9f;
            s.PoofV += 4.2f + big * 2.2f;
            EmitDust(s.X, s.Y + s.Size * 0.95f, 2 + rnd.Next(2), s.Size);
            TryFootprint(s);
            if (big > 0.80f && Params.Mischief > 0)
            {
                float rad = 80f + s.Size * 3.5f;
                for (int i = 0; i < Sprites.Count; i++)
                {
                    Sprite o = Sprites[i];
                    if (o == s || o.Startle > 0f) continue;
                    float dx = o.X - s.X, dy = o.Y - s.Y;
                    if (dx * dx + dy * dy < rad * rad) o.Startle = Math.Max(o.Startle, 0.32f);
                }
            }
        }

        private void TryFootprint(Sprite s)
        {
            if (footprintCount >= 700) return;
            if (RemainingCells < 10) return;
            if (!s.HasFeet) return;
            float footY = s.Y + s.Size * 0.98f;
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = s.X + side * s.Size * 0.27f + ((float)rnd.NextDouble() - 0.5f) * s.Size * 0.15f;
                float fy = footY + (side > 0 ? 0f : s.Size * 0.14f) + ((float)rnd.NextDouble() - 0.5f) * 3f;
                int alpha = 30 + rnd.Next(18);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, 10, 9, 10)))
                    BackG.FillEllipse(b, fx - s.Size * 0.13f, fy - s.Size * 0.075f, s.Size * 0.26f, s.Size * 0.15f);
            }
            footprintCount++;
        }

        // ---- per-frame animation helpers -------------------------------------

        private void UpdateSprings(Sprite s, float dt)
        {
            float k = 1f - (float)Math.Exp(-dt * 9.0f);
            float lagTX = -s.VX * 0.075f;
            float lagTY = -(s.VY - s.HopVy) * 0.075f;
            float r = s.Size;
            float maxLag = r * 0.42f;
            if (lagTX > maxLag) lagTX = maxLag; else if (lagTX < -maxLag) lagTX = -maxLag;
            if (lagTY > maxLag) lagTY = maxLag; else if (lagTY < -maxLag) lagTY = -maxLag;
            s.LagX += (lagTX - s.LagX) * k;
            s.LagY += (lagTY - s.LagY) * k;

            // landing "poof": outer tips push out then settle
            s.PoofV += (-s.Poof * 130f - s.PoofV * 10.5f) * dt;
            s.Poof += s.PoofV * dt;
            if (s.Poof < -0.4f) s.Poof = -0.4f; else if (s.Poof > 0.9f) s.Poof = 0.9f;

            // squash & stretch
            s.JiggleV += (-s.Jiggle * 170f - s.JiggleV * 13f) * dt;
            s.Jiggle += s.JiggleV * dt;
            if (s.Jiggle < -0.22f) s.Jiggle = -0.22f; else if (s.Jiggle > 0.20f) s.Jiggle = 0.20f;
        }

        private void UpdateBlink(Sprite s, float dt)
        {
            float cute = Params.Cute / 100f;
            if (s.Blinking)
            {
                s.BlinkT += dt;
                if (s.BlinkT >= s.BlinkDur)
                {
                    s.Blinking = false;
                    s.BlinkT = 0f;
                    ScheduleBlink(s, cute);
                }
                return;
            }
            if (s.Startle > 0f || Scattering)
            {
                s.BlinkWait = Math.Max(s.BlinkWait, 0.6f);
                return;
            }
            s.BlinkWait -= dt;
            if (s.BlinkWait <= 0f)
            {
                if (s.BlinkDouble)
                {
                    s.BlinkDouble = false;
                    s.BlinkDur = 0.07f + (float)rnd.NextDouble() * 0.035f;
                }
                else if (s.Mood == Mood.Sleepy)
                    s.BlinkDur = 0.62f + (float)rnd.NextDouble() * 0.55f;
                else if (s.Mood == Mood.Daze)
                    s.BlinkDur = 0.34f + (float)rnd.NextDouble() * 0.30f;
                else
                    s.BlinkDur = 0.10f + (float)rnd.NextDouble() * 0.075f;
                s.BlinkT = 0f;
                s.Blinking = true;
            }
        }

        private void ScheduleBlink(Sprite s, float cute)
        {
            float sleepy = s.Mood == Mood.Sleepy ? 0.62f : (s.Mood == Mood.Daze ? 0.80f : 1f);
            float minI = (6.4f - 4.9f * cute) * sleepy;
            float maxI = (14.5f - 9.8f * cute) * sleepy;
            if (minI < 0.9f) minI = 0.9f;
            if (maxI < minI + 0.6f) maxI = minI + 0.6f;
            float quick = 0.35f * cute;
            if (rnd.NextDouble() < quick)
            {
                s.BlinkDouble = true;
                s.BlinkWait = 0.13f + (float)rnd.NextDouble() * 0.09f;
            }
            else
            {
                s.BlinkDouble = false;
                s.BlinkWait = minI + (float)rnd.NextDouble() * (maxI - minI);
            }
        }

        private void UpdateGaze(Sprite s, float dt)
        {
            s.GazeTimer -= dt;
            if (s.GazeTimer <= 0f)
            {
                s.GazeTimer = 0.7f + (float)rnd.NextDouble() * 1.8f;
                Mood eff = s.Startle > 0f ? Mood.Startled : s.Mood;
                float tx = 0f, ty = 0f;
                switch (eff)
                {
                    case Mood.Curious: tx = ((float)rnd.NextDouble() - 0.5f) * 1.5f; ty = -0.15f + ((float)rnd.NextDouble() - 0.5f) * 0.9f; break;
                    case Mood.Daze: tx = ((float)rnd.NextDouble() - 0.5f) * 0.8f; ty = 0.15f + ((float)rnd.NextDouble() - 0.5f) * 0.7f; break;
                    case Mood.Smug: tx = (s.Seed > 0.5f ? 0.75f : -0.75f); ty = 0.05f; break;
                    case Mood.Content: tx = ((float)rnd.NextDouble() - 0.5f) * 0.45f; ty = 0.12f; break;
                    case Mood.Sleepy: tx = ((float)rnd.NextDouble() - 0.5f) * 0.3f; ty = 0.42f; break;
                    case Mood.Grumpy: tx = (s.Seed > 0.5f ? -0.55f : 0.55f); ty = 0.18f; break;
                    case Mood.Giddy: tx = ((float)rnd.NextDouble() - 0.5f) * 0.5f; ty = -0.05f; break;
                    case Mood.Startled: tx = ((float)rnd.NextDouble() - 0.5f) * 0.4f; ty = -0.12f; break;
                }
                float vx = s.VX, vy = s.VY - s.HopVy;
                float vm = (float)Math.Sqrt(vx * vx + vy * vy);
                if (vm > 8f && eff != Mood.Sleepy && eff != Mood.Daze)
                {
                    tx = tx * 0.45f + vx / vm * 0.65f;
                    ty = ty * 0.45f + vy / vm * 0.65f;
                }
                s.GazeTX = Math.Max(-1f, Math.Min(1f, tx));
                s.GazeTY = Math.Max(-1f, Math.Min(1f, ty));
            }
            float k = Math.Min(1f, dt * 5.5f);
            s.GazeX += (s.GazeTX - s.GazeX) * k;
            s.GazeY += (s.GazeTY - s.GazeY) * k;
        }

        private void UpdateCrumbs(float dt)
        {
            for (int i = Crumbs.Count - 1; i >= 0; i--)
            {
                Crumb c = Crumbs[i];
                c.Life -= dt;
                if (c.Life <= 0f) { Crumbs.RemoveAt(i); continue; }
                c.VY += 250f * dt;
                c.VX *= (1f - 1.6f * dt);
                c.X += c.VX * dt;
                c.Y += c.VY * dt;
            }
        }

        public void BeginScatter()
        {
            if (Scattering) return;
            Scattering = true;
            ScatterAt = DateTime.Now;
            EndShake();
            float cx = W * 0.5f, cy = H * 0.5f;
            for (int i = 0; i < Sprites.Count; i++)
            {
                Sprite s = Sprites[i];
                s.Mood = Mood.Startled;
                s.Startle = 1.2f;
                s.Blinking = false;
                s.HopY = 0f;
                s.HopVy = 0f;
                s.WobX = 0f;
                float dx = s.X - cx, dy = s.Y - cy;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1f)
                {
                    dx = (float)rnd.NextDouble() - 0.5f;
                    dy = (float)rnd.NextDouble() - 0.5f;
                    len = (float)Math.Sqrt(dx * dx + dy * dy) + 0.001f;
                }
                float speed = 1150f + (float)rnd.NextDouble() * 550f;
                s.VX = dx / len * speed + ((float)rnd.NextDouble() - 0.5f) * 280f;
                s.VY = dy / len * speed + ((float)rnd.NextDouble() - 0.5f) * 280f;
                s.Scatter = true;
                if (s.Carried != null) { s.Carried.Dispose(); s.Carried = null; }
            }
            carrying = 0;
            Crumbs.Clear();
        }

        // ---- simulation ------------------------------------------------------

        public void Update(float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            if (Scattering)
            {
                for (int i = Sprites.Count - 1; i >= 0; i--)
                {
                    Sprite s = Sprites[i];
                    s.X += s.VX * dt;
                    s.Y += s.VY * dt;
                    s.Phase += dt * 6f;
                    float lim = s.Size * 8f + 90f;
                    if (s.X < -lim || s.X > W + lim || s.Y < -lim || s.Y > H + lim)
                    {
                        if (s.Carried != null) { s.Carried.Dispose(); s.Carried = null; }
                        Sprites.RemoveAt(i);
                    }
                }
                UpdateCrumbs(dt);
                return;
            }

            Elapsed += dt;
            if (shakeCooldown > 0f) shakeCooldown -= dt;

            if (AutoSpawn)
            {
                SpawnTimer += dt;
                if (Elapsed > 0.8f && SpawnTimer >= SpawnInterval)
                {
                    SpawnTimer = 0f;
                    if (Sprites.Count < Params.Count)
                    {
                        SpawnAtEdge(false);
                        SpawnInterval = Math.Max(0.30f, SpawnInterval * 0.93f);
                    }
                }
            }

            // shaking patch: restore, then redraw with a random offset
            if (shaker != null && shakeClean != null)
            {
                shakeTimer -= dt;
                if (shakeTimer <= 0f)
                {
                    shakeTimer = 0.045f;
                    int amp = Math.Max(4, (int)(5 + shaker.Size * 0.12f));
                    shakeDX = rnd.Next(-amp, amp + 1);
                    shakeDY = rnd.Next(-amp, amp + 1);
                }
                BackG.DrawImage(shakeClean, shakeRect);
                BackG.DrawImage(shakeClean, shakeRect.X + shakeDX, shakeRect.Y + shakeDY);
            }

            float spd = (float)Params.Speed;
            for (int i = Sprites.Count - 1; i >= 0; i--)
            {
                Sprite s = Sprites[i];
                s.Phase += dt * (1.8f + s.Seed * 2.2f) * (0.55f + 0.45f * spd);
                s.ActionT += dt;
                s.ActionTime -= dt;
                if (s.Startle > 0f) s.Startle -= dt;
                if (s.Chew > 0f) s.Chew = Math.Max(0f, s.Chew - dt * 4.0f);

                UpdateSprings(s, dt);
                UpdateBlink(s, dt);
                UpdateGaze(s, dt);

                if (s.ActionTime <= 0f)
                {
                    if (s.Action == Act.Shake && shaker == s) EndShake();
                    NewAction(s);
                }

                float oldX = s.X, oldY = s.Y;

                switch (s.Action)
                {
                    case Act.Eat:
                        {
                            if (Params.Eat <= 0 || RemainingCells < 10)
                            {
                                StartAction(s, Act.Wander, false);
                                break;
                            }
                            float eatT = Params.Eat / 100f;
                            float cyc = s.ActionT % 1.5f;
                            if (cyc < 0.87f)
                            {
                                // crawl a little, nibbling a trail just under its leading edge
                                MoveToward(s, dt, 0.55f);
                                s.BiteTimer -= dt;
                                if (s.BiteTimer <= 0f)
                                {
                                    s.BiteTimer = 0.46f - 0.20f * eatT;
                                    float strength = (0.82f + 0.28f * (float)rnd.NextDouble()) * (0.65f + 0.70f * eatT);
                                    float rb = s.Size * (0.34f + 0.24f * eatT);
                                    float vlen = (float)Math.Sqrt(s.VX * s.VX + s.VY * s.VY);
                                    float ux = vlen > 0.01f ? s.VX / vlen : 0f;
                                    float uy = vlen > 0.01f ? s.VY / vlen : 0.5f;
                                    float bx = s.X + ux * s.Size * 0.72f + ((float)rnd.NextDouble() - 0.5f) * s.Size * 0.7f;
                                    float by = s.Y + s.Size * 0.78f + uy * s.Size * 0.35f + ((float)rnd.NextDouble() - 0.5f) * s.Size * 0.35f;
                                    if (TryBite(s, bx, by, rb, strength))
                                    {
                                        s.Chew = 0.6f;
                                        EmitCrumbs(bx, by, rb, 1 + rnd.Next(2), s.Size);
                                    }
                                    else if (RemainingCells < 20)
                                    {
                                        StartAction(s, Act.Wander, false);
                                        break;
                                    }
                                }
                            }
                            else
                            {
                                // stop and take proper mouthfuls around the lower front edge
                                s.BiteTimer -= dt;
                                if (s.BiteTimer <= 0f)
                                {
                                    s.BiteTimer = 0.42f - 0.20f * eatT;
                                    float strength = (0.84f + 0.30f * (float)rnd.NextDouble()) * (0.65f + 0.70f * eatT);
                                    float rb = s.Size * (0.52f + 0.36f * eatT);
                                    float bx = s.X + ((float)rnd.NextDouble() - 0.5f) * s.Size * 1.45f;
                                    float by = s.Y + s.Size * (0.78f + 0.46f * (float)rnd.NextDouble());
                                    if (TryBite(s, bx, by, rb, strength))
                                    {
                                        s.Chew = 1f;
                                        s.JiggleV -= 0.32f;
                                        EmitCrumbs(bx, by, rb, 2 + rnd.Next(2), s.Size);
                                    }
                                    else if (RemainingCells < 20)
                                    {
                                        StartAction(s, Act.Wander, false);
                                        break;
                                    }
                                }
                            }
                        }
                        break;

                    case Act.Hop:
                        {
                            float period = 0.72f + s.Size * 0.008f;
                            s.State += dt * spd;
                            float u = (s.State % period) / period;
                            float hopH = 10f + s.Size * 0.95f;
                            s.HopVy = hopH * (float)Math.Cos(u * Math.PI) * (float)Math.PI * spd / period;
                            s.HopY = (float)Math.Sin(u * Math.PI) * hopH;
                            s.X += s.VX * dt;
                            s.Y += s.VY * dt;
                            float hdx = s.TX - s.X, hdy = s.TY - s.Y;
                            float hreach = Math.Max(20f, s.Size * 1.2f);
                            if (hdx * hdx + hdy * hdy < hreach * hreach)
                            {
                                PickTarget(s, true);
                                AimAtTarget(s, (24f + (float)rnd.NextDouble() * 20f) * spd * s.Pace);
                            }
                            if (s.PrevU > 0.72f && u < 0.28f)
                            {
                                s.HopY = 0f;
                                s.HopVy = 0f;
                                OnHopLand(s);
                            }
                            s.PrevU = u;
                        }
                        break;

                    case Act.Wander:
                        {
                            float wcyc = s.ActionT % 3.9f;
                            if (wcyc < 2.35f)
                            {
                                MoveToward(s, dt, 0.62f);
                            }
                            else
                            {
                                float decay = (float)Math.Exp(-dt * 2.4f);
                                s.VX *= decay;
                                s.VY *= decay;
                            }
                        }
                        break;

                    case Act.Shake:
                        s.WobX = (float)Math.Sin(s.Phase * 7.3f) * s.Size * 0.055f;
                        s.HopY = 0f;
                        s.HopVy = 0f;
                        break;

                    case Act.Carry:
                        {
                            s.X += s.VX * dt;
                            s.Y += s.VY * dt;
                            float m = FurReach(s.Size) + 40f;
                            if (s.X < -m - 20f || s.X > W + m + 20f || s.Y < -m - 20f || s.Y > H + m + 20f)
                            {
                                if (s.Carried != null) { s.Carried.Dispose(); s.Carried = null; }
                                if (carrying > 0) carrying--;
                                Sprites.RemoveAt(i);
                                continue;
                            }
                        }
                        break;
                }

                float mdx = s.X - oldX, mdy = s.Y - oldY;
                float moved = (float)Math.Sqrt(mdx * mdx + mdy * mdy);
                if (moved > 0f)
                {
                    s.Walk += moved / Math.Max(6f, s.Size * 0.65f);
                    if (s.HasFeet && s.HopY < 2f && s.Action != Act.Shake && s.Action != Act.Carry)
                    {
                        s.FootAccum += moved;
                        if (s.FootAccum > s.Size * 1.45f)
                        {
                            s.FootAccum = 0f;
                            TryFootprint(s);
                        }
                    }
                }
            }

            UpdateCrumbs(dt);
        }

        // ---- /shot staging ---------------------------------------------------

        public void PrepareShot()
        {
            AutoSpawn = false;
            Elapsed = 12f;
            int n = Sprites.Count;
            if (n <= 0) return;

            float sv = Params.SizeVariation / 100f;
            float lo = 21f - 12f * sv;
            float hi = 21f + 18f * sv;

            int cols = (int)Math.Ceiling(Math.Sqrt(n * (double)W / H));
            if (cols < 1) cols = 1;
            int rows = (int)Math.Ceiling(n / (double)cols);

            // shuffled cell order
            int[] cells = new int[n];
            for (int i = 0; i < n; i++) cells[i] = i;
            for (int i = n - 1; i > 0; i--) { int j = rnd.Next(i + 1); int t = cells[i]; cells[i] = cells[j]; cells[j] = t; }

            // size spread: a deliberate tiny + a deliberate giant, plus a spread between
            float[] sizeBy = new float[n];
            for (int i = 0; i < n; i++)
            {
                float u = (float)(((i * 11 + 5) % n) + 0.5) / n;
                if (i == 0) u = 1f;
                if (i == 1) u = 0f;
                sizeBy[i] = lo + (hi - lo) * u;
            }

            int[] bySize = new int[n];
            for (int i = 0; i < n; i++) bySize[i] = i;
            Array.Sort(bySize, delegate(int a, int b) { return sizeBy[b].CompareTo(sizeBy[a]); });

            List<int> avail = new List<int>();
            for (int i = 0; i < n; i++) avail.Add(cells[i]);
            float cw = W / (float)cols, ch = H / (float)rows;

            for (int k = 0; k < n; k++)
            {
                int si = bySize[k];
                Sprite s = Sprites[si];
                s.Size = sizeBy[si];
                s.Pace = SizePace(s.Size);
                float margin = FurReach(s.Size) * 1.03f + 6f;
                bool big = sizeBy[si] > lo + (hi - lo) * 0.72f;
                bool midBig = sizeBy[si] > lo + (hi - lo) * 0.58f;

                int chosen = -1;
                float fx = W * 0.5f, fy = H * 0.5f;
                for (int tries = 0; tries < avail.Count; tries++)
                {
                    int pi = rnd.Next(avail.Count);
                    int cell = avail[pi];
                    int col = cell % cols, row = cell / cols;
                    float x = (col + 0.5f) * cw + ((float)rnd.NextDouble() - 0.5f) * cw * 0.66f;
                    float y = (row + 0.5f) * ch + ((float)rnd.NextDouble() - 0.5f) * ch * 0.66f;
                    x = Math.Max(margin, Math.Min(W - margin, x));
                    y = Math.Max(margin, Math.Min(H - margin, y));
                    float reach = FurReach(s.Size);
                    bool overlapTitle = (x < 700f + reach * 0.55f && y < 232f + reach * 0.55f)
                                     || (x > W - 385f - reach * 0.45f && y < 150f + reach * 0.35f);
                    bool lastChance = tries == avail.Count - 1;
                    if (!lastChance && ((big && overlapTitle) || (midBig && overlapTitle))) continue;
                    chosen = pi;
                    fx = x;
                    fy = y;
                    break;
                }
                if (chosen < 0) chosen = 0;
                s.X = fx;
                s.Y = fy;
                if (chosen < avail.Count) avail.RemoveAt(chosen);
            }

            // actions: food + hops + a few carriers + one shaker + daze/wander
            float m = Params.Mischief / 100f;
            int nEat = Params.Eat > 0 ? Math.Max(1, (int)Math.Round(n * 0.28)) : 0;
            int nCarry = m > 0 ? Math.Min(3, Math.Max(1, (int)Math.Round(n * 0.12))) : 0;
            int nShake = m > 0 ? 1 : 0;
            int nHop = m > 0 ? Math.Max(1, (int)Math.Round(n * 0.20)) : 0;
            while (nEat + nCarry + nShake + nHop > n - 1)
            {
                if (nHop > 1) nHop--;
                else if (nEat > 1) nEat--;
                else if (nCarry > 1) nCarry--;
                else if (nShake > 0) nShake--;
                else break;
            }
            List<Act> acts = new List<Act>();
            for (int i = 0; i < nEat; i++) acts.Add(Act.Eat);
            for (int i = 0; i < nHop; i++) acts.Add(Act.Hop);
            for (int i = 0; i < nCarry; i++) acts.Add(Act.Carry);
            for (int i = 0; i < nShake; i++) acts.Add(Act.Shake);
            while (acts.Count < n) acts.Add(Act.Wander);
            for (int i = acts.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); Act t = acts[i]; acts[i] = acts[j]; acts[j] = t; }

            // moods: the five core moods dominate; startle/grump are rare staged moments
            Mood[] core = new Mood[] {
                Mood.Curious, Mood.Daze, Mood.Smug, Mood.Content, Mood.Sleepy,
                Mood.Curious, Mood.Daze, Mood.Content, Mood.Smug, Mood.Sleepy,
                Mood.Giddy, Mood.Curious, Mood.Daze, Mood.Content
            };
            List<Mood> moods = new List<Mood>();
            for (int i = 0; i < n; i++) moods.Add(core[i % core.Length]);
            if (n >= 10) moods[0] = Mood.Startled;
            if (n >= 14) moods[1] = Mood.Grumpy;
            for (int i = moods.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); Mood mt = moods[i]; moods[i] = moods[j]; moods[j] = mt; }

            for (int i = 0; i < n; i++)
            {
                Sprite s = Sprites[i];
                Act act = acts[i];
                if (act == Act.Carry)
                {
                    // Put carriers on a rule line, away from the edges: the oval piece they
                    // tear out visibly contains blueprint content, and they walk upward away
                    // from the hole so both the hole and the carried piece stay on stage.
                    float[] ruleYs = new float[] { 354f, 422f };
                    float ly = ruleYs[rnd.Next(ruleYs.Length)];
                    s.X = W * (0.32f + 0.36f * (float)rnd.NextDouble());
                    s.Y = ly - s.Size * 0.18f + ((float)rnd.NextDouble() - 0.5f) * 8f;
                }
                StartAction(s, act, true);
                if (s.Action == Act.Carry && s.Carried == null) act = Act.Wander;
                s.ActionTime = 16f + (float)rnd.NextDouble() * 4f;
                s.ActionT = 0.20f + (float)rnd.NextDouble() * 2.0f;
                if (s.Action == Act.Hop)
                {
                    float period = 0.72f + s.Size * 0.008f;
                    s.State = (float)rnd.NextDouble() * period;
                    s.PrevU = 0f;
                }
                if (s.Action == Act.Eat) s.BiteTimer = 0.10f + (float)rnd.NextDouble() * 0.30f;
                s.Mood = moods[i];
                s.Startle = 0f;
                s.Blinking = false;
                s.BlinkDouble = false;
                s.BlinkWait = 0.8f + (float)rnd.NextDouble() * 4.0f;
                s.GazeX = 0f; s.GazeY = 0f;
                s.GazeTX = 0f; s.GazeTY = 0f;
                s.GazeTimer = 0f;
                s.Chew = 0f;
            }
            for (int i = 0; i < Sprites.Count; i++) Sprites[i].Startle = 0f;
        }

        public void SimulateShot(int steps)
        {
            for (int i = 0; i < steps; i++) Update(0.016f);
        }

        public void ShotFinale()
        {
            if (Sprites.Count < 8) return;

            // A small staged "event" at capture time: whoever is sitting nearest the
            // shaker is briefly startled (the only way Startle shows up outside fleeing).
            if (shaker != null)
            {
                float best1 = 1e12f;
                int i1 = -1;
                for (int i = 0; i < Sprites.Count; i++)
                {
                    Sprite o = Sprites[i];
                    if (o == shaker || o.Carried != null || o.Startle > 0f) continue;
                    float dx = o.X - shaker.X, dy = o.Y - shaker.Y;
                    float d = dx * dx + dy * dy;
                    if (d < best1) { best1 = d; i1 = i; }
                }
                if (i1 >= 0 && best1 < 260f * 260f) Sprites[i1].Startle = 0.48f;
            }

            // catch one sprite part-way through a blink so the preview feels alive
            for (int i = 0; i < Sprites.Count; i++)
            {
                Sprite s = Sprites[i];
                if (s.Carried != null || s.Action == Act.Shake || s.Startle > 0f || s.Blinking) continue;
                if (s.Mood == Mood.Curious || s.Mood == Mood.Content || s.Mood == Mood.Giddy)
                {
                    s.Blinking = true;
                    s.BlinkDur = 0.20f;
                    s.BlinkT = 0.060f;     // ~30% through: eyes nearly closed
                    break;
                }
            }

            int st = 0, eaters = 0, carriers = 0, hoppers = 0, shakers = 0;
            for (int i = 0; i < Sprites.Count; i++)
            {
                Sprite s = Sprites[i];
                if (s.Startle > 0f) st++;
                if (s.Carried != null) carriers++;
                if (s.Action == Act.Eat) eaters++;
                if (s.Action == Act.Hop) hoppers++;
                if (s.Action == Act.Shake) shakers++;
            }
            Program.Trace("finale: sprites=" + Sprites.Count + " startle=" + st + " eat=" + eaters +
                          " carry=" + carriers + " hop=" + hoppers + " shake=" + shakers);
        }

        // ---- drawing ---------------------------------------------------------

        public void Draw(Graphics g)
        {
            if (Backdrop != null) g.DrawImage(Backdrop, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;

            List<Sprite> order = new List<Sprite>(Sprites);
            order.Sort(delegate(Sprite a, Sprite b)
            {
                return (a.Y + a.HopY).CompareTo(b.Y + b.HopY);
            });
            for (int i = 0; i < order.Count; i++) DrawSprite(g, order[i]);
            DrawCrumbs(g);
        }

        public void DrawSpritePublic(Graphics g, Sprite s) { DrawSprite(g, s); }

        private void DrawCrumbs(Graphics g)
        {
            for (int i = 0; i < Crumbs.Count; i++)
            {
                Crumb c = Crumbs[i];
                float life = c.Life / c.MaxLife;
                if (life > 1f) life = 1f;
                if (life < 0f) life = 0f;
                int alpha = (int)((c.Dust ? 105f : 235f) * life);
                if (alpha < 4) continue;
                float sz = c.Size * (0.65f + 0.35f * life);
                Color col;
                if (c.Dust) col = Color.FromArgb(alpha, 100, 96, 90);
                else if (c.Warm) col = Color.FromArgb(alpha, 58, 42, 33);
                else col = Color.FromArgb(alpha, 18, 17, 18);
                using (SolidBrush b = new SolidBrush(col))
                    g.FillEllipse(b, c.X - sz, c.Y - sz, sz * 2f, sz * 2f);
            }
        }

        private void DrawShadow(Graphics g, Sprite s, float px)
        {
            float r = s.Size;
            float reach = FurReach(r);
            float rx = reach * 0.82f;
            float ry = rx * 0.27f;
            float hf = s.HopY / (r * 1.5f + 16f);
            if (hf < 0f) hf = 0f; else if (hf > 1f) hf = 1f;
            rx *= (1f - 0.34f * hf);
            ry *= (1f - 0.30f * hf);
            // sits below the fur so a soft elliptical shadow peeks out under the ball
            float sy = s.Y + reach + r * 0.06f;
            int level = (int)Math.Round((1f - 0.62f * hf) * 3f);
            if (level < 0) level = 0; else if (level > 3) level = 3;
            g.DrawImage(Fur.Shadow[level], new RectangleF(px - rx, sy - ry, rx * 2f, ry * 2f));
        }

        private void DrawSoftShadow(Graphics g, float cx, float cy, float rx, float ry, int level)
        {
            g.DrawImage(Fur.Shadow[level], new RectangleF(cx - rx, cy - ry, rx * 2f, ry * 2f));
        }

        private static void DrawTipLayer(Graphics g, Bitmap bmp, float dest, float lagX, float lagY, float rotDeg, float scale)
        {
            if (bmp == null) return;
            GraphicsState st = g.Save();
            g.TranslateTransform(lagX, lagY);
            g.RotateTransform(rotDeg);
            g.ScaleTransform(scale, scale);
            g.DrawImage(bmp, new RectangleF(-dest / 2f, -dest / 2f, dest, dest));
            g.Restore(st);
        }

        private void DrawSprite(Graphics g, Sprite s)
        {
            float r = s.Size;
            float furReach = FurReach(r);
            float dest = r * FurLibrary.DestPerR;
            float bob = (float)Math.Sin(s.Phase * 0.9f) * r * 0.022f;
            float px = s.X + s.WobX;
            float cy = s.Y + s.HopY + bob;

            DrawShadow(g, s, px);

            float pieceW = 0f, pieceH = 0f, pcx = 0f, pcy = 0f;
            if (s.Carried != null)
            {
                pieceW = s.Carried.Width;
                pieceH = s.Carried.Height;
                float wob = (float)Math.Sin(s.Phase * 0.8f + s.Seed * 5f) * r * 0.06f;
                pcx = px + wob;
                pcy = cy - furReach - r * 0.34f - pieceH * 0.5f - s.HopY * 0.25f;
                DrawSoftShadow(g, pcx, pcy + pieceH * 0.5f + 5f, pieceW * 0.56f, pieceH * 0.26f, 2);
                GraphicsState pst = g.Save();
                g.TranslateTransform(pcx, pcy);
                g.RotateTransform((float)Math.Sin(s.Phase * 0.9f + s.Seed * 4f) * 4.2f);
                g.DrawImage(s.Carried, new RectangleF(-pieceW / 2f, -pieceH / 2f, pieceW, pieceH));
                g.Restore(pst);
            }

            float jig = s.Jiggle + s.HopVy * 0.00035f;
            if (jig > 0.14f) jig = 0.14f; else if (jig < -0.16f) jig = -0.16f;
            float sy = 1f + jig;
            float sx = 1f - jig * 0.62f;
            float lean = s.LagX * 0.008f;

            GraphicsState st = g.Save();
            g.TranslateTransform(px, cy);
            g.RotateTransform(lean * 57.29578f);
            g.ScaleTransform(sx, sy);

            if (s.HasFeet) DrawFeet(g, s, r, furReach);

            int v = s.Variant % Fur.VariantCount;
            g.DrawImage(Fur.Body[v], new RectangleF(-dest / 2f, -dest / 2f, dest, dest));

            // Fur tips lag a little behind the body; landing makes them puff out (Poof)
            // and then spring back.
            float sway = (float)Math.Sin(s.Phase * 0.8f) * 0.028f;
            float rotA = (sway + s.LagX * 0.010f) * 57.29578f;
            float rotB = (sway * 1.35f + s.LagX * 0.014f) * 57.29578f;
            float scA = 1f + 0.075f * s.Poof;
            float scB = 1f + 0.115f * s.Poof;
            DrawTipLayer(g, Fur.TipsA[v], dest, s.LagX * 0.72f, s.LagY * 0.72f, rotA, scA);
            DrawTipLayer(g, Fur.TipsB[v], dest, s.LagX, s.LagY, rotB, scB);

            DrawFace(g, s, r, Fz);
            if (s.HasArms && s.Carried == null) DrawArms(g, s, r);

            g.Restore(st);

            if (s.Carried != null) DrawCarryArms(g, s, px, cy, furReach, pcx, pcy, pieceW, pieceH);
        }

        // ---- limbs -----------------------------------------------------------

        private void DrawFeet(Graphics g, Sprite s, float r, float furReach)
        {
            float baseY = furReach * 0.93f + r * 0.085f;
            float step = 0f;
            bool walking = (s.Action == Act.Wander || s.Action == Act.Eat || s.Action == Act.Hop) && s.HopY < 2f;
            if (walking) step = (float)Math.Sin(s.Walk) * r * 0.10f;
            if (s.HopY > 2f) baseY -= r * 0.05f;
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = side * r * 0.34f;
                float fy = baseY + (side > 0 ? step : -step) * 0.9f;
                float fw = r * 0.32f, fh = r * 0.19f;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(250, 34, 32, 36)))
                    g.FillEllipse(b, fx - fw / 2f, fy - fh / 2f, fw, fh);
                using (SolidBrush hi = new SolidBrush(Color.FromArgb(82, 106, 112, 126)))
                    g.FillEllipse(hi, fx - fw * 0.32f, fy - fh * 0.36f, fw * 0.44f, fh * 0.34f);
            }
        }

        private void DrawArms(Graphics g, Sprite s, float r)
        {
            float w = Math.Max(1.3f, r * 0.075f);
            using (Pen pen = new Pen(Color.FromArgb(250, 40, 37, 42), w))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    float shX = side * r * 0.72f, shY = r * 0.10f;
                    float hx, hy;
                    if (s.Action == Act.Eat && s.Chew > 0.05f)
                    {
                        hx = side * r * 0.34f;
                        hy = r * 0.35f;
                    }
                    else if (s.Action == Act.Hop)
                    {
                        hx = side * r * 1.02f;
                        hy = -r * (0.28f + 0.18f * (float)Math.Sin(s.Phase));
                    }
                    else
                    {
                        hx = side * r * 1.02f;
                        hy = r * (0.30f + 0.08f * (float)Math.Sin(s.Phase * 1.4f));
                    }
                    float mx = (shX + hx) * 0.5f + side * r * 0.10f;
                    float my = (shY + hy) * 0.5f - r * 0.08f;
                    g.DrawCurve(pen, new PointF[] { new PointF(shX, shY), new PointF(mx, my), new PointF(hx, hy) }, 0.5f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(250, 42, 39, 44)))
                        g.FillEllipse(b, hx - r * 0.10f, hy - r * 0.10f, r * 0.20f, r * 0.20f);
                    using (SolidBrush hi = new SolidBrush(Color.FromArgb(88, 110, 116, 130)))
                        g.FillEllipse(hi, hx - r * 0.055f, hy - r * 0.07f, r * 0.075f, r * 0.06f);
                }
            }
        }

        private void DrawCarryArms(Graphics g, Sprite s, float px, float cy, float furReach, float pcx, float pcy, float pw, float ph)
        {
            float w = Math.Max(1.25f, s.Size * 0.058f);
            using (Pen pen = new Pen(Color.FromArgb(250, 44, 41, 46), w))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    PointF a = new PointF(px + side * s.Size * 0.52f, cy - furReach * 0.50f);
                    PointF b = new PointF(pcx + side * pw * 0.26f, pcy + ph * 0.40f);
                    PointF m = new PointF((a.X + b.X) * 0.5f + side * s.Size * 0.13f, (a.Y + b.Y) * 0.5f + s.Size * 0.04f);
                    g.DrawCurve(pen, new PointF[] { a, m, b }, 0.5f);
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(250, 46, 43, 48)))
                        g.FillEllipse(br, b.X - s.Size * 0.085f, b.Y - s.Size * 0.085f, s.Size * 0.17f, s.Size * 0.17f);
                }
            }
        }

        // ---- face ------------------------------------------------------------

        private void DrawFace(Graphics g, Sprite s, float r, float fuzzFrac)
        {
            float cute = Params.Cute / 100f;
            Mood mood = (s.Startle > 0f || Scattering) ? Mood.Startled : s.Mood;

            // low-saturation blush, small and scaled by cute
            if (cute > 0.03f && (mood == Mood.Content || mood == Mood.Giddy || mood == Mood.Smug || mood == Mood.Curious))
            {
                int ba = (int)(58f * cute);
                float bw = r * (0.25f + 0.08f * cute), bh = r * (0.10f + 0.04f * cute);
                float by = r * 0.29f;
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(ba, 200, 146, 138)))
                {
                    g.FillEllipse(bb, -r * 0.72f - bw * 0.5f, by - bh * 0.5f, bw, bh);
                    g.FillEllipse(bb, r * 0.72f - bw * 0.5f, by - bh * 0.5f, bw, bh);
                }
            }

            float eyeScale = 0.74f + 0.36f * cute;
            float er = r * 0.305f * eyeScale;
            float ex = r * 0.365f;
            float ey = -r * 0.10f;

            float lid = 0f;
            float openMul = 1f;
            switch (mood)
            {
                case Mood.Smug: lid = 0.30f; openMul = 0.92f; break;
                case Mood.Sleepy: lid = 0.46f; openMul = 0.96f; break;
                case Mood.Grumpy: lid = 0.22f; openMul = 1f; break;
                case Mood.Startled: lid = 0f; openMul = 1.10f; break;
                case Mood.Content: openMul = 0.95f; break;
                case Mood.Giddy: openMul = 1.02f; break;
                case Mood.Daze: openMul = 0.88f; break;
                default: openMul = 1.02f; break;
            }

            float blink = 0f;
            if (s.Blinking && s.BlinkDur > 0.0001f)
            {
                float p = s.BlinkT / s.BlinkDur;
                if (p < 0f) p = 0f; else if (p > 1f) p = 1f;
                blink = (float)Math.Sin(p * Math.PI);
                blink = (float)Math.Pow(blink, 0.85f);
            }

            bool closedHappy = (mood == Mood.Giddy && s.Seed < 0.62f) || (mood == Mood.Content && s.Seed < 0.42f);
            if (closedHappy && blink < 0.16f)
            {
                using (Pen happyPen = new Pen(Color.FromArgb(240, 236, 230, 218), Math.Max(1.7f, r * 0.085f)))
                {
                    happyPen.StartCap = LineCap.Round;
                    happyPen.EndCap = LineCap.Round;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float cx = side * ex;
                        g.DrawArc(happyPen, cx - er * 0.95f, ey - er * 0.58f, er * 1.90f, er * 1.60f, 200f, 140f);
                    }
                }
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                    DrawEye(g, s, r, side, ex, ey, er, lid, openMul, blink, cute, mood);
            }

            DrawMouth(g, s, r, mood, cute);
            if (mood == Mood.Grumpy) DrawBrows(g, s, r, mood, ex, ey, er);

            if (mood == Mood.Startled)
            {
                // small cool sweat drop
                float dx0 = r * 0.80f, dy0 = -r * 0.32f;
                using (GraphicsPath dp = new GraphicsPath())
                {
                    dp.AddBezier(dx0, dy0 - r * 0.18f, dx0 + r * 0.12f, dy0 - r * 0.02f, dx0 + r * 0.12f, dy0 + r * 0.12f, dx0, dy0 + r * 0.14f);
                    dp.AddBezier(dx0, dy0 + r * 0.14f, dx0 - r * 0.12f, dy0 + r * 0.12f, dx0 - r * 0.12f, dy0 - r * 0.02f, dx0, dy0 - r * 0.18f);
                    using (SolidBrush db = new SolidBrush(Color.FromArgb(214, 164, 206, 236)))
                        g.FillPath(db, dp);
                    using (SolidBrush dh = new SolidBrush(Color.FromArgb(215, 245, 250, 255)))
                        g.FillEllipse(dh, dx0 - r * 0.045f, dy0 + r * 0.01f, r * 0.065f, r * 0.075f);
                }
            }
            else if (cute > 0.55f && (mood == Mood.Giddy || (mood == Mood.Content && s.Seed > 0.8f)))
            {
                DrawSparkle(g, -r * 0.72f, -r * 0.58f, r * 0.10f, (int)(150 * cute), 30f);
            }
        }

        private void DrawEye(Graphics g, Sprite s, float r, int side, float ex, float ey, float er, float lid, float openMul, float blink, float cute, Mood mood)
        {
            float eyeCx = side * ex;
            float fullH = 2f * er * openMul;
            float topFrac = lid > 0f ? lid : 0f;
            float visibleH = fullH * (1f - topFrac) * (1f - 0.94f * blink);

            if (visibleH < er * 0.20f)
            {
                using (Pen lidPen = new Pen(Color.FromArgb(225, 222, 216, 204), Math.Max(1.4f, r * 0.07f)))
                {
                    lidPen.StartCap = LineCap.Round;
                    lidPen.EndCap = LineCap.Round;
                    float yy = ey + er * 0.30f;
                    g.DrawArc(lidPen, eyeCx - er * 0.86f, yy - er * 0.42f, er * 1.72f, er * 0.78f, 20f, 140f);
                }
                return;
            }

            float bottom = ey + fullH * 0.5f;
            float eyeTop = bottom - visibleH;
            RectangleF rect = new RectangleF(eyeCx - er, eyeTop, er * 2f, visibleH);

            using (GraphicsPath eyePath = new GraphicsPath())
            {
                eyePath.AddEllipse(rect);
                using (LinearGradientBrush wb = new LinearGradientBrush(
                    new PointF(0f, eyeTop), new PointF(0f, bottom),
                    Color.FromArgb(248, 247, 239, 225), Color.FromArgb(238, 222, 220, 212)))
                    g.FillPath(wb, eyePath);

                GraphicsState st = g.Save();
                g.SetClip(eyePath, CombineMode.Intersect);

                float gx = s.GazeX, gy = s.GazeY;
                if (mood == Mood.Startled) { gx *= 0.40f; gy *= 0.40f; }
                float pr = mood == Mood.Startled ? er * 0.34f : er * (0.49f + 0.09f * cute);
                float offset = er * 0.26f;
                float pcx = eyeCx + gx * offset;
                float pcy = ey + lid * er * 0.62f + gy * offset * 0.9f + er * 0.02f;

                float minY = eyeTop + pr * 0.92f, maxY = bottom - pr * 0.92f;
                if (maxY < minY) { float my0 = (minY + maxY) * 0.5f; minY = maxY = my0; }
                if (pcy < minY) pcy = minY; else if (pcy > maxY) pcy = maxY;
                float minX = eyeCx - er + pr * 0.92f, maxX = eyeCx + er - pr * 0.92f;
                if (maxX < minX) { float mx0 = (minX + maxX) * 0.5f; minX = maxX = mx0; }
                if (pcx < minX) pcx = minX; else if (pcx > maxX) pcx = maxX;

                using (SolidBrush pupil = new SolidBrush(Color.FromArgb(255, 11, 10, 13)))
                    g.FillEllipse(pupil, pcx - pr, pcy - pr, pr * 2f, pr * 2f);
                // restrained warm brown ring low in the pupil
                using (SolidBrush ring = new SolidBrush(Color.FromArgb(72, 96, 64, 46)))
                    g.FillEllipse(ring, pcx - pr * 0.74f, pcy + pr * 0.02f, pr * 1.48f, pr * 1.34f);
                using (SolidBrush pupil2 = new SolidBrush(Color.FromArgb(255, 10, 9, 12)))
                    g.FillEllipse(pupil2, pcx - pr * 0.64f, pcy - pr * 0.68f, pr * 1.28f, pr * 1.28f);

                // small highlights — the main "cute" cue; they grow with cute but stay modest
                float hlR = pr * (0.21f + 0.17f * cute);
                int hlA = (int)(130 + 110 * cute);
                using (SolidBrush hl = new SolidBrush(Color.FromArgb(hlA, 252, 250, 244)))
                    g.FillEllipse(hl, pcx - pr * 0.48f - hlR, pcy - pr * 0.50f - hlR, hlR * 2f, hlR * 2f);
                if (cute > 0.22f)
                {
                    float h2 = pr * (0.07f + 0.07f * cute);
                    using (SolidBrush hl2 = new SolidBrush(Color.FromArgb((int)(150 * cute + 40), 248, 246, 238)))
                        g.FillEllipse(hl2, pcx + pr * 0.24f, pcy + pr * 0.28f, h2 * 2f, h2 * 2f);
                }
                g.Restore(st);

                // soft dark outline
                using (Pen ol = new Pen(Color.FromArgb(235, 13, 12, 15), Math.Max(0.9f, Math.Min(2.0f, 0.9f + r * 0.014f))))
                {
                    ol.LineJoin = LineJoin.Round;
                    g.DrawEllipse(ol, rect);
                }

                // a soft eyelid line for the half-lidded moods
                if (lid > 0.02f)
                {
                    using (Pen lash = new Pen(Color.FromArgb(200, 214, 202, 188), Math.Max(1.1f, r * 0.048f)))
                    {
                        lash.StartCap = LineCap.Round;
                        lash.EndCap = LineCap.Round;
                        g.DrawArc(lash, eyeCx - er * 0.90f, eyeTop - er * 0.10f, er * 1.80f, er * 0.64f, 202f, 136f);
                    }
                }
            }
        }

        // Only the rare "grumpy" face gets brows; on everyone else the eyes, lids and
        // tiny mouth carry the expression (no permanent worried-looking eyebrows).
        private void DrawBrows(Graphics g, Sprite s, float r, Mood mood, float ex, float ey, float er)
        {
            float by = ey - er * 1.42f;
            Color col = Color.FromArgb(128, 168, 176, 190);
            float w = Math.Max(1.1f, r * 0.052f);
            using (Pen pen = new Pen(col, w))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    float cx = side * ex;
                    g.DrawLine(pen, cx - side * er * 0.68f, by + er * 0.30f, cx + side * er * 0.70f, by - er * 0.06f);
                }
            }
        }

        private void DrawMouth(Graphics g, Sprite s, float r, Mood mood, float cute)
        {
            float mY = r * 0.44f;
            Color lip = Color.FromArgb(214, 214, 198, 188);
            float lw = Math.Max(1.3f, r * 0.060f);

            bool chewing = s.Action == Act.Eat && s.Chew > 0.06f;
            if (chewing)
            {
                float ch = 0.35f + 0.65f * s.Chew;
                float mw = r * (0.23f + 0.04f * cute);
                float mh = r * (0.10f + 0.12f * ch);
                using (SolidBrush inner = new SolidBrush(Color.FromArgb(238, 60, 42, 44)))
                    g.FillEllipse(inner, -mw / 2f, mY - mh * 0.35f, mw, mh);
                using (SolidBrush tongue = new SolidBrush(Color.FromArgb(220, 156, 110, 106)))
                    g.FillEllipse(tongue, -mw * 0.28f, mY + mh * 0.14f, mw * 0.56f, mh * 0.42f);
                using (Pen ol = new Pen(Color.FromArgb(210, 206, 190, 180), Math.Max(1.2f, r * 0.048f)))
                    g.DrawEllipse(ol, -mw / 2f, mY - mh * 0.35f, mw, mh);
                return;
            }

            using (Pen pen = new Pen(lip, lw))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                switch (mood)
                {
                    case Mood.Curious:
                        using (SolidBrush db = new SolidBrush(Color.FromArgb(225, 216, 198, 186)))
                            g.FillEllipse(db, r * 0.03f, mY - r * 0.045f, r * 0.125f, r * 0.15f);
                        break;
                    case Mood.Daze:
                        g.DrawCurve(pen, new PointF[] {
                            new PointF(-r * 0.19f, mY + r * 0.01f),
                            new PointF(-r * 0.06f, mY - r * 0.045f),
                            new PointF(r * 0.07f, mY + r * 0.05f),
                            new PointF(r * 0.19f, mY - r * 0.01f)
                        }, 0.55f);
                        break;
                    case Mood.Smug:
                        g.DrawBezier(pen, -r * 0.22f, mY + r * 0.02f, -r * 0.04f, mY + r * 0.11f, r * 0.15f, mY + r * 0.08f, r * 0.25f, mY - r * 0.06f);
                        using (SolidBrush dot = new SolidBrush(Color.FromArgb(190, 214, 198, 188)))
                            g.FillEllipse(dot, r * 0.223f, mY - r * 0.085f, r * 0.055f, r * 0.055f);
                        break;
                    case Mood.Content:
                        g.DrawArc(pen, -r * 0.22f, mY - r * 0.11f, r * 0.44f, r * 0.29f, 18f, 144f);
                        break;
                    case Mood.Sleepy:
                        g.DrawArc(pen, -r * 0.15f, mY - r * 0.05f, r * 0.30f, r * 0.10f, 200f, 140f);
                        break;
                    case Mood.Giddy:
                        {
                            float mw = r * 0.36f, mh = r * 0.28f;
                            using (SolidBrush inner = new SolidBrush(Color.FromArgb(240, 62, 44, 46)))
                                g.FillEllipse(inner, -mw / 2f, mY - mh * 0.34f, mw, mh);
                            using (SolidBrush tongue = new SolidBrush(Color.FromArgb(225, 162, 114, 108)))
                                g.FillEllipse(tongue, -mw * 0.28f, mY + mh * 0.12f, mw * 0.56f, mh * 0.44f);
                            using (Pen ol = new Pen(Color.FromArgb(220, 210, 192, 182), Math.Max(1.2f, r * 0.052f)))
                                g.DrawEllipse(ol, -mw / 2f, mY - mh * 0.34f, mw, mh);
                        }
                        break;
                    case Mood.Startled:
                        {
                            float mw = r * 0.21f, mh = r * 0.25f;
                            using (SolidBrush inner = new SolidBrush(Color.FromArgb(240, 58, 42, 44)))
                                g.FillEllipse(inner, -mw / 2f, mY - mh * 0.35f, mw, mh);
                            using (Pen ol = new Pen(Color.FromArgb(225, 208, 190, 180), Math.Max(1.2f, r * 0.052f)))
                                g.DrawEllipse(ol, -mw / 2f, mY - mh * 0.35f, mw, mh);
                            g.DrawArc(pen, -r * 0.25f, mY + r * 0.16f, r * 0.50f, r * 0.10f, 200f, 140f);
                        }
                        break;
                    case Mood.Grumpy:
                        g.DrawArc(pen, -r * 0.19f, mY + r * 0.01f, r * 0.38f, r * 0.18f, 198f, 144f);
                        break;
                    default:
                        g.DrawArc(pen, -r * 0.18f, mY - r * 0.07f, r * 0.36f, r * 0.20f, 20f, 140f);
                        break;
                }
            }
        }

        private static void DrawSparkle(Graphics g, float x, float y, float size, int alpha, float rot)
        {
            using (Pen p = new Pen(Color.FromArgb(alpha, 245, 244, 236), Math.Max(1.1f, size * 0.26f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                for (int k = 0; k < 2; k++)
                {
                    float a = rot * (float)Math.PI / 180f + k * (float)Math.PI / 2f;
                    float dx = (float)Math.Cos(a) * size, dy = (float)Math.Sin(a) * size;
                    g.DrawLine(p, x - dx, y - dy, x + dx, y + dy);
                }
            }
        }
    }

    // =========================================================================
    //  Full screen / preview form
    // =========================================================================
    class ScreensaverForm : Form
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr child);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private readonly Timer timer = new Timer();
        private readonly IntPtr previewParent;
        private readonly Rectangle vp;
        private readonly int captureX, captureY;
        private Scene scene;
        private Point startCursor;
        private bool ready;
        private DateTime lastTick;
        private readonly System.Diagnostics.Stopwatch monoClock = new System.Diagnostics.Stopwatch();
        private double lastMono;
        private DateTime lastParentCheck = DateTime.MinValue;

        public ScreensaverForm(IntPtr previewParent)
        {
            this.previewParent = previewParent;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(14, 16, 22);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;

            vp = SystemInformation.VirtualScreen;
            captureX = vp.Left;
            captureY = vp.Top;
            if (previewParent == IntPtr.Zero)
            {
                Bounds = vp;
                TopMost = true;
            }
            else
            {
                RECT r;
                if (GetWindowRect(previewParent, out r))
                {
                    int w = Math.Max(200, r.Right - r.Left);
                    int h = Math.Max(150, r.Bottom - r.Top);
                    Bounds = new Rectangle(r.Left, r.Top, w, h);
                    captureX = r.Left;
                    captureY = r.Top;
                }
                else
                {
                    Bounds = new Rectangle(0, 0, 320, 240);
                }
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (previewParent != IntPtr.Zero)
            {
                try { SetParent(Handle, previewParent); } catch { }
            }
            else
            {
                try { Cursor.Hide(); } catch { }
                try { Activate(); Focus(); } catch { }
            }

            int w = Math.Max(1, Width), h = Math.Max(1, Height);
            Bitmap bg;
            try
            {
                bg = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bg))
                {
                    g.CopyFromScreen(captureX, captureY, 0, 0, new Size(w, h));
                }
            }
            catch
            {
                // never leave the screen black if capture is unavailable
                bg = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bg))
                {
                    using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                        Color.FromArgb(48, 54, 66), Color.FromArgb(20, 22, 30), 58f))
                        g.FillRectangle(lg, 0, 0, w, h);
                }
            }

            CoalParams p;
            try { p = CoalParams.Load(null); } catch { p = new CoalParams(); }
            int seed = unchecked(Environment.TickCount * 31 + 977);
            try
            {
                scene = new Scene(bg, p, seed, false);
            }
            catch (Exception ex)
            {
                Program.LogError(ex);
                scene = new Scene(bg, new CoalParams(), seed, false);
            }

            startCursor = Cursor.Position;
            lastTick = DateTime.Now;
            monoClock.Restart();
            lastMono = 0;
            timer.Interval = 30;
            timer.Tick += Tick;
            timer.Start();

            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    startCursor = Cursor.Position;
                    ready = true;
                });
            }
            catch { ready = true; }
        }

        private void Tick(object sender, EventArgs e)
        {
            if (!ready || scene == null) return;
            DateTime now = DateTime.Now;
            double monoNow = monoClock.Elapsed.TotalSeconds;
            float dt = (float)(monoNow - lastMono);
            lastMono = monoNow;
            if (dt <= 0f) dt = 0.016f;
            if (dt > 0.05f) dt = 0.05f;

            if (previewParent != IntPtr.Zero)
            {
                // Preview: never reacts to mouse/keyboard and exits when its host closes.
                if ((now - lastParentCheck).TotalMilliseconds > 250.0)
                {
                    lastParentCheck = now;
                    bool gone = !IsWindow(previewParent);
                    if (!gone)
                    {
                        IntPtr p = GetParent(Handle);
                        if (p != previewParent && p != IntPtr.Zero) gone = true;
                    }
                    if (gone)
                    {
                        Close();
                        return;
                    }
                }
            }
            else if (!scene.Scattering)
            {
                Point p = Cursor.Position;
                float dx = p.X - startCursor.X, dy = p.Y - startCursor.Y;
                if (dx * dx + dy * dy > 36f) scene.BeginScatter();
            }

            if (scene.Scattering)
            {
                if ((DateTime.Now - scene.ScatterAt).TotalMilliseconds > 950.0)
                {
                    Close();
                    return;
                }
            }

            scene.Update(dt);
            Invalidate();
        }

        private bool IsPreview() { return previewParent != IntPtr.Zero; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (IsPreview() || !ready || scene == null || scene.Scattering) return;
            Point p = Cursor.Position;
            float dx = p.X - startCursor.X, dy = p.Y - startCursor.Y;
            if (dx * dx + dy * dy > 36f) scene.BeginScatter();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (IsPreview() || scene == null) return;
            scene.BeginScatter();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (IsPreview() || scene == null) return;
            scene.BeginScatter();
            e.Handled = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (scene != null)
            {
                scene.Draw(e.Graphics);
            }
            else
            {
                e.Graphics.Clear(Color.FromArgb(16, 18, 24));
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Program.Trace("OnFormClosed");
            timer.Stop();
            try { if (!IsPreview()) Cursor.Show(); } catch { }
            base.OnFormClosed(e);
            if (!IsPreview()) Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { timer.Dispose(); } catch { }
                try
                {
                    if (scene != null)
                    {
                        scene.Dispose();
                        if (scene.Backdrop != null) scene.Backdrop.Dispose();
                    }
                }
                catch { }
            }
            base.Dispose(disposing);
        }
    }
}
