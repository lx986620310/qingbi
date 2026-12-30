using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QingBi
{
    public class Palette
    {
        public Color Bg, Sidebar, Card, CardHover, CardBorder, Text, Muted, Accent, AccentHover, AccentText;
        public Color InputBg, InputBorder, Divider, BtnSoft, BtnSoftHover, Success, Overlay, Shadow;
    }

    public static class Theme
    {
        public static bool IsDark = true;
        public static Palette P;
        public static event EventHandler Changed;

        static Theme()
        {
            Build(true);
        }

        public static void SetDark(bool dark)
        {
            IsDark = dark;
            Build(dark);
        }

        public static void Notify()
        {
            if (Changed != null) Changed(null, EventArgs.Empty);
        }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        static void Build(bool dark)
        {
            Palette p = new Palette();
            if (dark)
            {
                p.Bg = C(15, 19, 26);
                p.Sidebar = C(11, 14, 20);
                p.Card = C(23, 29, 40);
                p.CardHover = C(30, 38, 52);
                p.CardBorder = C(36, 46, 62);
                p.Text = C(234, 240, 250);
                p.Muted = C(138, 151, 171);
                p.Accent = C(76, 141, 255);
                p.AccentHover = C(106, 162, 255);
                p.AccentText = C(255, 255, 255);
                p.InputBg = C(18, 24, 34);
                p.InputBorder = C(42, 53, 71);
                p.Divider = C(34, 43, 58);
                p.BtnSoft = C(28, 38, 55);
                p.BtnSoftHover = C(39, 52, 73);
                p.Success = C(61, 220, 151);
                p.Overlay = Color.FromArgb(190, 8, 11, 17);
                p.Shadow = Color.FromArgb(60, 0, 0, 0);
            }
            else
            {
                p.Bg = C(244, 246, 251);
                p.Sidebar = C(255, 255, 255);
                p.Card = C(255, 255, 255);
                p.CardHover = C(246, 249, 254);
                p.CardBorder = C(226, 232, 242);
                p.Text = C(26, 34, 51);
                p.Muted = C(108, 122, 144);
                p.Accent = C(59, 123, 240);
                p.AccentHover = C(46, 107, 224);
                p.AccentText = C(255, 255, 255);
                p.InputBg = C(247, 249, 253);
                p.InputBorder = C(215, 223, 236);
                p.Divider = C(232, 237, 245);
                p.BtnSoft = C(237, 242, 251);
                p.BtnSoftHover = C(226, 234, 250);
                p.Success = C(24, 168, 112);
                p.Overlay = Color.FromArgb(200, 12, 16, 24);
                p.Shadow = Color.FromArgb(28, 30, 50, 90);
            }
            P = p;
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath gp = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0)
            {
                gp.AddRectangle(r);
                return gp;
            }
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static void FillRound(Graphics g, Color c, Rectangle r, int radius)
        {
            using (GraphicsPath gp = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(c))
            {
                g.FillPath(b, gp);
            }
        }

        public static void DrawRound(Graphics g, Color c, Rectangle r, int radius, float width)
        {
            using (GraphicsPath gp = RoundRect(r, radius))
            using (Pen p = new Pen(c, width))
            {
                g.DrawPath(p, gp);
            }
        }
    }
}