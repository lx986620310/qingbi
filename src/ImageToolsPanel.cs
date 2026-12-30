using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace QingBi
{
    /// <summary>图片预览 / 涂抹水印区域画布。</summary>
    public class ImageCanvas : Control
    {
        Bitmap _image;
        Bitmap _mask;
        bool _hasMask;
        bool _viewingOriginal;
        bool _paintingEnabled;
        bool _down;
        Point _hover;
        PointF _lastImg;
        float _zoom = 1f;
        Rectangle _imgRect;
        int _brushScreen = 22;
        public event EventHandler MaskChanged;

        public ImageCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.P.Card;
            TabStop = false;
            Theme.Changed += OnTheme;
        }

        public int BrushScreenSize
        {
            get { return _brushScreen; }
            set { _brushScreen = Math.Max(4, value); Invalidate(); }
        }

        public bool HasMask { get { return _hasMask && _mask != null; } }
        public bool ViewingOriginal { get { return _viewingOriginal; } }

        public void SetImage(Bitmap bmp)
        {
            _image = bmp;
            _down = false;
            Invalidate();
        }

        public void SetViewingOriginal(bool v)
        {
            _viewingOriginal = v;
            _down = false;
            Invalidate();
        }

        public void SetPaintingEnabled(bool v)
        {
            _paintingEnabled = v;
            Cursor = v ? Cursors.Cross : Cursors.Default;
            Invalidate();
        }

        public void ClearMask()
        {
            if (_mask != null)
            {
                using (Graphics g = Graphics.FromImage(_mask))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.Clear(Color.Transparent);
                }
            }
            _hasMask = false;
            _down = false;
            Invalidate();
        }

        public Bitmap CloneMask()
        {
            if (_mask == null || !_hasMask) return null;
            return _mask.Clone(new Rectangle(0, 0, _mask.Width, _mask.Height), PixelFormat.Format32bppArgb);
        }

        void OnTheme(object s, EventArgs e)
        {
            if (Parent != null) BackColor = Parent.BackColor;
            Invalidate();
        }

        void EnsureMask()
        {
            if (_image == null) return;
            if (_mask != null && _mask.Width == _image.Width && _mask.Height == _image.Height) return;
            if (_mask != null) { _mask.Dispose(); _mask = null; }
            _mask = new Bitmap(_image.Width, _image.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(_mask))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.Clear(Color.Transparent);
            }
            _hasMask = false;
        }

        void ComputeRect()
        {
            if (_image == null || Width <= 16 || Height <= 16) { _imgRect = Rectangle.Empty; _zoom = 1f; return; }
            int aw = Width - 20, ah = Height - 20;
            float s = Math.Min((float)aw / _image.Width, (float)ah / _image.Height);
            if (s <= 0) s = 0.01f;
            int dw = Math.Max(1, (int)Math.Round(_image.Width * s));
            int dh = Math.Max(1, (int)Math.Round(_image.Height * s));
            _zoom = (float)dw / _image.Width;
            _imgRect = new Rectangle((Width - dw) / 2, (Height - dh) / 2, dw, dh);
        }

        bool TryImagePoint(Point client, out PointF p)
        {
            p = PointF.Empty;
            if (_imgRect.IsEmpty) return false;
            if (!_imgRect.Contains(client)) return false;
            float ix = (client.X - _imgRect.X) / _zoom;
            float iy = (client.Y - _imgRect.Y) / _zoom;
            if (ix < 0 || iy < 0 || ix >= _image.Width || iy >= _image.Height) return false;
            p = new PointF(ix, iy);
            return true;
        }

        void DrawStroke(PointF a, PointF b)
        {
            if (_mask == null) return;
            using (Graphics g = Graphics.FromImage(_mask))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float wImage = Math.Max(2f, _brushScreen / Math.Max(0.01f, _zoom));
                using (Pen pen = new Pen(Color.FromArgb(150, 255, 64, 104), wImage))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLine(pen, a, b);
                }
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(150, 255, 64, 104)))
                {
                    float r = wImage / 2f;
                    g.FillEllipse(sb, b.X - r, b.Y - r, wImage, wImage);
                }
            }
            bool was = _hasMask;
            _hasMask = true;
            if (!was && MaskChanged != null) MaskChanged(this, EventArgs.Empty);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (_paintingEnabled && !_viewingOriginal) Cursor = Cursors.Cross;
            base.OnMouseEnter(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            _hover = e.Location;
            if (_down && _paintingEnabled && !_viewingOriginal && _image != null)
            {
                PointF p;
                if (TryImagePoint(e.Location, out p))
                {
                    DrawStroke(_lastImg, p);
                    _lastImg = p;
                }
            }
            if (_paintingEnabled && !_viewingOriginal) Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _paintingEnabled && !_viewingOriginal && _image != null)
            {
                PointF p;
                if (TryImagePoint(e.Location, out p))
                {
                    EnsureMask();
                    _down = true;
                    _lastImg = p;
                    DrawStroke(p, p);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_down)
            {
                _down = false;
                if (MaskChanged != null) MaskChanged(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = new Point(-999, -999);
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : Theme.P.Card;
            g.Clear(parentBg);

            Rectangle stage = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath sp = Theme.RoundRect(stage, 12))
            using (SolidBrush sb = new SolidBrush(Theme.IsDark ? Color.FromArgb(12, 16, 23) : Color.FromArgb(21, 26, 36)))
                g.FillPath(sb, sp);
            Theme.DrawRound(g, Theme.P.CardBorder, stage, 12, 1f);

            if (_image == null)
            {
                Rectangle inner = new Rectangle(26, 26, Math.Max(10, Width - 53), Math.Max(10, Height - 53));
                Theme.DrawRound(g, Theme.P.InputBorder, inner, 12, 1.4f);
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    string msg = "把图片拖到这里，或点击右侧「选择图片」\r\n\r\n支持 JPG / PNG / BMP / GIF\r\n去水印 · AI 高清修复到 4K";
                    using (SolidBrush tb = new SolidBrush(Color.FromArgb(185, 196, 212)))
                    using (Font f = new Font("Microsoft YaHei UI", 10.5f))
                        g.DrawString(msg, f, tb, inner, sf);
                }
                return;
            }

            ComputeRect();
            using (GraphicsPath clip = Theme.RoundRect(_imgRect, 8))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(_image, new Rectangle(_imgRect.X, _imgRect.Y, _imgRect.Width, _imgRect.Height), 0, 0, _image.Width, _image.Height, GraphicsUnit.Pixel, ia);
                    if (_hasMask && _mask != null && !_viewingOriginal)
                        g.DrawImage(_mask, new Rectangle(_imgRect.X, _imgRect.Y, _imgRect.Width, _imgRect.Height), 0, 0, _mask.Width, _mask.Height, GraphicsUnit.Pixel, ia);
                }
                g.Restore(st);
            }

            if (_viewingOriginal)
            {
                Rectangle badge = new Rectangle(_imgRect.X + 10, _imgRect.Y + 10, 62, 24);
                using (GraphicsPath bp = Theme.RoundRect(badge, 12))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 15, 19, 27)))
                    g.FillPath(b, bp);
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (Font f = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold))
                    using (SolidBrush tb = new SolidBrush(Color.White))
                        g.DrawString("原图", f, tb, badge, sf);
                }
            }

            if (_paintingEnabled && !_viewingOriginal && _image != null && ClientRectangle.Contains(_hover))
            {
                int d = Math.Max(6, _brushScreen);
                using (Pen p1 = new Pen(Color.FromArgb(235, 255, 255, 255), 2f))
                    g.DrawEllipse(p1, _hover.X - d / 2f, _hover.Y - d / 2f, d, d);
                using (Pen p2 = new Pen(Color.FromArgb(235, 255, 64, 104), 1.4f))
                    g.DrawEllipse(p2, _hover.X - d / 2f - 1, _hover.Y - d / 2f - 1, d + 2, d + 2);
            }
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            if (disposing && _mask != null) { _mask.Dispose(); _mask = null; }
            base.Dispose(disposing);
        }
    }

    /// <summary>图片工具面板：上传图片、涂抹去水印、AI 超分到 4K、保存 / 设为壁纸。</summary>
    public class ImageToolsPanel : UserControl
    {
        RoundedPanel canvasCard, sideCard;
        ImageCanvas canvas;
        UiLabel lblImageInfo, lblFile, lblStatus, lblBrush;
        UiButton btnOpen, btnRemove, btnClearMask, btnAiFix, btnSave, btnWallpaper, btnCompare, btnUndo;
        UiButton btnBrushS, btnBrushM, btnBrushL;
        UiCombo cmbTarget;

        Bitmap _original;
        Bitmap _current;
        List<Bitmap> _undo = new List<Bitmap>();
        string _sourceName = "";
        string _sourcePath = "";
        bool _busy;
        bool _viewingOriginal;
        bool _suppressTarget;
        int _lastPct = -1;

        public event Action<Bitmap, string> SetWallpaperRequested;

        public bool HasImage { get { return _current != null; } }

        public ImageToolsPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.P.Bg;
            Theme.Changed += OnTheme;

            canvasCard = new RoundedPanel(PanelRole.Card, 14, true);
            Controls.Add(canvasCard);

            canvas = new ImageCanvas();
            canvas.MaskChanged += delegate
            {
                if (!_busy && HasImage)
                {
                    if (_viewingOriginal) ToggleCompare();
                    if (canvas.HasMask) SetStatus("已涂抹水印区域，点击「去除水印」");
                    UpdateButtons();
                }
            };
            canvasCard.Controls.Add(canvas);

            lblImageInfo = new UiLabel(LabelRole.Small);
            lblImageInfo.AutoSize = false;
            lblImageInfo.AutoEllipsis = true;
            lblImageInfo.Text = "未选择图片";
            canvasCard.Controls.Add(lblImageInfo);

            sideCard = new RoundedPanel(PanelRole.Card, 14, true);
            Controls.Add(sideCard);

            int x = 18, w = 256;
            AddSection("上传图片", x, 10);

            btnOpen = new UiButton();
            btnOpen.Kind = UiButtonKind.Primary;
            btnOpen.Text = "＋ 选择图片";
            btnOpen.Size = new Size(w, 34);
            btnOpen.Location = new Point(x, 34);
            btnOpen.Click += delegate { PickImage(); };
            sideCard.Controls.Add(btnOpen);

            lblFile = new UiLabel(LabelRole.Muted);
            lblFile.AutoSize = false;
            lblFile.AutoEllipsis = true;
            lblFile.Text = "未选择图片";
            lblFile.Font = new Font("Microsoft YaHei UI", 8.4f);
            lblFile.Location = new Point(x, 72);
            lblFile.Size = new Size(w, 18);
            sideCard.Controls.Add(lblFile);

            AddDivider(x, w, 98);
            AddSection("去水印", x, 105);

            lblStatus = null;
            UiLabel tip = new UiLabel(LabelRole.Muted);
            tip.AutoSize = false;
            tip.Text = "用鼠标在图片上涂抹水印区域，\r\n再点下方按钮自动修补背景。";
            tip.Font = new Font("Microsoft YaHei UI", 8.4f);
            tip.Location = new Point(x, 127);
            tip.Size = new Size(w, 32);
            sideCard.Controls.Add(tip);

            lblBrush = new UiLabel(LabelRole.Muted);
            lblBrush.Text = "画笔";
            lblBrush.Font = new Font("Microsoft YaHei UI", 8.4f);
            lblBrush.Location = new Point(x, 169);
            sideCard.Controls.Add(lblBrush);

            btnBrushS = MakeSmallButton("细", x + 42, 163, 52, 28);
            btnBrushM = MakeSmallButton("中", x + 98, 163, 52, 28);
            btnBrushL = MakeSmallButton("粗", x + 154, 163, 52, 28);
            btnBrushS.Click += delegate { SetBrush(12, btnBrushS); };
            btnBrushM.Click += delegate { SetBrush(24, btnBrushM); };
            btnBrushL.Click += delegate { SetBrush(40, btnBrushL); };

            btnRemove = new UiButton();
            btnRemove.Kind = UiButtonKind.Primary;
            btnRemove.Text = "✂ 去除水印";
            btnRemove.Size = new Size(160, 34);
            btnRemove.Location = new Point(x, 197);
            btnRemove.Click += delegate { RemoveWatermark(); };
            sideCard.Controls.Add(btnRemove);

            btnClearMask = new UiButton();
            btnClearMask.Kind = UiButtonKind.Ghost;
            btnClearMask.Text = "清除涂抹";
            btnClearMask.Size = new Size(88, 34);
            btnClearMask.Location = new Point(x + 168, 197);
            btnClearMask.Click += delegate { canvas.ClearMask(); SetStatus("已清除涂抹"); UpdateButtons(); };
            sideCard.Controls.Add(btnClearMask);

            AddDivider(x, w, 243);
            AddSection("AI 高清修复", x, 250);

            cmbTarget = new UiCombo();
            cmbTarget.Items.Add("4K 超清 · 长边 3840");
            cmbTarget.Items.Add("2K 高清 · 长边 2560");
            cmbTarget.Items.Add("1080P · 长边 1920");
            cmbTarget.Items.Add("高清放大 2 倍");
            cmbTarget.Location = new Point(x, 274);
            cmbTarget.Size = new Size(w, 34);
            cmbTarget.SelectedIndexChanged += delegate
            {
                if (_suppressTarget) return;
                UpdateAiButtonText();
            };
            sideCard.Controls.Add(cmbTarget);

            btnAiFix = new UiButton();
            btnAiFix.Kind = UiButtonKind.Primary;
            btnAiFix.Text = "✦ AI 修复到 4K";
            btnAiFix.Size = new Size(w, 36);
            btnAiFix.Location = new Point(x, 314);
            btnAiFix.Click += delegate { RunAiFix(); };
            sideCard.Controls.Add(btnAiFix);

            UiLabel aiTip = new UiLabel(LabelRole.Muted);
            aiTip.AutoSize = false;
            aiTip.Text = "本地超分 + 细节锐化 + 色彩增强\r\n不联网、不上传图片，保护隐私";
            aiTip.Font = new Font("Microsoft YaHei UI", 8.2f);
            aiTip.Location = new Point(x, 355);
            aiTip.Size = new Size(w, 30);
            sideCard.Controls.Add(aiTip);

            AddDivider(x, w, 391);

            lblStatus = new UiLabel(LabelRole.Muted);
            lblStatus.AutoSize = false;
            lblStatus.AutoEllipsis = true;
            lblStatus.Text = "请选择一张图片开始";
            lblStatus.Font = new Font("Microsoft YaHei UI", 8.4f);
            lblStatus.Location = new Point(x, 399);
            lblStatus.Size = new Size(w, 36);
            sideCard.Controls.Add(lblStatus);

            btnSave = new UiButton();
            btnSave.Kind = UiButtonKind.Soft;
            btnSave.Text = "保存图片";
            btnSave.Size = new Size(123, 34);
            btnSave.Location = new Point(x, 440);
            btnSave.Click += delegate { SaveImageDialog(); };
            sideCard.Controls.Add(btnSave);

            btnWallpaper = new UiButton();
            btnWallpaper.Kind = UiButtonKind.Soft;
            btnWallpaper.Text = "设为壁纸";
            btnWallpaper.Size = new Size(123, 34);
            btnWallpaper.Location = new Point(x + 133, 440);
            btnWallpaper.Click += delegate { ApplyWallpaper(); };
            sideCard.Controls.Add(btnWallpaper);

            btnCompare = new UiButton();
            btnCompare.Kind = UiButtonKind.Ghost;
            btnCompare.Text = "查看原图";
            btnCompare.Size = new Size(123, 30);
            btnCompare.Location = new Point(x, 480);
            btnCompare.Click += delegate { ToggleCompare(); };
            sideCard.Controls.Add(btnCompare);

            btnUndo = new UiButton();
            btnUndo.Kind = UiButtonKind.Ghost;
            btnUndo.Text = "↶ 撤销上一步";
            btnUndo.Size = new Size(123, 30);
            btnUndo.Location = new Point(x + 133, 480);
            btnUndo.Click += delegate { Undo(); };
            sideCard.Controls.Add(btnUndo);

            _suppressTarget = true;
            cmbTarget.SelectedIndex = 0;
            _suppressTarget = false;
            SetBrush(24, btnBrushM);
            UpdateButtons();
        }

        void OnTheme(object s, EventArgs e)
        {
            BackColor = Theme.P.Bg;
            UpdateDividerColors();
            Invalidate(true);
        }

        UiButton MakeSmallButton(string text, int x, int y, int w, int h)
        {
            UiButton b = new UiButton();
            b.Text = text;
            b.Size = new Size(w, h);
            b.Location = new Point(x, y);
            b.Font = new Font("Microsoft YaHei UI", 8.6f);
            sideCard.Controls.Add(b);
            return b;
        }

        UiLabel AddSection(string text, int x, int y)
        {
            UiLabel l = new UiLabel(LabelRole.Normal);
            l.Text = text;
            l.Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold);
            l.Location = new Point(x, y);
            sideCard.Controls.Add(l);
            return l;
        }

        void AddDivider(int x, int w, int y)
        {
            Panel p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, 1);
            p.BackColor = Theme.P.Divider;
            p.Tag = "divider";
            sideCard.Controls.Add(p);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        void LayoutChildren()
        {
            if (canvasCard == null || sideCard == null) return;
            int sideW = 292;
            int gap = 14;
            int cw = Math.Max(200, Width - sideW - gap);
            int h = Math.Max(120, Height);
            canvasCard.Bounds = new Rectangle(0, 0, cw, h);
            sideCard.Bounds = new Rectangle(cw + gap, 0, sideW, h);
            canvas.Bounds = new Rectangle(10, 10, Math.Max(40, cw - 20), Math.Max(40, h - 50));
            lblImageInfo.Location = new Point(18, h - 34);
            lblImageInfo.Size = new Size(Math.Max(60, cw - 36), 22);
        }

        void UpdateDividerColors()
        {
            // 分隔线随主题刷新
            foreach (Control c in sideCard.Controls)
            {
                if (c.Tag as string == "divider") c.BackColor = Theme.P.Divider;
            }
        }

        void UpdateAiButtonText()
        {
            if (btnAiFix == null || cmbTarget == null) return;
            switch (cmbTarget.SelectedIndex)
            {
                case 1: btnAiFix.Text = "✦ AI 修复到 2K"; break;
                case 2: btnAiFix.Text = "✦ AI 修复到 1080P"; break;
                case 3: btnAiFix.Text = "✦ AI 修复放大 2 倍"; break;
                default: btnAiFix.Text = "✦ AI 修复到 4K"; break;
            }
        }

        void SetBrush(int px, UiButton active)
        {
            if (canvas == null) return;
            canvas.BrushScreenSize = px;
            UiButton[] all = { btnBrushS, btnBrushM, btnBrushL };
            foreach (UiButton b in all)
            {
                if (b == null) continue;
                b.Kind = (b == active) ? UiButtonKind.Primary : UiButtonKind.Soft;
                b.Invalidate();
            }
            if (lblBrush != null)
            {
                string name = active == btnBrushS ? "细" : (active == btnBrushL ? "粗" : "中");
                lblBrush.Text = "画笔";
                if (HasImage && !_busy) SetStatus("画笔：" + name + "，涂抹水印区域");
            }
        }

        void SetStatus(string text)
        {
            if (lblStatus != null) lblStatus.Text = text ?? "";
        }

        void UpdateButtons()
        {
            bool has = _current != null;
            if (btnOpen != null) btnOpen.Enabled = !_busy;
            if (btnRemove != null) btnRemove.Enabled = !_busy && has && canvas.HasMask;
            if (btnClearMask != null) btnClearMask.Enabled = !_busy && has && canvas.HasMask;
            if (btnBrushS != null) btnBrushS.Enabled = !_busy && has;
            if (btnBrushM != null) btnBrushM.Enabled = !_busy && has;
            if (btnBrushL != null) btnBrushL.Enabled = !_busy && has;
            if (btnAiFix != null) btnAiFix.Enabled = !_busy && has;
            if (btnSave != null) btnSave.Enabled = !_busy && has;
            if (btnWallpaper != null) btnWallpaper.Enabled = !_busy && has;
            if (btnCompare != null) btnCompare.Enabled = !_busy && has && _undo.Count > 0;
            if (btnUndo != null) btnUndo.Enabled = !_busy && _undo.Count > 0;
            if (cmbTarget != null) cmbTarget.Enabled = !_busy && has;
            if (canvas != null) canvas.SetPaintingEnabled(!_busy && has && !_viewingOriginal);
        }

        void UpdateInfo()
        {
            if (_current == null)
            {
                lblFile.Text = "未选择图片";
                lblImageInfo.Text = "未选择图片";
                return;
            }
            lblFile.Text = _sourceName;
            if (_original != null && (_original.Width != _current.Width || _original.Height != _current.Height))
                lblImageInfo.Text = string.Format("原图 {0}×{1}  →  当前 {2}×{3} 像素", _original.Width, _original.Height, _current.Width, _current.Height);
            else
                lblImageInfo.Text = string.Format("{0}×{1} 像素  ·  {2} 张撤销记录", _current.Width, _current.Height, _undo.Count);
        }

        public void LoadFile(string path)
        {
            if (_busy) return;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                SetStatus("文件不存在");
                return;
            }
            try
            {
                Bitmap loaded = ImageToolsCore.LoadImage(path);
                long px = (long)loaded.Width * loaded.Height;
                if (px > 50000000)
                {
                    loaded.Dispose();
                    SetStatus("图片超过 5000 万像素，请换一张小一些的图片");
                    return;
                }
                Bitmap cur = ImageToolsCore.CloneBitmap(loaded);
                ClearBitmaps();
                _original = loaded;
                _current = cur;
                _sourcePath = path;
                _sourceName = Path.GetFileNameWithoutExtension(path);
                _viewingOriginal = false;
                canvas.SetViewingOriginal(false);
                canvas.SetImage(_current);
                canvas.ClearMask();
                btnCompare.Text = "查看原图";
                UpdateInfo();
                SetStatus(string.Format("已载入 {0}×{1}", _current.Width, _current.Height));
                UpdateButtons();
            }
            catch (Exception ex)
            {
                SetStatus("无法打开图片：" + ex.Message);
            }
        }

        void PickImage()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择要处理的图片";
                dlg.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";
                dlg.CheckFileExists = true;
                if (!string.IsNullOrEmpty(_sourcePath) && File.Exists(_sourcePath)) dlg.InitialDirectory = Path.GetDirectoryName(_sourcePath);
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadFile(dlg.FileName);
            }
        }

        void ClearBitmaps()
        {
            if (_current != null) { _current.Dispose(); _current = null; }
            if (_original != null) { _original.Dispose(); _original = null; }
            foreach (Bitmap b in _undo) b.Dispose();
            _undo.Clear();
            if (canvas != null) canvas.ClearMask();
        }

        void PushUndo(Bitmap old)
        {
            if (old == null) return;
            _undo.Add(old);
            while (_undo.Count > 6)
            {
                _undo[0].Dispose();
                _undo.RemoveAt(0);
            }
        }

        void Undo()
        {
            if (_busy || _undo.Count == 0) return;
            if (_viewingOriginal) ToggleCompare();
            Bitmap old = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            if (_current != null) _current.Dispose();
            _current = old;
            canvas.ClearMask();
            canvas.SetImage(_current);
            UpdateInfo();
            SetStatus("已撤销上一步");
            UpdateButtons();
        }

        void ToggleCompare()
        {
            if (_busy || _current == null) return;
            if (_undo.Count == 0 && !_viewingOriginal) return;
            _viewingOriginal = !_viewingOriginal;
            if (_viewingOriginal)
            {
                canvas.ClearMask();
                canvas.SetImage(_original);
            }
            else
            {
                canvas.SetImage(_current);
            }
            canvas.SetViewingOriginal(_viewingOriginal);
            btnCompare.Text = _viewingOriginal ? "查看效果" : "查看原图";
            SetStatus(_viewingOriginal ? "正在查看原图，再次点击返回修复效果" : "已返回当前效果");
            UpdateButtons();
            canvas.SetPaintingEnabled(!_busy && _current != null && !_viewingOriginal);
        }

        void RemoveWatermark()
        {
            if (_busy || _current == null) return;
            if (!canvas.HasMask)
            {
                SetStatus("请先用鼠标涂抹水印区域");
                return;
            }
            if (_viewingOriginal) ToggleCompare();
            Bitmap maskCopy = canvas.CloneMask();
            Bitmap srcCopy = ImageToolsCore.CloneBitmap(_current);
            RunTask("正在智能去除水印", delegate(Action<int> prog)
            {
                try { return ImageToolsCore.Inpaint(srcCopy, maskCopy, prog); }
                finally { if (maskCopy != null) maskCopy.Dispose(); }
            }, delegate(Bitmap res)
            {
                PushUndo(_current);
                _current = res;
                canvas.ClearMask();
                canvas.SetImage(_current);
                UpdateInfo();
                SetStatus("水印已去除 · 可继续涂抹或撤销上一步");
                UpdateButtons();
            }, srcCopy);
        }

        void RunAiFix()
        {
            if (_busy || _current == null) return;
            if (_viewingOriginal) ToggleCompare();
            int idx = cmbTarget.SelectedIndex;
            int srcW = _current.Width, srcH = _current.Height;
            int dstW, dstH;
            string label, title;
            if (idx == 3)
            {
                int maxDim = Math.Max(srcW, srcH);
                double s = 2.0;
                if (maxDim * s > 7680) s = 7680.0 / maxDim;
                if (s < 1.0) s = 1.0;
                dstW = Math.Max(1, (int)Math.Round(srcW * s));
                dstH = Math.Max(1, (int)Math.Round(srcH * s));
                label = "2 倍高清";
                title = "正在 AI 放大到 2 倍";
            }
            else
            {
                int target = idx == 1 ? 2560 : (idx == 2 ? 1920 : 3840);
                label = idx == 1 ? "2K" : (idx == 2 ? "1080P" : "4K");
                double scale;
                int maxDim = Math.Max(srcW, srcH);
                if (maxDim >= target) scale = 1.0;
                else scale = (double)target / maxDim;
                dstW = Math.Max(1, (int)Math.Round(srcW * scale));
                dstH = Math.Max(1, (int)Math.Round(srcH * scale));
                title = "正在 AI 修复到 " + label;
            }
            if ((long)dstW * dstH > 40000000)
            {
                SetStatus("目标尺寸过大，请选择较小的修复目标");
                return;
            }
            if (dstW == srcW && dstH == srcH) title = "图片已达 " + label + "，正在高清增强";
            Bitmap srcCopy = ImageToolsCore.CloneBitmap(_current);
            RunTask(title, delegate(Action<int> prog)
            {
                return ImageToolsCore.UpscaleAndEnhance(srcCopy, dstW, dstH, prog);
            }, delegate(Bitmap res)
            {
                PushUndo(_current);
                _current = res;
                canvas.ClearMask();
                canvas.SetImage(_current);
                UpdateInfo();
                SetStatus(string.Format("已修复到 {0}（{1}×{2}）", label, res.Width, res.Height));
                UpdateButtons();
            }, srcCopy);
        }

        void RunTask(string title, Func<Action<int>, Bitmap> work, Action<Bitmap> onDone, Bitmap srcCopy)
        {
            if (_busy) return;
            _busy = true;
            _lastPct = -1;
            SetStatus(title + " 0%");
            UpdateButtons();
            canvas.SetPaintingEnabled(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap res = null;
                string err = null;
                try
                {
                    res = work(delegate(int p)
                    {
                        int q = p;
                        if (q < 0) q = 0;
                        if (q > 100) q = 100;
                        if (q != _lastPct)
                        {
                            _lastPct = q;
                            if (!IsDisposed && IsHandleCreated)
                            {
                                try { BeginInvoke(new Action(delegate { if (!IsDisposed) SetStatus(title + " " + q + "%"); })); }
                                catch { }
                            }
                        }
                    });
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    if (res != null) res.Dispose();
                    res = null;
                }
                if (srcCopy != null) srcCopy.Dispose();
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(new Action(delegate
                        {
                            if (IsDisposed) { if (res != null) res.Dispose(); return; }
                            _busy = false;
                            if (res != null)
                            {
                                onDone(res);
                            }
                            else
                            {
                                SetStatus("处理失败：" + (err ?? "未知错误"));
                                UpdateButtons();
                            }
                        }));
                    }
                    catch { if (res != null) res.Dispose(); }
                }
                else
                {
                    if (res != null) res.Dispose();
                }
            });
        }

        void SaveImageDialog()
        {
            if (_busy || _current == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "保存处理后的图片";
                dlg.Filter = "PNG 图片（无损）|*.png|JPEG 图片|*.jpg;*.jpeg|BMP 图片|*.bmp";
                dlg.FilterIndex = 1;
                string safe = string.IsNullOrEmpty(_sourceName) ? "图片" : _sourceName;
                dlg.FileName = safe + "_轻壁修复.png";
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "轻壁");
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    dlg.InitialDirectory = dir;
                }
                catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ImageToolsCore.SaveImage(_current, dlg.FileName);
                    SetStatus("已保存：" + Path.GetFileName(dlg.FileName));
                }
                catch (Exception ex)
                {
                    SetStatus("保存失败：" + ex.Message);
                }
            }
        }

        void ApplyWallpaper()
        {
            if (_busy || _current == null) return;
            Bitmap bmp = ImageToolsCore.CloneBitmap(_current);
            if (SetWallpaperRequested != null)
            {
                SetWallpaperRequested(bmp, "图片工具 · " + (_sourceName ?? "修图"));
                SetStatus("已设为桌面壁纸");
            }
            else
            {
                bmp.Dispose();
            }
        }

        public bool HandleShortcut(Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Z))
            {
                Undo();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S))
            {
                SaveImageDialog();
                return true;
            }
            return false;
        }

        public void OnShownPage()
        {
            if (lblStatus != null) UpdateDividerColors();
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            if (disposing)
            {
                ClearBitmaps();
            }
            base.Dispose(disposing);
        }
    }
}