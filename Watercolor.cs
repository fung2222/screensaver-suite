using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SaverSuite;

namespace WatercolorSaver
{
    // =====================================================================
    //  幾何水彩  (Watercolor)  -  C# 5 / WinForms / .NET Framework 4.x
    //  Geometric order x watercolor chance x graffiti line energy.
    //  CLI:  /s (run)   /c (explain)   /p [hwnd] (preview)   /shot <png> [palette] [seed] [background] [time]
    //  No registry access, no network, no external packages.
    // =====================================================================
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }

            string raw = args.Length > 0 ? (args[0] ?? string.Empty).Trim() : "/s";
            string lower = raw.ToLowerInvariant();

            if (lower.StartsWith("/c") || lower.StartsWith("-c"))
            {
                ShowConfig();
                return;
            }

            if (lower.StartsWith("/shot") || lower.StartsWith("-shot"))
            {
                int code = RenderShot(args);
                Environment.ExitCode = code;
                return;
            }

            if (lower.StartsWith("/p") || lower.StartsWith("-p"))
            {
                RunPreview(args, raw);
                return;
            }

            RunScreensaver();
        }

        private static void ShowConfig()
        {
            MessageBox.Show(
                "幾何水彩\n\n" +
                "深色或暖白畫紙上，半透明水彩慢慢滲開：圓、弧、環、切割多邊形、\n" +
                "細長絲帶，疊住手繪 graffiti 線條、乾筆同噴霧微粒。\n" +
                "構圖會極慢漂移、呼吸，水彩色塊逐塊生成、擴散、疊加、淡去；\n" +
                "舊圖層會優雅消退，保留大片留白，唔會變混濁黑畫面。\n\n" +
                "想停？移動滑鼠、撳一下或者按任何鍵，水彩會化開淡出，\n" +
                "大約 1 秒後自動返回桌面。\n\n" +
                "設定方法：\n" +
                "Windows 設定 → 個人化 → 鎖定畫面 → 螢幕保護裝置\n" +
                "揀「幾何水彩」；色彩、背景、密度、水彩擴散、顆粒、\n" +
                "Graffiti、噴霧、漂移、層疊上限等可以用套件 Launcher 調校。",
                "幾何水彩", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        internal static void Trace(string msg)
        {
            if (Environment.GetEnvironmentVariable("WATERCOLOR_TRACE") == null) return;
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "watercolor-saver");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "trace.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        internal static void LogError(Exception ex)
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "watercolor-saver");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + "\r\n");
            }
            catch { }
        }

        // Grab the whole virtual desktop BEFORE showing any window, so the
        // form cannot end up capturing itself.  The captured image is folded
        // into the watercolour paper at very low opacity (a ghost of the desk).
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

        private static void RunScreensaver()
        {
            WcConfig cfg = WcConfig.Load();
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
                Trace("captured " + (captured != null ? captured.Width + "x" + captured.Height : "null"));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
            try
            {
                Application.Run(new ScreensaverForm(IntPtr.Zero, captured, cfg));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
            finally
            {
                if (captured != null)
                {
                    try { captured.Dispose(); } catch { }
                }
            }
        }

        private static void RunPreview(string[] args, string raw)
        {
            long hwnd = 0;
            string hs = null;
            if (raw.Length > 2 && raw[2] == ':') hs = raw.Substring(3);
            else if (args.Length > 1) hs = args[1];
            if (hs != null) long.TryParse(hs.Trim(), out hwnd);

            WcConfig cfg = WcConfig.Load();
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                LogError(e.Exception);
            };
            try
            {
                IntPtr parent = hwnd == 0 ? IntPtr.Zero : new IntPtr(hwnd);
                Application.Run(new ScreensaverForm(parent, null, cfg));
            }
            catch (Exception ex)
            {
                LogError(ex);
            }
        }

        private static int RenderShot(string[] args)
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                WcConfig cfg = WcConfig.Load();
                string path = args.Length > 1 ? args[1] : "watercolor-preview.png";
                string tmp;
                if (args.Length > 2 && WcConfig.TryNormPalette(args[2], out tmp)) cfg.Palette = tmp;
                if (args.Length > 3)
                {
                    int sd;
                    if (int.TryParse(args[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out sd))
                        cfg.Seed = SuiteSettings.ClampInt(sd, 0, 99999);
                }
                if (args.Length > 4 && WcConfig.TryNormBg(args[4], out tmp)) cfg.Background = tmp;
                float? timeOverride = null;
                if (args.Length > 5)
                {
                    float tt;
                    if (float.TryParse(args[5].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out tt))
                        timeOverride = tt;
                }

                int w = 1440, h = 860;
                using (WatercolorScene scene = new WatercolorScene(cfg, w, h, null, true))
                {
                    if (timeOverride.HasValue) scene.SetTime(timeOverride.Value);
                    using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.Clear(scene.PaperBaseColor);
                            g.SmoothingMode = SmoothingMode.None;
                            scene.Draw(g);
                        }
                        bmp.Save(path, ImageFormat.Png);
                    }
                }
                Trace("shot saved " + path + " in " + sw.ElapsedMilliseconds + "ms");
                return 0;
            }
            catch (Exception ex)
            {
                LogError(ex);
                return 1;
            }
        }
    }

    // ---------------------------------------------------------------------
    //  Saved settings  (stable id "watercolor")
    // ---------------------------------------------------------------------
    class WcConfig
    {
        public int Strength = 45;
        public double Speed = 0.55;
        public string Palette = "champagne";
        public string Background = "green";
        public int Seed = 7;
        public int Density = 22;
        public int Flow = 45;
        public int Diffusion = 55;
        public int Granulation = 35;
        public int Graffiti = 25;
        public int Spray = 18;
        public int Edge = 40;
        public int Drift = 30;
        public int Layers = 6;
        public string Quality = "balanced";

        public static WcConfig Load()
        {
            WcConfig c = new WcConfig();
            Dictionary<string, string> v;
            try { v = SuiteSettings.GetThemeValues("watercolor"); }
            catch { v = new Dictionary<string, string>(); }
            if (v == null) v = new Dictionary<string, string>();
            c.Strength = SuiteSettings.GetInt(v, "strength", 45, 0, 100);
            c.Speed = SuiteSettings.GetDouble(v, "speed", 0.55, 0.1, 2.0);
            c.Palette = NormPalette(SuiteSettings.GetString(v, "palette", "champagne"));
            c.Background = NormBg(SuiteSettings.GetString(v, "background", "green"));
            c.Seed = SuiteSettings.GetInt(v, "seed", 7, 0, 99999);
            c.Density = SuiteSettings.GetInt(v, "density", 22, 4, 60);
            c.Flow = SuiteSettings.GetInt(v, "flow", 45, 0, 100);
            c.Diffusion = SuiteSettings.GetInt(v, "diffusion", 55, 0, 100);
            c.Granulation = SuiteSettings.GetInt(v, "granulation", 35, 0, 100);
            c.Graffiti = SuiteSettings.GetInt(v, "graffiti", 25, 0, 100);
            c.Spray = SuiteSettings.GetInt(v, "spray", 18, 0, 100);
            c.Edge = SuiteSettings.GetInt(v, "edge", 40, 0, 100);
            c.Drift = SuiteSettings.GetInt(v, "drift", 30, 0, 100);
            c.Layers = SuiteSettings.GetInt(v, "layers", 6, 2, 12);
            c.Quality = NormQuality(SuiteSettings.GetString(v, "quality", "balanced"));
            return c;
        }

        public static bool TryNormPalette(string s, out string norm)
        {
            norm = null;
            if (s == null) return false;
            switch (s.Trim().ToLowerInvariant())
            {
                case "champagne": norm = "champagne"; return true;
                case "emerald": norm = "emerald"; return true;
                case "harbour":
                case "harbor": norm = "harbour"; return true;
                case "wine": norm = "wine"; return true;
            }
            return false;
        }

        public static bool TryNormBg(string s, out string norm)
        {
            norm = null;
            if (s == null) return false;
            switch (s.Trim().ToLowerInvariant())
            {
                case "black": norm = "black"; return true;
                case "green": norm = "green"; return true;
                case "white": norm = "white"; return true;
            }
            return false;
        }

        public static string NormPalette(string s)
        {
            string n;
            return TryNormPalette(s, out n) ? n : "champagne";
        }

        public static string NormBg(string s)
        {
            string n;
            return TryNormBg(s, out n) ? n : "green";
        }

        public static string NormQuality(string s)
        {
            if (s == null) return "balanced";
            switch (s.Trim().ToLowerInvariant())
            {
                case "low": return "low";
                case "high": return "high";
                case "balanced": return "balanced";
            }
            return "balanced";
        }
    }

    // ---------------------------------------------------------------------
    //  Palettes:  six pigment roles each.
    //  roles: 0 primary, 1 secondary, 2 accent, 3 accent2, 4 accent3, 5 accent4
    //  Dark variants are for black/green paper (luminous washes), Light for
    //  warm-white paper (deeper ink-like washes).
    // ---------------------------------------------------------------------
    class PaletteDef
    {
        public string Key;
        public Color[] Dark;
        public Color[] Light;
        public float[] Weight;

        public PaletteDef(string key, int[] dark, int[] light, float[] weight)
        {
            Key = key;
            Dark = new Color[6];
            Light = new Color[6];
            for (int i = 0; i < 6; i++)
            {
                Dark[i] = Color.FromArgb((dark[i * 3] & 255), (dark[i * 3 + 1] & 255), (dark[i * 3 + 2] & 255));
                Light[i] = Color.FromArgb((light[i * 3] & 255), (light[i * 3 + 1] & 255), (light[i * 3 + 2] & 255));
            }
            Weight = weight;
        }

        public Color Pig(int role, bool darkBg)
        {
            if (role < 0) role = 0;
            if (role > 5) role = role % 6;
            return darkBg ? Dark[role] : Light[role];
        }
    }

    static class PaletteLibrary
    {
        //                                     primary             secondary           accent              accent2             accent3             accent4
        static readonly PaletteDef Champagne = new PaletteDef("champagne",
            new int[] { 233, 201, 138,  247, 237, 214,  72, 196, 157,  56, 170, 212,  208, 78, 94,  154, 128, 203 },
            new int[] { 171, 124, 52,   214, 197, 163,  22, 126, 98,   18, 110, 151,  134, 34, 51,  94, 76, 138 },
            new float[] { 0.36f, 0.18f, 0.15f, 0.12f, 0.08f, 0.11f });

        static readonly PaletteDef Emerald = new PaletteDef("emerald",
            new int[] { 80, 205, 165,   231, 200, 138,  168, 228, 204,  52, 164, 206,  206, 82, 98,  154, 132, 206 },
            new int[] { 20, 128, 100,   170, 124, 52,   104, 164, 143,  18, 108, 150,  134, 36, 52,  94, 78, 138 },
            new float[] { 0.36f, 0.17f, 0.14f, 0.13f, 0.09f, 0.11f });

        static readonly PaletteDef Harbour = new PaletteDef("harbour",
            new int[] { 58, 170, 218,   94, 122, 220,   232, 201, 138,  242, 238, 220,  154, 130, 208,  202, 84, 100 },
            new int[] { 18, 108, 154,   42, 64, 146,    172, 126, 54,   207, 198, 172,  94, 78, 140,   134, 38, 54 },
            new float[] { 0.36f, 0.20f, 0.16f, 0.11f, 0.09f, 0.08f });

        static readonly PaletteDef Wine = new PaletteDef("wine",
            new int[] { 212, 86, 98,     232, 198, 136,  162, 130, 204,  247, 234, 214,  62, 164, 204,   226, 148, 122 },
            new int[] { 134, 32, 46,     172, 126, 54,   96, 76, 140,    212, 198, 168,  22, 110, 148,   164, 90, 66 },
            new float[] { 0.36f, 0.20f, 0.16f, 0.12f, 0.08f, 0.08f });

        public static PaletteDef Find(string key)
        {
            switch (WcConfig.NormPalette(key))
            {
                case "emerald": return Emerald;
                case "harbour": return Harbour;
                case "wine": return Wine;
                default: return Champagne;
            }
        }
    }

    class BgDef
    {
        public string Key;
        public bool Dark;
        public Color Base;
        public Color Warm;
        public Color Cool;
        public Color Vignette;
        public Color Glow;
        public int PaperAlpha;   // A value used when blending paper over the ghost

        public BgDef(string key, bool dark, int[] b, int[] w, int[] c, int[] v, int[] g)
        {
            Key = key; Dark = dark;
            Base = Color.FromArgb(b[0], b[1], b[2]);
            Warm = Color.FromArgb(w[0], w[1], w[2]);
            Cool = Color.FromArgb(c[0], c[1], c[2]);
            Vignette = Color.FromArgb(v[0], v[1], v[2]);
            Glow = Color.FromArgb(g[0], g[1], g[2]);
            PaperAlpha = 255;
        }

        public static BgDef Find(string key)
        {
            switch (WcConfig.NormBg(key))
            {
                case "black": return Black;
                case "white": return White;
                default: return Green;
            }
        }

        public static readonly BgDef Black = new BgDef("black", true,
            new int[] { 10, 11, 13 }, new int[] { 29, 24, 20 }, new int[] { 9, 15, 20 }, new int[] { 4, 5, 6 }, new int[] { 36, 30, 22 });
        public static readonly BgDef Green = new BgDef("green", true,
            new int[] { 11, 21, 18 }, new int[] { 29, 28, 21 }, new int[] { 8, 23, 23 }, new int[] { 4, 9, 8 }, new int[] { 31, 36, 26 });
        public static readonly BgDef White = new BgDef("white", false,
            new int[] { 243, 238, 226 }, new int[] { 250, 245, 232 }, new int[] { 231, 236, 230 }, new int[] { 222, 214, 200 }, new int[] { 253, 249, 238 });
    }

    // ---------------------------------------------------------------------
    //  Small math helpers
    // ---------------------------------------------------------------------
    static class U
    {
        public const float PI = 3.14159265f;
        public const float TAU = 6.2831853f;

        public static float Clamp(float v, float a, float b)
        {
            if (v < a) return a;
            if (v > b) return b;
            return v;
        }

        public static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        public static int ClampI(int v, int a, int b)
        {
            if (v < a) return a;
            if (v > b) return b;
            return v;
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

        // smootherstep-ish: 0 below e0, 1 above e1
        public static float Smooth(float e0, float e1, float x)
        {
            if (e0 == e1) return x < e0 ? 0f : 1f;
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        public static float Fract(float x)
        {
            return x - (float)Math.Floor(x);
        }

        public static float Mod(float x, float m)
        {
            float r = x % m;
            if (r < 0f) r += m;
            return r;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Clamp01(t);
            int r = (int)(a.R + (b.R - a.R) * t + 0.5f);
            int g = (int)(a.G + (b.G - a.G) * t + 0.5f);
            int bl = (int)(a.B + (b.B - a.B) * t + 0.5f);
            return Color.FromArgb(U.ClampI(r, 0, 255), U.ClampI(g, 0, 255), U.ClampI(bl, 0, 255));
        }

        public static Color Bright(Color a, float k)
        {
            return Color.FromArgb(
                U.ClampI((int)(a.R * k + 0.5f), 0, 255),
                U.ClampI((int)(a.G * k + 0.5f), 0, 255),
                U.ClampI((int)(a.B * k + 0.5f), 0, 255));
        }

        public static Color WithA(Color c, int a)
        {
            return Color.FromArgb(U.ClampI(a, 0, 255), c.R, c.G, c.B);
        }

        public static Color WithAF(Color c, float a)
        {
            return Color.FromArgb(U.ClampI((int)(a * 255f + 0.5f), 0, 255), c.R, c.G, c.B);
        }

        // Ink colour for a pigment role on the chosen paper.
        public static Color Ink(int role, PaletteDef pal, bool darkBg)
        {
            Color p = pal.Pig(role, darkBg);
            if (darkBg) return Mix(p, Color.FromArgb(255, 248, 235), 0.60f);
            return Mix(p, Color.FromArgb(14, 18, 18), 0.48f);
        }

        public static float Dist(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }

    // ---------------------------------------------------------------------
    //  Tiny deterministic RNG (xorshift32) - stable composition per seed
    // ---------------------------------------------------------------------
    class Rng
    {
        private uint s;

        public Rng(uint seed)
        {
            s = seed == 0 ? 0x9E3779B9u : seed;
            for (int i = 0; i < 6; i++) NextU();
        }

        public uint NextU()
        {
            unchecked
            {
                s ^= s << 13;
                s ^= s >> 17;
                s ^= s << 5;
                return s;
            }
        }

        public float Next()
        {
            return (NextU() & 0xFFFFFFu) * (1f / 16777216f);
        }

        public float Range(float a, float b)
        {
            return a + (b - a) * Next();
        }

        public int RangeI(int a, int bInclusive)
        {
            return a + (int)(Next() * (bInclusive - a + 1));
        }

        public bool Chance(float p)
        {
            return Next() < p;
        }

        public float Signed()
        {
            return Next() * 2f - 1f;
        }

        public int Weighted(float[] w)
        {
            float r = Next();
            float acc = 0f;
            for (int i = 0; i < w.Length; i++)
            {
                acc += w[i];
                if (r <= acc) return i;
            }
            return w.Length - 1;
        }
    }

    // ---------------------------------------------------------------------
    //  Value noise / fbm / grain tile.  Cheap, deterministic, tileable grain.
    // ---------------------------------------------------------------------
    static class Noise
    {
        public static float Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 1442695041u + 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) * (1f / 16777216f);
            }
        }

        public static float Value(float x, float y, uint seed)
        {
            int xi = (int)Math.Floor(x);
            int yi = (int)Math.Floor(y);
            float fx = x - xi, fy = y - yi;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed);
            float b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed);
            float d = Hash(xi + 1, yi + 1, seed);
            return U.Lerp(U.Lerp(a, b, ux), U.Lerp(c, d, ux), uy);
        }

        public static float Fbm(float x, float y, int octaves, uint seed)
        {
            if (octaves < 1) octaves = 1;
            float sum = 0f, amp = 0.5f, norm = 0f;
            float fx = x, fy = y;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(fx, fy, seed + (uint)(o * 7919));
                norm += amp;
                fx = fx * 2.03f + 17.31f;
                fy = fy * 2.03f + 9.17f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static float[] grainTile;
        private static readonly object grainLock = new object();

        public const int GrainMask = 511;
        public const int GrainSize = 512;

        public static float[] Grain()
        {
            float[] g = grainTile;
            if (g != null) return g;
            lock (grainLock)
            {
                if (grainTile != null) return grainTile;
                g = new float[GrainSize * GrainSize];
                for (int y = 0; y < GrainSize; y++)
                {
                    for (int x = 0; x < GrainSize; x++)
                    {
                        float v = 0.50f * Value(x * 0.72f, y * 0.72f, 911u)
                                + 0.24f * Value(x * 0.23f, y * 0.23f, 733u)
                                + 0.26f * Hash(x, y, 555u);
                        g[x + y * GrainSize] = U.Clamp01(v);
                    }
                }
                grainTile = g;
                return g;
            }
        }

        public static float GrainAt(float[] g, int x, int y)
        {
            return g[(x & GrainMask) + ((y & GrainMask) << 9)];
        }
    }

    // ---------------------------------------------------------------------
    //  Composition plan ("score") - everything is laid out in 1440 x 860
    //  design coordinates and later scaled to cover the real canvas.
    // ---------------------------------------------------------------------
    enum WashKind { Disc, Blob, Ring, Poly, Ribbon }

    class WashSpec
    {
        public WashKind Kind;
        public uint Seed;
        public int ColorA, ColorB = -1;
        public float Alpha = 1f;       // local opacity multiplier
        public float Body = 0.55f;     // pigment concentration
        public float Irregular = 0.65f;
        public float Soft = 0f;        // 1 = fully soft wet blob
        public float Size = 100f;      // characteristic size for noise & blooms
        public float Bleed = 0.5f;     // how much pigment B bleeds in
        public float TexScale = 1f;    // <1: soft washes are generated at low res
        public float Bloom = 1f;
        public float Z = 5f;
        public int Seq;

        // texture rect, design px
        public float RectX, RectY, RectW, RectH;
        public float CX, CY;

        // Disc / Blob
        public float Rx, Ry, RotDeg;
        public float CutA, CutD = 1e9f;

        // Ring / arc
        public float RR, RBand, RStart, RSweep = 360f, RTaper = 1f;

        // Cut polygon
        public int PN = 5;
        public float PRadius, PRotDeg;
        public float PCut2A, PCut2D = 1e9f;

        // Ribbon
        public float X0, Y0, X1, Y1, Amp, Waves = 1f, Phase, Width;
    }

    class StrokeSpec
    {
        public List<PointF> Pts = new List<PointF>();
        public float Width = 6f;
        public float Dry = 0.35f;
        public float Alpha = 0.92f;
        public int Role = 1;
        public float Taper = 0.6f;
        public uint Seed = 1;
        public int Kind = 0; // 0 = long gesture, 1 = short dry stroke
    }

    class SymbolSpec
    {
        public int Type;
        public float X, Y, Size, RotDeg, Alpha;
        public int Role;
    }

    class SpraySpec
    {
        public float X, Y, RX, RY, RotDeg;
        public int Count;
        public int Role;
        public float Alpha;
        public float Mist;
        public uint Seed;
    }

    class DotSpec
    {
        public float X, Y, R;
        public int Role;
        public float Alpha;
        public int Type; // 0 dot, 1 plus, 2 tiny ring
    }

    class Composition
    {
        public float Wd = 1440f, Hd = 860f;
        public float AX, AY, R;
        public float QuietLeft;
        public float RingCX, RingCY, RingR, RingBand, RingStart, RingSweep;
        public float PolyCX, PolyCY, PolyR;
        public float SatX, SatY, SatR;
        public int Slots;
        public int PoolSize;
        public int ExtraCount;

        public readonly List<WashSpec> Persist = new List<WashSpec>();
        public readonly List<WashSpec> Dynamic = new List<WashSpec>();
        public readonly List<WashSpec> Visitors = new List<WashSpec>();
        public readonly List<StrokeSpec> Gestures = new List<StrokeSpec>();
        public readonly List<SymbolSpec> Symbols = new List<SymbolSpec>();
        public readonly List<SpraySpec> Sprays = new List<SpraySpec>();
        public readonly List<DotSpec> Dots = new List<DotSpec>();

        private int seqCounter;

        private static float FootOf(WashSpec s)
        {
            switch (s.Kind)
            {
                case WashKind.Ring:
                    return (s.RR + s.RBand * 0.5f) * 0.88f;
                case WashKind.Poly:
                    return s.PRadius * 0.76f;
                case WashKind.Ribbon:
                {
                    float dx = s.X1 - s.X0, dy = s.Y1 - s.Y0;
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    return len * 0.34f + s.Width * 0.7f;
                }
                default:
                    return Math.Max(s.Rx, s.Ry) * 0.82f;
            }
        }

        public static void FinalizeRect(WashSpec s, float pad)
        {
            if (s.Kind == WashKind.Ring)
            {
                float ext = s.RR + s.RBand * 0.75f + s.RR * 0.09f * s.Irregular + pad;
                s.RectX = s.CX - ext; s.RectY = s.CY - ext; s.RectW = ext * 2f; s.RectH = ext * 2f;
            }
            else if (s.Kind == WashKind.Poly)
            {
                float ext = s.PRadius + s.PRadius * 0.10f * s.Irregular + pad;
                s.RectX = s.CX - ext; s.RectY = s.CY - ext; s.RectW = ext * 2f; s.RectH = ext * 2f;
            }
            else if (s.Kind == WashKind.Ribbon)
            {
                float dx = s.X1 - s.X0, dy = s.Y1 - s.Y0;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1f) len = 1f;
                float ux = dx / len, uy = dy / len;
                float px = -uy, py = ux;
                float minx = 1e9f, maxx = -1e9f, miny = 1e9f, maxy = -1e9f;
                for (int i = 0; i <= 120; i++)
                {
                    float t = i / 120f;
                    float ss = (float)Math.Sin(Math.PI * t);
                    float off = s.Amp * (float)Math.Sin(U.TAU * s.Waves * t + s.Phase) * (float)Math.Pow(ss, 0.75);
                    float cx = s.X0 + ux * len * t + px * off;
                    float cy = s.Y0 + uy * len * t + py * off;
                    if (cx < minx) minx = cx;
                    if (cx > maxx) maxx = cx;
                    if (cy < miny) miny = cy;
                    if (cy > maxy) maxy = cy;
                }
                float m = s.Width * 0.62f + pad;
                s.RectX = minx - m; s.RectY = miny - m;
                s.RectW = (maxx - minx) + 2f * m; s.RectH = (maxy - miny) + 2f * m;
                s.CX = (s.X0 + s.X1) * 0.5f; s.CY = (s.Y0 + s.Y1) * 0.5f;
            }
            else
            {
                float ext = Math.Max(s.Rx, s.Ry) * (1.12f + 0.26f * s.Irregular) + pad;
                s.RectX = s.CX - ext; s.RectY = s.CY - ext; s.RectW = ext * 2f; s.RectH = ext * 2f;
            }
        }

        private static float PadFor(float diffN, float soft)
        {
            return 24f + 34f * diffN + soft * (38f + 22f * diffN);
        }

        private static int OtherRole(Rng rng, PaletteDef pal, int avoid)
        {
            for (int i = 0; i < 8; i++)
            {
                int r = rng.Weighted(pal.Weight);
                if (r != avoid) return r;
            }
            return (avoid + 1) % 6;
        }

        // Ink colour role weights: mostly cream / gold, a little cool & wine.
        private static readonly float[] InkRoleWeights = new float[] { 0.20f, 0.47f, 0.07f, 0.13f, 0.04f, 0.09f };

        public static Composition Build(WcConfig cfg, PaletteDef pal, BgDef bg)
        {
            Composition c = new Composition();
            float Wd = c.Wd, Hd = c.Hd;
            float densityN = (cfg.Density - 4f) / 56f;
            float diffN = cfg.Diffusion / 100f;
            float graffitiN = cfg.Graffiti / 100f;
            float sprayN = cfg.Spray / 100f;
            float pad = PadFor(diffN, 0f);
            float padSoft = PadFor(diffN, 1f);
            Rng rng = new Rng(0x5EED1234u ^ ((uint)cfg.Seed * 2654435761u + 0x9E37u));

            // ---- anchor ---------------------------------------------------
            c.AX = Wd * rng.Range(0.285f, 0.365f);
            c.AY = Hd * rng.Range(0.415f, 0.535f);
            c.R = Hd * rng.Range(0.205f, 0.242f);
            c.QuietLeft = Wd * rng.Range(0.685f, 0.725f);
            float AX = c.AX, AY = c.AY, R = c.R;
            float ql = c.QuietLeft;

            // ---- soft atmosphere washes (baked first) --------------------
            {
                WashSpec a = new WashSpec();
                a.Kind = WashKind.Blob;
                a.Seed = rng.NextU();
                a.ColorA = rng.Chance(0.55f) ? 3 : 5;
                a.ColorB = rng.Chance(0.55f) ? 5 : 3;
                a.Bleed = 0.7f;
                a.Body = 0.46f;
                a.Alpha = 0.44f;
                a.Irregular = 1.0f;
                a.Soft = 1f;
                a.TexScale = 0.55f;
                a.Size = R * 1.9f;
                a.CX = AX + R * rng.Range(0.75f, 1.25f);
                a.CY = AY - R * rng.Range(0.45f, 0.95f);
                a.Rx = R * rng.Range(1.8f, 2.25f);
                a.Ry = R * rng.Range(1.25f, 1.65f);
                a.RotDeg = rng.Range(-25f, 25f);
                a.Z = 0.2f;
                FinalizeRect(a, padSoft);
                c.Persist.Add(a);

                WashSpec b = new WashSpec();
                b.Kind = WashKind.Blob;
                b.Seed = rng.NextU();
                b.ColorA = rng.Chance(0.55f) ? 0 : 4;
                b.ColorB = rng.Chance(0.5f) ? 4 : 2;
                b.Bleed = 0.55f;
                b.Body = 0.42f;
                b.Alpha = 0.40f;
                b.Irregular = 1.0f;
                b.Soft = 1f;
                b.TexScale = 0.55f;
                b.Size = R * 1.5f;
                b.CX = AX - R * rng.Range(0.75f, 1.35f);
                b.CY = AY + R * rng.Range(0.75f, 1.2f);
                b.Rx = R * rng.Range(1.35f, 1.8f);
                b.Ry = R * rng.Range(0.95f, 1.3f);
                b.RotDeg = rng.Range(-30f, 30f);
                b.Z = 0.3f;
                FinalizeRect(b, padSoft);
                c.Persist.Add(b);
            }

            // ---- hero ring / orbit arc ------------------------------------
            {
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Ring;
                s.Seed = rng.NextU();
                int role;
                {
                    float rr = rng.Next();
                    if (rr < 0.40f) role = 3;
                    else if (rr < 0.70f) role = 2;
                    else if (rr < 0.82f) role = 0;
                    else if (rr < 0.92f) role = 1;
                    else role = 5;
                }
                s.ColorA = role;
                s.ColorB = rng.Chance(0.6f) ? OtherRole(rng, pal, role) : -1;
                s.Bleed = rng.Range(0.35f, 0.7f);
                s.Body = 0.98f;
                s.Alpha = 0.96f;
                s.Irregular = rng.Range(0.65f, 1.0f);
                s.Soft = 0f;
                s.CX = AX + R * rng.Range(0.04f, 0.24f);
                s.CY = AY + R * rng.Range(-0.24f, 0.06f);
                s.RR = R * rng.Range(1.42f, 1.66f);
                s.RBand = R * rng.Range(0.085f, 0.155f);
                s.RStart = rng.Range(0f, 360f);
                s.RSweep = rng.Range(228f, 332f);
                s.RTaper = 0.9f;
                s.Size = s.RR;
                s.Z = 1f;
                FinalizeRect(s, pad);
                c.Persist.Add(s);
                c.RingCX = s.CX; c.RingCY = s.CY; c.RingR = s.RR;
                c.RingBand = s.RBand; c.RingStart = s.RStart; c.RingSweep = s.RSweep;
            }

            // ---- thin outer orbit arc -------------------------------------
            {
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Ring;
                s.Seed = rng.NextU();
                s.ColorA = rng.Chance(0.5f) ? 1 : 0;
                s.ColorB = -1;
                s.Body = 0.62f;
                s.Alpha = 0.62f;
                s.Irregular = 0.8f;
                s.CX = AX + R * rng.Range(-0.2f, 0.25f);
                s.CY = AY + R * rng.Range(-0.25f, 0.2f);
                s.RR = R * rng.Range(1.95f, 2.18f);
                s.RBand = R * rng.Range(0.026f, 0.05f);
                s.RStart = rng.Range(0f, 360f);
                s.RSweep = rng.Range(90f, 172f);
                s.RTaper = 1f;
                s.Size = s.RR;
                s.Z = 2f;
                FinalizeRect(s, pad);
                c.Persist.Add(s);
            }

            // ---- hero disc (dynamic) --------------------------------------
            {
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Disc;
                s.Seed = rng.NextU();
                int role = rng.Chance(0.82f) ? 0 : (rng.Chance(0.55f) ? 1 : 2);
                s.ColorA = role;
                s.ColorB = rng.Chance(0.7f) ? OtherRole(rng, pal, role) : -1;
                s.Bleed = rng.Range(0.35f, 0.75f);
                s.Body = rng.Range(0.72f, 0.88f);
                s.Alpha = 1f;
                s.Irregular = rng.Range(0.55f, 0.82f);
                s.CX = AX + R * rng.Range(-0.06f, 0.06f);
                s.CY = AY + R * rng.Range(-0.06f, 0.06f);
                s.Rx = R * rng.Range(0.94f, 1.03f);
                s.Ry = R * rng.Range(0.92f, 1.02f);
                s.RotDeg = rng.Range(-30f, 30f);
                if (rng.Chance(0.28f))
                {
                    s.CutA = rng.Range(0f, 360f);
                    s.CutD = s.Rx * rng.Range(0.25f, 0.62f);
                }
                s.Size = (s.Rx + s.Ry) * 0.5f;
                s.Z = 10f;
                FinalizeRect(s, pad);
                c.Dynamic.Add(s);
            }

            // ---- hero cut polygon (dynamic) -------------------------------
            {
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Poly;
                s.Seed = rng.NextU();
                int role = rng.Chance(0.55f) ? (rng.Chance(0.5f) ? 2 : 3) : rng.Weighted(pal.Weight);
                s.ColorA = role;
                s.ColorB = rng.Chance(0.65f) ? OtherRole(rng, pal, role) : -1;
                s.Bleed = rng.Range(0.4f, 0.8f);
                s.Body = rng.Range(0.72f, 0.88f);
                s.Alpha = 0.97f;
                s.Irregular = rng.Range(0.5f, 0.8f);
                s.PN = rng.Chance(0.45f) ? 5 : (rng.Chance(0.55f) ? 3 : 4);
                s.PRadius = R * rng.Range(0.66f, 0.86f) * (s.PN == 3 ? 1.08f : 1f);
                s.PRotDeg = rng.Range(2f, 38f);
                s.CX = AX + R * rng.Range(0.34f, 0.78f);
                s.CY = AY + R * rng.Range(0.34f, 0.74f);
                float apo = s.PRadius * (float)Math.Cos(U.PI / s.PN);
                s.CutA = rng.Range(0f, 360f);
                s.CutD = apo * rng.Range(-0.18f, 0.46f);
                if (rng.Chance(0.62f))
                {
                    s.PCut2A = s.CutA + rng.Range(55f, 150f) * (rng.Chance(0.5f) ? 1f : -1f);
                    s.PCut2D = apo * rng.Range(-0.05f, 0.55f);
                }
                s.Size = s.PRadius;
                s.Z = 11f;
                FinalizeRect(s, pad);
                c.Dynamic.Add(s);
                c.PolyCX = s.CX; c.PolyCY = s.CY; c.PolyR = s.PRadius;
            }

            // ---- hero ribbon (dynamic) ------------------------------------
            {
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Ribbon;
                s.Seed = rng.NextU();
                int role = rng.Weighted(new float[] { 0.12f, 0.10f, 0.22f, 0.36f, 0.07f, 0.13f });
                s.ColorA = role;
                s.ColorB = rng.Chance(0.7f) ? OtherRole(rng, pal, role) : -1;
                s.Bleed = rng.Range(0.4f, 0.8f);
                s.Body = rng.Range(0.74f, 0.90f);
                s.Alpha = 0.96f;
                s.Irregular = rng.Range(0.55f, 0.85f);
                s.X0 = Wd * rng.Range(0.075f, 0.135f);
                s.Y0 = AY + R * rng.Range(0.28f, 0.66f);
                s.X1 = AX + R * rng.Range(1.72f, 2.28f);
                s.Y1 = AY - R * rng.Range(0.80f, 1.32f);
                s.Amp = R * rng.Range(0.16f, 0.34f);
                s.Waves = rng.Range(0.55f, 1.02f);
                s.Phase = rng.Range(0f, U.TAU);
                s.Width = R * rng.Range(0.075f, 0.15f);
                s.Size = Math.Max(s.Width * 2.4f, 60f);
                s.Z = 12f;
                FinalizeRect(s, pad);
                c.Dynamic.Add(s);
            }

            // ---- satellite ring in the quiet zone -------------------------
            {
                c.SatX = Wd * rng.Range(0.815f, 0.885f);
                c.SatY = Hd * rng.Range(0.30f, 0.56f);
                c.SatR = rng.Range(23f, 36f);
                WashSpec s = new WashSpec();
                s.Kind = WashKind.Ring;
                s.Seed = rng.NextU();
                s.ColorA = rng.Chance(0.5f) ? 0 : 1;
                s.ColorB = -1;
                s.Body = 0.70f;
                s.Alpha = 0.88f;
                s.Irregular = 0.55f;
                s.CX = c.SatX; s.CY = c.SatY;
                s.RR = c.SatR;
                s.RBand = c.SatR * rng.Range(0.20f, 0.32f);
                s.RStart = rng.Range(0f, 360f);
                s.RSweep = rng.Range(110f, 345f);
                s.RTaper = 0.9f;
                s.Size = s.RR;
                s.Z = 9f;
                FinalizeRect(s, pad);
                c.Persist.Add(s);
            }

            // ---- occupancy grid for the main cluster ----------------------
            const int GW = 36, GH = 22;
            float cw = Wd / GW, chh = Hd / GH;
            bool[] occ = new bool[GW * GH];
            int occCount = 0;
            float maxCov = 0.64f + 0.08f * densityN;

            // mark the fixed big shapes (approximate footprint circles)
            MarkOcc(occ, ref occCount, GW, GH, cw, chh, AX, AY, R * 0.86f);
            MarkOcc(occ, ref occCount, GW, GH, cw, chh, c.RingCX, c.RingCY, c.RingR * 0.80f);
            MarkOcc(occ, ref occCount, GW, GH, cw, chh, c.PolyCX, c.PolyCY, c.PolyR * 0.72f);
            MarkOcc(occ, ref occCount, GW, GH, cw, chh, (AX + c.AX) * 0.5f + R * 0.2f, AY + R * 0.55f, R * 0.75f);

            // ---- extras in the cluster -----------------------------------
            c.ExtraCount = (int)Math.Round(2f + 17f * Math.Pow(densityN, 0.85f));
            int made = 0;
            for (int attempt = 0; attempt < c.ExtraCount * 30 && made < c.ExtraCount; attempt++)
            {
                WashSpec s = MakeExtra(rng, pal, R, AX, AY, ql, Wd, Hd, pad, padSoft);
                if (s == null) continue;
                if (s.RectX < 8f || s.RectY < 8f || s.RectX + s.RectW > Wd - 8f || s.RectY + s.RectH > Hd - 8f) continue;
                if (s.RectX + s.RectW > ql + 6f && s.Kind != WashKind.Ribbon) continue;
                float foot = FootOf(s);
                int add = CountNew(occ, GW, GH, cw, chh, s.CX, s.CY, foot);
                if ((occCount + add) > (int)(maxCov * GW * GH)) continue;
                // ribbons: mark along their length
                if (s.Kind == WashKind.Ribbon)
                {
                    int add2 = 0;
                    for (int k = 0; k <= 8; k++)
                    {
                        float t = k / 8f;
                        float px = s.X0 + (s.X1 - s.X0) * t;
                        float py = s.Y0 + (s.Y1 - s.Y0) * t;
                        add2 += CountNew(occ, GW, GH, cw, chh, px, py, s.Width * 1.2f + 22f);
                    }
                    if ((occCount + add + add2) > (int)(maxCov * GW * GH)) continue;
                    for (int k = 0; k <= 8; k++)
                    {
                        float t = k / 8f;
                        MarkOcc(occ, ref occCount, GW, GH, cw, chh, s.X0 + (s.X1 - s.X0) * t, s.Y0 + (s.Y1 - s.Y0) * t, s.Width * 1.2f + 22f);
                    }
                }
                else
                {
                    MarkOcc(occ, ref occCount, GW, GH, cw, chh, s.CX, s.CY, foot);
                }
                c.Persist.Add(s);
                made++;
            }

            // ---- drifting visitor washes (pool for the lifecycle) ---------
            c.Slots = cfg.Quality == "low" ? Math.Max(2, (int)Math.Ceiling(cfg.Layers * 0.65f)) : cfg.Layers;
            c.PoolSize = c.Slots + 3;
            for (int i = 0; i < c.PoolSize; i++)
            {
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    WashSpec s = MakeVisitor(rng, pal, R, AX, AY, ql, Wd, Hd, pad, padSoft);
                    if (s == null) continue;
                    if (s.RectX < 12f || s.RectY < 12f || s.RectX + s.RectW > ql + 4f || s.RectY + s.RectH > Hd - 12f) continue;
                    c.Visitors.Add(s);
                    break;
                }
            }

            // sort persistent washes by Z, then creation order
            c.Persist.Sort(delegate(WashSpec a, WashSpec b)
            {
                int z = a.Z.CompareTo(b.Z);
                if (z != 0) return z;
                return a.Seq.CompareTo(b.Seq);
            });
            c.Dynamic.Sort(delegate(WashSpec a, WashSpec b) { return a.Z.CompareTo(b.Z); });

            // ---- ink plan: gestures, symbols, sprays, dots ----------------
            c.BuildInkPlan(rng, cfg, pal, bg, densityN, graffitiN, sprayN);

            if (Environment.GetEnvironmentVariable("WATERCOLOR_TRACE") != null)
            {
                Program.Trace("plan AX=" + AX.ToString("0") + " AY=" + AY.ToString("0") + " R=" + R.ToString("0")
                    + " ql=" + ql.ToString("0") + " extras=" + c.ExtraCount + " made=" + made
                    + " slots=" + c.Slots + " visitors=" + c.Visitors.Count
                    + " gestures=" + c.Gestures.Count + " symbols=" + c.Symbols.Count + " sprays=" + c.Sprays.Count + " dots=" + c.Dots.Count);
                for (int i = 0; i < c.Dynamic.Count; i++)
                {
                    WashSpec d = c.Dynamic[i];
                    Program.Trace("  dyn" + i + " " + d.Kind + " role=" + d.ColorA + "/" + d.ColorB + " CX=" + d.CX.ToString("0") + " CY=" + d.CY.ToString("0") + " rect=" + d.RectX.ToString("0") + "," + d.RectY.ToString("0") + " " + d.RectW.ToString("0") + "x" + d.RectH.ToString("0") + " body=" + d.Body.ToString("0.00"));
                }
                for (int i = 0; i < c.Persist.Count; i++)
                {
                    WashSpec d = c.Persist[i];
                    Program.Trace("  p" + i + " " + d.Kind + " z=" + d.Z.ToString("0.0") + " role=" + d.ColorA + "/" + d.ColorB + " CX=" + d.CX.ToString("0") + " CY=" + d.CY.ToString("0") + " body=" + d.Body.ToString("0.00") + " alpha=" + d.Alpha.ToString("0.00"));
                }
            }

            return c;
        }

        private static int CountNew(bool[] occ, int gw, int gh, float cw, float ch, float x, float y, float r)
        {
            int n = 0;
            int x0 = Math.Max(0, (int)((x - r) / cw));
            int x1 = Math.Min(gw - 1, (int)((x + r) / cw));
            int y0 = Math.Max(0, (int)((y - r) / ch));
            int y1 = Math.Min(gh - 1, (int)((y + r) / ch));
            for (int gy = y0; gy <= y1; gy++)
            {
                for (int gx = x0; gx <= x1; gx++)
                {
                    float px = (gx + 0.5f) * cw, py = (gy + 0.5f) * ch;
                    float dx = px - x, dy = py - y;
                    if (dx * dx + dy * dy <= r * r && !occ[gx + gy * gw]) n++;
                }
            }
            return n;
        }

        private static void MarkOcc(bool[] occ, ref int occCount, int gw, int gh, float cw, float ch, float x, float y, float r)
        {
            int x0 = Math.Max(0, (int)((x - r) / cw));
            int x1 = Math.Min(gw - 1, (int)((x + r) / cw));
            int y0 = Math.Max(0, (int)((y - r) / ch));
            int y1 = Math.Min(gh - 1, (int)((y + r) / ch));
            for (int gy = y0; gy <= y1; gy++)
            {
                for (int gx = x0; gx <= x1; gx++)
                {
                    float px = (gx + 0.5f) * cw, py = (gy + 0.5f) * ch;
                    float dx = px - x, dy = py - y;
                    if (dx * dx + dy * dy <= r * r && !occ[gx + gy * gw])
                    {
                        occ[gx + gy * gw] = true;
                        occCount++;
                    }
                }
            }
        }

        private static bool PickClusterCenter(Rng rng, float foot, float AX, float AY, float R, float ql, float Wd, float Hd, out float x, out float y)
        {
            for (int t = 0; t < 24; t++)
            {
                float ang = rng.Range(0f, U.TAU);
                float dist = R * rng.Range(0.42f, 1.72f);
                x = AX + (float)Math.Cos(ang) * dist;
                y = AY + (float)Math.Sin(ang) * dist * 0.9f;
                float loose = foot * 0.72f;
                if (t > 14 || rng.Chance(0.22f))
                {
                    x = rng.Range(0.055f * Wd, ql - loose - 18f);
                    y = rng.Range(0.075f * Hd, 0.93f * Hd);
                }
                if (x - loose < 0.032f * Wd) continue;
                if (x + loose > ql - 8f) continue;
                if (y - loose < 0.04f * Hd) continue;
                if (y + loose > 0.965f * Hd) continue;
                return true;
            }
            x = AX; y = AY;
            return false;
        }

        private static WashSpec MakeExtra(Rng rng, PaletteDef pal, float R, float AX, float AY, float ql, float Wd, float Hd, float pad, float padSoft)
        {
            float roll = rng.Next();
            WashSpec s = new WashSpec();
            s.Seed = rng.NextU();
            s.Seq = rng.RangeI(0, 100000);
            s.Irregular = rng.Range(0.5f, 0.92f);

            if (roll < 0.245f)
            {
                // medium disc, sometimes cut
                s.Kind = WashKind.Disc;
                s.ColorA = rng.Weighted(pal.Weight);
                s.ColorB = rng.Chance(0.55f) ? OtherRole(rng, pal, s.ColorA) : -1;
                s.Bleed = rng.Range(0.3f, 0.7f);
                s.Body = rng.Range(0.70f, 0.88f);
                s.Alpha = rng.Range(0.90f, 1f);
                float rx = R * rng.Range(0.20f, 0.46f);
                s.Rx = rx; s.Ry = rx * rng.Range(0.84f, 1.0f);
                s.RotDeg = rng.Range(0f, 180f);
                if (rng.Chance(0.30f))
                {
                    s.CutA = rng.Range(0f, 360f);
                    s.CutD = s.Rx * rng.Range(0.12f, 0.62f);
                }
                s.Size = rx;
                s.Z = 4.5f;
                float foot = rx * 0.95f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            if (roll < 0.445f)
            {
                // soft wet blob
                s.Kind = WashKind.Blob;
                s.ColorA = rng.Weighted(pal.Weight);
                s.ColorB = rng.Chance(0.6f) ? OtherRole(rng, pal, s.ColorA) : -1;
                s.Bleed = rng.Range(0.35f, 0.75f);
                s.Body = rng.Range(0.50f, 0.66f);
                s.Alpha = rng.Range(0.72f, 0.9f);
                s.Irregular = 1f;
                s.Soft = 1f;
                s.TexScale = 0.68f;
                float rx = R * rng.Range(0.34f, 0.70f);
                s.Rx = rx; s.Ry = rx * rng.Range(0.62f, 0.95f);
                s.RotDeg = rng.Range(0f, 180f);
                s.Size = rx;
                s.Z = 3.6f;
                float foot = rx * 0.9f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, padSoft);
                return s;
            }
            if (roll < 0.665f)
            {
                // cut polygon
                s.Kind = WashKind.Poly;
                s.ColorA = rng.Weighted(pal.Weight);
                s.ColorB = rng.Chance(0.6f) ? OtherRole(rng, pal, s.ColorA) : -1;
                s.Bleed = rng.Range(0.35f, 0.75f);
                s.Body = rng.Range(0.70f, 0.88f);
                s.Alpha = rng.Range(0.9f, 1f);
                s.PN = rng.Chance(0.45f) ? 3 : (rng.Chance(0.55f) ? 4 : 5);
                s.PRadius = R * rng.Range(0.26f, 0.50f) * (s.PN == 3 ? 1.12f : 1f);
                s.PRotDeg = rng.Range(0f, 360f);
                float apo = s.PRadius * (float)Math.Cos(U.PI / s.PN);
                s.CutA = rng.Range(0f, 360f);
                s.CutD = apo * rng.Range(-0.12f, 0.52f);
                if (rng.Chance(0.55f))
                {
                    s.PCut2A = s.CutA + rng.Range(55f, 150f) * (rng.Chance(0.5f) ? 1f : -1f);
                    s.PCut2D = apo * rng.Range(-0.05f, 0.55f);
                }
                s.Size = s.PRadius;
                s.Z = 5.5f;
                float foot = s.PRadius * 0.86f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            if (roll < 0.845f)
            {
                // arc / ring
                s.Kind = WashKind.Ring;
                s.ColorA = rng.Weighted(pal.Weight);
                s.ColorB = rng.Chance(0.5f) ? OtherRole(rng, pal, s.ColorA) : -1;
                s.Bleed = rng.Range(0.3f, 0.65f);
                s.Body = rng.Range(0.78f, 0.98f);
                s.Alpha = rng.Range(0.88f, 1f);
                s.RR = R * rng.Range(0.32f, 1.02f);
                s.RBand = R * rng.Range(0.035f, 0.080f) * (rng.Chance(0.2f) ? 1.5f : 1f);
                s.RStart = rng.Range(0f, 360f);
                s.RSweep = rng.Range(65f, 325f);
                s.RTaper = rng.Range(0.6f, 1f);
                s.Size = s.RR;
                s.Z = 6.2f;
                float foot = (s.RR + s.RBand * 0.5f) * 0.95f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            else
            {
                // short ribbon / brush slash
                s.Kind = WashKind.Ribbon;
                s.ColorA = rng.Weighted(pal.Weight);
                s.ColorB = rng.Chance(0.6f) ? OtherRole(rng, pal, s.ColorA) : -1;
                s.Bleed = rng.Range(0.35f, 0.75f);
                s.Body = rng.Range(0.68f, 0.86f);
                s.Alpha = rng.Range(0.86f, 0.98f);
                float len = R * rng.Range(0.62f, 1.32f);
                float ang = rng.Range(-0.9f, 0.75f);
                float foot = len * 0.36f + R * 0.1f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.X0 = cx - (float)Math.Cos(ang) * len * 0.5f;
                s.Y0 = cy - (float)Math.Sin(ang) * len * 0.5f;
                s.X1 = cx + (float)Math.Cos(ang) * len * 0.5f;
                s.Y1 = cy + (float)Math.Sin(ang) * len * 0.5f;
                s.Amp = R * rng.Range(0.10f, 0.30f);
                s.Waves = rng.Range(0.5f, 1.25f);
                s.Phase = rng.Range(0f, U.TAU);
                s.Width = R * rng.Range(0.055f, 0.115f);
                s.Size = Math.Max(s.Width * 2.6f, 46f);
                s.Z = 7.2f;
                FinalizeRect(s, pad);
                return s;
            }
        }

        private static WashSpec MakeVisitor(Rng rng, PaletteDef pal, float R, float AX, float AY, float ql, float Wd, float Hd, float pad, float padSoft)
        {
            float roll = rng.Next();
            WashSpec s = new WashSpec();
            s.Seed = rng.NextU();
            s.Seq = rng.RangeI(0, 100000);
            s.Alpha = rng.Range(0.88f, 1f);
            s.Irregular = rng.Range(0.55f, 0.95f);
            s.ColorA = rng.Weighted(pal.Weight);
            s.ColorB = rng.Chance(0.65f) ? OtherRole(rng, pal, s.ColorA) : -1;
            s.Bleed = rng.Range(0.35f, 0.8f);

            if (roll < 0.30f)
            {
                s.Kind = WashKind.Disc;
                s.Body = rng.Range(0.68f, 0.86f);
                float rx = R * rng.Range(0.24f, 0.48f);
                s.Rx = rx; s.Ry = rx * rng.Range(0.82f, 1.0f);
                s.RotDeg = rng.Range(0f, 180f);
                if (rng.Chance(0.24f))
                {
                    s.CutA = rng.Range(0f, 360f);
                    s.CutD = s.Rx * rng.Range(0.15f, 0.6f);
                }
                s.Size = rx;
                float foot = rx * 1.1f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            if (roll < 0.53f)
            {
                s.Kind = WashKind.Blob;
                s.Body = rng.Range(0.52f, 0.68f);
                s.Alpha = rng.Range(0.72f, 0.9f);
                s.Irregular = 1f;
                s.Soft = 1f;
                s.TexScale = 0.7f;
                float rx = R * rng.Range(0.38f, 0.72f);
                s.Rx = rx; s.Ry = rx * rng.Range(0.62f, 0.95f);
                s.RotDeg = rng.Range(0f, 180f);
                s.Size = rx;
                float foot = rx * 1.05f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, padSoft);
                return s;
            }
            if (roll < 0.69f)
            {
                s.Kind = WashKind.Ring;
                s.Body = rng.Range(0.78f, 0.98f);
                s.RR = R * rng.Range(0.36f, 0.86f);
                s.RBand = R * rng.Range(0.045f, 0.095f);
                s.RStart = rng.Range(0f, 360f);
                s.RSweep = rng.Range(85f, 310f);
                s.RTaper = rng.Range(0.6f, 1f);
                s.Size = s.RR;
                float foot = (s.RR + s.RBand * 0.5f) * 1.05f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            if (roll < 0.87f)
            {
                s.Kind = WashKind.Poly;
                s.Body = rng.Range(0.72f, 0.90f);
                s.PN = rng.Chance(0.45f) ? 3 : (rng.Chance(0.6f) ? 4 : 5);
                s.PRadius = R * rng.Range(0.30f, 0.54f) * (s.PN == 3 ? 1.1f : 1f);
                s.PRotDeg = rng.Range(0f, 360f);
                float apo = s.PRadius * (float)Math.Cos(U.PI / s.PN);
                s.CutA = rng.Range(0f, 360f);
                s.CutD = apo * rng.Range(-0.15f, 0.5f);
                if (rng.Chance(0.5f))
                {
                    s.PCut2A = s.CutA + rng.Range(55f, 150f) * (rng.Chance(0.5f) ? 1f : -1f);
                    s.PCut2D = apo * rng.Range(-0.05f, 0.55f);
                }
                s.Size = s.PRadius;
                float foot = s.PRadius * 0.95f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.CX = cx; s.CY = cy;
                FinalizeRect(s, pad);
                return s;
            }
            else
            {
                s.Kind = WashKind.Ribbon;
                s.Body = rng.Range(0.68f, 0.88f);
                float len = R * rng.Range(0.72f, 1.34f);
                float ang = rng.Range(-0.85f, 0.65f);
                float foot = len * 0.36f + R * 0.12f;
                float cx, cy;
                if (!PickClusterCenter(rng, foot, AX, AY, R, ql, Wd, Hd, out cx, out cy)) return null;
                s.X0 = cx - (float)Math.Cos(ang) * len * 0.5f;
                s.Y0 = cy - (float)Math.Sin(ang) * len * 0.5f;
                s.X1 = cx + (float)Math.Cos(ang) * len * 0.5f;
                s.Y1 = cy + (float)Math.Sin(ang) * len * 0.5f;
                s.Amp = R * rng.Range(0.12f, 0.30f);
                s.Waves = rng.Range(0.55f, 1.15f);
                s.Phase = rng.Range(0f, U.TAU);
                s.Width = R * rng.Range(0.06f, 0.105f);
                s.Size = Math.Max(s.Width * 2.6f, 46f);
                FinalizeRect(s, pad);
                return s;
            }
        }

        // ---------------- ink plan -----------------------------------------
        private void BuildInkPlan(Rng rng, WcConfig cfg, PaletteDef pal, BgDef bg, float densityN, float graffitiN, float sprayN)
        {
            float Wd = this.Wd, Hd = this.Hd, AX = this.AX, AY = this.AY, R = this.R;
            float ql = this.QuietLeft;

            if (cfg.Graffiti > 0)
            {
                // A long looping calligraphic gesture through the anchor.
                float[][] g1 = new float[][]
                {
                    new float[] { -2.15f, -1.12f }, new float[] { -1.15f, -1.46f }, new float[] { -0.02f, -1.26f },
                    new float[] { 0.68f, -0.50f }, new float[] { 0.58f, 0.40f }, new float[] { -0.14f, 0.92f },
                    new float[] { -0.90f, 0.62f }, new float[] { -0.80f, -0.08f }, new float[] { -0.02f, -0.46f },
                    new float[] { 0.98f, -0.18f }, new float[] { 1.82f, 0.42f }, new float[] { 2.42f, 0.36f }
                };
                StrokeSpec main = MakeGesture(rng, g1, 0.10f, rng.Range(-12f, 12f), rng.Range(6.0f, 8.6f), rng.Range(0.16f, 0.34f), 0.97f, 0);
                main.Role = PickInkRole(rng, bg, true);
                Gestures.Add(main);
                float mainEndX = main.Pts[main.Pts.Count - 1].X;
                float mainEndY = main.Pts[main.Pts.Count - 1].Y;

                if (cfg.Graffiti >= 14)
                {
                    float[][] g2 = new float[][]
                    {
                        new float[] { -2.24f, 0.92f }, new float[] { -1.42f, 1.38f }, new float[] { -0.10f, 1.48f },
                        new float[] { 1.10f, 1.20f }, new float[] { 1.86f, 0.82f }, new float[] { 2.12f, 0.34f }
                    };
                    StrokeSpec second = MakeGesture(rng, g2, 0.12f, rng.Range(-10f, 10f), rng.Range(4.3f, 6.0f), rng.Range(0.30f, 0.52f), 0.88f, 0);
                    second.Role = PickInkRole(rng, bg, false);
                    Gestures.Add(second);
                }
                if (cfg.Graffiti >= 62)
                {
                    float[][] g3 = new float[][]
                    {
                        new float[] { 1.30f, -1.62f }, new float[] { 1.68f, -1.30f }, new float[] { 1.38f, -0.98f },
                        new float[] { 1.88f, -0.62f }, new float[] { 2.18f, -0.82f }
                    };
                    StrokeSpec third = MakeGesture(rng, g3, 0.10f, rng.Range(-15f, 15f), rng.Range(3.4f, 4.8f), rng.Range(0.45f, 0.68f), 0.84f, 0);
                    third.Role = PickInkRole(rng, bg, false);
                    Gestures.Add(third);
                }

                // short dry-brush flicks
                int flicks = U.ClampI((int)Math.Round(graffitiN * 3.2f), 1, 3);
                for (int i = 0; i < flicks; i++)
                {
                    float ang = rng.Range(0f, U.TAU);
                    float rr = R * rng.Range(1.15f, 1.6f);
                    float cx = AX + (float)Math.Cos(ang) * rr;
                    float cy = AY + (float)Math.Sin(ang) * rr * 0.9f;
                    if (cx > ql - 24f) cx = ql - 24f - rng.Range(0f, 50f);
                    float len = rng.Range(46f, 86f);
                    float a2 = rng.Range(-0.9f, 0.9f);
                    StrokeSpec st = new StrokeSpec();
                    st.Kind = 1;
                    st.Seed = rng.NextU();
                    st.Pts.Add(new PointF(cx - (float)Math.Cos(a2) * len * 0.5f, cy - (float)Math.Sin(a2) * len * 0.5f));
                    st.Pts.Add(new PointF(cx + rng.Signed() * 8f, cy + rng.Signed() * 8f));
                    st.Pts.Add(new PointF(cx + (float)Math.Cos(a2) * len * 0.5f, cy + (float)Math.Sin(a2) * len * 0.5f));
                    st.Width = rng.Range(4.6f, 8.4f);
                    st.Dry = rng.Range(0.72f, 0.96f);
                    st.Alpha = 0.78f;
                    st.Role = PickInkRole(rng, bg, false);
                    Gestures.Add(st);
                }

                // abstract, friendly symbols (no letters, no tags)
                int symN = U.ClampI((int)Math.Round(1f + graffitiN * 5f), 1, 6);
                float[][] spots = new float[][]
                {
                    new float[] { 1.66f, -1.16f }, new float[] { -1.58f, -1.22f }, new float[] { 1.62f, 0.90f },
                    new float[] { -1.52f, 0.92f }, new float[] { 0.16f, -1.86f }, new float[] { 2.12f, -0.22f },
                    new float[] { -0.92f, 1.78f }, new float[] { 1.02f, 1.58f }
                };
                bool[] used = new bool[spots.Length];
                bool[] usedType = new bool[7];
                for (int i = 0; i < symN; i++)
                {
                    int k = -1;
                    for (int tr = 0; tr < 20; tr++)
                    {
                        int cand = rng.RangeI(0, spots.Length - 1);
                        if (!used[cand]) { k = cand; break; }
                    }
                    if (k < 0) continue;
                    used[k] = true;
                    float sx = AX + spots[k][0] * R + rng.Signed() * R * 0.10f;
                    float sy = AY + spots[k][1] * R + rng.Signed() * R * 0.10f;
                    if (sx < 26f) sx = 26f;
                    if (sx > ql - 26f) sx = ql - 26f;
                    if (sy < 26f) sy = 26f;
                    if (sy > Hd - 26f) sy = Hd - 26f;
                    int type = -1;
                    for (int tr = 0; tr < 20; tr++)
                    {
                        int cand = rng.RangeI(0, 6);
                        if (!usedType[cand]) { type = cand; break; }
                    }
                    if (type < 0) type = rng.RangeI(0, 6);
                    usedType[type] = true;
                    SymbolSpec sym = new SymbolSpec();
                    sym.Type = type;
                    sym.X = sx; sym.Y = sy;
                    sym.Size = rng.Range(15f, 25f);
                    sym.RotDeg = rng.Range(-25f, 25f);
                    sym.Alpha = rng.Range(0.78f, 0.93f);
                    sym.Role = PickInkRole(rng, bg, false);
                    Symbols.Add(sym);
                }

                // one shy mark in the quiet zone, near the satellite
                if (rng.Chance(0.8f))
                {
                    SymbolSpec sym = new SymbolSpec();
                    sym.Type = rng.Chance(0.5f) ? 0 : 4;
                    sym.X = U.Clamp(SatX + SatR * rng.Range(2.0f, 3.4f), 30f, Wd - 30f);
                    sym.Y = U.Clamp(SatY + SatR * rng.Range(-2.4f, -1.40f), 30f, Hd - 30f);
                    sym.Size = rng.Range(9f, 13f);
                    sym.RotDeg = rng.Range(-20f, 20f);
                    sym.Alpha = rng.Range(0.50f, 0.68f);
                    sym.Role = rng.Chance(0.5f) ? 1 : 0;
                    Symbols.Add(sym);
                }
            }

            // spray speckles (independent of graffiti: their own setting)
            if (cfg.Spray > 0)
            {
                int clusters = U.ClampI((int)Math.Round(1f + sprayN * 4f), 1, 5);
                float[] sx = new float[]
                {
                    AX + R * 1.62f, AX + R * 0.72f, AX - R * 1.36f, AX + R * 1.86f, AX + R * 0.10f
                };
                float[] sy = new float[]
                {
                    AY - R * 1.10f, AY - R * 1.42f, AY + R * 1.06f, AY - R * 0.30f, AY + R * 1.24f
                };
                for (int i = 0; i < clusters; i++)
                {
                    SpraySpec sp = new SpraySpec();
                    sp.Seed = rng.NextU();
                    sp.X = sx[i] + rng.Signed() * R * 0.22f;
                    sp.Y = sy[i] + rng.Signed() * R * 0.22f;
                    if (sp.X > Wd - 70f) sp.X = Wd - 70f;
                    if (sp.X < 60f) sp.X = 60f;
                    if (sp.Y > Hd - 60f) sp.Y = Hd - 60f;
                    if (sp.Y < 60f) sp.Y = 60f;
                    sp.RX = rng.Range(46f, 104f);
                    sp.RY = rng.Range(26f, 58f);
                    sp.RotDeg = rng.Range(-60f, 60f);
                    sp.Count = (int)Math.Round(U.Lerp(10f, 60f, sprayN)) + rng.RangeI(0, 8);
                    sp.Role = rng.Chance(0.5f) ? 0 : (rng.Chance(0.5f) ? 1 : 3);
                    sp.Alpha = 0.50f + 0.42f * sprayN;
                    sp.Mist = rng.Range(0.5f, 1f);
                    Sprays.Add(sp);
                }
            }

            // constellation dots / crosses / tiny rings
            int dotN = (int)Math.Round(U.Lerp(6f, 28f, densityN));
            for (int i = 0; i < dotN; i++)
            {
                DotSpec d = new DotSpec();
                float roll = rng.Next();
                if (roll < 0.54f)
                {
                    float ang = rng.Range(0f, U.TAU);
                    float rad = R * rng.Range(1.22f, 2.16f);
                    d.X = AX + (float)Math.Cos(ang) * rad;
                    d.Y = AY + (float)Math.Sin(ang) * rad * 0.93f;
                }
                else if (roll < 0.78f)
                {
                    d.X = SatX + rng.Signed() * rng.Range(SatR * 1.6f, SatR * 5.2f);
                    d.Y = SatY + rng.Signed() * rng.Range(SatR * 1.6f, SatR * 4.6f);
                }
                else
                {
                    d.X = rng.Range(0.06f * Wd, ql - 30f);
                    d.Y = rng.Range(0.07f * Hd, 0.93f * Hd);
                }
                if (d.X < 14f || d.X > Wd - 14f || d.Y < 14f || d.Y > Hd - 14f) continue;
                d.R = rng.Range(0.9f, 2.3f);
                d.Role = rng.Chance(0.65f) ? 1 : (rng.Chance(0.5f) ? 0 : 3);
                d.Alpha = rng.Range(0.28f, 0.62f);
                float tt = rng.Next();
                d.Type = tt < 0.84f ? 0 : (tt < 0.94f ? 1 : 2);
                if (d.Type != 0) d.R *= 1.9f;
                Dots.Add(d);
            }
        }

        private static int PickInkRole(Rng rng, BgDef bg, bool bold)
        {
            if (bg.Dark) return rng.Weighted(InkRoleWeights);
            // On warm paper: darker inks; cream becomes a warm graphite tone.
            return rng.Weighted(new float[] { 0.32f, 0.22f, 0.14f, 0.14f, 0.06f, 0.12f });
        }

        private StrokeSpec MakeGesture(Rng rng, float[][] basePts, float jitter, float rotDeg, float width, float dry, float alpha, int kind)
        {
            StrokeSpec st = new StrokeSpec();
            st.Kind = kind;
            st.Seed = rng.NextU();
            st.Width = width;
            st.Dry = dry;
            st.Alpha = alpha;
            float rot = rotDeg * U.PI / 180f;
            float cs = (float)Math.Cos(rot), sn = (float)Math.Sin(rot);
            float Wd = this.Wd, Hd = this.Hd;
            for (int i = 0; i < basePts.Length; i++)
            {
                float bx = basePts[i][0] + rng.Signed() * jitter;
                float by = basePts[i][1] + rng.Signed() * jitter;
                float x = AX + (bx * cs - by * sn) * R;
                float y = AY + (bx * sn + by * cs) * R;
                if (x < 16f) x = 16f;
                if (x > Wd - 16f) x = Wd - 16f;
                if (y < 16f) y = 16f;
                if (y > Hd - 16f) y = Hd - 16f;
                st.Pts.Add(new PointF(x, y));
            }
            return st;
        }
    }

    // ---------------------------------------------------------------------
    //  Generation parameters shared by the textures
    // ---------------------------------------------------------------------
    class GenParams
    {
        public WcConfig Cfg;
        public PaletteDef Pal;
        public BgDef Bg;
        public float Sc = 1f;
        public float DiffN, EdgeN, GranN, AlphaMul;
        public int Octaves = 3;
        public int Quality = 1;
        public float[] Grain;
    }

    // ---------------------------------------------------------------------
    //  Watercolour wash textures.  Every pixel is painted once at startup:
    //  irregular wet boundary, transparent layers, pigment pooling at the
    //  edge, backruns / tide lines, granulation, colour bleed.  During the
    //  show these finished textures are only blitted (no per-pixel work).
    // ---------------------------------------------------------------------
    static class TextureFactory
    {
        private static Color BlendPig(Color a, Color b, float t)
        {
            return U.Mix(a, b, t);
        }

        public static Bitmap MakeWash(WashSpec s, GenParams gp)
        {
            float sc = gp.Sc;
            bool dark = gp.Bg.Dark;
            float texScale = s.TexScale > 0.05f ? s.TexScale : 1f;
            int gw = Math.Max(2, (int)Math.Round(s.RectW * sc * texScale));
            int gh = Math.Max(2, (int)Math.Round(s.RectH * sc * texScale));
            int fw = Math.Max(2, (int)Math.Round(s.RectW * sc));
            int fh = Math.Max(2, (int)Math.Round(s.RectH * sc));

            Color pigA = gp.Pal.Pig(s.ColorA, dark);
            Color pigB = s.ColorB >= 0 ? gp.Pal.Pig(s.ColorB, dark) : pigA;
            Color tintRef = dark ? Color.FromArgb(250, 241, 223) : gp.Bg.Base;
            float tintMix = dark ? 0.42f : 0.58f;
            Color deepRef = dark ? Color.White : Color.FromArgb(6, 8, 8);
            float deepMix = dark ? 0.10f : 0.18f;

            // ---- brush-wash constants (design px) --------------------------
            float featherBase = U.Lerp(9.0f, 1.15f, gp.EdgeN) + gp.DiffN * 4.2f;
            float feather = featherBase * (1f + 1.6f * s.Soft);
            float rimStrength = U.Lerp(0.10f, 1.55f, gp.EdgeN) * (1f - 0.55f * s.Soft);
            float rimW = U.Lerp(7.0f, 2.0f, gp.EdgeN) * (1f + 0.5f * s.Soft);
            float rimOff = U.Lerp(1.5f, 3.2f, gp.EdgeN);
            float haloW = (1.2f + 11f * gp.DiffN) * (1f + 0.8f * s.Soft);
            float haloAmt = (0.10f + 0.68f * gp.DiffN) * (1f + 0.5f * s.Soft);
            float cull = feather + haloW * 3.4f + 8f;
            float nf = Math.Max(18f, s.Size * 0.85f);
            float invSX = s.RectW / gw, invSY = s.RectH / gh;
            float gPx = gp.Grain != null ? sc * texScale : 1f;

            int gox = (int)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 17, 99u) * 511f);
            int goy = (int)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 29, 77u) * 511f);

            float rotRad = s.RotDeg * U.PI / 180f;
            float rc = (float)Math.Cos(rotRad), rs = (float)Math.Sin(rotRad);
            float cutRad = s.CutA * U.PI / 180f;
            float cc = (float)Math.Cos(cutRad), ccs = (float)Math.Sin(cutRad);
            float cut2Rad = s.PCut2A * U.PI / 180f;
            float c2c = (float)Math.Cos(cut2Rad), c2s = (float)Math.Sin(cut2Rad);
            float ppRot = s.PRotDeg * U.PI / 180f;

            float bdx = s.X1 - s.X0, bdy = s.Y1 - s.Y0;
            float blen = (float)Math.Sqrt(bdx * bdx + bdy * bdy);
            if (blen < 1f) blen = 1f;
            float bux = bdx / blen, buy = bdy / blen;
            float bpx = -buy, bpy = bux;

            float avgR = (s.Rx + s.Ry) * 0.5f;
            float apo = s.PRadius * (float)Math.Cos(U.PI / Math.Max(3, s.PN));
            float sweepRad = s.RSweep * U.PI / 180f;
            float startRad = s.RStart * U.PI / 180f;
            float arcLen = sweepRad * s.RR;
            bool fullArc = s.RSweep >= 358f;

            int[] pix = new int[gw * gh];

            for (int py = 0; py < gh; py++)
            {
                float dy = s.RectY + (py + 0.5f) * invSY;
                for (int px = 0; px < gw; px++)
                {
                    float dx = s.RectX + (px + 0.5f) * invSX;
                    float sd;
                    bool onCut = false;

                    // ================= shape SDF (design px) =================
                    if (s.Kind == WashKind.Disc || s.Kind == WashKind.Blob)
                    {
                        float qx = dx - s.CX, qy = dy - s.CY;
                        float ux = qx * rc + qy * rs;
                        float uy = -qx * rs + qy * rc;
                        float rn = (float)Math.Sqrt((ux * ux) / (s.Rx * s.Rx) + (uy * uy) / (s.Ry * s.Ry));
                        float raw = (rn - 1f) * avgR;
                        float cutSd = 1e9f;
                        if (s.CutD < 1e8f) cutSd = qx * cc + qy * ccs - s.CutD;
                        float rawFull = cutSd > raw ? cutSd : raw;
                        if (rawFull > cull + avgR * 0.24f) continue;
                        float n1 = Noise.Fbm(dx / (avgR * 0.62f) + 3.1f, dy / (avgR * 0.62f) + 1.7f, gp.Octaves, s.Seed) - 0.5f;
                        float n2 = Noise.Fbm(dx / (avgR * 0.19f) + 8.2f, dy / (avgR * 0.19f) + 4.4f, 2, s.Seed + 17u) - 0.5f;
                        sd = raw + n1 * avgR * 0.46f * s.Irregular + n2 * avgR * 0.13f * s.Irregular;
                        if (cutSd > sd) { sd = cutSd; onCut = true; }
                    }
                    else if (s.Kind == WashKind.Ring)
                    {
                        float qx = dx - s.CX, qy = dy - s.CY;
                        float rr = (float)Math.Sqrt(qx * qx + qy * qy);
                        float ang = (float)Math.Atan2(qy, qx);
                        float a = ang - startRad;
                        a = a - (float)Math.Floor(a / U.TAU) * U.TAU;
                        float sa = a * s.RR - arcLen * 0.5f;
                        float alt = sa > 0f ? sa - U.TAU * s.RR : sa + U.TAU * s.RR;
                        if (Math.Abs(alt) < Math.Abs(sa)) sa = alt;
                        if (fullArc) sa = 0f;
                        float absSa = Math.Abs(sa);
                        float dArc = absSa > arcLen * 0.5f ? absSa - arcLen * 0.5f : 0f;
                        float dr = rr - s.RR;
                        float raw = (float)Math.Sqrt(dr * dr + dArc * dArc) - s.RBand * 0.75f;
                        if (raw > cull + s.RBand * 0.5f + s.RR * 0.11f * s.Irregular) continue;

                        float radWob = (Noise.Fbm(dx / (s.RR * 0.72f) + 2.3f, dy / (s.RR * 0.72f) + 5.1f, 2, s.Seed) - 0.5f) * s.RR * 0.06f * s.Irregular
                                     + (Noise.Fbm(dx / (s.RR * 0.24f) + 9.2f, dy / (s.RR * 0.24f) + 3.4f, 2, s.Seed + 9u) - 0.5f) * s.RR * 0.022f * s.Irregular;
                        float halfBand = s.RBand * 0.5f * (0.68f + 0.64f * Noise.Fbm(dx / (s.RR * 0.95f) + 3.3f, dy / (s.RR * 0.95f) + 7.1f, 2, s.Seed + 13u));
                        if (!fullArc)
                        {
                            float taperLen = Math.Min(arcLen * 0.46f, s.RBand * 2.2f + s.RR * 0.22f * s.RTaper);
                            float endDist = arcLen * 0.5f - absSa;
                            float tp = U.Smooth(0f, taperLen, endDist);
                            halfBand *= 0.16f + 0.84f * tp;
                        }
                        float rad = rr - radWob;
                        float fine = (Noise.Fbm(dx / 12f + 4.7f, dy / 12f + 1.3f, 1, s.Seed + 21u) - 0.5f) * 2.4f * s.Irregular;
                        sd = (float)Math.Sqrt((rad - s.RR) * (rad - s.RR) + dArc * dArc) - halfBand + fine;
                    }
                    else if (s.Kind == WashKind.Poly)
                    {
                        float qx = dx - s.CX, qy = dy - s.CY;
                        float r = (float)Math.Sqrt(qx * qx + qy * qy);
                        float a = (float)Math.Atan2(qy, qx) - ppRot;
                        float seg = U.TAU / s.PN;
                        a = a - seg * (float)Math.Floor(a / seg + 0.5f);
                        float rawPoly = r * (float)Math.Cos(a) - apo;
                        float cut1 = 1e9f, cut2 = 1e9f;
                        if (s.CutD < 1e8f) cut1 = qx * cc + qy * ccs - s.CutD;
                        if (s.PCut2D < 1e8f) cut2 = qx * c2c + qy * c2s - s.PCut2D;
                        float rawFull = rawPoly;
                        if (cut1 > rawFull) rawFull = cut1;
                        if (cut2 > rawFull) rawFull = cut2;
                        if (rawFull > cull + s.PRadius * 0.28f) continue;
                        float n1 = Noise.Fbm(dx / (s.PRadius * 0.50f) + 6.1f, dy / (s.PRadius * 0.50f) + 2.7f, gp.Octaves, s.Seed) - 0.5f;
                        float n2 = Noise.Fbm(dx / (s.PRadius * 0.16f) + 1.2f, dy / (s.PRadius * 0.16f) + 9.4f, 2, s.Seed + 9u) - 0.5f;
                        sd = rawPoly + n1 * s.PRadius * 0.24f * s.Irregular + n2 * s.PRadius * 0.06f * s.Irregular;
                        if (cut1 > sd) { sd = cut1; onCut = true; }
                        if (cut2 > sd) { sd = cut2; onCut = true; }
                    }
                    else // Ribbon
                    {
                        float along = ((dx - s.X0) * bux + (dy - s.Y0) * buy) / blen;
                        float u = U.Clamp01(along);
                        float ssin = (float)Math.Sin(Math.PI * u);
                        if (ssin < 0f) ssin = 0f;
                        float off = s.Amp * (float)Math.Sin(U.TAU * s.Waves * u + s.Phase) * (float)Math.Pow(ssin, 0.75f);
                        float ccx = s.X0 + bux * blen * u + bpx * off;
                        float ccy = s.Y0 + buy * blen * u + bpy * off;
                        float ddx = dx - ccx, ddy = dy - ccy;
                        float dist = (float)Math.Sqrt(ddx * ddx + ddy * ddy);
                        float raw = dist - s.Width * 0.72f;
                        if (raw > cull + s.Width * 0.25f) continue;
                        float prof = (float)Math.Pow(ssin, 0.55f);
                        float wv = 0.06f + 0.94f * prof;
                        wv *= 0.80f + 0.40f * Noise.Fbm(u * 3.4f + 5.2f, s.Seed * 0.0011f, 2, s.Seed + 3u);
                        float halfW = s.Width * 0.5f * wv;
                        float wob = (Noise.Fbm(dx / (s.Width * 1.4f) + 7.6f, dy / (s.Width * 1.4f) + 2.8f, 2, s.Seed + 7u) - 0.5f) * s.Width * 0.36f * s.Irregular;
                        sd = dist - halfW + wob;
                    }

                    // ================ watercolour chemistry ==================
                    float inside = 1f - U.Smooth(-feather, feather, sd);
                    float sdPos = sd > 0f ? sd : 0f;
                    float haloBase = (sd > -feather * 0.5f && haloW > 0.01f) ? (float)Math.Exp(-sdPos / haloW) : 0f;
                    if (inside < 0.0008f && haloBase * haloAmt < 0.004f) continue;

                    float nLow = Noise.Fbm(dx / nf + 4.3f, dy / nf + 1.9f, gp.Octaves, s.Seed + 31u);
                    float nMott = Noise.Fbm(dx / (nf * 0.34f) + 8.7f, dy / (nf * 0.34f) + 2.2f, 2, s.Seed + 47u) - 0.5f;
                    float mott = 0.62f + 0.72f * nLow + 0.26f * nMott;
                    float lx = (dx - s.CX) / Math.Max(1f, s.Size);
                    float ly = (dy - s.CY) / Math.Max(1f, s.Size);
                    float grad = 0.90f + 0.20f * (lx * 0.6f + ly * 0.8f);
                    float c = inside * s.Body * mott * grad;
                    float dIn = -sd;

                    // pigment pooling: a darker / more saturated tide just inside the edge
                    float rim = 0f;
                    if (inside > 0.001f && rimStrength > 0.01f)
                    {
                        float rn = Noise.Fbm(dx / (nf * 0.5f) + 7.7f, dy / (nf * 0.5f) + 3.1f, 2, s.Seed + 55u);
                        float dirW = 0.55f + 0.60f * U.Clamp01(0.5f + 0.5f * ly);
                        float rw = Math.Max(0.5f, rimW);
                        float rd = (dIn - rimOff) / rw;
                        float rimShape = (float)Math.Exp(-0.5f * rd * rd);
                        rim = rimShape * rimStrength * (0.45f + 0.95f * rn) * dirW * (onCut ? 1.35f : 1f);
                        c += inside * rim * s.Body * 1.15f;
                    }

                    // backruns: washed-out blooms with a darker tide ring
                    float bloomAmt = (0.30f + 0.70f * gp.DiffN) * s.Bloom;
                    if (bloomAmt > 0.02f && s.Soft < 0.9f && inside > 0.01f)
                    {
                        int nB = 1 + (int)(gp.DiffN * 2.8f + 0.5f);
                        if (gp.Quality == 0) nB = Math.Min(nB, 2);
                        else if (gp.Quality == 2) nB = nB + 1;
                        float bs = Math.Max(26f, s.Size);
                        for (int bi = 0; bi < nB; bi++)
                        {
                            float r1 = Noise.Hash(bi, 11, s.Seed + 71u);
                            float r2 = Noise.Hash(bi, 23, s.Seed + 72u);
                            float r3 = Noise.Hash(bi, 37, s.Seed + 73u);
                            float bx = s.CX + (r1 - 0.5f) * bs * 1.12f;
                            float by = s.CY + (r2 - 0.5f) * bs * 1.12f;
                            float br = bs * (0.15f + 0.26f * r3);
                            float ddx = dx - bx, ddy = dy - by;
                            float dd = (float)Math.Sqrt(ddx * ddx + ddy * ddy) / br;
                            float wob = (Noise.Value(dx / (br * 0.55f) + bi * 3.3f, dy / (br * 0.55f) + bi * 1.7f, s.Seed + 80u + (uint)bi) - 0.5f) * 0.62f;
                            float e = 1f - dd + wob;
                            if (e > -0.3f)
                            {
                                float inner = U.Smooth(0f, 0.25f, e);
                                float tide = (float)Math.Exp(-((e - 0.03f) * (e - 0.03f)) / (2f * 0.07f * 0.07f));
                                c *= 1f - 0.42f * bloomAmt * inner * inside;
                                c += tide * bloomAmt * s.Body * 0.80f * inside;
                            }
                        }
                    }

                    // colour bleed: second pigment seeps in from one side / the halo
                    float wB = 0f;
                    if (s.ColorB >= 0)
                    {
                        float bn = Noise.Fbm(dx / (nf * 0.9f) + 13.7f, dy / (nf * 0.9f) + 5.1f, 2, s.Seed + 61u);
                        wB = s.Bleed * (0.20f + 0.90f * U.Smooth(0.30f, 0.78f, bn));
                        wB = Math.Min(0.85f, wB + rim * 0.22f);
                        if (sd > 5f) wB = Math.Min(1f, wB + 0.5f);
                        wB = U.Clamp01(wB);
                    }

                    // wet halo feathering out beyond the edge
                    float halo = 0f;
                    if (haloBase > 0f)
                    {
                        float hn = Noise.Fbm(dx / (nf * 0.8f) + 21.3f, dy / (nf * 0.8f) + 11.7f, 2, s.Seed + 67u);
                        halo = haloBase * haloAmt * (0.35f + 0.9f * hn) * s.Body * 0.85f * (1f - inside);
                        c += halo;
                    }

                    // granulation: pigment settles into the paper tooth
                    float g = 0f;
                    if (gp.GranN > 0.005f)
                    {
                        int gx = (int)(dx * sc) + gox, gy = (int)(dy * sc) + goy;
                        g = Noise.GrainAt(gp.Grain, gx, gy);
                        float gf = g - 0.5f;
                        c *= 1f + gp.GranN * gf * 1.45f;
                        c *= 1f - gp.GranN * 0.16f * (1f - g);
                        // sparse pigment precipitates
                        float spk = Noise.Hash(gx * 7 + 3, gy * 13 + 5, s.Seed + 93u);
                        if (spk > 1f - gp.GranN * 0.060f)
                            c += gp.GranN * (0.20f + 0.55f * g) * (0.30f + 0.70f * inside + 0.4f * rim);
                    }
                    if (c < 0f) c = 0f;
                    if (c < 0.0012f) continue;

                    float colMix = U.Clamp01(c * 0.95f + (g - 0.5f) * gp.GranN * 0.5f);
                    Color pig = s.ColorB >= 0 ? U.Mix(pigA, pigB, wB) : pigA;
                    Color tint = U.Mix(pig, tintRef, tintMix);
                    Color deep = U.Mix(pig, deepRef, deepMix);
                    Color col = U.Mix(tint, deep, U.Smooth(0.10f, 0.92f, colMix));

                    float alpha = (1f - (float)Math.Exp(-1.40f * c)) * s.Alpha * gp.AlphaMul;
                    if (alpha > 0.965f) alpha = 0.965f;
                    if (alpha < 0.004f) continue;
                    int ai = (int)(alpha * 255f + 0.5f);
                    pix[px + py * gw] = (ai << 24) | (col.R << 16) | (col.G << 8) | col.B;
                }
            }

            Bitmap gen = new Bitmap(gw, gh, PixelFormat.Format32bppArgb);
            BitmapData bd = gen.LockBits(new Rectangle(0, 0, gw, gh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                Marshal.Copy(pix, 0, bd.Scan0, gw * gh);
            }
            finally
            {
                gen.UnlockBits(bd);
            }

            if (gw == fw && gh == fh) return gen;

            Bitmap final = new Bitmap(fw, fh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(final))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(gen, new Rectangle(0, 0, fw, fh), 0, 0, gw, gh, GraphicsUnit.Pixel);
            }
            gen.Dispose();
            return final;
        }
    }

    // ---------------------------------------------------------------------
    //  Paper, ghost desktop, slow flowing colour fields and exit bloom
    // ---------------------------------------------------------------------
    static class BackdropFactory
    {
        private static void MixInto(ref float r, ref float g, ref float b, Color target, float t)
        {
            if (t <= 0f) return;
            if (t > 1f) t = 1f;
            r += (target.R - r) * t;
            g += (target.G - g) * t;
            b += (target.B - b) * t;
        }

        public static Bitmap MakePaper(int W, int H, float sc, WcConfig cfg, PaletteDef pal, BgDef bg, Bitmap capturedDesktop, uint seed)
        {
            bool dark = bg.Dark;
            int pw = Math.Max(180, W / 3);
            int ph = Math.Max(110, H / 3);
            int[] low = new int[pw * ph];
            for (int py = 0; py < ph; py++)
            {
                float v = (py + 0.5f) / ph;
                for (int px = 0; px < pw; px++)
                {
                    float u = (px + 0.5f) / pw;
                    float du = u * 1440f, dv = v * 860f;
                    float n1 = Noise.Fbm(du / 430f + 2.7f, dv / 430f + 4.2f, 3, seed);
                    float n2 = Noise.Fbm(du / 120f + 11.3f, dv / 120f + 7.9f, 2, seed + 5u);
                    float warm = U.Clamp01((n1 - 0.44f) * 1.2f + 0.38f * (1f - (u * 0.55f + v * 0.45f)));
                    float cool = U.Clamp01((n2 - 0.44f) * 1.0f + 0.34f * (u * 0.45f + v * 0.55f));
                    float r = bg.Base.R, g = bg.Base.G, b = bg.Base.B;
                    MixInto(ref r, ref g, ref b, bg.Warm, warm * (dark ? 0.62f : 0.55f));
                    MixInto(ref r, ref g, ref b, bg.Cool, cool * (dark ? 0.55f : 0.5f));
                    float gx = u - 0.16f, gy = v - 0.10f;
                    float glow = (float)Math.Exp(-(gx * gx * 2.2f + gy * gy * 3.0f));
                    MixInto(ref r, ref g, ref b, bg.Glow, glow * (dark ? 0.55f : 0.78f));
                    float ex = u * 2f - 1f, ey = v * 2f - 1f;
                    float vig = U.Clamp01((float)Math.Sqrt(ex * ex * 0.82f + ey * ey * 0.9f) * 0.80f);
                    MixInto(ref r, ref g, ref b, bg.Vignette, vig * vig * (dark ? 0.58f : 0.32f));
                    float br = 0.90f + 0.20f * (n1 * 0.55f + n2 * 0.45f);
                    r *= br; g *= br; b *= br;
                    low[px + py * pw] = (255 << 24)
                        | (U.ClampI((int)(r + 0.5f), 0, 255) << 16)
                        | (U.ClampI((int)(g + 0.5f), 0, 255) << 8)
                        | U.ClampI((int)(b + 0.5f), 0, 255);
                }
            }
            Bitmap lowBmp = new Bitmap(pw, ph, PixelFormat.Format32bppArgb);
            BitmapData lbd = lowBmp.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(low, 0, lbd.Scan0, pw * ph); }
            finally { lowBmp.UnlockBits(lbd); }

            Bitmap paper = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(paper))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(lowBmp, new Rectangle(0, 0, W, H), 0, 0, pw, ph, GraphicsUnit.Pixel);
            }
            lowBmp.Dispose();

            // ---- ghost of the desktop (captured or synthesised) -----------
            Bitmap small = null;
            try
            {
                int sw = 112;
                int sh = Math.Max(8, (int)Math.Round(sw * (float)H / W));
                small = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb);
                if (capturedDesktop != null && capturedDesktop.Width > 2 && capturedDesktop.Height > 2)
                {
                    using (Graphics sg = Graphics.FromImage(small))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        sg.PixelOffsetMode = PixelOffsetMode.Half;
                        sg.DrawImage(capturedDesktop, new Rectangle(0, 0, sw, sh), 0, 0, capturedDesktop.Width, capturedDesktop.Height, GraphicsUnit.Pixel);
                    }
                }
                else
                {
                    using (Bitmap syn = MakeSyntheticDesk(sw, sh, pal, bg, seed))
                    {
                        using (Graphics sg = Graphics.FromImage(small))
                        {
                            sg.CompositingMode = CompositingMode.SourceCopy;
                            sg.DrawImageUnscaled(syn, 0, 0);
                        }
                    }
                }
                float ghostAlpha = dark ? 0.150f : 0.115f;
                using (Graphics g = Graphics.FromImage(paper))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix33 = ghostAlpha;
                    ia.SetColorMatrix(cm);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(small, new Rectangle(0, 0, W, H), 0, 0, small.Width, small.Height, GraphicsUnit.Pixel, ia);
                }
            }
            catch { }
            finally
            {
                if (small != null) { try { small.Dispose(); } catch { } }
            }

            // ---- full-resolution paper tooth + fibres ---------------------
            BitmapData bd = paper.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride;
                byte[] row = new byte[stride];
                for (int y = 0; y < H; y++)
                {
                    Marshal.Copy(bd.Scan0 + y * stride, row, 0, stride);
                    for (int x = 0; x < W; x++)
                    {
                        int i = x * 4;
                        float t1 = Noise.Value(x * 0.68f + 13f, y * 0.68f + 7f, seed + 201u);
                        float t2 = Noise.Hash(x, y, seed + 203u);
                        float tooth = 0.58f * t1 + 0.42f * t2;
                        float fib = Noise.Fbm(x / 24f + 2f, y / 4.2f + 1f, 1, seed + 205u) - 0.5f;
                        float delta = (tooth - 0.5f) * (dark ? 13f : 10f) + fib * (dark ? 5.5f : 4.5f);
                        int rr = U.ClampI((int)(row[i + 2] + delta + 0.5f), 0, 255);
                        int gg = U.ClampI((int)(row[i + 1] + delta + 0.5f), 0, 255);
                        int bb = U.ClampI((int)(row[i] + delta * (dark ? 1.0f : 1.05f) + 0.5f), 0, 255);
                        row[i] = (byte)bb; row[i + 1] = (byte)gg; row[i + 2] = (byte)rr;
                    }
                    Marshal.Copy(row, 0, bd.Scan0 + y * stride, stride);
                }
            }
            finally
            {
                paper.UnlockBits(bd);
            }

            // a few long paper fibres, very quiet
            try
            {
                Rng rng = new Rng(seed ^ 0xF1B3E5u);
                using (Graphics g = Graphics.FromImage(paper))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    int nF = U.ClampI((int)(W * H / 11500f), 40, 220);
                    for (int i = 0; i < nF; i++)
                    {
                        float x0 = rng.Range(0f, W), y0 = rng.Range(0f, H);
                        float ang = rng.Range(-0.55f, 0.55f) + (rng.Chance(0.25f) ? 1.2f : 0f);
                        float len = rng.Range(9f, 30f) * Math.Max(0.7f, sc);
                        float bend = rng.Signed() * len * 0.22f;
                        Color fc = dark ? U.Mix(bg.Base, U.Mix(bg.Warm, bg.Glow, 0.5f), 0.45f) : U.Mix(bg.Base, bg.Vignette, 0.55f);
                        int al = rng.RangeI(dark ? 8 : 10, dark ? 24 : 26);
                        using (Pen pen = new Pen(U.WithA(fc, al), rng.Range(0.55f, 1.05f) * Math.Max(0.75f, sc)))
                        {
                            PointF a = new PointF(x0, y0);
                            PointF b = new PointF(x0 + (float)Math.Cos(ang) * len * 0.55f - (float)Math.Sin(ang) * bend, y0 + (float)Math.Sin(ang) * len * 0.55f + (float)Math.Cos(ang) * bend);
                            PointF c = new PointF(x0 + (float)Math.Cos(ang) * len, y0 + (float)Math.Sin(ang) * len);
                            g.DrawCurve(pen, new PointF[] { a, b, c });
                        }
                    }
                }
            }
            catch { }

            return paper;
        }

        public static Bitmap MakeSyntheticDesk(int w, int h, PaletteDef pal, BgDef bg, uint seed)
        {
            Rng rng = new Rng(seed ^ 0xD35C70u);
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color c0, c1;
                if (bg.Dark)
                {
                    c0 = U.Mix(U.Bright(bg.Base, 1.8f), pal.Dark[3], 0.32f);
                    c1 = U.Mix(U.Bright(bg.Base, 1.15f), pal.Dark[4], 0.22f);
                }
                else
                {
                    c0 = U.Mix(Color.FromArgb(215, 219, 221), pal.Light[3], 0.20f);
                    c1 = U.Mix(Color.FromArgb(235, 229, 216), pal.Light[0], 0.10f);
                }
                using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), c0, c1, 32f))
                    g.FillRectangle(lg, 0, 0, w, h);

                // vague "windows" and light pools of a desktop, heavily blurred by downscale
                for (int i = 0; i < 3; i++)
                {
                    int rw = rng.RangeI(w / 4, w / 2);
                    int rh = rng.RangeI(h / 4, h / 2);
                    int rx = rng.RangeI(-w / 8, w - rw / 2);
                    int ry = rng.RangeI(h / 8, h - rh / 2);
                    Color wc = bg.Dark ? U.Mix(pal.Dark[rng.RangeI(0, 5)], Color.FromArgb(30, 36, 40), 0.45f)
                                       : U.Mix(pal.Light[rng.RangeI(0, 5)], Color.FromArgb(238, 236, 228), 0.55f);
                    using (SolidBrush sb = new SolidBrush(U.WithA(wc, bg.Dark ? 70 : 95)))
                        g.FillRectangle(sb, rx, ry, rw, rh);
                    using (Pen p = new Pen(U.WithA(bg.Dark ? Color.FromArgb(220, 226, 230) : Color.FromArgb(80, 86, 90), bg.Dark ? 26 : 44), 1f))
                        g.DrawRectangle(p, rx, ry, rw, rh);
                }
                for (int i = 0; i < 2; i++)
                {
                    Color gc = bg.Dark ? U.WithA(pal.Dark[rng.RangeI(0, 5)], 34) : U.WithA(Color.White, 70);
                    using (SolidBrush sb = new SolidBrush(gc))
                        g.FillEllipse(sb, rng.RangeI(-w / 4, w), rng.RangeI(-h / 4, h), rng.RangeI(w / 3, w), rng.RangeI(h / 3, h));
                }
            }
            return bmp;
        }

        // A soft, slowly translating colour field.  Two of them drift in
        // different directions under the washes: the gradient "flows" while
        // the expensive blur/upscale only ever happens once at startup.
        public static Bitmap MakeFlowLayer(int Wf, int Hf, float padPx, float padPy, float sc, float ox, float oy,
            float AX, float AY, float R, int layer, PaletteDef pal, BgDef bg, float flowAlpha, uint seed)
        {
            bool dark = bg.Dark;
            int sw = U.ClampI(Wf / 4, 140, 520);
            int sh = Math.Max(60, (int)Math.Round(sw * (float)Hf / Wf));
            int[] pix = new int[sw * sh];
            float Wd = 1440f, Hd = 860f;

            float[] gx = new float[3];
            float[] gy = new float[3];
            float[] gs = new float[3];
            float[] ga = new float[3];
            int[] gr = new int[3];
            if (layer == 0)
            {
                gx[0] = AX + R * 0.12f; gy[0] = AY - R * 0.05f; gs[0] = R * 1.68f; ga[0] = 1.05f; gr[0] = 0;
                gx[1] = Wd * 0.745f; gy[1] = Hd * 0.25f; gs[1] = R * 1.42f; ga[1] = 0.72f; gr[1] = 1;
                gx[2] = Wd * 0.13f; gy[2] = Hd * 0.85f; gs[2] = R * 1.22f; ga[2] = 0.58f; gr[2] = 4;
            }
            else
            {
                gx[0] = Wd * 0.21f; gy[0] = Hd * 0.22f; gs[0] = R * 1.36f; ga[0] = 0.68f; gr[0] = 5;
                gx[1] = Wd * 0.63f; gy[1] = Hd * 0.60f; gs[1] = R * 1.50f; ga[1] = 0.76f; gr[1] = 3;
                gx[2] = Wd * 0.86f; gy[2] = Hd * 0.38f; gs[2] = R * 1.12f; ga[2] = 0.48f; gr[2] = 2;
            }
            // a broad wavy band gives the flow a "gradient ribbon" character
            float bx0 = Wd * 0.02f, by0 = Hd * 0.74f, bx1 = Wd * 0.82f, by1 = Hd * 0.20f;
            float bslope = (by1 - by0) / (bx1 - bx0);
            float bwave = R * (layer == 0 ? 0.34f : 0.46f);
            float bfreq = U.TAU / (Wd * (layer == 0 ? 0.62f : 0.48f));
            float bph = layer == 0 ? 0.7f : 2.4f;
            float bsigma = R * (layer == 0 ? 0.60f : 0.46f);
            float bamp = layer == 0 ? 0.55f : 0.72f;
            int brole = layer == 0 ? 4 : 2;
            float baseAmp = layer == 0 ? 0.42f : 0.36f;

            for (int py = 0; py < sh; py++)
            {
                float v = (py + 0.5f) / sh;
                float dy = (v * Hf - padPy - oy) / sc;
                for (int px = 0; px < sw; px++)
                {
                    float u = (px + 0.5f) / sw;
                    float dx = (u * Wf - padPx - ox) / sc;
                    float wr = 0f, wg = 0f, wb = 0f, wsum = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        float qx = (dx - gx[k]) / gs[k], qy = (dy - gy[k]) / gs[k];
                        float d2 = qx * qx + qy * qy;
                        if (d2 > 5.5f) continue;
                        float w = ga[k] * (float)Math.Exp(-0.5f * d2) * (0.65f + 0.75f * Noise.Fbm(dx / (gs[k] * 1.15f) + 6.1f + k * 3.3f, dy / (gs[k] * 1.15f) + 2.3f + k, 2, seed + 40u + (uint)k));
                        if (w <= 0.0005f) continue;
                        Color col = pal.Pig(gr[k], dark);
                        wr += w * col.R; wg += w * col.G; wb += w * col.B; wsum += w;
                    }
                    {
                        float yc = by0 + bslope * (dx - bx0) + bwave * (float)Math.Sin(dx * bfreq + bph);
                        float dd = (dy - yc) / bsigma;
                        float d2 = dd * dd;
                        if (d2 < 6.5f)
                        {
                            float w = bamp * (float)Math.Exp(-0.5f * d2) * (0.62f + 0.80f * Noise.Fbm(dx / (bsigma * 3.1f) + 1.7f, dy / (bsigma * 1.7f) + 4.4f, 2, seed + 57u));
                            if (w > 0.0005f)
                            {
                                Color col = pal.Pig(brole, dark);
                                wr += w * col.R; wg += w * col.G; wb += w * col.B; wsum += w;
                            }
                        }
                    }
                    if (wsum < 0.004f) continue;
                    Color fc = Color.FromArgb(U.ClampI((int)(wr / wsum + 0.5f), 0, 255), U.ClampI((int)(wg / wsum + 0.5f), 0, 255), U.ClampI((int)(wb / wsum + 0.5f), 0, 255));
                    if (dark) fc = U.Mix(fc, Color.FromArgb(255, 244, 226), 0.10f);
                    else fc = U.Mix(fc, bg.Base, 0.18f);
                    float sn = 0.55f + 0.75f * Noise.Fbm(dx / 150f + 3.1f, dy / 150f + 7.7f, 2, seed + 71u);
                    float af = wsum / 1.9f;
                    if (af > 1f) af = 1f;
                    float alpha = af * sn * flowAlpha * baseAmp;
                    if (alpha < 0.003f) continue;
                    if (alpha > 0.92f) alpha = 0.92f;
                    pix[px + py * sw] = ((int)(alpha * 255f + 0.5f) << 24) | (fc.R << 16) | (fc.G << 8) | fc.B;
                }
            }

            Bitmap low = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
            BitmapData bd = low.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(pix, 0, bd.Scan0, sw * sh); }
            finally { low.UnlockBits(bd); }
            Bitmap big = new Bitmap(Wf, Hf, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(big))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(low, new Rectangle(0, 0, Wf, Hf), 0, 0, sw, sh, GraphicsUnit.Pixel);
            }
            low.Dispose();
            return big;
        }

        // Paper-toned wash that swells over the frame when the user moves the
        // mouse / presses a key: the painting dissolves back into blank paper.
        public static Bitmap MakeExitBloom(int W, int H, float sc, BgDef bg, PaletteDef pal, uint seed)
        {
            int sw = 360, sh = 216;
            int[] pix = new int[sw * sh];
            Color baseC = bg.Dark
                ? U.Mix(U.Mix(Color.FromArgb(248, 239, 219), pal.Dark[0], 0.30f), pal.Dark[1], 0.25f)
                : U.Mix(bg.Base, pal.Light[0], 0.12f);
            for (int py = 0; py < sh; py++)
            {
                float v = (py + 0.5f) / sh;
                for (int px = 0; px < sw; px++)
                {
                    float u = (px + 0.5f) / sw;
                    float n = Noise.Fbm(u * 3.3f + 1.1f, v * 3.3f + 2.3f, 3, seed + 91u);
                    float r = (float)Math.Sqrt((u - 0.5f) * (u - 0.5f) * 1.05f + (v - 0.5f) * (v - 0.5f) * 1.35f) * 1.62f;
                    float a = U.Smooth(0.98f, 0.10f, r + (n - 0.5f) * 0.50f);
                    float grain = 0.78f + 0.35f * Noise.Fbm(u * 22f, v * 22f, 2, seed + 95u);
                    a *= 0.94f * grain;
                    Color c = U.Mix(baseC, bg.Glow, U.Clamp01((n - 0.4f) * 1.2f) * 0.35f);
                    int ai = U.ClampI((int)(a * 255f + 0.5f), 0, 244);
                    pix[px + py * sw] = (ai << 24) | (c.R << 16) | (c.G << 8) | c.B;
                }
            }
            Bitmap low = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
            BitmapData bd = low.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(pix, 0, bd.Scan0, sw * sh); }
            finally { low.UnlockBits(bd); }
            Bitmap big = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(big))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(low, new Rectangle(0, 0, W, H), 0, 0, sw, sh, GraphicsUnit.Pixel);
            }
            low.Dispose();
            return big;
        }
    }

    // ---------------------------------------------------------------------
    //  Ink overlay: construction hairlines, constellation dots, graffiti
    //  gestures, abstract symbols and spray speckles.  All baked once into
    //  one transparent full-canvas layer (and handed to GDI+ only as blits).
    // ---------------------------------------------------------------------
    class BrushTex
    {
        public Bitmap Bmp;
        public int X, Y;
    }

    static class InkPainter
    {
        private static PointF SP(float ox, float oy, float sc, float x, float y)
        {
            return new PointF(ox + x * sc, oy + y * sc);
        }

        private static void Curve(Graphics g, Color c, float alpha, float width, PointF[] pts, float tension)
        {
            if (alpha <= 0.004f || pts == null || pts.Length < 2) return;
            if (width < 0.6f) width = 0.6f;
            using (Pen pen = new Pen(U.WithAF(c, U.Clamp01(alpha)), width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                if (pts.Length >= 3) g.DrawCurve(pen, pts, tension);
                else g.DrawLine(pen, pts[0], pts[1]);
            }
        }

        // A hand-drawn wobbly line (design coords)
        private static void WobbleLine(Graphics g, Color c, float alpha, float widthDesign, float sc, float ox, float oy,
            float x0, float y0, float x1, float y1, Rng rng, float jitter)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.5f) return;
            float nx = -dy / len, ny = dx / len;
            PointF[] pts = new PointF[5];
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                float off = (i == 1 || i == 2 || i == 3) ? rng.Signed() * jitter : 0f;
                pts[i] = SP(ox, oy, sc, x0 + dx * t + nx * off, y0 + dy * t + ny * off);
            }
            Curve(g, c, alpha, widthDesign * sc, pts, 0.5f);
        }

        public static Bitmap Build(Composition comp, WcConfig cfg, PaletteDef pal, BgDef bg, float sc, float ox, float oy,
            int W, int H, float alphaMul, float edgeN, float[] grain, uint seed)
        {
            Bitmap ink = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            Rng rng = new Rng(seed ^ 0xA11CE5u);
            float AX = comp.AX, AY = comp.AY, R = comp.R;
            float ql = comp.QuietLeft;
            float densityN = (cfg.Density - 4f) / 56f;
            float graffitiN = cfg.Graffiti / 100f;
            float sprayN = cfg.Spray / 100f;

            Color cream = U.Ink(1, pal, bg.Dark);
            Color gold = U.Ink(0, pal, bg.Dark);
            Color cool = U.Ink(3, pal, bg.Dark);
            Color wine = U.Ink(4, pal, bg.Dark);
            Color mint = U.Ink(2, pal, bg.Dark);
            Color plum = U.Ink(5, pal, bg.Dark);
            Color[] inks = new Color[] { gold, cream, mint, cool, wine, plum };

            using (Graphics g = Graphics.FromImage(ink))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;

                if (alphaMul > 0.005f)
                {
                    // ---------- construction geometry (always present) -----
                    float orbitR = R * 1.78f;
                    float cxS = ox + AX * sc, cyS = oy + AY * sc;
                    float orS = orbitR * sc;
                    using (Pen p = new Pen(U.WithAF(gold, 0.24f * alphaMul), Math.Max(1f, 1.05f * sc)))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawEllipse(p, cxS - orS, cyS - orS, orS * 2f, orS * 2f);
                    }
                    // outer partial orbit
                    {
                        float r2 = R * 2.12f;
                        float a0 = rng.Range(196f, 232f);
                        float sw = rng.Range(80f, 122f);
                        using (Pen p = new Pen(U.WithAF(cool, 0.17f * alphaMul), Math.Max(1f, 0.95f * sc)))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            g.DrawArc(p, ox + (AX + R * 0.08f) * sc - r2 * sc, oy + (AY - R * 0.06f) * sc - r2 * sc, r2 * 2f * sc, r2 * 2f * sc, a0, sw);
                        }
                    }

                    // graduated arc with ticks
                    {
                        float rg = R * 1.33f;
                        float a0 = rng.Range(188f, 208f);
                        float span = rng.Range(98f, 136f);
                        using (Pen p = new Pen(U.WithAF(cream, 0.34f * alphaMul), Math.Max(1f, 1.0f * sc)))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            g.DrawArc(p, ox + AX * sc - rg * sc, oy + AY * sc - rg * sc, rg * 2f * sc, rg * 2f * sc, a0, span);
                        }
                        int nt = 7 + (int)Math.Round(17f * densityN);
                        for (int i = 0; i <= nt; i++)
                        {
                            float a = (a0 + span * i / nt) * U.PI / 180f;
                            bool major = (i % 4) == 0;
                            float r0 = rg - (major ? 6.0f : 2.5f);
                            float r1 = rg + (major ? 12.5f : 6.5f);
                            float x0 = AX + (float)Math.Cos(a) * r0, y0 = AY + (float)Math.Sin(a) * r0;
                            float x1 = AX + (float)Math.Cos(a) * r1, y1 = AY + (float)Math.Sin(a) * r1;
                            WobbleLine(g, cream, (major ? 0.48f : 0.34f) * alphaMul, major ? 1.25f : 0.95f, sc, ox, oy, x0, y0, x1, y1, rng, 0.6f);
                        }
                    }

                    // tangent construction lines
                    {
                        // long tangent to the orbit, sliding toward the quiet side
                        float ang = rng.Range(314f, 338f) * U.PI / 180f;
                        float tx = AX + (float)Math.Cos(ang) * orbitR;
                        float ty = AY + (float)Math.Sin(ang) * orbitR;
                        float dx = -(float)Math.Sin(ang), dy = (float)Math.Cos(ang);
                        float len = rng.Range(170f, 245f);
                        WobbleLine(g, gold, 0.27f * alphaMul, 1.05f, sc, ox, oy, tx - dx * 20f, ty - dy * 20f, tx + dx * len, ty + dy * len, rng, 0.8f);
                        WobbleLine(g, gold, 0.46f * alphaMul, 1.1f, sc, ox, oy,
                            tx + (float)Math.Cos(ang) * 8f, ty + (float)Math.Sin(ang) * 8f,
                            tx - (float)Math.Cos(ang) * 9f, ty - (float)Math.Sin(ang) * 9f, rng, 0.4f);

                        int ntang = 2 + (int)Math.Round(densityN * 1.6f);
                        for (int i = 0; i < ntang; i++)
                        {
                            float a = (i == 0 ? rng.Range(196f, 218f) : rng.Range(244f, 268f)) * U.PI / 180f;
                            float rr = R * 1.02f;
                            float px = AX + (float)Math.Cos(a) * rr;
                            float py = AY + (float)Math.Sin(a) * rr;
                            float ddx = -(float)Math.Sin(a), ddy = (float)Math.Cos(a);
                            float ll = rng.Range(120f, 195f);
                            WobbleLine(g, cool, 0.25f * alphaMul, 0.95f, sc, ox, oy, px - ddx * 14f, py - ddy * 14f, px + ddx * ll, py + ddy * ll, rng, 0.8f);
                            WobbleLine(g, cool, 0.44f * alphaMul, 1.0f, sc, ox, oy,
                                px + (float)Math.Cos(a) * 7f, py + (float)Math.Sin(a) * 7f,
                                px - (float)Math.Cos(a) * 8f, py - (float)Math.Sin(a) * 8f, rng, 0.3f);
                        }
                    }

                    // a chord across the hero disc
                    {
                        float a = rng.Range(-24f, 16f) * U.PI / 180f;
                        float hl = R * 1.36f;
                        float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
                        WobbleLine(g, cream, 0.16f * alphaMul, 0.9f, sc, ox, oy,
                            AX - dx * hl, AY - dy * hl, AX + dx * hl, AY + dy * hl, rng, 1.1f);
                        for (int i = 0; i < 2; i++)
                        {
                            float sgn = i == 0 ? -1f : 1f;
                            float px = AX + dx * hl * sgn, py = AY + dy * hl * sgn;
                            WobbleLine(g, cream, 0.36f * alphaMul, 1.1f, sc, ox, oy,
                                px - dy * 5f, py + dx * 5f, px + dy * 5f, py - dx * 5f, rng, 0.3f);
                        }
                    }

                    // crosses on the orbit
                    for (int i = 0; i < 3; i++)
                    {
                        float a = rng.Range(0f, U.TAU);
                        float px = AX + (float)Math.Cos(a) * orbitR;
                        float py = AY + (float)Math.Sin(a) * orbitR;
                        float s = 5.5f;
                        WobbleLine(g, cream, 0.52f * alphaMul, 1.15f, sc, ox, oy, px - s, py, px + s, py, rng, 0.5f);
                        WobbleLine(g, cream, 0.52f * alphaMul, 1.15f, sc, ox, oy, px, py - s, px, py + s, rng, 0.5f);
                    }

                    // satellite: hairline halo + dotted sight line to the cluster
                    {
                        float sr = comp.SatR * 1.78f;
                        float sx = ox + comp.SatX * sc, sy = oy + comp.SatY * sc;
                        using (Pen p = new Pen(U.WithAF(gold, 0.26f * alphaMul), Math.Max(1f, 0.95f * sc)))
                        {
                            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                            g.DrawEllipse(p, sx - sr * sc, sy - sr * sc, sr * 2f * sc, sr * 2f * sc);
                        }
                        float a0 = rng.Range(0f, U.TAU);
                        WobbleLine(g, gold, 0.42f * alphaMul, 1.0f, sc, ox, oy,
                            comp.SatX + (float)Math.Cos(a0) * sr, comp.SatY + (float)Math.Sin(a0) * sr,
                            comp.SatX + (float)Math.Cos(a0) * (sr + 10f), comp.SatY + (float)Math.Sin(a0) * (sr + 10f), rng, 0.4f);
                        // dotted sight line, melting from cluster edge toward the satellite
                        float x0 = AX + R * 1.92f, y0 = AY + R * 0.42f;
                        float x1 = comp.SatX - comp.SatR * 2.2f, y1 = comp.SatY + comp.SatR * 0.4f;
                        if (x1 > x0 + 20f)
                        {
                            int nd = 13;
                            for (int i = 1; i <= nd; i++)
                            {
                                float t = i / (float)(nd + 1);
                                float px = x0 + (x1 - x0) * t;
                                float py = y0 + (y1 - y0) * t + (float)Math.Sin(t * 5.2f) * 6f;
                                float rr = (1.05f + 0.9f * t) * sc;
                                using (SolidBrush sb = new SolidBrush(U.WithAF(gold, (0.20f + 0.22f * t) * alphaMul)))
                                    g.FillEllipse(sb, ox + px * sc - rr, oy + py * sc - rr, rr * 2f, rr * 2f);
                            }
                        }
                    }

                    // constellation dots / crosses / tiny rings
                    foreach (DotSpec d in comp.Dots)
                    {
                        float px = ox + d.X * sc, py = oy + d.Y * sc;
                        float r = Math.Max(1.1f, d.R * sc);
                        Color dc = inks[U.ClampI(d.Role, 0, 5)];
                        float da = d.Alpha * alphaMul;
                        if (d.Type == 0)
                        {
                            using (SolidBrush sb = new SolidBrush(U.WithAF(dc, da)))
                                g.FillEllipse(sb, px - r, py - r, r * 2f, r * 2f);
                        }
                        else if (d.Type == 1)
                        {
                            WobbleLine(g, dc, da, 1.15f, sc, ox, oy, d.X - r / sc, d.Y, d.X + r / sc, d.Y, rng, 0.4f);
                            WobbleLine(g, dc, da, 1.15f, sc, ox, oy, d.X, d.Y - r / sc, d.X, d.Y + r / sc, rng, 0.4f);
                        }
                        else
                        {
                            using (Pen p = new Pen(U.WithAF(dc, da), Math.Max(0.9f, 1.0f * sc)))
                                g.DrawEllipse(p, px - r * 1.4f, py - r * 1.4f, r * 2.8f, r * 2.8f);
                        }
                    }
                }

                // ---------- spray speckles ----------------------------------
                if (cfg.Spray > 0)
                {
                    foreach (SpraySpec sp in comp.Sprays)
                    {
                        Color sc0 = inks[U.ClampI(sp.Role, 0, 5)];
                        float cx = ox + sp.X * sc, cy = oy + sp.Y * sc;
                        float rx = sp.RX * sc, ry = sp.RY * sc;
                        float rot = sp.RotDeg * U.PI / 180f;
                        float rc = (float)Math.Cos(rot), rs = (float)Math.Sin(rot);
                        Rng rr = new Rng(sp.Seed ^ 0xBEEF77u);
                        // soft mist
                        try
                        {
                            using (GraphicsPath gp = new GraphicsPath())
                            {
                                gp.AddEllipse(-rx, -ry, rx * 2f, ry * 2f);
                                using (Matrix m = new Matrix())
                                {
                                    m.Rotate(sp.RotDeg);
                                    m.Translate(cx, cy);
                                    gp.Transform(m);
                                }
                                using (PathGradientBrush pg = new PathGradientBrush(gp))
                                {
                                    pg.CenterColor = U.WithAF(sc0, 0.085f * sp.Mist * sp.Alpha * alphaMul);
                                    pg.SurroundColors = new Color[] { U.WithAF(sc0, 0f) };
                                    pg.CenterPoint = new PointF(cx, cy);
                                    g.FillPath(pg, gp);
                                }
                            }
                        }
                        catch { }
                        for (int i = 0; i < sp.Count; i++)
                        {
                            float ang = rr.Range(0f, U.TAU);
                            float rf = 0.10f + 0.92f * (float)Math.Pow(rr.Next(), 0.62);
                            bool stray = rr.Chance(0.16f);
                            if (stray) rf *= 1.45f;
                            float lx = (float)Math.Cos(ang) * rx * rf;
                            float ly = (float)Math.Sin(ang) * ry * rf;
                            float px = cx + lx * rc - ly * rs;
                            float py = cy + lx * rs + ly * rc;
                            if (px < 2f || px > W - 2f || py < 2f || py > H - 2f) continue;
                            float dotR = (0.55f + 2.35f * rr.Next() * rr.Next()) * sc * (0.80f + 0.45f * sprayN);
                            if (rr.Chance(0.10f)) dotR *= 1.7f;
                            float da = sp.Alpha * (0.20f + 0.78f * rr.Next()) * alphaMul;
                            using (SolidBrush sb = new SolidBrush(U.WithAF(sc0, U.Clamp01(da))))
                                g.FillEllipse(sb, px - dotR, py - dotR, dotR * 2f, dotR * 2f);
                        }
                        // a couple of larger droplets / splashes
                        int drops = 2 + (int)(sprayN * 2.5f);
                        for (int i = 0; i < drops; i++)
                        {
                            float ang = rr.Range(0f, U.TAU);
                            float rad = rr.Range(0.75f, 1.22f);
                            float lx = (float)Math.Cos(ang) * rx * rad;
                            float ly = (float)Math.Sin(ang) * ry * rad;
                            float px = cx + lx * rc - ly * rs;
                            float py = cy + lx * rs + ly * rc;
                            float dotR = rr.Range(2.1f, 4.2f) * sc * (0.8f + 0.4f * sprayN);
                            float da = sp.Alpha * rr.Range(0.45f, 0.85f) * alphaMul;
                            using (SolidBrush sb = new SolidBrush(U.WithAF(sc0, U.Clamp01(da))))
                                g.FillEllipse(sb, px - dotR, py - dotR, dotR * 2f, dotR * 2f);
                        }
                    }
                }

                // ---------- abstract symbols ---------------------------------
                if (cfg.Graffiti > 0)
                {
                    foreach (SymbolSpec sym in comp.Symbols)
                    {
                        Color sc0 = inks[U.ClampI(sym.Role, 0, 5)];
                        float a = sym.Alpha * alphaMul;
                        float S = sym.Size;
                        float rot = sym.RotDeg * U.PI / 180f;
                        float rc = (float)Math.Cos(rot), rs = (float)Math.Sin(rot);
                        float lineW = 1.95f * sc;
                        if (S < 13f) lineW = 1.55f * sc;
                        switch (sym.Type)
                        {
                            case 0: // asterisk / star
                                for (int k = 0; k < 3; k++)
                                {
                                    float an = rot + k * U.PI / 3f + 0.10f * rng.Signed();
                                    float dx = (float)Math.Cos(an) * S * 0.95f, dy = (float)Math.Sin(an) * S * 0.95f;
                                    WobbleLine(g, sc0, a, lineW / sc, sc, ox, oy, sym.X - dx, sym.Y - dy, sym.X + dx, sym.Y + dy, rng, 0.7f);
                                }
                                break;
                            case 1: // chevron + dot
                            {
                                PointF[] pts = new PointF[4];
                                float[] lx = { -0.68f, -0.10f, 0.50f, 0.55f };
                                float[] ly = { -0.64f, -0.32f, 0.0f, 0.05f };
                                for (int i = 0; i < 4; i++)
                                    pts[i] = SP(ox, oy, sc, sym.X + (lx[i] * rc - ly[i] * rs) * S, sym.Y + (lx[i] * rs + ly[i] * rc) * S);
                                Curve(g, sc0, a, lineW, pts, 0.45f);
                                float ddx = sym.X + (0.95f * rc) * S, ddy = sym.Y + (0.95f * rs) * S;
                                using (SolidBrush sb = new SolidBrush(U.WithAF(sc0, a)))
                                    g.FillEllipse(sb, ox + ddx * sc - 2.1f * sc, oy + ddy * sc - 2.1f * sc, 4.2f * sc, 4.2f * sc);
                                break;
                            }
                            case 2: // spiral
                            {
                                PointF[] pts = new PointF[48];
                                for (int i = 0; i < 48; i++)
                                {
                                    float t = i / 47f;
                                    float an = rot + t * U.TAU * 1.52f;
                                    float rr = S * (0.05f + 0.92f * t);
                                    pts[i] = SP(ox, oy, sc, sym.X + (float)Math.Cos(an) * rr, sym.Y + (float)Math.Sin(an) * rr);
                                }
                                Curve(g, sc0, a, lineW, pts, 0.35f);
                                break;
                            }
                            case 3: // plus / cross
                                WobbleLine(g, sc0, a, lineW / sc, sc, ox, oy, sym.X - S * 0.82f * rc, sym.Y - S * 0.82f * rs, sym.X + S * 0.82f * rc, sym.Y + S * 0.82f * rs, rng, 0.7f);
                                WobbleLine(g, sc0, a, lineW / sc, sc, ox, oy, sym.X + S * 0.82f * rs, sym.Y - S * 0.82f * rc, sym.X - S * 0.82f * rs, sym.Y + S * 0.82f * rc, rng, 0.7f);
                                break;
                            case 4: // ring + dot
                            {
                                float rr = S * 0.66f;
                                using (Pen p = new Pen(U.WithAF(sc0, U.Clamp01(a)), lineW))
                                {
                                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                                    g.DrawEllipse(p, ox + (sym.X - rr) * sc, oy + (sym.Y - rr) * sc, rr * 2f * sc, rr * 2f * sc);
                                }
                                using (SolidBrush sb = new SolidBrush(U.WithAF(sc0, U.Clamp01(a))))
                                {
                                    float dr = S * 0.20f * sc;
                                    g.FillEllipse(sb, ox + sym.X * sc - dr, oy + sym.Y * sc - dr, dr * 2f, dr * 2f);
                                }
                                break;
                            }
                            case 5: // hash of slashes
                            {
                                for (int k = -1; k <= 1; k++)
                                {
                                    float lx0 = -0.30f + k * 0.52f, ly0 = -0.82f;
                                    float lx1 = 0.30f + k * 0.52f, ly1 = 0.82f;
                                    float x0 = sym.X + (lx0 * rc - ly0 * rs) * S, y0 = sym.Y + (lx0 * rs + ly0 * rc) * S;
                                    float x1 = sym.X + (lx1 * rc - ly1 * rs) * S, y1 = sym.Y + (lx1 * rs + ly1 * rc) * S;
                                    WobbleLine(g, sc0, a, lineW / sc, sc, ox, oy, x0, y0, x1, y1, rng, 0.7f);
                                }
                                WobbleLine(g, sc0, a * 0.9f, lineW / sc, sc, ox, oy,
                                    sym.X + (-0.92f * rc - 0.15f * rs) * S, sym.Y + (-0.92f * rs + 0.15f * rc) * S,
                                    sym.X + (0.92f * rc - 0.15f * rs) * S, sym.Y + (0.92f * rs + 0.15f * rc) * S, rng, 0.7f);
                                break;
                            }
                            default: // tilde / wave + dot
                            {
                                PointF[] pts = new PointF[30];
                                for (int i = 0; i < 30; i++)
                                {
                                    float t = i / 29f;
                                    float lx = (t * 2f - 1f) * S;
                                    float ly = 0.40f * S * (float)Math.Sin(t * U.TAU * 1.15f + 0.4f);
                                    pts[i] = SP(ox, oy, sc, sym.X + lx * rc - ly * rs, sym.Y + lx * rs + ly * rc);
                                }
                                Curve(g, sc0, a, lineW, pts, 0.4f);
                                float ddx = sym.X + (1.0f * rc) * S, ddy = sym.Y + (0.2f * rs) * S;
                                using (SolidBrush sb = new SolidBrush(U.WithAF(sc0, a)))
                                    g.FillEllipse(sb, ox + ddx * sc - 2.0f * sc, oy + ddy * sc - 2.0f * sc, 4.0f * sc, 4.0f * sc);
                                break;
                            }
                        }
                    }

                    // ---------- brush gestures --------------------------------
                    foreach (StrokeSpec st in comp.Gestures)
                    {
                        Color col = inks[U.ClampI(st.Role, 0, 5)];
                        BrushTex tex = RenderBrush(st, sc, ox, oy, col, alphaMul, grain);
                        if (tex == null || tex.Bmp == null) continue;
                        g.DrawImageUnscaled(tex.Bmp, tex.X, tex.Y);
                        tex.Bmp.Dispose();
                    }
                }
            }
            return ink;
        }

        private static void Stamp(float[] buf, int w, int h, float cx, float cy, float rad, float a)
        {
            if (a <= 0.0025f) return;
            if (rad < 0.4f) rad = 0.4f;
            int x0 = Math.Max(0, (int)Math.Floor(cx - rad));
            int x1 = Math.Min(w - 1, (int)Math.Ceiling(cx + rad));
            int y0 = Math.Max(0, (int)Math.Floor(cy - rad));
            int y1 = Math.Min(h - 1, (int)Math.Ceiling(cy + rad));
            float inv = 1f / rad;
            for (int y = y0; y <= y1; y++)
            {
                float dy = y + 0.5f - cy;
                int row = y * w;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx;
                    float q = (float)Math.Sqrt(dx * dx + dy * dy) * inv;
                    if (q >= 1f) continue;
                    float cov = 1f - q * q * (3f - 2f * q);
                    float v = a * cov;
                    int idx = row + x;
                    if (v > buf[idx]) buf[idx] = v;
                }
            }
        }

        // Dry-brush + wet-core gesture rasteriser.  Every sample stamps a wet
        // core plus seven bristles whose presence is modulated by 1-D noise.
        private static BrushTex RenderBrush(StrokeSpec st, float sc, float ox, float oy, Color col, float alphaMul, float[] grain)
        {
            int n = st.Pts.Count;
            if (n < 2) return null;

            // Catmull-Rom resample (design px)
            List<float> sxL = new List<float>(n * 40);
            List<float> syL = new List<float>(n * 40);
            float step = 1.15f;
            for (int i = 0; i < n - 1; i++)
            {
                PointF p0 = st.Pts[Math.Max(0, i - 1)];
                PointF p1 = st.Pts[i];
                PointF p2 = st.Pts[i + 1];
                PointF p3 = st.Pts[Math.Min(n - 1, i + 2)];
                float segLen = U.Dist(p1.X, p1.Y, p2.X, p2.Y);
                int sub = Math.Max(2, (int)Math.Ceiling(segLen / step));
                for (int j = 0; j < sub; j++)
                {
                    float t = j / (float)sub;
                    float t2 = t * t, t3 = t2 * t;
                    float x = 0.5f * ((2f * p1.X) + (-p0.X + p2.X) * t + (2f * p0.X - 5f * p1.X + 4f * p2.X - p3.X) * t2 + (-p0.X + 3f * p1.X - 3f * p2.X + p3.X) * t3);
                    float y = 0.5f * ((2f * p1.Y) + (-p0.Y + p2.Y) * t + (2f * p0.Y - 5f * p1.Y + 4f * p2.Y - p3.Y) * t2 + (-p0.Y + 3f * p1.Y - 3f * p2.Y + p3.Y) * t3);
                    sxL.Add(x); syL.Add(y);
                }
            }
            sxL.Add(st.Pts[n - 1].X); syL.Add(st.Pts[n - 1].Y);
            int m = sxL.Count;
            float[] cum = new float[m];
            float minx = 1e9f, maxx = -1e9f, miny = 1e9f, maxy = -1e9f;
            for (int i = 0; i < m; i++)
            {
                if (i > 0) cum[i] = cum[i - 1] + U.Dist(sxL[i - 1], syL[i - 1], sxL[i], syL[i]);
                if (sxL[i] < minx) minx = sxL[i];
                if (sxL[i] > maxx) maxx = sxL[i];
                if (syL[i] < miny) miny = syL[i];
                if (syL[i] > maxy) maxy = syL[i];
            }
            float total = cum[m - 1];
            if (total < 1f) return null;
            float margin = st.Width * 2.1f + 10f;
            float bx0 = minx - margin, by0 = miny - margin;
            float bw = (maxx - minx) + margin * 2f, bh = (maxy - miny) + margin * 2f;
            int tw = Math.Max(4, (int)Math.Ceiling(bw * sc));
            int th = Math.Max(4, (int)Math.Ceiling(bh * sc));
            if ((long)tw * th > 9000000L) return null;
            float[] buf = new float[tw * th];

            float seedF = (st.Seed & 1023u) * 0.0073f;
            for (int i = 0; i < m; i++)
            {
                if (i > 0 && i < m - 1 && cum[i] - cum[i - 1] < 0.05f) continue;
                float t = cum[i] / total;
                int ia = Math.Max(0, i - 2), ib = Math.Min(m - 1, i + 2);
                float tx = sxL[ib] - sxL[ia], ty = syL[ib] - syL[ia];
                float tl = (float)Math.Sqrt(tx * tx + ty * ty);
                if (tl < 1e-5f) continue;
                tx /= tl; ty /= tl;
                float nx = -ty, ny = tx;
                float lx = (sxL[i] - bx0) * sc;
                float ly = (syL[i] - by0) * sc;

                float taper = (float)Math.Pow(Math.Sin(Math.PI * U.Clamp01(t)), 0.45f);
                float w = st.Width * (0.20f + 0.80f * taper) * (0.72f + 0.55f * Noise.Fbm(t * 3.2f + 1.7f, seedF, 2, st.Seed + 5u));
                float endFade = U.Smooth(0f, 0.045f, t) * (0.42f + 0.58f * U.Smooth(0f, 0.17f, 1f - t));

                // wet core
                float nBody = Noise.Value(t * (2.2f + 3.8f * st.Dry) + 0.7f, seedF + 0.4f, st.Seed + 11u);
                float thB = 0.30f + 0.34f * st.Dry;
                float presB = U.Smooth(thB - 0.10f, thB + 0.16f, nBody);
                float aB = st.Alpha * alphaMul * endFade * presB * (0.86f - 0.30f * st.Dry);
                Stamp(buf, tw, th, lx, ly, w * 0.34f * sc, aB);

                // bristles (across the width)
                for (int b = -3; b <= 3; b++)
                {
                    float bf = b / 3f;
                    float oxn = nx * bf * w * 0.48f * sc;
                    float oyn = ny * bf * w * 0.48f * sc;
                    float n1 = Noise.Value(t * (3.6f + 8.5f * st.Dry) + 5.3f + bf * 7.7f, seedF + 0.6f + bf * 1.9f, st.Seed + 23u);
                    float thBri = 0.30f + 0.40f * st.Dry + 0.13f * Math.Abs(bf) * st.Dry;
                    float pres = U.Smooth(thBri - 0.09f, thBri + 0.13f, n1);
                    float briW = w * (0.095f + 0.085f * Noise.Value(t * 5.1f + bf * 2.3f, 1.3f, st.Seed + 31u));
                    float a = st.Alpha * alphaMul * endFade * pres * (0.52f + 0.38f * Noise.Value(t * 6.7f, bf * 2.1f + 3f, st.Seed + 37u));
                    if (a < 0.006f) continue;
                    Stamp(buf, tw, th, lx + oxn, ly + oyn, Math.Max(0.55f, briW * sc), a);
                }
            }

            int[] outPix = new int[tw * th];
            int gox = (int)(Noise.Hash((int)(st.Seed & 0x7FFFFFFF), 3, 61u) * 500f);
            int goy = (int)(Noise.Hash((int)(st.Seed & 0x7FFFFFFF), 5, 67u) * 500f);
            bool any = false;
            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    float v = buf[x + y * tw];
                    if (v < 0.006f) continue;
                    float g = grain != null ? Noise.GrainAt(grain, x + gox, y + goy) : 0.5f;
                    float af = U.Clamp01(v * (0.84f + 0.30f * g));
                    int ai = (int)(af * 255f + 0.5f);
                    if (ai < 2) continue;
                    outPix[x + y * tw] = (ai << 24) | (col.R << 16) | (col.G << 8) | col.B;
                    any = true;
                }
            }
            if (!any) return null;
            Bitmap bmp = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, tw, th), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(outPix, 0, bd.Scan0, tw * th); }
            finally { bmp.UnlockBits(bd); }
            BrushTex bt = new BrushTex();
            bt.Bmp = bmp;
            bt.X = (int)Math.Round(ox + bx0 * sc);
            bt.Y = (int)Math.Round(oy + by0 * sc);
            return bt;
        }
    }

    class WashSprite
    {
        public WashSpec Spec;
        public Bitmap Tex;
        public int X, Y;
        public float Phase, Phase2;
    }

    // ---------------------------------------------------------------------
    //  The running painting.  Heavy work is done once in the constructor:
    //  paper, flow fields, wash textures, persistent composition layer and
    //  ink overlay.  Per frame we only blit finished images 1:1 and adjust
    //  their integer offsets / alpha.
    // ---------------------------------------------------------------------
    class WatercolorScene : IDisposable
    {
        public const float Period = 48f;
        public const float StartTime = Period * 0.26f;   // visitors mid-life
        public const float ExitDuration = 1.05f;

        private readonly WcConfig cfg;
        private readonly PaletteDef pal;
        private readonly BgDef bg;
        private readonly int W, H;
        private readonly float sc, ox, oy;
        private readonly float alphaMul, diffN, edgeN, granN, densityN;
        private readonly int quality;
        private readonly uint seed;
        private readonly float[] grain;
        private readonly Composition comp;
        private readonly GenParams gp;

        private readonly List<Bitmap> owned = new List<Bitmap>();
        private readonly List<WashSprite> heroes = new List<WashSprite>();
        private readonly List<WashSprite> visitors = new List<WashSprite>();

        private Bitmap paper;
        private Bitmap underlay;
        private Bitmap persist;
        private Bitmap ink;
        private Bitmap flowA, flowB;
        private Bitmap exitBloom;
        private ImageAttributes ia;
        private ColorMatrix cm;

        private bool flowEnabled;
        private float flowAmpPx, flowSpeedFactor;
        private int padPx, padPy, flowW, flowH;
        private int lastAx = int.MinValue, lastAy, lastBx, lastBy;
        private bool flowDirty;
        private long lastUnderlayTicks;
        private float elapsed;
        private bool exiting;
        private float exitTimer;

        public Color PaperBaseColor { get { return bg.Base; } }
        public bool Exiting { get { return exiting; } }
        public float ExitTimer { get { return exitTimer; } }
        public float Elapsed { get { return elapsed; } }
        public int WidthPx { get { return W; } }
        public int HeightPx { get { return H; } }

        public WatercolorScene(WcConfig cfg, int w, int h, Bitmap capturedDesktop, bool shot)
        {
            this.cfg = cfg;
            W = Math.Max(32, w);
            H = Math.Max(32, h);
            pal = PaletteLibrary.Find(cfg.Palette);
            bg = BgDef.Find(cfg.Background);
            sc = Math.Max(W / 1440f, H / 860f);
            if (sc < 0.05f) sc = 0.05f;
            ox = (W - 1440f * sc) * 0.5f;
            oy = (H - 860f * sc) * 0.5f;
            seed = (uint)(cfg.Seed * 7919 + 104729);
            quality = cfg.Quality == "low" ? 0 : (cfg.Quality == "high" ? 2 : 1);
            alphaMul = cfg.Strength <= 0 ? 0f : Math.Min(2.0f, (float)Math.Pow(cfg.Strength / 45.0, 0.85));
            diffN = cfg.Diffusion / 100f;
            edgeN = cfg.Edge / 100f;
            granN = cfg.Granulation / 100f;
            densityN = (cfg.Density - 4f) / 56f;
            grain = Noise.Grain();
            ia = new ImageAttributes();
            cm = new ColorMatrix();

            // 1. paper (+ ghost of the captured / synthesised desktop)
            paper = BackdropFactory.MakePaper(W, H, sc, cfg, pal, bg, capturedDesktop, seed);
            owned.Add(paper);

            // 2. exit bloom is tiny and quick to build
            exitBloom = BackdropFactory.MakeExitBloom(W, H, sc, bg, pal, seed);
            owned.Add(exitBloom);

            underlay = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
            owned.Add(underlay);

            elapsed = StartTime;

            if (alphaMul > 0.0005f)
            {
                comp = Composition.Build(cfg, pal, bg);
                gp = new GenParams();
                gp.Cfg = cfg; gp.Pal = pal; gp.Bg = bg;
                gp.Sc = sc;
                gp.DiffN = diffN; gp.EdgeN = edgeN; gp.GranN = granN; gp.AlphaMul = alphaMul;
                gp.Octaves = quality == 0 ? 2 : (quality == 1 ? 3 : 4);
                gp.Quality = quality;
                gp.Grain = grain;

                // 3. persistent composition layer (baked, blitted each frame)
                persist = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
                owned.Add(persist);
                using (Graphics pg = Graphics.FromImage(persist))
                {
                    pg.Clear(Color.Transparent);
                    pg.CompositingMode = CompositingMode.SourceOver;
                    pg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    pg.PixelOffsetMode = PixelOffsetMode.Half;
                    foreach (WashSpec s in comp.Persist)
                    {
                        Bitmap t = null;
                        try
                        {
                            t = TextureFactory.MakeWash(s, gp);
                            int px = (int)Math.Round(ox + s.RectX * sc);
                            int py = (int)Math.Round(oy + s.RectY * sc);
                            pg.DrawImageUnscaled(t, px, py);
                        }
                        finally
                        {
                            if (t != null) t.Dispose();
                        }
                    }
                }

                // 4. dynamic hero washes (slow breathing + tiny independent drift)
                foreach (WashSpec s in comp.Dynamic)
                {
                    Bitmap t = TextureFactory.MakeWash(s, gp);
                    WashSprite sp = new WashSprite();
                    sp.Spec = s;
                    sp.Tex = t;
                    sp.X = (int)Math.Round(ox + s.RectX * sc);
                    sp.Y = (int)Math.Round(oy + s.RectY * sc);
                    sp.Phase = (float)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 3, 11u) * U.TAU);
                    sp.Phase2 = (float)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 7, 13u) * U.TAU);
                    heroes.Add(sp);
                    owned.Add(t);
                }

                // 5. visitor wash pool
                foreach (WashSpec s in comp.Visitors)
                {
                    Bitmap t = TextureFactory.MakeWash(s, gp);
                    WashSprite sp = new WashSprite();
                    sp.Spec = s;
                    sp.Tex = t;
                    sp.X = (int)Math.Round(ox + s.RectX * sc);
                    sp.Y = (int)Math.Round(oy + s.RectY * sc);
                    sp.Phase = (float)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 17, 21u) * U.TAU);
                    sp.Phase2 = (float)(Noise.Hash((int)(s.Seed & 0x7FFFFFFF), 19, 23u) * U.TAU);
                    visitors.Add(sp);
                    owned.Add(t);
                }

                // 6. ink overlay (hairlines, dots, symbols, spray, gestures)
                ink = InkPainter.Build(comp, cfg, pal, bg, sc, ox, oy, W, H, alphaMul, edgeN, grain, seed);
                owned.Add(ink);

                // 7. flowing colour fields (under the persistent layer)
                if (cfg.Flow > 0)
                {
                    float flowN = cfg.Flow / 100f;
                    float flowAlpha = (0.30f + 0.70f * flowN) * U.Smooth(0f, 0.10f, flowN);
                    flowAmpPx = (cfg.Drift / 100f) * 160f * sc;
                    flowSpeedFactor = 0.45f + 1.25f * flowN;
                    padPx = (int)Math.Ceiling(flowAmpPx) + 8;
                    padPy = padPx;
                    flowW = W + 2 * padPx;
                    flowH = H + 2 * padPy;
                    flowA = BackdropFactory.MakeFlowLayer(flowW, flowH, padPx, padPy, sc, ox, oy, comp.AX, comp.AY, comp.R, 0, pal, bg, flowAlpha, seed + 4101u);
                    flowB = BackdropFactory.MakeFlowLayer(flowW, flowH, padPx, padPy, sc, ox, oy, comp.AX, comp.AY, comp.R, 1, pal, bg, flowAlpha, seed + 8203u);
                    owned.Add(flowA);
                    owned.Add(flowB);
                    flowEnabled = true;
                    UpdateUnderlay(true);
                }
                else
                {
                    CopyPaperToUnderlay();
                }
            }
            else
            {
                comp = null;
                gp = null;
                CopyPaperToUnderlay();
            }
        }

        private void CopyPaperToUnderlay()
        {
            using (Graphics g = Graphics.FromImage(underlay))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(paper, 0, 0);
            }
        }

        public void SetTime(float t)
        {
            elapsed = t;
            lastAx = int.MinValue;
            UpdateUnderlay(true);
        }

        // Rebuild the paper+flow underlay only when the quantised flow offsets
        // change, and at most ~14 times a second.  This keeps the flowing
        // gradient cheap: it is just two pre-rendered large images sliding.
        private void UpdateUnderlay(bool force)
        {
            if (!flowEnabled || flowA == null || flowB == null) return;
            float tt = elapsed * flowSpeedFactor;
            float w = U.TAU * tt / Period;
            float amp = flowAmpPx;
            int ax = (int)(Math.Round(amp * Math.Sin(w + 0.8f) / 2f) * 2);
            int ay = (int)(Math.Round(amp * 0.62f * Math.Cos(w + 2.1f) / 2f) * 2);
            int bx = (int)(Math.Round(amp * 0.72f * Math.Sin(w + 2.7f) / 2f) * 2);
            int by = (int)(Math.Round(amp * 0.80f * Math.Cos(w + 0.35f) / 2f) * 2);
            if (!force && ax == lastAx && ay == lastAy && bx == lastBx && by == lastBy) { flowDirty = false; return; }
            long now = Stopwatch.GetTimestamp();
            double since = (now - lastUnderlayTicks) / (double)Stopwatch.Frequency;
            if (!force && lastAx != int.MinValue && since < 0.065) { flowDirty = true; return; }
            lastAx = ax; lastAy = ay; lastBx = bx; lastBy = by;
            lastUnderlayTicks = now;
            flowDirty = false;
            try
            {
                using (Graphics g = Graphics.FromImage(underlay))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImageUnscaled(paper, 0, 0);
                    g.CompositingMode = CompositingMode.SourceOver;
                    g.DrawImage(flowA, new Rectangle(0, 0, W, H), padPx + ax, padPy + ay, W, H, GraphicsUnit.Pixel);
                    g.DrawImage(flowB, new Rectangle(0, 0, W, H), padPx + bx, padPy + by, W, H, GraphicsUnit.Pixel);
                }
            }
            catch
            {
                CopyPaperToUnderlay();
            }
        }

        public bool BeginExit()
        {
            if (exiting) return false;
            exiting = true;
            exitTimer = 0f;
            return true;
        }

        public void Update(float dt)
        {
            if (dt < 0f || float.IsNaN(dt) || float.IsInfinity(dt)) dt = 1f / 30f;
            if (dt > 0.1f) dt = 0.1f;
            if (exiting)
            {
                exitTimer += dt;
                if (exitTimer > ExitDuration + 0.2f) exitTimer = ExitDuration + 0.2f;
                return;
            }
            elapsed += dt * (float)cfg.Speed;
            if (elapsed > 1000000f) elapsed -= Period * 100000f;
            if (flowEnabled) UpdateUnderlay(false);
        }

        private void DrawAlpha(Graphics g, Bitmap bmp, int x, int y, float alpha)
        {
            if (alpha <= 0.004f) return;
            if (alpha >= 0.992f)
            {
                g.DrawImageUnscaled(bmp, x, y);
                return;
            }
            cm.Matrix00 = 1f; cm.Matrix11 = 1f; cm.Matrix22 = 1f; cm.Matrix33 = alpha; cm.Matrix44 = 1f;
            cm.Matrix01 = 0f; cm.Matrix02 = 0f; cm.Matrix03 = 0f; cm.Matrix04 = 0f;
            cm.Matrix10 = 0f; cm.Matrix12 = 0f; cm.Matrix13 = 0f; cm.Matrix14 = 0f;
            cm.Matrix20 = 0f; cm.Matrix21 = 0f; cm.Matrix23 = 0f; cm.Matrix24 = 0f;
            cm.Matrix30 = 0f; cm.Matrix31 = 0f; cm.Matrix32 = 0f; cm.Matrix34 = 0f;
            cm.Matrix40 = 0f; cm.Matrix41 = 0f; cm.Matrix42 = 0f; cm.Matrix43 = 0f;
            ia.SetColorMatrix(cm);
            g.DrawImage(bmp, new Rectangle(x, y, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
        }

        private void DrawAlphaFull(Graphics g, Bitmap bmp, float alpha)
        {
            if (alpha <= 0.004f) return;
            if (alpha >= 0.994f)
            {
                g.DrawImageUnscaled(bmp, 0, 0);
                return;
            }
            cm.Matrix00 = 1f; cm.Matrix11 = 1f; cm.Matrix22 = 1f; cm.Matrix33 = alpha; cm.Matrix44 = 1f;
            cm.Matrix01 = 0f; cm.Matrix02 = 0f; cm.Matrix03 = 0f; cm.Matrix04 = 0f;
            cm.Matrix10 = 0f; cm.Matrix12 = 0f; cm.Matrix13 = 0f; cm.Matrix14 = 0f;
            cm.Matrix20 = 0f; cm.Matrix21 = 0f; cm.Matrix23 = 0f; cm.Matrix24 = 0f;
            cm.Matrix30 = 0f; cm.Matrix31 = 0f; cm.Matrix32 = 0f; cm.Matrix34 = 0f;
            cm.Matrix40 = 0f; cm.Matrix41 = 0f; cm.Matrix42 = 0f; cm.Matrix43 = 0f;
            ia.SetColorMatrix(cm);
            g.DrawImage(bmp, new Rectangle(0, 0, W, H), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
        }

        // Move an already-composed full-canvas layer by (gx, gy) pixels.
        private void BlitShifted(Graphics g, Bitmap bmp, int gx, int gy)
        {
            if (gx == 0 && gy == 0)
            {
                g.DrawImageUnscaled(bmp, 0, 0);
                return;
            }
            int dx = gx > 0 ? gx : 0;
            int dy = gy > 0 ? gy : 0;
            int sx = gx < 0 ? -gx : 0;
            int sy = gy < 0 ? -gy : 0;
            int cw = W - Math.Abs(gx);
            int ch = H - Math.Abs(gy);
            if (cw <= 0 || ch <= 0) return;
            g.DrawImage(bmp, new Rectangle(dx, dy, cw, ch), sx, sy, cw, ch, GraphicsUnit.Pixel);
        }

        private void DrawAnimatedPigmentRibbons(Graphics g, float phase)
        {
            // Soft, translucent pigment strokes move independently of the
            // baked composition.  Their changing curves create a visible
            // evolving layer without rebuilding expensive per-pixel washes.
            // Respects the shared controls: Strength (opacity), Flow (0 = off),
            // Drift (motion amplitude) and the active palette / background.
            float flowN = cfg.Flow / 100f;
            if (flowN <= 0.001f) return;
            float driftN = cfg.Drift / 100f;
            float gain = alphaMul * (0.55f + 0.45f * flowN);
            if (gain <= 0.004f) return;
            float w = W;
            float h = H;
            float amp = Math.Min(w, h) * 0.075f * (0.20f + 0.80f * driftN);
            int[] roles = new int[] { 0, 2, 4 };
            float[] baseA = bg.Dark ? new float[] { 30f, 24f, 22f } : new float[] { 24f, 22f, 20f };
            for (int i = 0; i < 3; i++)
            {
                float p = phase + i * 2.0943951f;
                float y = h * (0.28f + i * 0.22f) + (float)Math.Sin(p * 0.72f) * amp;
                float x = w * (0.12f + i * 0.31f) + (float)Math.Cos(p) * amp;
                Color pigment = pal.Pig(roles[i], bg.Dark);
                int aWash = (int)Math.Max(0, Math.Min(255, Math.Round(baseA[i] * gain)));
                int aEdge = (int)Math.Max(0, Math.Min(255, Math.Round((baseA[i] + 18f) * gain)));
                if (aWash < 2) continue;
                using (GraphicsPath path = new GraphicsPath())
                using (Pen wash = new Pen(Color.FromArgb(aWash, pigment.R, pigment.G, pigment.B), Math.Max(5f, 13f * sc)))
                using (Pen edge = new Pen(Color.FromArgb(aEdge, pigment.R, pigment.G, pigment.B), Math.Max(1f, 1.8f * sc)))
                {
                    path.AddBezier(
                        new PointF(-amp + x * 0.12f, y - amp * 0.7f),
                        new PointF(w * 0.24f + (float)Math.Sin(p + 0.8f) * amp, y + amp * 1.35f),
                        new PointF(w * 0.68f + (float)Math.Cos(p + 1.6f) * amp, y - amp * 1.2f),
                        new PointF(w + amp, y + (float)Math.Sin(p + 2.1f) * amp));
                    g.DrawPath(wash, path);
                    g.DrawPath(edge, path);
                }
            }
        }

        public void Draw(Graphics g)
        {
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.None;

            if (comp == null || alphaMul <= 0.0005f || persist == null)
            {
                g.DrawImageUnscaled(paper, 0, 0);
            }
            else
            {
                float t = elapsed;
                float ph = U.TAU * t / Period;

                // underlay = paper + flowing colour fields
                g.DrawImageUnscaled(underlay, 0, 0);

                // the big composition drifts and breathes as one
                float gAmp = (cfg.Drift / 100f) * 34f * sc;
                int gdx = (int)Math.Round(gAmp * Math.Sin(ph + 0.6f));
                int gdy = (int)Math.Round(gAmp * 0.50f * Math.Cos(ph + 1.9f));
                BlitShifted(g, persist, gdx, gdy);

                // dynamic hero washes: breathing alpha + small drift
                float hAmp = (cfg.Drift / 100f) * 15f * sc;
                for (int i = 0; i < heroes.Count; i++)
                {
                    WashSprite sp = heroes[i];
                    float a = 0.76f + 0.24f * (0.5f + 0.5f * (float)Math.Sin(ph + sp.Phase));
                    int hx = (int)Math.Round(hAmp * Math.Sin(ph + sp.Phase2));
                    int hy = (int)Math.Round(hAmp * 0.7f * Math.Cos(ph + sp.Phase));
                    DrawAlpha(g, sp.Tex, sp.X + gdx + hx, sp.Y + gdy + hy, a);
                }

                // visitors: born, bloom, linger, fade away.  A cyclic shift of
                // the wash pool every period keeps swaps hidden at alpha = 0.
                int vc = visitors.Count;
                if (vc > 0 && comp.Slots > 0)
                {
                    float vAmp = (cfg.Drift / 100f) * 11f * sc;
                    for (int i = 0; i < comp.Slots; i++)
                    {
                        float raw = t / Period + i / (float)comp.Slots;
                        int cyc = (int)Math.Floor(raw);
                        float u = raw - cyc;
                        float env = U.Smooth(0f, 0.16f, u) * (1f - U.Smooth(0.42f, 0.68f, u));
                        if (env <= 0.003f) continue;
                        int idx = ((i + cyc * 3) % vc + vc) % vc;
                        WashSprite sp = visitors[idx];
                        float a = env * (0.86f + 0.14f * (0.5f + 0.5f * (float)Math.Sin(U.TAU * (u + sp.Phase2 / U.TAU))));
                        int vx = (int)Math.Round(vAmp * Math.Sin(U.TAU * (u * 0.85f + sp.Phase / U.TAU)) * env);
                        int vy = (int)Math.Round(vAmp * 0.7f * Math.Cos(U.TAU * (u * 0.65f + sp.Phase2 / U.TAU)) * env);
                        DrawAlpha(g, sp.Tex, sp.X + vx, sp.Y + vy, a);
                    }
                }

                // Independently flowing pigment ribbons add a second,
                // evolving motion layer (palette-aware, gated by Flow/Strength/Drift).
                DrawAnimatedPigmentRibbons(g, ph);

                // ink overlay drifts together with the baked composition
                if (ink != null) BlitShifted(g, ink, gdx, gdy);
            }

            // natural exit: a paper-toned wash blooms over the frame, then the
            // blank paper takes its place.  Both are smooth alpha ramps.
            if (exiting)
            {
                float e = exitTimer;
                float ba = U.Smooth(0f, 0.46f, e) * 0.88f;
                if (exitBloom != null) DrawAlphaFull(g, exitBloom, ba);
                float pa = U.Smooth(0.28f, 0.94f, e);
                DrawAlphaFull(g, paper, pa);
            }
        }

        public void Dispose()
        {
            try { if (ia != null) ia.Dispose(); } catch { }
            for (int i = 0; i < owned.Count; i++)
            {
                try { if (owned[i] != null) owned[i].Dispose(); } catch { }
            }
            owned.Clear();
            heroes.Clear();
            visitors.Clear();
            paper = underlay = persist = ink = flowA = flowB = exitBloom = null;
        }
    }

    // ---------------------------------------------------------------------
    //  /s full-screen and /p container preview window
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
        private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const float ExitSecs = 1.05f;

        private readonly Timer timer = new Timer();
        private readonly IntPtr previewParent;
        private readonly Bitmap captured;
        private readonly WcConfig cfg;
        private readonly Rectangle vp;
        private WatercolorScene scene;
        private Stopwatch clock;
        private long lastTicks;
        private long nextResumeSample;
        private Point startCursor;
        private bool ready;
        private bool cursorHidden;
        private bool closing;
        private int sceneW, sceneH;

        // optional performance trace (WATERCOLOR_TRACE=1)
        private readonly bool trace;
        private long statTicks;
        private int statFrames;
        private long paintTicks;
        private int paintFrames;
        private long pendingSinceTicks;
        private int pendingW, pendingH;

        public ScreensaverForm(IntPtr previewParent, Bitmap captured, WcConfig cfg)
        {
            this.previewParent = previewParent;
            this.captured = captured;
            this.cfg = cfg;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(8, 14, 13);
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            Text = "幾何水彩";
            vp = SystemInformation.VirtualScreen;
            trace = Environment.GetEnvironmentVariable("WATERCOLOR_TRACE") != null;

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
                BuildScene(pw, ph);
                StartTimer();
                Program.Trace("preview shown " + pw + "x" + ph + " parent " + previewParent);
                return;
            }

            // ---- fullscreen ------------------------------------------------
            try { Bounds = vp; } catch { }
            try { Cursor.Hide(); cursorHidden = true; } catch { }
            try { Activate(); BringToFront(); SetForegroundWindow(Handle); } catch { }
            int sw = ClientSize.Width, sh = ClientSize.Height;
            if (sw < 32 || sh < 32) { sw = vp.Width; sh = vp.Height; }
            BuildScene(sw, sh);
            StartTimer();
            BeginInvoke((MethodInvoker)delegate
            {
                try { startCursor = Cursor.Position; } catch { }
                ready = true;
            });
            Program.Trace("fullscreen shown " + sw + "x" + sh + " vp=" + vp);
        }

        private void StartTimer()
        {
            clock = Stopwatch.StartNew();
            lastTicks = clock.ElapsedTicks;
            statTicks = Stopwatch.GetTimestamp();
            pendingSinceTicks = 0;
            pendingW = 0; pendingH = 0;
            timer.Interval = 30;
            timer.Tick += Tick;
            timer.Start();
        }

        private void BuildScene(int w, int h)
        {
            ClearScene();
            sceneW = w; sceneH = h;
            try
            {
                scene = new WatercolorScene(cfg, w, h, IsPreview() ? null : captured, false);
                Program.Trace("scene built " + w + "x" + h);
            }
            catch (Exception ex)
            {
                Program.LogError(ex);
                scene = null;
            }
        }

        private void ClearScene()
        {
            if (scene != null)
            {
                try { scene.Dispose(); } catch { }
                scene = null;
            }
        }

        private void TriggerExit(string why)
        {
            if (IsPreview() || scene == null || scene.Exiting || closing) return;
            if (scene.BeginExit())
            {
                Program.Trace("exit: " + why);
                Invalidate();
            }
        }

        private void Tick(object sender, EventArgs e)
        {
            if (closing || scene == null || clock == null) return;
            long now = clock.ElapsedTicks;
            float dt = (float)((now - lastTicks) / (double)Stopwatch.Frequency);
            lastTicks = now;
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) dt = 1f / 30f;
            if (dt > 0.1f) dt = 0.1f;        // clamp after sleep / hitch

            if (IsPreview())
            {
                if (!IsWindow(previewParent))
                {
                    closing = true;
                    Close();
                    return;
                }
                // if the preview control is resized, rebuild after it settles
                try
                {
                    RECT rc;
                    if (GetClientRect(previewParent, out rc))
                    {
                        int pw = rc.Right - rc.Left, ph = rc.Bottom - rc.Top;
                        if (pw > 40 && ph > 30 && (Math.Abs(pw - sceneW) > 8 || Math.Abs(ph - sceneH) > 8))
                        {
                            if (pendingW != pw || pendingH != ph || pendingSinceTicks == 0)
                            {
                                pendingW = pw; pendingH = ph;
                                pendingSinceTicks = now;
                            }
                            else if ((now - pendingSinceTicks) / (double)Stopwatch.Frequency > 0.4)
                            {
                                int nw = Math.Min(1600, pw), nh = Math.Min(1200, ph);
                                try { SetWindowPos(Handle, IntPtr.Zero, 0, 0, nw, nh, SWP_NOZORDER | SWP_NOACTIVATE); } catch { }
                                BuildScene(nw, nh);
                                pendingSinceTicks = 0; pendingW = 0; pendingH = 0;
                                lastTicks = clock.ElapsedTicks;
                                Invalidate();
                                return;
                            }
                        }
                        else
                        {
                            pendingSinceTicks = 0; pendingW = 0; pendingH = 0;
                        }
                    }
                }
                catch { }
            }
            else
            {
                if (ready && !scene.Exiting)
                {
                    try
                    {
                        Point p = Cursor.Position;
                        if (Math.Abs(p.X - startCursor.X) > 6 || Math.Abs(p.Y - startCursor.Y) > 6)
                            TriggerExit("cursor");
                    }
                    catch { }
                }
            }

            scene.Update(dt);
            Invalidate();

            if (scene.Exiting && scene.ExitTimer >= ExitSecs)
            {
                closing = true;
                Close();
                return;
            }

            if (trace)
            {
                statFrames++;
                long ts = Stopwatch.GetTimestamp();
                double sec = (ts - statTicks) / (double)Stopwatch.Frequency;
                if (sec >= 2.0)
                {
                    double avgPaint = paintFrames > 0 ? paintTicks * 1000.0 / (Stopwatch.Frequency * paintFrames) : 0.0;
                    Program.Trace("fps=" + (statFrames / sec).ToString("0.0", CultureInfo.InvariantCulture)
                        + " paint=" + avgPaint.ToString("0.00", CultureInfo.InvariantCulture) + "ms"
                        + " frames=" + statFrames + " scene=" + sceneW + "x" + sceneH
                        + " elapsed=" + scene.Elapsed.ToString("0.0", CultureInfo.InvariantCulture));
                    statFrames = 0; paintFrames = 0; paintTicks = 0; statTicks = ts;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!ready || IsPreview() || scene == null || closing) return;
            try
            {
                Point p = Cursor.Position;
                if (Math.Abs(p.X - startCursor.X) > 6 || Math.Abs(p.Y - startCursor.Y) > 6)
                    TriggerExit("mousemove");
            }
            catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!IsPreview()) TriggerExit("mousedown");
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!IsPreview()) TriggerExit("mousewheel");
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!IsPreview()) TriggerExit("keydown");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            long t0 = trace ? Stopwatch.GetTimestamp() : 0;
            try
            {
                if (scene != null) scene.Draw(e.Graphics);
                else e.Graphics.Clear(BackColor);
            }
            catch (Exception ex)
            {
                Program.LogError(ex);
                try { e.Graphics.Clear(BackColor); } catch { }
            }
            if (trace)
            {
                paintTicks += Stopwatch.GetTimestamp() - t0;
                paintFrames++;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { timer.Stop(); } catch { }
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
                ClearScene();
                try { if (captured != null) captured.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
