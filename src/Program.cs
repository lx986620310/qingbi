using System;
using System.Drawing;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("轻壁 · 轻量桌面壁纸")]
[assembly: AssemblyDescription("轻壁 · 轻量桌面壁纸 v1.6")]
[assembly: AssemblyProduct("轻壁")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]

namespace QingBi
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool startMinimized = false;
            string startPage = "local";
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase)) startMinimized = true;
                    else if (a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase)) startPage = a.Substring(7).Trim().ToLowerInvariant();
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\QingBiWallpaperSingleInstance", out createdNew))
            {
                if (!createdNew) return;

                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
                    ServicePointManager.DefaultConnectionLimit = 8;
                }
                catch { }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppConfig cfg = AppConfig.Load();
                Theme.SetDark(cfg.ThemeDark);
                Application.Run(new MainForm(cfg, startMinimized, startPage));
            }
        }
    }
}