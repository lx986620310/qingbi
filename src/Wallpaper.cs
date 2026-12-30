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

    public class BingItem
    {
        public string Id = "";
        public string Source = "bing";
        public string Title = "";
        public string Copyright = "";
        public string Date = "";
        public string PreviewUrl = "";
        public string UhdUrl = "";
        public string PreviewFile = "";
        public string UhdFile = "";
    }

    public static class BingService
    {
        const string Api = "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=0&n=8&mkt=zh-CN";

        static BingService()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
            }
            catch { }
        }

        public static string MetaFile { get { return System.IO.Path.Combine(Paths.BingDir, "bing.json"); } }

        public static List<BingItem> LoadCache()
        {
            List<BingItem> list = new List<BingItem>();
            try
            {
                if (!File.Exists(MetaFile)) return list;
                string json = File.ReadAllText(MetaFile, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                List<BingItem> cached = ser.Deserialize<List<BingItem>>(json);
                if (cached == null) return list;
                foreach (BingItem it in cached)
                {
                    it.Source = "bing";
                    if (string.IsNullOrEmpty(it.Id)) it.Id = it.Date;
                    it.PreviewFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + it.Date + ".jpg");
                    it.UhdFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + it.Date + "_uhd.jpg");
                    if (File.Exists(it.PreviewFile)) list.Add(it);
                }
            }
            catch { }
            return list;
        }

        static void SaveCache(List<BingItem> items)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(MetaFile, ser.Serialize(items), Encoding.UTF8);
            }
            catch { }
        }

        public static List<BingItem> FetchList()
        {
            List<BingItem> result = new List<BingItem>();
            using (WebClient wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers["User-Agent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) QingBi/1.0";
                string json = wc.DownloadString(Api);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("images")) return result;
                object[] arr = root["images"] as object[];
                if (arr == null) return result;
                HashSet<string> seen = new HashSet<string>();
                foreach (object o in arr)
                {
                    Dictionary<string, object> d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    string urlbase = GetStr(d, "urlbase");
                    string date = GetStr(d, "startdate");
                    if (urlbase == "" || date == "" || seen.Contains(date)) continue;
                    seen.Add(date);
                    BingItem it = new BingItem();
                    it.Id = date;
                    it.Source = "bing";
                    it.Title = GetStr(d, "title");
                    it.Copyright = GetStr(d, "copyright");
                    it.Date = date;
                    it.PreviewUrl = "https://cn.bing.com" + urlbase + "_1920x1080.jpg";
                    it.UhdUrl = "https://cn.bing.com" + urlbase + "_UHD.jpg";
                    it.PreviewFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + date + ".jpg");
                    it.UhdFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + date + "_uhd.jpg");
                    result.Add(it);
                }
            }
            if (result.Count > 0) SaveCache(result);
            return result;
        }

        static string GetStr(Dictionary<string, object> d, string key)
        {
            if (!d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        public static void EnsurePreview(BingItem it)
        {
            if (File.Exists(it.PreviewFile) && new FileInfo(it.PreviewFile).Length > 2000) return;
            DownloadFile(it.PreviewUrl, it.PreviewFile);
        }

        public static string EnsureUhd(BingItem it)
        {
            if (File.Exists(it.UhdFile) && new FileInfo(it.UhdFile).Length > 2000) return it.UhdFile;
            try
            {
                DownloadFile(it.UhdUrl, it.UhdFile);
                return it.UhdFile;
            }
            catch
            {
                EnsurePreview(it);
                return it.PreviewFile;
            }
        }

        public static void DownloadFile(string url, string dest)
        {
            string tmp = dest + ".part";
            using (WebClient wc = new WebClient())
            {
                wc.Encoding = Encoding.UTF8;
                wc.Headers["User-Agent"] = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) QingBi/1.0";
                wc.DownloadFile(url, tmp);
            }
            if (File.Exists(dest)) File.Delete(dest);
            File.Move(tmp, dest);
        }
    }

    public class WallCategory
    {
        public string Key = "";
        public string Name = "";
        public string Cid = "";

        public WallCategory(string key, string name, string cid)
        {
            Key = key;
            Name = name;
            Cid = cid;
        }
    }

    public static class OnlineService
    {
        const string Ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) QingBi/1.0";

        static readonly WallCategory[] AllCategories = new WallCategory[]
        {
            new WallCategory("recommend", "推荐", ""),
            new WallCategory("bing", "必应每日", ""),
            new WallCategory("landscape", "风景", "9"),
            new WallCategory("anime", "动漫", "26"),
            new WallCategory("game", "游戏", "5"),
            new WallCategory("animal", "动物", "14"),
            new WallCategory("beauty", "美女专区", "6"),
            new WallCategory("car", "汽车", "12"),
            new WallCategory("fresh", "小清新", "15"),
            new WallCategory("cool", "炫酷", "10"),
            new WallCategory("love", "爱情", "30"),
            new WallCategory("sports", "体育", "16"),
            new WallCategory("military", "军事", "22"),
            new WallCategory("text", "文字", "35"),
            new WallCategory("minimal", "简约4K", ""),
            new WallCategory("4k", "4K专区", "36")
        };

        // 随软件附带的轻量简约 4K 壁纸（放在程序目录的 精选壁纸 文件夹）
        static readonly string[][] BuiltinMinimal = new string[][]
        {
            new string[] { "01_晨雾渐变.jpg", "晨雾渐变" },
            new string[] { "02_暖沙拱门.jpg", "暖沙拱门" },
            new string[] { "03_暗夜金岭.jpg", "暗夜金岭" },
            new string[] { "04_森系叶影.jpg", "森系叶影" },
            new string[] { "05_白墙光影.jpg", "白墙光影" },
            new string[] { "06_莫兰迪色块.jpg", "莫兰迪色块" },
            new string[] { "07_远山暮色.jpg", "远山暮色" },
            new string[] { "08_海盐波纹.jpg", "海盐波纹" },
            new string[] { "09_落日渐层.jpg", "落日渐层" },
            new string[] { "10_墨线极简.jpg", "墨线极简" }
        };

        static List<BingItem> LoadBuiltinMinimal()
        {
            List<BingItem> list = new List<BingItem>();
            for (int i = 0; i < BuiltinMinimal.Length; i++)
            {
                string file = System.IO.Path.Combine(Paths.BuiltinWallDir, BuiltinMinimal[i][0]);
                if (!File.Exists(file)) continue;
                BingItem it = new BingItem();
                it.Id = string.Format("min_{0:00}", i + 1);
                it.Source = "builtin";
                it.Date = it.Id;
                it.Title = BuiltinMinimal[i][1];
                it.Copyright = "3840×2160 · 简约 4K";
                it.PreviewUrl = "";
                it.UhdUrl = "";
                it.PreviewFile = file;
                it.UhdFile = file;
                list.Add(it);
            }
            return list;
        }

        // 推荐页混排：每个分类取 6 张 + 必应每日 8 张
        static readonly string[][] RecommendCats = new string[][]
        {
            new string[] { "9", "风景" },
            new string[] { "26", "动漫" },
            new string[] { "14", "动物" },
            new string[] { "5", "游戏" },
            new string[] { "12", "汽车" },
            new string[] { "15", "小清新" }
        };

        public static WallCategory[] Categories { get { return AllCategories; } }

        public static WallCategory Find(string key)
        {
            foreach (WallCategory c in AllCategories)
                if (c.Key == key) return c;
            return null;
        }

        public static string CardKey(BingItem it)
        {
            if (it == null) return "";
            if (it.Source == "360") return "360:" + it.Id;
            if (it.Source == "builtin") return "min:" + it.Id;
            return "bing:" + it.Id;
        }

        static string CacheFile(string key)
        {
            // 4K 专区启用新缓存版本，避免继续显示旧版纯在线列表
            if (key == "4k") key = "4k_v2";
            return System.IO.Path.Combine(Paths.OnlineCacheDir, "cache_" + key + ".json");
        }

        public static List<BingItem> LoadCache(string key)
        {
            if (key == "bing") return BingService.LoadCache();
            List<BingItem> list = new List<BingItem>();
            try
            {
                string file = CacheFile(key);
                if (!File.Exists(file)) return list;
                string json = File.ReadAllText(file, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                List<BingItem> cached = ser.Deserialize<List<BingItem>>(json);
                if (cached == null) return list;
                foreach (BingItem it in cached)
                {
                    if (it == null || string.IsNullOrEmpty(it.Id)) continue;
                    if (it.Source == "360")
                    {
                        it.PreviewFile = System.IO.Path.Combine(Paths.Online360Dir, "360_" + it.Id + ".jpg");
                        it.UhdFile = System.IO.Path.Combine(Paths.Online360Dir, "360_" + it.Id + "_full.jpg");
                    }
                    else if (it.Source == "builtin")
                    {
                        string bf = System.IO.Path.Combine(Paths.BuiltinWallDir, System.IO.Path.GetFileName(it.PreviewFile ?? ""));
                        it.PreviewFile = bf;
                        it.UhdFile = bf;
                    }
                    else
                    {
                        it.Source = "bing";
                        it.PreviewFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + it.Date + ".jpg");
                        it.UhdFile = System.IO.Path.Combine(Paths.BingDir, "bing_" + it.Date + "_uhd.jpg");
                    }
                    if (File.Exists(it.PreviewFile)) list.Add(it);
                }
            }
            catch { }
            return list;
        }

        public static void SaveCache(string key, List<BingItem> items)
        {
            if (key == "bing" || items == null) return;
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(items);
                string file = CacheFile(key);
                string tmp = file + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(file)) File.Delete(file);
                File.Move(tmp, file);
            }
            catch { }
        }

        public static List<BingItem> Fetch(string key, int page)
        {
            if (key == "bing") return BingService.FetchList();
            WallCategory cat = Find(key);
            if (cat == null) return new List<BingItem>();

            if (key == "minimal")
            {
                List<BingItem> simple = LoadBuiltinMinimal();
                if (simple.Count > 0) return simple;
                return Fetch360("36", "简约4K", 24, 0);
            }

            if (key == "4k")
            {
                // 每批混入 1~4 张随软件附带的简约 4K 壁纸，5 批共 10 张不重复；在线 4K 壁纸补足 24 张
                int[] simpleStart = { 0, 4, 6, 8, 9 };
                int[] simpleCount = { 4, 2, 2, 1, 1 };
                int p = page % 5;
                List<BingItem> simple = LoadBuiltinMinimal();
                List<BingItem> picked = new List<BingItem>();
                for (int i = 0; i < simpleCount[p]; i++)
                {
                    int idx = simpleStart[p] + i;
                    if (idx < simple.Count) picked.Add(simple[idx]);
                }
                List<BingItem> online = null;
                try { online = Fetch360("36", "4K专区", Math.Max(1, 24 - picked.Count), p * 24); }
                catch { if (picked.Count == 0) throw; }
                List<BingItem> mixed = new List<BingItem>();
                mixed.AddRange(picked);
                if (online != null) mixed.AddRange(online);
                return mixed;
            }

            if (key == "recommend")
            {
                int n = RecommendCats.Length;
                List<BingItem>[] parts = new List<BingItem>[n + 1];
                string[] errs = new string[n + 1];
                Thread[] threads = new Thread[n + 1];
                int start = (page % 8) * 6;

                threads[0] = new Thread(delegate()
                {
                    try { parts[0] = BingService.FetchList(); }
                    catch (Exception ex) { errs[0] = ex.Message; }
                });
                for (int i = 0; i < n; i++)
                {
                    int idx = i + 1;
                    string cid = RecommendCats[i][0];
                    string cname = RecommendCats[i][1];
                    int st = start;
                    threads[idx] = new Thread(delegate()
                    {
                        try { parts[idx] = Fetch360(cid, cname, 6, st); }
                        catch (Exception ex) { errs[idx] = ex.Message; }
                    });
                }
                foreach (Thread th in threads) { th.IsBackground = true; th.Start(); }
                foreach (Thread th in threads) th.Join(15000);

                List<BingItem> result = new List<BingItem>();
                HashSet<string> seen = new HashSet<string>();
                string lastErr = null;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] != null && parts[i].Count > 0) AddUnique(result, seen, parts[i]);
                    if (errs[i] != null) lastErr = errs[i];
                }
                if (result.Count == 0) throw new Exception(lastErr ?? "网络不可用");
                return result;
            }

            return Fetch360(cat.Cid, cat.Name, 24, (page % 5) * 24);
        }

        static void AddUnique(List<BingItem> dest, HashSet<string> seen, List<BingItem> src)
        {
            foreach (BingItem it in src)
            {
                string k = CardKey(it);
                if (seen.Contains(k)) continue;
                seen.Add(k);
                dest.Add(it);
            }
        }

        static List<BingItem> Fetch360(string cid, string catName, int count, int start)
        {
            List<BingItem> result = new List<BingItem>();
            string url = "http://wallpaper.apc.360.cn/index.php?c=WallPaper&a=getAppsByCategory&from=360chrome&cid="
                + cid + "&start=" + start + "&count=" + count;
            string json = HttpGet(url);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null) return result;
            string errno = GetStr(root, "errno");
            if (errno != "" && errno != "0")
                throw new Exception(GetStr(root, "errmsg"));
            object[] arr = root.ContainsKey("data") ? root["data"] as object[] : null;
            if (arr == null) return result;

            HashSet<string> seen = new HashSet<string>();
            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string id = GetStr(d, "id");
                if (id == "" || seen.Contains(id)) continue;
                seen.Add(id);

                string full = ToHttps(GetStr(d, "url"));
                string prev = ToHttps(GetStr(d, "img_1366_768"));
                if (prev == "") prev = ToHttps(GetStr(d, "img_1600_900"));
                if (prev == "") prev = ToHttps(GetStr(d, "url_thumb"));
                if (full == "") full = prev;
                if (prev == "") prev = full;
                if (full == "" || prev == "") continue;

                BingItem it = new BingItem();
                it.Id = id;
                it.Source = "360";
                it.Date = id;
                it.Title = BuildTitle(GetStr(d, "utag"), catName);
                string res = GetStr(d, "resolution");
                it.Copyright = (res == "" ? "高清" : res.Replace("x", "×")) + " · 360壁纸";
                it.PreviewUrl = prev;
                it.UhdUrl = full;
                it.PreviewFile = System.IO.Path.Combine(Paths.Online360Dir, "360_" + id + ".jpg");
                it.UhdFile = System.IO.Path.Combine(Paths.Online360Dir, "360_" + id + "_full.jpg");
                result.Add(it);
            }
            return result;
        }

        static string BuildTitle(string utag, string catName)
        {
            StringBuilder sb = new StringBuilder();
            string[] parts = (utag ?? "").Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length && sb.Length < 14; i++)
            {
                string p = parts[i].Replace("_", "").Trim();
                if (p == "" || p == "全部") continue;
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(p);
            }
            string t = sb.ToString();
            if (t == "") t = catName + "壁纸";
            if (t.Length > 18) t = t.Substring(0, 18);
            return t;
        }

        static string ToHttps(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            url = url.Trim();
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "https://" + url.Substring(7);
            return url;
        }

        static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        public static void EnsurePreview(BingItem it)
        {
            if (it.Source == "builtin") return;
            if (it.Source != "360") { BingService.EnsurePreview(it); return; }
            if (File.Exists(it.PreviewFile) && new FileInfo(it.PreviewFile).Length > 2000) return;
            DownloadFile(it.PreviewUrl, it.PreviewFile);
        }

        public static string EnsureFull(BingItem it)
        {
            if (it.Source == "builtin")
                return (File.Exists(it.UhdFile) ? it.UhdFile : it.PreviewFile);
            if (it.Source != "360") return BingService.EnsureUhd(it);
            if (File.Exists(it.UhdFile) && new FileInfo(it.UhdFile).Length > 2000) return it.UhdFile;
            try
            {
                DownloadFile(it.UhdUrl, it.UhdFile);
                return it.UhdFile;
            }
            catch
            {
                EnsurePreview(it);
                return it.PreviewFile;
            }
        }

        static string HttpGet(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = Ua;
            req.Timeout = 12000;
            req.ReadWriteTimeout = 15000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static void DownloadFile(string url, string dest)
        {
            string tmp = dest + ".part";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = Ua;
                req.Timeout = 15000;
                req.ReadWriteTimeout = 30000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                {
                    byte[] buf = new byte[32768];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                }
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(tmp, dest);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); }
                catch { }
                throw;
            }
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