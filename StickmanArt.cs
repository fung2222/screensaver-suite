using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace StickmanSaver
{
    // =====================================================================
    //  Stickman 2.0 — Japanese 2D cartoon ink rendering
    //  Hand-inked layered cel character: big paper-ivory head, expressive
    //  independent eyes / brows / mouth, tiny bean body, ink brush limbs,
    //  accent scarf & blush, little ahoge (hair antenna), manga effects.
    // =====================================================================

    static class SK
    {
        public const float HIP_Y = -0.235f;
        public const float SH_LEN = 0.225f;
        public const float SH_X = 0.102f;
        public const float HIP_X = 0.062f;
        public const float HEAD_RX = 0.205f;
        public const float HEAD_RY = 0.185f;
        public const float HEAD_UP = 0.205f;
    }

    // ---------------------------------------------------------------------
    //  Palette: monochrome ink + paper, with one restrained accent colour
    //  whose saturation is controlled by the "saturation" parameter.
    // ---------------------------------------------------------------------
    static class Pal
    {
        public static Color Ink = Color.FromArgb(27, 28, 32);
        public static Color InkSoft = Color.FromArgb(70, 70, 76);
        public static Color Paper = Color.FromArgb(252, 247, 236);
        public static Color PaperHi = Color.FromArgb(255, 253, 247);
        public static Color PaperShade = Color.FromArgb(235, 226, 209);
        public static Color Accent = Color.FromArgb(224, 86, 60);
        public static Color AccentSoft = Color.FromArgb(246, 158, 138);
        public static Color Blush = Color.FromArgb(244, 163, 148);
        public static Color Sweat = Color.FromArgb(176, 222, 236);
        public static Color Gold = Color.FromArgb(242, 192, 84);
        public static Color Shadow = Color.FromArgb(26, 16, 18, 24);
        public static float SatT = 0.7f;
        public static Color AccentHalo = Color.FromArgb(30, 224, 86, 60);

        public static void Apply(int saturation)
        {
            float t = Math.Max(0f, Math.Min(1f, saturation / 100f));
            SatT = t;
            Accent = Mix(Color.FromArgb(92, 92, 96), Color.FromArgb(224, 86, 60), t);
            AccentSoft = Mix(Color.FromArgb(170, 170, 172), Color.FromArgb(246, 158, 138), t);
            Blush = Mix(Color.FromArgb(206, 200, 196), Color.FromArgb(244, 163, 148), t);
            Gold = Mix(Color.FromArgb(196, 192, 182), Color.FromArgb(242, 192, 84), t);
            Sweat = Mix(Color.FromArgb(196, 209, 214), Color.FromArgb(176, 222, 236), t);
            AccentHalo = Color.FromArgb(30, Accent.R, Accent.G, Accent.B);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color A(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }
    }

    // ---------------------------------------------------------------------
    //  Ink primitives: wobbly blobs, tapered brush strokes, star sparkles
    // ---------------------------------------------------------------------
    static class Ink
    {
        public static float Sin(float v) { return (float)Math.Sin(v); }
        public static float Cos(float v) { return (float)Math.Cos(v); }
        public static float Clamp(float v, float a, float b) { return v < a ? a : (v > b ? b : v); }

        public static GraphicsPath Blob(float cx, float cy, float rx, float ry, float seed, float wobble)
        {
            int n = 14;
            PointF[] pts = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                float ang = (float)(Math.PI * 2.0 * i / n);
                float w = 1f + wobble * (0.55f * Sin(ang * 3f + seed * 9.7f) + 0.45f * Sin(ang * 5f + seed * 3.3f + 1.1f));
                pts[i] = new PointF(cx + Cos(ang) * rx * w, cy + Sin(ang) * ry * w);
            }
            GraphicsPath path = new GraphicsPath();
            path.AddClosedCurve(pts, 0.5f);
            return path;
        }

        public static void FillBlob(Graphics g, float cx, float cy, float rx, float ry, float seed,
            float wobble, Color fill, Color outline, float outlineW, float haloW)
        {
            using (GraphicsPath path = Blob(cx, cy, rx, ry, seed, wobble))
            {
                if (fill.A > 0)
                {
                    using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                }
                if (outlineW > 0.01f)
                {
                    if (haloW > outlineW + 0.01f)
                    {
                        using (Pen hp = new Pen(Pal.Paper, haloW)) { hp.LineJoin = LineJoin.Round; g.DrawPath(hp, path); }
                    }
                    using (Pen p = new Pen(outline, outlineW)) { p.LineJoin = LineJoin.Round; g.DrawPath(p, path); }
                }
            }
        }

        // Tapered brush stroke along a quadratic curve. Optional paper halo
        // underneath keeps ink readable on dark wallpapers.
        public static void BrushCurve(Graphics g, PointF p0, PointF pc, PointF p2, float width, Color col,
            float seed, Color haloCol, float haloWidth)
        {
            int n = 14;
            PointF[] left = new PointF[n];
            PointF[] right = new PointF[n];
            PointF[] bpts = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float mt = 1f - t;
                float x = mt * mt * p0.X + 2f * mt * t * pc.X + t * t * p2.X;
                float y = mt * mt * p0.Y + 2f * mt * t * pc.Y + t * t * p2.Y;
                float dx = 2f * mt * (pc.X - p0.X) + 2f * t * (p2.X - pc.X);
                float dy = 2f * mt * (pc.Y - p0.Y) + 2f * t * (p2.Y - pc.Y);
                float len = (float)Math.Sqrt(dx * dx + dy * dy) + 1e-5f;
                float nx = -dy / len, ny = dx / len;
                float press = 0.80f + 0.34f * Sin((float)Math.PI * t) + 0.10f * Sin(seed * 5.3f + t * 11f);
                float hw = width * 0.5f * press;
                bpts[i] = new PointF(x, y);
                left[i] = new PointF(x + nx * hw, y + ny * hw);
                right[i] = new PointF(x - nx * hw, y - ny * hw);
            }
            if (haloWidth > width + 0.01f && haloCol.A > 0)
                FillTaper(g, left, right, bpts, haloCol, haloWidth / width);
            FillTaper(g, left, right, bpts, col, 1f);
        }

        private static void FillTaper(Graphics g, PointF[] left, PointF[] right, PointF[] bpts, Color col, float grow)
        {
            int n = left.Length;
            PointF[] poly = new PointF[n * 2];
            for (int i = 0; i < n; i++)
            {
                float ex = left[i].X - bpts[i].X, ey = left[i].Y - bpts[i].Y;
                poly[i] = new PointF(bpts[i].X + ex * grow, bpts[i].Y + ey * grow);
                float fx = right[i].X - bpts[i].X, fy = right[i].Y - bpts[i].Y;
                poly[n * 2 - 1 - i] = new PointF(bpts[i].X + fx * grow, bpts[i].Y + fy * grow);
            }
            using (SolidBrush b = new SolidBrush(col)) g.FillPolygon(b, poly);
            // rounded caps
            float r0 = (float)Math.Sqrt((left[0].X - bpts[0].X) * (left[0].X - bpts[0].X) + (left[0].Y - bpts[0].Y) * (left[0].Y - bpts[0].Y)) * grow;
            float r1 = (float)Math.Sqrt((left[n - 1].X - bpts[n - 1].X) * (left[n - 1].X - bpts[n - 1].X) + (left[n - 1].Y - bpts[n - 1].Y) * (left[n - 1].Y - bpts[n - 1].Y)) * grow;
            using (SolidBrush b = new SolidBrush(col))
            {
                g.FillEllipse(b, bpts[0].X - r0, bpts[0].Y - r0, r0 * 2f, r0 * 2f);
                g.FillEllipse(b, bpts[n - 1].X - r1, bpts[n - 1].Y - r1, r1 * 2f, r1 * 2f);
            }
        }

        public static void Stroke(Graphics g, PointF p0, PointF p1, float width, Color col, float seed,
            Color haloCol, float haloWidth)
        {
            PointF mid = new PointF((p0.X + p1.X) * 0.5f, (p0.Y + p1.Y) * 0.5f);
            BrushCurve(g, p0, mid, p1, width, col, seed, haloCol, haloWidth);
        }

        // 4-point sparkle
        public static void Star4(Graphics g, float cx, float cy, float r, Color col, Color outline, float outlineW, float rot)
        {
            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                float ang = rot + (float)(Math.PI * 2.0 * i / 8.0);
                float rr = (i % 2 == 0) ? r : r * 0.34f;
                pts[i] = new PointF(cx + Cos(ang) * rr, cy + Sin(ang) * rr);
            }
            using (SolidBrush b = new SolidBrush(col)) g.FillPolygon(b, pts);
            if (outlineW > 0.01f)
            {
                using (Pen p = new Pen(outline, outlineW)) { p.LineJoin = LineJoin.Round; g.DrawPolygon(p, pts); }
            }
        }

        // 5-point star (dizzy orbit)
        public static void Star5(Graphics g, float cx, float cy, float r, Color col, Color outline, float outlineW, float rot)
        {
            PointF[] pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = rot + (float)(Math.PI * 2.0 * i / 10.0) - (float)(Math.PI / 2.0);
                float rr = (i % 2 == 0) ? r : r * 0.44f;
                pts[i] = new PointF(cx + Cos(ang) * rr, cy + Sin(ang) * rr);
            }
            using (SolidBrush b = new SolidBrush(col)) g.FillPolygon(b, pts);
            if (outlineW > 0.01f)
            {
                using (Pen p = new Pen(outline, outlineW)) { p.LineJoin = LineJoin.Round; g.DrawPolygon(p, pts); }
            }
        }

        public static PointF P(float x, float y) { return new PointF(x, y); }
        public static PointF LerpP(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
    }

    // ---------------------------------------------------------------------
    //  Expression specification (eyes / brows / mouth / blush / sweat)
    // ---------------------------------------------------------------------
    struct ExprSpec
    {
        public float EyeOpen;
        public float EyeWide;
        public float PupilScale;
        public float BrowL, BrowR;
        public float BrowTilt;
        public MouthKind Mouth;
        public float MouthOpen;
        public float MouthWide;
        public float Blush;
        public float Sweat;
        public float Sparkle;
        public bool HappyClosed;
        public float GazeBiasX, GazeBiasY;
    }

    static class Faces
    {
        public static ExprSpec Spec(Expr e)
        {
            ExprSpec s = new ExprSpec();
            s.EyeOpen = 1f; s.EyeWide = 1f; s.PupilScale = 1f;
            s.BrowL = 0.15f; s.BrowR = 0.15f; s.BrowTilt = 0.05f;
            s.Mouth = MouthKind.Smile; s.MouthOpen = 0f; s.MouthWide = 0.6f;
            s.Blush = 0.16f; s.Sweat = 0f; s.Sparkle = 0f; s.HappyClosed = false;
            s.GazeBiasX = 0f; s.GazeBiasY = 0f;
            switch (e)
            {
                case Expr.Relaxed:
                    break;
                case Expr.Peek:
                    s.EyeOpen = 0.60f; s.EyeWide = 1.02f; s.PupilScale = 1.05f;
                    s.BrowL = 0.10f; s.BrowR = -0.05f; s.BrowTilt = -0.35f;
                    s.Mouth = MouthKind.Flat; s.MouthWide = 0.40f; s.Blush = 0.06f;
                    s.GazeBiasX = 0.35f; s.GazeBiasY = 0.04f;
                    break;
                case Expr.Smug:
                    s.EyeOpen = 0.50f; s.EyeWide = 1.0f; s.PupilScale = 1.05f;
                    s.BrowL = 0.60f; s.BrowR = -0.12f; s.BrowTilt = -0.50f;
                    s.Mouth = MouthKind.Smirk; s.MouthOpen = 0.25f; s.MouthWide = 0.75f;
                    s.Blush = 0.12f; s.GazeBiasX = 0.22f;
                    break;
                case Expr.Innocent:
                    s.EyeOpen = 1.10f; s.EyeWide = 1.05f; s.PupilScale = 0.92f;
                    s.BrowL = 0.85f; s.BrowR = 0.85f; s.BrowTilt = 0.30f;
                    s.Mouth = MouthKind.O; s.MouthOpen = 0.30f; s.MouthWide = 0.22f;
                    s.Blush = 0.42f; s.Sweat = 0.10f; s.Sparkle = 0.15f;
                    s.GazeBiasX = 0.34f; s.GazeBiasY = -0.55f;
                    break;
                case Expr.Guilty:
                    s.EyeOpen = 0.80f; s.EyeWide = 1.04f; s.PupilScale = 0.88f;
                    s.BrowL = 0.55f; s.BrowR = 0.35f; s.BrowTilt = -0.55f;
                    s.Mouth = MouthKind.Wavy; s.MouthWide = 0.55f;
                    s.Blush = 0.32f; s.Sweat = 0.62f;
                    s.GazeBiasX = -0.25f; s.GazeBiasY = 0.05f;
                    break;
                case Expr.Surprised:
                    s.EyeOpen = 1.20f; s.EyeWide = 1.16f; s.PupilScale = 0.68f;
                    s.BrowL = 1.05f; s.BrowR = 1.05f; s.BrowTilt = 0.05f;
                    s.Mouth = MouthKind.O; s.MouthOpen = 0.80f; s.MouthWide = 0.42f;
                    s.Blush = 0.10f; s.Sweat = 0.12f; s.Sparkle = 0.20f;
                    break;
                case Expr.Proud:
                    s.EyeOpen = 0.50f; s.EyeWide = 1.0f; s.PupilScale = 1.05f;
                    s.BrowL = 0.70f; s.BrowR = 0.70f; s.BrowTilt = -0.10f;
                    s.Mouth = MouthKind.Grin; s.MouthOpen = 0.55f; s.MouthWide = 0.82f;
                    s.Blush = 0.34f; s.Sparkle = 0.85f; s.GazeBiasY = -0.20f;
                    break;
                case Expr.Panic:
                    s.EyeOpen = 1.24f; s.EyeWide = 1.18f; s.PupilScale = 0.56f;
                    s.BrowL = 1.05f; s.BrowR = 1.05f; s.BrowTilt = 0.60f;
                    s.Mouth = MouthKind.O; s.MouthOpen = 1.0f; s.MouthWide = 0.55f;
                    s.Blush = 0f; s.Sweat = 1.0f;
                    break;
                case Expr.Disdain:
                    s.EyeOpen = 0.42f; s.EyeWide = 1.0f; s.PupilScale = 0.95f;
                    s.BrowL = 0.15f; s.BrowR = 0.30f; s.BrowTilt = -0.72f;
                    s.Mouth = MouthKind.Pout; s.MouthWide = 0.50f;
                    s.Blush = 0.06f; s.GazeBiasX = 0.45f; s.GazeBiasY = 0.12f;
                    break;
                case Expr.Sleepy:
                    s.EyeOpen = 0.30f; s.EyeWide = 0.98f; s.PupilScale = 0.95f;
                    s.BrowL = -0.20f; s.BrowR = -0.20f; s.BrowTilt = 0.35f;
                    s.Mouth = MouthKind.SmallOpen; s.MouthOpen = 0.22f; s.MouthWide = 0.30f;
                    s.Blush = 0.16f; s.GazeBiasY = 0.22f;
                    break;
                case Expr.Laugh:
                    s.HappyClosed = true; s.EyeOpen = 0f;
                    s.BrowL = 0.65f; s.BrowR = 0.65f; s.BrowTilt = 0.10f;
                    s.Mouth = MouthKind.Grin; s.MouthOpen = 0.92f; s.MouthWide = 0.95f;
                    s.Blush = 0.46f; s.Sparkle = 0.2f;
                    break;
                case Expr.Bored:
                    s.EyeOpen = 0.55f; s.EyeWide = 1.0f; s.PupilScale = 0.95f;
                    s.BrowL = 0.0f; s.BrowR = 0.15f; s.BrowTilt = -0.18f;
                    s.Mouth = MouthKind.Flat; s.MouthWide = 0.45f;
                    s.Blush = 0.08f; s.GazeBiasY = 0.28f;
                    break;
                case Expr.Dazed:
                    s.EyeOpen = 0.88f; s.EyeWide = 1.10f; s.PupilScale = 0.58f;
                    s.BrowL = 0.35f; s.BrowR = 0.20f; s.BrowTilt = 0.42f;
                    s.Mouth = MouthKind.Wavy; s.MouthWide = 0.50f;
                    s.Blush = 0.16f;
                    break;
                case Expr.Angry:
                    s.EyeOpen = 0.72f; s.EyeWide = 1.0f; s.PupilScale = 1.0f;
                    s.BrowL = 0.35f; s.BrowR = 0.35f; s.BrowTilt = -0.95f;
                    s.Mouth = MouthKind.Grit; s.MouthOpen = 0.45f; s.MouthWide = 0.58f;
                    s.Blush = 0.10f;
                    break;
                case Expr.Yawn:
                    s.HappyClosed = true; s.EyeOpen = 0f;
                    s.BrowL = 0.45f; s.BrowR = 0.35f; s.BrowTilt = 0.25f;
                    s.Mouth = MouthKind.Yawn; s.MouthOpen = 1.0f; s.MouthWide = 0.58f;
                    s.Blush = 0.22f;
                    break;
            }
            return s;
        }
    }

    // ---------------------------------------------------------------------
    //  Character renderer
    // ---------------------------------------------------------------------
    static class CharacterArt
    {
        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float Sin(float v) { return (float)Math.Sin(v); }
        private static float Cos(float v) { return (float)Math.Cos(v); }

        public static void DrawShadow(Graphics g, Actor a)
        {
            float h = a.Hc;
            float jump = Math.Max(0f, a.P.JumpY) / (0.20f * h);
            float sc = 1f - Math.Min(0.55f, jump * 0.6f);
            float sy = a.Y;
            if (a.Mode == Mode.DropIn && !a.EnterLanded) { sy = a.EnterHomeY; sc *= 0.55f; }
            float rx = 0.255f * h * sc;
            float ry = 0.055f * h * sc;
            using (SolidBrush b1 = new SolidBrush(Color.FromArgb(34, 16, 18, 24)))
                g.FillEllipse(b1, a.X - rx, sy - ry * 0.55f, rx * 2f, ry * 2f);
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(30, 16, 18, 24)))
                g.FillEllipse(b2, a.X - rx * 0.72f, sy - ry * 0.42f, rx * 1.44f, ry * 1.4f);
        }

        // World position of a local (x forward, y down, origin at feet) point.
        public static PointF LocalToWorld(Actor a, float lx, float ly)
        {
            float h = a.Hc;
            float pivotY = (SK.HIP_Y + a.P.Crouch * 0.115f) * h;
            float px = lx, py = ly;
            float rot = a.P.Rot * (float)(Math.PI / 180.0);
            float cr = (float)Math.Cos(rot), sr = (float)Math.Sin(rot);
            float dy = py - pivotY;
            float rx = px * cr - dy * sr;
            float ry = px * sr + dy * cr + pivotY;
            float sx = rx * a.Facing * a.P.SquashX;
            float sy = ry * a.P.SquashY;
            return new PointF(a.X + sx, a.Y - a.P.JumpY + sy);
        }

        public static void Draw(Graphics g, Actor a, float time)
        {
            Pose p = a.P;
            float h = a.Hc;
            float lw = Math.Max(1.35f, h * 0.027f * Cfg.LineScale);
            float halo = Math.Max(2.2f, h * 0.011f);
            float seed = a.Seed;

            DrawShadow(g, a);

            GraphicsState gs0 = g.Save();
            g.TranslateTransform(a.X, a.Y - p.JumpY);
            g.ScaleTransform(a.Facing * p.SquashX, p.SquashY);
            float pivotY = (SK.HIP_Y + p.Crouch * 0.115f) * h;
            if (Math.Abs(p.Rot) > 0.01f)
            {
                g.TranslateTransform(0f, pivotY);
                g.RotateTransform(p.Rot);
                g.TranslateTransform(0f, -pivotY);
            }

            // ---- geometry (all local: x forward, y down, origin at ground under feet) ----
            float leanRad = p.Lean * (float)(Math.PI / 180.0);
            float hipX = 0f;
            float hipY = (SK.HIP_Y + p.Crouch * 0.115f - p.Bob) * h;
            float latX = Cos(leanRad), latY = Sin(leanRad);
            float shX = hipX + Sin(leanRad) * SK.SH_LEN * h;
            float shY = hipY - Cos(leanRad) * SK.SH_LEN * h;
            float shLX = shX - latX * SK.SH_X * h, shLY = shY - latY * SK.SH_X * h;
            float shRX = shX + latX * SK.SH_X * h, shRY = shY + latY * SK.SH_X * h;
            float hipLX = hipX - latX * SK.HIP_X * h, hipLY = hipY - latY * SK.HIP_X * h;
            float hipRX = hipX + latX * SK.HIP_X * h, hipRY = hipY + latY * SK.HIP_X * h;

            float headCX = shX + Sin(leanRad) * 0.055f * h + p.HeadDX * h;
            float headCY = shY - Cos(leanRad) * SK.HEAD_UP * h + p.HeadDY * h;
            float headRot = p.HeadRot + p.HeadLook * 11f + p.Lean * 0.45f;

            float footLX = p.FootLX * h, footLY = -p.FootLY * h;
            float footRX = p.FootRX * h, footRY = -p.FootRY * h;

            float handLX = shLX + p.ArmLX * h, handLY = shLY + p.ArmLY * h;
            float handRX = shRX + p.ArmRX * h, handRY = shRY + p.ArmRY * h;

            // ---- motion lines (drawn behind the body) ----
            if (p.RunAmt > 0.45f)
            {
                float al = (p.RunAmt - 0.35f) * 1.2f;
                for (int i = 0; i < 4; i++)
                {
                    float ly = hipY - h * (0.10f + i * 0.115f);
                    float lx0 = -0.18f * h - i * 0.02f * h;
                    float lx1 = lx0 - h * (0.20f + 0.06f * ((i + (int)(seed * 7)) % 3));
                    Ink.Stroke(g, new PointF(lx0, ly), new PointF(lx1, ly - 0.015f * h), lw * 0.62f,
                        Color.FromArgb((int)(70 * al), 40, 42, 48), seed + i * 1.7f, Color.Transparent, 0f);
                }
            }

            bool armsBehind = p.ArmsBehind > 0.5f;
            if (armsBehind)
            {
                DrawArm(g, a, shLX, shLY, handLX, handLY, lw, halo, seed + 0.4f, true);
                DrawArm(g, a, shRX, shRY, handRX, handRY, lw, halo, seed + 0.9f, true);
            }
            else
            {
                // far arm
                DrawArm(g, a, shLX, shLY, handLX, handLY, lw, halo, seed + 0.4f, false);
            }

            // ---- legs ----
            DrawLeg(g, a, hipLX, hipLY, footLX, footLY, lw, halo, seed + 1.1f, false);
            DrawLeg(g, a, hipRX, hipRY, footRX, footRY, lw, halo, seed + 1.9f, true);

            // ---- torso (bean) ----
            float midX = (hipX + shX) * 0.5f, midY = (hipY + shY) * 0.5f;
            GraphicsState gs1 = g.Save();
            g.TranslateTransform(midX, midY);
            g.RotateTransform(p.Lean);
            Ink.FillBlob(g, 0f, 0f, 0.118f * h, 0.148f * h, seed + 2.2f, 0.045f, Pal.Paper, Pal.Ink, lw, halo);
            // little ink tummy mark (button) — keeps the bean from looking empty
            using (SolidBrush br = new SolidBrush(Pal.Ink))
                g.FillEllipse(br, -0.012f * h, 0.048f * h, 0.024f * h, 0.024f * h);
            g.Restore(gs1);

            // ---- scarf (accent, flutter = follow-through) ----
            DrawScarf(g, a, shX, shY, leanRad, lw, h, seed, time);

            if (!armsBehind)
            {
                // near arm + both mitten hands
                DrawArm(g, a, shRX, shRY, handRX, handRY, lw, halo, seed + 1.5f, false);
            }
            DrawHand(g, a, handLX, handLY, lw, halo, seed + 2.7f);
            DrawHand(g, a, handRX, handRY, lw, halo, seed + 3.1f);

            // ---- head + face ----
            DrawHead(g, a, headCX, headCY, headRot, lw, halo, seed, time);

            // ---- dizzy stars (after head; orbit in local space) ----
            if (p.Dizzy > 0.3f)
            {
                float dr = (0.155f + 0.06f * p.Dizzy) * h;
                float oy = headCY - 0.235f * h;
                for (int i = 0; i < 3; i++)
                {
                    float ang = time * 2.6f + i * 2.094f;
                    float sx = headCX + Cos(ang) * dr;
                    float sy = oy + Sin(ang) * dr * 0.34f;
                    Ink.Star5(g, sx, sy, 0.043f * h, Pal.Gold, Pal.Ink, lw * 0.55f, ang * 0.7f);
                }
            }

            g.Restore(gs0);

            // ---- world-space overlay: "!" / "?" bubble, sparkle stars ----
            if (a.SparkleT > 0.01f)
            {
                DrawSparkles(g, a, time);
            }
        }

        private static void DrawLeg(Graphics g, Actor a, float hipX, float hipY, float footX, float footY,
            float lw, float halo, float seed, bool front)
        {
            float h = a.Hc;
            // ankle is a little above the shoe
            float akX = footX, akY = footY - 0.028f * h;
            float dx = akX - hipX, dy = akY - hipY;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            float bow = (0.030f + 0.035f * a.P.Crouch) * h;
            // knee bows forward (+x) and a touch toward the inside
            PointF pc = new PointF((hipX + akX) * 0.5f + bow, (hipY + akY) * 0.5f + (dy > 0 ? 0.006f * h : 0f));
            if (len < 0.01f) { pc = new PointF(hipX, hipY); }
            Ink.BrushCurve(g, new PointF(hipX, hipY), pc, new PointF(akX, akY), lw * 0.96f, Pal.Ink,
                seed, Pal.Paper, lw + halo * 1.7f);

            // shoe: a little ink oval with a paper highlight; tiptoe lifts the heel
            float shoeLen = 0.105f * h;
            float shoeH = 0.052f * h;
            float cx = footX + 0.018f * h;
            float cy = footY - shoeH * 0.44f;
            GraphicsState gs2 = g.Save();
            g.TranslateTransform(cx, cy);
            float tip = a.P.Tiptoe;
            g.RotateTransform((front ? -1f : 1f) * (tip * 24f) + (a.P.RunAmt > 0.5f ? (front ? 10f : -8f) : 0f));
            Ink.FillBlob(g, 0.018f * h, 0f, shoeLen * 0.55f, shoeH * 0.55f, seed + 0.3f, 0.06f, Pal.Ink, Pal.Ink, lw * 0.7f, halo);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                g.FillEllipse(b, 0.024f * h, -shoeH * 0.27f, 0.036f * h, 0.018f * h);
            g.Restore(gs2);
        }

        private static void DrawArm(Graphics g, Actor a, float shX, float shY, float handX, float handY,
            float lw, float halo, float seed, bool behind)
        {
            float h = a.Hc;
            float dx = handX - shX, dy = handY - shY;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            float l1 = 0.155f * h, l2 = 0.150f * h;
            float maxD = l1 + l2 - 0.005f * h;
            float dd = d > maxD ? maxD : d;
            float ux = dx / (d + 1e-5f), uy = dy / (d + 1e-5f);
            float hx = handX, hy = handY;
            if (d > maxD) { hx = shX + ux * maxD; hy = shY + uy * maxD; d = maxD; }
            // two-bone IK, pick the elbow that hangs lower (natural cartoon elbow)
            float aa = (l1 * l1 - l2 * l2 + d * d) / (2f * d + 1e-5f);
            float hh = (float)Math.Sqrt(Math.Max(0f, l1 * l1 - aa * aa));
            float bx = shX + ux * aa, by = shY + uy * aa;
            float ex1 = bx - uy * hh, ey1 = by + ux * hh;
            float ex2 = bx + uy * hh, ey2 = by - ux * hh;
            float ex = (ey1 >= ey2) ? ex1 : ex2;
            float ey = (ey1 >= ey2) ? ey1 : ey2;
            // draw a smooth curve through shoulder -> elbow -> hand
            PointF s = new PointF(shX, shY), e = new PointF(ex, ey), hd = new PointF(hx, hy);
            PointF ctrl = new PointF(2f * e.X - 0.5f * (s.X + hd.X), 2f * e.Y - 0.5f * (s.Y + hd.Y));
            Color ink = behind ? Color.FromArgb(235, Pal.Ink) : Pal.Ink;
            Ink.BrushCurve(g, s, ctrl, hd, lw * 0.92f, ink, seed, Pal.Paper, lw + halo * 1.7f);
        }

        private static void DrawHand(Graphics g, Actor a, float x, float y, float lw, float halo, float seed)
        {
            if (a.P.ArmsBehind > 0.5f) return;
            float h = a.Hc;
            Ink.FillBlob(g, x, y, 0.052f * h, 0.047f * h, seed, 0.07f, Pal.Paper, Pal.Ink, lw * 0.95f, halo);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(80, Pal.Ink)))
                g.FillEllipse(b, x - 0.026f * h, y + 0.006f * h, 0.012f * h, 0.008f * h);
        }

        private static void DrawScarf(Graphics g, Actor a, float shX, float shY, float leanRad, float lw, float h, float seed, float time)
        {
            Pose p = a.P;
            float sway = p.HairSway * 0.028f * h + Sin(time * 2.3f + seed * 3f) * 0.012f * h;
            // two little ribbon tails fluttering behind the neck
            PointF t0 = new PointF(shX - 0.045f * h, shY + 0.012f * h);
            PointF t1 = new PointF(shX - 0.185f * h - sway, shY + 0.075f * h + sway * 0.6f);
            PointF t2 = new PointF(shX - 0.150f * h - sway * 0.4f, shY + 0.185f * h + sway);
            Ink.BrushCurve(g, t0, t1, t2, 0.052f * h, Pal.Accent, seed + 4.2f, Pal.Ink, 0.070f * h);
            PointF u1 = new PointF(shX - 0.17f * h - sway * 0.6f, shY + 0.10f * h + sway * 0.3f);
            PointF u2 = new PointF(shX - 0.105f * h - sway * 0.2f, shY + 0.255f * h + sway * 0.8f);
            Ink.BrushCurve(g, new PointF(shX - 0.055f * h, shY + 0.02f * h), u1, u2, 0.048f * h, Pal.Accent, seed + 4.7f, Pal.Ink, 0.064f * h);

            // band around the neck, tilted with the torso lean
            GraphicsState gs3 = g.Save();
            g.TranslateTransform(shX + Sin(leanRad) * 0.012f * h, shY - 0.004f * h);
            g.RotateTransform(p.Lean);
            Ink.FillBlob(g, 0f, 0f, 0.104f * h, 0.032f * h, seed + 5.1f, 0.05f, Pal.Accent, Pal.Ink, lw * 0.8f, haloW(h));
            g.Restore(gs3);
        }

        private static float haloW(float h) { return Math.Max(2.2f, h * 0.011f); }

        private static void DrawHead(Graphics g, Actor a, float cx, float cy, float rot, float lw, float halo, float seed, float time)
        {
            Pose p = a.P;
            float h = a.Hc;
            ExprSpec spec = Faces.Spec(p.Expr);

            // ahoge (hair antenna) behind the head outline, secondary motion
            float hairSway = p.HairSway * 0.020f * h;
            float hairBob = Sin(time * 2.0f + seed * 2f) * 0.006f * h;
            PointF h0 = new PointF(cx + 0.012f * h, cy - SK.HEAD_RY * h * 0.94f);
            PointF hc = new PointF(cx + 0.075f * h + hairSway, cy - 0.285f * h + hairBob);
            PointF h1 = new PointF(cx + 0.150f * h + hairSway * 1.9f, cy - 0.235f * h + hairBob * 0.6f);
            Ink.BrushCurve(g, h0, hc, h1, lw * 1.05f, Pal.Ink, seed + 6.2f, Pal.Paper, lw + halo * 1.7f);
            PointF s0 = new PointF(cx - 0.060f * h, cy - 0.172f * h);
            PointF sc = new PointF(cx - 0.100f * h + hairSway * 0.6f, cy - 0.228f * h);
            PointF s1 = new PointF(cx - 0.135f * h + hairSway, cy - 0.205f * h);
            Ink.BrushCurve(g, s0, sc, s1, lw * 0.9f, Pal.Ink, seed + 6.7f, Pal.Paper, lw + halo * 1.7f);

            // head blob (slightly squashed, hand-drawn wobble)
            Ink.FillBlob(g, cx, cy, SK.HEAD_RX * h, SK.HEAD_RY * h, seed + 7.1f, 0.028f, Pal.Paper, Pal.Ink, lw * 1.16f, halo);

            // little ear curves
            Ink.BrushCurve(g, new PointF(cx - SK.HEAD_RX * h * 0.99f, cy + 0.012f * h),
                new PointF(cx - SK.HEAD_RX * h * 1.12f, cy + 0.035f * h),
                new PointF(cx - SK.HEAD_RX * h * 0.99f, cy + 0.062f * h), lw * 0.8f, Pal.Ink, seed + 7.4f, Pal.Paper, lw + halo);

            GraphicsState gs4 = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(rot);
            DrawFace(g, a, spec, lw, seed, time);
            g.Restore(gs4);
        }

        private static void DrawFace(Graphics g, Actor a, ExprSpec s, float lw, float seed, float time)
        {
            Pose p = a.P;
            float h = a.Hc;
            float gx = Ink.Clamp(p.GazeX + s.GazeBiasX, -1.25f, 1.25f);
            float gy = Ink.Clamp(p.GazeY + s.GazeBiasY, -1.25f, 1.25f);

            // cheeks / blush
            float blushA = s.Blush + (p.Expr == Expr.Laugh ? 0.08f : 0f);
            if (blushA > 0.02f)
            {
                int al = (int)Math.Min(150f, 130f * blushA);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(al, Pal.Blush)))
                {
                    g.FillEllipse(b, -0.163f * h, 0.045f * h, 0.082f * h, 0.046f * h);
                    g.FillEllipse(b, 0.081f * h, 0.045f * h, 0.082f * h, 0.046f * h);
                }
            }

            float blink = p.Blink;
            float eyeOpen = s.HappyClosed ? 0f : Math.Min(1.25f, s.EyeOpen * (1f - 0.92f * blink));
            float eyeW = 0.050f * h * s.EyeWide;
            float eyeH = 0.060f * h * s.EyeWide;
            float eyeY = 0.006f * h;
            float eyeLX = -0.088f * h, eyeRX = 0.088f * h;

            if (s.HappyClosed)
            {
                // smiling closed eyes: two upbeat arcs  ^  ^
                DrawHappyEye(g, eyeLX, eyeY, 0.034f * h, 0.024f * h, lw, seed + 8.1f);
                DrawHappyEye(g, eyeRX, eyeY, 0.034f * h, 0.024f * h, lw, seed + 8.4f);
            }
            else if (eyeOpen < 0.20f)
            {
                // blink / asleep: soft closed curve (a little downward bow)
                Ink.BrushCurve(g, new PointF(eyeLX - 0.036f * h, eyeY + 0.004f * h),
                    new PointF(eyeLX, eyeY + 0.019f * h), new PointF(eyeLX + 0.036f * h, eyeY + 0.004f * h),
                    lw * 0.8f, Pal.Ink, seed + 8.6f, Color.Transparent, 0f);
                Ink.BrushCurve(g, new PointF(eyeRX - 0.036f * h, eyeY + 0.004f * h),
                    new PointF(eyeRX, eyeY + 0.019f * h), new PointF(eyeRX + 0.036f * h, eyeY + 0.004f * h),
                    lw * 0.8f, Pal.Ink, seed + 8.9f, Color.Transparent, 0f);
            }
            else
            {
                DrawEye(g, eyeLX, eyeY, eyeW, eyeH * eyeOpen, gx, gy, s.PupilScale, lw, seed + 8.1f, -1f);
                DrawEye(g, eyeRX, eyeY, eyeW, eyeH * eyeOpen, gx, gy, s.PupilScale, lw, seed + 8.5f, 1f);
            }

            // brows: independent L/R height + tilt (V for angry, raised for surprised...)
            DrawBrow(g, eyeLX, eyeRX, s, lw, seed + 9.1f, -1f);
            DrawBrow(g, eyeLX, eyeRX, s, lw, seed + 9.5f, 1f);

            // mouth
            DrawMouth(g, a, s, lw, seed + 10.0f, time);

            // sweat drops (expression sweat + story-driven cold sweat)
            float sw = Math.Min(1.4f, Math.Max(s.Sweat, a.SweatT > 0.1f ? 0.78f : 0f) + (p.Expr == Expr.Guilty ? 0.2f : 0f));
            if (sw > 0.08f)
            {
                for (int i = 0; i < (sw > 0.75f ? 2 : 1); i++)
                {
                    float dx = (i == 0 ? 0.168f : 0.192f) * h;
                    float dy = (-0.075f + i * 0.045f + Sin(time * 2.2f + i * 1.3f) * 0.008f) * h;
                    DrawDrop(g, dx, dy, (0.030f + 0.008f * i) * h * Math.Min(1.25f, sw), sw);
                }
            }
        }

        private static void DrawHappyEye(Graphics g, float cx, float cy, float w, float hh, float lw, float seed)
        {
            Ink.BrushCurve(g, new PointF(cx - w, cy + hh * 0.35f), new PointF(cx, cy - hh), new PointF(cx + w, cy + hh * 0.35f),
                lw * 1.05f, Pal.Ink, seed, Color.Transparent, 0f);
        }

        private static void DrawEye(Graphics g, float cx, float cy, float rx, float ry, float gx, float gy,
            float pupilScale, float lw, float seed, float side)
        {
            // eye white
            Ink.FillBlob(g, cx, cy, rx, ry, seed, 0.04f, Pal.PaperHi, Pal.Ink, lw * 0.78f, 0f);

            // pupil: looks around independently of the head
            float pr = Math.Min(rx, ry) * 0.62f * pupilScale;
            float px = cx + gx * rx * 0.34f;
            float py = cy + gy * ry * 0.30f;
            px = Math.Max(cx - rx + pr * 0.72f, Math.Min(cx + rx - pr * 0.72f, px));
            py = Math.Max(cy - ry + pr * 0.72f, Math.Min(cy + ry - pr * 0.72f, py));

            using (SolidBrush b = new SolidBrush(Pal.Ink)) g.FillEllipse(b, px - pr, py - pr * 1.12f, pr * 2f, pr * 2.24f);
            // catch lights
            using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
            {
                g.FillEllipse(b, px - pr * 0.62f, py - pr * 0.78f, pr * 0.62f, pr * 0.62f);
                g.FillEllipse(b, px + pr * 0.25f, py + pr * 0.15f, pr * 0.30f, pr * 0.30f);
            }
            // upper-lid ink accent for squinty expressions
            if (ry < 0.036f * 0f + 0.060f) { /* natural, handled by squashed sclera */ }
        }

        private static void DrawBrow(Graphics g, float eyeLX, float eyeRX, ExprSpec s, float lw, float seed, float side)
        {
            float cx = side < 0 ? eyeLX : eyeRX;
            float lift = side < 0 ? s.BrowL : s.BrowR;
            float y = -0.072f + (-lift) * 0.036f;
            float len = 0.040f;
            float ang = (-s.BrowTilt) * 16f * (side < 0 ? -1f : 1f);
            float rad = ang * (float)(Math.PI / 180.0);
            float dx = Cos(rad) * len, dy = Sin(rad) * len;
            float cy = y;
            PointF p0 = new PointF(cx - dx, cy - dy);
            PointF p1 = new PointF(cx + dx, cy + dy);
            PointF mid = new PointF((p0.X + p1.X) * 0.5f + 0.004f * (side < 0 ? -1f : 1f), (p0.Y + p1.Y) * 0.5f - 0.006f);
            Ink.BrushCurve(g, p0, mid, p1, lw * 0.86f, Pal.Ink, seed, Color.Transparent, 0f);
        }

        private static void DrawMouth(Graphics g, Actor a, ExprSpec s, float lw, float seed, float time)
        {
            float h = a.Hc;
            float my = 0.086f * h;
            float ow = s.MouthOpen;
            float ww = s.MouthWide;
            Pose p = a.P;
            switch (s.Mouth)
            {
                case MouthKind.Smile:
                    Ink.BrushCurve(g, new PointF(-0.030f * h, my - 0.004f * h),
                        new PointF(0.004f * h, my + 0.030f * h), new PointF(0.036f * h, my - 0.008f * h),
                        lw * 0.82f, Pal.Ink, seed, Color.Transparent, 0f);
                    break;
                case MouthKind.Smirk:
                    Ink.BrushCurve(g, new PointF(-0.040f * h, my + 0.012f * h),
                        new PointF(0.010f * h, my + 0.020f * h), new PointF(0.058f * h, my - 0.024f * h),
                        lw * 0.95f, Pal.Ink, seed, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(0.050f * h, my - 0.038f * h),
                        new PointF(0.068f * h, my - 0.030f * h), new PointF(0.064f * h, my - 0.010f * h),
                        lw * 0.7f, Pal.Ink, seed + 0.4f, Color.Transparent, 0f);
                    // one little fang
                    using (SolidBrush b = new SolidBrush(Pal.PaperHi))
                        g.FillPolygon(b, new PointF[] { new PointF(0.010f * h, my + 0.012f * h), new PointF(0.030f * h, my + 0.006f * h), new PointF(0.018f * h, my + 0.038f * h) });
                    break;
                case MouthKind.Flat:
                    Ink.BrushCurve(g, new PointF(-0.030f * h * ww, my), new PointF(0f, my + 0.008f * h), new PointF(0.030f * h * ww, my - 0.002f * h),
                        lw * 0.80f, Pal.Ink, seed, Color.Transparent, 0f);
                    break;
                case MouthKind.Wavy:
                {
                    float basew = 0.045f * h * ww;
                    PointF a0 = new PointF(-basew, my);
                    PointF c0 = new PointF(-basew * 0.35f, my + 0.024f * h);
                    PointF b0 = new PointF(0f, my - 0.006f * h);
                    Ink.BrushCurve(g, a0, c0, b0, lw * 0.80f, Pal.Ink, seed, Color.Transparent, 0f);
                    PointF a1 = b0;
                    PointF c1 = new PointF(basew * 0.35f, my - 0.030f * h);
                    PointF b1 = new PointF(basew, my - 0.004f * h);
                    Ink.BrushCurve(g, a1, c1, b1, lw * 0.80f, Pal.Ink, seed + 0.4f, Color.Transparent, 0f);
                    break;
                }
                case MouthKind.O:
                case MouthKind.Whistle:
                {
                    float rx = (0.018f + 0.016f * ww + (s.Mouth == MouthKind.Whistle ? 0.006f : 0f)) * h;
                    if (p.Whistle > 0.5f) rx = (0.022f + 0.010f * Math.Abs(Sin(time * 8f))) * h;
                    float ry = (0.012f + 0.030f * ow + (s.Mouth == MouthKind.Whistle ? -0.004f : 0f)) * h;
                    ry = Math.Max(ry, 0.012f * h);
                    if (p.Whistle > 0.5f) ry = (0.018f + 0.010f * Math.Abs(Sin(time * 8f + 0.7f))) * h;
                    using (SolidBrush b = new SolidBrush(Pal.Ink)) g.FillEllipse(b, -rx, my - ry + 0.008f * h, rx * 2f, ry * 2f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(110, Pal.AccentSoft)))
                        g.FillEllipse(b, -rx * 0.5f, my + ry * 0.26f, rx, ry * 0.55f);
                    break;
                }
                case MouthKind.Grin:
                case MouthKind.Yawn:
                {
                    float rx = (0.052f + 0.020f * ww) * h;
                    float ry = (0.020f + 0.052f * ow) * h;
                    float top = my - 0.004f * h;
                    GraphicsPath path = new GraphicsPath();
                    path.AddBezier(new PointF(-rx, top), new PointF(-rx * 0.45f, top + ry * 0.55f), new PointF(rx * 0.45f, top + ry * 0.55f), new PointF(rx, top));
                    path.AddBezier(new PointF(rx, top), new PointF(rx * 0.66f, top + ry * 1.9f), new PointF(-rx * 0.66f, top + ry * 1.9f), new PointF(-rx, top));
                    path.CloseFigure();
                    using (SolidBrush b = new SolidBrush(Pal.Ink)) g.FillPath(b, path);
                    // tongue
                    using (SolidBrush b = new SolidBrush(Pal.AccentSoft))
                        g.FillEllipse(b, -rx * 0.42f, top + ry * 0.86f, rx * 0.84f, ry * 0.82f);
                    // tiny upper teeth
                    using (SolidBrush b = new SolidBrush(Pal.PaperHi))
                    {
                        float tw = rx * 1.22f, th = Math.Max(0.012f * h, ry * 0.44f);
                        GraphicsPath teeth = new GraphicsPath();
                        teeth.AddBezier(new PointF(-tw, top), new PointF(-tw * 0.4f, top + th * 0.8f), new PointF(tw * 0.4f, top + th * 0.8f), new PointF(tw, top));
                        teeth.AddLine(new PointF(tw, top), new PointF(-tw, top));
                        teeth.CloseFigure();
                        g.FillPath(b, teeth);
                    }
                    using (Pen pen = new Pen(Pal.Ink, lw * 0.62f)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, path); }
                    break;
                }
                case MouthKind.Pout:
                    Ink.BrushCurve(g, new PointF(-0.030f * h, my + 0.014f * h),
                        new PointF(0.002f * h, my - 0.012f * h), new PointF(0.032f * h, my + 0.008f * h),
                        lw * 0.9f, Pal.Ink, seed, Color.Transparent, 0f);
                    break;
                case MouthKind.Grit:
                {
                    float rx = 0.042f * h * (0.8f + 0.4f * ww), ry = (0.016f + 0.016f * ow) * h;
                    using (GraphicsPath path = Ink.Blob(0f, my + 0.012f * h, rx, ry, seed, 0.05f))
                    {
                        using (SolidBrush b = new SolidBrush(Pal.PaperHi)) g.FillPath(b, path);
                        using (Pen pen = new Pen(Pal.Ink, lw * 0.7f)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, path); }
                    }
                    using (Pen pen = new Pen(Pal.Ink, lw * 0.55f))
                    {
                        g.DrawLine(pen, -rx * 0.34f, my + 0.012f * h - ry, -rx * 0.34f, my + 0.012f * h + ry);
                        g.DrawLine(pen, rx * 0.34f, my + 0.012f * h - ry, rx * 0.34f, my + 0.012f * h + ry);
                    }
                    break;
                }
                case MouthKind.SmallOpen:
                {
                    float rx = 0.017f * h, ry = (0.010f + 0.014f * ow) * h;
                    using (SolidBrush b = new SolidBrush(Pal.Ink)) g.FillEllipse(b, -rx, my - ry + 0.01f * h, rx * 2f, ry * 2f);
                    break;
                }
            }
        }

        private static void DrawDrop(Graphics g, float dx, float dy, float r, float strength)
        {
            GraphicsPath path = new GraphicsPath();
            path.AddBezier(new PointF(dx, dy - r * 1.8f), new PointF(dx + r * 0.4f, dy - r * 0.5f), new PointF(dx + r, dy + r * 0.2f), new PointF(dx, dy + r));
            path.AddBezier(new PointF(dx, dy + r), new PointF(dx - r, dy + r * 0.2f), new PointF(dx - r * 0.4f, dy - r * 0.5f), new PointF(dx, dy - r * 1.8f));
            path.CloseFigure();
            using (SolidBrush b = new SolidBrush(Color.FromArgb(225, Pal.Sweat))) g.FillPath(b, path);
            using (Pen pen = new Pen(Pal.Ink, Math.Max(1.2f, r * 0.20f))) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, path); }
            using (SolidBrush b = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
                g.FillEllipse(b, dx - r * 0.36f, dy - r * 0.28f, r * 0.42f, r * 0.36f);
        }

        private static void DrawSparkles(Graphics g, Actor a, float time)
        {
            float h = a.Hc, t = time + a.Seed * 5f;
            PointF hp = LocalToWorld(a, 0f, -(0.98f) * h - a.P.JumpY * 0f);
            float cx = (a.X + 0.24f * h * a.Facing);
            float cy = a.Y - 0.95f * h;
            int n = 2;
            for (int i = 0; i < n; i++)
            {
                float ang = t * 1.9f + i * 2.4f;
                float r = (0.055f + 0.025f * Sin(t * 6f + i)) * h;
                float sx = cx + Cos(ang) * 0.10f * h + i * 0.05f * h;
                float sy = cy + Sin(ang) * 0.07f * h - i * 0.05f * h;
                Ink.Star4(g, sx, sy, r, Pal.Gold, Pal.Ink, Math.Max(1.2f, h * 0.010f), t * 0.6f + i);
            }
        }
    }

    // ---------------------------------------------------------------------
    //  Particles & hand-drawn screen marks
    // ---------------------------------------------------------------------
    static class FxArt
    {
        public static void Draw(Graphics g, FxParticle f)
        {
            float k = f.Life / Math.Max(0.01f, f.MaxLife);   // 1 → 0
            float age = 1f - k;
            switch (f.Kind)
            {
                case FxKind.Dust:
                {
                    int al = (int)(130 * k);
                    float s = f.Size * (0.55f + 0.7f * age);
                    for (int i = 0; i < 3; i++)
                    {
                        float ox = (i - 1) * s * 0.75f, oy = -Math.Abs(i - 1) * s * 0.28f + age * 10f;
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Max(0, al - 20 * i), 252, 247, 236)))
                            g.FillEllipse(b, f.X + ox - s * 0.6f, f.Y + oy - s * 0.6f, s * 1.2f, s * 1.2f);
                        using (Pen pen = new Pen(Color.FromArgb(Math.Max(0, al - 30), 40, 42, 48), Math.Max(1f, s * 0.11f)))
                            g.DrawEllipse(pen, f.X + ox - s * 0.6f, f.Y + oy - s * 0.6f, s * 1.2f, s * 1.2f);
                    }
                    break;
                }
                case FxKind.Spark:
                {
                    Ink.Star4(g, f.X, f.Y, f.Size * (0.4f + 0.8f * k), Color.FromArgb((int)(235 * k), Pal.Gold), Color.FromArgb((int)(220 * k), Pal.Ink), Math.Max(1f, f.Size * 0.09f), f.Rot);
                    break;
                }
                case FxKind.Note:
                {
                    float x = f.X, y = f.Y;
                    float s = f.Size;
                    Ink.Stroke(g, new PointF(x, y), new PointF(x, y - s * 1.7f), s * 0.18f, Color.FromArgb((int)(230 * k), 30, 32, 38), f.Seed, Color.Transparent, 0f);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(220 * k), 30, 32, 38)))
                        g.FillEllipse(b, x - s * 0.55f, y - s * 0.24f, s * 0.9f, s * 0.62f);
                    Ink.BrushCurve(g, new PointF(x, y - s * 1.7f), new PointF(x + s * 0.85f, y - s * 1.45f),
                        new PointF(x + s * 0.72f, y - s * 0.95f), s * 0.22f, Color.FromArgb((int)(220 * k), 30, 32, 38), f.Seed + 1f, Color.Transparent, 0f);
                    break;
                }
                case FxKind.Star:
                {
                    Ink.Star5(g, f.X, f.Y, f.Size * 0.6f, Color.FromArgb((int)(230 * k), Pal.Gold), Color.FromArgb((int)(210 * k), Pal.Ink), Math.Max(1f, f.Size * 0.08f), f.Rot);
                    break;
                }
                case FxKind.Impact:
                {
                    float s = f.Size * (0.55f + 0.9f * age);
                    int al = (int)(235 * k);
                    using (Pen pen = new Pen(Color.FromArgb(al, 30, 32, 38), Math.Max(1.6f, s * 0.16f)))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                        for (int i = 0; i < 7; i++)
                        {
                            float ang = f.Rot + i * 0.897f;
                            float r0 = s * (0.55f + 0.1f * (i % 2));
                            float r1 = s * (1.15f + 0.35f * (i % 2));
                            g.DrawLine(pen, f.X + Cos(ang) * r0, f.Y + Sin(ang) * r0, f.X + Cos(ang) * r1, f.Y + Sin(ang) * r1);
                        }
                    }
                    Ink.Star4(g, f.X, f.Y, s * 0.75f, Color.FromArgb((int)(215 * k), Pal.Gold), Color.FromArgb((int)(220 * k), 30, 32, 38), Math.Max(1.3f, s * 0.09f), f.Rot);
                    break;
                }
                case FxKind.Zzz:
                {
                    float x = f.X, y = f.Y, s = f.Size;
                    using (Pen pen = new Pen(Color.FromArgb((int)(210 * k), 30, 32, 38), Math.Max(1.8f, s * 0.16f)))
                    {
                        pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                        g.DrawLines(pen, new PointF[] { new PointF(x - s * 0.35f, y - s * 0.5f), new PointF(x + s * 0.35f, y - s * 0.5f), new PointF(x - s * 0.35f, y + s * 0.5f), new PointF(x + s * 0.35f, y + s * 0.5f) });
                    }
                    break;
                }
            }
        }
        private static float Sin(float v) { return (float)Math.Sin(v); }
        private static float Cos(float v) { return (float)Math.Cos(v); }
    }

    static class MarkArt
    {
        public static void Draw(Graphics g, InkMark m)
        {
            float k = m.Life / Math.Max(0.01f, m.MaxLife);
            float fade = Math.Min(1f, k * 2.4f);
            float s = m.Size;
            Color ink = Color.FromArgb((int)(200 * fade), 30, 32, 38);
            GraphicsState gs5 = g.Save();
            g.TranslateTransform(m.X, m.Y);
            g.RotateTransform(m.Rot);
            float lw = Math.Max(1.6f, s * 0.13f);
            switch (m.Kind)
            {
                case 0: // spiral
                    for (int i = 0; i < 3; i++)
                    {
                        float a0 = i * 2.1f + m.Seed;
                        float r0 = s * (0.16f + 0.34f * i), r1 = s * (0.42f + 0.34f * i);
                        Ink.BrushCurve(g, new PointF(Cos(a0) * r0, Sin(a0) * r0),
                            new PointF(Cos(a0 + 1.4f) * (r0 + r1) * 0.6f, Sin(a0 + 1.4f) * (r0 + r1) * 0.6f),
                            new PointF(Cos(a0 + 2.5f) * r1, Sin(a0 + 2.5f) * r1), lw, ink, m.Seed + i * 2.1f, Color.Transparent, 0f);
                    }
                    break;
                case 1: // star
                    Ink.Star5(g, 0f, 0f, s * 0.62f, Color.FromArgb((int)(220 * fade), 242, 192, 84), ink, lw * 0.9f, m.Seed);
                    break;
                case 2: // zigzag
                    for (int i = 0; i < 3; i++)
                    {
                        float y = (i - 1) * s * 0.34f;
                        Ink.BrushCurve(g, new PointF(-s * 0.55f, y + s * 0.14f), new PointF(0f, y - s * 0.22f), new PointF(s * 0.55f, y + s * 0.14f), lw, ink, m.Seed + i, Color.Transparent, 0f);
                    }
                    break;
                case 3: // crown
                    Ink.BrushCurve(g, new PointF(-s * 0.5f, s * 0.3f), new PointF(-s * 0.62f, -s * 0.35f), new PointF(-s * 0.22f, s * 0.02f), lw, ink, m.Seed, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(-s * 0.22f, s * 0.04f), new PointF(0f, -s * 0.55f), new PointF(s * 0.22f, s * 0.04f), lw, ink, m.Seed + 1f, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(s * 0.22f, s * 0.02f), new PointF(s * 0.62f, -s * 0.35f), new PointF(s * 0.5f, s * 0.3f), lw, ink, m.Seed + 2f, Color.Transparent, 0f);
                    break;
                case 4: // double arrow / " mischief was here "
                    Ink.BrushCurve(g, new PointF(-s * 0.55f, -s * 0.2f), new PointF(0f, -s * 0.45f), new PointF(s * 0.55f, -s * 0.15f), lw, ink, m.Seed, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(-s * 0.55f, s * 0.2f), new PointF(0f, -s * 0.05f), new PointF(s * 0.55f, s * 0.25f), lw, ink, m.Seed + 1f, Color.Transparent, 0f);
                    break;
                default: // wink face doodle
                    Ink.BrushCurve(g, new PointF(-s * 0.3f, -s * 0.1f), new PointF(-s * 0.12f, -s * 0.35f), new PointF(s * 0.02f, -s * 0.1f), lw, ink, m.Seed, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(s * 0.16f, -s * 0.1f), new PointF(s * 0.34f, -s * 0.35f), new PointF(s * 0.48f, -s * 0.1f), lw, ink, m.Seed + 1f, Color.Transparent, 0f);
                    Ink.BrushCurve(g, new PointF(-s * 0.22f, s * 0.24f), new PointF(0.06f * s, s * 0.52f), new PointF(s * 0.3f, s * 0.22f), lw, ink, m.Seed + 2f, Color.Transparent, 0f);
                    break;
            }
            g.Restore(gs5);
        }

        private static float Sin(float v) { return (float)Math.Sin(v); }
        private static float Cos(float v) { return (float)Math.Cos(v); }
    }

    // ---------------------------------------------------------------------
    //  Expression sheet ( /sheet mode ) — used for docs & visual QA
    // ---------------------------------------------------------------------
    // =====================================================================
    //  TearArt — a jagged ripped hole in the "wallpaper" that a prankster
    //  crawls out of: paper-white torn rim, dark ink void, curled paper flaps,
    //  ink cracks and a few flicked specks.
    // =====================================================================
    static class TearArt
    {
        static float Hash(float seed, int i)
        {
            float v = (float)Math.Sin(seed * 12.9898f + i * 78.233f) * 43758.5453f;
            return v - (float)Math.Floor(v);
        }

        static float EaseOut(float t)
        {
            if (t < 0f) t = 0f; if (t > 1f) t = 1f;
            float u = 1f - t; return 1f - u * u * u;
        }

        public static void Draw(Graphics g, Tear t, float time)
        {
            if (t == null || t.Age < 0f) return;
            float grow = t.Age < 0.30f ? (0.22f + 0.78f * EaseOut(t.Age / 0.30f)) : 1f;
            if (t.Age >= 0.30f && t.Age < 0.44f) grow += 0.05f * (float)Math.Sin((t.Age - 0.30f) / 0.14f * Math.PI);
            float rx = t.W * 0.5f * grow, ry = t.H * 0.5f * grow;
            if (rx < 2.5f) return;
            float shake = t.Age < 0.25f ? (float)Math.Sin(t.Age * 95f) * 2.8f * (1f - t.Age / 0.25f) : 0f;
            float cx = t.X + shake, cy = t.Y;

            int n = 20;
            PointF[] outer = new PointF[n];
            PointF[] inner = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                float ang = (float)(i * 2.0 * Math.PI / n);
                float spikes = (i % 2 == 0) ? 1.00f : 0.86f;
                float noise = 0.90f + 0.16f * Hash(t.Seed, i) + 0.07f * (float)Math.Sin(i * 1.7f + t.Seed);
                float r = spikes * noise;
                outer[i] = new PointF(cx + (float)Math.Cos(ang) * rx * 1.13f * r, cy + (float)Math.Sin(ang) * ry * 1.13f * r);
                inner[i] = new PointF(cx + (float)Math.Cos(ang) * rx * r, cy + (float)Math.Sin(ang) * ry * r);
            }
            using (GraphicsPath pOuter = new GraphicsPath())
            using (GraphicsPath pInner = new GraphicsPath())
            {
                pOuter.AddPolygon(outer);
                pInner.AddPolygon(inner);
                using (SolidBrush rim = new SolidBrush(Color.FromArgb(250, 247, 238)))
                    g.FillPath(rim, pOuter);
                using (LinearGradientBrush hole = new LinearGradientBrush(new RectangleF(cx - rx, cy - ry, rx * 2f, ry * 2f),
                    Color.FromArgb(255, 27, 29, 36), Color.FromArgb(255, 7, 8, 11), 90f))
                    g.FillPath(hole, pInner);
                using (Pen innerPen = new Pen(Color.FromArgb(80, 255, 248, 232), Math.Max(1f, 0.012f * t.H)))
                    g.DrawPath(innerPen, pInner);
                using (Pen rimPen = new Pen(Color.FromArgb(70, 40, 38, 36), Math.Max(1f, 0.012f * t.H)))
                    g.DrawPath(rimPen, pOuter);
            }

            // ink cracks radiating out of the rip
            using (Pen crack = new Pen(Color.FromArgb(150, 22, 22, 26), Math.Max(1.2f, 0.018f * t.H)))
            {
                crack.StartCap = LineCap.Round; crack.EndCap = LineCap.Round;
                for (int k = 0; k < 6; k++)
                {
                    double a = Hash(t.Seed + 5f, k) * 6.283f;
                    float x0 = cx + (float)Math.Cos(a) * rx * 1.12f;
                    float y0 = cy + (float)Math.Sin(a) * ry * 1.12f;
                    float l1 = (0.09f + 0.11f * Hash(t.Seed + 9f, k)) * t.H;
                    float x1 = x0 + (float)Math.Cos(a + 0.22f) * l1, y1 = y0 + (float)Math.Sin(a + 0.22f) * l1;
                    g.DrawLine(crack, x0, y0, x1, y1);
                    g.DrawLine(crack, x1, y1, x1 + (float)Math.Cos(a - 0.55f) * l1 * 0.42f, y1 + (float)Math.Sin(a - 0.55f) * l1 * 0.42f);
                }
            }

            // curled-back paper flaps around the rim
            for (int k = 0; k < 3; k++)
            {
                double a = Hash(t.Seed + 21f, k) * 6.283f;
                float ax = cx + (float)Math.Cos(a) * rx * 0.95f;
                float ay = cy + (float)Math.Sin(a) * ry * 0.95f;
                float dirx = (float)Math.Cos(a + 0.8f), diry = (float)Math.Sin(a + 0.8f);
                float fl = (0.20f + 0.12f * Hash(t.Seed + 31f, k)) * t.H;
                float px = -diry, py = dirx;
                PointF p1 = new PointF(ax - px * 0.055f * t.H, ay - py * 0.055f * t.H);
                PointF p2 = new PointF(ax + px * 0.055f * t.H, ay + py * 0.055f * t.H);
                PointF tip = new PointF(ax + dirx * fl + px * 0.065f * t.H, ay + diry * fl + py * 0.065f * t.H);
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(246, 241, 229)))
                using (Pen fp = new Pen(Color.FromArgb(40, 36, 34), Math.Max(1.2f, 0.017f * t.H)))
                {
                    fp.LineJoin = LineJoin.Round;
                    g.FillPolygon(fb, new PointF[] { p1, tip, p2 });
                    g.DrawPolygon(fp, new PointF[] { p1, tip, p2 });
                }
            }

            // a few ink specks flicked out by the rip
            using (SolidBrush speck = new SolidBrush(Color.FromArgb(125, 24, 24, 28)))
            {
                for (int k = 0; k < 5; k++)
                {
                    double a = Hash(t.Seed + 41f, k) * 6.283f;
                    float d = 0.58f + 0.30f * Hash(t.Seed + 51f, k);
                    float sx = cx + (float)Math.Cos(a) * rx * d;
                    float sy = cy + (float)Math.Sin(a) * ry * d;
                    float ss = (0.012f + 0.018f * Hash(t.Seed + 61f, k)) * t.H;
                    g.FillEllipse(speck, sx, sy, ss * 2f, ss * 2f);
                }
            }
        }
    }

    static class SheetArt
    {
        public static readonly Expr[] Showcase = new Expr[]
        {
            Expr.Relaxed, Expr.Peek, Expr.Smug, Expr.Innocent, Expr.Guilty,
            Expr.Surprised, Expr.Proud, Expr.Panic, Expr.Disdain, Expr.Sleepy
        };
        public static readonly string[] NamesZh = new string[]
        {
            "正常放鬆", "偷偷觀察", "狡猾奸笑", "假裝無辜", "心虛",
            "驚訝", "得意", "驚慌", "不屑", "睡眼惺忪"
        };
        public static readonly string[] NamesEn = new string[]
        {
            "RELAXED", "PEEK", "SMUG", "INNOCENT", "GUILTY",
            "SURPRISED", "PROUD", "PANIC", "DISDAIN", "SLEEPY"
        };

        public static Bitmap Render(int w, int h, float time)
        {
            Bitmap bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    Color.FromArgb(252, 248, 239), Color.FromArgb(243, 236, 222), 35f))
                    g.FillRectangle(bg, 0, 0, w, h);
                DrawSheet(g, w, h, time);
            }
            return bmp;
        }

        public static void DrawSheet(Graphics g, int w, int h, float time)
        {
            float sx = w / 1440f, sy = h / 900f;
            GraphicsState gs6 = g.Save();
            g.ScaleTransform(sx, sy);
            using (Font fTitle = new Font("Microsoft JhengHei UI", 34f, FontStyle.Bold))
            using (Font fSub = new Font("Microsoft JhengHei UI", 12f, FontStyle.Regular))
            using (Font fZh = new Font("Microsoft JhengHei UI", 17f, FontStyle.Bold))
            using (Font fEn = new Font("Microsoft JhengHei UI", 8.5f, FontStyle.Regular))
            using (SolidBrush ink = new SolidBrush(Pal.Ink))
            using (SolidBrush soft = new SolidBrush(Color.FromArgb(125, 84, 86, 92)))
            {
                g.DrawString("搗蛋火柴人", fTitle, ink, 48f, 30f);
                g.DrawString("STICKMAN 2.0  ·  EXPRESSION SHEET  ·  10 EXPRESSIONS", fSub, soft, 52f, 88f);
                g.DrawString("日系 2D 卡通 · 手繪墨水線條 · 眼／眉／嘴獨立動畫", fSub, soft, 860f, 88f);

                for (int i = 0; i < Showcase.Length; i++)
                {
                    int col = i % 5, row = i / 5;
                    float cx = 165f + col * 276f;
                    float cy = 300f + row * 336f;
                    // card
                    float cw = 250f, chh = 300f;
                    using (GraphicsPath path = Ink.Blob(cx, cy, cw * 0.5f, chh * 0.5f, 3f + i, 0.018f))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(170, 255, 253, 247)))
                    using (Pen p = new Pen(Color.FromArgb(46, 60, 58, 52), 2.2f))
                    {
                        g.FillPath(b, path);
                        g.DrawPath(p, path);
                    }

                    Actor a = new Actor();
                    a.X = cx; a.Y = cy + 100f;
                    a.Hc = 195f;
                    a.Facing = (i % 2 == 0) ? 1f : -1f;
                    a.Seed = 3.7f + i * 2.13f;
                    a.Seed2 = 8.2f + i;
                    a.Expr = Showcase[i];
                    a.P.Expr = Showcase[i];
                    a.GazeCX = 0f; a.GazeCY = 0f;
                    a.P.GazeX = 0f; a.P.GazeY = 0f;
                    a.P.HeadRot = (i == 1 ? Cfg.LineWidth * 0f : 0f);
                    a.P.Lean = (i == 9 ? 4f : 0f);
                    a.P.Crouch = (i == 9 ? 0.2f : 0f);
                    a.P.Bob = 0f;
                    a.P.Blink = 0f;
                    a.P.Whistle = (i == 3 ? 1f : 0f);
                    if (i == 1) { a.P.Lean = 8f; a.P.Crouch = 0.24f; a.P.ArmLX = -0.08f; a.P.ArmLY = -0.03f; a.P.ArmRX = 0.19f; a.P.ArmRY = -0.05f; a.P.HeadLook = 0.5f; a.GazeCX = 0.7f; a.P.GazeX = 0.7f; }
                    if (i == 2) { a.P.Lean = 4f; a.P.ArmLY = 0.08f; a.P.ArmRY = 0.08f; a.GazeCX = 0.35f; a.P.GazeX = 0.35f; }
                    if (i == 3) { a.P.ArmLX = -0.26f; a.P.ArmLY = -0.015f; a.P.ArmRX = 0.27f; a.P.ArmRY = -0.03f; a.GazeCX = 0.38f; a.P.GazeX = 0.38f; a.P.GazeY = -0.58f; }
                    if (i == 4) { a.P.Lean = -2f; a.P.ArmLX = -0.10f; a.P.ArmLY = 0.05f; a.P.ArmRX = 0.10f; a.P.ArmRY = 0.05f; a.P.HeadRot = -5f; }
                    if (i == 5) { a.P.JumpY = 26f; a.P.ArmLX = -0.21f; a.P.ArmLY = -0.35f; a.P.ArmRX = 0.21f; a.P.ArmRY = -0.35f; a.P.Crouch = 0.2f; }
                    if (i == 6) { a.P.ArmLX = -0.22f; a.P.ArmLY = -0.16f; a.P.ArmRX = 0.22f; a.P.ArmRY = -0.16f; a.P.HeadRot = -4f; }
                    if (i == 7) { a.P.Lean = 14f; a.P.ArmLX = -0.20f; a.P.ArmLY = -0.30f; a.P.ArmRX = 0.20f; a.P.ArmRY = -0.30f; a.P.HeadRot = -6f; }
                    if (i == 8) { a.P.ArmLX = -0.13f; a.P.ArmLY = 0.20f; a.P.ArmRX = 0.13f; a.P.ArmRY = 0.20f; a.P.Lean = -4f; a.P.HeadRot = -7f; a.GazeCX = 0.5f; a.P.GazeX = 0.5f; a.P.GazeY = 0.1f; }
                    if (i == 9) { a.P.ArmLY = 0.22f; a.P.ArmRY = 0.22f; a.P.HeadRot = 7f; a.P.Crouch = 0.22f; a.P.Lean = 3f; }
                    a.P.HairSway = 0.2f * Sin(time * 1.2f + i);

                    CharacterArt.Draw(g, a, time + i * 0.7f);

                    g.DrawString(NamesZh[i], fZh, ink, cx - 102f, cy + 118f);
                    g.DrawString(NamesEn[i], fEn, soft, cx - 100f, cy + 152f);
                    g.DrawString(string.Format("{0:00}", i + 1), fEn, soft, cx + 88f, cy - 132f);
                }
            }
            g.Restore(gs6);
        }

        private static float Sin(float v) { return (float)Math.Sin(v); }
    }
}
