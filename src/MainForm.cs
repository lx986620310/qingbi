using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace QingBi
{
    public class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        AppConfig cfg;
        string exePath;
        bool startMinimized;
        string initialPage;
        string initialImage = "";
        bool exiting;
        bool loadingDone;
        bool suppressEvents;

        // 主题与图标
        Bitmap logoBmp;
        Icon trayIcon;
        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        ToolStripMenuItem trayPauseItem;

        // 框架
        RoundedPanel sidebar;
        Panel content;
        Dictionary<string, UiNavButton> navBtns = new Dictionary<string, UiNavButton>();
        Dictionary<string, Control> pages = new Dictionary<string, Control>();
        string currentPage = "local";
        UiLabel lblSideCur;
        UiLabel lblVersion;
        UiButton btnTheme, btnSideUpdate, btnSideDonate;
        RoundedPanel toastPanel;
        UiLabel toastLabel;
        Timer toastTimer;

        // 本地壁纸库
        RoundedPanel pageLocal;
        FlowLayoutPanel flowLocal;
        RoundedPanel emptyLocal;
        UiButton btnAddFolder, btnAddFiles, btnRefreshLocal;
        UiCombo cmbFilter;
        UiLabel lblLocalCount;
        List<WallCard> localCards = new List<WallCard>();
        int scanToken = 0;
        string currentWallpaper = "";

        // 在线壁纸
        RoundedPanel pageOnline;
        FlowLayoutPanel flowOnline;
        FlowLayoutPanel flowOnlineCats;
        UiButton btnRefreshOnline;
        UiLabel lblOnlineStatus, lblOnlineEmpty;
        List<BingItem> bingItems = new List<BingItem>();
        Dictionary<string, WallCard> onlineCardMap = new Dictionary<string, WallCard>();
        Dictionary<string, UiButton> onlineCatBtns = new Dictionary<string, UiButton>();
        Dictionary<string, int> onlineOffsets = new Dictionary<string, int>();
        string currentOnlineKey = "recommend";
        int onlineToken = 0;
        int onlineReqId = 0;
        bool loadingOnline = false;
        bool onlineInitialized = false;

        // 设置页
        RoundedPanel pageSettings;
        Panel settingsScroll;
        RoundedPanel cardAuto, cardFit, cardGeneral, cardCur, cardUpdate, cardDonate;
        UiToggle tglAuto, tglShuffle, tglStartup, tglTray;
        UiCombo cmbInterval, cmbSource, cmbFit;
        UiButton btnNextNow, btnCheckUpdate;
        UiLabel lblNextRun, lblCurName, lblCurPath, lblCurFit, lblUpdateStatus;
        bool updateChecking, updateDownloading, updateInstalling;
        int updateStatusKind; // 1 检查中 2 已是最新 3 有新版本/下载更新 4 失败
        UpdateInfo pendingUpdate;
        Timer updateInstallTimer;
        string updateInstallerPath = "";
        WallpaperPreview preview;
        int[] intervals = { 5, 15, 30, 60, 120, 360, 1440 };
        string[] intervalNames = { "5 分钟", "15 分钟", "30 分钟", "1 小时", "2 小时", "6 小时", "每天" };
        string[] fitKeys = { "fill", "fit", "stretch", "center", "tile" };
        string[] fitNames = { "填充（推荐）", "适应", "拉伸", "居中", "平铺" };

        // 图片工具栏
        RoundedPanel pageTools;
        ImageToolsPanel toolsPanel;

        // 轮播
        Timer timer;
        DateTime nextChange = DateTime.MinValue;
        DateTime lastBingAttempt = DateTime.MinValue;
        bool bingDailyBusy = false;
        DateTime lastPexelsDailyAttempt = DateTime.MinValue;
        bool pexelsDailyBusy = false;
        bool emptyToastShown = false;

        public MainForm(AppConfig config, bool startMinimized, string initialPage)
        {
            cfg = config;
            this.startMinimized = startMinimized;
            this.initialPage = string.IsNullOrEmpty(initialPage) ? "local" : initialPage;
            try
            {
                foreach (string a in Environment.GetCommandLineArgs())
                {
                    if (a.StartsWith("--cat=", StringComparison.OrdinalIgnoreCase))
                    {
                        string k = a.Substring(6).Trim().ToLowerInvariant();
                        if (OnlineService.Find(k) != null) currentOnlineKey = k;
                    }
                    else if (a.StartsWith("--image=", StringComparison.OrdinalIgnoreCase))
                    {
                        initialImage = a.Substring(8).Trim().Trim('"');
                    }
                }
            }
            catch { }
            exePath = Application.ExecutablePath;
            Theme.SetDark(cfg.ThemeDark);
            loadingDone = false;

            Text = "轻壁 · 轻量桌面壁纸 v1.8";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.2f);
            BackColor = Theme.P.Bg;
            ForeColor = Theme.P.Text;
            DoubleBuffered = true;
            AllowDrop = true;
            AutoScaleMode = AutoScaleMode.None;

            trayIcon = CreateTrayIcon();
            Icon = trayIcon;
            logoBmp = CreateLogoBitmap(44);

            BuildSidebar();
            BuildContent();
            BuildTray();
            BuildToast();

            Theme.Changed += OnThemeChanged;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            FormClosing += OnFormClosing;
            Shown += OnShown;
            Load += OnLoad;
        }

        // ====================== 窗口生命周期 ======================

        void OnLoad(object s, EventArgs e)
        {
            ApplyThemeColors();
            SetTitleBarTheme();

            // 首次运行：复制示例壁纸到图片\轻壁
            InitFirstRun();

            // 清理旧版必应 / 360 壁纸缓存，确保本地不再保留或展示第三方版权图片
            OnlineService.CleanLegacyCache();

            // 读取实际开机自启状态
            cfg.AutoStart = AutoStart.IsEnabled();

            suppressEvents = true;
            tglAuto.Checked = cfg.AutoPlay;
            tglShuffle.Checked = cfg.Shuffle;
            tglStartup.Checked = cfg.AutoStart;
            tglTray.Checked = cfg.MinToTray;
            cmbInterval.SelectedIndex = IntervalIndex(cfg.IntervalMin);
            cmbSource.SelectedIndex = cfg.Source == "cc0" ? 1 : 0;
            cmbFit.SelectedIndex = FitIndex(cfg.Fit);
            suppressEvents = false;

            currentWallpaper = Native.GetCurrentWallpaper();
            ScanLocal();
            UpdateThemeButtonText();
            UpdateCurrentLabels();
            RefreshSettings();

            timer = new Timer();
            timer.Interval = 1000;
            timer.Tick += TimerTick;
            nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
            timer.Start();
            loadingDone = true;

            if (pages.ContainsKey(initialPage)) ShowPage(initialPage);
            else ShowPage("local");
            if (!string.IsNullOrEmpty(initialImage) && toolsPanel != null)
            {
                ShowPage("tools");
                toolsPanel.LoadFile(initialImage);
            }
            TryPexelsDailyUpdate(false);
        }

        void OnShown(object s, EventArgs e)
        {
            SetTitleBarTheme();
            if (currentPage == "settings") ResetSettingsScroll();
            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Hide();
            }
        }

        void OnFormClosing(object s, FormClosingEventArgs e)
        {
            if (!exiting && cfg.MinToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Hide();
                if (!cfg.TrayHintShown)
                {
                    cfg.TrayHintShown = true;
                    cfg.Save();
                    try { tray.ShowBalloonTip(1800, "轻壁仍在后台运行", "右键托盘图标可以换壁纸、暂停轮播或退出。", ToolTipIcon.None); }
                    catch { }
                }
                return;
            }
            timer.Stop();
            cfg.Save();
            tray.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnThemeChanged;
            if (disposing)
            {
                if (timer != null) timer.Dispose();
                if (toastTimer != null) toastTimer.Dispose();
                if (updateInstallTimer != null) updateInstallTimer.Dispose();
                if (tray != null) { tray.Visible = false; tray.Dispose(); }
                if (logoBmp != null) logoBmp.Dispose();
            }
            base.Dispose(disposing);
        }

        void InitFirstRun()
        {
            string lib = Paths.LibraryDir;
            // 清理不存在的目录，并保证“图片\轻壁”在库中
            for (int i = cfg.Folders.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(cfg.Folders[i]) || !Directory.Exists(cfg.Folders[i])) cfg.Folders.RemoveAt(i);
            }
            bool hasLib = false;
            foreach (string f in cfg.Folders) if (SamePath(f, lib)) { hasLib = true; break; }
            if (!hasLib) cfg.Folders.Insert(0, lib);

            if (!cfg.FirstRunDone)
            {
                string sampleDir = Path.Combine(Path.GetDirectoryName(exePath), "壁纸示例");
                if (Directory.Exists(sampleDir))
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(sampleDir))
                        {
                            if (!ImageUtil.IsImageExt(f)) continue;
                            string dest = Path.Combine(lib, Path.GetFileName(f));
                            if (!File.Exists(dest)) File.Copy(f, dest);
                        }
                    }
                    catch { }
                }
                cfg.FirstRunDone = true;
                cfg.Save();
            }
        }

        // ====================== 主题 ======================

        void OnThemeChanged(object s, EventArgs e)
        {
            ApplyThemeColors();
            SetTitleBarTheme();
            UpdateThemeButtonText();
        }

        void ApplyThemeColors()
        {
            BackColor = Theme.P.Bg;
            ForeColor = Theme.P.Text;
            if (content != null) content.BackColor = Theme.P.Bg;
            if (flowLocal != null) flowLocal.BackColor = Theme.P.Bg;
            if (flowOnline != null) flowOnline.BackColor = Theme.P.Bg;
            if (flowOnlineCats != null) flowOnlineCats.BackColor = Theme.P.Bg;
            if (settingsScroll != null) settingsScroll.BackColor = Theme.P.Bg;
            if (trayMenu != null)
            {
                trayMenu.BackColor = Theme.P.Card;
                trayMenu.ForeColor = Theme.P.Text;
                foreach (ToolStripItem it in trayMenu.Items)
                {
                    it.BackColor = Theme.P.Card;
                    it.ForeColor = Theme.P.Text;
                }
            }
            if (toastPanel != null)
            {
                toastPanel.BackColor = Theme.IsDark ? Color.FromArgb(30, 40, 58) : Color.FromArgb(30, 40, 58);
                toastLabel.ForeColor = Color.White;
            }
            RefreshUpdateStatusColor();
            Invalidate(true);
        }

        void SetTitleBarTheme()
        {
            if (!IsHandleCreated) return;
            try
            {
                int v = Theme.IsDark ? 1 : 0;
                DwmSetWindowAttribute(Handle, 20, ref v, sizeof(int));
                DwmSetWindowAttribute(Handle, 19, ref v, sizeof(int));
            }
            catch { }
        }

        void UpdateThemeButtonText()
        {
            if (btnTheme == null) return;
            btnTheme.Text = Theme.IsDark ? "☀  浅色模式" : "☾  深色模式";
        }

        // ====================== 侧边栏 ======================

        void BuildSidebar()
        {
            sidebar = new RoundedPanel(PanelRole.Sidebar, 0, false);
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = 196;
            Controls.Add(sidebar);

            PictureBox logo = new PictureBox();
            logo.Location = new Point(16, 20);
            logo.Size = new Size(44, 44);
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.BackColor = Theme.P.Sidebar;
            logo.Image = logoBmp;
            sidebar.Controls.Add(logo);

            UiLabel lblLogo = new UiLabel(LabelRole.Normal);
            lblLogo.Text = "轻壁";
            lblLogo.Font = new Font("Microsoft YaHei UI", 16.5f, FontStyle.Bold);
            lblLogo.Location = new Point(68, 18);
            sidebar.Controls.Add(lblLogo);

            UiLabel lblLogoSub = new UiLabel(LabelRole.Small);
            lblLogoSub.Text = "轻量桌面壁纸";
            lblLogoSub.Location = new Point(70, 46);
            sidebar.Controls.Add(lblLogoSub);

            string[] keys = { "local", "online", "settings", "tools" };
            string[] texts = { "▦   壁纸库", "☁   在线精选", "⟳   轮播设置", "✦   图片工具" };
            int y = 92;
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                UiNavButton nb = new UiNavButton();
                nb.Text = texts[i];
                nb.Location = new Point(14, y);
                nb.Size = new Size(168, 44);
                nb.Click += delegate { ShowPage(key); };
                sidebar.Controls.Add(nb);
                navBtns[key] = nb;
                y += 52;
            }

            // 底部当前壁纸区（锚定左下）
            UiLabel lblCurTitle = new UiLabel(LabelRole.Small);
            lblCurTitle.Text = "当前壁纸";
            lblCurTitle.Location = new Point(18, 532);
            lblCurTitle.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            sidebar.Controls.Add(lblCurTitle);

            lblSideCur = new UiLabel(LabelRole.Normal);
            lblSideCur.Text = "—";
            lblSideCur.AutoSize = false;
            lblSideCur.Size = new Size(162, 34);
            lblSideCur.Location = new Point(18, 554);
            lblSideCur.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblSideCur.Font = new Font("Microsoft YaHei UI", 8.6f);
            lblSideCur.ForeColor = Theme.P.Text;
            sidebar.Controls.Add(lblSideCur);

            btnTheme = new UiButton();
            btnTheme.Kind = UiButtonKind.Ghost;
            btnTheme.Text = "☀  浅色模式";
            btnTheme.Location = new Point(16, 594);
            btnTheme.Size = new Size(164, 34);
            btnTheme.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnTheme.Click += delegate
            {
                cfg.ThemeDark = !Theme.IsDark;
                cfg.Save();
                Theme.SetDark(cfg.ThemeDark);
                Theme.Notify();
            };
            sidebar.Controls.Add(btnTheme);

            btnSideDonate = new UiButton();
            btnSideDonate.Kind = UiButtonKind.Link;
            btnSideDonate.Text = "♥  打赏支持";
            btnSideDonate.Font = new Font("Microsoft YaHei UI", 8.8f);
            btnSideDonate.Location = new Point(18, 630);
            btnSideDonate.Size = new Size(160, 28);
            btnSideDonate.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnSideDonate.Click += delegate { ShowDonateDialog(); };
            sidebar.Controls.Add(btnSideDonate);

            btnSideUpdate = new UiButton();
            btnSideUpdate.Kind = UiButtonKind.Link;
            btnSideUpdate.Text = "↑  检查更新";
            btnSideUpdate.Font = new Font("Microsoft YaHei UI", 8.8f);
            btnSideUpdate.Location = new Point(18, 662);
            btnSideUpdate.Size = new Size(160, 28);
            btnSideUpdate.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnSideUpdate.Click += delegate
            {
                ShowPage("settings");
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        ScrollSettingsToBottom();
                        if (pendingUpdate != null && !updateChecking) OpenUpdateDownload();
                        else CheckForUpdate(true);
                    }));
                }
                catch { }
            };
            sidebar.Controls.Add(btnSideUpdate);

            lblVersion = new UiLabel(LabelRole.Small);
            lblVersion.Text = "v1.8 · 轻量 · 无广告";
            lblVersion.Location = new Point(18, 694);
            lblVersion.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            sidebar.Controls.Add(lblVersion);
        }

        // ====================== 内容区域 ======================

        void BuildContent()
        {
            content = new Panel();
            content.Location = new Point(196, 0);
            content.Size = new Size(ClientSize.Width - 196, ClientSize.Height);
            content.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            content.BackColor = Theme.P.Bg;
            Controls.Add(content);
            content.BringToFront();
            sidebar.BringToFront();
            Resize += delegate
            {
                if (content != null) content.Size = new Size(Math.Max(100, ClientSize.Width - sidebar.Width), ClientSize.Height);
            };

            pages["local"] = BuildLocalPage();
            pages["online"] = BuildOnlinePage();
            pages["settings"] = BuildSettingsPage();
            pages["tools"] = BuildToolsPage();
            foreach (KeyValuePair<string, Control> kv in pages)
            {
                content.Controls.Add(kv.Value);
            }
        }

        Control BuildPageShell(string key, string title, string subtitle, out RoundedPanel page)
        {
            RoundedPanel p = new RoundedPanel(PanelRole.Bg, 0, false);
            p.Dock = DockStyle.Fill;
            p.Visible = false;

            UiLabel t = new UiLabel(LabelRole.Title);
            t.Text = title;
            t.Location = new Point(28, 18);
            p.Controls.Add(t);

            UiLabel st = new UiLabel(LabelRole.Muted);
            st.Text = subtitle;
            st.Location = new Point(30, 56);
            p.Controls.Add(st);

            page = p;
            return p;
        }

        // ---------------------- 壁纸库页 ----------------------

        Control BuildLocalPage()
        {
            RoundedPanel p;
            RoundedPanel shell = (RoundedPanel)BuildPageShell("local", "壁纸库", "本地壁纸，一键更换你的桌面", out p);
            pageLocal = p;

            btnAddFolder = new UiButton();
            btnAddFolder.Text = "＋ 添加文件夹";
            btnAddFolder.Size = new Size(112, 34);
            btnAddFolder.Location = new Point(28, 98);
            btnAddFolder.Click += delegate { AddFolder(); };
            p.Controls.Add(btnAddFolder);

            btnAddFiles = new UiButton();
            btnAddFiles.Kind = UiButtonKind.Soft;
            btnAddFiles.Text = "＋ 添加图片";
            btnAddFiles.Size = new Size(104, 34);
            btnAddFiles.Location = new Point(148, 98);
            btnAddFiles.Click += delegate { AddFiles(); };
            p.Controls.Add(btnAddFiles);

            btnRefreshLocal = new UiButton();
            btnRefreshLocal.Kind = UiButtonKind.Ghost;
            btnRefreshLocal.Text = "刷新";
            btnRefreshLocal.Size = new Size(66, 34);
            btnRefreshLocal.Location = new Point(260, 98);
            btnRefreshLocal.Click += delegate { ScanLocal(); ShowToast("壁纸库已刷新"); };
            p.Controls.Add(btnRefreshLocal);

            cmbFilter = new UiCombo();
            cmbFilter.Width = 120;
            cmbFilter.Location = new Point(760, 101);
            cmbFilter.Items.Add("全部壁纸");
            cmbFilter.Items.Add("仅收藏");
            cmbFilter.SelectedIndex = 0;
            cmbFilter.SelectedIndexChanged += delegate { ApplyLocalFilter(); };
            p.Controls.Add(cmbFilter);

            lblLocalCount = new UiLabel(LabelRole.Muted);
            lblLocalCount.Text = "共 0 张";
            lblLocalCount.Location = new Point(660, 103);
            p.Controls.Add(lblLocalCount);

            flowLocal = new FlowLayoutPanel();
            flowLocal.Location = new Point(18, 142);
            flowLocal.Size = new Size(888, 560);
            flowLocal.BackColor = Theme.P.Bg;
            flowLocal.AutoScroll = true;
            flowLocal.WrapContents = true;
            flowLocal.FlowDirection = FlowDirection.LeftToRight;
            flowLocal.Padding = new Padding(2, 4, 0, 0);
            p.Controls.Add(flowLocal);

            // 空状态卡片
            emptyLocal = new RoundedPanel(PanelRole.Card, 16, true);
            emptyLocal.Size = new Size(440, 238);
            emptyLocal.Location = new Point(240, 300);
            p.Controls.Add(emptyLocal);
            emptyLocal.BringToFront();

            UiLabel e1 = new UiLabel(LabelRole.Normal);
            e1.Text = "壁纸库还是空的";
            e1.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            e1.AutoSize = false;
            e1.Size = new Size(440, 36);
            e1.TextAlign = ContentAlignment.MiddleCenter;
            e1.Location = new Point(0, 44);
            emptyLocal.Controls.Add(e1);

            UiLabel e2 = new UiLabel(LabelRole.Muted);
            e2.Text = "把图片或文件夹拖进来，或者点下面的按钮添加";
            e2.AutoSize = false;
            e2.Size = new Size(440, 24);
            e2.TextAlign = ContentAlignment.MiddleCenter;
            e2.Location = new Point(0, 84);
            emptyLocal.Controls.Add(e2);

            UiButton eb1 = new UiButton();
            eb1.Text = "添加文件夹";
            eb1.Size = new Size(110, 36);
            eb1.Location = new Point(98, 150);
            eb1.Click += delegate { AddFolder(); };
            emptyLocal.Controls.Add(eb1);

            UiButton eb2 = new UiButton();
            eb2.Kind = UiButtonKind.Soft;
            eb2.Text = "添加图片";
            eb2.Size = new Size(102, 36);
            eb2.Location = new Point(222, 150);
            eb2.Click += delegate { AddFiles(); };
            emptyLocal.Controls.Add(eb2);

            p.Resize += delegate { LayoutLocalPage(); };
            return shell;
        }

        void LayoutLocalPage()
        {
            if (pageLocal == null) return;
            int w = pageLocal.ClientSize.Width;
            int h = pageLocal.ClientSize.Height;
            if (cmbFilter != null) cmbFilter.Location = new Point(w - 28 - cmbFilter.Width, 101);
            if (lblLocalCount != null) lblLocalCount.Location = new Point(cmbFilter.Left - 12 - lblLocalCount.Width, 103);
            if (flowLocal != null) flowLocal.Bounds = new Rectangle(18, 142, Math.Max(300, w - 36), Math.Max(200, h - 160));
            if (emptyLocal != null)
            {
                int ex = flowLocal.Left + Math.Max(0, (flowLocal.Width - emptyLocal.Width) / 2);
                int ey = flowLocal.Top + Math.Max(16, (flowLocal.Height - emptyLocal.Height) / 2);
                emptyLocal.Location = new Point(ex, ey);
            }
        }

        void ScanLocal()
        {
            scanToken++;
            int token = scanToken;
            ClearLocalCards();
            currentWallpaper = Native.GetCurrentWallpaper();

            HashSet<string> favSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in cfg.Favorites) favSet.Add(f);

            List<string> files = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in cfg.Folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                CollectImages(folder, files, seen, 0);
                if (files.Count >= 500) break;
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            if (files.Count > 500) files = files.GetRange(0, 500);

            foreach (string path in files)
            {
                WallCard card = new WallCard();
                card.ImagePath = path;
                card.Title = ImageUtil.PrettyName(path);
                card.Subtitle = "本地壁纸";
                card.Favorite = favSet.Contains(path);
                card.IsCurrent = SamePath(path, currentWallpaper);
                card.AllowFavorite = true;
                card.SetRequested += CardSetRequested;
                card.FavoriteRequested += CardFavoriteRequested;
                card.MenuRequested += CardMenuRequested;
                flowLocal.Controls.Add(card);
                localCards.Add(card);
            }

            ApplyLocalFilter();
            LayoutLocalPage();
            UpdateLocalHeader();

            if (files.Count == 0)
            {
                emptyLocal.Visible = true;
                emptyLocal.BringToFront();
            }
            else
            {
                emptyLocal.Visible = false;
                StartLocalThumbLoad(files, token);
            }
        }

        void ClearLocalCards()
        {
            foreach (WallCard c in localCards) { c.SetRequested -= CardSetRequested; c.FavoriteRequested -= CardFavoriteRequested; c.MenuRequested -= CardMenuRequested; }
            flowLocal.SuspendLayout();
            while (flowLocal.Controls.Count > 0)
            {
                Control c = flowLocal.Controls[0];
                flowLocal.Controls.RemoveAt(0);
                c.Dispose();
            }
            flowLocal.ResumeLayout();
            localCards.Clear();
        }

        void CollectImages(string dir, List<string> files, HashSet<string> seen, int depth)
        {
            if (depth > 4) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (files.Count >= 500) return;
                    if (!ImageUtil.IsImageExt(f)) continue;
                    if (seen.Add(f)) files.Add(f);
                }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if (files.Count >= 500) return;
                    string name = Path.GetFileName(sub);
                    if (name.StartsWith(".") || name.Equals("System Volume Information", StringComparison.OrdinalIgnoreCase)) continue;
                    CollectImages(sub, files, seen, depth + 1);
                }
            }
            catch { }
        }

        void StartLocalThumbLoad(List<string> files, int token)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                for (int i = 0; i < localCards.Count; i++)
                {
                    if (token != scanToken) break;
                    WallCard card = null;
                    try { card = localCards[i]; } catch { break; }
                    if (card == null || card.IsDisposed) continue;
                    string path = card.ImagePath;
                    Bitmap bmp = null;
                    try { bmp = ImageUtil.LoadThumbnail(path, 384, 224); } catch { bmp = null; }
                    if (bmp == null) continue;
                    int idx = i;
                    Ui(delegate
                    {
                        if (token != scanToken) { bmp.Dispose(); return; }
                        if (idx < 0 || idx >= localCards.Count) { bmp.Dispose(); return; }
                        WallCard c = localCards[idx];
                        if (c.IsDisposed || !SamePath(c.ImagePath, path)) { bmp.Dispose(); return; }
                        c.SetThumbnail(bmp);
                    });
                }
            });
        }

        void ApplyLocalFilter()
        {
            bool onlyFav = cmbFilter.SelectedIndex == 1;
            int visible = 0;
            foreach (WallCard c in localCards)
            {
                c.Visible = !onlyFav || c.Favorite;
                if (c.Visible) visible++;
            }
            UpdateLocalHeader();
            if (localCards.Count > 0)
            {
                emptyLocal.Visible = visible == 0;
                if (visible == 0)
                {
                    // 清空壁纸库后“仅收藏”为空时不显示大空状态，避免误导
                    emptyLocal.Visible = false;
                }
            }
        }

        void UpdateLocalHeader()
        {
            int fav = 0;
            foreach (string f in cfg.Favorites) if (File.Exists(f)) fav++;
            lblLocalCount.Text = "共 " + localCards.Count + " 张 · 收藏 " + fav + " 张";
            if (cmbFilter != null) LayoutLocalPage();
        }

        void AddFolder()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择存放壁纸的文件夹";
                dlg.ShowNewFolderButton = false;
                if (Directory.Exists(Paths.LibraryDir)) dlg.SelectedPath = Paths.LibraryDir;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    bool exists = false;
                    foreach (string f in cfg.Folders) if (SamePath(f, dlg.SelectedPath)) exists = true;
                    if (!exists) cfg.Folders.Add(dlg.SelectedPath);
                    cfg.Save();
                    ScanLocal();
                    ShowToast("已添加文件夹：" + Path.GetFileName(dlg.SelectedPath.TrimEnd('\\')));
                }
            }
        }

        void AddFiles()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择壁纸图片";
                dlg.Multiselect = true;
                dlg.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    int copied = 0;
                    try
                    {
                        string lib = Paths.LibraryDir;
                        foreach (string f in dlg.FileNames)
                        {
                            if (!ImageUtil.IsImageExt(f)) continue;
                            string dest = Path.Combine(lib, Path.GetFileName(f));
                            if (SamePath(Path.GetDirectoryName(f), lib)) dest = f;
                            if (!SamePath(dest, f) && !File.Exists(dest)) File.Copy(f, dest);
                            copied++;
                        }
                    }
                    catch (Exception ex) { ShowToast("导入失败：" + ex.Message); }
                    ScanLocal();
                    if (copied > 0) ShowToast("已添加到壁纸库：" + copied + " 张");
                }
            }
        }

        // ---------------------- 在线精选页 ----------------------

        Control BuildOnlinePage()
        {
            RoundedPanel p;
            RoundedPanel shell = (RoundedPanel)BuildPageShell("online", "在线精选", "Pexels 精选壁纸：免费可商用、无需署名（Pexels License），每天自动上新 10 张", out p);
            pageOnline = p;

            btnRefreshOnline = new UiButton();
            btnRefreshOnline.Kind = UiButtonKind.Soft;
            btnRefreshOnline.Text = "⟳  换一批";
            btnRefreshOnline.Size = new Size(92, 34);
            btnRefreshOnline.Location = new Point(740, 22);
            btnRefreshOnline.Click += delegate { LoadOnline(true, true); };
            p.Controls.Add(btnRefreshOnline);

            lblOnlineStatus = new UiLabel(LabelRole.Muted);
            lblOnlineStatus.Text = "正在获取推荐壁纸…";
            lblOnlineStatus.AutoSize = true;
            lblOnlineStatus.Location = new Point(700, 64);
            p.Controls.Add(lblOnlineStatus);

            flowOnlineCats = new FlowLayoutPanel();
            flowOnlineCats.Location = new Point(22, 90);
            flowOnlineCats.Size = new Size(864, 72);
            flowOnlineCats.BackColor = Theme.P.Bg;
            flowOnlineCats.WrapContents = true;
            flowOnlineCats.AutoScroll = false;
            flowOnlineCats.FlowDirection = FlowDirection.LeftToRight;
            flowOnlineCats.Padding = new Padding(0, 0, 0, 0);
            p.Controls.Add(flowOnlineCats);

            foreach (WallCategory cat in OnlineService.Categories)
            {
                string key = cat.Key;
                UiButton b = new UiButton();
                b.Kind = key == currentOnlineKey ? UiButtonKind.Primary : UiButtonKind.Soft;
                b.Text = cat.Name;
                b.Size = new Size(30 + cat.Name.Length * 14, 32);
                b.Margin = new Padding(0, 0, 8, 8);
                b.Click += delegate { SelectOnlineCategory(key); };
                flowOnlineCats.Controls.Add(b);
                onlineCatBtns[key] = b;
            }

            flowOnline = new FlowLayoutPanel();
            flowOnline.Location = new Point(18, 170);
            flowOnline.Size = new Size(888, 532);
            flowOnline.BackColor = Theme.P.Bg;
            flowOnline.AutoScroll = true;
            flowOnline.WrapContents = true;
            flowOnline.FlowDirection = FlowDirection.LeftToRight;
            flowOnline.Padding = new Padding(2, 4, 0, 0);
            p.Controls.Add(flowOnline);

            lblOnlineEmpty = new UiLabel(LabelRole.Muted);
            lblOnlineEmpty.Text = "正在获取壁纸…";
            lblOnlineEmpty.AutoSize = false;
            lblOnlineEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblOnlineEmpty.Size = new Size(420, 30);
            lblOnlineEmpty.Location = new Point(260, 360);
            p.Controls.Add(lblOnlineEmpty);
            lblOnlineEmpty.BringToFront();

            p.Resize += delegate { LayoutOnlinePage(); };
            return shell;
        }

        void LayoutOnlinePage()
        {
            if (pageOnline == null) return;
            int w = pageOnline.ClientSize.Width;
            int h = pageOnline.ClientSize.Height;
            if (flowOnlineCats != null) flowOnlineCats.Bounds = new Rectangle(22, 90, Math.Max(300, w - 44), 72);
            if (flowOnline != null) flowOnline.Bounds = new Rectangle(18, 170, Math.Max(300, w - 36), Math.Max(140, h - 188));
            if (btnRefreshOnline != null) btnRefreshOnline.Location = new Point(Math.Max(250, w - 30 - btnRefreshOnline.Width), 22);
            if (lblOnlineStatus != null) lblOnlineStatus.Location = new Point(Math.Max(250, w - 30 - lblOnlineStatus.Width), 64);
            if (lblOnlineEmpty != null)
                lblOnlineEmpty.Location = new Point(Math.Max(0, (w - lblOnlineEmpty.Width) / 2), 170 + Math.Max(140, h - 188) / 2 - 15);
        }

        void SelectOnlineCategory(string key)
        {
            if (key == currentOnlineKey) return;
            currentOnlineKey = key;
            foreach (KeyValuePair<string, UiButton> kv in onlineCatBtns)
            {
                kv.Value.Kind = kv.Key == key ? UiButtonKind.Primary : UiButtonKind.Soft;
                kv.Value.Invalidate();
            }
            try { flowOnline.AutoScrollPosition = new Point(0, 0); } catch { }
            LoadOnline(false, false);
        }

        void LoadOnline(bool manual, bool nextPage)
        {
            WallCategory cat = OnlineService.Find(currentOnlineKey);
            if (cat == null) { currentOnlineKey = "recommend"; cat = OnlineService.Find("recommend"); }
            string key = cat.Key;
            if (nextPage)
            {
                int oldPage = 0;
                onlineOffsets.TryGetValue(key, out oldPage);
                onlineOffsets[key] = oldPage + 1;
            }
            int page = 0;
            onlineOffsets.TryGetValue(key, out page);

            int reqId = ++onlineReqId;
            loadingOnline = true;
            if (btnRefreshOnline != null && !btnRefreshOnline.IsDisposed) btnRefreshOnline.Enabled = false;
            lblOnlineStatus.Text = "正在加载" + cat.Name + "壁纸…";

            // 第一页直接读取随包 100 张 + 每日新增的本地 Pexels 图库，离线也能秒开
            if (page == 0)
            {
                List<BingItem> local = null;
                try { local = OnlineService.Fetch(key, 0); }
                catch { local = null; }
                loadingOnline = false;
                if (btnRefreshOnline != null && !btnRefreshOnline.IsDisposed) btnRefreshOnline.Enabled = true;
                if (local != null && local.Count > 0)
                {
                    bingItems = local;
                    RebuildOnlineCards();
                    StartOnlinePreviewDownload();
                }
                else
                {
                    bingItems = new List<BingItem>();
                    RebuildOnlineCards();
                    lblOnlineEmpty.Text = "正在获取" + cat.Name + "壁纸…";
                    lblOnlineEmpty.Visible = true;
                }
                return;
            }

            // 「换一批」：先显示缓存，再从 Pexels 拉取下一页
            List<BingItem> cached = OnlineService.LoadCache(key);
            if (cached.Count > 0)
            {
                bingItems = cached;
                RebuildOnlineCards();
                StartOnlinePreviewDownload();
            }
            else
            {
                bingItems = new List<BingItem>();
                RebuildOnlineCards();
                lblOnlineEmpty.Text = "正在获取" + cat.Name + "壁纸…";
                lblOnlineEmpty.Visible = true;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<BingItem> list = null;
                string err = null;
                try { list = OnlineService.Fetch(key, page); }
                catch (Exception ex) { err = ex.Message; }

                Ui(delegate
                {
                    if (reqId != onlineReqId || IsDisposed) return;
                    loadingOnline = false;
                    if (btnRefreshOnline != null && !btnRefreshOnline.IsDisposed) btnRefreshOnline.Enabled = true;
                    if (list != null && list.Count > 0)
                    {
                        bingItems = list;
                        OnlineService.SaveCache(key, list);
                        RebuildOnlineCards();
                        StartOnlinePreviewDownload();
                    }
                    else
                    {
                        if (bingItems.Count == 0)
                        {
                            List<BingItem> c = OnlineService.LoadCache(key);
                            if (c.Count > 0) { bingItems = c; RebuildOnlineCards(); StartOnlinePreviewDownload(); }
                        }
                        if (bingItems.Count > 0)
                        {
                            UpdateOnlineStatusDone();
                        }
                        else
                        {
                            lblOnlineStatus.Text = "获取失败，请检查网络后重试";
                            lblOnlineEmpty.Text = "获取" + cat.Name + "壁纸失败，点分类回到精选，或稍后再试";
                            lblOnlineEmpty.Visible = true;
                        }
                    }
                });
            });
        }

        void RebuildOnlineCards()
        {
            onlineToken++;
            ClearOnlineCards();
            foreach (BingItem it in bingItems)
            {
                WallCard card = new WallCard();
                card.AllowFavorite = false;
                card.Title = string.IsNullOrEmpty(it.Title) ? "壁纸" : it.Title;
                card.Subtitle = it.Copyright ?? "";
                card.TagData = it;
                card.IsCurrent = IsCurrentBing(it);
                card.SetRequested += CardSetRequested;
                card.MenuRequested += CardMenuRequested;
                flowOnline.Controls.Add(card);
                onlineCardMap[OnlineService.CardKey(it)] = card;
            }
            lblOnlineEmpty.Visible = bingItems.Count == 0;
            UpdateOnlineStatusDone();
            LayoutOnlinePage();
            try { flowOnline.AutoScrollPosition = new Point(0, 0); } catch { }
        }

        void ClearOnlineCards()
        {
            onlineCardMap.Clear();
            flowOnline.SuspendLayout();
            while (flowOnline.Controls.Count > 0)
            {
                Control c = flowOnline.Controls[0];
                flowOnline.Controls.RemoveAt(0);
                c.Dispose();
            }
            flowOnline.ResumeLayout();
        }

        void StartOnlinePreviewDownload()
        {
            int token = ++onlineToken;
            List<BingItem> snapshot = new List<BingItem>(bingItems);
            if (snapshot.Count == 0) return;
            lblOnlineEmpty.Visible = false;
            lblOnlineStatus.Text = "正在加载壁纸预览 0/" + snapshot.Count + "…";

            int total = snapshot.Count;
            int nextIndex = -1;
            int doneCount = 0;
            int workers = Math.Min(4, total);
            for (int w = 0; w < workers; w++)
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    while (true)
                    {
                        if (token != onlineToken) break;
                        int i = Interlocked.Increment(ref nextIndex);
                        if (i >= total) break;
                        BingItem it = snapshot[i];
                        Bitmap bmp = null;
                        try
                        {
                            OnlineService.EnsurePreview(it);
                            bmp = ImageUtil.LoadThumbnail(it.PreviewFile, 384, 224);
                        }
                        catch { bmp = null; }
                        int done = Interlocked.Increment(ref doneCount);
                        if (bmp != null)
                        {
                            string cardKey = OnlineService.CardKey(it);
                            Ui(delegate
                            {
                                if (token != onlineToken) { bmp.Dispose(); return; }
                                WallCard c;
                                if (onlineCardMap.TryGetValue(cardKey, out c) && !c.IsDisposed)
                                    c.SetThumbnail(bmp);
                                else bmp.Dispose();
                            });
                        }
                        if (token != onlineToken) break;
                        int doneSnap = done;
                        Ui(delegate
                        {
                            if (token != onlineToken) return;
                            if (doneSnap >= total) UpdateOnlineStatusDone();
                            else lblOnlineStatus.Text = "正在加载壁纸预览 " + doneSnap + "/" + total + "…";
                        });
                    }
                });
            }
        }

        void UpdateOnlineStatusDone()
        {
            WallCategory cat = OnlineService.Find(currentOnlineKey);
            string catName = cat == null ? "" : cat.Name + " · ";
            if (bingItems.Count > 0)
            {
                int page = 0;
                onlineOffsets.TryGetValue(currentOnlineKey, out page);
                int todayAdded = OnlineService.TodayAddedCount(currentOnlineKey);
                string suffix = page == 0 ? (todayAdded > 0 ? (" · 今日上新 +" + todayAdded) : " · 每日自动上新 10 张") : " · Pexels 在线补充";
                lblOnlineStatus.Text = "已更新 " + DateTime.Now.ToString("HH:mm") + " · " + catName + "共 " + bingItems.Count + " 张" + suffix;
                try { if (flowOnline != null) flowOnline.AutoScrollPosition = new Point(0, 0); } catch { }
            }
            if (lblOnlineStatus != null && pageOnline != null) LayoutOnlinePage();
        }

        bool IsCurrentBing(BingItem it)
        {
            return SamePath(it.PreviewFile, currentWallpaper) || SamePath(it.UhdFile, currentWallpaper);
        }

        // ---------------------- 轮播设置页 ----------------------

        Control BuildSettingsPage()
        {
            RoundedPanel p;
            RoundedPanel shell = (RoundedPanel)BuildPageShell("settings", "轮播设置", "让桌面每天都有新鲜感", out p);
            pageSettings = p;

            settingsScroll = new Panel();
            settingsScroll.Location = new Point(18, 92);
            settingsScroll.Size = new Size(888, 610);
            settingsScroll.AutoScroll = true;
            settingsScroll.BackColor = Theme.P.Bg;
            p.Controls.Add(settingsScroll);

            // ---- 卡片1：自动更换 ----
            cardAuto = MakeCard(new Size(820, 276), 0);
            settingsScroll.Controls.Add(cardAuto);
            AddCardTitle(cardAuto, "自动更换壁纸", "按设定间隔自动换桌面壁纸，省心不打扰");
            AddRowLabel(cardAuto, "开启自动轮播", 82);
            tglAuto = MakeToggle(cardAuto, 82);
            tglAuto.CheckedChanged += delegate
            {
                if (suppressEvents) return;
                cfg.AutoPlay = tglAuto.Checked;
                cfg.Save();
                emptyToastShown = false;
                nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
                UpdatePlayStateLabels();
            };

            AddRowLabel(cardAuto, "更换间隔", 122);
            cmbInterval = MakeCombo(cardAuto, 118, 250);
            cmbInterval.Items.AddRange(intervalNames);
            cmbInterval.SelectedIndexChanged += delegate
            {
                if (suppressEvents || cmbInterval.SelectedIndex < 0) return;
                cfg.IntervalMin = intervals[cmbInterval.SelectedIndex];
                cfg.Save();
                nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
                UpdatePlayStateLabels();
            };

            AddRowLabel(cardAuto, "壁纸来源", 162);
            cmbSource = MakeCombo(cardAuto, 158, 250);
            cmbSource.Items.Add("本地壁纸库");
            cmbSource.Items.Add("在线精选（Pexels）");
            cmbSource.SelectedIndexChanged += delegate
            {
                if (suppressEvents || cmbSource.SelectedIndex < 0) return;
                cfg.Source = cmbSource.SelectedIndex == 1 ? "cc0" : "local";
                cfg.Save();
                UpdatePlayStateLabels();
                if (cfg.Source == "cc0" && cfg.AutoPlay)
                {
                    UpdateNextRunText();
                    TryBingDaily(false);
                }
            };

            AddRowLabel(cardAuto, "随机顺序换壁纸", 202);
            tglShuffle = MakeToggle(cardAuto, 202);
            tglShuffle.CheckedChanged += delegate
            {
                if (suppressEvents) return;
                cfg.Shuffle = tglShuffle.Checked;
                cfg.Save();
            };

            lblNextRun = new UiLabel(LabelRole.Accent);
            lblNextRun.Text = "下次更换：--:--";
            lblNextRun.Location = new Point(20, 240);
            cardAuto.Controls.Add(lblNextRun);

            btnNextNow = new UiButton();
            btnNextNow.Kind = UiButtonKind.Soft;
            btnNextNow.Text = "立即换一张";
            btnNextNow.Size = new Size(96, 34);
            btnNextNow.Location = new Point(704, 232);
            btnNextNow.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnNextNow.Click += delegate { NextWallpaper(false); };
            cardAuto.Controls.Add(btnNextNow);

            // ---- 卡片2：显示方式 ----
            cardFit = MakeCard(new Size(820, 112), 288);
            settingsScroll.Controls.Add(cardFit);
            AddCardTitle(cardFit, "壁纸显示方式", "更改后立即应用到当前桌面壁纸");
            AddRowLabel(cardFit, "铺满方式", 72);
            cmbFit = MakeCombo(cardFit, 68, 250);
            cmbFit.Items.AddRange(fitNames);
            cmbFit.SelectedIndexChanged += delegate
            {
                if (suppressEvents || cmbFit.SelectedIndex < 0) return;
                cfg.Fit = fitKeys[cmbFit.SelectedIndex];
                cfg.Save();
                ApplyFitToCurrent();
                RefreshSettings();
            };

            // ---- 卡片3：常规 ----
            cardGeneral = MakeCard(new Size(820, 144), 412);
            settingsScroll.Controls.Add(cardGeneral);
            AddCardTitle(cardGeneral, "常规设置", "");
            AddRowLabel(cardGeneral, "开机自动启动（登录后最小化到托盘）", 60);
            tglStartup = MakeToggle(cardGeneral, 60);
            tglStartup.CheckedChanged += delegate
            {
                if (suppressEvents) return;
                cfg.AutoStart = tglStartup.Checked;
                AutoStart.Apply(cfg.AutoStart, exePath);
                cfg.Save();
                ShowToast(cfg.AutoStart ? "已开启开机自动启动" : "已关闭开机自动启动");
            };

            AddRowLabel(cardGeneral, "关闭窗口时最小化到托盘，不退出程序", 100);
            tglTray = MakeToggle(cardGeneral, 100);
            tglTray.CheckedChanged += delegate
            {
                if (suppressEvents) return;
                cfg.MinToTray = tglTray.Checked;
                cfg.Save();
            };

            // ---- 卡片4：当前壁纸 ----
            cardCur = MakeCard(new Size(820, 196), 568);
            settingsScroll.Controls.Add(cardCur);
            AddCardTitle(cardCur, "当前壁纸", "");

            preview = new WallpaperPreview();
            preview.Location = new Point(20, 52);
            preview.Size = new Size(240, 135);
            cardCur.Controls.Add(preview);

            lblCurName = new UiLabel(LabelRole.Normal);
            lblCurName.Text = "—";
            lblCurName.AutoSize = false;
            lblCurName.AutoEllipsis = true;
            lblCurName.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            lblCurName.Location = new Point(282, 56);
            lblCurName.Size = new Size(500, 26);
            lblCurName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cardCur.Controls.Add(lblCurName);

            lblCurPath = new UiLabel(LabelRole.Small);
            lblCurPath.Text = "";
            lblCurPath.AutoSize = false;
            lblCurPath.AutoEllipsis = true;
            lblCurPath.Location = new Point(282, 86);
            lblCurPath.Size = new Size(500, 20);
            lblCurPath.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            cardCur.Controls.Add(lblCurPath);

            lblCurFit = new UiLabel(LabelRole.Accent);
            lblCurFit.Text = "显示方式：填充（推荐）";
            lblCurFit.Location = new Point(282, 116);
            cardCur.Controls.Add(lblCurFit);

            UiLabel hint = new UiLabel(LabelRole.Small);
            hint.Text = "小提示：右键托盘图标可快速换一张、暂停轮播或退出。";
            hint.Location = new Point(282, 146);
            cardCur.Controls.Add(hint);

            // ---- 卡片5：版本与更新 ----
            cardUpdate = MakeCard(new Size(820, 156), 776);
            settingsScroll.Controls.Add(cardUpdate);
            AddCardTitle(cardUpdate, "版本与更新", "手动检查 GitHub 上的最新版本，支持客户端内下载并自动覆盖安装");

            UiLabel lblUpdateCur = new UiLabel(LabelRole.Normal);
            lblUpdateCur.Text = "当前版本：v" + UpdateService.CurrentVersion;
            lblUpdateCur.Location = new Point(20, 66);
            cardUpdate.Controls.Add(lblUpdateCur);

            lblUpdateStatus = new UiLabel(LabelRole.Muted);
            lblUpdateStatus.AutoSize = false;
            lblUpdateStatus.AutoEllipsis = true;
            lblUpdateStatus.Text = "点击右侧按钮检查更新";
            lblUpdateStatus.Location = new Point(20, 98);
            lblUpdateStatus.Size = new Size(540, 22);
            cardUpdate.Controls.Add(lblUpdateStatus);

            btnCheckUpdate = new UiButton();
            btnCheckUpdate.Kind = UiButtonKind.Soft;
            btnCheckUpdate.Text = "检查更新";
            btnCheckUpdate.Size = new Size(116, 36);
            btnCheckUpdate.Location = new Point(682, 64);
            btnCheckUpdate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCheckUpdate.Click += delegate
            {
                if (pendingUpdate != null && !updateChecking) OpenUpdateDownload();
                else CheckForUpdate(true);
            };
            cardUpdate.Controls.Add(btnCheckUpdate);

            UiLabel lblRepo = new UiLabel(LabelRole.Small);
            lblRepo.Text = "开源主页：github.com/" + UpdateService.Owner + "/" + UpdateService.Repo;
            lblRepo.Location = new Point(20, 128);
            cardUpdate.Controls.Add(lblRepo);

            // ---- 卡片6：支持作者 ----
            cardDonate = MakeCard(new Size(820, 120), 944);
            settingsScroll.Controls.Add(cardDonate);
            AddCardTitle(cardDonate, "支持作者", "轻壁永久免费、无广告，如果它帮到了你，欢迎请作者喝杯奶茶");

            UiLabel lblDonateHint = new UiLabel(LabelRole.Small);
            lblDonateHint.Text = "微信 / 支付宝扫码打赏，金额随意；打赏全凭自愿，不影响任何功能。";
            lblDonateHint.Location = new Point(20, 82);
            cardDonate.Controls.Add(lblDonateHint);

            UiButton btnDonate = new UiButton();
            btnDonate.Kind = UiButtonKind.Primary;
            btnDonate.Text = "♥  打赏支持";
            btnDonate.Size = new Size(116, 36);
            btnDonate.Location = new Point(682, 44);
            btnDonate.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDonate.Click += delegate { ShowDonateDialog(); };
            cardDonate.Controls.Add(btnDonate);

            p.Resize += delegate { LayoutSettingsPage(); };
            return shell;
        }

        RoundedPanel MakeCard(Size size, int y)
        {
            RoundedPanel c = new RoundedPanel(PanelRole.Card, 14, true);
            c.Location = new Point(0, y);
            c.Size = size;
            return c;
        }

        void AddCardTitle(RoundedPanel card, string title, string sub)
        {
            UiLabel t = new UiLabel(LabelRole.Normal);
            t.Text = title;
            t.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            t.Location = new Point(20, 16);
            card.Controls.Add(t);
            if (!string.IsNullOrEmpty(sub))
            {
                UiLabel s = new UiLabel(LabelRole.Muted);
                s.Text = sub;
                s.Location = new Point(20, 44);
                card.Controls.Add(s);
            }
        }

        UiLabel AddRowLabel(RoundedPanel card, string text, int y)
        {
            UiLabel l = new UiLabel(LabelRole.Normal);
            l.Text = text;
            l.Location = new Point(20, y + 4);
            card.Controls.Add(l);
            return l;
        }

        UiToggle MakeToggle(RoundedPanel card, int y)
        {
            UiToggle t = new UiToggle();
            t.Location = new Point(752, y);
            t.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(t);
            return t;
        }

        UiCombo MakeCombo(RoundedPanel card, int y, int width)
        {
            UiCombo c = new UiCombo();
            c.Width = width;
            c.Location = new Point(820 - width - 50, y);
            c.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(c);
            return c;
        }

        void ResetSettingsScroll()
        {
            if (settingsScroll == null) return;
            settingsScroll.AutoScrollPosition = new Point(0, 0);
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!IsDisposed && settingsScroll != null && !settingsScroll.IsDisposed && currentPage == "settings")
                        settingsScroll.AutoScrollPosition = new Point(0, 0);
                }));
            }
            catch { }
        }

        void LayoutSettingsPage()
        {
            if (pageSettings == null || settingsScroll == null) return;
            int w = pageSettings.ClientSize.Width;
            int h = pageSettings.ClientSize.Height;
            settingsScroll.Bounds = new Rectangle(18, 92, Math.Max(300, w - 36), Math.Max(200, h - 110));
            int cw = Math.Max(620, settingsScroll.ClientSize.Width - 26);
            if (cardAuto != null) cardAuto.Width = cw;
            if (cardFit != null) cardFit.Width = cw;
            if (cardGeneral != null) cardGeneral.Width = cw;
            if (cardUpdate != null) cardUpdate.Width = cw;
            if (cardDonate != null) cardDonate.Width = cw;
            if (cardCur != null)
            {
                cardCur.Width = cw;
                int lw = Math.Max(150, cw - 282 - 24);
                if (lblCurName != null) lblCurName.Width = lw;
                if (lblCurPath != null) lblCurPath.Width = lw;
            }
        }

        void ScrollSettingsToBottom()
        {
            if (settingsScroll == null || settingsScroll.IsDisposed) return;
            try
            {
                settingsScroll.AutoScrollPosition = new Point(0, Math.Max(0, settingsScroll.DisplayRectangle.Height));
            }
            catch { }
        }

        void SetUpdateStatus(string text, int kind)
        {
            updateStatusKind = kind;
            if (lblUpdateStatus != null && !lblUpdateStatus.IsDisposed)
            {
                lblUpdateStatus.Text = text;
                RefreshUpdateStatusColor();
            }
        }

        void RefreshUpdateStatusColor()
        {
            if (lblUpdateStatus == null || lblUpdateStatus.IsDisposed) return;
            if (updateStatusKind == 2) lblUpdateStatus.ForeColor = Theme.P.Success;
            else if (updateStatusKind == 3) lblUpdateStatus.ForeColor = Theme.P.Accent;
            else if (updateStatusKind == 4) lblUpdateStatus.ForeColor = Color.FromArgb(229, 72, 77);
            else lblUpdateStatus.ForeColor = Theme.P.Muted;
        }

        void CheckForUpdate(bool manual)
        {
            if (updateChecking || updateDownloading || updateInstalling) return;
            updateChecking = true;
            pendingUpdate = null;
            if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
            {
                btnCheckUpdate.Enabled = true;
                btnCheckUpdate.Text = "检查中…";
            }
            if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = false;
            SetUpdateStatus("正在连接 GitHub 检查更新，请稍候…", 1);

            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = null;
                string err = "";
                try { info = UpdateService.CheckForUpdate(); }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    if (!IsDisposed && IsHandleCreated)
                        BeginInvoke(new Action(delegate { OnUpdateChecked(info, err, manual); }));
                }
                catch { }
            });
        }

        void OnUpdateChecked(UpdateInfo info, string err, bool manual)
        {
            updateChecking = false;
            if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = true;
            if (info == null || string.IsNullOrEmpty(info.Version))
            {
                pendingUpdate = null;
                if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
                {
                    btnCheckUpdate.Enabled = true;
                    btnCheckUpdate.Text = "重试";
                }
                SetUpdateStatus("检查失败，请检查网络后再试", 4);
                if (manual) ShowToast("检查更新失败，请检查网络后重试");
                return;
            }

            int cmp = UpdateService.CompareVersions(info.Version, UpdateService.CurrentVersion);
            if (cmp > 0)
            {
                pendingUpdate = info;
                if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
                {
                    btnCheckUpdate.Enabled = true;
                    btnCheckUpdate.Text = "立即更新";
                }
                SetUpdateStatus("发现新版本 v" + info.Version + "，点击右侧按钮一键更新", 3);
                if (manual)
                {
                    string notes = string.IsNullOrEmpty(info.Notes) ? "包含功能优化与问题修复。" : info.Notes.Trim();
                    if (notes.Length > 500) notes = notes.Substring(0, 500) + "…";
                    DialogResult dr = MessageBox.Show(this,
                        "发现新版本 v" + info.Version + "（当前 v" + UpdateService.CurrentVersion + "）\n\n" + notes + "\n\n是否现在下载并自动覆盖安装？",
                        "轻壁 · 检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (dr == DialogResult.Yes) OpenUpdateDownload();
                }
            }
            else
            {
                pendingUpdate = null;
                if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
                {
                    btnCheckUpdate.Enabled = true;
                    btnCheckUpdate.Text = "重新检查";
                }
                SetUpdateStatus("当前已是最新版本（v" + UpdateService.CurrentVersion + "）", 2);
                if (manual) ShowToast("当前已是最新版本");
            }
        }

        void OpenUpdateDownload()
        {
            if (pendingUpdate == null || updateDownloading || updateInstalling) return;
            UpdateInfo info = pendingUpdate;
            if (!UpdateService.IsInstallerUrl(info.DownloadUrl))
            {
                // 极少数情况下清单只有发布页链接，回退到浏览器打开。
                string page = !string.IsNullOrEmpty(info.PageUrl) ? info.PageUrl : UpdateService.ReleasesUrl;
                try { Process.Start(new ProcessStartInfo(page)); }
                catch { }
                return;
            }

            updateDownloading = true;
            if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
            {
                btnCheckUpdate.Enabled = false;
                btnCheckUpdate.Text = "下载中…";
            }
            if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = false;
            SetUpdateStatus("正在下载 v" + info.Version + " 安装包…", 1);
            ShowToast("开始下载 v" + info.Version + " 安装包");

            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null;
                string err = "";
                try
                {
                    path = UpdateService.DownloadInstaller(info, delegate(int pct, long received, long total)
                    {
                        Ui(delegate
                        {
                            if (!updateDownloading) return;
                            string label = pct >= 0 ? ("下载中 " + pct + "%") : "下载中…";
                            if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed) btnCheckUpdate.Text = label;
                            string status = pct >= 0
                                ? ("正在下载 v" + info.Version + " 安装包… " + pct + "%")
                                : ("正在下载 v" + info.Version + " 安装包… " + (received / 1048576.0).ToString("0.0") + " MB");
                            SetUpdateStatus(status, 1);
                        });
                    });
                }
                catch (Exception ex) { err = ex.Message; }

                Ui(delegate
                {
                    if (string.IsNullOrEmpty(path) || !string.IsNullOrEmpty(err))
                    {
                        updateDownloading = false;
                        if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
                        {
                            btnCheckUpdate.Enabled = true;
                            btnCheckUpdate.Text = "重试更新";
                        }
                        if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = true;
                        SetUpdateStatus("下载更新失败：" + (string.IsNullOrEmpty(err) ? "请检查网络后重试" : err), 4);
                        ShowToast("下载更新失败，请重试");
                        return;
                    }
                    OnUpdateDownloaded(path);
                });
            });
        }

        void OnUpdateDownloaded(string installerPath)
        {
            if (pendingUpdate == null || string.IsNullOrEmpty(installerPath)) return;
            updateDownloading = false;
            updateInstalling = true;
            updateInstallerPath = installerPath;
            if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
            {
                btnCheckUpdate.Enabled = false;
                btnCheckUpdate.Text = "即将安装…";
            }
            if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = false;
            SetUpdateStatus("下载完成，正在关闭轻壁并自动覆盖安装 v" + pendingUpdate.Version + "…", 3);
            ShowToast("下载完成，正在自动安装 v" + pendingUpdate.Version);

            if (updateInstallTimer == null)
            {
                updateInstallTimer = new Timer();
                updateInstallTimer.Interval = 900;
                updateInstallTimer.Tick += delegate
                {
                    if (updateInstallTimer != null) updateInstallTimer.Stop();
                    LaunchDownloadedInstaller();
                };
            }
            updateInstallTimer.Start();
        }

        void LaunchDownloadedInstaller()
        {
            if (!updateInstalling || string.IsNullOrEmpty(updateInstallerPath)) return;
            try
            {
                string installDir = Path.GetDirectoryName(Application.ExecutablePath);
                string args = "--silent --dir=\"" + installDir + "\"";
                ProcessStartInfo psi = new ProcessStartInfo(updateInstallerPath, args);
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetDirectoryName(updateInstallerPath);
                Process.Start(psi);
                try { cfg.Save(); } catch { }
                exiting = true;
                Close();
            }
            catch (Exception ex)
            {
                updateInstalling = false;
                if (btnCheckUpdate != null && !btnCheckUpdate.IsDisposed)
                {
                    btnCheckUpdate.Enabled = true;
                    btnCheckUpdate.Text = "重试更新";
                }
                if (btnSideUpdate != null && !btnSideUpdate.IsDisposed) btnSideUpdate.Enabled = true;
                SetUpdateStatus("启动安装程序失败：" + ex.Message, 4);
                ShowToast("启动安装程序失败，请重试");
            }
        }

        void ApplyFitToCurrent()
        {
            string cur = Native.GetCurrentWallpaper();
            currentWallpaper = cur;
            if (string.IsNullOrEmpty(cur) || !File.Exists(cur)) return;
            try
            {
                Native.SetWallpaper(cur, cfg.Fit);
                ShowToast("显示方式已切换为：" + FitName(cfg.Fit));
            }
            catch (Exception ex) { ShowToast("切换失败：" + ex.Message); }
            UpdateCurrentLabels();
        }

        // ---------------------- 图片工具页 ----------------------

        Control BuildToolsPage()
        {
            RoundedPanel p;
            RoundedPanel shell = (RoundedPanel)BuildPageShell("tools", "图片工具", "上传图片，去水印、AI 修复到 4K 高清，全部本地处理", out p);
            pageTools = p;

            toolsPanel = new ImageToolsPanel();
            toolsPanel.Location = new Point(22, 86);
            toolsPanel.Size = new Size(Math.Max(200, p.ClientSize.Width - 44), Math.Max(120, p.ClientSize.Height - 102));
            toolsPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            toolsPanel.SetWallpaperRequested += delegate(Bitmap bmp, string name)
            {
                SetWallpaperFromTools(bmp, name);
            };
            p.Controls.Add(toolsPanel);
            p.Resize += delegate
            {
                if (toolsPanel == null || toolsPanel.IsDisposed) return;
                toolsPanel.Bounds = new Rectangle(22, 86, Math.Max(200, p.ClientSize.Width - 44), Math.Max(120, p.ClientSize.Height - 102));
            };
            return shell;
        }

        void SetWallpaperFromTools(Bitmap bmp, string name)
        {
            try
            {
                string dir = Paths.ToolsDir;
                string file = "修图壁纸_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jpg";
                string path = Path.Combine(dir, file);
                ImageToolsCore.SaveJpeg(bmp, path, 95);
                if (bmp != null) bmp.Dispose();
                ApplyLocal(path, string.IsNullOrEmpty(name) ? "图片工具修图" : name);
            }
            catch (Exception ex)
            {
                if (bmp != null) bmp.Dispose();
                ShowToast("设为壁纸失败：" + ex.Message);
            }
        }

        void CardSetRequested(object sender, EventArgs e)
        {
            WallCard card = sender as WallCard;
            if (card == null) return;
            BingItem bi = card.TagData as BingItem;
            if (bi != null) ApplyOnline(bi);
            else ApplyLocal(card.ImagePath, card.Title);
        }

        void CardFavoriteRequested(object sender, EventArgs e)
        {
            WallCard card = sender as WallCard;
            if (card == null) return;
            bool nowFav = !card.Favorite;
            card.Favorite = nowFav;
            string path = card.ImagePath;
            cfg.Favorites.RemoveAll(delegate(string f) { return SamePath(f, path); });
            if (nowFav) cfg.Favorites.Add(path);
            cfg.Save();
            if (cmbFilter.SelectedIndex == 1) ApplyLocalFilter();
            else UpdateLocalHeader();
            ShowToast(nowFav ? "已收藏：" + card.Title : "已取消收藏：" + card.Title);
        }

        void CardMenuRequested(object sender, Point pt)
        {
            WallCard card = sender as WallCard;
            if (card == null) return;
            BingItem bi = card.TagData as BingItem;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Theme.P.Card;
            menu.ForeColor = Theme.P.Text;
            menu.ShowImageMargin = false;

            if (bi == null)
            {
                ToolStripMenuItem mSet = new ToolStripMenuItem("设为桌面壁纸");
                mSet.Click += delegate { ApplyLocal(card.ImagePath, card.Title); };
                menu.Items.Add(mSet);

                ToolStripMenuItem mFav = new ToolStripMenuItem(card.Favorite ? "取消收藏" : "收藏壁纸");
                mFav.Click += delegate { CardFavoriteRequested(card, EventArgs.Empty); };
                menu.Items.Add(mFav);

                menu.Items.Add(new ToolStripSeparator());

                ToolStripMenuItem mOpen = new ToolStripMenuItem("在文件夹中显示");
                mOpen.Click += delegate { OpenInExplorer(card.ImagePath); };
                menu.Items.Add(mOpen);
            }
            else
            {
                ToolStripMenuItem mSet = new ToolStripMenuItem("设为桌面壁纸（高清原图）");
                mSet.Click += delegate { ApplyOnline(bi); };
                menu.Items.Add(mSet);

                ToolStripMenuItem mSave = new ToolStripMenuItem("保存到我的壁纸库");
                mSave.Click += delegate { SaveOnlineToLibrary(bi); };
                menu.Items.Add(mSave);

                menu.Items.Add(new ToolStripSeparator());

                ToolStripMenuItem mOpen = new ToolStripMenuItem(bi.Source == "builtin" ? "在文件夹中显示" : "打开缓存文件夹");
                mOpen.Click += delegate { OpenInExplorer(bi.PreviewFile); };
                menu.Items.Add(mOpen);
            }

            menu.Closed += delegate
            {
                try { BeginInvoke(new Action(delegate { if (!menu.IsDisposed) menu.Dispose(); })); }
                catch { }
            };
            menu.Show(card.PointToScreen(pt));
        }

        void OpenInExplorer(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
                else ShowToast("文件不存在");
            }
            catch { }
        }

        void ApplyLocal(string path, string title)
        {
            try
            {
                Native.SetWallpaper(path, cfg.Fit);
                currentWallpaper = path;
                RefreshCurrentMarkers();
                UpdateCurrentLabels();
                RefreshSettings();
                ShowToast("已设为壁纸 · " + (string.IsNullOrEmpty(title) ? Path.GetFileNameWithoutExtension(path) : title));
            }
            catch (Exception ex)
            {
                ShowToast("设置壁纸失败：" + ex.Message);
            }
        }

        void ApplyOnline(BingItem item)
        {
            ShowToast(item.Source == "builtin" ? "正在设置壁纸…" : "正在打开 Pexels 壁纸…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string path = null;
                string err = null;
                try
                {
                    path = OnlineService.EnsureFull(item);
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    if (!string.IsNullOrEmpty(item.PreviewFile) && File.Exists(item.PreviewFile)) path = item.PreviewFile;
                }
                Ui(delegate
                {
                    if (!string.IsNullOrEmpty(path)) ApplyLocal(path, item.Title);
                    else ShowToast("下载失败：" + (err ?? "请检查网络"));
                });
            });
        }

        void SaveOnlineToLibrary(BingItem item)
        {
            ShowToast("正在保存到壁纸库…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string src = OnlineService.EnsureFull(item);
                    string safeTitle = (item.Title ?? "在线壁纸").Replace("\\", "_").Replace("/", "_").Replace(":", "_").Replace("*", "_").Replace("?", "_").Replace("\"", "_").Replace("<", "_").Replace(">", "_").Replace("|", "_");
                    string prefix = item.Source == "builtin" ? ("简约_" + item.Id + "_") : ("Pexels_" + item.Id.Substring(0, Math.Min(8, item.Id.Length)) + "_");
                    string dest = Path.Combine(Paths.LibraryDir, prefix + safeTitle + ".jpg");
                    if (!File.Exists(dest)) File.Copy(src, dest);
                    Ui(delegate
                    {
                        ScanLocal();
                        ShowToast("已保存到壁纸库：" + item.Title);
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate { ShowToast("保存失败：" + ex.Message); });
                }
            });
        }

        void RefreshCurrentMarkers()
        {
            string cur = currentWallpaper;
            foreach (WallCard c in localCards)
            {
                if (c.IsDisposed) continue;
                c.IsCurrent = SamePath(c.ImagePath, cur);
            }
            foreach (KeyValuePair<string, WallCard> kv in onlineCardMap)
            {
                WallCard c = kv.Value;
                if (c.IsDisposed) continue;
                BingItem bi = c.TagData as BingItem;
                c.IsCurrent = bi != null && (SamePath(bi.PreviewFile, cur) || SamePath(bi.UhdFile, cur));
            }
            UpdateCurrentLabels();
        }

        string DisplayWallpaperName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "未设置";
            string baseName = Path.GetFileNameWithoutExtension(path);
            bool allDigits = baseName.Length > 0;
            foreach (char ch in baseName) if (!char.IsDigit(ch)) { allDigits = false; break; }
            if (allDigits) return "系统壁纸";
            return ImageUtil.PrettyName(path);
        }

        void UpdateCurrentLabels()
        {
            string cur = currentWallpaper;
            string name = DisplayWallpaperName(cur);
            if (lblSideCur != null)
            {
                lblSideCur.Text = name;
                lblSideCur.ForeColor = Theme.P.Text;
            }
            if (lblCurName != null) lblCurName.Text = name;
            if (lblCurPath != null) lblCurPath.Text = cur ?? "";
            if (lblCurFit != null) lblCurFit.Text = "显示方式：" + FitName(cfg.Fit);
            if (preview != null) preview.SetImage(cur, cfg.Fit);
        }

        void UpdatePlayStateLabels()
        {
            UpdateNextRunText();
            if (trayPauseItem != null)
                trayPauseItem.Text = cfg.AutoPlay ? "暂停轮播" : "继续轮播";
        }

        void UpdateNextRunText()
        {
            if (lblNextRun == null) return;
            if (!cfg.AutoPlay)
            {
                lblNextRun.Text = "自动轮播已暂停";
                return;
            }
            if (cfg.Source == "cc0")
            {
                string today = DateTime.Now.ToString("yyyyMMdd");
                lblNextRun.Text = cfg.LastBingDate == today ? "在线 Pexels 精选：今日已更新，明天自动更换" : "在线 Pexels 精选：今日待更新";
                return;
            }
            TimeSpan ts = nextChange - DateTime.Now;
            if (ts.TotalSeconds < 0) ts = TimeSpan.Zero;
            if (ts.TotalHours >= 1) lblNextRun.Text = string.Format("下次更换：{0} 小时 {1:00} 分后", (int)ts.TotalHours, ts.Minutes);
            else lblNextRun.Text = string.Format("下次更换：{0:00}:{1:00} 后", ts.Minutes, ts.Seconds);
        }

        void RefreshSettings()
        {
            if (!loadingDone && lblNextRun == null) return;
            if (suppressEvents) return;
            suppressEvents = true;
            if (tglAuto != null) tglAuto.Checked = cfg.AutoPlay;
            if (tglShuffle != null) tglShuffle.Checked = cfg.Shuffle;
            if (tglStartup != null) tglStartup.Checked = cfg.AutoStart;
            if (tglTray != null) tglTray.Checked = cfg.MinToTray;
            if (cmbInterval != null) cmbInterval.SelectedIndex = IntervalIndex(cfg.IntervalMin);
            if (cmbSource != null) cmbSource.SelectedIndex = cfg.Source == "cc0" ? 1 : 0;
            if (cmbFit != null) cmbFit.SelectedIndex = FitIndex(cfg.Fit);
            suppressEvents = false;
            RefreshCurrentMarkers();
            UpdateCurrentLabels();
            UpdatePlayStateLabels();
            LayoutSettingsPage();
        }

        int IntervalIndex(int min)
        {
            for (int i = 0; i < intervals.Length; i++) if (intervals[i] == min) return i;
            return 2;
        }

        int FitIndex(string key)
        {
            for (int i = 0; i < fitKeys.Length; i++) if (fitKeys[i] == key) return i;
            return 0;
        }

        string FitName(string key)
        {
            for (int i = 0; i < fitKeys.Length; i++) if (fitKeys[i] == key) return fitNames[i];
            return fitNames[0];
        }

        void NextWallpaper(bool auto)
        {
            if (cfg.Source == "cc0")
            {
                if (!auto) TryBingDaily(true);
                return;
            }
            List<WallCard> candidates = new List<WallCard>();
            foreach (WallCard c in localCards) if (!c.IsDisposed) candidates.Add(c);
            if (candidates.Count == 0)
            {
                if (!auto || !emptyToastShown)
                {
                    ShowToast("壁纸库是空的，先添加一些壁纸吧");
                    emptyToastShown = true;
                }
                nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
                return;
            }

            string cur = Native.GetCurrentWallpaper();
            int curIdx = -1;
            for (int i = 0; i < candidates.Count; i++) if (SamePath(candidates[i].ImagePath, cur)) { curIdx = i; break; }

            int pick = -1;
            if (candidates.Count == 1)
            {
                if (!auto && curIdx == 0) { ShowToast("当前已经是这张壁纸了"); nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin); return; }
                pick = 0;
            }
            else if (cfg.Shuffle)
            {
                Random rnd = new Random();
                for (int tries = 0; tries < 8; tries++)
                {
                    int r = rnd.Next(candidates.Count);
                    if (r != curIdx) { pick = r; break; }
                }
                if (pick < 0) pick = (curIdx + 1) % candidates.Count;
            }
            else
            {
                pick = (curIdx + 1) % candidates.Count;
            }

            WallCard chosen = candidates[pick];
            ApplyLocal(chosen.ImagePath, chosen.Title);
            nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
            emptyToastShown = false;
        }

        void TryBingDaily(bool force)
        {
            // 每日在线壁纸：从 Pexels 本地精选图库中随机挑选一张设为壁纸
            string today = DateTime.Now.ToString("yyyyMMdd");
            if (!force && cfg.LastBingDate == today) return;
            if (bingDailyBusy) return;
            bingDailyBusy = true;
            lastBingAttempt = DateTime.Now;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Random rnd = new Random(Guid.NewGuid().GetHashCode());
                    List<BingItem> list = OnlineService.Fetch("recommend", 0);
                    if (list == null || list.Count == 0) throw new Exception("没有获取到 Pexels 壁纸");
                    BingItem chosen = null;
                    int start = rnd.Next(0, list.Count);
                    for (int i = 0; i < list.Count; i++)
                    {
                        BingItem cand = list[(start + i) % list.Count];
                        if (cand.Source == "pexels" && !string.IsNullOrEmpty(cand.UhdUrl)) { chosen = cand; break; }
                    }
                    if (chosen == null) chosen = list[0];
                    string path = OnlineService.EnsureFull(chosen);
                    Ui(delegate
                    {
                        bingDailyBusy = false;
                        ApplyLocal(path, chosen.Title);
                        cfg.LastBingDate = DateTime.Now.ToString("yyyyMMdd");
                        cfg.Save();
                        UpdateNextRunText();
                        ShowToast("已更换 Pexels 精选壁纸：" + chosen.Title);
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate
                    {
                        bingDailyBusy = false;
                        ShowToast("Pexels 在线壁纸更新失败：" + ex.Message);
                        UpdateNextRunText();
                    });
                }
            });
        }

        void TryPexelsDailyUpdate(bool force)
        {
            if (pexelsDailyBusy) return;
            if (!force && !OnlineService.IsDailyUpdateDue()) return;
            DateTime now = DateTime.Now;
            if (!force && lastPexelsDailyAttempt != DateTime.MinValue && (now - lastPexelsDailyAttempt).TotalMinutes < 30) return;
            lastPexelsDailyAttempt = now;
            pexelsDailyBusy = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                int added = 0;
                string err = null;
                try { added = OnlineService.UpdateDailyIfNeeded(force); }
                catch (Exception ex) { err = ex.Message; }

                Ui(delegate
                {
                    pexelsDailyBusy = false;
                    if (IsDisposed) return;
                    if (err == null && added > 0)
                    {
                        ShowToast("Pexels 今日已自动上新 " + added + " 张壁纸");
                        if (currentPage == "online" && !loadingOnline)
                        {
                            int page = 0;
                            onlineOffsets.TryGetValue(currentOnlineKey, out page);
                            if (page == 0) LoadOnline(false, false);
                            else lblOnlineStatus.Text = "今日已上新 +" + added + " 张，点上方分类可查看";
                        }
                    }
                    else if (err != null && force)
                    {
                        ShowToast("Pexels 每日更新失败：" + err);
                    }
                });
            });
        }

        // ====================== 定时器 & 托盘 ======================

        void TimerTick(object s, EventArgs e)
        {
            if (!loadingDone) return;
            DateTime now = DateTime.Now;

            // 每天检查一次 Pexels 自动上新（+10 张）；失败时 30 分钟后再试
            if (now.Second == 0) TryPexelsDailyUpdate(false);

            if (cfg.AutoPlay)
            {
                if (cfg.Source == "local")
                {
                    if (now >= nextChange) NextWallpaper(true);
                }
                else if (cfg.Source == "cc0")
                {
                    string today = now.ToString("yyyyMMdd");
                    if (cfg.LastBingDate != today && (now - lastBingAttempt).TotalSeconds > 30)
                    {
                        TryBingDaily(false);
                    }
                }
            }

            if (currentPage == "settings")
            {
                UpdateNextRunText();
            }
            // 非常轻量地同步当前壁纸（例如用户用系统设置改了壁纸）
            if (now.Second % 3 == 0)
            {
                string cur = Native.GetCurrentWallpaper();
                if (!string.IsNullOrEmpty(cur) && !SamePath(cur, currentWallpaper))
                {
                    currentWallpaper = cur;
                    RefreshCurrentMarkers();
                    UpdateCurrentLabels();
                }
            }
        }

        void BuildTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.BackColor = Theme.P.Card;
            trayMenu.ForeColor = Theme.P.Text;

            ToolStripMenuItem miShow = new ToolStripMenuItem("显示主界面");
            miShow.Click += delegate { ShowMain(); };
            trayMenu.Items.Add(miShow);

            ToolStripMenuItem miNext = new ToolStripMenuItem("换一张壁纸");
            miNext.Click += delegate { NextWallpaper(false); };
            trayMenu.Items.Add(miNext);

            trayPauseItem = new ToolStripMenuItem("暂停轮播");
            trayPauseItem.Click += delegate
            {
                cfg.AutoPlay = !cfg.AutoPlay;
                cfg.Save();
                if (tglAuto != null)
                {
                    suppressEvents = true;
                    tglAuto.Checked = cfg.AutoPlay;
                    suppressEvents = false;
                }
                if (cfg.AutoPlay) nextChange = DateTime.Now.AddMinutes(cfg.IntervalMin);
                UpdatePlayStateLabels();
                ShowToast(cfg.AutoPlay ? "已继续自动轮播" : "已暂停自动轮播");
            };
            trayMenu.Items.Add(trayPauseItem);

            trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miTools = new ToolStripMenuItem("打开图片工具箱");
            miTools.Click += delegate { ShowMain(); ShowPage("tools"); };
            trayMenu.Items.Add(miTools);

            trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miExit = new ToolStripMenuItem("退出轻壁");
            miExit.Click += delegate { exiting = true; Close(); };
            trayMenu.Items.Add(miExit);

            tray = new NotifyIcon();
            tray.Icon = trayIcon;
            tray.Text = "轻壁 · 轻量桌面壁纸";
            tray.Visible = true;
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { ShowMain(); };
        }

        void ShowMain()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // ====================== 提示条 ======================

        void BuildToast()
        {
            toastPanel = new RoundedPanel(PanelRole.Input, 12, false);
            toastPanel.Size = new Size(240, 38);
            toastPanel.Visible = false;
            toastPanel.BackColor = Color.FromArgb(30, 40, 58);
            toastLabel = new UiLabel(LabelRole.Normal);
            toastLabel.ForeColor = Color.White;
            toastLabel.BackColor = Color.Transparent;
            toastLabel.AutoSize = false;
            toastLabel.TextAlign = ContentAlignment.MiddleCenter;
            toastLabel.Dock = DockStyle.Fill;
            toastPanel.Controls.Add(toastLabel);
            content.Controls.Add(toastPanel);
            toastPanel.BringToFront();

            toastTimer = new Timer();
            toastTimer.Interval = 2300;
            toastTimer.Tick += delegate { toastTimer.Stop(); toastPanel.Visible = false; };
        }

        void ShowToast(string msg)
        {
            if (toastPanel == null || msg == null) return;
            // 换行截断，控制宽度
            string text = msg;
            if (text.Length > 46) text = text.Substring(0, 45) + "…";
            toastLabel.Text = text;
            Size sz = TextRenderer.MeasureText(text, toastLabel.Font);
            int w = Math.Min(520, Math.Max(120, sz.Width + 44));
            toastPanel.Size = new Size(w, 38);
            int x = Math.Max(12, (content.Width - w) / 2);
            int y = Math.Max(12, content.Height - 66);
            toastPanel.Location = new Point(x, y);
            toastPanel.BackColor = Theme.IsDark ? Color.FromArgb(32, 44, 66) : Color.FromArgb(30, 40, 58);
            toastLabel.ForeColor = Color.White;
            toastPanel.Visible = true;
            toastPanel.BringToFront();
            toastTimer.Stop();
            toastTimer.Start();
        }

        void ShowDonateDialog()
        {
            using (DonateForm dlg = new DonateForm())
            {
                dlg.ShowDialog(this);
            }
        }

        // ====================== 拖放 ======================

        void OnDragEnter(object s, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) { e.Effect = DragDropEffects.Copy; return; }
            }
            e.Effect = DragDropEffects.None;
        }

        void OnDragDrop(object s, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            if (currentPage == "tools" && toolsPanel != null)
            {
                foreach (string f in files)
                {
                    if (File.Exists(f) && ImageUtil.IsImageExt(f))
                    {
                        toolsPanel.LoadFile(f);
                        break;
                    }
                }
                return;
            }
            int addedFolders = 0, copied = 0;
            string lib = Paths.LibraryDir;
            foreach (string f in files)
            {
                try
                {
                    if (Directory.Exists(f))
                    {
                        bool exists = false;
                        foreach (string old in cfg.Folders) if (SamePath(old, f)) exists = true;
                        if (!exists) { cfg.Folders.Add(f); addedFolders++; }
                    }
                    else if (File.Exists(f) && ImageUtil.IsImageExt(f))
                    {
                        string dest = Path.Combine(lib, Path.GetFileName(f));
                        if (!SamePath(Path.GetDirectoryName(f), lib) && !File.Exists(dest)) File.Copy(f, dest);
                        copied++;
                    }
                }
                catch { }
            }
            if (cfg.Source == "local" && cfg.Folders.Count > 0) { }
            cfg.Save();
            ScanLocal();
            if (copied > 0 || addedFolders > 0)
                ShowToast("已导入 " + (copied > 0 ? copied + " 张图片" : "") + (copied > 0 && addedFolders > 0 ? "、" : "") + (addedFolders > 0 ? addedFolders + " 个文件夹" : ""));
        }

        // ====================== 页面切换 ======================

        void ShowPage(string key)
        {
            if (!pages.ContainsKey(key)) return;
            currentPage = key;
            foreach (KeyValuePair<string, Control> kv in pages) kv.Value.Visible = kv.Key == key;
            foreach (KeyValuePair<string, UiNavButton> kv in navBtns)
            {
                kv.Value.Active = kv.Key == key;
                kv.Value.Invalidate();
            }
            if (key == "local") { LayoutLocalPage(); }
            else if (key == "online")
            {
                LayoutOnlinePage();
                if (!onlineInitialized && !loadingOnline)
                {
                    onlineInitialized = true;
                    LoadOnline(false, false);
                }
            }
            else if (key == "settings")
            {
                RefreshSettings();
                LayoutSettingsPage();
                ResetSettingsScroll();
            }
            else if (key == "tools") { if (toolsPanel != null) toolsPanel.OnShownPage(); }
        }

        // ====================== 工具方法 ======================

        static bool SamePath(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
            catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (currentPage == "tools" && toolsPanel != null && toolsPanel.HandleShortcut(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void Ui(Action action)
        {
            if (IsDisposed || action == null) return;
            try
            {
                if (IsHandleCreated) BeginInvoke(action);
            }
            catch { }
        }

        Bitmap CreateLogoBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                Rectangle r = new Rectangle(0, 0, size - 1, size - 1);
                using (GraphicsPath gp = Theme.RoundRect(r, size / 4))
                using (LinearGradientBrush lb = new LinearGradientBrush(r, Color.FromArgb(76, 141, 255), Color.FromArgb(124, 92, 255), 45f))
                    g.FillPath(lb, gp);
                float s = size / 44f;
                using (SolidBrush sun = new SolidBrush(Color.FromArgb(255, 220, 120)))
                    g.FillEllipse(sun, 27 * s, 8 * s, 8 * s, 8 * s);
                PointF[] m1 = { new PointF(6 * s, 33 * s), new PointF(19 * s, 15 * s), new PointF(30 * s, 28 * s), new PointF(34 * s, 23 * s), new PointF(41 * s, 33 * s) };
                using (SolidBrush mb = new SolidBrush(Color.White))
                {
                    g.FillPolygon(mb, m1);
                }
            }
            return bmp;
        }

        Icon CreateTrayIcon()
        {
            Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                Rectangle r = new Rectangle(0, 0, 31, 31);
                using (GraphicsPath gp = Theme.RoundRect(r, 8))
                using (LinearGradientBrush lb = new LinearGradientBrush(r, Color.FromArgb(76, 141, 255), Color.FromArgb(124, 92, 255), 45f))
                    g.FillPath(lb, gp);
                using (SolidBrush sun = new SolidBrush(Color.FromArgb(255, 220, 120)))
                    g.FillEllipse(sun, 20, 6, 6, 6);
                PointF[] m1 = { new PointF(5, 24), new PointF(14, 11), new PointF(21, 20), new PointF(24, 16), new PointF(29, 24) };
                using (SolidBrush mb = new SolidBrush(Color.White)) g.FillPolygon(mb, m1);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    /// <summary>设置页里的当前壁纸预览，支持按铺满方式即时预览。</summary>
    public class WallpaperPreview : Control
    {
        Bitmap _img;
        string _fit = "fill";

        public WallpaperPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(240, 135);
            BackColor = Theme.P.Bg;
            Theme.Changed += OnTheme;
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

        public void SetImage(string path, string fit)
        {
            _fit = fit ?? "fill";
            Bitmap old = _img;
            _img = null;
            if (old != null) old.Dispose();
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                try
                {
                    byte[] data = File.ReadAllBytes(path);
                    using (MemoryStream ms = new MemoryStream(data))
                    using (Image src = Image.FromStream(ms))
                    {
                        float scale = Math.Min(480f / src.Width, 270f / src.Height);
                        if (scale > 1f) scale = 1f;
                        int w = Math.Max(1, (int)(src.Width * scale));
                        int h = Math.Max(1, (int)(src.Height * scale));
                        Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb);
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, 0, 0, w, h);
                        }
                        _img = b;
                    }
                }
                catch { _img = null; }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath clip = Theme.RoundRect(r, 10))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                using (SolidBrush b = new SolidBrush(Theme.P.BtnSoft)) g.FillRectangle(b, r);
                if (_img != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        if (_fit == "fill")
                        {
                            float sx = (float)Width / _img.Width;
                            float sy = (float)Height / _img.Height;
                            float s = Math.Max(sx, sy);
                            int dw = (int)(_img.Width * s);
                            int dh = (int)(_img.Height * s);
                            int dx = (Width - dw) / 2;
                            int dy = (Height - dh) / 2;
                            g.DrawImage(_img, new Rectangle(dx, dy, dw, dh), 0, 0, _img.Width, _img.Height, GraphicsUnit.Pixel, ia);
                        }
                        else if (_fit == "stretch")
                        {
                            g.DrawImage(_img, new Rectangle(0, 0, Width, Height), 0, 0, _img.Width, _img.Height, GraphicsUnit.Pixel, ia);
                        }
                        else if (_fit == "tile")
                        {
                            float scale = 0.4f;
                            int tw = Math.Max(8, (int)(_img.Width * scale));
                            int th = Math.Max(8, (int)(_img.Height * scale));
                            using (TextureBrush tb = new TextureBrush(_img, new Rectangle(0, 0, _img.Width, _img.Height), ia))
                            {
                                tb.ResetTransform();
                                tb.ScaleTransform((float)tw / _img.Width, (float)th / _img.Height);
                                g.FillRectangle(tb, r);
                            }
                        }
                        else
                        {
                            float scale = Math.Min((float)Width / _img.Width, (float)Height / _img.Height);
                            int dw = (int)(_img.Width * scale);
                            int dh = (int)(_img.Height * scale);
                            int dx = (Width - dw) / 2;
                            int dy = (Height - dh) / 2;
                            g.DrawImage(_img, new Rectangle(dx, dy, dw, dh), 0, 0, _img.Width, _img.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                }
                else
                {
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        using (SolidBrush tb = new SolidBrush(Theme.P.Muted))
                            g.DrawString("暂无壁纸预览", Font, tb, r, sf);
                    }
                }
                g.Restore(st);
            }
            Theme.DrawRound(g, Theme.P.CardBorder, r, 10, 1f);
        }

        protected override void Dispose(bool disposing)
        {
            Theme.Changed -= OnTheme;
            if (disposing && _img != null) { _img.Dispose(); _img = null; }
            base.Dispose(disposing);
        }
    }
}