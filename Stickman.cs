using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace StickmanSaver
{
    // =====================================================================
    //  Stickman 2.0 — 「搗蛋火柴人」 / The Prankster
    //  Japanese 2D cartoon ink character screensaver for Windows.
    //  C# 5 / .NET Framework 4 / built-in csc.exe only.
    // =====================================================================

    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            try { Cfg.Load(); } catch { }

            string raw = args.Length > 0 ? (args[0] == null ? "" : args[0].Trim()) : "/s";
            string lower = raw.ToLowerInvariant();

            if (lower.StartsWith("/c") || lower.StartsWith("-c"))
            {
                ShowConfig();
                return 0;
            }

            if (lower.StartsWith("/sheet") || lower.StartsWith("-sheet"))
            {
                string spath = args.Length > 1 ? args[1] : "stickman-expressions.png";
                try
                {
                    RenderSheet(spath);
                    return 0;
                }
                catch (Exception ex)
                {
                    LogError(ex);
                    try { Console.Error.WriteLine("stickman /sheet failed: " + ex.Message); } catch { }
                    Environment.ExitCode = 1;
                    return 1;
                }
            }

            if (lower.StartsWith("/shot") || lower.StartsWith("-shot"))
            {
                string path = args.Length > 1 ? args[1] : "stickman-preview.png";
                bool panic = args.Length > 2 && string.Equals(args[2], "panic", StringComparison.OrdinalIgnoreCase);
                float seconds = 15.2f;
                int seed = 20261223;
                int shotW = 1440, shotH = 860;
                if (!panic)
                {
                    if (args.Length > 2)
                    {
                        float.TryParse(args[2], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out seconds);
                    }
                    if (args.Length > 3) int.TryParse(args[3], out seed);
                    if (args.Length > 4) int.TryParse(args[4], out shotW);
                    if (args.Length > 5) int.TryParse(args[5], out shotH);
                    if (shotW < 480) shotW = 480; if (shotW > 3840) shotW = 3840;
                    if (shotH < 320) shotH = 320; if (shotH > 2160) shotH = 2160;
                }
                else
                {
                    seconds = 8f;
                }
                try
                {
                    RenderShot(path, seconds, seed, panic, shotW, shotH);
                }
                catch (Exception ex)
                {
                    LogError(ex);
                    try { Console.Error.WriteLine("stickman /shot failed: " + ex.Message); } catch { }
                    Environment.ExitCode = 1;
                    return 1;
                }
                return 0;
            }

            if (lower.StartsWith("/p") || lower.StartsWith("-p"))
            {
                long hwnd = 0;
                string hs = null;
                if (raw.Length > 2 && raw[2] == ':') hs = raw.Substring(3);
                else if (args.Length > 1) hs = args[1];
                if (hs != null) long.TryParse(hs.Trim(), out hwnd);

                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s2, System.Threading.ThreadExceptionEventArgs e2)
                {
                    LogError(e2.Exception);
                };
                try
                {
                    IntPtr parent = hwnd == 0 ? IntPtr.Zero : new IntPtr(hwnd);
                    Application.Run(new ScreensaverForm(parent, null));
                }
                catch (Exception ex)
                {
                    LogError(ex);
                }
                return 0;
            }

            RunScreensaver();
            return 0;
        }

        private static void ShowConfig()
        {
            MessageBox.Show(
                "搗蛋火柴人 · STICKMAN 2.0\n\n" +
                "日系 2D 卡通墨水火柴人 —— 唔係骨架，係一班有表情、有計謀、會扮無辜嘅搗蛋鬼：\n\n" +
                "• 偷襲：發現目標 → 左右張望 → 踮腳偷埋去 → 奸笑 → 推一下 → 雞咁腳走 → 探頭 → 扮無辜吹口哨\n" +
                "• 偷看：喺畫面邊緣偷望 → 縮返入去 → 等陣 → 再望 → 被發現 → 彈出嚟扮無事\n" +
                "• 滑倒／撞邊：行行下跣低 → 驚慌四圍望 → 冇人見到就若無其事；有人見到就心虛吹口哨\n" +
                "• 無聊：發呆 → 坐下 → 打呵欠 → 突然諗到鬼主意 → 奸笑 → 開始偷襲\n" +
                "• 仲會自己玩手指、伸懶腰、望天、偷笑、踱步……\n\n" +
                "表情系統：正常放鬆、偷偷觀察、狡猾奸笑、假裝無辜、心虛、\n" +
                "驚訝、得意、驚慌、不屑、睡眼惺忪（仲有大笑、無聊、頭暈、忟憎、打呵欠）。\n\n" +
                "設定（控制台）：數量、動作速度、色彩飽和、線條粗幼、\n" +
                "卡通彈性、惡作劇傾向、笑料意外、群體互動、畫面破壞上限。\n\n" +
                "想停？移動滑鼠、撳一下或按任何鍵 → 全部角色驚慌逃跑，約 1 秒後返回桌面。\n\n" +
                "設定方法：Windows 設定 → 個人化 → 鎖定畫面 → 螢幕保護裝置，揀「搗蛋火柴人」。",
                "搗蛋火柴人 · 火柴人 2.0", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static void RunScreensaver()
        {
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                LogError(e.Exception);
            };

            Bitmap captured = null;
            try
            {
                Rectangle vp;
                captured = CaptureScreen(out vp);
            }
            catch (Exception ex)
            {
                LogError(ex);
            }

            try
            {
                Application.Run(new ScreensaverForm(IntPtr.Zero, captured));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private static Bitmap CaptureScreen(out Rectangle vp)
        {
            vp = SystemInformation.VirtualScreen;
            int w = Math.Max(1, vp.Width);
            int h = Math.Max(1, vp.Height);
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(vp.Left, vp.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                }
                return bmp;
            }
            catch
            {
                try { bmp.Dispose(); } catch { }
                return null;
            }
        }

        private static void RenderShot(string path, float seconds, int seed, bool panic, int w, int h)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("empty /shot output path");
            Bitmap backdrop = DesktopArt.Render(w, h);
            try
            {
                Scene scene = Scene.CreateShot(backdrop, panic ? 8f : seconds, seed);
                try
                {
                    if (panic)
                    {
                        scene.BeginPanic();
                        for (int i = 0; i < 9; i++) scene.Update(1f / 30f);
                    }
                    using (Bitmap frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(frame))
                        {
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            scene.Draw(g);
                        }
                        frame.Save(path, ImageFormat.Png);
                    }
                }
                finally
                {
                    scene.Dispose();
                }
            }
            finally
            {
                backdrop.Dispose();
            }
            if (!File.Exists(path) || new FileInfo(path).Length < 1024)
                throw new IOException("preview PNG was not written: " + path);
        }

        private static void RenderSheet(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("empty /sheet output path");
            using (Bitmap bmp = SheetArt.Render(1440, 900, 0.35f))
            {
                bmp.Save(path, ImageFormat.Png);
            }
            if (!File.Exists(path) || new FileInfo(path).Length < 1024)
                throw new IOException("expression sheet PNG was not written: " + path);
        }

        internal static void Trace(string msg)
        {
            if (Environment.GetEnvironmentVariable("STICKMAN_TRACE") == null) return;
            try
            {
                string dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                File.AppendAllText(Path.Combine(dir, "stickman-trace.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        internal static void LogError(Exception ex)
        {
            try
            {
                string dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                File.AppendAllText(Path.Combine(dir, "stickman-error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n");
            }
            catch { }
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), "stickman-error.log");
                File.AppendAllText(tmp, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n");
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------------
    //  Settings (stable id "stickman"; old keys/ids kept for compatibility)
    //    count       角色數量 4–24
    //    speed       動作速度 0.4–1.6
    //    saturation  色彩飽和 0–100 (accent colour strength; 0 = monochrome)
    //    lineWidth   線條粗幼 2–10
    //    gait        卡通彈性 / acting exaggeration 0–100
    //    doodle      惡作劇傾向 0–100
    //    splat       笑料意外頻率 0–100
    //    coop        群體互動 0–100
    //    damageCap   畫面墨跡破壞上限 0–15 % (hard cap)
    // ---------------------------------------------------------------------
    static class Cfg
    {
        public static int Count = 14;
        public static float Speed = 1.0f;
        public static int Saturation = 70;
        public static float LineWidth = 6.0f;
        public static int Gait = 80;
        public static int Doodle = 55;
        public static int Splat = 40;
        public static int Coop = 35;
        public static int DamageCap = 12;

        public static float LineScale = 1.0f;
        public static float GaitN = 0.8f;

        public static void Load()
        {
            Dictionary<string, string> v = SaverSuite.SuiteSettings.GetThemeValues("stickman");
            Count = SaverSuite.SuiteSettings.GetInt(v, "count", 14, 4, 24);
            Speed = (float)SaverSuite.SuiteSettings.GetDouble(v, "speed", 1.0, 0.4, 1.6);
            Saturation = SaverSuite.SuiteSettings.GetInt(v, "saturation", 70, 0, 100);
            LineWidth = (float)SaverSuite.SuiteSettings.GetDouble(v, "lineWidth", 6.0, 2.0, 10.0);
            Gait = SaverSuite.SuiteSettings.GetInt(v, "gait", 80, 0, 100);
            Doodle = SaverSuite.SuiteSettings.GetInt(v, "doodle", 55, 0, 100);
            Splat = SaverSuite.SuiteSettings.GetInt(v, "splat", 40, 0, 100);
            Coop = SaverSuite.SuiteSettings.GetInt(v, "coop", 35, 0, 100);
            DamageCap = SaverSuite.SuiteSettings.GetInt(v, "damageCap", 12, 0, 15);
            if (DamageCap > 15) DamageCap = 15;
            if (DamageCap < 0) DamageCap = 0;
            if (Speed < 0.4f) Speed = 0.4f; if (Speed > 1.6f) Speed = 1.6f;
            if (LineWidth < 2f) LineWidth = 2f; if (LineWidth > 10f) LineWidth = 10f;
            LineScale = LineWidth / 6f;
            GaitN = Gait / 100f;
            Pal.Apply(Saturation);
        }
    }

    // ---------------------------------------------------------------------
    //  Scene: actors + story director + effects + ink doodles, composed on
    //  top of the captured desktop (or the synthetic desktop for /shot, /p).
    // ---------------------------------------------------------------------
    class Scene : IDisposable
    {
        public int W, H;
        public bool Preview;
        public readonly List<Actor> Actors = new List<Actor>();
        public readonly List<Story> Stories = new List<Story>();
        public readonly List<FxParticle> Particles = new List<FxParticle>();
        public readonly List<InkMark> Marks = new List<InkMark>();
        public readonly List<Tear> Tears = new List<Tear>();
        public int BandCount = 2;

        public float Time;
        public bool Panicking;
        public float PanicTime;
        public float WalkSpeedMul = 1f;
        public int ForceNextKind = -1;
        public bool TraceOn { get { return traceOn; } }

        private Bitmap backdrop;
        private uint rngState;
        private float nextStoryAt;
        private int maxStories;
        private float markArea;
        private float markBudget;
        private const float MarkLifeMin = 58f;
        private const float MarkLifeVar = 34f;
        private const int MaxMarks = 26;
        private bool traceOn;

        public Scene(Bitmap backdrop, bool preview, int seed, int count)
        {
            this.backdrop = backdrop;
            W = Math.Max(64, backdrop.Width);
            H = Math.Max(64, backdrop.Height);
            Preview = preview;
            traceOn = Environment.GetEnvironmentVariable("STICKMAN_TRACE") != null;

            rngState = (uint)(seed * 2654435761u + 0x9E3779B9u);
            if (rngState == 0u) rngState = 0xC0FFEE11u;
            for (int i = 0; i < 10; i++) NextU();

            int n = Math.Max(2, count);
            if (preview) n = Math.Min(n, 4);
            float countScale = (float)Math.Pow(8.0 / Math.Max(1, n), 0.32);
            if (preview) countScale *= 1.36f;
            float baseH = Math.Min(W, H) * 0.235f * countScale;
            if (n <= 5 && !preview) baseH *= 0.86f;
            if (baseH < 70f) baseH = 70f;
            float margin = W * 0.08f;

            // ---------------------------------------------------------------
            //  Free-form homes on 2–4 depth bands across the WHOLE desktop
            //  (not two neat rows): the cast crawls out of torn wallpaper,
            //  strolls in from side edges, drops in from the top and sneaks
            //  in; afterwards they stay scattered top/middle/sides/corners.
            // ---------------------------------------------------------------
            int bands = n <= 5 ? 2 : (n <= 9 ? 3 : 4);
            BandCount = bands;
            float[] bandYs = new float[4];
            float[] bandScales = new float[4];
            for (int b = 0; b < bands; b++)
            {
                float f = bands <= 1 ? 0f : (float)b / (bands - 1);
                if (bands == 4) bandYs[b] = H * (0.455f + 0.415f * f);
                else if (bands == 3) bandYs[b] = H * (0.56f + 0.31f * f);
                else bandYs[b] = H * (0.675f + 0.19f * f);
                bandScales[b] = 0.86f + 0.14f * f;
            }
            int[] bandCount = new int[4];
            int baseCnt = n / bands, extraCnt = n % bands;
            for (int b = 0; b < bands; b++) bandCount[b] = baseCnt + (b >= bands - extraCnt ? 1 : 0);
            int[] bandSlot = new int[4];

            for (int i = 0; i < n; i++)
            {
                int band = 0;
                for (int k = 0; k < bands; k++)
                {
                    int cand = (i + k) % bands;
                    if (bandSlot[cand] < bandCount[cand]) { band = cand; break; }
                }
                int slot = bandSlot[band]++;
                float rowN = Math.Max(1, bandCount[band]);
                float spacing = (W - 2f * margin) / rowN;
                float shift = Rand(0f, 1f);
                float pos = (slot + 0.5f + shift) % rowN;
                float x = margin + pos * spacing + Rand(-0.14f, 0.14f) * spacing;
                x = Math.Max(margin * 0.85f, Math.Min(W - margin * 0.85f, x));
                float groundY = bandYs[band] + Rand(-0.006f, 0.006f) * H;

                Actor a = new Actor();
                a.Id = i;
                a.Row = band;
                a.Hc = baseH * bandScales[band] * Rand(0.94f, 1.055f);
                a.X = x;
                a.Y = groundY;
                a.EnterHomeX = x; a.EnterHomeY = groundY;
                a.Facing = Rand(0f, 1f) < 0.5f ? 1f : -1f;
                a.Seed = Rand(0f, 100f);
                a.Seed2 = Rand(0f, 100f);
                a.IdleTimer = Rand(0.3f, 3.2f);
                a.GazeCX = 0f; a.GazeCY = 0f;
                a.Expr = Expr.Relaxed;
                a.Gone = true;
                a.Busy = true;
                a.EnterState = 0;
                Actors.Add(a);
            }

            // relax homes: same-band neighbours need a wide gap; neighbours on
            // adjacent depth bands (whose bodies would overlap vertically) a bit less
            for (int pass = 0; pass < 140; pass++)
            {
                bool moved = false;
                for (int i = 0; i < Actors.Count; i++)
                {
                    for (int j = i + 1; j < Actors.Count; j++)
                    {
                        Actor aa = Actors[i], bb = Actors[j];
                        float minHc = Math.Min(aa.Hc, bb.Hc);
                        float minD = 0f;
                        if (aa.Row == bb.Row) minD = 0.78f * minHc;
                        else if (Math.Abs(aa.Y - bb.Y) < 0.95f * minHc) minD = 0.70f * minHc;
                        if (minD <= 0f) continue;
                        float dx = bb.X - aa.X;
                        if (Math.Abs(dx) < minD)
                        {
                            float push = (minD - Math.Abs(dx)) * 0.5f + 0.75f;
                            if (aa.X <= bb.X) { aa.X -= push; bb.X += push; }
                            else { aa.X += push; bb.X -= push; }
                            moved = true;
                        }
                    }
                }
                float lo = margin * 0.85f, hi = W - margin * 0.85f;
                for (int i = 0; i < Actors.Count; i++)
                {
                    if (Actors[i].X < lo) Actors[i].X = lo;
                    if (Actors[i].X > hi) Actors[i].X = hi;
                }
                if (!moved) break;
            }
            for (int i = 0; i < Actors.Count; i++) { Actors[i].EnterHomeX = Actors[i].X; }

            // ---- entrance choreography ----
            // 0 = tear wallpaper open & crawl out, 1 = stroll in from an edge,
            // 2 = drop in from the top, 3 = sneak/crawl in from an edge.
            int[] stylePat = new int[] { 0, 1, 0, 1, 2, 1, 3, 1, 0, 2, 1, 3, 0, 1, 2, 1, 3, 0, 1, 2, 1, 3, 0, 1 };
            List<Actor> order = new List<Actor>();
            int openBand = bands >= 2 ? bands - 2 : 0;
            List<Actor> openList = new List<Actor>();
            foreach (Actor a in Actors) if (a.Row == openBand) openList.Add(a);
            openList.Sort(delegate(Actor p, Actor q) { return q.X.CompareTo(p.X); });
            Actor firstA = openList[0];
            Actor firstB = openList.Count > 1 ? openList[1] : null;
            order.Add(firstA);
            if (firstB != null) order.Add(firstB);
            foreach (Actor a in Actors) if (a != firstA && a != firstB) order.Add(a);

            float at = 0.25f;
            for (int k = 0; k < order.Count; k++)
            {
                Actor a = order[k];
                int style = k == 0 ? 0 : (k == 1 ? 1 : stylePat[Math.Min(k, stylePat.Length - 1)]);
                if (preview && k == 2) style = 2;
                if (preview && k == 3) style = 0;
                a.EnterKind = style;
                if (k == 0) { a.EnterAt = 0.25f; at = 0.95f; }
                else if (k == 1) { a.EnterAt = 0.95f; }
                else { at += Rand(0.62f, 1.18f); a.EnterAt = at; }
                if (style == 1 || style == 3)
                {
                    bool left = a.X < W * 0.5f;
                    // sometimes stroll across from the other side, but only for
                    // actors already near the middle (never a 20-second marathon)
                    if (k >= 2 && Math.Abs(a.X - W * 0.5f) < 0.14f * W && Rand(0f, 1f) < 0.55f) left = !left;
                    a.EnterSide = left ? -1f : 1f;
                }
            }

            if (traceOn)
            {
                foreach (Actor ta in Actors) Program.Trace("actor id=" + ta.Id + " band=" + ta.Row + " x=" + ta.X.ToString("0") + " y=" + ta.Y.ToString("0") + " hc=" + ta.Hc.ToString("0") + " enter=" + ta.EnterKind + "@" + ta.EnterAt.ToString("0.0"));
            }
            maxStories = preview ? 1 : (n >= 9 ? 2 : 1);
            nextStoryAt = Rand(0.35f, 1.05f);
            // Open with a prank (or peek / slip if pranks are disabled) so the
            // first real scene is a little story once a couple of actors are in.
            if (Cfg.Doodle > 0) ForceNextKind = 0;
            else if (Cfg.Coop > 0) ForceNextKind = 1;
            else if (Cfg.Splat > 0) ForceNextKind = 2;
            markBudget = W * H * (Cfg.DamageCap / 100f);
        }

        public uint NextU()
        {
            uint x = rngState;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            rngState = x;
            return x;
        }

        public float Rand()
        {
            return (NextU() & 0xFFFFFFu) / 16777216f;
        }

        public float Rand(float a, float b)
        {
            return a + (b - a) * Rand();
        }

        public static Scene CreateShot(Bitmap backdrop, float seconds, int seed)
        {
            Scene sc = new Scene(backdrop, false, seed, Cfg.Count);
            float t = 0f;
            while (t < seconds - 1e-4f)
            {
                float d = Math.Min(1f / 30f, seconds - t);
                sc.Update(d);
                t += d;
            }
            return sc;
        }

        private void ReleaseCast(Story st)
        {
            foreach (Actor a in st.Cast)
            {
                a.Busy = false;
                a.Innocent = false;
                a.ForceStand();
                a.Expr = Expr.Relaxed;
                a.GazeX = 0f; a.GazeY = 0f; a.GazeCX = 0f; a.GazeCY = 0f;
                a.IdleTimer = Rand(2.0f, 6.0f);
                a.SweatT = 0f;
                if (a.Gone || a.X < 0.03f * W || a.X > 0.97f * W)
                {
                    a.Gone = false;
                    a.X = Math.Max(0.10f * W, Math.Min(0.90f * W, a.X));
                }
            }
        }

        private void UpdateEntrances(float sdt)
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                Actor a = Actors[i];
                if (a.EnterState == 2) continue;
                if (a.EnterState == 0)
                {
                    if (!a.Gone) { a.EnterState = 2; a.Busy = false; continue; }
                    if (Time < a.EnterAt) continue;
                    StartEntrance(a);
                    a.EnterState = 1;
                }
                else if (a.EnterState == 1)
                {
                    if (a.Mode == Mode.Stand)
                    {
                        a.EnterState = 2;
                        a.Busy = false;
                        a.IdleTimer = Rand(1.2f, 3.2f);
                        a.Expr = Expr.Relaxed;
                        a.GazeX = 0f; a.GazeY = 0f; a.GazeCX = 0f; a.GazeCY = 0f;
                        if (traceOn) Program.Trace("entrance done id=" + a.Id + " kind=" + a.EnterKind + " t=" + Time.ToString("0.0"));
                    }
                }
            }
        }

        private void StartEntrance(Actor a)
        {
            a.Gone = false;
            a.Busy = true;
            a.ModeT = 0f;
            a.Idle = IdleKind.None;
            a.IdleT = 0f;
            a.Innocent = false;
            a.DizzyT = 0f; a.SparkleT = 0f; a.SweatT = 0f;
            a.PeekAmt = 0f; a.PeekTarget = 0f;
            a.EnterT = 0f;
            a.Completed++;
            if (a.EnterKind == 0)
            {
                a.X = a.EnterHomeX; a.Y = a.EnterHomeY;
                a.Facing = Rand(0f, 1f) < 0.5f ? -1f : 1f;
                a.Mode = Mode.Emerge;
                a.EnterDur = 2.55f;
                a.Expr = Expr.Peek;
                a.WalkPhase = 0f;
                Tear tr = new Tear();
                tr.X = a.X; tr.Y = a.Y - 0.60f * a.Hc;
                float tscale = Actors.Count <= 5 ? 0.82f : 1f;
                tr.W = 1.06f * a.Hc * tscale; tr.H = 0.92f * a.Hc * tscale;
                tr.Seed = a.Seed; tr.Age = 0f;
                Tears.Add(tr);
                if (Tears.Count > 12) Tears.RemoveAt(0);
                Fx(FxKind.Dust, tr.X - 0.34f * a.Hc, tr.Y - 0.02f * a.Hc, -24f, -34f, 0.42f, 0.09f * a.Hc, a.Seed);
                Fx(FxKind.Dust, tr.X + 0.34f * a.Hc, tr.Y + 0.08f * a.Hc, 24f, -30f, 0.42f, 0.09f * a.Hc, a.Seed + 2f);
                Fx(FxKind.Spark, tr.X + 0.24f * a.Hc, tr.Y - 0.24f * a.Hc, 24f, -54f, 0.55f, 0.085f * a.Hc, a.Seed + 4f);
                if (traceOn) Program.Trace("entrance start id=" + a.Id + " kind=tear t=" + Time.ToString("0.0"));
            }
            else if (a.EnterKind == 1 || a.EnterKind == 3)
            {
                float h = a.Hc;
                bool left = a.EnterSide < 0f;
                a.X = left ? -0.62f * h : W + 0.62f * h;
                a.Y = a.EnterHomeY;
                a.Facing = left ? 1f : -1f;
                a.TargetX = a.EnterHomeX;
                a.Mode = (a.EnterKind == 1) ? Mode.WalkTo : Mode.SneakTo;
                a.MoveSpeed = (a.EnterKind == 1 ? 0.88f : 0.72f) * 94f * (h / 190f) * WalkSpeedMul;
                a.Expr = a.EnterKind == 1 ? Expr.Relaxed : Expr.Peek;
                a.WalkPhase = Rand(0f, 6.283f);
                a.Arrived = false;
                if (traceOn) Program.Trace("entrance start id=" + a.Id + " kind=" + (a.EnterKind == 1 ? "walk" : "crawl") + " t=" + Time.ToString("0.0") + " side=" + (left ? "L" : "R"));
            }
            else
            {
                float h = a.Hc;
                a.X = a.EnterHomeX;
                a.Y = -0.90f * h;
                a.Facing = Rand(0f, 1f) < 0.5f ? 1f : -1f;
                a.Mode = Mode.DropIn;
                a.EnterDur = 0.88f + 0.34f * (a.EnterHomeY / H);
                a.Expr = Expr.Surprised;
                a.EnterLanded = false;
                a.WalkPhase = 0f;
                if (traceOn) Program.Trace("entrance start id=" + a.Id + " kind=drop t=" + Time.ToString("0.0"));
            }
        }

        private void UpdateDirector(float sdt)
        {
            for (int i = Stories.Count - 1; i >= 0; i--)
            {
                Story st = Stories[i];
                st.Update(this, sdt);
                if (st.Done)
                {
                    if (traceOn) Program.Trace("story done kind=" + st.Kind + " t=" + Time.ToString("0.0") + " dur=" + st.TotalT.ToString("0.0"));
                    ReleaseCast(st);
                    Stories.RemoveAt(i);
                }
            }
            if (Time >= nextStoryAt && Stories.Count < maxStories)
            {
                Story st = null;
                try { st = StoryFactory.TryCreate(this); }
                catch (Exception ex) { Program.LogError(ex); st = null; }
                if (st != null)
                {
                    Stories.Add(st);
                    if (traceOn)
                    {
                        string cast = "";
                        foreach (Actor cc in st.Cast) cast += cc.Id + ",";
                        Program.Trace("story start kind=" + st.Kind + " t=" + Time.ToString("0.0") + " cast=" + cast);
                    }
                    nextStoryAt = Time + Rand(2.6f, 6.4f);
                }
                else
                {
                    nextStoryAt = Time + 1.4f;
                }
            }
        }

        public void Update(float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.25f) dt = 0.25f;

            if (Panicking)
            {
                PanicTime += dt;
                Time += dt;
                for (int i = 0; i < Actors.Count; i++) Actors[i].Update(this, dt);
                UpdateParticles(dt);
                for (int i = 0; i < Tears.Count; i++) Tears[i].Age += dt;
                return;
            }

            float sdt = dt * Cfg.Speed;
            Time += sdt;
            UpdateEntrances(sdt);
            UpdateDirector(sdt);
            for (int i = 0; i < Actors.Count; i++) Actors[i].Update(this, sdt);
            UpdateParticles(sdt);
            for (int i = 0; i < Tears.Count; i++) Tears[i].Age += sdt;

            for (int i = Marks.Count - 1; i >= 0; i--)
            {
                Marks[i].Life -= sdt;
                if (Marks[i].Life <= 0f)
                {
                    markArea -= Marks[i].AreaPx;
                    if (markArea < 0f) markArea = 0f;
                    Marks.RemoveAt(i);
                }
            }
        }

        private void UpdateParticles(float dt)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                FxParticle f = Particles[i];
                f.Life -= dt;
                if (f.Life <= 0f) { Particles.RemoveAt(i); continue; }
                f.X += f.VX * dt;
                f.Y += f.VY * dt;
                f.VY += f.Gravity * dt;
                f.Rot += f.VRot * dt;
                if (f.Kind == FxKind.Dust) { f.VX *= (1f - Math.Min(0.9f, dt * 2.5f)); f.VY *= (1f - Math.Min(0.9f, dt * 2.0f)); }
            }
        }

        public void Fx(FxKind kind, float x, float y, float vx, float vy, float life, float size, float seed)
        {
            FxParticle f = new FxParticle();
            f.Kind = kind; f.X = x; f.Y = y; f.VX = vx; f.VY = vy;
            f.Life = life; f.MaxLife = life; f.Size = size; f.Seed = seed;
            f.Rot = seed * 0.7f;
            f.VRot = (Rand() - 0.5f) * 160f;
            f.Gravity = 0f;
            if (kind == FxKind.Note) { f.VX += Rand(-7f, 7f); f.VY = -Math.Abs(vy) - 8f; }
            if (kind == FxKind.Spark) { f.Gravity = 40f; }
            Particles.Add(f);
            if (Particles.Count > 200) Particles.RemoveAt(0);
        }

        public void Burst(float x, float y, float size)
        {
            Fx(FxKind.Impact, x, y, 0f, 0f, 0.30f, size, Rand(0f, 10f));
            for (int i = 0; i < 5; i++)
            {
                float ang = Rand(0f, 6.283f);
                float sp = Rand(70f, 150f);
                Fx(FxKind.Spark, x + (float)Math.Cos(ang) * size * 0.45f, y + (float)Math.Sin(ang) * size * 0.45f,
                    (float)Math.Cos(ang) * sp, (float)Math.Sin(ang) * sp - 30f,
                    Rand(0.35f, 0.62f), Rand(0.075f, 0.125f) * size * 2.0f, Rand(0f, 10f));
            }
        }

        public bool AddMark(int kind, float x, float y, float size, float seed)
        {
            if (markBudget <= 0.5f) return false;
            float area = size * size * 1.5f;
            if (markArea + area > markBudget) return false;
            if (Marks.Count >= MaxMarks) return false;
            InkMark m = new InkMark();
            m.Kind = kind; m.X = x; m.Y = y; m.Size = size; m.Seed = seed;
            m.Rot = Rand(-14f, 14f);
            m.MaxLife = MarkLifeMin + Rand(0f, MarkLifeVar);
            m.Life = m.MaxLife;
            m.AreaPx = area;
            markArea += area;
            Marks.Add(m);
            return true;
        }

        public bool IsCrowded(float x, float y, float minDist, Actor except)
        {
            for (int i = 0; i < Actors.Count; i++)
            {
                Actor o = Actors[i];
                if (o == except || o.Gone || o.Mode == Mode.Offstage) continue;
                if (Math.Abs(o.Y - y) > 0.30f * except.Hc) continue;
                if (Math.Abs(o.X - x) < minDist) return true;
            }
            return false;
        }

        public void BeginPanic()
        {
            if (Panicking) return;
            Panicking = true;
            PanicTime = 0f;
            Stories.Clear();
            for (int i = 0; i < Actors.Count; i++)
            {
                Actor a = Actors[i];
                if (a.Gone || a.Mode == Mode.Offstage) continue;
                a.Busy = false;
                a.Innocent = false;
                a.Expr = Expr.Panic;
                a.Mode = Mode.Panic;
                a.ModeT = 0f;
                a.DizzyT = 0f;
                a.SparkleT = 0f;
                a.SweatT = 0f;
                a.Facing = (a.X < W * 0.5f) ? -1f : 1f;
                a.WalkPhase = Rand(0f, 6.283f);
            }
        }

        public void Draw(Graphics g)
        {
            if (backdrop != null) g.DrawImageUnscaled(backdrop, 0, 0);

            for (int i = 0; i < Tears.Count; i++) TearArt.Draw(g, Tears[i], Time);

            for (int i = 0; i < Marks.Count; i++) MarkArt.Draw(g, Marks[i]);

            List<Actor> order = new List<Actor>();
            for (int i = 0; i < Actors.Count; i++)
            {
                Actor a = Actors[i];
                if (a.Gone || a.Mode == Mode.Offstage) continue;
                if (a.X < -1.3f * a.Hc || a.X > W + 1.3f * a.Hc) continue;
                order.Add(a);
            }
            order.Sort(delegate(Actor x, Actor y)
            {
                int c = x.Y.CompareTo(y.Y);
                if (c != 0) return c;
                return x.X.CompareTo(y.X);
            });
            for (int i = 0; i < order.Count; i++)
            {
                Actor a = order[i];
                if (a.Mode == Mode.Emerge && a.EnterT < a.EnterDur * 0.62f)
                {
                    // while crawling out, the body is revealed through the torn hole
                    float uu = a.EnterT / Math.Max(0.01f, a.EnterDur);
                    float gr = uu / 0.52f;
                    if (gr > 1f) gr = 1f; if (gr < 0f) gr = 0f;
                    gr = gr * gr * (3f - 2f * gr);
                    float tscale = Actors.Count <= 5 ? 0.82f : 1f;
                    float rx = Math.Max(1f, 0.50f * a.Hc * tscale * gr);
                    float ry = Math.Max(1f, 0.42f * a.Hc * tscale * gr);
                    float cy = a.Y - 0.60f * a.Hc;
                    GraphicsState gsE = g.Save();
                    using (GraphicsPath gpE = new GraphicsPath())
                    {
                        gpE.AddEllipse(a.X - rx, cy - ry, rx * 2f, ry * 2f);
                        g.SetClip(gpE, CombineMode.Intersect);
                    }
                    CharacterArt.Draw(g, a, Time);
                    g.Restore(gsE);
                }
                else
                {
                    CharacterArt.Draw(g, a, Time);
                }
            }

            for (int i = 0; i < Particles.Count; i++) FxArt.Draw(g, Particles[i]);
        }

        public void Dispose()
        {
            // No owned GDI resources: backdrop/captured bitmaps belong to the form.
            Actors.Clear();
            Stories.Clear();
            Particles.Clear();
            Marks.Clear();
            Tears.Clear();
        }
    }

    // ---------------------------------------------------------------------
    //  Screensaver window: fullscreen /s, embedded /p, capture-and-fade-in,
    //  mouse-move > 6 px / click / any key → panic exit in ~1 s.
    // ---------------------------------------------------------------------
    class ScreensaverForm : Form
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        private readonly Timer timer = new Timer();
        private readonly IntPtr previewParent;
        private readonly Bitmap captured;
        private readonly Rectangle vp;
        private Scene scene;
        private Bitmap backdrop;
        private Point startCursor;
        private bool ready;
        private bool cursorHidden;
        private readonly Stopwatch monoClock = new Stopwatch();
        private double lastMono;

        public ScreensaverForm(IntPtr previewParent, Bitmap captured)
        {
            this.previewParent = previewParent;
            this.captured = captured;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(245, 240, 229);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Text = "搗蛋火柴人";
            vp = SystemInformation.VirtualScreen;
            if (previewParent == IntPtr.Zero)
            {
                Bounds = vp;
                TopMost = true;
            }
            else
            {
                Bounds = new Rectangle(0, 0, 320, 240);
            }
        }

        private bool IsPreview()
        {
            return previewParent != IntPtr.Zero;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            if (IsPreview())
            {
                try { SetParent(Handle, previewParent); } catch { }
                int pw = 0, ph = 0;
                RECT rc;
                if (GetClientRect(previewParent, out rc))
                {
                    pw = rc.Right - rc.Left;
                    ph = rc.Bottom - rc.Top;
                }
                if (pw < 40 || ph < 30)
                {
                    if (GetWindowRect(previewParent, out rc))
                    {
                        pw = rc.Right - rc.Left;
                        ph = rc.Bottom - rc.Top;
                    }
                }
                if (pw < 80) pw = 320;
                if (ph < 60) ph = 240;
                if (pw > 1600) pw = 1600;
                if (ph > 1200) ph = 1200;
                try { SetWindowPos(Handle, IntPtr.Zero, 0, 0, pw, ph, SWP_NOZORDER | SWP_NOACTIVATE); } catch { }
                backdrop = DesktopArt.Render(pw, ph);
                scene = new Scene(backdrop, true, 12345, Cfg.Count);
                Program.Trace("preview shown " + pw + "x" + ph + " parent " + previewParent);
                monoClock.Restart();
                lastMono = 0;
                timer.Interval = 30;
                timer.Tick += Tick;
                timer.Start();
                return;
            }

            try { Bounds = vp; } catch { }
            try { Cursor.Hide(); cursorHidden = true; } catch { }
            try { TopMost = true; } catch { }
            try { SetWindowPos(Handle, new IntPtr(-1), vp.Left, vp.Top, vp.Width, vp.Height, 0x0040); } catch { }
            try { Activate(); BringToFront(); SetForegroundWindow(Handle); } catch { }

            if (captured != null && captured.Width > 1 && captured.Height > 1)
            {
                backdrop = captured;
            }
            else
            {
                backdrop = DesktopArt.Render(Math.Max(1, Width), Math.Max(1, Height));
            }
            int seed = (Environment.TickCount & 0x7FFFFFFF) ^ 0x5A17;
            scene = new Scene(backdrop, false, seed, Cfg.Count);
            Program.Trace("shown " + Width + "x" + Height + " backdrop " + backdrop.Width + "x" + backdrop.Height + " vp " + vp);
            startCursor = Cursor.Position;
            monoClock.Restart();
            lastMono = 0;
            timer.Interval = 30;
            timer.Tick += Tick;
            timer.Start();

            BeginInvoke((MethodInvoker)delegate
            {
                try { startCursor = Cursor.Position; } catch { }
                ready = true;
            });
        }

        private void TriggerPanic(string why)
        {
            if (scene == null || IsPreview()) return;
            if (scene.Panicking) return;
            Program.Trace("panic: " + why);
            scene.BeginPanic();
            Invalidate();
        }

        private void Tick(object sender, EventArgs e)
        {
            if (scene == null) return;
            if (IsPreview())
            {
                bool parentAlive = false;
                try { parentAlive = IsWindow(previewParent); } catch { }
                if (!parentAlive)
                {
                    Close();
                    return;
                }
            }
            double monoNow = monoClock.Elapsed.TotalSeconds;
            float dt = (float)(monoNow - lastMono);
            lastMono = monoNow;
            if (dt <= 0f || dt > 0.25f) dt = 1f / 30f;

            if (!IsPreview() && ready && !scene.Panicking)
            {
                try
                {
                    Point p = Cursor.Position;
                    if (Math.Abs(p.X - startCursor.X) + Math.Abs(p.Y - startCursor.Y) > 6)
                    {
                        TriggerPanic("cursor " + startCursor + " -> " + p);
                    }
                }
                catch { }
            }

            scene.Update(dt);

            if (scene.Panicking && scene.PanicTime >= 1.0f)
            {
                if (cursorHidden)
                {
                    try { Cursor.Show(); } catch { }
                    cursorHidden = false;
                }
                Close();
                return;
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (scene == null || !ready || IsPreview()) return;
            try
            {
                Point p = Cursor.Position;
                if (Math.Abs(p.X - startCursor.X) + Math.Abs(p.Y - startCursor.Y) > 6)
                {
                    TriggerPanic("mousemove");
                }
            }
            catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!IsPreview() && scene != null) TriggerPanic("mousedown");
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!IsPreview() && scene != null) TriggerPanic("keydown");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (scene != null)
            {
                try { e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; } catch { }
                scene.Draw(e.Graphics);
            }
            else
            {
                e.Graphics.Clear(Color.FromArgb(245, 240, 229));
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { timer.Stop(); } catch { }
            Program.Trace("form closed preview=" + IsPreview() + " panicking=" + (scene != null && scene.Panicking));
            if (cursorHidden)
            {
                try { Cursor.Show(); } catch { }
                cursorHidden = false;
            }
            base.OnFormClosed(e);
            if (!IsPreview()) Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { timer.Stop(); timer.Dispose(); } catch { }
                try { if (scene != null) scene.Dispose(); } catch { }
                try { if (backdrop != null) backdrop.Dispose(); } catch { }
                try
                {
                    if (captured != null && !object.ReferenceEquals(captured, backdrop)) captured.Dispose();
                }
                catch { }
            }
            base.Dispose(disposing);
        }
    }

    static class Geo
    {
        public static float Clamp(float v, float a, float b)
        {
            if (v < a) return a;
            if (v > b) return b;
            return v;
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        // Smooth step (ease in / ease out) used for arm throws and pose transitions.
        public static float Smooth(float t)
        {
            t = Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }

    static class DrawUtil
    {
        public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            if (w < 0.01f) w = 0.01f;
            if (h < 0.01f) h = 0.01f;
            float d = r * 2f;
            if (d > w) d = w;
            if (d > h) d = h;
            if (d < 1f)
            {
                p.AddRectangle(new RectangleF(x, y, w, h));
                return p;
            }
            p.AddArc(x, y, d, d, 180f, 90f);
            p.AddArc(x + w - d, y, d, d, 270f, 90f);
            p.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            p.AddArc(x, y + h - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }

        public static Pen MakePen(Color c, float width, bool round)
        {
            if (width < 0.4f) width = 0.4f;
            Pen p = new Pen(c, width);
            if (round)
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
            }
            return p;
        }

        public static void FillRound(Graphics g, float x, float y, float w, float h, float r, Color c)
        {
            using (GraphicsPath p = RoundRect(x, y, w, h, r))
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillPath(b, p);
            }
        }

        public static void TextRight(Graphics g, string text, Font f, Brush b, float right, float y)
        {
            SizeF sz = g.MeasureString(text, f);
            g.DrawString(text, f, b, right - sz.Width, y);
        }

        public static void TextCenter(Graphics g, string text, Font f, Brush b, float cx, float y)
        {
            SizeF sz = g.MeasureString(text, f);
            g.DrawString(text, f, b, cx - sz.Width * 0.5f, y);
        }
    }


    static class DesktopArt
    {
        private const float DesignW = 1440f;
        private const float DesignH = 860f;

        public static Bitmap Render(int w, int h)
        {
            if (w < 1) w = 1;
            if (h < 1) h = 1;
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                Draw(g, w, h);
            }
            return bmp;
        }

        public static void Draw(Graphics g, int w, int h)
        {
            GraphicsState st = g.Save();
            try
            {
                g.ScaleTransform(w / DesignW, h / DesignH);
                DrawWallpaper(g);
                DrawIcons(g);
                DrawNoteWindow(g);
                DrawSticky(g);
                DrawTaskbar(g);
            }
            finally
            {
                g.Restore(st);
            }
        }

        private static void SoftBlob(Graphics g, float cx, float cy, float rx, float ry, Color col)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterColor = col;
                    b.SurroundColors = new Color[] { Color.FromArgb(0, col.R, col.G, col.B) };
                    b.CenterPoint = new PointF(cx, cy);
                    g.FillPath(b, p);
                }
            }
        }

        private static void DrawWallpaper(Graphics g)
        {
            using (LinearGradientBrush lg = new LinearGradientBrush(
                new RectangleF(0f, 0f, DesignW, DesignH),
                Color.FromArgb(232, 241, 253), Color.FromArgb(255, 244, 231), 22f))
            {
                g.FillRectangle(lg, 0f, 0f, DesignW, DesignH);
            }
            SoftBlob(g, 1150f, 10f, 370f, 320f, Color.FromArgb(130, 176, 230, 212));
            SoftBlob(g, 30f, 700f, 360f, 320f, Color.FromArgb(122, 255, 205, 172));
            SoftBlob(g, 720f, 70f, 330f, 280f, Color.FromArgb(95, 204, 202, 255));
            SoftBlob(g, 1350f, 660f, 280f, 250f, Color.FromArgb(100, 255, 234, 160));
            SoftBlob(g, 390f, 430f, 300f, 250f, Color.FromArgb(72, 186, 228, 255));
            float[] dots = new float[]
            {
                252f, 100f, 11f, 690f, 96f, 7f, 980f, 62f, 8f, 1210f, 420f, 9f,
                1410f, 372f, 7f, 190f, 560f, 9f, 900f, 798f, 8f, 470f, 806f, 7f,
                1130f, 800f, 9f, 140f, 250f, 6f
            };
            using (SolidBrush b = new SolidBrush(Color.FromArgb(48, 255, 255, 255)))
            {
                for (int i = 0; i + 2 < dots.Length; i += 3)
                {
                    g.FillEllipse(b, dots[i], dots[i + 1], dots[i + 2] * 2f, dots[i + 2] * 2f);
                }
            }
        }

        private static void DrawIcons(Graphics g)
        {
            float x = 54f;
            float[] ys = new float[] { 54f, 142f, 230f, 318f, 406f };
            string[] labels = new string[] { "本機", "文件", "相片", "音樂", "回收筒" };
            Color[] top = new Color[]
            {
                Color.FromArgb(100, 170, 245), Color.FromArgb(255, 208, 92), Color.FromArgb(255, 154, 184),
                Color.FromArgb(186, 160, 234), Color.FromArgb(124, 201, 128)
            };
            Color[] bot = new Color[]
            {
                Color.FromArgb(46, 112, 218), Color.FromArgb(240, 158, 28), Color.FromArgb(230, 74, 124),
                Color.FromArgb(124, 86, 196), Color.FromArgb(60, 154, 74)
            };
            using (Font lf = new Font("Microsoft JhengHei", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush lb = new SolidBrush(Color.FromArgb(51, 66, 91)))
            {
                for (int i = 0; i < ys.Length; i++)
                {
                    float y = ys[i];
                    DrawUtil.FillRound(g, x + 1f, y + 6f, 52f, 52f, 14f, Color.FromArgb(16, 24, 42, 70));
                    DrawUtil.FillRound(g, x + 1f, y + 3f, 52f, 52f, 14f, Color.FromArgb(26, 24, 42, 70));
                    using (GraphicsPath p = DrawUtil.RoundRect(x, y, 52f, 52f, 13f))
                    {
                        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y, 52f, 52f), top[i], bot[i], 58f))
                        {
                            g.FillPath(b, p);
                        }
                        using (Pen bp = new Pen(Color.FromArgb(88, 255, 255, 255), 1.5f))
                        {
                            g.DrawPath(bp, p);
                        }
                    }
                    DrawUtil.FillRound(g, x + 6f, y + 4f, 40f, 17f, 8f, Color.FromArgb(30, 255, 255, 255));
                    DrawIconGlyph(g, i, x, y);
                    float tw = g.MeasureString(labels[i], lf).Width;
                    g.DrawString(labels[i], lf, lb, x + 26f - tw * 0.5f, y + 59f);
                }
            }
        }

        private static void DrawIconGlyph(Graphics g, int kind, float x, float y)
        {
            Color white = Color.FromArgb(252, 253, 255);
            using (SolidBrush w = new SolidBrush(white))
            {
                if (kind == 0)
                {
                    // 本機: little monitor
                    DrawUtil.FillRound(g, x + 10f, y + 12f, 32f, 22f, 4.5f, white);
                    DrawUtil.FillRound(g, x + 13.5f, y + 15.5f, 25f, 15f, 2.5f, Color.FromArgb(104, 166, 242));
                    using (SolidBrush shine = new SolidBrush(Color.FromArgb(105, 255, 255, 255)))
                    {
                        g.FillEllipse(shine, x + 16.5f, y + 17.5f, 10f, 3.6f);
                    }
                    g.FillRectangle(w, x + 23f, y + 34f, 6f, 5f);
                    DrawUtil.FillRound(g, x + 15f, y + 38f, 22f, 5.5f, 2.7f, white);
                }
                else if (kind == 1)
                {
                    // 文件: folder
                    DrawUtil.FillRound(g, x + 10f, y + 13f, 17f, 11f, 4f, white);
                    DrawUtil.FillRound(g, x + 10f, y + 18f, 32f, 22f, 4.5f, white);
                    DrawUtil.FillRound(g, x + 15f, y + 25f, 22f, 4f, 2f, Color.FromArgb(120, 244, 172, 40));
                }
                else if (kind == 2)
                {
                    // 相片: photo
                    DrawUtil.FillRound(g, x + 10f, y + 13f, 32f, 26f, 5f, white);
                    DrawUtil.FillRound(g, x + 13f, y + 16f, 26f, 20f, 2.5f, Color.FromArgb(196, 229, 252));
                    using (SolidBrush sun = new SolidBrush(Color.FromArgb(255, 208, 84)))
                    {
                        g.FillEllipse(sun, x + 30f, y + 18f, 6.5f, 6.5f);
                    }
                    PointF[] m1 = new PointF[]
                    {
                        new PointF(x + 14f, y + 35.5f), new PointF(x + 22.5f, y + 24.5f), new PointF(x + 30.5f, y + 35.5f)
                    };
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(76, 175, 112)))
                    {
                        g.FillPolygon(b, m1);
                    }
                    PointF[] m2 = new PointF[]
                    {
                        new PointF(x + 24f, y + 35.5f), new PointF(x + 31f, y + 28f), new PointF(x + 38.5f, y + 35.5f)
                    };
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(52, 150, 94)))
                    {
                        g.FillPolygon(b, m2);
                    }
                }
                else if (kind == 3)
                {
                    // 音樂: double note
                    g.FillRectangle(w, x + 21.5f, y + 14f, 3.6f, 21f);
                    g.FillRectangle(w, x + 33f, y + 11f, 3.6f, 21f);
                    PointF[] beam = new PointF[]
                    {
                        new PointF(x + 21.5f, y + 14f), new PointF(x + 36.6f, y + 11f),
                        new PointF(x + 36.6f, y + 16.2f), new PointF(x + 21.5f, y + 19.2f)
                    };
                    g.FillPolygon(w, beam);
                    g.FillEllipse(w, x + 13f, y + 31f, 12f, 9f);
                    g.FillEllipse(w, x + 25f, y + 28f, 12f, 9f);
                }
                else
                {
                    // 回收筒: bin
                    DrawUtil.FillRound(g, x + 17f, y + 17f, 21f, 24f, 4f, white);
                    DrawUtil.FillRound(g, x + 13f, y + 12.5f, 28f, 5.5f, 2.7f, white);
                    DrawUtil.FillRound(g, x + 22f, y + 9.5f, 9f, 4.5f, 2f, white);
                    using (SolidBrush d = new SolidBrush(Color.FromArgb(74, 162, 82)))
                    {
                        g.FillRectangle(d, x + 22f, y + 22f, 2.6f, 13f);
                        g.FillRectangle(d, x + 26.7f, y + 22f, 2.6f, 13f);
                        g.FillRectangle(d, x + 31.4f, y + 22f, 2.6f, 13f);
                    }
                }
            }
        }

        private static void DrawNoteWindow(Graphics g)
        {
            float wx = 742f, wy = 92f, ww = 418f, wh = 272f;
            DrawUtil.FillRound(g, wx - 2f, wy + 10f, ww + 4f, wh, 16f, Color.FromArgb(18, 40, 60, 100));
            DrawUtil.FillRound(g, wx + 1f, wy + 4f, ww - 2f, wh, 15f, Color.FromArgb(20, 40, 60, 100));
            using (GraphicsPath wp = DrawUtil.RoundRect(wx, wy, ww, wh, 14f))
            {
                using (SolidBrush wb = new SolidBrush(Color.FromArgb(250, 252, 254, 255)))
                {
                    g.FillPath(wb, wp);
                }
                GraphicsState s = g.Save();
                g.SetClip(wp);
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(240, 245, 250, 255)))
                {
                    g.FillRectangle(hb, wx, wy, ww, 42f);
                }
                g.Restore(s);
                using (Pen bp = new Pen(Color.FromArgb(212, 212, 223, 240), 1.5f))
                {
                    g.DrawPath(bp, wp);
                }
            }
            using (Pen sep = new Pen(Color.FromArgb(205, 229, 236, 245), 1.2f))
            {
                g.DrawLine(sep, wx, wy + 42f, wx + ww, wy + 42f);
            }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 97, 89))) g.FillEllipse(b, wx + 18f, wy + 15f, 11.5f, 11.5f);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 189, 46))) g.FillEllipse(b, wx + 35f, wy + 15f, 11.5f, 11.5f);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 200, 64))) g.FillEllipse(b, wx + 52f, wy + 15f, 11.5f, 11.5f);
            using (Font tf = new Font("Microsoft JhengHei", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(75, 90, 115)))
            {
                g.DrawString("靈感筆記.txt", tf, tb, wx + 76f, wy + 11f);
            }
            using (Font hf = new Font("Microsoft JhengHei", 17f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush hb = new SolidBrush(Color.FromArgb(43, 56, 80)))
            {
                DrawUtil.FillRound(g, wx + 22f, wy + 64f, 4f, 18f, 2f, Color.FromArgb(74, 141, 246));
                g.DrawString("今日目標", hf, hb, wx + 34f, wy + 60f);
            }
            string[] lines = new string[] { "畫低 12 個火柴人嘅一日", "交設計圖俾阿 Sir", "買咖啡（重要！）" };
            Color[] dots = new Color[] { Color.FromArgb(229, 57, 53), Color.FromArgb(30, 136, 229), Color.FromArgb(249, 168, 37) };
            using (Font bf = new Font("Microsoft JhengHei", 15f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(56, 70, 92)))
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    float ly = wy + 104f + i * 38f;
                    float tw = g.MeasureString(lines[i], bf).Width;
                    if (i == 2)
                    {
                        DrawUtil.FillRound(g, wx + 47f, ly - 3f, tw + 18f, 28f, 6f, Color.FromArgb(130, 255, 226, 112));
                    }
                    using (SolidBrush db = new SolidBrush(dots[i]))
                    {
                        g.FillEllipse(db, wx + 34f, ly + 7f, 9f, 9f);
                    }
                    g.DrawString(lines[i], bf, tb, wx + 52f, ly);
                }
            }
            float py = wy + 226f;
            using (Font sf = new Font("Microsoft JhengHei", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(104, 118, 140)))
            {
                g.DrawString("進度", sf, sb, wx + 32f, py + 2f);
            }
            DrawUtil.FillRound(g, wx + 82f, py + 5f, 208f, 10f, 5f, Color.FromArgb(231, 237, 246));
            using (GraphicsPath bp = DrawUtil.RoundRect(wx + 82f, py + 5f, 208f * 0.62f, 10f, 5f))
            using (LinearGradientBrush lb = new LinearGradientBrush(
                new RectangleF(wx + 82f, py + 5f, 208f * 0.62f, 10f),
                Color.FromArgb(84, 148, 250), Color.FromArgb(120, 186, 255), 0f))
            {
                g.FillPath(lb, bp);
            }
            using (Font pf = new Font("Microsoft JhengHei", 12.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush pb = new SolidBrush(Color.FromArgb(60, 74, 97)))
            {
                g.DrawString("62%", pf, pb, wx + 300f, py + 1f);
            }
        }

        private static void DrawSticky(Graphics g)
        {
            float nw = 166f, nh = 146f;
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(1332f, 204f);
                g.RotateTransform(4.5f);
                DrawUtil.FillRound(g, -nw * 0.5f + 2f, -nh * 0.5f + 7f, nw, nh, 6f, Color.FromArgb(26, 70, 55, 30));
                using (GraphicsPath p = DrawUtil.RoundRect(-nw * 0.5f, -nh * 0.5f, nw, nh, 5f))
                using (LinearGradientBrush b = new LinearGradientBrush(
                    new RectangleF(-nw * 0.5f, -nh * 0.5f, nw, nh),
                    Color.FromArgb(255, 253, 235, 155), Color.FromArgb(255, 255, 225, 132), 95f))
                {
                    g.FillPath(b, p);
                }
                // translucent tape
                DrawUtil.FillRound(g, -36f, -nh * 0.5f - 9f, 72f, 23f, 3f, Color.FromArgb(145, 228, 218, 190));
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(136, 110, 78, 30)))
                using (Font tf = new Font("DFKai-SB", 27f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    DrawUtil.TextCenter(g, "唔好郁", tf, tb, 0f, -45f);
                    DrawUtil.TextCenter(g, "滑鼠！", tf, tb, 0f, 1f);
                }
            }
            finally
            {
                g.Restore(st);
            }
        }

        private static void DrawTaskbar(Graphics g)
        {
            float ty = 812f, th = 48f;
            using (LinearGradientBrush lb = new LinearGradientBrush(
                new RectangleF(0f, ty, DesignW, th),
                Color.FromArgb(236, 250, 252, 255), Color.FromArgb(230, 241, 245, 252), 90f))
            {
                g.FillRectangle(lb, 0f, ty, DesignW, th);
            }
            using (Pen top = new Pen(Color.FromArgb(170, 202, 215, 232), 1.2f))
            {
                g.DrawLine(top, 0f, ty, DesignW, ty);
            }

            // Start button (four blue squares)
            float sx = 536f, sy = ty + 9f;
            DrawUtil.FillRound(g, sx + 2.5f, sy + 2.5f, 12.5f, 12.5f, 3.4f, Color.FromArgb(74, 155, 255));
            DrawUtil.FillRound(g, sx + 15f, sy + 2.5f, 12.5f, 12.5f, 3.4f, Color.FromArgb(47, 124, 246));
            DrawUtil.FillRound(g, sx + 2.5f, sy + 15f, 12.5f, 12.5f, 3.4f, Color.FromArgb(47, 124, 246));
            DrawUtil.FillRound(g, sx + 15f, sy + 15f, 12.5f, 12.5f, 3.4f, Color.FromArgb(31, 99, 224));

            // Search pill
            float px = 576f, py = ty + 9f, pw = 128f, ph = 30f;
            DrawUtil.FillRound(g, px, py, pw, ph, 15f, Color.FromArgb(238, 255, 255, 255));
            using (Pen p = new Pen(Color.FromArgb(210, 214, 224, 240), 1.2f))
            using (GraphicsPath rp = DrawUtil.RoundRect(px, py, pw, ph, 15f))
            {
                g.DrawPath(p, rp);
            }
            using (Pen mp = DrawUtil.MakePen(Color.FromArgb(98, 112, 136), 2.1f, true))
            {
                g.DrawEllipse(mp, px + 17f, py + 9f, 9.5f, 9.5f);
                g.DrawLine(mp, px + 25.4f, py + 17.5f, px + 29f, py + 21f);
            }
            using (Font sf = new Font("Microsoft JhengHei", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(106, 120, 144)))
            {
                g.DrawString("搜尋", sf, sb, px + 37f, py + 7f);
            }

            // App icons
            float[] ax = new float[] { 714f, 754f, 794f, 834f, 874f };
            float ay = ty + 9f;
            for (int i = 0; i < ax.Length; i++) DrawMiniApp(g, ax[i], ay, i);
            DrawUtil.FillRound(g, ax[0] + 9f, ty + 42f, 12f, 3f, 1.5f, Color.FromArgb(59, 130, 246));

            // System tray: wifi + speaker + battery
            using (Pen wp = DrawUtil.MakePen(Color.FromArgb(82, 98, 122), 2.0f, true))
            {
                g.DrawArc(wp, 1268f - 4.5f, ty + 29f - 4.5f, 9f, 9f, 225f, 90f);
                g.DrawArc(wp, 1268f - 8f, ty + 29f - 8f, 16f, 16f, 225f, 90f);
                g.DrawArc(wp, 1268f - 11.5f, ty + 29f - 11.5f, 23f, 23f, 225f, 90f);
            }
            using (SolidBrush wb = new SolidBrush(Color.FromArgb(82, 98, 122)))
            {
                g.FillEllipse(wb, 1268f - 1.8f, ty + 29f - 1.8f, 3.6f, 3.6f);
            }
            PointF[] sp = new PointF[]
            {
                new PointF(1292f, ty + 23f), new PointF(1297f, ty + 23f), new PointF(1303f, ty + 18f),
                new PointF(1303f, ty + 34f), new PointF(1297f, ty + 29f), new PointF(1292f, ty + 29f)
            };
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(82, 98, 122)))
            {
                g.FillPolygon(sb, sp);
            }
            using (Pen wp = DrawUtil.MakePen(Color.FromArgb(82, 98, 122), 1.9f, true))
            {
                g.DrawArc(wp, 1303f - 4.5f, ty + 26f - 4.5f, 9f, 9f, -52f, 104f);
                g.DrawArc(wp, 1303f - 8f, ty + 26f - 8f, 16f, 16f, -52f, 104f);
            }
            using (Pen bp = new Pen(Color.FromArgb(82, 98, 122), 1.9f))
            using (GraphicsPath bat = DrawUtil.RoundRect(1320f, ty + 20f, 21f, 11f, 3f))
            {
                g.DrawPath(bp, bat);
            }
            DrawUtil.FillRound(g, 1322.5f, ty + 22.5f, 12f, 6f, 1.6f, Color.FromArgb(52, 199, 89));
            DrawUtil.FillRound(g, 1342f, ty + 23.5f, 3f, 4.5f, 1.2f, Color.FromArgb(82, 98, 122));

            // Clock + date
            using (Font cf = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush cb = new SolidBrush(Color.FromArgb(46, 58, 80)))
            {
                DrawUtil.TextRight(g, "21:47", cf, cb, 1398f, ty + 7f);
            }
            using (Font df = new Font("Microsoft JhengHei", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush db = new SolidBrush(Color.FromArgb(98, 112, 138)))
            {
                DrawUtil.TextRight(g, "2026/12/16", df, db, 1398f, ty + 27f);
            }
        }

        private static void DrawMiniApp(Graphics g, float x, float y, int kind)
        {
            Color top, bot;
            if (kind == 0) { top = Color.FromArgb(255, 214, 96); bot = Color.FromArgb(242, 162, 28); }
            else if (kind == 1) { top = Color.FromArgb(102, 184, 255); bot = Color.FromArgb(36, 118, 238); }
            else if (kind == 2) { top = Color.FromArgb(255, 158, 184); bot = Color.FromArgb(232, 82, 124); }
            else if (kind == 3) { top = Color.FromArgb(98, 212, 200); bot = Color.FromArgb(31, 160, 148); }
            else { top = Color.FromArgb(182, 160, 234); bot = Color.FromArgb(124, 86, 196); }

            using (GraphicsPath p = DrawUtil.RoundRect(x, y, 30f, 30f, 8.5f))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x, y, 30f, 30f), top, bot, 58f))
                {
                    g.FillPath(b, p);
                }
                using (Pen bp = new Pen(Color.FromArgb(64, 255, 255, 255), 1.1f))
                {
                    g.DrawPath(bp, p);
                }
            }
            Color w = Color.FromArgb(252, 253, 255);
            if (kind == 0)
            {
                DrawUtil.FillRound(g, x + 5f, y + 7f, 10f, 6.5f, 2.2f, w);
                DrawUtil.FillRound(g, x + 5f, y + 10f, 20f, 12.5f, 3f, w);
                DrawUtil.FillRound(g, x + 8f, y + 14f, 14f, 2.4f, 1.2f, Color.FromArgb(120, 244, 172, 40));
            }
            else if (kind == 1)
            {
                using (Pen gp = DrawUtil.MakePen(w, 1.8f, true))
                {
                    g.DrawEllipse(gp, x + 7f, y + 6.5f, 16f, 16f);
                    g.DrawEllipse(gp, x + 11.5f, y + 6.5f, 7f, 16f);
                    g.DrawLine(gp, x + 7.5f, y + 14.5f, x + 22.5f, y + 14.5f);
                }
            }
            else if (kind == 2)
            {
                DrawUtil.FillRound(g, x + 6f, y + 7f, 18f, 16f, 3f, w);
                DrawUtil.FillRound(g, x + 8f, y + 9f, 14f, 12f, 2f, Color.FromArgb(206, 234, 252));
                PointF[] m = new PointF[]
                {
                    new PointF(x + 9f, y + 20f), new PointF(x + 15f, y + 12.5f), new PointF(x + 21f, y + 20f)
                };
                using (SolidBrush b = new SolidBrush(Color.FromArgb(66, 168, 108)))
                {
                    g.FillPolygon(b, m);
                }
            }
            else if (kind == 3)
            {
                DrawUtil.FillRound(g, x + 6f, y + 8.5f, 18f, 13f, 3f, w);
                using (Pen lp = DrawUtil.MakePen(Color.FromArgb(31, 160, 148), 1.7f, true))
                {
                    g.DrawLine(lp, x + 7f, y + 10f, x + 15f, y + 16f);
                    g.DrawLine(lp, x + 15f, y + 16f, x + 23f, y + 10f);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(w))
                {
                    g.FillRectangle(b, x + 12f, y + 7f, 2.2f, 11f);
                    g.FillRectangle(b, x + 19f, y + 5.5f, 2.2f, 11f);
                    PointF[] beam = new PointF[]
                    {
                        new PointF(x + 12f, y + 7f), new PointF(x + 21.2f, y + 5.5f),
                        new PointF(x + 21.2f, y + 8.4f), new PointF(x + 12f, y + 9.9f)
                    };
                    g.FillPolygon(b, beam);
                    g.FillEllipse(b, x + 7.5f, y + 16.5f, 7f, 5.5f);
                    g.FillEllipse(b, x + 14.5f, y + 15f, 7f, 5.5f);
                }
            }
        }
    }
}
