using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Media.Animation;

namespace StarWars
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            string raw = args.Length > 0 ? (args[0] == null ? "" : args[0].Trim()) : "/s";
            string lower = raw.ToLowerInvariant();

            if (lower.StartsWith("/c") || lower.StartsWith("-c"))
            {
                MessageBox.Show(
                    "星球大戰 · 真正 3D\n\n" +
                    "藍白艦隊對紅隊：輕型攔截機、中型戰機、重型炮艦三種機種，自己 AI 纏鬥、護盾、爆炸、重生。\n" +
                    "鏡頭緩慢漂移，無畫面震動。\n\n" +
                    "一動滑鼠、撳一下或者按任何鍵，全部戰機就會 hyperspace 走，約 1 秒後退出。\n" +
                    "詳細參數（戰機數量、節奏、開火、鏡頭、星雲、Bloom 等）請在「螢幕保護程式」控制台右欄調整。",
                    "星球大戰", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            if (lower.StartsWith("/shot") || lower.StartsWith("-shot"))
            {
                return Shot(args);
            }

            if (lower.StartsWith("/bench") || lower.StartsWith("-bench"))
            {
                return Bench(args);
            }

            bool preview = lower.StartsWith("/p") || lower.StartsWith("-p");
            long handle = 0;
            if (preview && args.Length > 1) long.TryParse(args[1], out handle);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            SaverForm form = new SaverForm(preview ? new IntPtr(handle) : IntPtr.Zero);
            Application.Run(form);
            return 0;
        }

        static int Shot(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "starwars-preview.png";
            double seconds = 12.0;
            if (args.Length > 2)
            {
                double.TryParse(args[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out seconds);
            }
            int seed = 20261222;
            if (args.Length > 3) int.TryParse(args[3], out seed);
            try
            {
                int w = 1440, h = 860;
                Config cfg = Config.Load();
                Scene scene = new Scene(cfg, w, h, seed);
                double t = 0;
                while (t < seconds - 1e-9)
                {
                    double d = Math.Min(1.0 / 60.0, seconds - t);
                    scene.Step(d);
                    t += d;
                }
                scene.Root.Measure(new System.Windows.Size(w, h));
                scene.Root.Arrange(new System.Windows.Rect(0, 0, w, h));
                scene.Root.UpdateLayout();
                System.Windows.Media.Imaging.RenderTargetBitmap rtb =
                    new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96,
                        System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(scene.Root);
                System.Windows.Media.Imaging.PngBitmapEncoder enc =
                    new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                using (FileStream fs = File.Create(path)) enc.Save(fs);
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.AppendAllText("starwars-error.log",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " /shot: " + ex + "\r\n");
                }
                catch { }
                return 1;
            }
        }

        static int Bench(string[] args)
        {
            int w = 1920, h = 1080, frames = 60;
            if (args.Length > 2) { int.TryParse(args[1], out w); int.TryParse(args[2], out h); }
            if (args.Length > 3) int.TryParse(args[3], out frames);
            try
            {
                Config cfg = Config.Load();
                Scene scene = new Scene(cfg, w, h, 20261222);
                for (int i = 0; i < 30; i++) scene.Step(1.0 / 60.0);
                Stopwatch sw = Stopwatch.StartNew();
                for (int i = 0; i < frames; i++) scene.Step(1.0 / 30.0);
                sw.Stop();
                try
                {
                    File.AppendAllText("starwars-bench.log",
                        string.Format("bench {0}x{1}: {2:F1} ms/step over {3} steps\r\n",
                            w, h, sw.Elapsed.TotalMilliseconds / frames, frames));
                }
                catch { }
                return 0;
            }
            catch { return 1; }
        }
    }

    class SaverForm : Form
    {
        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vkey);
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int L, T, R, B; }

        private readonly IntPtr previewParent;
        private readonly bool preview;
        private ElementHost host;
        private Scene scene;
        private System.Windows.Forms.Timer timer;
        private Stopwatch clock;
        private Point startCursor;
        private bool ready;
        private bool leaving;
        private double leaveClock;
        private double lastStep;
        private Rectangle vp;

        public SaverForm(IntPtr previewParent)
        {
            this.previewParent = previewParent;
            this.preview = previewParent != IntPtr.Zero;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.Black;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            vp = SystemInformation.VirtualScreen;

            if (!preview)
            {
                Bounds = vp;
                TopMost = true;
            }
            else
            {
                RECT r;
                if (GetClientRect(previewParent, out r))
                {
                    Bounds = new Rectangle(0, 0, Math.Max(200, r.R), Math.Max(150, r.B));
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

            Config cfg = Config.Load();
            int seed = (int)((DateTime.Now.Ticks ^ (long)Environment.TickCount) & 0x7FFFFFF);
            scene = new Scene(cfg, Math.Max(320, ClientSize.Width), Math.Max(200, ClientSize.Height), seed);

            host = new ElementHost();
            host.Dock = DockStyle.Fill;
            host.Child = scene.Root;
            Controls.Add(host);

            if (preview)
            {
                try
                {
                    SetParent(Handle, previewParent);
                    RECT r;
                    if (GetClientRect(previewParent, out r))
                    {
                        SetWindowPos(Handle, IntPtr.Zero, 0, 0, Math.Max(1, r.R), Math.Max(1, r.B), 0x0004 | 0x0010 | 0x0040);
                    }
                }
                catch { }
            }
            else
            {
                try { Cursor.Hide(); } catch { }
                AddIntroSnapshot();
            }

            clock = Stopwatch.StartNew();
            lastStep = 0.0;
            startCursor = Cursor.Position;
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 16;
            timer.Tick += Tick;
            timer.Start();

            BeginInvoke((MethodInvoker)delegate
            {
                startCursor = Cursor.Position;
                ready = true;
            });
        }

        // Fades the real desktop into the 3D battle at startup (the desktop
        // background capture is kept from the previous version).
        private void AddIntroSnapshot()
        {
            try
            {
                using (Bitmap shot = new Bitmap(Math.Max(1, vp.Width), Math.Max(1, vp.Height), PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(shot))
                    {
                        g.CopyFromScreen(vp.Left, vp.Top, 0, 0, new Size(Math.Max(1, vp.Width), Math.Max(1, vp.Height)));
                    }
                    IntPtr hbmp = shot.GetHbitmap();
                    System.Windows.Media.Imaging.BitmapSource src;
                    try
                    {
                        src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                            hbmp, IntPtr.Zero, System.Windows.Int32Rect.Empty,
                            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                    }
                    finally
                    {
                        DeleteObject(hbmp);
                    }
                    System.Windows.Controls.Image img = new System.Windows.Controls.Image();
                    img.Source = src;
                    img.Stretch = System.Windows.Media.Stretch.Fill;
                    img.IsHitTestVisible = false;
                    scene.Root.Children.Add(img);
                    DoubleAnimation fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(1300));
                    fade.BeginTime = TimeSpan.FromMilliseconds(450);
                    fade.FillBehavior = FillBehavior.HoldEnd;
                    img.BeginAnimation(System.Windows.UIElement.OpacityProperty, fade);
                }
            }
            catch { }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr h);

        private void Tick(object sender, EventArgs e)
        {
            if (!IsHandleCreated) return;
            if (scene == null || clock == null) return;

            if (preview && !IsWindow(previewParent))
            {
                Close();
                return;
            }

            double now = clock.Elapsed.TotalSeconds;
            double dt = now - lastStep;
            lastStep = now;
            if (dt < 0) dt = 0;
            if (dt > 0.1) dt = 0.1;

            if (!preview && ready && !leaving)
            {
                Point p = Cursor.Position;
                if (Math.Abs(p.X - startCursor.X) + Math.Abs(p.Y - startCursor.Y) > 6)
                {
                    BeginLeave();
                }
                else if ((GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0)
                {
                    BeginLeave();
                }
            }

            scene.Step(dt);

            if (leaving)
            {
                if (scene.HyperDone || now - leaveClock > 1.35)
                {
                    Close();
                    return;
                }
            }

            // keep the WPF visual size in sync with the host window
            if (scene.Root != null)
            {
                double w = host.ClientSize.Width, h = host.ClientSize.Height;
                if (w > 8 && h > 8 && (Math.Abs(scene.Root.ActualWidth - w) > 2 || Math.Abs(scene.Root.ActualHeight - h) > 2))
                {
                    scene.SetSize(w, h);
                }
            }
        }

        private void BeginLeave()
        {
            if (leaving) return;
            leaving = true;
            leaveClock = clock.Elapsed.TotalSeconds;
            try { scene.BeginHyperspace(); } catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!ready || preview || leaving) return;
            Point p = Cursor.Position;
            if (Math.Abs(p.X - startCursor.X) + Math.Abs(p.Y - startCursor.Y) > 6) BeginLeave();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!preview) BeginLeave();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!preview) BeginLeave();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { if (timer != null) timer.Stop(); } catch { }
            try { if (!preview) Cursor.Show(); } catch { }
            base.OnFormClosed(e);
            if (!preview) Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { if (timer != null) timer.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
