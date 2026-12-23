using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StickmanSaver
{
    // =====================================================================
    //  火柴人亂畫  -  C# 5 / WinForms / .NET Framework 4.x screensaver
    //  CLI:  /s (run)   /c (configure)   /p [hwnd] (preview)   /shot <png>
    //  (/shot <png> panic  is an optional dev aid that renders the panic frame)
    //  No registry access, no network, no console output.
    // =====================================================================
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            // Settings are read exactly once, before any window or shot is made.
            try { Cfg.Load(); } catch { }

            string raw = args.Length > 0 ? args[0].Trim() : "/s";
            string lower = raw.ToLowerInvariant();

            if (lower.StartsWith("/c") || lower.StartsWith("-c"))
            {
                ShowConfig();
                return 0;
            }

            if (lower.StartsWith("/shot") || lower.StartsWith("-shot"))
            {
                string path = args.Length > 1 ? args[1] : "stickman-preview.png";
                bool panic = args.Length > 2 && string.Equals(args[2], "panic", StringComparison.OrdinalIgnoreCase);
                try
                {
                    RenderShot(path, panic);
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

            // Default / /s : capture the desktop before any window appears, then run.
            RunScreensaver();
            return 0;
        }

        private static void ShowConfig()
        {
            MessageBox.Show(
                "火柴人亂畫\n\n" +
                "一班鮮艷顏色嘅線條火柴人會喺你個桌面上面（淨係圓頭，冇五官）：\n" +
                "• 由四邊慢慢行／爬入嚟，跟住走嚟走去、跑步、跳高\n" +
                "• 用自己嘅顏色畫星星、螺旋、圓圈、zigzag、亂線（畫完留喺畫面）\n" +
                "• 潑油漆、用粗黑筆亂畫；有時 2–4 個會合作抬走一塊畫面\n\n" +
                "數量、速度、色彩飽和、線條粗幼、步態、塗鴉、潑墨、\n" +
                "合作頻率同畫面破壞上限，都可以喺套件設定入面調校。\n\n" +
                "想停？只要移動滑鼠、撳一下或者按任何鍵，\n" +
                "佢哋就會全部舉手驚走，大約 1 秒後自動離開。\n\n" +
                "設定方法：\n" +
                "Windows 設定 → 個人化 → 鎖定畫面 → 螢幕保護裝置\n" +
                "揀「火柴人」，再設定等候時間（例如 5 分鐘）。",
                "火柴人亂畫", MessageBoxButtons.OK, MessageBoxIcon.Information);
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

        // Grab the whole virtual desktop BEFORE showing any window, so the form
        // cannot end up capturing itself.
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

        private static void RenderShot(string path, bool panic)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("empty /shot output path");
            int w = 1440, h = 860;
            Bitmap backdrop = DesktopArt.Render(w, h);
            try
            {
                Scene scene = Scene.CreateShot(backdrop);
                try
                {
                    if (panic)
                    {
                        scene.BeginPanic();
                        for (int i = 0; i < 10; i++) scene.Update(1f / 30f);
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
            if (!System.IO.File.Exists(path) || new System.IO.FileInfo(path).Length < 1024)
                throw new System.IO.IOException("preview PNG was not written: " + path);
        }

        internal static void Trace(string msg)
        {
            if (Environment.GetEnvironmentVariable("STICKMAN_TRACE") == null) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "stickman-trace.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        internal static void LogError(Exception ex)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "stickman-error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n");
            }
            catch { }
        }
    }

    enum Act { Walk, Jump, Doodle, Splat, Scrawl, Panic, Enter, Carry, Exit }

    enum Shape { Zigzag, Spiral, Circle, Star, Scribble, ScrawlZig, ScrawlKnot }

    static class Cfg
    {
        // ---- runtime settings, read once from SaverSuite.SuiteSettings ("stickman") ----
        public static int Count = 14;
        public static float Speed = 1.0f;
        public static int Saturation = 70;
        public static float LineWidth = 6.0f;
        public static int Gait = 80;
        public static int Doodle = 55;
        public static int Splat = 40;
        public static int Coop = 35;
        public static int DamageCap = 12;

        // derived values
        public static float LineScale = 1.0f;      // limb stroke multiplier
        public static float PenScale = 1.0f;       // doodle / scrawl pen multiplier
        public static float GaitT = 0.896f;        // smoothed 0..1 realistic-gait amount
        public static float DoodleIntensity = 1.0f; // radius / pen speed trim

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
            if (DamageCap > 15) DamageCap = 15;   // hard cap, whatever the file says
            if (Speed < 0.4f) Speed = 0.4f; if (Speed > 1.6f) Speed = 1.6f;
            if (LineWidth < 2f) LineWidth = 2f; if (LineWidth > 10f) LineWidth = 10f;
            LineScale = LineWidth / 6f;
            PenScale = 0.65f + 0.35f * LineScale;
            GaitT = Geo.Smooth(Gait / 100f);
            DoodleIntensity = 0.92f + 0.16f * (Doodle / 100f);
            Palette.ApplySaturation(Saturation);
        }

        // The pen hand is kept in front of the body by this fraction of the pen offset.
        // The body follows the pen closely, but leaves enough of a gap that the
        // drawing arm is visibly extended (and still inside its two-bone reach).
        public const float Tracking = 0.8f;
        public const float DoodleOffset = 26f;
        public const float DoodleHeight = 80f;
        public const float ScrawlOffset = 26f;
        public const float ScrawlHeight = 78f;
        // Splat throw timeline (seconds): windup -> arm swing -> release -> flight -> impact.
        public const float SplatWindup = 0.24f;
        public const float SplatSwing = 0.14f;
        public const float SplatRelease = 0.38f;
        public const float SplatFlight = 0.28f;
        public const float SplatImpact = 0.66f;
        public const float SplatTotal = 1.06f;
    }

    static class Palette
    {
        // Vivid, clearly different colours - enough for the maximum 24 stickmen.
        private static readonly Color[] BaseColors = new Color[]
        {
            Color.FromArgb(0xE5, 0x39, 0x35), // red
            Color.FromArgb(0xFB, 0x8C, 0x00), // orange
            Color.FromArgb(0xF9, 0xA8, 0x25), // gold
            Color.FromArgb(0x7C, 0xB3, 0x42), // lime
            Color.FromArgb(0x43, 0xA0, 0x47), // green
            Color.FromArgb(0x00, 0x89, 0x7B), // teal
            Color.FromArgb(0x00, 0xAC, 0xC1), // cyan
            Color.FromArgb(0x1E, 0x88, 0xE5), // blue
            Color.FromArgb(0x39, 0x49, 0xAB), // indigo
            Color.FromArgb(0x8E, 0x24, 0xAA), // purple
            Color.FromArgb(0xD8, 0x1B, 0x60), // magenta
            Color.FromArgb(0xFF, 0x70, 0x43), // coral
            Color.FromArgb(0x00, 0xC8, 0x53), // bright green
            Color.FromArgb(0xFF, 0x40, 0x81), // hot pink
            Color.FromArgb(0x00, 0xB8, 0xD4), // bright cyan
            Color.FromArgb(0x7C, 0xD9, 0x57), // yellow-green
            Color.FromArgb(0xFF, 0xC4, 0x00), // amber
            Color.FromArgb(0xFF, 0x7A, 0x90), // rose
            Color.FromArgb(0x9B, 0x6B, 0xE8), // lavender
            Color.FromArgb(0x2F, 0x6B, 0xED), // cobalt
            Color.FromArgb(0x00, 0xB3, 0x94), // emerald
            Color.FromArgb(0xF4, 0x43, 0x36), // vermilion
            Color.FromArgb(0xB5, 0x5C, 0xC8), // orchid
            Color.FromArgb(0x4D, 0xD0, 0xE1)  // aqua
        };

        // Live palette (saturation-adjusted in place once at startup).
        public static readonly Color[] Colors = new Color[BaseColors.Length];

        static Palette()
        {
            Array.Copy(BaseColors, Colors, BaseColors.Length);
        }

        public static void ApplySaturation(int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            float f;
            if (percent <= 70) f = 0.06f + 0.94f * (percent / 70f);
            else f = 1.0f + 0.55f * ((percent - 70f) / 30f);
            for (int i = 0; i < Colors.Length; i++)
            {
                Colors[i] = Saturate(BaseColors[i], f);
            }
        }

        private static Color Saturate(Color c, float factor)
        {
            float lum = 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;
            int r = (int)Math.Round(lum + (c.R - lum) * factor);
            int g = (int)Math.Round(lum + (c.G - lum) * factor);
            int b = (int)Math.Round(lum + (c.B - lum) * factor);
            if (r < 0) r = 0; if (r > 255) r = 255;
            if (g < 0) g = 0; if (g > 255) g = 255;
            if (b < 0) b = 0; if (b > 255) b = 255;
            return Color.FromArgb(c.A, r, g, b);
        }

        public static Color Shade(Color c, float f)
        {
            int r = (int)Math.Round(c.R * f);
            int g = (int)Math.Round(c.G * f);
            int b = (int)Math.Round(c.B * f);
            if (r < 0) r = 0; if (r > 255) r = 255;
            if (g < 0) g = 0; if (g > 255) g = 255;
            if (b < 0) b = 0; if (b > 255) b = 255;
            return Color.FromArgb(c.A, r, g, b);
        }

        // Ink used by a stickman for its own-colour doodles (same hue, a touch deeper).
        public static Color Ink(Color c)
        {
            return Shade(c, 0.88f);
        }

        public static Color Alpha(Color c, int a)
        {
            return Color.FromArgb(a, c.R, c.G, c.B);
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

    // Builds the pen path for a doodle / black scrawl. All points are world coords.
    static class DoodlePath
    {
        public static List<PointF> Build(Shape shape, float cx, float cy, float R, Random rnd, float spacing)
        {
            List<PointF> raw = new List<PointF>();
            float rot = rnd == null ? 0f : (float)(rnd.NextDouble() * 0.50 - 0.25);
            float cosR = (float)Math.Cos(rot);
            float sinR = (float)Math.Sin(rot);

            if (shape == Shape.Zigzag)
            {
                int teeth = 5 + (rnd == null ? 0 : rnd.Next(2));
                float amp = R * 0.62f;
                for (int i = 0; i <= teeth; i++)
                {
                    float u = (float)i / teeth;
                    float x = -R + u * 2f * R + (rnd == null ? 0f : (float)(rnd.NextDouble() * 10.0 - 5.0));
                    float y = (i % 2 == 0 ? amp : -amp) * (0.84f + (rnd == null ? 0.16f : (float)rnd.NextDouble() * 0.32f));
                    if (i == 0 || i == teeth) y *= 0.85f;
                    raw.Add(new PointF(x, y));
                }
            }
            else if (shape == Shape.Spiral)
            {
                int steps = 96;
                float dirSign = (rnd != null && rnd.Next(2) == 0) ? -1f : 1f;
                float start = rnd == null ? 0f : (float)(rnd.NextDouble() * 6.28);
                float total = (float)(Math.PI * 2.0 * (2.0 + (rnd == null ? 0.2 : rnd.NextDouble() * 0.6)));
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float ang = start + dirSign * total * t;
                    float rr = R * (0.10f + 0.90f * t);
                    raw.Add(new PointF((float)Math.Cos(ang) * rr, (float)Math.Sin(ang) * rr));
                }
            }
            else if (shape == Shape.Circle)
            {
                int steps = 68;
                float start = rnd == null ? 0f : (float)(rnd.NextDouble() * 6.28);
                float turns = 1.12f;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float ang = start + t * (float)(Math.PI * 2.0 * turns);
                    float rr = R * (0.96f + 0.07f * (float)Math.Sin(ang * 2.0 + 0.7f));
                    raw.Add(new PointF((float)Math.Cos(ang) * rr, (float)Math.Sin(ang) * rr * 0.94f));
                }
            }
            else if (shape == Shape.Star)
            {
                float start = -(float)(Math.PI / 2.0) + (rnd == null ? 0f : (float)(rnd.NextDouble() * 0.3 - 0.15));
                int points = 5;
                for (int i = 0; i <= points * 2; i++)
                {
                    float ang = start + (float)(Math.PI * i / points);
                    float rr = (i % 2 == 0) ? R : R * 0.42f;
                    rr *= 0.94f + (rnd == null ? 0.06f : (float)rnd.NextDouble() * 0.12f);
                    raw.Add(new PointF((float)Math.Cos(ang) * rr, (float)Math.Sin(ang) * rr));
                }
            }
            else if (shape == Shape.Scribble)
            {
                float p1 = rnd == null ? 0.3f : (float)(rnd.NextDouble() * 6.28);
                float p2 = rnd == null ? 1.1f : (float)(rnd.NextDouble() * 6.28);
                float p3 = rnd == null ? 2.2f : (float)(rnd.NextDouble() * 6.28);
                int steps = 112;
                float total = (float)(Math.PI * 2.0 * (1.0 + (rnd == null ? 0.15 : rnd.NextDouble() * 0.35)));
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps * total;
                    float x = (float)Math.Sin(3.0 * t + p1) * R * 0.92f + (float)Math.Sin(7.0 * t + p3) * R * 0.10f;
                    float y = (float)Math.Sin(4.0 * t + p2) * R * 0.74f + (float)Math.Cos(5.0 * t + p1) * R * 0.10f;
                    raw.Add(new PointF(x, y));
                }
            }
            else if (shape == Shape.ScrawlZig)
            {
                int strokes = 5 + (rnd == null ? 1 : rnd.Next(2));
                for (int i = 0; i <= strokes; i++)
                {
                    float u = (float)i / strokes;
                    float x = -R + u * 2f * R + (rnd == null ? 0f : (float)(rnd.NextDouble() * 12.0 - 6.0));
                    float y = (i % 2 == 0 ? -0.60f : 0.64f) * R * (0.82f + (rnd == null ? 0.18f : (float)rnd.NextDouble() * 0.36f));
                    raw.Add(new PointF(x, y));
                }
                raw.Add(new PointF(-R * 0.70f, R * 0.72f));
                raw.Add(new PointF(R * 0.76f, -R * 0.74f));
            }
            else // Shape.ScrawlKnot
            {
                int steps = 104;
                float p1 = rnd == null ? 0.3f : (float)(rnd.NextDouble() * 6.28);
                float p2 = rnd == null ? 1.1f : (float)(rnd.NextDouble() * 6.28);
                float total = (float)(Math.PI * 2.0 * (1.45 + (rnd == null ? 0.2 : rnd.NextDouble() * 0.4)));
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps * total;
                    float x = (float)Math.Sin(4.0 * t + p1) * R * 0.90f + (float)Math.Sin(9.0 * t + p2) * R * 0.12f;
                    float y = (float)Math.Sin(5.0 * t + p2) * R * 0.68f + (float)Math.Sin(11.0 * t + p1) * R * 0.10f;
                    raw.Add(new PointF(x, y));
                }
            }

            List<PointF> pts = new List<PointF>();
            for (int i = 0; i < raw.Count; i++)
            {
                float x = raw[i].X;
                float y = raw[i].Y;
                float rx = x * cosR - y * sinR;
                float ry = x * sinR + y * cosR;
                pts.Add(new PointF(cx + rx, cy + ry));
            }
            return Densify(pts, Math.Max(2.0f, spacing));
        }

        private static List<PointF> Densify(List<PointF> pts, float spacing)
        {
            List<PointF> res = new List<PointF>();
            if (pts == null || pts.Count == 0) return res;
            res.Add(pts[0]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                PointF a = pts[i];
                PointF b = pts[i + 1];
                float dx = b.X - a.X;
                float dy = b.Y - a.Y;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 0.001f) continue;
                int n = (int)Math.Ceiling(len / spacing);
                if (n < 1) n = 1;
                for (int k = 1; k <= n; k++)
                {
                    float u = k / (float)n;
                    res.Add(new PointF(a.X + dx * u, a.Y + dy * u));
                }
            }
            return res;
        }

        public static PointF PointAt(List<PointF> pts, float progress)
        {
            if (pts == null || pts.Count == 0) return new PointF(0f, 0f);
            if (pts.Count == 1) return pts[0];
            float max = pts.Count - 1;
            if (progress <= 0f) return pts[0];
            if (progress >= max) return pts[pts.Count - 1];
            int i = (int)progress;
            float u = progress - i;
            PointF a = pts[i];
            PointF b = pts[i + 1];
            return new PointF(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u);
        }

        // Draw the already-revealed part [from, to] (progress is in point-index units).
        public static void DrawRange(Graphics g, List<PointF> pts, float from, float to, Pen pen)
        {
            if (pts == null || pts.Count < 2) return;
            float max = pts.Count - 1;
            if (from < 0f) from = 0f;
            if (to > max) to = max;
            if (to <= from) return;
            int i0 = (int)Math.Floor(from);
            int i1 = (int)Math.Ceiling(to);
            if (i1 > (int)max) i1 = (int)max;
            for (int i = i0; i < i1; i++)
            {
                float a = Math.Max(from, i);
                float b = Math.Min(to, i + 1);
                if (b <= a) continue;
                float ua = a - i;
                float ub = b - i;
                PointF p1 = new PointF(pts[i].X + (pts[i + 1].X - pts[i].X) * ua, pts[i].Y + (pts[i + 1].Y - pts[i].Y) * ua);
                PointF p2 = new PointF(pts[i].X + (pts[i + 1].X - pts[i].X) * ub, pts[i].Y + (pts[i + 1].Y - pts[i].Y) * ub);
                g.DrawLine(pen, p1, p2);
            }
        }

        public static void DrawAll(Graphics g, List<PointF> pts, Pen pen)
        {
            if (pts == null || pts.Count < 2) return;
            g.DrawLines(pen, pts.ToArray());
        }
    }

    static class PaintFx
    {
        // A paint splat: irregular main blob + satellites + droplets + soft highlight.
        public static void DrawSplat(Graphics g, float cx, float cy, float R, Color col, int seed)
        {
            Random r = new Random(seed);
            int n = 26;
            PointF[] pts = new PointF[n];
            float phase = (float)(r.NextDouble() * 6.28);
            float a1 = 0.10f + (float)r.NextDouble() * 0.10f;
            float a2 = 0.05f + (float)r.NextDouble() * 0.07f;
            float a3 = 0.04f + (float)r.NextDouble() * 0.05f;
            for (int i = 0; i < n; i++)
            {
                double th = i * Math.PI * 2.0 / n;
                float rr = R * (0.86f
                    + a1 * (float)Math.Sin(3.0 * th + phase)
                    + a2 * (float)Math.Sin(7.0 * th + phase * 1.7f)
                    + a3 * (float)Math.Sin(11.0 * th + phase * 2.3f));
                pts[i] = new PointF(cx + (float)Math.Cos(th) * rr, cy + (float)Math.Sin(th) * rr);
            }
            using (GraphicsPath main = new GraphicsPath())
            {
                main.AddClosedCurve(pts, 0.55f);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(210, col.R, col.G, col.B)))
                {
                    g.FillPath(b, main);
                }
            }
            // lighter inner pool
            using (GraphicsPath inner = new GraphicsPath())
            {
                PointF[] ip = new PointF[n];
                for (int i = 0; i < n; i++)
                {
                    double th = i * Math.PI * 2.0 / n;
                    float rr = R * 0.55f * (0.86f
                        + a1 * (float)Math.Sin(3.0 * th + phase + 1.1f)
                        + a2 * (float)Math.Sin(7.0 * th + phase * 1.7f));
                    ip[i] = new PointF(cx - R * 0.08f + (float)Math.Cos(th) * rr, cy - R * 0.10f + (float)Math.Sin(th) * rr);
                }
                inner.AddClosedCurve(ip, 0.55f);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(48, 255, 255, 255)))
                {
                    g.FillPath(b, inner);
                }
            }
            // satellite blobs
            int sats = 3 + r.Next(3);
            for (int i = 0; i < sats; i++)
            {
                double ang = r.NextDouble() * Math.PI * 2.0;
                float dist = R * (1.02f + (float)r.NextDouble() * 0.42f);
                float sr = R * (0.13f + (float)r.NextDouble() * 0.16f);
                float sx = cx + (float)Math.Cos(ang) * dist;
                float sy = cy + (float)Math.Sin(ang) * dist;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(196, col.R, col.G, col.B)))
                {
                    g.FillEllipse(b, sx - sr, sy - sr * 0.86f, sr * 2f, sr * 1.72f);
                }
            }
            // flung droplets
            int drops = 12 + r.Next(10);
            for (int i = 0; i < drops; i++)
            {
                double ang = r.NextDouble() * Math.PI * 2.0;
                float dist = R * (1.18f + (float)r.NextDouble() * 1.45f);
                float dr = R * (0.045f + (float)r.NextDouble() * 0.075f);
                if (dr < 1.8f) dr = 1.8f;
                float el = 1.0f + (float)r.NextDouble() * 1.5f;
                float dx = cx + (float)Math.Cos(ang) * dist;
                float dy = cy + (float)Math.Sin(ang) * dist;
                GraphicsState st = g.Save();
                g.TranslateTransform(dx, dy);
                g.RotateTransform((float)(ang * 180.0 / Math.PI));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(204, col.R, col.G, col.B)))
                {
                    g.FillEllipse(b, -dr * el, -dr, dr * 2f * el, dr * 2f);
                }
                g.Restore(st);
            }
            // highlight
            using (SolidBrush hl = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
            {
                g.FillEllipse(hl, cx - R * 0.48f, cy - R * 0.56f, R * 0.64f, R * 0.38f);
            }
        }

        // A small wet paint blob (held in the hand, or flying through the air).
        public static void DrawPaintBlob(Graphics g, float x, float y, float r, Color col, int alpha)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, col.R, col.G, col.B)))
            {
                g.FillEllipse(b, x - r, y - r, r * 2f, r * 2f);
                g.FillEllipse(b, x - r * 0.86f, y - r * 1.14f, r * 1.5f, r * 1.5f);
                g.FillEllipse(b, x - r * 0.14f, y - r * 0.74f, r * 1.7f, r * 1.6f);
            }
            using (SolidBrush hl = new SolidBrush(Color.FromArgb(76, 255, 255, 255)))
            {
                g.FillEllipse(hl, x - r * 0.48f, y - r * 0.58f, r * 0.58f, r * 0.40f);
            }
        }
    }

    // =====================================================================
    //  Torn-screen artwork: the hole left in the desktop and the chunk
    //  (a real bitmap of the removed desktop content) that is carried off.
    // =====================================================================
    static class TearArt
    {
        private static PointF[] Jagged(float x, float y, float w, float h, float grow, float jitter, int seed, int segs)
        {
            Random r = new Random(seed);
            List<PointF> pts = new List<PointF>();
            for (int s = 0; s < 4; s++)
            {
                for (int i = 0; i < segs; i++)
                {
                    float u = i / (float)segs;
                    float px, py, nx, ny;
                    if (s == 0) { px = x - grow + (w + 2f * grow) * u; py = y - grow; nx = 0f; ny = -1f; }
                    else if (s == 1) { px = x + w + grow; py = y - grow + (h + 2f * grow) * u; nx = 1f; ny = 0f; }
                    else if (s == 2) { px = x + w + grow - (w + 2f * grow) * u; py = y + h + grow; nx = 0f; ny = 1f; }
                    else { px = x - grow; py = y + h + grow - (h + 2f * grow) * u; nx = -1f; ny = 0f; }
                    float j = (float)(r.NextDouble() * 2.0 - 1.0) * jitter;
                    pts.Add(new PointF(px + nx * j, py + ny * j));
                }
            }
            return pts.ToArray();
        }

        // Draws the hole into the desktop backdrop: a ragged pale paper rim
        // around a dark void, so it reads as a torn-out chunk (not a black overlay).
        public static void DrawHole(Graphics g, float x, float y, float w, float h, int seed)
        {
            PointF[] outer = Jagged(x, y, w, h, 1.6f, 3.4f, seed, 10);
            using (SolidBrush wb = new SolidBrush(Color.FromArgb(250, 248, 244, 235)))
            {
                g.FillPolygon(wb, outer);
            }
            float inset = 5.5f;
            PointF[] inner = Jagged(x + inset, y + inset, w - inset * 2f, h - inset * 2f, 0f, 2.8f, seed + 91, 9);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddPolygon(inner);
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new RectangleF(x, y, w, h),
                    Color.FromArgb(255, 11, 14, 24), Color.FromArgb(255, 44, 53, 78), 58f))
                {
                    g.FillPath(lb, p);
                }
            }
            using (Pen lip = new Pen(Color.FromArgb(120, 0, 0, 0), 2.4f))
            {
                g.DrawPolygon(lip, inner);
            }
            // faint dust specks deep inside the void
            Random rv = new Random(seed + 33);
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(74, 158, 180, 224)))
            {
                for (int i = 0; i < 18; i++)
                {
                    float fx = x + 14f + (float)rv.NextDouble() * (w - 28f);
                    float fy = y + 14f + (float)rv.NextDouble() * (h - 28f);
                    float fr = 0.8f + (float)rv.NextDouble() * 1.5f;
                    g.FillEllipse(sb, fx - fr, fy - fr, fr * 2f, fr * 2f);
                }
            }
            Random r = new Random(seed + 17);
            using (SolidBrush fb = new SolidBrush(Color.FromArgb(230, 250, 248, 241)))
            {
                for (int i = 0; i < 7; i++)
                {
                    float t = (float)r.NextDouble();
                    float fx = x + w * t;
                    float fy = (r.Next(2) == 0) ? y - 1f : y + h + 1f;
                    float fr = 1.6f + (float)r.NextDouble() * 2.0f;
                    g.FillEllipse(fb, fx - fr, fy - fr, fr * 2f, fr * 2f);
                }
            }
        }

        // Draws the torn chunk (captured desktop content) with a ragged pale
        // paper border and a soft shadow; angleDeg may tilt it slightly.
        public static void DrawPiece(Graphics g, Bitmap piece, float x, float y, float angleDeg, int seed)
        {
            if (piece == null) return;
            float w = piece.Width;
            float h = piece.Height;
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(x + w * 0.5f, y + h * 0.5f);
                g.RotateTransform(angleDeg);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                PointF[] shadow = Jagged(-w * 0.5f + 3f, -h * 0.5f + 7f, w, h, 5.5f, 4.0f, seed + 3, 10);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(46, 12, 16, 26)))
                {
                    g.FillPolygon(sb, shadow);
                }
                PointF[] back = Jagged(-w * 0.5f, -h * 0.5f, w, h, 4.5f, 3.4f, seed + 11, 10);
                using (SolidBrush wb = new SolidBrush(Color.FromArgb(252, 249, 246, 238)))
                {
                    g.FillPolygon(wb, back);
                }
                RectangleF dst = new RectangleF(-w * 0.5f, -h * 0.5f, w, h);
                RectangleF src = new RectangleF(0f, 0f, w, h);
                g.DrawImage(piece, dst, src, GraphicsUnit.Pixel);
            }
            finally
            {
                g.Restore(st);
            }
        }
    }

    // A stickman waiting just outside an edge before walking / climbing in.
    class Arrival
    {
        public float Due;
        public int Color;
        public int Edge;            // 0 = left, 1 = right, 2 = top, 3 = bottom
        public float TargetX, TargetY, Speed, Scale, Seed;
    }

    // 2-4 stickmen cooperating to tear a chunk of the screen off and carry it away.
    class RemovalGroup
    {
        public int State;           // 0 = gather, 1 = grip, 2 = lift, 3 = carry
        public float Time;
        public float GatherDur;
        public float GripDur;
        public float LiftDur;
        public float HomeX, HomeY, Width, Height;   // where the chunk was torn from
        public float LiftH;
        public int ExitDir;                         // -1 left, +1 right
        public float CarrySpeed;
        public float Travel;
        public float PieceX, PieceY, PieceAngle;    // current chunk position
        public int Seed;
        public float SyncPhase;
        public List<Stickman> Members = new List<Stickman>();
        public List<PointF> Starts = new List<PointF>();
        public List<float> RelX = new List<float>();
        public List<float> StandY = new List<float>();
        public List<float> Dist = new List<float>();
        public Bitmap Piece;
        public bool HoleCut;
        public bool Finished;
    }

    class Stickman
    {
        public float X, Y;              // feet position; Y is the invisible ground line
        public int Dir;                 // +1 right, -1 left
        public float Scale;
        public Color Color;
        public float Seed;
        public float PrankCooldown;

        public Act Act;
        public float ActTime;
        public float ActDuration;

        // walk / run / panic
        public float WalkPhase;
        public float Speed;
        public bool Running;

        // jump
        public float JumpT;
        public float JumpHeight;
        public float JumpDuration;
        public float JumpVX;

        // doodle / black scrawl
        public Shape ShapeKind;
        public PointF DoodleCenter;
        public float DoodleRadius;
        public float BaseX;
        public List<PointF> Path;
        public float PenProgress;
        public float PenSpeed;
        public float PenFinishTime;
        public Color PenColor;
        public float PenWidth;
        public bool IsScrawl;

        // splat
        public PointF SplatTarget;
        public Color SplatColor;
        public float SplatRadius;
        public int SplatSeed;
        public bool SplatDone;

        // panic
        public float PanicSpeed;
        public bool Hidden;

        // entering from the four screen edges
        public bool Climbing;
        public float EnterFromX, EnterFromY, EnterToX, EnterToY;
        public float EnterDistance;
        public float EnterDur;
        public float EnterSpeed;

        // cooperative screen-tearing
        public RemovalGroup Group;
        public float CarryHandX, CarryHandY;
        public bool CarryMoving;
        public float CarryArmAmount;   // 0 = walking arms, 1 = both hands holding the chunk
        public float CarryStride;      // 0 = planted stance, 1 = full walking stride
        public bool Gone;

        // ---- buffered locomotion: accelerate / decelerate / turn smoothly ----
        public float SpeedCur;         // current forward speed (px/s, always >= 0)
        public bool Stopping;          // easing to a halt before the next action
        public float StopStart;
        public bool Turning;
        public float TurnT;
        public float TurnDur;
        public int TurnDir;
        public float GaitStride;       // shared carry step length (keeps a team in step)

        // ---- pose cross-fade between actions ----
        public Pose LastPose;
        public Pose TransFrom;
        public float TransT;
        public float TransDur;
        public int PoseKey;
    }

    // =====================================================================
    //  Synthetic light "desktop" used by /shot and by the tiny /p preview.
    //  Everything is drawn in 1440x860 design coordinates and scaled to fit.
    // =====================================================================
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

    // =====================================================================
    //  Pose: every joint of one figure for a single frame.  The scene keeps
    //  the last rendered pose so a new action can cross-fade in instead of
    //  snapping.  All coordinates are world pixels.
    // =====================================================================
    sealed class Pose
    {
        public PointF Hip, Sh, Chest, Head;
        public PointF ShA, ShB, ElbowA, ElbowB, HandA, HandB;
        public PointF KneeA, KneeB, FootA, FootB;
        public PointF Pen, BlobPos;
        public float BlobR;
        public float Hop;       // height above the ground line (drives the shadow)
        public float Crouch;    // 0..1 compression (shadow spreads)
        public bool HasPen, BlobInHand, BlobFlying, GripHands, Exclaim, SpeedLines;

        private static PointF Mix(PointF a, PointF b, float t)
        {
            return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        public static Pose Lerp(Pose a, Pose b, float t)
        {
            Pose p = new Pose();
            p.Hip = Mix(a.Hip, b.Hip, t);
            p.Sh = Mix(a.Sh, b.Sh, t);
            p.Chest = Mix(a.Chest, b.Chest, t);
            p.Head = Mix(a.Head, b.Head, t);
            p.ShA = Mix(a.ShA, b.ShA, t);
            p.ShB = Mix(a.ShB, b.ShB, t);
            p.ElbowA = Mix(a.ElbowA, b.ElbowA, t);
            p.ElbowB = Mix(a.ElbowB, b.ElbowB, t);
            p.HandA = Mix(a.HandA, b.HandA, t);
            p.HandB = Mix(a.HandB, b.HandB, t);
            p.KneeA = Mix(a.KneeA, b.KneeA, t);
            p.KneeB = Mix(a.KneeB, b.KneeB, t);
            p.FootA = Mix(a.FootA, b.FootA, t);
            p.FootB = Mix(a.FootB, b.FootB, t);
            p.Pen = (b.HasPen && !a.HasPen) ? b.Pen : Mix(a.Pen, b.Pen, t);
            bool bBlob = b.BlobInHand || b.BlobFlying;
            bool aBlob = a.BlobInHand || a.BlobFlying;
            p.BlobPos = (bBlob && !aBlob) ? b.BlobPos : Mix(a.BlobPos, b.BlobPos, t);
            p.BlobR = (bBlob && !aBlob) ? b.BlobR : a.BlobR + (b.BlobR - a.BlobR) * t;
            p.Hop = a.Hop + (b.Hop - a.Hop) * t;
            p.Crouch = a.Crouch + (b.Crouch - a.Crouch) * t;
            p.HasPen = b.HasPen;
            p.BlobInHand = b.BlobInHand;
            p.BlobFlying = b.BlobFlying;
            p.GripHands = b.GripHands;
            p.Exclaim = b.Exclaim;
            p.SpeedLines = b.SpeedLines;
            return p;
        }
    }

    // =====================================================================
    //  Draws one stickman: a plain circle head (no face at all), spine /
    //  chest / shoulder bar, two arms (shoulder-elbow-wrist) and two legs
    //  (hip-knee-ankle).  Every chain uses two-bone IK with a hard reach
    //  clamp so proportions never stretch.  Ink is a pressure-varied
    //  round-capped stroke with a soft dark under-stroke (never a white
    //  outline).  Gait, jump phases and carry pose all live in ComputePose.
    // =====================================================================
    static class StickFigure
    {
        private const float LegLen = 46f;
        private const float Torso = 40f;
        private const float ArmLen = 50f;
        private const float HeadR = 16f;
        private const float BaseLineW = 6.4f;

        private static PointF ArmPoint(PointF shoulder, float angle, float len)
        {
            return new PointF(shoulder.X + (float)Math.Sin(angle) * len, shoulder.Y + (float)Math.Cos(angle) * len);
        }

        private static PointF Mid(PointF a, PointF b)
        {
            return new PointF((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        }

        // Clamp a limb target into reach: a chain can never be pulled longer
        // than its two segments.
        private static PointF ClampReach(PointF root, PointF target, float maxLen)
        {
            float dx = target.X - root.X;
            float dy = target.Y - root.Y;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d <= maxLen || d < 0.0001f) return target;
            float k = maxLen / d;
            return new PointF(root.X + dx * k, root.Y + dy * k);
        }

        // Two-bone IK.  Returns the middle joint, always exactly seg from the
        // root; bendDir > 0 pushes the joint toward the facing direction.
        private static PointF SolveJoint(PointF root, PointF target, float seg, float bendDir)
        {
            float dx = target.X - root.X;
            float dy = target.Y - root.Y;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d < 0.0001f) return new PointF(root.X + bendDir * seg * 0.25f, root.Y + seg * 0.9f);
            float ux = dx / d;
            float uy = dy / d;
            float reach = seg * 2f;
            if (d > reach - 0.02f) d = reach - 0.02f;
            float half = d * 0.5f;
            float h = (float)Math.Sqrt(Math.Max(0f, seg * seg - half * half));
            return new PointF(root.X + ux * half + uy * bendDir * h, root.Y + uy * half - ux * bendDir * h);
        }

        // Foot offset relative to the body for a gait phase.  With gaitT = 1
        // the stance foot moves backwards at exactly body speed, so it stays
        // planted on the ground (no skating).  With gaitT = 0 it falls back to
        // the simple pendulum swing of the original stickmen.
        private static void GaitFoot(float phase, float stride, float liftStep, float gaitT, out float rel, out float lift)
        {
            float u = phase / (float)(Math.PI * 2.0);
            u = u - (float)Math.Floor(u);
            float pRel, pLift;
            if (u < 0.5f)
            {
                // stance: linear from +stride (contact) to -stride (toe off)
                pRel = stride * (1f - 4f * u);
                pLift = 0f;
            }
            else
            {
                // swing: eased forward, with a sine lift arc
                float s = (u - 0.5f) * 2f;
                pRel = -stride + 2f * stride * Geo.Smooth(s);
                pLift = liftStep * (float)Math.Sin(Math.PI * s);
            }
            float sRel = (float)Math.Cos(phase) * stride;
            float sLift = Math.Max(0f, -(float)Math.Sin(phase)) * liftStep;
            rel = sRel + (pRel - sRel) * gaitT;
            lift = sLift + (pLift - sLift) * gaitT;
        }

        private static PointF Mix(PointF a, PointF b, float t)
        {
            return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        public static Pose ComputePose(Stickman m)
        {
            Pose p = new Pose();
            float s = m.Scale;
            float dir = m.Dir >= 0 ? 1f : -1f;
            float legLen = LegLen * s;
            float torso = Torso * s;
            float armLen = ArmLen * s;
            float armSeg = armLen * 0.5f;
            float headR = HeadR * s;
            float bx = m.X;
            float hop = 0f;
            float crouch = 0f;
            float gaitT = Cfg.GaitT;
            bool climbPose = false;
            bool explicitKnees = false;

            PointF hip = new PointF();
            PointF sh = new PointF();
            PointF head = new PointF();
            PointF footA = new PointF(), footB = new PointF();
            PointF kneeA = new PointF(), kneeB = new PointF();
            PointF elbowA = new PointF(), elbowB = new PointF();
            PointF handA = new PointF(), handB = new PointF();
            bool hasElbowA = false, hasElbowB = false;
            float lean = 0f;
            bool exclaim = false, speedLines = false, hasPen = false;
            bool blobInHand = false, blobFlying = false;
            PointF pen = new PointF();
            PointF blobPos = new PointF();
            float blobR = 0f;
            bool gripHands = false;

            bool walkAct = (m.Act == Act.Walk) || (m.Act == Act.Exit) || (m.Act == Act.Enter && !m.Climbing);

            if (walkAct)
            {
                // ---- walk / run / walking in from the left or right edge ----
                // Planted-foot gait, weight shift, pelvis sway, shoulder-hip
                // counter rotation, forward lean and arm swing all scale with
                // the gait setting (0 = simple mechanical pendulum, 100 = full).
                float ph = m.WalkPhase;
                bool run = (m.Act == Act.Walk) && m.Running;
                float stride = (run ? 19.5f : 16f) * s;
                float step = (run ? 12f : 8f) * s;
                float relA, liftA, relB, liftB;
                GaitFoot(ph, stride, step, gaitT, out relA, out liftA);
                GaitFoot(ph + (float)Math.PI, stride, step, gaitT, out relB, out liftB);

                float hipBase = run ? 0.90f : 0.925f;
                float bobAmp = (run ? 2.6f : 1.9f) * s * gaitT;
                float bob = (float)Math.Sin(ph) * bobAmp;
                float hipY = m.Y - legLen * hipBase - bob;
                float hipSway = (float)Math.Cos(ph) * 1.25f * s * gaitT;
                hip = new PointF(bx + dir * ((run ? 2.4f : 1.6f) * s + hipSway), hipY);
                footA = new PointF(bx + dir * relA, m.Y - liftA);
                footB = new PointF(bx + dir * relB, m.Y - liftB);

                float shoulderCounter = -(float)Math.Cos(ph) * 1.6f * s * gaitT;
                lean = dir * ((run ? 4.5f : 2.0f) + (run ? 4.5f : 2.5f) * gaitT) * s;
                float torsoLen = torso * (run ? 0.95f : 0.98f);
                sh = new PointF(hip.X + dir * lean + shoulderCounter, hip.Y - torsoLen);
                head = new PointF(sh.X + dir * lean * 0.35f, sh.Y - headR + 1.5f * s);

                // arms swing opposite the same-side leg: A leg forward at
                // ph = 0 means arm A is back and arm B is forward.
                float amp = (run ? 0.55f : 0.42f) + (run ? 0.40f : 0.16f) * gaitT;
                float bend = (run ? 0.16f : 0.07f) + ((run ? 0.80f : 0.38f) - (run ? 0.16f : 0.07f)) * gaitT;
                float sw = (float)Math.Cos(ph);
                float thA = -dir * sw * amp;
                float thB = dir * sw * amp;
                PointF shA0 = new PointF(sh.X + dir * 3.0f * s, sh.Y - 1.0f * s);
                PointF shB0 = new PointF(sh.X - dir * 3.0f * s, sh.Y - 1.0f * s);
                elbowA = ArmPoint(shA0, thA, armSeg);
                handA = ArmPoint(elbowA, thA + dir * bend, armSeg);
                elbowB = ArmPoint(shB0, thB, armSeg);
                handB = ArmPoint(elbowB, thB + dir * bend, armSeg);
                hasElbowA = true;
                hasElbowB = true;
            }
            else if (m.Act == Act.Jump)
            {
                // ---- jump: crouch -> extend -> airborne tuck -> land -> rebound ----
                float t = Geo.Clamp(m.JumpT, 0f, 1f);
                float u = Geo.Clamp((t - 0.28f) / 0.54f, 0f, 1f);
                float airBlend = Geo.Smooth(Geo.Clamp((t - 0.25f) / 0.07f, 0f, 1f))
                               * (1f - Geo.Smooth(Geo.Clamp((t - 0.78f) / 0.07f, 0f, 1f)));
                float prep = Geo.Smooth(Geo.Clamp(t / 0.16f, 0f, 1f))
                           * (1f - Geo.Smooth(Geo.Clamp((t - 0.16f) / 0.09f, 0f, 1f)));
                float land = Geo.Smooth(Geo.Clamp((t - 0.82f) / 0.07f, 0f, 1f))
                           * (1f - Geo.Smooth(Geo.Clamp((t - 0.90f) / 0.10f, 0f, 1f)));
                crouch = Math.Max(prep * 0.9f, land);
                float tuck = airBlend * (float)Math.Sin(Math.PI * u);
                hop = 4f * m.JumpHeight * u * (1f - u);

                float hipY = m.Y - hop - legLen * (0.93f - 0.17f * crouch);
                hip = new PointF(bx + dir * (1.0f + 1.5f * crouch) * s, hipY);
                lean = dir * (3.5f + 5.0f * crouch + 1.5f * airBlend) * s;
                float torsoLen = torso * (1f - 0.07f * crouch - 0.02f * airBlend);
                sh = new PointF(hip.X + dir * lean, hip.Y - torsoLen);
                head = new PointF(sh.X + dir * lean * 0.35f, sh.Y - headR + 1.5f * s);

                // planted ground feet (for crouch, landing and recovery)
                PointF gFootA = ClampReach(hip, new PointF(bx + dir * 9f * s, m.Y), legLen * 0.985f);
                PointF gFootB = ClampReach(hip, new PointF(bx - dir * 8f * s, m.Y), legLen * 0.985f);
                PointF gKneeA = SolveJoint(hip, gFootA, legLen * 0.5f, dir);
                PointF gKneeB = SolveJoint(hip, gFootB, legLen * 0.5f, dir);

                // airborne legs: thigh / shin angles measured from vertical
                const float Deg = 0.017453292f;
                float thighA = (6f + 32f * tuck) * Deg;
                float shinA = (4f - 22f * tuck) * Deg;
                float thighB = (-4f - 8f * tuck) * Deg;
                float shinB = (-2f - 38f * tuck) * Deg;
                PointF aKneeA = new PointF(hip.X + dir * (float)Math.Sin(thighA) * legLen * 0.5f,
                                           hip.Y + (float)Math.Cos(thighA) * legLen * 0.5f);
                PointF aFootA = new PointF(aKneeA.X + dir * (float)Math.Sin(shinA) * legLen * 0.5f,
                                           aKneeA.Y + (float)Math.Cos(shinA) * legLen * 0.5f);
                PointF aKneeB = new PointF(hip.X + dir * (float)Math.Sin(thighB) * legLen * 0.5f,
                                           hip.Y + (float)Math.Cos(thighB) * legLen * 0.5f);
                PointF aFootB = new PointF(aKneeB.X + dir * (float)Math.Sin(shinB) * legLen * 0.5f,
                                           aKneeB.Y + (float)Math.Cos(shinB) * legLen * 0.5f);

                footA = Mix(gFootA, aFootA, airBlend);
                footB = Mix(gFootB, aFootB, airBlend);
                kneeA = Mix(gKneeA, aKneeA, airBlend);
                kneeB = Mix(gKneeB, aKneeB, airBlend);
                explicitKnees = true;

                // arms: ready -> swing back in the crouch -> V overhead in the
                // air -> out for balance on landing -> ready again.
                float aX = 0.30f, aY = 0.66f, bX = -0.30f, bY = 0.66f;
                aX = Geo.Lerp(aX, -0.42f, prep);
                aY = Geo.Lerp(aY, 0.60f, prep);
                bX = Geo.Lerp(bX, 0.12f, prep);
                bY = Geo.Lerp(bY, 0.76f, prep);
                aX = Geo.Lerp(aX, 0.50f, airBlend);
                aY = Geo.Lerp(aY, -0.72f, airBlend);
                bX = Geo.Lerp(bX, -0.54f, airBlend);
                bY = Geo.Lerp(bY, -0.68f, airBlend);
                aX = Geo.Lerp(aX, 0.68f, land);
                aY = Geo.Lerp(aY, 0.16f, land);
                bX = Geo.Lerp(bX, -0.66f, land);
                bY = Geo.Lerp(bY, 0.20f, land);
                handA = new PointF(sh.X + dir * aX * armLen, sh.Y + aY * armLen);
                handB = new PointF(sh.X + dir * bX * armLen, sh.Y + bY * armLen);
            }
            else if (m.Act == Act.Doodle || m.Act == Act.Scrawl)
            {
                // ---- colour doodle / thick black scrawl ----
                bool scrawl = m.Act == Act.Scrawl;
                if (m.Path != null && m.Path.Count > 0) pen = DoodlePath.PointAt(m.Path, m.PenProgress);
                else pen = new PointF(m.X + dir * 40f * s, m.Y - 92f * s);
                hasPen = true;
                bx = m.BaseX + Cfg.Tracking * (pen.X - m.DoodleCenter.X);
                float ph = m.ActTime * (scrawl ? 13f : 7.5f) + m.Seed * 2f;
                float liftA = Math.Max(0f, -(float)Math.Sin(ph)) * 3f * s;
                float liftB = Math.Max(0f, (float)Math.Sin(ph)) * 3f * s;
                float wob = (float)Math.Sin(ph) * 2.5f * s;
                footA = new PointF(bx - dir * 7.5f * s + wob, m.Y - liftA);
                footB = new PointF(bx + dir * 8.5f * s - wob, m.Y - liftB);
                float hipY = m.Y - legLen * (scrawl ? 0.88f : 0.93f);
                hip = new PointF(bx + dir * (scrawl ? 2f : 1f) * s, hipY);
                float reach = pen.X - bx;
                float leanX = Geo.Clamp(reach * 0.14f, -11f * s, 11f * s) + dir * (scrawl ? 4f : 2f) * s;
                sh = new PointF(hip.X + leanX, hip.Y - torso * (scrawl ? 0.93f : 0.97f));
                head = new PointF(sh.X + leanX * 0.35f, sh.Y - headR + 1.5f * s);
                handA = pen;
                if (scrawl)
                {
                    // free arm raised and bent while scribbling hard
                    float w = (float)Math.Sin(m.ActTime * 17f + m.Seed);
                    float thB = -dir * (1.78f + 0.12f * w);
                    PointF shB0 = new PointF(sh.X - dir * 3.0f * s, sh.Y - 1.0f * s);
                    elbowB = ArmPoint(shB0, thB, armSeg);
                    handB = ArmPoint(elbowB, thB - dir * 0.55f, armSeg);
                    hasElbowB = true;
                }
                else
                {
                    // free arm held out for balance while drawing
                    float thB = -dir * 0.82f;
                    PointF shB0 = new PointF(sh.X - dir * 3.0f * s, sh.Y - 1.0f * s);
                    elbowB = ArmPoint(shB0, thB, armSeg);
                    handB = ArmPoint(elbowB, thB + dir * 0.62f, armSeg);
                    hasElbowB = true;
                }
            }
            else if (m.Act == Act.Enter)
            {
                // ---- climbing in from the top / bottom edge ----
                float ph = m.WalkPhase;
                float sway = (float)Math.Sin(ph) * 2.4f * s;
                float hipY = m.Y - legLen * 0.86f;
                hip = new PointF(bx + sway, hipY);
                footA = new PointF(bx - 9f * s + sway + (float)Math.Sin(ph) * 5.5f * s,
                                   m.Y - Math.Max(0f, (float)Math.Sin(ph)) * 9f * s);
                footB = new PointF(bx + 9f * s + sway - (float)Math.Sin(ph) * 5.5f * s,
                                   m.Y - Math.Max(0f, -(float)Math.Sin(ph)) * 9f * s);
                lean = 2.0f * s;
                sh = new PointF(hip.X + dir * lean, hip.Y - torso * 0.95f);
                head = new PointF(sh.X + dir * lean * 0.35f, sh.Y - headR + 1.5f * s);
                float sp = (float)Math.Sin(ph);
                handA = new PointF(sh.X - armLen * 0.32f + sp * 4f * s, sh.Y - armLen * (0.62f + 0.30f * sp));
                handB = new PointF(sh.X + armLen * 0.36f - sp * 4f * s, sh.Y - armLen * (0.62f - 0.30f * sp));
                climbPose = true;
            }
            else if (m.Act == Act.Splat)
            {
                // ---- windup -> arm swing -> release -> flight -> follow through ----
                float t = m.ActTime;
                float lunge = Geo.Smooth(Geo.Clamp((t - (Cfg.SplatWindup - 0.04f)) / 0.22f, 0f, 1f));
                float baseY2 = m.Y - Math.Abs((float)Math.Sin(t * 9f + m.Seed)) * 2f * s;
                float hipY = baseY2 - legLen * 0.90f;
                float shift = dir * (-2f + 7f * lunge) * s;
                hip = new PointF(bx + shift, hipY);
                lean = dir * (-4f + 10f * lunge) * s;
                sh = new PointF(hip.X + lean, hip.Y - torso * 0.95f);
                head = new PointF(sh.X + lean * 0.45f, sh.Y - headR + 1.5f * s);
                footA = new PointF(bx + dir * (10f + 8f * lunge) * s, baseY2);
                footB = new PointF(bx - dir * (10f + 6f * lunge) * s, baseY2);

                PointF tgt = m.SplatTarget;
                float tdx = tgt.X - sh.X;
                float tdy = tgt.Y - sh.Y;
                float tl = (float)Math.Sqrt(tdx * tdx + tdy * tdy);
                if (tl < 1f) { tdx = dir; tdy = -1f; tl = 1.414f; }
                tdx /= tl;
                tdy /= tl;

                PointF readyHand = new PointF(sh.X - dir * armLen * 0.18f, sh.Y + armLen * 0.72f);
                PointF windHand = new PointF(sh.X - dir * armLen * 0.58f, sh.Y - armLen * 0.88f);
                PointF pointHand = new PointF(sh.X + tdx * armLen * 0.94f, sh.Y + tdy * armLen * 0.94f);
                PointF followHand = new PointF(sh.X + dir * armLen * 0.74f, sh.Y + armLen * 0.28f);
                PointF restHandB = new PointF(sh.X + dir * armLen * 0.46f, sh.Y + armLen * 0.58f);
                PointF windHandB = new PointF(sh.X + dir * armLen * 0.68f, sh.Y + armLen * 0.40f);
                PointF flightHandB = new PointF(sh.X - dir * armLen * 0.55f, sh.Y + armLen * 0.55f);
                PointF followHandB = new PointF(sh.X - dir * armLen * 0.55f, sh.Y - armLen * (0.60f + 0.10f * (float)Math.Sin(t * 12f)));

                if (t < Cfg.SplatWindup)
                {
                    float e = Geo.Smooth(Geo.Clamp(t / Cfg.SplatWindup, 0f, 1f));
                    handA = new PointF(Geo.Lerp(readyHand.X, windHand.X, e), Geo.Lerp(readyHand.Y, windHand.Y, e));
                    handB = new PointF(Geo.Lerp(restHandB.X, windHandB.X, e), Geo.Lerp(restHandB.Y, windHandB.Y, e));
                    blobInHand = true;
                    blobPos = handA;
                    blobR = (6.5f + 3.0f * e) * s;
                }
                else if (t < Cfg.SplatRelease)
                {
                    float e = Geo.Smooth(Geo.Clamp((t - Cfg.SplatWindup) / Cfg.SplatSwing, 0f, 1f));
                    handA = new PointF(Geo.Lerp(windHand.X, pointHand.X, e), Geo.Lerp(windHand.Y, pointHand.Y, e));
                    handB = new PointF(Geo.Lerp(windHandB.X, flightHandB.X, e), Geo.Lerp(windHandB.Y, flightHandB.Y, e));
                    blobInHand = true;
                    blobPos = handA;
                    blobR = 9.5f * s;
                }
                else if (t < Cfg.SplatImpact)
                {
                    handA = pointHand;
                    handB = flightHandB;
                    float u = Geo.Clamp((t - Cfg.SplatRelease) / Cfg.SplatFlight, 0f, 1f);
                    PointF ctrl = new PointF((pointHand.X + tgt.X) * 0.5f, (pointHand.Y + tgt.Y) * 0.5f - 48f * s);
                    float a = 1f - u;
                    blobPos = new PointF(
                        a * a * pointHand.X + 2f * a * u * ctrl.X + u * u * tgt.X,
                        a * a * pointHand.Y + 2f * a * u * ctrl.Y + u * u * tgt.Y);
                    blobR = (9.5f - 1.5f * u) * s;
                    blobFlying = !m.SplatDone;
                }
                else
                {
                    float e = Geo.Smooth(Geo.Clamp((t - Cfg.SplatImpact) / 0.16f, 0f, 1f));
                    handA = new PointF(Geo.Lerp(pointHand.X, followHand.X, e), Geo.Lerp(pointHand.Y, followHand.Y, e));
                    handB = new PointF(Geo.Lerp(flightHandB.X, followHandB.X, e), Geo.Lerp(flightHandB.Y, followHandB.Y, e));
                }
            }
            else if (m.Act == Act.Carry)
            {
                // ---- team carrying a torn chunk overhead ----
                // Shorter synchronized steps, a slight backward lean and both
                // hands IK-locked to the bottom edge of the chunk.
                float a = Geo.Clamp(m.CarryArmAmount, 0f, 1f);
                float la = Geo.Clamp(m.CarryStride, 0f, 1f);
                float ph = m.WalkPhase;
                // every member of the team uses the same step length, so with
                // one shared phase their footfalls stay in sync.
                float stride = m.GaitStride > 0.01f ? m.GaitStride : 11.5f * s;
                float step = 6.0f * s;
                float relA, liftA, relB, liftB;
                GaitFoot(ph, stride, step, gaitT, out relA, out liftA);
                GaitFoot(ph + (float)Math.PI, stride, step, gaitT, out relB, out liftB);
                PointF fAw = new PointF(bx + dir * relA, m.Y - liftA);
                PointF fBw = new PointF(bx + dir * relB, m.Y - liftB);
                PointF fAp = new PointF(bx - dir * 7.5f * s, m.Y);
                PointF fBp = new PointF(bx + dir * 8.5f * s, m.Y);
                footA = new PointF(Geo.Lerp(fAp.X, fAw.X, la), Geo.Lerp(fAp.Y, fAw.Y, la));
                footB = new PointF(Geo.Lerp(fBp.X, fBw.X, la), Geo.Lerp(fBp.Y, fBw.Y, la));

                float bob = (float)Math.Sin(ph) * 1.5f * s * gaitT * la;
                float hipY = m.Y - legLen * 0.925f - bob;
                hip = new PointF(bx + dir * 1.2f * s, hipY);
                float baseLean = 3.5f * (1f - a);
                float carryLean = -1.0f - 5.5f * la;   // lean back while holding
                lean = dir * (baseLean + carryLean * a) * s;
                float torsoLen = torso * (0.98f - 0.04f * a);
                sh = new PointF(hip.X + dir * lean, hip.Y - torsoLen);
                head = new PointF(sh.X + dir * lean * 0.35f, sh.Y - headR + 1.5f * s);

                // relaxed walking arm swing (fades out as the hands grab)
                float amp = 0.42f + 0.16f * gaitT;
                float bend = 0.07f + 0.31f * gaitT;
                float sw = (float)Math.Cos(ph);
                PointF shA0 = new PointF(sh.X + dir * 3.0f * s, sh.Y - 1.0f * s);
                PointF shB0 = new PointF(sh.X - dir * 3.0f * s, sh.Y - 1.0f * s);
                PointF wElbowA = ArmPoint(shA0, -dir * sw * amp, armSeg);
                PointF wHandA = ArmPoint(wElbowA, -dir * sw * amp + dir * bend, armSeg);
                PointF wElbowB = ArmPoint(shB0, dir * sw * amp, armSeg);
                PointF wHandB = ArmPoint(wElbowB, dir * sw * amp + dir * bend, armSeg);

                float spread = 10f * s;
                PointF hA = new PointF(m.CarryHandX + dir * spread, m.CarryHandY);
                PointF hB = new PointF(m.CarryHandX - dir * spread, m.CarryHandY);
                hA = ClampReach(shA0, hA, armLen * 0.98f);
                hB = ClampReach(shB0, hB, armLen * 0.98f);
                // elbows bow OUTWARD around the head (like the original team)
                PointF cElbowA = SolveJoint(shA0, hA, armSeg, -dir);
                PointF cElbowB = SolveJoint(shB0, hB, armSeg, dir);
                handA = Mix(wHandA, hA, a);
                handB = Mix(wHandB, hB, a);
                elbowA = Mix(wElbowA, cElbowA, a);
                elbowB = Mix(wElbowB, cElbowB, a);
                hasElbowA = true;
                hasElbowB = true;
                gripHands = (a > 0.3f);
            }
            else
            {
                // ---- panic: arms up, sprinting away, no face ----
                float t = m.ActTime;
                float ph = m.WalkPhase;
                hop = Math.Abs((float)Math.Sin(t * 13f + m.Seed * 0.7f)) * 7f * s;
                float baseY2 = m.Y - hop;
                float stride = 17.5f * s;
                float step = 11f * s;
                float relA, liftA, relB, liftB;
                GaitFoot(ph, stride, step, 0f, out relA, out liftA);
                GaitFoot(ph + (float)Math.PI, stride, step, 0f, out relB, out liftB);
                float hipY = baseY2 - legLen * 0.86f - Math.Abs((float)Math.Cos(ph)) * 2.5f * s;
                hip = new PointF(bx + dir * 2f * s, hipY);
                footA = new PointF(bx + dir * relA, baseY2 - liftA);
                footB = new PointF(bx + dir * relB, baseY2 - liftB);
                lean = 11f * s;
                sh = new PointF(hip.X + dir * lean, hip.Y - torso * 0.93f);
                head = new PointF(sh.X + dir * lean * 0.35f, sh.Y - headR + 1.5f * s);
                float w1 = (float)Math.Sin(t * 18f + m.Seed);
                float w2 = (float)Math.Sin(t * 18f + m.Seed + 2.2f);
                handA = new PointF(sh.X - armLen * 0.46f + w1 * 4f * s, sh.Y - armLen * (0.82f + 0.14f * w1));
                handB = new PointF(sh.X + armLen * 0.50f + w2 * 4f * s, sh.Y - armLen * (0.78f + 0.14f * w2));
                exclaim = true;
                speedLines = true;
            }

            // ---- final rig: shoulder bar end points, IK + hard reach clamps ----
            PointF shA = new PointF(sh.X + dir * 3.0f * s, sh.Y - 1.0f * s);
            PointF shB = new PointF(sh.X - dir * 3.0f * s, sh.Y - 1.0f * s);
            PointF chest = new PointF(hip.X + (sh.X - hip.X) * 0.58f, hip.Y + (sh.Y - hip.Y) * 0.58f);

            if (!explicitKnees)
            {
                footA = ClampReach(hip, footA, legLen * 0.985f);
                footB = ClampReach(hip, footB, legLen * 0.985f);
                kneeA = SolveJoint(hip, footA, legLen * 0.5f, dir);
                kneeB = SolveJoint(hip, footB, legLen * 0.5f, dir);
            }
            if (hasPen)
            {
                // the pen tip is exactly where the hand is; never past arm reach
                handA = ClampReach(shA, handA, armLen * 0.985f);
                pen = handA;
                elbowA = Mid(shA, handA);
            }
            else if (climbPose)
            {
                handA = ClampReach(shA, handA, armLen * 0.985f);
                handB = ClampReach(shB, handB, armLen * 0.985f);
                elbowA = SolveJoint(shA, handA, armSeg, -dir);
                elbowB = SolveJoint(shB, handB, armSeg, dir);
            }
            else
            {
                if (!hasElbowA) { handA = ClampReach(shA, handA, armLen * 0.985f); elbowA = Mid(shA, handA); }
                if (!hasElbowB) { handB = ClampReach(shB, handB, armLen * 0.985f); elbowB = Mid(shB, handB); }
            }

            p.Hip = hip;
            p.Sh = sh;
            p.Chest = chest;
            p.Head = head;
            p.ShA = shA;
            p.ShB = shB;
            p.ElbowA = elbowA;
            p.ElbowB = elbowB;
            p.HandA = handA;
            p.HandB = handB;
            p.KneeA = kneeA;
            p.KneeB = kneeB;
            p.FootA = footA;
            p.FootB = footB;
            p.Pen = pen;
            p.BlobPos = blobPos;
            p.BlobR = blobR;
            p.Hop = hop;
            p.Crouch = crouch;
            p.HasPen = hasPen;
            p.BlobInHand = blobInHand;
            p.BlobFlying = blobFlying;
            p.GripHands = gripHands;
            p.Exclaim = exclaim;
            p.SpeedLines = speedLines;
            return p;
        }

        // ---- ink strokes: pressure-tapered, round caps + round joins ----
        private static void InkChain(Graphics g, Pen under, Pen ink, PointF a, PointF b, PointF c,
            float baseW, float underExtra, float wRoot, float wMid, float wTip, float pulse)
        {
            under.Width = baseW * 1.04f + underExtra;
            g.DrawLines(under, new PointF[] { a, b, c });
            ink.Width = baseW * ((wRoot + wMid) * 0.5f) * pulse;
            g.DrawLine(ink, a, b);
            ink.Width = baseW * ((wMid + wTip) * 0.5f) * pulse;
            g.DrawLine(ink, b, c);
        }

        private static void InkLine(Graphics g, Pen under, Pen ink, PointF a, PointF b,
            float baseW, float underExtra, float w, float pulse)
        {
            under.Width = baseW * 1.04f + underExtra;
            g.DrawLine(under, a, b);
            ink.Width = baseW * w * pulse;
            g.DrawLine(ink, a, b);
        }

        public static void Draw(Graphics g, Stickman m, int W, int H)
        {
            if (m.Hidden) return;
            Pose target = ComputePose(m);
            Pose p = target;
            if (m.TransFrom != null && m.TransDur > 0.0001f && m.TransT < m.TransDur)
            {
                float k = Geo.Smooth(Geo.Clamp(m.TransT / m.TransDur, 0f, 1f));
                p = Pose.Lerp(m.TransFrom, target, k);
            }
            m.LastPose = p;
            DrawPose(g, m, p, W, H);
        }

        private static void DrawPose(Graphics g, Stickman m, Pose p, int W, int H)
        {
            float s = m.Scale;
            float dir = m.Dir >= 0 ? 1f : -1f;
            float headR = HeadR * s;
            float baseW = BaseLineW * Cfg.LineScale * s;
            float underExtra = 3.0f * s;
            float pulse = 1f + 0.045f * (float)Math.Sin(m.ActTime * 6.3f + m.Seed * 1.3f);
            bool onScreen = m.X > 4f * s && m.X < (float)W - 4f * s;

            // ---- ground shadow: shrinks / fades with height, spreads on landing ----
            float hopNorm = Geo.Clamp(p.Hop / (95f * s), 0f, 1f);
            float squash = Geo.Clamp(p.Crouch, 0f, 1f);
            float shadowW = 58f * s * (1f - 0.45f * hopNorm) * (1f + 0.10f * squash);
            float shadowH = 13f * s * (1f - 0.35f * hopNorm) * (1f + 0.16f * squash);
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(35f * (1f - 0.40f * hopNorm)), 18, 24, 40)))
            {
                g.FillEllipse(sb, m.X - shadowW * 0.5f, m.Y - shadowH * 0.45f, shadowW, shadowH);
            }
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(29f * (1f - 0.34f * hopNorm)), 18, 24, 40)))
            {
                g.FillEllipse(sb, m.X - shadowW * 0.36f, m.Y - shadowH * 0.32f, shadowW * 0.72f, shadowH * 0.64f);
            }

            // ---- panic speed lines behind the runner ----
            if (p.SpeedLines && onScreen)
            {
                using (Pen sl = DrawUtil.MakePen(Color.FromArgb(120, m.Color), 3.6f * s, true))
                {
                    float[] ys = new float[] { p.Head.Y + 8f * s, p.Sh.Y + 10f * s, p.Hip.Y - 2f * s };
                    float[] lens = new float[] { 26f, 36f, 30f };
                    for (int i = 0; i < 3; i++)
                    {
                        float yy = ys[i] + (float)Math.Sin(m.ActTime * 22f + i * 1.7f + m.Seed) * 4f * s;
                        float x1 = m.X - dir * (34f + i * 3f) * s;
                        float x2 = x1 - dir * (lens[i] + 8f * (float)Math.Sin(m.ActTime * 19f + i * 2.1f)) * s;
                        g.DrawLine(sl, x1, yy, x2, yy);
                    }
                }
            }

            // ---- limbs + spine / chest / shoulder bar ----
            Color underCol = Color.FromArgb(62, 18, 23, 36);
            using (Pen under = DrawUtil.MakePen(underCol, baseW, true))
            using (Pen ink = DrawUtil.MakePen(m.Color, baseW, true))
            {
                InkChain(g, under, ink, p.ShB, p.ElbowB, p.HandB, baseW, underExtra, 1.04f, 0.96f, 0.84f, pulse);
                InkChain(g, under, ink, p.Hip, p.KneeB, p.FootB, baseW, underExtra, 1.10f, 0.98f, 0.86f, pulse);
                InkChain(g, under, ink, p.Hip, p.Chest, p.Sh, baseW, underExtra, 1.08f, 1.00f, 0.94f, pulse);
                InkLine(g, under, ink, p.ShB, p.ShA, baseW, underExtra, 0.92f, pulse);
                InkChain(g, under, ink, p.Hip, p.KneeA, p.FootA, baseW, underExtra, 1.10f, 0.98f, 0.86f, pulse);
                // the drawing arm is drawn on top of the head below, so it
                // stays readable even when the pen is close to the body
                if (!p.HasPen)
                    InkChain(g, under, ink, p.ShA, p.ElbowA, p.HandA, baseW, underExtra, 1.04f, 0.96f, 0.84f, pulse);
            }

            // ---- head: one plain circle, no eyes / ears / mouth / brows ----
            using (SolidBrush ub = new SolidBrush(Color.FromArgb(60, 16, 22, 34)))
            {
                g.FillEllipse(ub, p.Head.X - headR - 1.8f * s, p.Head.Y - headR - 1.8f * s,
                    headR * 2f + 3.6f * s, headR * 2f + 3.6f * s);
            }
            using (SolidBrush hb = new SolidBrush(m.Color))
            {
                g.FillEllipse(hb, p.Head.X - headR, p.Head.Y - headR, headR * 2f, headR * 2f);
            }

            // ---- drawing arm (in front of the head, reaching for the pen) ----
            if (p.HasPen)
            {
                using (Pen under = DrawUtil.MakePen(underCol, baseW, true))
                using (Pen ink = DrawUtil.MakePen(m.Color, baseW, true))
                {
                    InkChain(g, under, ink, p.ShA, p.ElbowA, p.HandA, baseW, underExtra, 1.04f, 0.96f, 0.84f, pulse);
                }
            }

            // ---- both hands gripping the bottom edge of the carried chunk ----
            if (p.GripHands)
            {
                using (SolidBrush ub = new SolidBrush(Color.FromArgb(76, 16, 22, 34)))
                {
                    g.FillEllipse(ub, p.HandA.X - 5.5f * s, p.HandA.Y - 5.5f * s, 11.0f * s, 11.0f * s);
                    g.FillEllipse(ub, p.HandB.X - 5.5f * s, p.HandB.Y - 5.5f * s, 11.0f * s, 11.0f * s);
                }
                using (SolidBrush hb = new SolidBrush(m.Color))
                {
                    g.FillEllipse(hb, p.HandA.X - 4.4f * s, p.HandA.Y - 4.4f * s, 8.8f * s, 8.8f * s);
                    g.FillEllipse(hb, p.HandB.X - 4.4f * s, p.HandB.Y - 4.4f * s, 8.8f * s, 8.8f * s);
                }
            }

            // ---- pen hand ----
            if (p.HasPen)
            {
                using (SolidBrush ub = new SolidBrush(Color.FromArgb(72, 16, 22, 34)))
                {
                    g.FillEllipse(ub, p.Pen.X - 5.7f * s, p.Pen.Y - 5.7f * s, 11.4f * s, 11.4f * s);
                }
                using (SolidBrush hb = new SolidBrush(m.Color))
                {
                    g.FillEllipse(hb, p.Pen.X - 4.5f * s, p.Pen.Y - 4.5f * s, 9.0f * s, 9.0f * s);
                }
                using (SolidBrush gl = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                {
                    g.FillEllipse(gl, p.Pen.X - 2.6f * s, p.Pen.Y - 3.0f * s, 3.0f * s, 2.2f * s);
                }
            }

            // ---- paint blobs ----
            if (p.BlobInHand)
            {
                PaintFx.DrawPaintBlob(g, p.BlobPos.X, p.BlobPos.Y, p.BlobR, m.Color, 236);
            }
            if (p.BlobFlying)
            {
                float tdx = p.HandA.X - m.SplatTarget.X;
                float tdy = p.HandA.Y - m.SplatTarget.Y;
                float tl = (float)Math.Sqrt(tdx * tdx + tdy * tdy);
                if (tl < 1f) { tdx = 1f; tdy = 0f; tl = 1f; }
                tdx /= tl;
                tdy /= tl;
                PaintFx.DrawPaintBlob(g, p.BlobPos.X + tdx * p.BlobR * 1.9f, p.BlobPos.Y + tdy * p.BlobR * 1.9f, p.BlobR * 0.34f, m.Color, 200);
                PaintFx.DrawPaintBlob(g, p.BlobPos.X + tdx * p.BlobR * 3.2f, p.BlobPos.Y + tdy * p.BlobR * 3.2f, p.BlobR * 0.22f, m.Color, 170);
                PaintFx.DrawPaintBlob(g, p.BlobPos.X, p.BlobPos.Y, p.BlobR, m.Color, 236);
            }

            // ---- panicked "!" above the head (a mark, not a face) ----
            if (p.Exclaim && onScreen)
            {
                float es = s * 1.12f;
                float wob = (float)Math.Sin(m.ActTime * 16f + m.Seed) * 5f * s;
                float exX = Geo.Clamp(p.Head.X + dir * 4f * s + wob * 0.4f, 18f * s, W - 18f * s);
                float exY = p.Head.Y - headR - 30f * s - Math.Abs((float)Math.Sin(m.ActTime * 12f + m.Seed)) * 8f * s;
                if (exY < 24f * s) exY = 24f * s;
                GraphicsState stt = g.Save();
                try
                {
                    g.TranslateTransform(exX, exY);
                    g.RotateTransform((float)Math.Sin(m.ActTime * 18f + m.Seed) * 12f);
                    using (Pen p0 = DrawUtil.MakePen(Color.FromArgb(56, 20, 24, 36), 14.0f * es, true)) g.DrawLine(p0, 0f, -20f * es, 0f, -7f * es);
                    using (Pen p1 = DrawUtil.MakePen(Color.FromArgb(255, 255, 255, 255), 11.2f * es, true)) g.DrawLine(p1, 0f, -20f * es, 0f, -7f * es);
                    using (Pen p2 = DrawUtil.MakePen(Color.FromArgb(255, 229, 57, 53), 7.0f * es, true)) g.DrawLine(p2, 0f, -20f * es, 0f, -7f * es);
                    using (SolidBrush s0 = new SolidBrush(Color.FromArgb(56, 20, 24, 36))) g.FillEllipse(s0, -7.2f * es, 2.8f * es, 14.4f * es, 14.4f * es);
                    using (SolidBrush s1 = new SolidBrush(Color.White)) g.FillEllipse(s1, -5.8f * es, 4.2f * es, 11.6f * es, 11.6f * es);
                    using (SolidBrush s2 = new SolidBrush(Color.FromArgb(255, 229, 57, 53))) g.FillEllipse(s2, -3.8f * es, 6.2f * es, 7.6f * es, 7.6f * es);
                }
                finally
                {
                    g.Restore(stt);
                }
            }
        }
    }
    // =====================================================================
    //  Scene: desktop backdrop + persistent art layer + stickmen + rules.
    // =====================================================================
    class Scene : IDisposable
    {
        public Bitmap Backdrop;
        public int W, H;
        public readonly List<Stickman> Stickmen = new List<Stickman>();
        public bool Panicking;
        public float PanicTime;
        public float Elapsed;
        public float SizeFactor;
        public int SplatLeft;
        public int BlackLeft;
        public int DoodleLeft;
        public bool IsPreview;
        public readonly List<RemovalGroup> Groups = new List<RemovalGroup>();
        public readonly List<RectangleF> Holes = new List<RectangleF>();
        public int HoleCountMax = 4;
        public int MaxGroups = 2;
        public int TargetCount = 12;
        public float HoleAreaMax;
        public float HoleAreaUsed;
        public int PendingArrivals { get { return arrivals.Count; } }

        private readonly List<Arrival> arrivals = new List<Arrival>();
        private readonly Bitmap artLayer;
        private readonly Graphics artG;
        private readonly Random rnd;
        private int edgeCursor;
        private int colorCursor;
        private float nextGroupTry = 3.4f;
        private bool disposed;

        public Scene(Bitmap backdrop, bool preview, int seed, int count)
        {
            Backdrop = backdrop;
            W = Math.Max(1, backdrop.Width);
            H = Math.Max(1, backdrop.Height);
            IsPreview = preview;
            rnd = seed != 0 ? new Random(seed) : new Random();
            SizeFactor = Geo.Clamp(H / 860f, 0.28f, 2.2f);
            artLayer = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            artG = Graphics.FromImage(artLayer);
            artG.SmoothingMode = SmoothingMode.AntiAlias;
            artG.Clear(Color.Transparent);
            // Art budgets are bounded so even 100 does not flood the desktop
            // or slow the frame rate, and 0 switches the effect off entirely.
            float dk = Cfg.Doodle / 55f;
            float sk = Cfg.Splat / 40f;
            DoodleLeft = preview ? (int)Math.Round(14f * dk) : Math.Min(64, (int)Math.Round(36f * dk));
            BlackLeft = preview ? (int)Math.Round(3f * dk) : Math.Min(16, (int)Math.Round(9f * dk));
            SplatLeft = preview ? (int)Math.Round(5f * sk) : Math.Min(36, (int)Math.Round(22f * sk));
            int cap = Math.Min(15, Math.Max(0, Cfg.DamageCap));
            HoleAreaMax = W * H * (cap / 100f);
            HoleCountMax = 4;
            MaxGroups = 2;
            TargetCount = count > 0 ? count : Cfg.Count;
            if (Cfg.Coop <= 0) nextGroupTry = float.MaxValue;
            else nextGroupTry = Math.Min(40f, 3.4f * 35f / Math.Max(1f, (float)Cfg.Coop));
            // Everyone starts off-screen and walks / climbs in from the edges,
            // one after another; nobody pops up in the middle of the desktop.
            if (count > 0) QueueInitialArrivals(count);
        }

        private float NextGroupDelay()
        {
            if (Cfg.Coop <= 0) return float.MaxValue;
            float k = 35f / Math.Max(1f, (float)Cfg.Coop);
            float d = (2.2f + (float)rnd.NextDouble() * 2.2f) * k;
            if (d < 0.9f) d = 0.9f;
            if (d > 40f) d = 40f;
            return d;
        }

        public static Scene CreateShot(Bitmap backdrop)
        {
            Scene sc = new Scene(backdrop, false, 20261216, 0);
            sc.SetupShot();
            return sc;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = 0; i < Groups.Count; i++)
            {
                if (Groups[i].Piece != null)
                {
                    try { Groups[i].Piece.Dispose(); } catch { }
                    Groups[i].Piece = null;
                }
            }
            Groups.Clear();
            arrivals.Clear();
            try { if (artG != null) artG.Dispose(); } catch { }
            try { if (artLayer != null) artLayer.Dispose(); } catch { }
        }

        // ================= arrivals: walk / climb in from the four edges =================
        private int ColorIdxOf(Color c)
        {
            int argb = c.ToArgb();
            for (int i = 0; i < Palette.Colors.Length; i++)
            {
                if (Palette.Colors[i].ToArgb() == argb) return i;
            }
            return 0;
        }

        private int PickFreeColor()
        {
            bool[] used = new bool[Palette.Colors.Length];
            for (int i = 0; i < Stickmen.Count; i++)
            {
                if (Stickmen[i].Gone) continue;
                used[ColorIdxOf(Stickmen[i].Color)] = true;
            }
            for (int i = 0; i < arrivals.Count; i++)
            {
                if (arrivals[i].Color >= 0 && arrivals[i].Color < used.Length) used[arrivals[i].Color] = true;
            }
            for (int k = 0; k < Palette.Colors.Length; k++)
            {
                int idx = (colorCursor + k) % Palette.Colors.Length;
                if (!used[idx])
                {
                    colorCursor = (idx + 1) % Palette.Colors.Length;
                    return idx;
                }
            }
            int fallback = colorCursor % Palette.Colors.Length;
            colorCursor = (colorCursor + 1) % Palette.Colors.Length;
            return fallback;
        }

        private Arrival MakeArrival(int edge, float due)
        {
            Arrival a = new Arrival();
            a.Due = due;
            a.Edge = edge;
            a.Color = PickFreeColor();
            a.Scale = (0.88f + (float)rnd.NextDouble() * 0.24f) * SizeFactor;
            a.Seed = (float)(rnd.NextDouble() * 6.28);
            float mx = 74f * a.Scale;
            if (edge == 0)
            {
                a.TargetX = W * (0.10f + (float)rnd.NextDouble() * 0.32f);
                a.TargetY = H * (0.50f + (float)rnd.NextDouble() * 0.34f);
            }
            else if (edge == 1)
            {
                a.TargetX = W * (0.58f + (float)rnd.NextDouble() * 0.32f);
                a.TargetY = H * (0.50f + (float)rnd.NextDouble() * 0.34f);
            }
            else if (edge == 2)
            {
                a.TargetX = W * (0.14f + (float)rnd.NextDouble() * 0.72f);
                a.TargetY = H * (0.22f + (float)rnd.NextDouble() * 0.16f);
            }
            else
            {
                a.TargetX = W * (0.14f + (float)rnd.NextDouble() * 0.72f);
                a.TargetY = H * (0.70f + (float)rnd.NextDouble() * 0.16f);
            }
            a.Speed = (72f + (float)rnd.NextDouble() * 26f) * a.Scale;
            a.TargetX = Geo.Clamp(a.TargetX, mx, W - mx);
            a.TargetY = Geo.Clamp(a.TargetY, 0.20f * H, H - 42f * SizeFactor);
            return a;
        }

        private void QueueInitialArrivals(int count)
        {
            for (int i = 0; i < count; i++)
            {
                int edge = edgeCursor % 4;   // left, right, top, bottom, ...
                edgeCursor++;
                float due = 0.16f + i * 0.46f + (float)(rnd.NextDouble() * 0.16);
                arrivals.Add(MakeArrival(edge, due));
            }
        }

        // Start a stickman just outside the chosen edge; UpdateEnter walks or
        // climbs it slowly into the desktop.
        private void SpawnEntering(Arrival a)
        {
            Stickman m = new Stickman();
            m.Color = Palette.Colors[a.Color];
            m.Scale = a.Scale;
            m.Seed = a.Seed;
            m.PrankCooldown = 4.5f + (a.Seed % 3.8f);
            m.WalkPhase = (float)(rnd.NextDouble() * 6.28);
            m.Act = Act.Enter;
            m.Climbing = (a.Edge == 2 || a.Edge == 3);
            if (a.Edge == 0)
            {
                m.X = -44f * m.Scale;
                m.Y = a.TargetY;
                m.Dir = 1;
            }
            else if (a.Edge == 1)
            {
                m.X = W + 44f * m.Scale;
                m.Y = a.TargetY;
                m.Dir = -1;
            }
            else if (a.Edge == 2)
            {
                m.X = a.TargetX;
                m.Y = -6f * m.Scale;
                m.Dir = rnd.Next(2) == 0 ? -1 : 1;
            }
            else
            {
                m.X = a.TargetX;
                m.Y = H + 132f * m.Scale;
                m.Dir = rnd.Next(2) == 0 ? -1 : 1;
            }
            m.EnterFromX = m.X;
            m.EnterFromY = m.Y;
            m.EnterToX = a.TargetX;
            m.EnterToY = a.TargetY;
            float dx = m.EnterToX - m.EnterFromX;
            float dy = m.EnterToY - m.EnterFromY;
            m.EnterDistance = (float)Math.Sqrt(dx * dx + dy * dy);
            m.EnterSpeed = a.Speed;
            m.EnterDur = m.EnterDistance > 0.01f ? m.EnterDistance / m.EnterSpeed : 0.02f;
            m.Hidden = false;
            m.Gone = false;
            m.ActTime = 0f;
            m.ActDuration = m.EnterDur;
            Stickmen.Add(m);
        }

        private void UpdateArrivals()
        {
            // stickmen already walking off (Act.Exit) no longer count toward
            // the target, otherwise the trim would chase its own tail.
            int active = 0;
            for (int i = 0; i < Stickmen.Count; i++)
            {
                if (!Stickmen[i].Gone && Stickmen[i].Act != Act.Exit) active++;
            }
            int total = active + arrivals.Count;
            if (total < TargetCount)
            {
                int missing = TargetCount - total;
                for (int k = 0; k < missing; k++)
                {
                    int edge = edgeCursor % 4;
                    edgeCursor++;
                    float due = Elapsed + 0.55f + k * 0.58f + (float)(rnd.NextDouble() * 0.22);
                    arrivals.Add(MakeArrival(edge, due));
                }
            }
            else if (total > TargetCount)
            {
                int excess = total - TargetCount;
                // not-yet-arrived stickmen can simply be cancelled
                while (excess > 0 && arrivals.Count > 0)
                {
                    arrivals.RemoveAt(arrivals.Count - 1);
                    excess--;
                }
                // extra live stickmen walk off the nearest side (nobody is
                // yanked out of a carry team or while still climbing in)
                for (int i = Stickmen.Count - 1; i >= 0 && excess > 0; i--)
                {
                    Stickman m = Stickmen[i];
                    if (m.Gone || m.Group != null || m.Act == Act.Exit || m.Act == Act.Panic) continue;
                    if (m.Act == Act.Enter && m.Climbing) continue;
                    BeginExit(m);
                    excess--;
                }
            }
            for (int i = arrivals.Count - 1; i >= 0; i--)
            {
                if (Elapsed >= arrivals[i].Due)
                {
                    Arrival a = arrivals[i];
                    arrivals.RemoveAt(i);
                    SpawnEntering(a);
                }
            }
        }

        // count was lowered: walk this stickman off the nearest side, then
        // let UpdateStickman mark it Gone (which refills only up to the target).
        private void BeginExit(Stickman m)
        {
            if (m.Act == Act.Splat && !m.SplatDone) CommitSplat(m);
            m.Group = null;
            m.CarryArmAmount = 0f;
            m.CarryMoving = false;
            m.CarryStride = 0f;
            m.Act = Act.Exit;
            m.ActTime = 0f;
            m.ActDuration = 999f;
            m.Running = false;
            m.Stopping = false;
            m.Turning = false;
            m.SpeedCur = 0f;
            m.Dir = (m.X < W * 0.5f) ? -1 : 1;
            m.Speed = (140f + (float)rnd.NextDouble() * 40f) * m.Scale;
            m.PenFinishTime = -1f;
            m.Hidden = false;
            m.Climbing = false;
        }

        private void UpdateEnter(Stickman m, float dt)
        {
            m.ActTime += dt;
            float u = m.EnterDur > 0.001f ? m.ActTime / m.EnterDur : 1f;
            if (u >= 1f)
            {
                m.X = m.EnterToX;
                m.Y = m.EnterToY;
                m.Climbing = false;
                StartWalk(m);
                return;
            }
            float e = Geo.Smooth(Geo.Clamp(u, 0f, 1f));
            m.X = Geo.Lerp(m.EnterFromX, m.EnterToX, e);
            m.Y = Geo.Lerp(m.EnterFromY, m.EnterToY, e);
            if (m.Climbing)
            {
                m.WalkPhase += dt * 6.6f;
            }
            else
            {
                float stride = 16f * m.Scale;
                float avgSpeed = m.EnterDur > 0.001f ? m.EnterDistance / m.EnterDur : 0f;
                float speedNow = avgSpeed * 6f * u * (1f - u);   // derivative of the ease
                if (stride > 0.01f) m.WalkPhase += dt * (float)(Math.PI * speedNow / (2.0 * stride));
            }
        }

        // ================= offline preview composition =================
        private Stickman AddShot(int colorIdx, float x, float y, float scale, int dir, float seed)
        {
            Stickman m = new Stickman();
            m.Color = Palette.Colors[((colorIdx % Palette.Colors.Length) + Palette.Colors.Length) % Palette.Colors.Length];
            m.X = x;
            m.Y = y;
            m.Scale = scale;
            m.Dir = dir;
            m.Seed = seed;
            m.PrankCooldown = 4.5f + (seed % 3.8f);
            m.WalkPhase = seed;
            m.Speed = 90f * scale;
            Stickmen.Add(m);
            return m;
        }

        private void SeedDoodle(Shape shape, float cx, float cy, float radius, Color ink, float width, int seed)
        {
            List<PointF> path = DoodlePath.Build(shape, cx, cy, radius, new Random(seed), 6.2f);
            using (Pen p = DrawUtil.MakePen(ink, width, true))
            {
                DoodlePath.DrawAll(artG, path, p);
            }
        }

        private void SeedScrawl(Shape shape, float cx, float cy, float radius, float width, int seed)
        {
            List<PointF> path = DoodlePath.Build(shape, cx, cy, radius, new Random(seed), 6.4f);
            using (Pen p = DrawUtil.MakePen(Color.FromArgb(238, 24, 24, 30), width, true))
            {
                DoodlePath.DrawAll(artG, path, p);
            }
        }

        private void SeedSplat(float cx, float cy, float radius, Color color, int seed)
        {
            PaintFx.DrawSplat(artG, cx, cy, radius, color, seed);
        }

        private void SetupWalk(Stickman m, float phase, float speed, bool running)
        {
            m.Act = Act.Walk;
            m.Running = running;
            m.ActTime = 0.6f;
            m.ActDuration = 2.2f;
            m.WalkPhase = phase;
            m.Speed = speed;
        }

        private void SetupJump(Stickman m, float t, float height, float duration)
        {
            m.Act = Act.Jump;
            m.JumpT = t;
            m.JumpHeight = height;
            m.JumpDuration = duration;
            m.ActTime = t * duration;
            m.ActDuration = duration;
            m.JumpVX = 0f;
        }

        private void SetupDoodle(Stickman m, Shape shape, float cx, float cy, float radius, float progress, int seed)
        {
            m.Act = Act.Doodle;
            m.ActTime = 1.4f;
            m.ActDuration = 9f;
            m.IsScrawl = false;
            m.ShapeKind = shape;
            m.DoodleCenter = new PointF(cx, cy);
            m.DoodleRadius = radius;
            m.Path = DoodlePath.Build(shape, cx, cy, radius, new Random(seed), 5.4f);
            m.PenColor = Palette.Ink(m.Color);
            m.PenWidth = 6.9f * m.Scale * Cfg.PenScale;
            int last = Math.Max(0, m.Path.Count - 1);
            m.PenProgress = last * Geo.Clamp(progress, 0f, 1f);
            m.PenSpeed = 22f;
            m.PenFinishTime = -1f;
            m.BaseX = cx - m.Dir * Cfg.DoodleOffset * m.Scale;
            m.X = BodyXForPen(m);
            using (Pen p = DrawUtil.MakePen(m.PenColor, m.PenWidth, true))
            {
                DoodlePath.DrawRange(artG, m.Path, 0f, m.PenProgress, p);
            }
        }

        private void SetupScrawl(Stickman m, Shape shape, float cx, float cy, float radius, float progress, int seed)
        {
            m.Act = Act.Scrawl;
            m.ActTime = 1.0f;
            m.ActDuration = 4f;
            m.IsScrawl = true;
            m.ShapeKind = shape;
            m.DoodleCenter = new PointF(cx, cy);
            m.DoodleRadius = radius;
            m.Path = DoodlePath.Build(shape, cx, cy, radius, new Random(seed), 6.4f);
            m.PenColor = Color.FromArgb(238, 24, 24, 30);
            m.PenWidth = 12.5f * m.Scale * Cfg.PenScale;
            int last = Math.Max(0, m.Path.Count - 1);
            m.PenProgress = last * Geo.Clamp(progress, 0f, 1f);
            m.PenSpeed = 40f;
            m.PenFinishTime = -1f;
            m.BaseX = cx - m.Dir * Cfg.ScrawlOffset * m.Scale;
            m.X = BodyXForPen(m);
            using (Pen p = DrawUtil.MakePen(m.PenColor, m.PenWidth, true))
            {
                DoodlePath.DrawRange(artG, m.Path, 0f, m.PenProgress, p);
            }
        }

        private void SetupSplat(Stickman m, float tx, float ty, float radius, float time, int seed, bool done)
        {
            m.Act = Act.Splat;
            m.ActTime = time;
            m.ActDuration = Cfg.SplatTotal;
            m.SplatTarget = new PointF(tx, ty);
            m.SplatRadius = radius;
            m.SplatColor = m.Color;
            m.SplatSeed = seed;
            m.SplatDone = done;
            if (done) SeedSplat(tx, ty, radius, m.Color, seed);
        }

        private void SetupShot()
        {
            bool useDoodle = Cfg.Doodle > 0;
            bool useSplat = Cfg.Splat > 0;
            float ps = Cfg.PenScale;

            // ---- art that was already on the desktop (drawn earlier by the gang) ----
            if (useDoodle)
            {
                SeedDoodle(Shape.Star, 350f, 165f, 70f, Palette.Ink(Palette.Colors[2]), 7.6f * ps, 101);
                SeedDoodle(Shape.Circle, 560f, 155f, 56f, Palette.Ink(Palette.Colors[10]), 7.2f * ps, 102);
                SeedDoodle(Shape.Zigzag, 545f, 650f, 54f, Palette.Ink(Palette.Colors[1]), 7.2f * ps, 105);
                SeedDoodle(Shape.Spiral, 1326f, 430f, 52f, Palette.Ink(Palette.Colors[8]), 7.2f * ps, 104);
                SeedScrawl(Shape.ScrawlZig, 1112f, 268f, 52f, 13f * ps, 103);
            }
            if (useSplat)
            {
                SeedSplat(698f, 300f, 42f, Palette.Colors[7], 201);
                SeedSplat(1320f, 590f, 34f, Palette.Colors[9], 202);
                SeedSplat(160f, 700f, 34f, Palette.Colors[1], 203);
                SeedSplat(572f, 742f, 30f, Palette.Colors[5], 204);
            }

            // 1-4. arriving from the four edges of the screen:
            //      left, bottom, top and right.
            Stickman m = AddShot(0, -8f, 640f, 1.04f, 1, 2.1f);
            SetupEnter(m, false, 1.1f, 1, -8f, 640f);          // red walks in from the left edge
            m = AddShot(1, 965f, 900f, 1.00f, 1, 2.8f);
            SetupEnter(m, true, 1.3f, 1, 965f, 900f);          // orange climbs up from the bottom edge
            m = AddShot(2, 690f, 88f, 1.00f, 1, 3.4f);
            SetupEnter(m, true, 1.5f, 1, 690f, 88f);           // gold climbs down from the top edge
            m = AddShot(3, 1438f, 560f, 1.00f, -1, 1.0f);
            SetupEnter(m, false, 2.0f, -1, 1438f, 560f);       // lime walks in from the right edge

            if (useSplat)
            {
                // 5. green: just splatted the window area
                m = AddShot(4, 955f, 615f, 1.08f, -1, 4.2f);
                SetupSplat(m, 780f, 430f, 42f, 0.80f, 501, true);

                // 8. blue: paint blob in flight
                m = AddShot(7, 1352f, 768f, 1.00f, -1, 4.8f);
                SetupSplat(m, 1222f, 650f, 40f, 0.50f, 502, false);
            }

            if (useDoodle)
            {
                // 6. teal: doodling a spiral
                m = AddShot(5, 1133.08f, 607f, 1.02f, 1, 2.4f);
                SetupDoodle(m, Shape.Spiral, 1180f, 525f, 42f, 0.66f, 303);

                // 7. cyan: doodling a tangle
                m = AddShot(6, 670.08f, 670f, 0.98f, -1, 3.1f);
                SetupDoodle(m, Shape.Scribble, 625f, 592f, 41f, 0.97f, 304);

                // 9. coral: angrily scribbling thick black ink
                m = AddShot(11, 584f, 480f, 1.00f, 1, 3.9f);
                SetupScrawl(m, Shape.ScrawlKnot, 630f, 402f, 42f, 0.86f, 305);
            }

            // 10. bright green: sprinting right
            m = AddShot(12, 448f, 790f, 1.00f, 1, 2.8f);
            SetupWalk(m, 1.20f, 185f, true);

            // 11. pink: mid-air jump
            m = AddShot(13, 865f, 590f, 1.00f, 1, 3.4f);
            SetupJump(m, 0.48f, 84f, 0.72f);

            // 12-14. indigo, purple & magenta: tearing a chunk of the desktop off.
            float capArea = W * H * (Math.Min(15, Math.Max(0, Cfg.DamageCap)) / 100f);
            if (Cfg.Coop > 0 && capArea >= 214f * 172f) SetupShotTear();

            // ---- the population always matches the "count" setting ----
            while (Stickmen.Count > TargetCount)
            {
                int idx = -1;
                for (int i = Stickmen.Count - 1; i >= 0; i--)
                {
                    if (Stickmen[i].Group == null) { idx = i; break; }
                }
                if (idx < 0) break;
                Stickmen.RemoveAt(idx);
            }
            while (Stickmen.Count < TargetCount) AddShotExtra();
        }

        // Preview-only: place a stickman part-way in from an edge.
        private void SetupEnter(Stickman m, bool climbing, float phase, int dir, float x, float y)
        {
            m.Act = Act.Enter;
            m.Climbing = climbing;
            m.WalkPhase = phase;
            m.Dir = dir;
            m.X = x;
            m.Y = y;
            m.Running = false;
            m.ActTime = 0f;
        }

        // Preview-only: build a mid-carry team with the hole already torn.
        private void SetupShotTear()
        {
            RemovalGroup g = new RemovalGroup();
            g.HomeX = 248f;
            g.HomeY = 76f;
            g.Width = 214f;
            g.Height = 172f;
            g.LiftH = 20f;
            g.LiftDur = 1.1f;
            g.GripDur = 0.42f;
            g.GatherDur = 0f;
            g.ExitDir = -1;
            g.CarrySpeed = 104f;
            g.Seed = 4242;
            g.SyncPhase = 0.65f;
            g.State = 3;
            g.Time = 1.0f;
            g.Travel = 130f;
            if (!CutHole(g)) return;
            g.PieceX = g.HomeX + g.ExitDir * g.Travel;
            g.PieceY = g.HomeY - g.LiftH;
            g.PieceAngle = -2.6f;

            int[] colors = new int[] { 8, 9, 10 };            // indigo, purple, magenta
            float[] relX = new float[] { 50f, 107f, 164f };
            float[] scales = new float[] { 1.00f, 0.96f, 1.04f };
            float[] seeds = new float[] { 4.1f, 4.6f, 5.2f };
            float patchBottom = g.HomeY + g.Height;
            for (int i = 0; i < 3; i++)
            {
                Stickman m = AddShot(colors[i], 0f, 0f, scales[i], g.ExitDir, seeds[i]);
                m.Act = Act.Carry;
                m.Group = g;
                m.CarryArmAmount = 1f;
                m.CarryStride = 1f;
                m.CarryMoving = true;
                m.GaitStride = 11.5f * SizeFactor;
                m.WalkPhase = g.SyncPhase;
                m.X = g.PieceX + relX[i];
                m.Y = patchBottom + 100f * m.Scale;
                m.CarryHandX = m.X;
                m.CarryHandY = g.PieceY + g.Height - 1f * m.Scale;
                g.Members.Add(m);
                g.Starts.Add(new PointF(m.X, m.Y));
                g.RelX.Add(relX[i]);
                g.StandY.Add(m.Y);
                g.Dist.Add(0f);
            }
            Groups.Add(g);
        }

        // Preview-only: add a walker in a free spot so /shot can show any
        // count from 4 to 24.  Deterministic, and it stays clear of the
        // carry team, the hole and the other stickmen.
        private void AddShotExtra()
        {
            float[,] spots = new float[,]
            {
                { 740f, 760f }, { 880f, 480f }, { 1055f, 470f }, { 1235f, 715f }, { 160f, 520f },
                { 320f, 420f }, { 395f, 340f }, { 285f, 690f }, { 1160f, 785f }, { 1400f, 650f },
                { 520f, 250f }, { 1000f, 735f }, { 1300f, 490f }, { 105f, 770f }, { 890f, 730f },
                { 420f, 610f }, { 1340f, 350f }, { 235f, 590f }, { 960f, 520f }, { 615f, 770f },
                { 205f, 330f }, { 1370f, 530f }, { 760f, 470f }, { 1240f, 390f }, { 70f, 560f },
                { 690f, 645f }, { 520f, 500f }, { 1005f, 280f }, { 1120f, 170f }, { 815f, 290f }
            };
            int spotCount = spots.GetLength(0);
            int pick = -1;
            for (int pass = 0; pass < 3 && pick < 0; pass++)
            {
                float padX = pass == 0 ? 66f : (pass == 1 ? 50f : 32f);
                float padY = pass == 0 ? 88f : (pass == 1 ? 68f : 46f);
                for (int i = 0; i < spotCount; i++)
                {
                    float sx = spots[i, 0];
                    float sy = spots[i, 1];
                    bool ok = true;
                    for (int j = 0; j < Stickmen.Count && ok; j++)
                    {
                        Stickman e = Stickmen[j];
                        if (Math.Abs(e.X - sx) < padX && Math.Abs(e.Y - sy) < padY) ok = false;
                    }
                    for (int j = 0; j < Holes.Count && ok; j++)
                    {
                        RectangleF r = Holes[j];
                        if (sx > r.X - 44f && sx < r.Right + 44f && sy > r.Y - 44f && sy < r.Bottom + 70f) ok = false;
                    }
                    for (int j = 0; j < Groups.Count && ok; j++)
                    {
                        RemovalGroup g = Groups[j];
                        if (sx > g.PieceX - 44f && sx < g.PieceX + g.Width + 44f
                            && sy > g.PieceY - 44f && sy < g.PieceY + g.Height + 112f) ok = false;
                    }
                    if (ok) { pick = i; break; }
                }
            }
            if (pick < 0) pick = Stickmen.Count % spotCount;
            int n = Stickmen.Count;
            int ci = PickFreeColor();
            float scale = 0.90f + 0.16f * ((n * 7) % 6) / 5f;
            int dir = ((n % 2) == 0) ? 1 : -1;
            Stickman m = AddShot(ci, spots[pick, 0], spots[pick, 1], scale, dir, 5.0f + n * 0.37f);
            bool run = (n % 4) == 0;
            SetupWalk(m, 0.65f + n * 1.13f, (run ? 156f : 82f + (n * 13) % 26) * m.Scale, run);
            m.SpeedCur = m.Speed;
        }

        // ================= state machine =================
        private void PickFacing(Stickman m, bool inward)
        {
            if (inward)
            {
                if (m.X < W * 0.42f) m.Dir = 1;
                else if (m.X > W * 0.58f) m.Dir = -1;
                else m.Dir = rnd.Next(2) == 0 ? -1 : 1;
            }
            else
            {
                if (m.X < W * 0.30f) m.Dir = 1;
                else if (m.X > W * 0.70f) m.Dir = -1;
                else if (rnd.NextDouble() < 0.35) m.Dir = -m.Dir;
                if (m.Dir == 0) m.Dir = 1;
            }
        }

        private void StartWalk(Stickman m)
        {
            m.Act = Act.Walk;
            m.Running = false;
            m.Stopping = false;
            m.Turning = false;
            m.SpeedCur = 0f;
            m.ActTime = 0f;
            m.ActDuration = 1.0f + (float)rnd.NextDouble() * 2.1f;
            m.Speed = (80f + (float)rnd.NextDouble() * 36f) * m.Scale;
            float margin = 78f * m.Scale;
            if (m.X < margin + 60f * m.Scale) m.Dir = 1;
            else if (m.X > W - margin - 60f * m.Scale) m.Dir = -1;
            else if (rnd.NextDouble() < 0.35) m.Dir = -m.Dir;
            m.WalkPhase = (float)(rnd.NextDouble() * 6.28);
        }

        private void StartRun(Stickman m)
        {
            m.Act = Act.Walk;
            m.Running = true;
            m.Stopping = false;
            m.Turning = false;
            m.SpeedCur = 0f;
            m.ActTime = 0f;
            m.ActDuration = 1.0f + (float)rnd.NextDouble() * 1.4f;
            m.Speed = (160f + (float)rnd.NextDouble() * 44f) * m.Scale;
            float margin = 100f * m.Scale;
            if (m.X < margin + 80f * m.Scale) m.Dir = 1;
            else if (m.X > W - margin - 80f * m.Scale) m.Dir = -1;
            else if (rnd.NextDouble() < 0.45) m.Dir = -m.Dir;
            m.WalkPhase = (float)(rnd.NextDouble() * 6.28);
        }

        private void StartJump(Stickman m)
        {
            m.Act = Act.Jump;
            m.Stopping = false;
            m.Turning = false;
            m.ActTime = 0f;
            m.JumpT = 0f;
            m.JumpDuration = 0.72f + (float)rnd.NextDouble() * 0.24f;
            m.JumpHeight = (46f + (float)rnd.NextDouble() * 40f) * m.Scale;
            if (rnd.NextDouble() < 0.35) m.JumpVX = 0f;
            else m.JumpVX = m.Dir * (28f + (float)rnd.NextDouble() * 56f) * m.Scale;
            m.ActDuration = m.JumpDuration;
        }

        private void StartDoodle(Stickman m)
        {
            PickFacing(m, false);
            m.Act = Act.Doodle;
            m.ActTime = 0f;
            m.IsScrawl = false;
            m.ShapeKind = (Shape)rnd.Next(5);
            m.DoodleRadius = (37f + (float)rnd.NextDouble() * 4f) * m.Scale * Cfg.DoodleIntensity;
            float R = m.DoodleRadius;
            float cx = m.X + m.Dir * Cfg.DoodleOffset * m.Scale;
            float cy = m.Y - Cfg.DoodleHeight * m.Scale;
            cx = Geo.Clamp(cx, R + 32f, W - R - 32f);
            cy = Geo.Clamp(cy, R + 26f, H - R - 58f * m.Scale);
            m.DoodleCenter = new PointF(cx, cy);
            m.BaseX = cx - m.Dir * Cfg.DoodleOffset * m.Scale;
            m.Path = DoodlePath.Build(m.ShapeKind, cx, cy, R, rnd, 5.2f * m.Scale);
            m.PenColor = Palette.Ink(m.Color);
            m.PenWidth = 6.8f * m.Scale * Cfg.PenScale * (0.90f + 0.20f * (Cfg.Doodle / 100f));
            m.PenProgress = 0f;
            m.PenFinishTime = -1f;
            if (m.Path.Count > 1)
            {
                float energy = 0.8f + 0.4f * (Cfg.Doodle / 100f);
                float dur = (2.0f + (float)rnd.NextDouble() * 1.2f) / energy;
                m.PenSpeed = (m.Path.Count - 1) / dur;
                m.ActDuration = dur + 0.4f;
            }
            else
            {
                m.PenSpeed = 30f;
                m.ActDuration = 2.4f;
            }
            if (DoodleLeft > 0) DoodleLeft--;
            m.X = BodyXForPen(m);
        }

        private void StartSplat(Stickman m)
        {
            PickFacing(m, true);
            m.Act = Act.Splat;
            m.ActTime = 0f;
            m.ActDuration = Cfg.SplatTotal;
            m.SplatRadius = (27f + (float)rnd.NextDouble() * 14f) * m.Scale * (0.85f + 0.30f * (Cfg.Splat / 100f));
            m.SplatColor = m.Color;
            m.SplatSeed = rnd.Next(1000000);
            m.SplatDone = false;
            float tx = m.X + m.Dir * (110f + (float)rnd.NextDouble() * 130f) * m.Scale + (float)(rnd.NextDouble() * 50.0 - 25.0);
            float ty = m.Y - (85f + (float)rnd.NextDouble() * 115f) * m.Scale;
            m.SplatTarget = new PointF(Geo.Clamp(tx, 64f, W - 64f), Geo.Clamp(ty, 80f, H - 70f));
            if (SplatLeft > 0) SplatLeft--;
        }

        private void StartScrawl(Stickman m)
        {
            if (m.X < W * 0.5f) m.Dir = 1;
            else m.Dir = -1;
            m.Act = Act.Scrawl;
            m.ActTime = 0f;
            m.IsScrawl = true;
            m.ShapeKind = rnd.Next(2) == 0 ? Shape.ScrawlZig : Shape.ScrawlKnot;
            m.DoodleRadius = (37f + (float)rnd.NextDouble() * 4f) * m.Scale * Cfg.DoodleIntensity;
            float R = m.DoodleRadius;
            float cx = m.X + m.Dir * Cfg.ScrawlOffset * m.Scale;
            float cy = m.Y - Cfg.ScrawlHeight * m.Scale;
            cx = Geo.Clamp(cx, R + 34f, W - R - 34f);
            cy = Geo.Clamp(cy, R + 26f, H - R - 58f * m.Scale);
            m.DoodleCenter = new PointF(cx, cy);
            m.BaseX = cx - m.Dir * Cfg.ScrawlOffset * m.Scale;
            m.Path = DoodlePath.Build(m.ShapeKind, cx, cy, R, rnd, 6.2f * m.Scale);
            m.PenColor = Color.FromArgb(238, 24, 24, 30);
            m.PenWidth = (11f + (float)rnd.NextDouble() * 3f) * m.Scale * Cfg.PenScale;
            m.PenProgress = 0f;
            m.PenFinishTime = -1f;
            if (m.Path.Count > 1)
            {
                float energy = 0.8f + 0.4f * (Cfg.Doodle / 100f);
                float dur = (1.05f + (float)rnd.NextDouble() * 0.5f) / energy;
                m.PenSpeed = (m.Path.Count - 1) / dur;
                m.ActDuration = dur + 0.4f;
            }
            else
            {
                m.PenSpeed = 40f;
                m.ActDuration = 1.6f;
            }
            if (BlackLeft > 0) BlackLeft--;
            m.X = BodyXForPen(m);
        }

        private void ChooseNext(Stickman m)
        {
            float margin = 92f * m.Scale;
            if (m.X < margin) m.Dir = 1;
            else if (m.X > W - margin) m.Dir = -1;
            // weights.  Defaults (doodle 55, splat 40) reproduce the original
            // mix; 0 switches an effect off and 100 makes it much more likely.
            double wWalk = 20.0, wRun = 16.0, wJump = 19.0;
            double wDoodle = 0.0, wScrawl = 0.0, wSplat = 0.0;
            if (Cfg.Doodle > 0 && DoodleLeft > 0) wDoodle = 30.0 * Math.Min(1.6, Cfg.Doodle / 55.0);
            if (Cfg.Doodle > 0 && BlackLeft > 0) wScrawl = 6.5 * Math.Min(1.6, Cfg.Doodle / 55.0);
            if (Cfg.Splat > 0 && SplatLeft > 0) wSplat = 8.5 * Math.Min(1.8, Cfg.Splat / 40.0);
            double total = wWalk + wRun + wJump + wDoodle + wScrawl + wSplat;
            double r = rnd.NextDouble() * total;
            double c = wWalk;
            if (r < c) { StartWalk(m); return; }
            c += wRun;
            if (r < c) { StartRun(m); return; }
            c += wJump;
            if (r < c) { StartJump(m); return; }
            c += wDoodle;
            if (r < c) { StartDoodle(m); return; }
            c += wSplat;
            if (r < c) { StartSplat(m); return; }
            if (wScrawl > 0) { StartScrawl(m); return; }
            StartWalk(m);
        }

        // ================= input -> panic =================
        public void BeginPanic()
        {
            if (Panicking) return;
            Panicking = true;
            PanicTime = 0f;
            // Stop anyone still waiting outside, and drop whatever a team is carrying.
            // Any hole already torn stays where it is.
            arrivals.Clear();
            for (int gi = 0; gi < Groups.Count; gi++)
            {
                RemovalGroup g = Groups[gi];
                if (g.Piece != null)
                {
                    try { g.Piece.Dispose(); } catch { }
                    g.Piece = null;
                }
                for (int i = 0; i < g.Members.Count; i++)
                {
                    Stickman gm = g.Members[i];
                    gm.Group = null;
                    gm.CarryArmAmount = 0f;
                    gm.CarryMoving = false;
                }
            }
            Groups.Clear();
            for (int i = 0; i < Stickmen.Count; i++)
            {
                Stickman m = Stickmen[i];
                if (m.Gone) continue;
                // paint already in the air still lands
                if (m.Act == Act.Splat && !m.SplatDone) CommitSplat(m);
                m.Group = null;
                m.CarryArmAmount = 0f;
                m.CarryMoving = false;
                m.Act = Act.Panic;
                m.ActTime = 0f;
                m.Stopping = false;
                m.Turning = false;
                m.SpeedCur = 0f;
                m.TransFrom = null;
                // nearest screen edge (left / right) - they are standing on the desktop
                m.Dir = (m.X <= W - m.X) ? -1 : 1;
                m.PanicSpeed = (640f + (float)rnd.NextDouble() * 260f) * m.Scale;
                m.WalkPhase = (float)(rnd.NextDouble() * 6.28);
                // Someone who was still climbing in from above / below is off-screen.
                m.Hidden = (m.Y < -4f * m.Scale || m.Y > H + 4f * m.Scale);
                m.PenFinishTime = -1f;
            }
        }

        // ================= update =================
        public void Update(float dt)
        {
            if (disposed) return;
            if (dt <= 0f) return;
            if (dt > 0.1f) dt = 0.1f;
            if (Panicking) PanicTime += dt;
            if (!Panicking)
            {
                float sdt = dt * Cfg.Speed;
                Elapsed += sdt;
                UpdateArrivals();
                if (Cfg.Coop > 0 && Elapsed >= nextGroupTry)
                {
                    nextGroupTry = Elapsed + NextGroupDelay();
                    TryCreateGroup();
                }
                UpdateGroups(sdt);
                for (int i = 0; i < Stickmen.Count; i++)
                {
                    Stickman m = Stickmen[i];
                    if (m.Group != null || m.Gone) continue;
                    UpdateStickman(m, sdt);
                    TickPose(m, sdt);
                }
            }
            else
            {
                // panic runs in real time so everyone is gone about 1 s after input
                for (int i = 0; i < Stickmen.Count; i++)
                {
                    Stickman m = Stickmen[i];
                    if (m.Group != null || m.Gone) continue;
                    UpdateStickman(m, dt);
                }
            }
            for (int i = Stickmen.Count - 1; i >= 0; i--)
            {
                if (Stickmen[i].Gone) Stickmen.RemoveAt(i);
            }
        }

        // ---- smooth action transitions: cross-fade from the last rendered pose ----
        private static int PoseKeyOf(Stickman m)
        {
            int k = (int)m.Act;
            if (m.Act == Act.Doodle || m.Act == Act.Scrawl) k = k * 100 + (int)m.ShapeKind;
            if (m.Running) k += 7000;
            if (m.Climbing) k += 13000;
            return k;
        }

        private void TickPose(Stickman m, float dt)
        {
            int key = PoseKeyOf(m);
            if (key != m.PoseKey)
            {
                m.PoseKey = key;
                if (m.LastPose != null && m.Act != Act.Panic)
                {
                    m.TransFrom = m.LastPose;
                    m.TransT = 0f;
                    m.TransDur = 0.18f;
                }
            }
            if (m.TransFrom != null)
            {
                m.TransT += dt;
                if (m.TransT >= m.TransDur) m.TransFrom = null;
            }
        }

        private void UpdateStickman(Stickman m, float dt)
        {
            if (m.Act == Act.Panic)
            {
                m.ActTime += dt;
                m.X += m.Dir * m.PanicSpeed * dt;
                m.WalkPhase += dt * 23f;
                float off = 46f * m.Scale;
                if (m.X < -off || m.X > W + off) m.Hidden = true;
                return;
            }
            if (m.Act == Act.Enter)
            {
                UpdateEnter(m, dt);
                return;
            }
            if (m.Act == Act.Carry) return;
            m.ActTime += dt;
            if (m.Act == Act.Walk && !m.Running && !m.Turning && !m.Stopping)
            {
                m.PrankCooldown -= dt;
                if (m.PrankCooldown <= 0f)
                {
                    // A little mischievous fake-out: pause, glance back, pivot,
                    // then dash off in the opposite direction.  The turn uses
                    // the same eased foot-planting path as ordinary reversals.
                    m.PrankCooldown = 7.0f + (float)rnd.NextDouble() * 8.0f;
                    if (rnd.NextDouble() < 0.34)
                    {
                        StartTurn(m, -m.Dir);
                        m.Running = true;
                        m.Speed = Math.Max(m.Speed * 1.32f, 138f * m.Scale);
                        m.ActDuration = m.ActTime + 0.85f + (float)rnd.NextDouble() * 0.55f;
                    }
                }
            }
            if (m.Act == Act.Walk || m.Act == Act.Exit) UpdateWalk(m, dt);
            else if (m.Act == Act.Jump) UpdateJump(m, dt);
            else if (m.Act == Act.Splat) UpdateSplat(m, dt);
            else UpdateDrawing(m, dt);
        }

        private void StartTurn(Stickman m, int newDir)
        {
            m.Turning = true;
            m.TurnT = 0f;
            m.TurnDur = 0.26f;
            m.TurnDir = newDir;
        }

        private void UpdateWalk(Stickman m, float dt)
        {
            bool exiting = m.Act == Act.Exit;
            float stride = (m.Running ? 19.5f : 16f) * m.Scale;

            // buffered start / stop: speed eases toward its target
            float target = exiting ? m.Speed : (m.Stopping ? 0f : m.Speed);
            float accel = Math.Max(60f, m.Speed / 0.24f);
            if (m.SpeedCur < target) m.SpeedCur = Math.Min(target, m.SpeedCur + accel * dt);
            else m.SpeedCur = Math.Max(target, m.SpeedCur - accel * dt);

            float move;
            if (m.Turning)
            {
                // decelerate, flip facing at the zero crossing, accelerate away
                m.TurnT += dt;
                float p = Geo.Clamp(m.TurnT / (m.TurnDur > 0.0001f ? m.TurnDur : 0.26f), 0f, 1f);
                float oldDir = (m.Dir >= 0) ? 1f : -1f;
                if (p >= 0.5f) m.Dir = m.TurnDir;
                float vx = oldDir * m.SpeedCur * (1f - 2f * p);
                m.X += vx * dt;
                move = Math.Abs(vx) * dt;
                if (p >= 1f) { m.Turning = false; m.TurnT = 0f; }
            }
            else
            {
                move = m.SpeedCur * dt;
                m.X += m.Dir * move;
            }
            if (stride > 0.01f)
            {
                // phase advances with the distance actually travelled, which
                // keeps the planted (stance) foot glued to the ground.
                m.WalkPhase += (float)(Math.PI * move / (2.0 * stride));
            }

            float margin = 56f * m.Scale;
            if (!exiting)
            {
                // the turn may overshoot the margin while it brakes; keep the
                // body on screen
                if (m.X < margin) m.X = margin;
                else if (m.X > W - margin) m.X = W - margin;
            }
            if (!m.Turning)
            {
                if (m.X <= margin && m.Dir < 0)
                {
                    m.X = margin;
                    StartTurn(m, 1);
                }
                else if (m.X >= W - margin && m.Dir > 0)
                {
                    m.X = W - margin;
                    StartTurn(m, -1);
                }
            }

            if (exiting)
            {
                if (m.X < -72f * m.Scale || m.X > W + 72f * m.Scale) m.Gone = true;
                return;
            }

            // short ease-out before picking the next action
            if (!m.Stopping && m.ActTime >= m.ActDuration)
            {
                m.Stopping = true;
                m.StopStart = m.ActTime;
            }
            if (m.Stopping && m.ActTime >= m.StopStart + 0.26f) ChooseNext(m);
        }

        private void UpdateJump(Stickman m, float dt)
        {
            float t = m.JumpDuration > 0.001f ? m.ActTime / m.JumpDuration : 1f;
            if (t > 1f) t = 1f;
            m.JumpT = t;
            m.X += m.JumpVX * dt;
            float margin = 54f * m.Scale;
            if (m.X < margin) m.X = margin;
            if (m.X > W - margin) m.X = W - margin;
            if (m.ActTime >= m.JumpDuration) StartWalk(m);
        }

        private void UpdateSplat(Stickman m, float dt)
        {
            if (!m.SplatDone && m.ActTime >= Cfg.SplatImpact)
            {
                CommitSplat(m);
            }
            if (m.ActTime >= Cfg.SplatTotal)
            {
                ChooseNext(m);
            }
        }

        private void UpdateDrawing(Stickman m, float dt)
        {
            if (m.Path == null || m.Path.Count < 2)
            {
                StartWalk(m);
                return;
            }
            int last = m.Path.Count - 1;
            float old = m.PenProgress;
            m.PenProgress += m.PenSpeed * dt;
            if (m.PenProgress > last) m.PenProgress = last;
            CommitProgress(m, old, m.PenProgress);
            m.X = BodyXForPen(m);
            if (m.PenProgress >= last - 0.0001f)
            {
                if (m.PenFinishTime < 0f) m.PenFinishTime = m.ActTime;
                if (m.ActTime >= m.PenFinishTime + 0.34f) StartWalk(m);
            }
            else
            {
                m.PenFinishTime = -1f;
            }
        }

        // ================= cooperative screen-tearing =================
        private bool OverlapsHoles(RectangleF r, float pad)
        {
            RectangleF rr = new RectangleF(r.X - pad, r.Y - pad, r.Width + pad * 2f, r.Height + pad * 2f);
            for (int i = 0; i < Holes.Count; i++)
            {
                if (rr.IntersectsWith(Holes[i])) return true;
            }
            return false;
        }

        private bool OverlapsGroups(RectangleF r, float pad)
        {
            RectangleF rr = new RectangleF(r.X - pad, r.Y - pad, r.Width + pad * 2f, r.Height + pad * 2f);
            for (int i = 0; i < Groups.Count; i++)
            {
                RemovalGroup g = Groups[i];
                RectangleF home = new RectangleF(g.HomeX, g.HomeY, g.Width, g.Height);
                if (rr.IntersectsWith(home)) return true;
                if (g.Piece != null)
                {
                    RectangleF cur = new RectangleF(g.PieceX, g.PieceY, g.Width, g.Height);
                    if (rr.IntersectsWith(cur)) return true;
                }
            }
            return false;
        }

        // Picks 2-4 nearby stickmen, a piece of desktop for them to tear off,
        // and starts the gather phase. Respects the group count and hole budgets.
        private void TryCreateGroup()
        {
            if (Panicking || Groups.Count >= MaxGroups) return;
            if (Cfg.Coop <= 0 || Cfg.DamageCap <= 0) return;
            if (Holes.Count >= HoleCountMax) return;

            float reserved = HoleAreaUsed;
            for (int i = 0; i < Groups.Count; i++)
            {
                RemovalGroup ag = Groups[i];
                if (ag.State < 2) reserved += ag.Width * ag.Height;
            }
            if (reserved >= HoleAreaMax * 0.94f) return;

            List<Stickman> eligible = new List<Stickman>();
            for (int i = 0; i < Stickmen.Count; i++)
            {
                Stickman m = Stickmen[i];
                if (m.Gone || m.Group != null || m.Hidden) continue;
                if (m.Act == Act.Enter || m.Act == Act.Panic || m.Act == Act.Carry || m.Act == Act.Exit) continue;
                if (m.Y < H * 0.46f) continue;
                if (m.Y > H - 18f * SizeFactor) continue;
                eligible.Add(m);
            }
            if (eligible.Count < 4) return;

            Stickman seed = eligible[rnd.Next(eligible.Count)];
            float tol = 48f * SizeFactor;
            List<Stickman> cand = new List<Stickman>();
            for (int i = 0; i < eligible.Count; i++)
            {
                Stickman m = eligible[i];
                if (Math.Abs(m.Y - seed.Y) <= tol) cand.Add(m);
            }
            if (cand.Count < 2)
            {
                tol = 86f * SizeFactor;
                cand.Clear();
                for (int i = 0; i < eligible.Count; i++)
                {
                    Stickman m = eligible[i];
                    if (Math.Abs(m.Y - seed.Y) <= tol) cand.Add(m);
                }
            }
            if (cand.Count < 2) return;

            cand.Sort(delegate(Stickman a, Stickman b)
            {
                float da = Math.Abs(a.X - seed.X) + Math.Abs(a.Y - seed.Y) * 0.5f;
                float db = Math.Abs(b.X - seed.X) + Math.Abs(b.Y - seed.Y) * 0.5f;
                return da.CompareTo(db);
            });
            int want = 2 + rnd.Next(3);
            if (want > cand.Count) want = cand.Count;
            if (want > eligible.Count - 2) want = eligible.Count - 2;
            if (want < 2) return;
            List<Stickman> members = new List<Stickman>();
            for (int i = 0; i < want; i++) members.Add(cand[i]);

            float sumX = 0f, sumY = 0f;
            for (int i = 0; i < members.Count; i++)
            {
                sumX += members[i].X;
                sumY += members[i].Y;
            }
            float avgX = sumX / members.Count;
            float avgY = sumY / members.Count;

            // Chunks are sized so four of them can approach - but never pass -
            // the 15% hard cap: a higher damageCap really does mean more screen
            // destroyed (e.g. ~3 holes at 12%, ~4 holes at 15%).
            float pw = (float)Math.Round((210f + (float)rnd.NextDouble() * 82f) * SizeFactor);
            float ph = (float)Math.Round((144f + (float)rnd.NextDouble() * 44f) * SizeFactor);
            float patchBottom = avgY - 100f * SizeFactor;
            float homeY = patchBottom - ph;
            if (homeY < 44f * SizeFactor)
            {
                homeY = 44f * SizeFactor;
                patchBottom = homeY + ph;
            }
            float homeX = Geo.Clamp(avgX - pw * 0.5f, 44f * SizeFactor, W - pw - 44f * SizeFactor);
            homeX = (float)Math.Round(homeX);

            // Look for a free spot for the chunk: start where the team is and
            // slide left / right until it does not overlap an existing hole.
            bool placed = false;
            float[] shifts = new float[] { 0f, 1f, -1f, 2f, -2f, 3f, -3f, 4f, -4f, 5f, -5f };
            float stepX = pw + 30f * SizeFactor;
            for (int ti = 0; ti < shifts.Length; ti++)
            {
                float tryX = Geo.Clamp(homeX + shifts[ti] * stepX, 44f * SizeFactor, W - pw - 44f * SizeFactor);
                tryX = (float)Math.Round(tryX);
                RectangleF r2 = new RectangleF(tryX, homeY, pw, ph);
                if (!OverlapsHoles(r2, 14f * SizeFactor) && !OverlapsGroups(r2, 14f * SizeFactor))
                {
                    homeX = tryX;
                    placed = true;
                    break;
                }
            }
            if (!placed) return;
            if (reserved + pw * ph > HoleAreaMax) return;

            RemovalGroup g = new RemovalGroup();
            g.HomeX = homeX;
            g.HomeY = homeY;
            g.Width = pw;
            g.Height = ph;
            g.LiftH = 20f * SizeFactor;
            g.LiftDur = 1.02f + (float)rnd.NextDouble() * 0.22f;
            g.GripDur = 0.42f;
            g.ExitDir = (homeX + pw * 0.5f < W * 0.5f) ? -1 : 1;
            g.CarrySpeed = (94f + (float)rnd.NextDouble() * 22f) * SizeFactor;
            g.Seed = rnd.Next(1000000);
            g.SyncPhase = (float)(rnd.NextDouble() * 6.28);
            g.State = 0;
            g.Time = 0f;
            g.PieceX = homeX;
            g.PieceY = homeY;
            g.Members = members;

            float maxDur = 0.7f;
            for (int i = 0; i < members.Count; i++)
            {
                Stickman m = members[i];
                if (m.Act == Act.Splat && !m.SplatDone) CommitSplat(m);
                float relX = pw * (i + 0.5f) / members.Count + (float)(rnd.NextDouble() * 12.0 - 6.0) * SizeFactor;
                float standY = patchBottom + 100f * m.Scale;
                float tx = homeX + relX;
                float dx = tx - m.X;
                float dy = standY - m.Y;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                float sp = (150f + (float)rnd.NextDouble() * 34f) * m.Scale;
                float dur = dist / sp;
                if (dur > maxDur) maxDur = dur;
                g.Starts.Add(new PointF(m.X, m.Y));
                g.RelX.Add(relX);
                g.StandY.Add(standY);
                g.Dist.Add(dist);
                m.Act = Act.Carry;
                m.Group = g;
                m.Running = false;
                m.Stopping = false;
                m.Turning = false;
                m.SpeedCur = 0f;
                m.GaitStride = 11.5f * SizeFactor;
                m.CarryArmAmount = 0f;
                m.CarryStride = 1f;
                m.CarryMoving = true;
                m.CarryHandX = m.X;
                m.CarryHandY = m.Y - 100f * m.Scale;
                m.Dir = dx >= 0f ? 1 : -1;
                m.WalkPhase = (float)(rnd.NextDouble() * 6.28);
                m.Hidden = false;
                m.Gone = false;
                m.ActTime = 0f;
                m.PenFinishTime = -1f;
            }
            g.GatherDur = maxDur;
            Groups.Add(g);
        }

        // Captures the chunk (desktop + drawings) and cuts the hole in the
        // backdrop; the chunk bitmap is handed to the group to carry.
        private bool CutHole(RemovalGroup g)
        {
            if (g.HoleCut) return g.Piece != null;
            int rx = (int)Math.Round(g.HomeX);
            int ry = (int)Math.Round(g.HomeY);
            int rw = Math.Max(4, (int)Math.Round(g.Width));
            int rh = Math.Max(4, (int)Math.Round(g.Height));
            // HARD cap on total destroyed area (damageCap, at most 15%).
            if (HoleAreaUsed + rw * rh > HoleAreaMax + 0.5f) return false;
            RectangleF candidate = new RectangleF(rx, ry, rw, rh);
            for (int i = 0; i < Holes.Count; i++)
            {
                if (candidate.IntersectsWith(Holes[i])) return false;   // never overlap
            }
            Rectangle rect = new Rectangle(rx, ry, rw, rh);
            try
            {
                g.Piece = new Bitmap(rw, rh, PixelFormat.Format32bppPArgb);
                using (Graphics pg = Graphics.FromImage(g.Piece))
                {
                    pg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    pg.PixelOffsetMode = PixelOffsetMode.None;
                    pg.DrawImage(Backdrop, new Rectangle(0, 0, rw, rh), rect, GraphicsUnit.Pixel);
                    pg.DrawImage(artLayer, new Rectangle(0, 0, rw, rh), rect, GraphicsUnit.Pixel);
                }
                using (Graphics bg = Graphics.FromImage(Backdrop))
                {
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    TearArt.DrawHole(bg, rx, ry, rw, rh, g.Seed);
                }
                GraphicsState st = artG.Save();
                try
                {
                    artG.CompositingMode = CompositingMode.SourceCopy;
                    using (SolidBrush tb = new SolidBrush(Color.FromArgb(0, 0, 0, 0)))
                    {
                        artG.FillRectangle(tb, rx - 1, ry - 1, rw + 2, rh + 2);
                    }
                }
                finally
                {
                    artG.Restore(st);
                }
                Holes.Add(new RectangleF(rx, ry, rw, rh));
                HoleAreaUsed += rw * rh;
            }
            catch
            {
                if (g.Piece != null)
                {
                    try { g.Piece.Dispose(); } catch { }
                    g.Piece = null;
                }
                g.HoleCut = true;
                return false;
            }
            g.HoleCut = true;
            g.PieceX = rx;
            g.PieceY = ry;
            g.PieceAngle = 0f;
            return true;
        }

        private void UpdateGroups(float dt)
        {
            for (int gi = Groups.Count - 1; gi >= 0; gi--)
            {
                RemovalGroup g = Groups[gi];
                UpdateGroup(g, dt);
                for (int i = 0; i < g.Members.Count; i++)
                {
                    if (!g.Members[i].Gone) TickPose(g.Members[i], dt);
                }
                if (g.Finished)
                {
                    for (int i = 0; i < g.Members.Count; i++)
                    {
                        Stickman m = g.Members[i];
                        m.Group = null;
                        m.Gone = true;
                        m.CarryArmAmount = 0f;
                        m.CarryMoving = false;
                    }
                    if (g.Piece != null)
                    {
                        try { g.Piece.Dispose(); } catch { }
                        g.Piece = null;
                    }
                    Groups.RemoveAt(gi);
                }
            }
        }

        private void UpdateGroup(RemovalGroup g, float dt)
        {
            g.Time += dt;
            if (g.State == 0)
            {
                // ---- gather: walk over to the chosen chunk, arriving together ----
                float u = g.GatherDur > 0.001f ? g.Time / g.GatherDur : 1f;
                float e = Geo.Smooth(Geo.Clamp(u, 0f, 1f));
                for (int i = 0; i < g.Members.Count; i++)
                {
                    Stickman m = g.Members[i];
                    PointF st = g.Starts[i];
                    float tx = g.HomeX + g.RelX[i];
                    float ty = g.StandY[i];
                    m.X = Geo.Lerp(st.X, tx, e);
                    m.Y = Geo.Lerp(st.Y, ty, e);
                    // instantaneous horizontal speed of the eased path, so the
                    // gather walk is buffered and the feet stay planted
                    float sp = g.GatherDur > 0.001f
                        ? Math.Abs(tx - st.X) * 6f * u * (1f - u) / g.GatherDur : 0f;
                    float stride = 15f * m.Scale;
                    if (stride > 0.01f) m.WalkPhase += dt * (float)(Math.PI * sp / (2.0 * stride));
                    m.CarryArmAmount = 0f;
                    m.CarryMoving = true;
                    m.CarryStride = 1f;
                    m.CarryHandX = m.X;
                    m.CarryHandY = m.Y - 100f * m.Scale;
                    m.Dir = (tx >= st.X) ? 1 : -1;
                }
                if (u >= 1f)
                {
                    for (int i = 0; i < g.Members.Count; i++)
                    {
                        Stickman m = g.Members[i];
                        m.X = g.HomeX + g.RelX[i];
                        m.Y = g.StandY[i];
                        m.Dir = g.ExitDir;
                        m.CarryMoving = false;
                        m.CarryStride = 1f;
                    }
                    g.State = 1;
                    g.Time = 0f;
                }
            }
            else if (g.State == 1)
            {
                // ---- grip: reach up and grab the bottom edge, beginning to pull ----
                float a = Geo.Smooth(Geo.Clamp(g.Time / g.GripDur, 0f, 1f));
                for (int i = 0; i < g.Members.Count; i++)
                {
                    Stickman m = g.Members[i];
                    m.CarryArmAmount = a;
                    m.CarryStride = 1f - a;
                    m.CarryMoving = false;
                    m.CarryHandX = m.X;
                    m.CarryHandY = g.HomeY + g.Height - 1f * m.Scale;
                }
                if (g.Time >= g.GripDur)
                {
                    if (!CutHole(g))
                    {
                        g.Finished = true;   // could not tear: release the team
                    }
                    else
                    {
                        g.State = 2;
                        g.Time = 0f;
                    }
                }
            }
            else if (g.State == 2)
            {
                // ---- lift: straighten up and pull the chunk off; hole is revealed ----
                float e = Geo.Smooth(Geo.Clamp(g.Time / g.LiftDur, 0f, 1f));
                g.PieceY = g.HomeY - g.LiftH * e;
                g.PieceX = g.HomeX;
                g.PieceAngle = g.ExitDir * 2.0f * e;
                for (int i = 0; i < g.Members.Count; i++)
                {
                    Stickman m = g.Members[i];
                    m.CarryArmAmount = 1f;
                    m.CarryStride = 0f;
                    m.CarryMoving = false;
                    m.CarryHandX = g.HomeX + g.RelX[i];
                    m.CarryHandY = g.PieceY + g.Height - 1f * m.Scale;
                }
                if (g.Time >= g.LiftDur)
                {
                    g.State = 3;
                    g.Time = 0f;
                    g.Travel = 0f;
                    for (int i = 0; i < g.Members.Count; i++)
                    {
                        Stickman m = g.Members[i];
                        m.Dir = g.ExitDir;
                        m.CarryMoving = true;
                        m.CarryStride = 0f;
                        m.WalkPhase = g.SyncPhase;
                    }
                }
            }
            else
            {
                // ---- carry: walk in step to the nearest side, chunk held overhead ----
                g.Travel += g.CarrySpeed * dt;
                g.PieceX = g.HomeX + g.ExitDir * g.Travel;
                g.PieceY = g.HomeY - g.LiftH + (float)Math.Sin(g.Time * 5.2f) * 2.2f * SizeFactor;
                g.PieceAngle = g.ExitDir * 2.0f + (float)Math.Sin(g.Time * 4.1f) * 1.6f;
                float carryStep = Geo.Smooth(Geo.Clamp(g.Time / 0.30f, 0f, 1f));
                for (int i = 0; i < g.Members.Count; i++)
                {
                    Stickman m = g.Members[i];
                    m.X = g.PieceX + g.RelX[i];
                    m.Y = g.StandY[i];
                    m.Dir = g.ExitDir;
                    m.CarryArmAmount = 1f;
                    m.CarryStride = carryStep;
                    m.CarryMoving = true;
                    m.CarryHandX = m.X;
                    m.CarryHandY = g.PieceY + g.Height - 1f * m.Scale;
                    float stride = m.GaitStride > 0.01f ? m.GaitStride : 11.5f * m.Scale;
                    if (stride > 0.01f)
                    {
                        m.WalkPhase += dt * (float)(Math.PI * g.CarrySpeed / (2.0 * stride))
                                     * (0.25f + 0.75f * carryStep);
                    }
                }
                float outPad = 12f * SizeFactor;
                if (g.ExitDir < 0)
                {
                    if (g.PieceX + g.Width < -outPad) g.Finished = true;
                }
                else
                {
                    if (g.PieceX > W + outPad) g.Finished = true;
                }
            }
        }

        // ================= drawing commit =================
        private float BodyXForPen(Stickman m)
        {
            PointF pen = DoodlePath.PointAt(m.Path, m.PenProgress);
            return m.BaseX + Cfg.Tracking * (pen.X - m.DoodleCenter.X);
        }

        private void CommitProgress(Stickman m, float from, float to)
        {
            if (m.Path == null || m.Path.Count < 2 || to <= from) return;
            using (Pen p = DrawUtil.MakePen(m.PenColor, m.PenWidth, true))
            {
                DoodlePath.DrawRange(artG, m.Path, from, to, p);
            }
        }

        private void CommitSplat(Stickman m)
        {
            m.SplatDone = true;
            PaintFx.DrawSplat(artG, m.SplatTarget.X, m.SplatTarget.Y, m.SplatRadius, m.SplatColor, m.SplatSeed);
        }

        // ================= render =================
        public void Draw(Graphics g)
        {
            if (disposed) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.None;
            g.DrawImage(Backdrop, new Rectangle(0, 0, W, H), 0, 0, Backdrop.Width, Backdrop.Height, GraphicsUnit.Pixel);
            g.DrawImage(artLayer, new Rectangle(0, 0, W, H), 0, 0, W, H, GraphicsUnit.Pixel);
            // Stickmen not involved in a carry walk behind any lifted chunk...
            for (int i = 0; i < Stickmen.Count; i++)
            {
                Stickman m = Stickmen[i];
                if (m.Group != null) continue;
                StickFigure.Draw(g, m, W, H);
            }
            // ...then the chunks, and the teams holding them are drawn on top so
            // their raised hands appear to grip the bottom edge.
            for (int i = 0; i < Groups.Count; i++)
            {
                RemovalGroup grp = Groups[i];
                if (grp.Piece != null && grp.State >= 2)
                {
                    TearArt.DrawPiece(g, grp.Piece, grp.PieceX, grp.PieceY, grp.PieceAngle, grp.Seed);
                }
            }
            for (int i = 0; i < Stickmen.Count; i++)
            {
                Stickman m = Stickmen[i];
                if (m.Group == null) continue;
                StickFigure.Draw(g, m, W, H);
            }
        }
    }

    // =====================================================================
    //  Fullscreen / preview window. 30 fps timer. Any mouse move > 6px,
    //  click or key press makes everybody panic and run off, then closes
    //  about one second later.
    // =====================================================================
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
        private DateTime lastTick;
        private readonly System.Diagnostics.Stopwatch monoClock = new System.Diagnostics.Stopwatch();
        private double lastMono;

        public ScreensaverForm(IntPtr previewParent, Bitmap captured)
        {
            this.previewParent = previewParent;
            this.captured = captured;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(24, 28, 38);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Text = "火柴人亂畫";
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
                lastTick = DateTime.Now;
            monoClock.Restart();
            lastMono = 0;
                timer.Interval = 30;
                timer.Tick += Tick;
                timer.Start();
                return;
            }

            // ---- fullscreen ----
            try { Bounds = vp; } catch { }
            try { Cursor.Hide(); cursorHidden = true; } catch { }
            try { Activate(); BringToFront(); SetForegroundWindow(Handle); } catch { }

            if (captured != null && captured.Width > 1 && captured.Height > 1)
            {
                backdrop = captured;
            }
            else
            {
                backdrop = DesktopArt.Render(Math.Max(1, Width), Math.Max(1, Height));
            }
            scene = new Scene(backdrop, false, 0, Cfg.Count);
            Program.Trace("shown " + Width + "x" + Height + " backdrop " + backdrop.Width + "x" + backdrop.Height + " vp " + vp);
            startCursor = Cursor.Position;
            lastTick = DateTime.Now;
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
            // A /p preview lives inside the parent's window: console mouse and
            // key input must not dismiss it, but when the parent goes away we
            // close ourselves so no orphan preview process is left behind.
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
                scene.Draw(e.Graphics);
            }
            else
            {
                e.Graphics.Clear(Color.FromArgb(24, 28, 38));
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
}
