using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;
using SaverSuite;

namespace SaverPicker
{
    class ParamDef
    {
        public string Id, Type, Label, Group, Unit, Default, Options, Action;
        public double Min, Max, Step;
    }

    class ThemeDef
    {
        public string Id, Name, Description, File, Thumbnail, Preview, Version, ManifestPath;
        public int Order;
        public bool HasManifest;
        public List<ParamDef> Params = new List<ParamDef>();
        public string ThumbPath
        {
            get
            {
                if (Thumbnail == null) return null;
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Thumbnail);
            }
        }
        public string PreviewPath
        {
            get
            {
                if (Preview == null) return null;
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Preview);
            }
        }
        public string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, File); }
        }
    }

    // ---------- small K11 MUSEA-ish palette helpers ----------
    static class P
    {
        public static readonly Color Bg = Color.FromArgb(11, 15, 14);
        public static readonly Color Panel = Color.FromArgb(18, 25, 23);
        public static readonly Color PanelHi = Color.FromArgb(24, 33, 30);
        public static readonly Color Ivory = Color.FromArgb(242, 237, 227);
        public static readonly Color Muted = Color.FromArgb(165, 162, 152);
        public static readonly Color Gold = Color.FromArgb(200, 169, 106);
        public static readonly Color GoldHi = Color.FromArgb(226, 203, 152);
        public static readonly Color Emerald = Color.FromArgb(49, 91, 76);
        public static readonly Color Line = Color.FromArgb(59, 58, 50);
        public static readonly Font UiFont = new Font("Microsoft JhengHei UI", 9.75f);
        public static Font FontOf(float size, FontStyle style)
        {
            return new Font("Microsoft JhengHei UI", size, style);
        }
    }

    class Card : Panel
    {
        public int Radius = 8;
        public Color BorderColor = P.Line;
        public Color FillColor = P.Panel;
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = P.Bg;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(P.Bg);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath gp = Round(r, Radius))
            using (SolidBrush b = new SolidBrush(FillColor))
            using (Pen pen = new Pen(BorderColor, 1f))
            {
                g.FillPath(b, gp);
                g.DrawPath(pen, gp);
            }
        }
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath gp = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }
    }

    class GoldSlider : Control
    {
        public int MaxIndex = 100;
        public int Index = 0;
        public event EventHandler ValueChanged;
        public GoldSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Height = 26;
            Cursor = Cursors.Hand;
        }
        private int Pad { get { return 9; } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(P.Panel);
            int y = Height / 2;
            int x0 = Pad, x1 = Math.Max(Pad + 1, Width - Pad);
            using (Pen track = new Pen(P.Line, 3f)) { track.StartCap = LineCap.Round; track.EndCap = LineCap.Round; g.DrawLine(track, x0, y, x1, y); }
            float frac = MaxIndex <= 0 ? 0f : (float)Index / MaxIndex;
            float tx = x0 + (x1 - x0) * frac;
            using (Pen fill = new Pen(P.Gold, 3f)) { fill.StartCap = LineCap.Round; fill.EndCap = LineCap.Round; g.DrawLine(fill, x0, y, Math.Max(x0 + 0.5f, tx), y); }
            if (Focused)
            {
                using (Pen fp = new Pen(Color.FromArgb(110, P.Gold), 1f)) g.DrawEllipse(fp, tx - 10, y - 10, 20, 20);
            }
            using (SolidBrush thumb = new SolidBrush(P.GoldHi)) g.FillEllipse(thumb, tx - 6.5f, y - 6.5f, 13f, 13f);
            using (Pen thumbEdge = new Pen(Color.FromArgb(80, 255, 255, 255), 1f)) g.DrawEllipse(thumbEdge, tx - 6.5f, y - 6.5f, 13f, 13f);
        }
        private void SetFromX(int x)
        {
            int x0 = Pad, x1 = Math.Max(Pad + 1, Width - Pad);
            float f = (x - x0) / (float)(x1 - x0);
            if (f < 0f) f = 0f;
            if (f > 1f) f = 1f;
            int idx = (int)Math.Round(f * MaxIndex);
            if (idx < 0) idx = 0;
            if (idx > MaxIndex) idx = MaxIndex;
            if (idx != Index)
            {
                Index = idx;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            Capture = true;
            SetFromX(e.X);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) SetFromX(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) SetIndex(Index - 1);
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) SetIndex(Index + 1);
        }
        public void SetIndex(int idx)
        {
            if (idx < 0) idx = 0;
            if (idx > MaxIndex) idx = MaxIndex;
            if (idx == Index) return;
            Index = idx;
            Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }

    class ParamRow : Panel
    {
        public ParamDef Def;
        public Label NameLabel, ValueLabel;
        public GoldSlider Slider;
        public ComboBox Combo;
        public CheckBox Check;
        public Button Reseed;
        public int MinIdx, MaxIdx;
        public bool Updating;
    }

    class PreviewHost : Panel
    {
        public PreviewHost()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(8, 11, 10);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
        }
    }

    class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(uint action, uint param, IntPtr vparam, uint flags);
        private const uint SPI_SETSCREENSAVEACTIVE = 17;
        private const uint SPI_SETSCREENSAVETIMEOUT = 15;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDWININICHANGE = 0x02;

        private float scale = 1f;
        private Card headerPanel, leftPanel, centerPanel, rightPanel, bottomPanel;
        private Label titleLabel, subtitleLabel, headerRight;
        private ListBox list;
        private Label themeTitle, themeDesc, previewCaption, statusLabel;
        private Button groupBasic, groupAdvanced;
        private Panel paramsScroll;
        private PreviewHost previewHost;
        private NumericUpDown waitMinutes;
        private Label waitLabel, waitUnit;
        private Button btnStart, btnApply, btnReset, btnWin;

        private readonly List<ThemeDef> themes = new List<ThemeDef>();
        private readonly Dictionary<string, Image> imageCache = new Dictionary<string, Image>();
        private readonly Dictionary<string, Dictionary<string, string>> themeValues = new Dictionary<string, Dictionary<string, string>>();
        private readonly List<ParamRow> rows = new List<ParamRow>();
        private ThemeDef current;
        private bool showingAdvanced;
        private Process previewProc;
        private readonly Timer previewTimer = new Timer();
        private readonly Timer saveTimer = new Timer();
        private readonly Timer resizeTimer = new Timer();
        private bool loading;
        private string previewThemeId;
        private Process runningFullscreen;

        private int S(int v) { return (int)Math.Round(v * scale); }

        public MainForm()
        {
            Text = "螢幕保護程式";
            BackColor = P.Bg;
            ForeColor = P.Ivory;
            Font = P.UiFont;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1040, 680);
            ClientSize = new Size(1180, 760);
            DoubleBuffered = true;
            KeyPreview = true;

            headerPanel = new Card();
            headerPanel.FillColor = P.Bg;
            headerPanel.BorderColor = P.Bg;
            headerPanel.Radius = 0;
            Controls.Add(headerPanel);

            titleLabel = new Label();
            titleLabel.Text = "螢幕保護程式";
            titleLabel.ForeColor = P.Ivory;
            titleLabel.BackColor = P.Bg;
            titleLabel.Font = P.FontOf(21f, FontStyle.Bold);
            headerPanel.Controls.Add(titleLabel);

            subtitleLabel = new Label();
            subtitleLabel.Text = "S C R E E N S A V E R   A T E L I E R";
            subtitleLabel.ForeColor = P.Muted;
            subtitleLabel.BackColor = P.Bg;
            subtitleLabel.Font = P.FontOf(7.5f, FontStyle.Regular);
            headerPanel.Controls.Add(subtitleLabel);

            headerRight = new Label();
            headerRight.Text = "";
            headerRight.ForeColor = P.Muted;
            headerRight.BackColor = P.Bg;
            headerRight.TextAlign = ContentAlignment.MiddleRight;
            headerRight.Font = P.FontOf(8.5f, FontStyle.Regular);
            headerPanel.Controls.Add(headerRight);

            leftPanel = new Card();
            Controls.Add(leftPanel);

            list = new ListBox();
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = P.Panel;
            list.ForeColor = P.Ivory;
            list.IntegralHeight = false;
            list.DrawItem += List_DrawItem;
            list.SelectedIndexChanged += List_SelectedIndexChanged;
            leftPanel.Controls.Add(list);

            centerPanel = new Card();
            centerPanel.FillColor = P.Bg;
            centerPanel.BorderColor = P.Bg;
            centerPanel.Radius = 0;
            Controls.Add(centerPanel);

            previewHost = new PreviewHost();
            previewHost.BackgroundImageLayout = ImageLayout.Zoom;
            previewHost.Paint += PreviewHost_Paint;
            centerPanel.Controls.Add(previewHost);

            previewCaption = new Label();
            previewCaption.Text = "即時預覽 · 所有操作都唔會令預覽退出";
            previewCaption.ForeColor = P.Muted;
            previewCaption.BackColor = P.Bg;
            previewCaption.Font = P.FontOf(8f, FontStyle.Regular);
            previewCaption.TextAlign = ContentAlignment.MiddleLeft;
            centerPanel.Controls.Add(previewCaption);

            rightPanel = new Card();
            Controls.Add(rightPanel);

            themeTitle = new Label();
            themeTitle.ForeColor = P.Ivory;
            themeTitle.BackColor = P.Panel;
            themeTitle.Font = P.FontOf(15f, FontStyle.Bold);
            themeTitle.AutoEllipsis = true;
            rightPanel.Controls.Add(themeTitle);

            themeDesc = new Label();
            themeDesc.ForeColor = P.Muted;
            themeDesc.BackColor = P.Panel;
            themeDesc.Font = P.FontOf(8.5f, FontStyle.Regular);
            rightPanel.Controls.Add(themeDesc);

            groupBasic = NewGhostButton("基本");
            groupAdvanced = NewGhostButton("進階");
            groupBasic.Click += delegate { SetGroup(false); };
            groupAdvanced.Click += delegate { SetGroup(true); };
            rightPanel.Controls.Add(groupBasic);
            rightPanel.Controls.Add(groupAdvanced);

            paramsScroll = new Panel();
            paramsScroll.BackColor = P.Panel;
            paramsScroll.AutoScroll = true;
            rightPanel.Controls.Add(paramsScroll);

            bottomPanel = new Card();
            bottomPanel.FillColor = P.Panel;
            Controls.Add(bottomPanel);

            waitLabel = new Label();
            waitLabel.Text = "等候";
            waitLabel.ForeColor = P.Ivory;
            waitLabel.BackColor = P.Panel;
            waitLabel.Font = P.FontOf(9.5f, FontStyle.Regular);
            bottomPanel.Controls.Add(waitLabel);

            waitMinutes = new NumericUpDown();
            waitMinutes.Minimum = 1;
            waitMinutes.Maximum = 120;
            waitMinutes.Value = 5;
            waitMinutes.BackColor = P.PanelHi;
            waitMinutes.ForeColor = P.Ivory;
            waitMinutes.BorderStyle = BorderStyle.FixedSingle;
            waitMinutes.Font = P.FontOf(10f, FontStyle.Regular);
            bottomPanel.Controls.Add(waitMinutes);

            waitUnit = new Label();
            waitUnit.Text = "分鐘後自動開始";
            waitUnit.ForeColor = P.Muted;
            waitUnit.BackColor = P.Panel;
            waitUnit.Font = P.FontOf(8.5f, FontStyle.Regular);
            bottomPanel.Controls.Add(waitUnit);

            btnStart = NewButton("立即全螢幕", true);
            btnStart.Click += delegate { StartFullscreen(); };
            bottomPanel.Controls.Add(btnStart);

            btnApply = NewButton("套用為預設 saver", false);
            btnApply.Click += delegate { ApplySettings(); };
            bottomPanel.Controls.Add(btnApply);

            btnReset = NewButton("還原本主題預設", false);
            btnReset.Click += delegate { ResetTheme(); };
            bottomPanel.Controls.Add(btnReset);

            btnWin = NewButton("Windows 設定", false);
            btnWin.Click += delegate
            {
                try { Process.Start("rundll32.exe", "shell32.dll,Control_RunDLL desk.cpl,,1"); }
                catch { try { Process.Start("explorer.exe", "ms-settings:lockscreen"); } catch { } }
            };
            bottomPanel.Controls.Add(btnWin);

            statusLabel = new Label();
            statusLabel.ForeColor = P.Muted;
            statusLabel.BackColor = P.Bg;
            statusLabel.Font = P.FontOf(8f, FontStyle.Regular);
            statusLabel.TextAlign = ContentAlignment.MiddleRight;
            statusLabel.AutoEllipsis = true;
            Controls.Add(statusLabel);

            previewTimer.Interval = 350;
            previewTimer.Tick += delegate { previewTimer.Stop(); RestartPreview(); };
            saveTimer.Interval = 400;
            saveTimer.Tick += delegate { saveTimer.Stop(); SaveCurrent(); };
            resizeTimer.Interval = 500;
            resizeTimer.Tick += delegate { resizeTimer.Stop(); if (current != null) RestartPreview(); };

            Load += delegate
            {
                using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
                ScanThemes();
                LoadWaitMinutes();
                LayoutAll();
                if (themes.Count > 0)
                {
                    list.SelectedIndex = 0;
                }
                else
                {
                    themeTitle.Text = "搵唔到主題";
                    themeDesc.Text = "同一個資料夾內要有 *.scr（例如 火柴人.scr、煤炭屎鬼.scr、星球大戰.scr、幾何水彩.scr）。";
                    statusLabel.Text = "冇可用主題";
                }
            };
            Resize += delegate { if (IsHandleCreated) { LayoutAll(); resizeTimer.Stop(); resizeTimer.Start(); } };
            FormClosing += delegate
            {
                previewTimer.Stop();
                saveTimer.Stop();
                resizeTimer.Stop();
                SaveCurrent();
                StopPreview();
                foreach (Image img in imageCache.Values)
                {
                    try { img.Dispose(); } catch { }
                }
                imageCache.Clear();
            };
        }

        private Button NewGhostButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = P.Panel;
            b.ForeColor = P.Muted;
            b.Font = P.FontOf(9.5f, FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.TextAlign = ContentAlignment.MiddleCenter;
            return b;
        }

        private Button NewButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = primary ? P.Gold : P.Line;
            b.BackColor = primary ? P.Gold : P.PanelHi;
            b.ForeColor = primary ? Color.FromArgb(14, 18, 17) : P.Ivory;
            b.Font = P.FontOf(9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.MouseEnter += delegate { if (b.Enabled) b.BackColor = primary ? P.GoldHi : Color.FromArgb(34, 45, 41); };
            b.MouseLeave += delegate { b.BackColor = primary ? P.Gold : P.PanelHi; };
            return b;
        }

        // ---------------- layout ----------------

        private void LayoutAll()
        {
            if (headerPanel == null) return;
            int pad = S(20);
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int headerH = S(66);
            int bottomH = S(76);
            int leftW = S(286);
            int rightW = S(362);

            headerPanel.SetBounds(pad, pad, w - 2 * pad, headerH);
            titleLabel.Font = P.FontOf(21f, FontStyle.Bold);
            titleLabel.SetBounds(0, S(4), S(320), S(36));
            subtitleLabel.SetBounds(S(2), S(40), S(320), S(16));
            headerRight.SetBounds(headerPanel.Width - S(330), S(20), S(328), S(22));

            bottomPanel.SetBounds(pad, h - pad - bottomH, w - 2 * pad, bottomH);
            statusLabel.SetBounds(pad, h - pad - bottomH - S(22), w - 2 * pad, S(18));

            int bodyTop = pad + headerH + S(12);
            int bodyBottom = h - pad - bottomH - S(28);
            int bodyH = Math.Max(S(200), bodyBottom - bodyTop);
            leftPanel.SetBounds(pad, bodyTop, leftW, bodyH);
            list.ItemHeight = S(94);
            list.SetBounds(S(8), S(8), leftW - S(16), bodyH - S(16));

            rightPanel.SetBounds(w - pad - rightW, bodyTop, rightW, bodyH);
            int rp = S(18);
            themeTitle.SetBounds(rp, S(14), rightW - 2 * rp, S(30));
            themeDesc.SetBounds(rp, S(46), rightW - 2 * rp, S(46));
            int gbW = S(74);
            groupBasic.SetBounds(rp, S(96), gbW, S(30));
            groupAdvanced.SetBounds(rp + gbW + S(6), S(96), gbW, S(30));
            paramsScroll.SetBounds(S(10), S(134), rightW - S(20), Math.Max(S(80), bodyH - S(146)));

            centerPanel.SetBounds(pad + leftW + S(14), bodyTop, w - 2 * pad - leftW - rightW - S(28), bodyH);
            int cw = centerPanel.Width;
            int ch = centerPanel.Height;
            // 16:9 preview inside the centre column, centred, with caption underneath
            int capH = S(24);
            int availH = Math.Max(S(80), ch - capH - S(8));
            int availW = Math.Max(S(120), cw);
            int pw = availW;
            int ph = pw * 9 / 16;
            if (ph > availH)
            {
                ph = availH;
                pw = ph * 16 / 9;
            }
            int px = (cw - pw) / 2;
            int py = Math.Max(0, (ch - (ph + capH + S(4))) / 2);
            previewHost.SetBounds(px, py, pw, ph);
            previewCaption.SetBounds(px, py + ph + S(4), pw, capH);

            // bottom controls, laid left to right
            int bx = S(18);
            int by = (bottomH - S(32)) / 2;
            waitLabel.SetBounds(bx, by + S(4), S(42), S(24));
            waitMinutes.SetBounds(bx + S(46), by + S(2), S(70), S(28));
            waitUnit.SetBounds(bx + S(122), by + S(4), S(150), S(24));
            int bxx = bx + S(126) + S(162);
            int bh = S(36);
            int byy = (bottomH - bh) / 2;
            btnStart.SetBounds(bxx, byy, S(126), bh);
            btnApply.SetBounds(bxx + S(136), byy, S(168), bh);
            btnReset.SetBounds(bxx + S(314), byy, S(168), bh);
            btnWin.SetBounds(bxx + S(492), byy, S(122), bh);

            LayoutRows();
        }

        private void SetGroup(bool advanced)
        {
            showingAdvanced = advanced;
            groupBasic.BackColor = advanced ? P.Panel : P.PanelHi;
            groupBasic.ForeColor = advanced ? P.Muted : P.Ivory;
            groupAdvanced.BackColor = advanced ? P.PanelHi : P.Panel;
            groupAdvanced.ForeColor = advanced ? P.Ivory : P.Muted;
            groupBasic.Font = P.FontOf(9.5f, advanced ? FontStyle.Regular : FontStyle.Bold);
            groupAdvanced.Font = P.FontOf(9.5f, advanced ? FontStyle.Bold : FontStyle.Regular);
            LayoutRows();
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= themes.Count) return;
            ThemeDef t = themes[e.Index];
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush bg = new SolidBrush(sel ? P.PanelHi : P.Panel)) g.FillRectangle(bg, e.Bounds);
            if (sel)
            {
                using (SolidBrush bar = new SolidBrush(P.Gold)) g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + S(6), S(3), e.Bounds.Height - S(12));
            }
            int th = S(58);
            int tw = th * 16 / 9;
            Rectangle tr = new Rectangle(e.Bounds.X + S(14), e.Bounds.Y + S(14), tw, th);
            Image img = ThumbImage(t);
            if (img != null)
            {
                g.DrawImage(img, tr);
            }
            using (Pen frame = new Pen(P.Line, 1f)) g.DrawRectangle(frame, tr);
            int tx = tr.Right + S(12);
            int maxW = e.Bounds.Right - tx - S(8);
            using (Font f1 = P.FontOf(11f, FontStyle.Bold))
            using (Font f2 = P.FontOf(7.75f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(P.Ivory))
            using (SolidBrush b2 = new SolidBrush(P.Muted))
            {
                StringFormat sf = new StringFormat();
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(t.Name, f1, b1, new RectangleF(tx, e.Bounds.Y + S(12), maxW, S(24)), sf);
                sf.FormatFlags = StringFormatFlags.LineLimit;
                string desc = t.Description ?? "";
                g.DrawString(desc, f2, b2, new RectangleF(tx, e.Bounds.Y + S(38), maxW, S(40)), sf);
            }
        }

        private Image ThumbImage(ThemeDef t)
        {
            string path = t.ThumbPath;
            if (path != null && File.Exists(path))
            {
                Image cached;
                if (!imageCache.TryGetValue(path, out cached))
                {
                    try
                    {
                        using (FileStream fs = File.OpenRead(path))
                        using (Image src = Image.FromStream(fs))
                        {
                            cached = new Bitmap(src);
                        }
                    }
                    catch { cached = null; }
                    imageCache[path] = cached;
                }
                return cached;
            }
            return null;
        }

        private Image PreviewImage(ThemeDef t)
        {
            string path = t.PreviewPath;
            if (path != null && File.Exists(path))
            {
                Image cached;
                if (!imageCache.TryGetValue(path, out cached))
                {
                    try
                    {
                        using (FileStream fs = File.OpenRead(path))
                        using (Image src = Image.FromStream(fs))
                        {
                            cached = new Bitmap(src);
                        }
                    }
                    catch { cached = null; }
                    imageCache[path] = cached;
                }
                return cached;
            }
            return null;
        }

        // ---------------- theme scanning / manifest ----------------

        private void ScanThemes()
        {
            themes.Clear();
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string[] files = Directory.GetFiles(dir, "*.scr");
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                ThemeDef t = null;
                string manifest = Path.Combine(dir, name + ".saver.xml");
                if (File.Exists(manifest))
                {
                    try { t = ReadManifest(manifest); } catch { t = null; }
                }
                if (t == null)
                {
                    t = new ThemeDef();
                    t.Id = name.ToLowerInvariant();
                    t.Name = name;
                    t.Description = "";
                    t.Version = "";
                    t.Order = 999;
                    t.HasManifest = false;
                }
                t.File = Path.GetFileName(file);
                t.ManifestPath = File.Exists(manifest) ? manifest : null;
                themes.Add(t);
            }
            themes.Sort(delegate(ThemeDef a, ThemeDef b)
            {
                int c = a.Order.CompareTo(b.Order);
                if (c != 0) return c;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            loading = true;
            list.Items.Clear();
            foreach (ThemeDef t in themes) list.Items.Add(t.Name);
            loading = false;
        }

        private ThemeDef ReadManifest(string path)
        {
            XmlDocument doc = new XmlDocument();
            doc.Load(path);
            XmlElement root = doc.DocumentElement;
            if (root == null) return null;
            ThemeDef t = new ThemeDef();
            t.HasManifest = true;
            t.Id = ChildText(root, "id");
            t.Name = ChildText(root, "name");
            t.Description = ChildText(root, "description");
            t.Thumbnail = ChildText(root, "thumbnail");
            t.Preview = ChildText(root, "preview");
            t.Version = ChildText(root, "version");
            int ord;
            if (int.TryParse(ChildText(root, "order"), out ord)) t.Order = ord; else t.Order = 500;
            if (string.IsNullOrEmpty(t.Id)) t.Id = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (string.IsNullOrEmpty(t.Name)) t.Name = t.Id;
            XmlNodeList plist = root.SelectNodes("parameters/parameter");
            if (plist != null)
            {
                foreach (XmlNode n in plist)
                {
                    XmlElement el = n as XmlElement;
                    if (el == null) continue;
                    ParamDef p = new ParamDef();
                    p.Id = el.GetAttribute("id");
                    p.Type = (el.GetAttribute("type") ?? "string").ToLowerInvariant();
                    p.Label = el.GetAttribute("label");
                    p.Group = el.GetAttribute("group");
                    if (string.IsNullOrEmpty(p.Group)) p.Group = "基本";
                    p.Unit = el.GetAttribute("unit");
                    p.Default = el.GetAttribute("default");
                    p.Options = el.GetAttribute("options");
                    p.Action = el.GetAttribute("action");
                    double v;
                    if (double.TryParse(el.GetAttribute("min"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) p.Min = v;
                    if (double.TryParse(el.GetAttribute("max"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) p.Max = v;
                    if (double.TryParse(el.GetAttribute("step"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) p.Step = v;
                    if (p.Step <= 0) p.Step = 1;
                    if (p.Max <= p.Min) { p.Min = 0; p.Max = 100; if (p.Step <= 0) p.Step = 1; }
                    if (string.IsNullOrEmpty(p.Label)) p.Label = p.Id;
                    if (!string.IsNullOrEmpty(p.Id)) t.Params.Add(p);
                }
            }
            return t;
        }

        private static string ChildText(XmlElement root, string name)
        {
            XmlNode n = root.SelectSingleNode(name);
            return n == null ? "" : (n.InnerText ?? "").Trim();
        }

        private Dictionary<string, string> ValuesFor(ThemeDef t)
        {
            Dictionary<string, string> map;
            if (!themeValues.TryGetValue(t.Id, out map))
            {
                map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> saved = SuiteSettings.GetThemeValues(t.Id);
                foreach (ParamDef p in t.Params)
                {
                    string savedVal;
                    string v = p.Default ?? "";
                    if (saved != null && SuiteSettings.TryGet(saved, p.Id, out savedVal) && savedVal != null) v = savedVal;
                    map[p.Id] = Normalise(p, v);
                }
                themeValues[t.Id] = map;
            }
            return map;
        }

        private string Normalise(ParamDef p, string raw)
        {
            if (raw == null) raw = "";
            if (p.Type == "enum")
            {
                string[] pairs = (p.Options ?? "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string pair in pairs)
                {
                    int eq = pair.IndexOf('=');
                    string val = eq >= 0 ? pair.Substring(0, eq) : pair;
                    if (string.Equals(val, raw, StringComparison.OrdinalIgnoreCase)) return val;
                }
                return p.Default ?? "";
            }
            if (p.Type == "bool")
            {
                string low = raw.Trim().ToLowerInvariant();
                if (low == "true" || low == "1") return "true";
                if (low == "false" || low == "0") return "false";
                return (p.Default == "true") ? "true" : "false";
            }
            double v;
            if (!double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                double.TryParse(p.Default, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
            }
            v = SuiteSettings.Clamp(v, p.Min, p.Max);
            if (p.Type == "integer") return ((int)Math.Round(v)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        // ---------------- selection & parameters ----------------

        private void List_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (list.SelectedIndex < 0 || list.SelectedIndex >= themes.Count) return;
            SelectTheme(themes[list.SelectedIndex]);
        }

        private void SelectTheme(ThemeDef t)
        {
            current = t;
            themeTitle.Text = t.Name;
            themeDesc.Text = t.Description;
            showingAdvanced = false;
            SetGroup(false);
            BuildRows();
            PreviewImage(t);
            previewHost.BackgroundImage = PreviewImage(t);
            previewHost.Invalidate();
            RestartPreview();
            statusLabel.Text = "已選：" + t.Name + (t.HasManifest ? "" : "（舊式 saver，無參數）");
        }

        private void ClearRows()
        {
            foreach (ParamRow r in rows)
            {
                r.Dispose();
            }
            rows.Clear();
            paramsScroll.Controls.Clear();
        }

        private void BuildRows()
        {
            ClearRows();
            if (current == null) return;
            Dictionary<string, string> values = ValuesFor(current);
            foreach (ParamDef p in current.Params)
            {
                ParamRow row = new ParamRow();
                row.Def = p;
                row.BackColor = P.Panel;
                row.Width = Math.Max(S(120), paramsScroll.ClientSize.Width - S(22));
                row.Height = p.Type == "enum" || p.Type == "bool" ? S(56) : S(66);
                row.NameLabel = new Label();
                row.NameLabel.Text = p.Label;
                row.NameLabel.ForeColor = P.Ivory;
                row.NameLabel.BackColor = P.Panel;
                row.NameLabel.Font = P.FontOf(9f, FontStyle.Regular);
                row.NameLabel.SetBounds(S(6), S(4), S(180), S(20));
                row.Controls.Add(row.NameLabel);

                row.ValueLabel = new Label();
                row.ValueLabel.ForeColor = P.Gold;
                row.ValueLabel.BackColor = P.Panel;
                row.ValueLabel.Font = P.FontOf(8.5f, FontStyle.Regular);
                row.ValueLabel.TextAlign = ContentAlignment.MiddleRight;
                row.ValueLabel.SetBounds(S(150), S(4), row.Width - S(160), S(20));
                row.Controls.Add(row.ValueLabel);

                string value = values[p.Id];
                if (p.Type == "enum")
                {
                    ComboBox cb = new ComboBox();
                    cb.DropDownStyle = ComboBoxStyle.DropDownList;
                    cb.BackColor = P.PanelHi;
                    cb.ForeColor = P.Ivory;
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.Font = P.FontOf(9f, FontStyle.Regular);
                    cb.SetBounds(S(6), S(28), row.Width - S(18), S(24));
                    string[] pairs = (p.Options ?? "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    int sel = 0;
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        string pair = pairs[i];
                        int eq = pair.IndexOf('=');
                        string val = eq >= 0 ? pair.Substring(0, eq) : pair;
                        string lab = eq >= 0 ? pair.Substring(eq + 1) : pair;
                        cb.Items.Add(new OptionItem(val, lab));
                        if (string.Equals(val, value, StringComparison.OrdinalIgnoreCase)) sel = i;
                    }
                    if (cb.Items.Count > 0) cb.SelectedIndex = sel;
                    ParamRow rowRef = row;
                    ComboBox cbRef = cb;
                    cb.SelectedIndexChanged += delegate
                    {
                        if (rowRef.Updating) return;
                        OptionItem oi = cbRef.SelectedItem as OptionItem;
                        if (oi != null) OnParamChanged(p, oi.Value);
                    };
                    row.Combo = cb;
                    row.Controls.Add(cb);
                    row.ValueLabel.Text = "";
                }
                else if (p.Type == "bool")
                {
                    CheckBox ck = new CheckBox();
                    ck.Text = "啟用";
                    ck.ForeColor = P.Ivory;
                    ck.BackColor = P.Panel;
                    ck.Font = P.FontOf(9f, FontStyle.Regular);
                    ck.SetBounds(S(6), S(28), S(160), S(22));
                    ck.Checked = value == "true";
                    ParamRow rowRef = row;
                    CheckBox ckRef = ck;
                    ck.CheckedChanged += delegate
                    {
                        if (rowRef.Updating) return;
                        OnParamChanged(p, ckRef.Checked ? "true" : "false");
                    };
                    row.Check = ck;
                    row.Controls.Add(ck);
                    row.ValueLabel.Text = "";
                }
                else
                {
                    int steps = (int)Math.Round((p.Max - p.Min) / p.Step);
                    if (steps < 1) steps = 1;
                    GoldSlider sl = new GoldSlider();
                    sl.MaxIndex = steps;
                    sl.SetBounds(S(4), S(26), row.Width - S(12), S(28));
                    double cv;
                    if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cv)) cv = p.Min;
                    int idx = (int)Math.Round((cv - p.Min) / p.Step);
                    if (idx < 0) idx = 0;
                    if (idx > steps) idx = steps;
                    sl.Index = idx;
                    row.MinIdx = 0;
                    row.MaxIdx = steps;
                    ParamRow rowRef = row;
                    GoldSlider slRef = sl;
                    sl.ValueChanged += delegate
                    {
                        if (rowRef.Updating) return;
                        OnParamChanged(p, ValueFromIndex(p, slRef.Index));
                    };
                    row.Slider = sl;
                    row.Controls.Add(sl);
                    row.ValueLabel.Text = FormatValue(p, value);
                    if (p.Action == "reseed")
                    {
                        Button rs = new Button();
                        rs.Text = "換一個構圖";
                        rs.FlatStyle = FlatStyle.Flat;
                        rs.FlatAppearance.BorderColor = P.Line;
                        rs.FlatAppearance.BorderSize = 1;
                        rs.BackColor = P.PanelHi;
                        rs.ForeColor = P.Ivory;
                        rs.Font = P.FontOf(8f, FontStyle.Regular);
                        rs.Cursor = Cursors.Hand;
                        rs.SetBounds(row.Width - S(96), S(1), S(90), S(24));
                        rs.Click += delegate
                        {
                            int span = steps;
                            if (span < 1) span = 1;
                            int ni = new Random(Guid.NewGuid().GetHashCode()).Next(0, span + 1);
                            slRef.SetIndex(ni);
                        };
                        row.Reseed = rs;
                        row.Controls.Add(rs);
                    }
                }
                row.Visible = (p.Group == (showingAdvanced ? "進階" : "基本"));
                rows.Add(row);
                paramsScroll.Controls.Add(row);
            }
            // keep hidden rows out of the way
            foreach (ParamRow r in rows) { /* visible handled in LayoutRows */ }
            paramsScroll.AutoScrollPosition = new Point(0, 0);
            LayoutRows();
        }

        private void LayoutRows()
        {
            int y = S(4);
            int w = Math.Max(S(120), paramsScroll.ClientSize.Width - S(22));
            foreach (ParamRow r in rows)
            {
                r.Width = w;
                if (!r.Visible) continue;
                r.SetBounds(S(2), y, w, r.Height);
                y += r.Height + S(2);
            }
        }

        private string ValueFromIndex(ParamDef p, int idx)
        {
            double v = p.Min + p.Step * idx;
            if (v > p.Max) v = p.Max;
            if (p.Type == "integer") return ((int)Math.Round(v)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        private string FormatValue(ParamDef p, string value)
        {
            if (p.Type == "integer") return value + (p.Unit ?? "");
            double v;
            if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            {
                return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + (p.Unit ?? "");
            }
            return value + (p.Unit ?? "");
        }

        private void OnParamChanged(ParamDef p, string value)
        {
            if (current == null) return;
            Dictionary<string, string> values = ValuesFor(current);
            values[p.Id] = Normalise(p, value);
            foreach (ParamRow r in rows)
            {
                if (r.Def == p)
                {
                    if (r.Slider != null) r.ValueLabel.Text = FormatValue(p, values[p.Id]);
                }
            }
            saveTimer.Stop();
            saveTimer.Start();
            previewTimer.Stop();
            previewTimer.Start();
            statusLabel.Text = "已更新：" + p.Label + "（預覽同步中…）";
        }

        private void SaveCurrent()
        {
            if (current == null) return;
            Dictionary<string, string> values = ValuesFor(current);
            SuiteSettings.SetThemeValues(current.Id, values);
        }

        private void ResetTheme()
        {
            if (current == null) return;
            SuiteSettings.ResetTheme(current.Id);
            themeValues.Remove(current.Id);
            BuildRows();
            RestartPreview();
            SetGroup(showingAdvanced);
            statusLabel.Text = "已還原「" + current.Name + "」預設";
        }

        // ---------------- preview process ----------------

        private void PreviewHost_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(P.Line, 1f)) g.DrawRectangle(p, 0, 0, previewHost.Width - 1, previewHost.Height - 1);
        }

        private void StopPreview()
        {
            Process p = previewProc;
            previewProc = null;
            if (p != null)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(500)) p.Kill();
                    }
                }
                catch { }
                try { p.Dispose(); } catch { }
            }
            previewThemeId = null;
        }

        private void RestartPreview()
        {
            if (current == null || !IsHandleCreated) return;
            StopPreview();
            previewThemeId = current.Id;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = current.FilePath;
                psi.Arguments = "/p " + previewHost.Handle.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture);
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                // .scr's shell verb is "%1" /S; shell-executing would force a
                // fullscreen run instead of /p. Start the exe directly.
                psi.UseShellExecute = false;
                previewProc = Process.Start(psi);
            }
            catch (Exception ex)
            {
                statusLabel.Text = "預覽啟動失敗：" + ex.Message;
                previewProc = null;
            }
        }

        private void StartFullscreen()
        {
            if (current == null) return;
            if (runningFullscreen != null)
            {
                try { if (!runningFullscreen.HasExited) return; } catch { }
                runningFullscreen = null;
            }
            SaveCurrent();
            StopPreview();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = current.FilePath;
                psi.Arguments = "/s";
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                // .scr's shell verb is "%1" /S; shell-executing would force a
                // fullscreen run instead of /p. Start the exe directly.
                psi.UseShellExecute = false;
                runningFullscreen = Process.Start(psi);
                if (runningFullscreen != null)
                {
                    runningFullscreen.EnableRaisingEvents = true;
                    runningFullscreen.Exited += delegate { try { BeginInvoke((MethodInvoker)delegate { runningFullscreen = null; RestartPreview(); }); } catch { } };
                }
                statusLabel.Text = "全螢幕：「" + current.Name + "」　動一動滑鼠就可以退出";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "開唔到：" + ex.Message;
                RestartPreview();
            }
        }

        // ---------------- windows saver settings ----------------

        private void LoadWaitMinutes()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false))
                {
                    if (k != null)
                    {
                        string timeout = k.GetValue("ScreenSaveTimeOut") as string;
                        int secs;
                        if (!string.IsNullOrEmpty(timeout) && int.TryParse(timeout, out secs) && secs >= 60)
                        {
                            decimal m = Math.Min(waitMinutes.Maximum, Math.Max(waitMinutes.Minimum, secs / 60m));
                            waitMinutes.Value = m;
                        }
                    }
                }
            }
            catch { }
        }

        private void ApplySettings()
        {
            if (current == null) return;
            try
            {
                int seconds = (int)waitMinutes.Value * 60;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    if (k == null)
                    {
                        statusLabel.Text = "寫唔到 Windows 設定（權限不足）";
                        return;
                    }
                    k.SetValue("SCRNSAVE.EXE", current.FilePath);
                    k.SetValue("ScreenSaveActive", "1");
                    k.SetValue("ScreenSaveTimeOut", seconds.ToString());
                    k.SetValue("ScreenSaverIsSecure", "0");
                }
                SystemParametersInfo(SPI_SETSCREENSAVEACTIVE, 1, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
                SystemParametersInfo(SPI_SETSCREENSAVETIMEOUT, (uint)seconds, IntPtr.Zero, SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
                SaveCurrent();
                statusLabel.Text = "已套用為預設：" + current.Name + "　等候 " + waitMinutes.Value + " 分鐘";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "設定失敗：" + ex.Message;
            }
        }

        private class OptionItem
        {
            public string Value, Label;
            public OptionItem(string v, string l) { Value = v; Label = l; }
            public override string ToString() { return Label; }
        }
    }

    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
