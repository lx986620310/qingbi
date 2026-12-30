using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace QingBi
{
    public enum UiButtonKind { Primary, Ghost, Soft, Danger, Link }

    /// <summary>扁平圆角按钮，自绘，随主题自动换色。</summary>
    public class UiButton : Control
    {
        public UiButtonKind Kind = UiButtonKind.Primary;
        public int Radius = 9;
        bool _hover, _down;

        public UiButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.2f);
            Size = new Size(96, 34);
            TabStop = false;
            Theme.Changed += OnTheme;
        }

        void OnTheme(object s, EventArgs e)
        {
            SyncBack();
            Invalidate();
        }

        void SyncBack()
        {
            if (Parent != null) BackColor = Parent.BackColor;
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            SyncBack();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : p.Bg;
            g.Clear(parentBg);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = Color.Empty, border = Color.Empty, text = p.Text;

            if (Kind == UiButtonKind.Primary)
            {
                fill = _down ? p.AccentHover : (_hover ? p.AccentHover : p.Accent);
                text = p.AccentText;
            }
            else if (Kind == UiButtonKind.Soft)
            {
                fill = _hover ? p.BtnSoftHover : p.BtnSoft;
                text = p.Text;
            }
            else if (Kind == UiButtonKind.Danger)
            {
                fill = _hover ? Color.FromArgb(240, 90, 96) : Color.FromArgb(229, 72, 77);
                text = Color.White;
            }
            else if (Kind == UiButtonKind.Ghost)
            {
                fill = _hover ? p.BtnSoft : parentBg;
                border = _hover ? p.InputBorder : p.CardBorder;
                text = p.Text;
            }
            else if (Kind == UiButtonKind.Link)
            {
                fill = parentBg;
                text = _hover ? p.AccentHover : p.Accent;
            }

            if (!Enabled)
            {
                text = Color.FromArgb(120, p.Muted);
                if (Kind == UiButtonKind.Primary || Kind == UiButtonKind.Danger)
                {
                    fill = p.BtnSoft;
                    border = p.CardBorder;
                }
            }

            if (fill != parentBg)
            {
                using (GraphicsPath gp = Theme.RoundRect(r, Radius))
                using (SolidBrush b = new SolidBrush(fill))
                    g.FillPath(b, gp);
            }
            if (border != Color.Empty)
            {
                using (GraphicsPath gp = Theme.RoundRect(r, Radius))
                using (Pen pen = new Pen(border, 1f))
                    g.DrawPath(pen, gp);
            }

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (SolidBrush tb = new SolidBrush(text))
                    g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    /// <summary>侧边栏导航按钮。</summary>
    public class UiNavButton : Control
    {
        public bool Active;
        bool _hover;

        public UiNavButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular);
            Size = new Size(168, 44);
            TabStop = false;
            BackColor = Theme.P.Sidebar;
            Theme.Changed += OnTheme;
        }

        void OnTheme(object s, EventArgs e)
        {
            if (Parent != null) BackColor = Parent.BackColor;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent != null) BackColor = Parent.BackColor; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Active)
            {
                Color bg = Theme.IsDark ? Color.FromArgb(26, 36, 54) : Color.FromArgb(235, 242, 255);
                Theme.FillRound(g, bg, r, 10);
                Rectangle bar = new Rectangle(0, (Height - 20) / 2, 3, 20);
                Theme.FillRound(g, p.Accent, bar, 2);
            }
            else if (_hover)
            {
                Theme.FillRound(g, p.BtnSoft, r, 10);
            }
            Color tc = Active ? p.Text : (_hover ? p.Text : p.Muted);
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (SolidBrush b = new SolidBrush(tc))
                    g.DrawString(Text, Font, b, new RectangleF(18, 0, Width - 24, Height), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    /// <summary>自绘开关。</summary>
    public class UiToggle : Control
    {
        bool _checked;
        public event EventHandler CheckedChanged;
        bool _hover;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public UiToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(44, 24);
            Cursor = Cursors.Hand;
            TabStop = false;
            Theme.Changed += OnTheme;
        }

        void OnTheme(object s, EventArgs e) { if (Parent != null) BackColor = Parent.BackColor; Invalidate(); }
        protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); if (Parent != null) BackColor = Parent.BackColor; }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Checked = !Checked; base.OnMouseDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle track = new Rectangle(1, (Height - 22) / 2, Width - 2, 22);
            Color tc = _checked ? (_hover ? p.AccentHover : p.Accent) : (Theme.IsDark ? Color.FromArgb(54, 66, 86) : Color.FromArgb(200, 209, 223));
            using (GraphicsPath gp = Theme.RoundRect(track, 11))
            using (SolidBrush b = new SolidBrush(tc))
                g.FillPath(b, gp);
            int kd = 18;
            int kx = _checked ? Width - kd - 2 : 2;
            int ky = (Height - kd) / 2;
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(sb, kx, ky + 1, kd, kd);
            using (SolidBrush kb = new SolidBrush(Color.White))
                g.FillEllipse(kb, kx, ky, kd, kd);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    public enum LabelRole { Normal, Muted, Accent, Title, Small }

    public class UiLabel : Label
    {
        LabelRole _role;
        public UiLabel(LabelRole role)
        {
            _role = role;
            AutoSize = true;
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.2f);
            Apply();
            Theme.Changed += OnTheme;
        }

        void OnTheme(object s, EventArgs e) { Apply(); }
        void Apply()
        {
            Palette p = Theme.P;
            if (_role == LabelRole.Muted) { ForeColor = p.Muted; }
            else if (_role == LabelRole.Accent) { ForeColor = p.Accent; }
            else if (_role == LabelRole.Title) { ForeColor = p.Text; Font = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold); }
            else if (_role == LabelRole.Small) { ForeColor = p.Muted; Font = new Font("Microsoft YaHei UI", 8.2f); }
            else { ForeColor = p.Text; }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    public enum PanelRole { Bg, Card, Sidebar, Input }

    public class RoundedPanel : Panel
    {
        PanelRole _role;
        int _radius;
        bool _border;

        public RoundedPanel(PanelRole role, int radius, bool border)
        {
            _role = role;
            _radius = radius;
            _border = border;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = ColorFor(role);
            Theme.Changed += OnTheme;
            Resize += OnResizeEvt;
        }

        void OnResizeEvt(object s, EventArgs e) { UpdateRegion(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateRegion(); }

        void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath gp = Theme.RoundRect(new Rectangle(0, 0, Width, Height), _radius))
            {
                Region old = Region;
                Region = new Region(gp);
                if (old != null) old.Dispose();
            }
        }

        Color ColorFor(PanelRole r)
        {
            Palette p = Theme.P;
            if (r == PanelRole.Card) return p.Card;
            if (r == PanelRole.Sidebar) return p.Sidebar;
            if (r == PanelRole.Input) return p.InputBg;
            return p.Bg;
        }

        void OnTheme(object s, EventArgs e)
        {
            BackColor = ColorFor(_role);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_border)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawRound(e.Graphics, Theme.P.CardBorder, new Rectangle(0, 0, Width - 1, Height - 1), _radius, 1f);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    /// <summary>自绘下拉选择框：风格统一，支持深浅主题。</summary>
    public class UiCombo : Control
    {
        public List<string> Items = new List<string>();
        int _selectedIndex = -1;
        bool _hover;
        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value < -1 || value >= Items.Count) value = -1;
                if (_selectedIndex == value) return;
                _selectedIndex = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedText
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < Items.Count) ? Items[_selectedIndex] : ""; }
        }

        public UiCombo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(120, 34);
            Font = new Font("Microsoft YaHei UI", 9.2f);
            Cursor = Cursors.Hand;
            TabStop = false;
            BackColor = Theme.P.Bg;
            Theme.Changed += OnTheme;
        }

        void OnTheme(object s, EventArgs e) { Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) ShowDropdown();
            base.OnMouseDown(e);
        }

        void ShowDropdown()
        {
            if (Items.Count == 0) return;
            Palette p = Theme.P;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = p.Card;
            menu.ForeColor = p.Text;
            menu.ShowImageMargin = false;
            menu.Font = Font;
            menu.Padding = new Padding(4, 4, 4, 4);
            int w = Width;
            for (int i = 0; i < Items.Count; i++)
            {
                int idx = i;
                ToolStripMenuItem mi = new ToolStripMenuItem(Items[i]);
                mi.AutoSize = false;
                mi.Width = w - 8;
                mi.Height = 30;
                mi.BackColor = p.Card;
                mi.ForeColor = i == _selectedIndex ? p.Accent : p.Text;
                mi.Font = new Font(Font, i == _selectedIndex ? FontStyle.Bold : FontStyle.Regular);
                mi.Click += delegate { SelectedIndex = idx; };
                menu.Items.Add(mi);
            }
            menu.MinimumSize = new Size(w, 0);
            menu.Closed += delegate
            {
                try { BeginInvoke(new Action(delegate { if (!menu.IsDisposed) menu.Dispose(); })); }
                catch { }
            };
            menu.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : p.Bg;
            g.Clear(parentBg);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, p.InputBg, r, 9);
            Theme.DrawRound(g, _hover ? p.Accent : p.InputBorder, r, 9, 1f);
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                using (SolidBrush b = new SolidBrush(_selectedIndex >= 0 ? p.Text : p.Muted))
                    g.DrawString(SelectedText, Font, b, new RectangleF(12, 0, Width - 38, Height), sf);
            }
            // 下拉箭头
            float cx = Width - 18;
            float cy = Height / 2f - 1;
            PointF[] tri = { new PointF(cx - 4.5f, cy - 2f), new PointF(cx + 4.5f, cy - 2f), new PointF(cx, cy + 3.5f) };
            using (SolidBrush b = new SolidBrush(p.Muted)) g.FillPolygon(b, tri);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            base.Dispose(disposing);
        }
    }

    /// <summary>壁纸卡片：缩略图 + 标题 + 收藏星标 + 悬停“设为壁纸”。</summary>
    public class WallCard : Control
    {
        Bitmap _thumb;
        string _imagePath = "";
        string _title = "";
        string _subtitle = "";
        bool _favorite, _isCurrent, _allowFavorite = true, _hover, _overStar, _overSet;
        public object TagData;

        public event EventHandler SetRequested;
        public event EventHandler FavoriteRequested;
        public event EventHandler<Point> MenuRequested;

        public string ImagePath { get { return _imagePath; } set { _imagePath = value; } }
        public string Title { get { return _title; } set { _title = value; Invalidate(); } }
        public string Subtitle { get { return _subtitle; } set { _subtitle = value; Invalidate(); } }
        public bool Favorite
        {
            get { return _favorite; }
            set { if (_favorite != value) { _favorite = value; Invalidate(); } }
        }
        public bool IsCurrent
        {
            get { return _isCurrent; }
            set { if (_isCurrent != value) { _isCurrent = value; Invalidate(); } }
        }
        public bool AllowFavorite
        {
            get { return _allowFavorite; }
            set { _allowFavorite = value; Invalidate(); }
        }
        public bool HasThumb { get { return _thumb != null; } }

        public WallCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(200, 166);
            Margin = new Padding(0, 0, 10, 12);
            Font = new Font("Microsoft YaHei UI", 9.2f);
            TabStop = false;
            Theme.Changed += OnTheme;
            BackColor = Theme.P.Bg;
        }

        public void SetThumbnail(Bitmap bmp)
        {
            Bitmap old = _thumb;
            _thumb = bmp;
            if (old != null && !ReferenceEquals(old, bmp)) old.Dispose();
            Invalidate();
        }

        void OnTheme(object s, EventArgs e)
        {
            if (Parent != null) BackColor = Parent.BackColor;
            Invalidate();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (Parent != null) BackColor = Parent.BackColor;
        }

        Rectangle StarRect() { return new Rectangle(Width - 36, 11, 26, 26); }
        Rectangle ThumbRect() { return new Rectangle(5, 5, Width - 10, 112); }
        Rectangle SetRect() { Rectangle t = ThumbRect(); return new Rectangle(t.X + (t.Width - 96) / 2, t.Y + (t.Height - 30) / 2, 96, 30); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _overStar = false; _overSet = false; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool os = _allowFavorite && StarRect().Contains(e.Location);
            bool op = _hover && SetRect().Contains(e.Location);
            if (os != _overStar || op != _overSet)
            {
                _overStar = os;
                _overSet = op;
                Cursor = (os || op) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_allowFavorite && StarRect().Contains(e.Location))
                {
                    if (FavoriteRequested != null) FavoriteRequested(this, EventArgs.Empty);
                    return;
                }
                if (SetRect().Contains(e.Location))
                {
                    if (SetRequested != null) SetRequested(this, EventArgs.Empty);
                    return;
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                if (MenuRequested != null) MenuRequested(this, e.Location);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !StarRect().Contains(e.Location))
            {
                if (SetRequested != null) SetRequested(this, EventArgs.Empty);
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            Rectangle all = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, _hover ? p.CardHover : p.Card, all, 12);
            Theme.DrawRound(g, _isCurrent ? p.Accent : p.CardBorder, all, 12, _isCurrent ? 1.5f : 1f);

            Rectangle tr = ThumbRect();
            using (GraphicsPath clip = Theme.RoundRect(tr, 9))
            {
                GraphicsState state = g.Save();
                g.SetClip(clip);
                if (_thumb != null)
                {
                    DrawCover(g, _thumb, tr);
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(p.BtnSoft)) g.FillRectangle(b, tr);
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        using (SolidBrush tb = new SolidBrush(p.Muted))
                            g.DrawString("加载中…", new Font("Microsoft YaHei UI", 8.5f), tb, tr, sf);
                    }
                }
                if (_hover)
                {
                    using (SolidBrush ov = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillRectangle(ov, tr);
                    Rectangle sr = SetRect();
                    Theme.FillRound(g, _overSet ? p.AccentHover : p.Accent, sr, 15);
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        using (SolidBrush tb = new SolidBrush(Color.White))
                            g.DrawString("设为壁纸", new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold), tb, sr, sf);
                    }
                }
                if (_isCurrent)
                {
                    Rectangle badge = new Rectangle(tr.X + 8, tr.Y + 8, 44, 20);
                    Theme.FillRound(g, p.Accent, badge, 10);
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        using (SolidBrush tb = new SolidBrush(Color.White))
                            g.DrawString("当前", new Font("Microsoft YaHei UI", 7.8f, FontStyle.Bold), tb, badge, sf);
                    }
                }
                g.Restore(state);
            }

            if (_allowFavorite)
            {
                Rectangle sr = StarRect();
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(165, 8, 12, 20)))
                    g.FillEllipse(sb, sr);
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (Font starFont = new Font("Segoe UI Symbol", 12.5f))
                    using (SolidBrush tb = new SolidBrush(_favorite ? Color.FromArgb(255, 209, 102) : Color.FromArgb(235, 240, 250)))
                        g.DrawString(_favorite ? "★" : "☆", starFont, tb, new RectangleF(sr.X, sr.Y - 1, sr.Width, sr.Height), sf);
                }
            }

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (StringFormat sf = new StringFormat())
            {
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.LineAlignment = StringAlignment.Center;
                using (Font tf = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(p.Text))
                    g.DrawString(_title, tf, tb, new RectangleF(9, 120, Width - 18, 22), sf);
                using (Font sf2 = new Font("Microsoft YaHei UI", 8f))
                using (SolidBrush sb = new SolidBrush(p.Muted))
                    g.DrawString(_subtitle, sf2, sb, new RectangleF(9, 141, Width - 18, 18), sf);
            }
        }

        void DrawCover(Graphics g, Image img, Rectangle dest)
        {
            float sx = (float)dest.Width / img.Width;
            float sy = (float)dest.Height / img.Height;
            float s = Math.Max(sx, sy);
            int sw = (int)(dest.Width / s);
            int sh = (int)(dest.Height / s);
            int ox = (img.Width - sw) / 2;
            int oy = (img.Height - sh) / 2;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(img, new Rectangle(dest.X, dest.Y, dest.Width, dest.Height),
                    ox, oy, Math.Max(1, sw), Math.Max(1, sh), GraphicsUnit.Pixel, ia);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            if (disposing && _thumb != null) { _thumb.Dispose(); _thumb = null; }
            base.Dispose(disposing);
        }
    }

    }