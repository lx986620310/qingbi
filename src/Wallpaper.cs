using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace QingBi
{
    public static class Native
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint uAction, uint uParam, string lpvParam, uint fuWinIni);

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint uAction, uint uParam, StringBuilder lpvParam, uint fuWinIni);

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint uAction, uint uParam, ref uint lpvParam, uint fuWinIni);

        const uint SPI_SETDESKWALLPAPER = 0x0014;
        const uint SPI_GETDESKWALLPAPER = 0x0073;
        const uint SPIF_UPDATEINIFILE = 0x01;
        const uint SPIF_SENDCHANGE = 0x02;

        public static string GetCurrentWallpaper()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("WallPaper");
                        if (v != null && !string.IsNullOrEmpty(v.ToString())) return v.ToString();
                    }
                }
            }
            catch { }
            try
            {
                StringBuilder sb = new StringBuilder(520);
                if (SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0) && sb.Length > 0)
                    return sb.ToString();
            }
            catch { }
            return "";
        }

        public static void SetWallpaper(string path, string fit)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new FileNotFoundException("壁纸文件不存在", path);

            string style = "10";
            string tile = "0";
            switch (fit)
            {
                case "fit": style = "6"; break;
                case "stretch": style = "2"; break;
                case "center": style = "0"; break;
                case "tile": style = "0"; tile = "1"; break;
                default: style = "10"; break;
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
            {
                if (k != null)
                {
                    k.SetValue("WallpaperStyle", style, RegistryValueKind.String);
                    k.SetValue("TileWallpaper", tile, RegistryValueKind.String);
                }
            }
            if (!SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
            {
                int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                throw new Exception("设置壁纸失败（错误码 " + err + "）");
            }
        }
    }

    public static class Paths
    {
        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QingBi");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string ConfigFile { get { return Path.Combine(DataDir, "config.json"); } }
        public static string BingDir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "bing");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static string Online360Dir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "online360");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static string OnlineCacheDir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "online");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static string OnlineCC0Dir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "cc0");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static string PexelsLocalDir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "pexels");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
        public static string PexelsBundleDir
        {
            get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Pexels壁纸"); }
        }
        public static string DonateWechatFile { get { return System.IO.Path.Combine(DataDir, "donate_wechat.png"); } }
        public static string DonateAlipayFile { get { return System.IO.Path.Combine(DataDir, "donate_alipay.png"); } }
        public static string ToolsDir
        {
            get
            {
                string dir = System.IO.Path.Combine(DataDir, "tools");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string BuiltinWallDir
        {
            get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "精选壁纸"); }
        }

        public static string LibraryDir
        {
            get
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "轻壁");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }

    public class AppConfig
    {
        public List<string> Folders = new List<string>();
        public List<string> Favorites = new List<string>();
        public int IntervalMin = 30;
        public bool AutoPlay = true;
        public bool Shuffle = true;
        public string Fit = "fill";
        public string Source = "local";
        public bool AutoStart = false;
        public bool MinToTray = true;
        public bool ThemeDark = true;
        public string LastBingDate = "";
        public bool TrayHintShown = false;
        public bool FirstRunDone = false;

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(Paths.ConfigFile))
                {
                    string json = File.ReadAllText(Paths.ConfigFile, Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppConfig c = ser.Deserialize<AppConfig>(json);
                    if (c != null)
                    {
                        if (c.Folders == null) c.Folders = new List<string>();
                        if (c.Favorites == null) c.Favorites = new List<string>();
                        if (string.IsNullOrEmpty(c.Fit)) c.Fit = "fill";
                        if (string.IsNullOrEmpty(c.Source)) c.Source = "local";
                        if (c.Source == "bing") c.Source = "cc0";
                        if (c.Source != "local" && c.Source != "cc0") c.Source = "local";
                        if (c.IntervalMin < 1) c.IntervalMin = 30;
                        return c;
                    }
                }
            }
            catch { }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                string tmp = Paths.ConfigFile + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(Paths.ConfigFile)) File.Delete(Paths.ConfigFile);
                File.Move(tmp, Paths.ConfigFile);
            }
            catch { }
        }
    }

    public static class AutoStart
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "QingBi";

        public static void Apply(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (k == null) return;
                    if (enable) k.SetValue(ValueName, "\"" + exePath + "\" --minimized", RegistryValueKind.String);
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    if (k == null) return false;
                    return k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }
    }

    public static class ImageUtil
    {
        public static Bitmap LoadThumbnail(string path, int tw, int th)
        {
            byte[] data = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(data))
            using (Image img = Image.FromStream(ms))
            {
                Bitmap bmp = new Bitmap(tw, th, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(bmp))
                using (ImageAttributes ia = new ImageAttributes())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    float sx = (float)tw / img.Width;
                    float sy = (float)th / img.Height;
                    float s = Math.Max(sx, sy);
                    int sw = (int)(tw / s);
                    int sh = (int)(th / s);
                    if (sw < 1) sw = 1;
                    if (sh < 1) sh = 1;
                    int ox = (img.Width - sw) / 2;
                    int oy = (img.Height - sh) / 2;
                    g.DrawImage(img, new Rectangle(0, 0, tw, th), ox, oy, sw, sh, GraphicsUnit.Pixel, ia);
                }
                return bmp;
            }
        }

        public static string PrettyName(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            try
            {
                int i = 0;
                while (i < name.Length && (char.IsDigit(name[i]) || name[i] == ' ' || name[i] == '_' || name[i] == '-' || name[i] == '.')) i++;
                if (i > 0 && i < name.Length && char.IsDigit(name[0])) return name.Substring(i).Trim();
            }
            catch { }
            return name;
        }

        public static bool IsImageExt(string path)
        {
            string e = (System.IO.Path.GetExtension(path) ?? "").ToLowerInvariant();
            return e == ".jpg" || e == ".jpeg" || e == ".png" || e == ".bmp" || e == ".gif" || e == ".tif" || e == ".tiff";
        }
    }
}