using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace QingBi
{
    public class BingItem
    {
        public string Id = "";
        public string Source = "pexels";
        public string Category = "";
        public string Title = "";
        public string Copyright = "";
        public string Date = "";
        public string PreviewUrl = "";
        public string UhdUrl = "";
        public string PreviewFile = "";
        public string UhdFile = "";
        public int Width = 0;
        public int Height = 0;
        public string Author = "";
    }

    public class WallCategory
    {
        public string Key = "";
        public string Name = "";
        public string Query = "";

        public WallCategory(string key, string name, string query)
        {
            Key = key;
            Name = name;
            Query = query;
        }
    }

    public class PexelsManifest
    {
        public int version = 1;
        public string date = "";
        public List<BingItem> items = new List<BingItem>();
        public Dictionary<string, int> cursors = new Dictionary<string, int>();
    }

    // 在线精选：使用 Pexels（https://www.pexels.com）的分类壁纸。
    // 软件随包附带 100 张 Pexels 精选壁纸（按 11 个分类整理），每天再自动从 Pexels 抓取 10 张新图加入本地图库。
    // Pexels 图片适用 Pexels License：免费可商用、无需署名，版权归摄影师与 Pexels 所有，请勿原样转售。
    public static class OnlineService
    {
        const string Ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        const string PexelsApi = "https://www.pexels.com/en-us/api/v3/search/photos?";
        const string PexelsSecret = "H2jk9uKnhRmL6WPwh89zBezWvr";
        const string PexelsLicenseText = "Pexels License · 免费可商用 · 无需署名";

        static readonly WallCategory[] AllCategories = new WallCategory[]
        {
            new WallCategory("recommend", "推荐", ""),
            new WallCategory("landscape", "风景", "mountain lake landscape"),
            new WallCategory("nature", "自然", "nature waterfall forest"),
            new WallCategory("animal", "动物", "wild animals"),
            new WallCategory("beauty", "美女专区", "woman portrait outdoors"),
            new WallCategory("car", "汽车", "sports car"),
            new WallCategory("fresh", "小清新", "spring flowers"),
            new WallCategory("abstract", "炫酷", "abstract colorful"),
            new WallCategory("space", "星空", "starry night sky"),
            new WallCategory("architecture", "建筑", "modern architecture"),
            new WallCategory("minimal", "简约4K", "minimalist"),
            new WallCategory("4k", "4K专区", "4k nature")
        };

        // 每天从 11 个实体分类里轮换挑 10 个，各新增 1 张，共 +10 张
        static readonly string[] DailyKeys = new string[]
        {
            "landscape", "nature", "animal", "beauty", "car", "fresh",
            "abstract", "space", "architecture", "minimal", "4k"
        };

        static readonly string[] RecommendQueries = new string[]
        {
            "mountain lake landscape", "abstract colorful", "starry night sky", "modern architecture"
        };

        static readonly string[] BundleCategoryOrder = new string[]
        {
            "landscape", "nature", "animal", "beauty", "car", "fresh",
            "abstract", "space", "architecture", "minimal", "4k"
        };

        // 随软件附带的原创简约 4K 壁纸（AI 生成，项目原创，CC0 公共领域）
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

        // 随软件附带的原创 AI 分类壁纸（CC0），在 Pexels 包缺失时作为最后兜底
        static readonly string[][] FallbackFiles = new string[][]
        {
            new string[] { "landscape", "11_雪山晨雾.jpg", "雪山晨雾" },
            new string[] { "nature", "17_春日花语.jpg", "春日花语" },
            new string[] { "animal", "14_雪林红狐.jpg", "雪林红狐" },
            new string[] { "beauty", "15_花间人像.jpg", "花间人像" },
            new string[] { "car", "16_海岸跑车.jpg", "海岸跑车" },
            new string[] { "fresh", "17_春日花语.jpg", "春日花语" },
            new string[] { "abstract", "18_霓虹光波.jpg", "霓虹光波" },
            new string[] { "space", "12_银河沙漠.jpg", "银河沙漠" },
            new string[] { "architecture", "13_现代建筑.jpg", "现代建筑" }
        };

        static readonly object BundleLock = new object();
        static readonly object DailyIoLock = new object();
        static readonly object DailyUpdateLock = new object();
        static PexelsManifest bundleRawCache = null;
        static List<BingItem> bundleResolvedCache = null;

        static OnlineService()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192);
                ServicePointManager.DefaultConnectionLimit = 16;
            }
            catch { }
        }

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
            if (it.Source == "builtin") return "min:" + it.Id;
            return "px:" + it.Id;
        }

        public static string DailyFile
        {
            get { return Path.Combine(Paths.PexelsLocalDir, "daily.json"); }
        }

        public static string TodayKey()
        {
            return DateTime.Now.ToString("yyyyMMdd");
        }

        // ---------- 本地清单（随包 100 张 + 每日新增） ----------

        static PexelsManifest ReadBundleRaw()
        {
            lock (BundleLock)
            {
                if (bundleRawCache != null) return bundleRawCache;
                PexelsManifest m = new PexelsManifest();
                try
                {
                    string file = Path.Combine(Paths.PexelsBundleDir, "index.json");
                    if (File.Exists(file))
                    {
                        string json = File.ReadAllText(file, Encoding.UTF8);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        m = ser.Deserialize<PexelsManifest>(json);
                    }
                }
                catch { m = null; }
                if (m == null) m = new PexelsManifest();
                if (m.items == null) m.items = new List<BingItem>();
                if (m.cursors == null) m.cursors = new Dictionary<string, int>();
                bundleRawCache = m;
                return m;
            }
        }

        static List<BingItem> ResolveBundleItems()
        {
            lock (BundleLock)
            {
                if (bundleResolvedCache != null) return bundleResolvedCache;
                List<BingItem> list = new List<BingItem>();
                PexelsManifest raw = ReadBundleRaw();
                foreach (BingItem it in raw.items)
                {
                    if (it == null || string.IsNullOrEmpty(it.Id)) continue;
                    string name = Path.GetFileName(it.PreviewFile ?? "");
                    if (name == "") name = "pexels_" + it.Id + ".jpg";
                    string full = Path.Combine(Paths.PexelsBundleDir, name);
                    if (!File.Exists(full)) continue;
                    it.Source = "pexels";
                    it.PreviewFile = full;
                    it.UhdFile = full;
                    if (string.IsNullOrEmpty(it.Category)) it.Category = "landscape";
                    if (string.IsNullOrEmpty(it.Copyright)) it.Copyright = "Pexels License · 摄影：" + (it.Author ?? "Pexels 摄影师");
                    list.Add(it);
                }
                bundleResolvedCache = list;
                return list;
            }
        }

        static PexelsManifest ReadDailyRaw()
        {
            lock (DailyIoLock)
            {
                PexelsManifest m = null;
                try
                {
                    string file = DailyFile;
                    if (File.Exists(file))
                    {
                        string json = File.ReadAllText(file, Encoding.UTF8);
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        m = ser.Deserialize<PexelsManifest>(json);
                    }
                }
                catch { m = null; }
                if (m == null) m = new PexelsManifest();
                if (m.items == null) m.items = new List<BingItem>();
                if (m.cursors == null) m.cursors = new Dictionary<string, int>();
                return m;
            }
        }

        static List<BingItem> ResolveDailyItems(PexelsManifest raw)
        {
            List<BingItem> list = new List<BingItem>();
            if (raw == null || raw.items == null) return list;
            foreach (BingItem it in raw.items)
            {
                if (it == null || string.IsNullOrEmpty(it.Id)) continue;
                string name = Path.GetFileName(it.PreviewFile ?? "");
                if (name == "") name = "pexels_" + it.Id + ".jpg";
                string full = Path.Combine(Paths.PexelsLocalDir, name);
                if (!File.Exists(full)) continue;
                it.Source = "pexels";
                it.PreviewFile = full;
                it.UhdFile = full;
                if (string.IsNullOrEmpty(it.Category)) it.Category = "landscape";
                if (string.IsNullOrEmpty(it.Copyright)) it.Copyright = "Pexels License · 摄影：" + (it.Author ?? "Pexels 摄影师");
                list.Add(it);
            }
            return list;
        }

        static List<BingItem> LoadDailyForDisplay()
        {
            return ResolveDailyItems(ReadDailyRaw());
        }

        static void SaveDailyRaw(PexelsManifest m)
        {
            if (m == null) return;
            lock (DailyIoLock)
            {
                try
                {
                    PexelsManifest copy = new PexelsManifest();
                    copy.version = 1;
                    copy.date = m.date ?? "";
                    copy.cursors = new Dictionary<string, int>();
                    if (m.cursors != null)
                        foreach (KeyValuePair<string, int> kv in m.cursors) copy.cursors[kv.Key] = kv.Value;
                    copy.items = new List<BingItem>();
                    foreach (BingItem it in m.items)
                    {
                        if (it == null) continue;
                        BingItem c = new BingItem();
                        c.Id = it.Id;
                        c.Source = "pexels";
                        c.Category = it.Category;
                        c.Title = it.Title;
                        c.Copyright = it.Copyright;
                        c.Date = it.Date;
                        c.PreviewUrl = it.PreviewUrl;
                        c.UhdUrl = it.UhdUrl;
                        c.PreviewFile = Path.GetFileName(it.PreviewFile ?? "");
                        c.UhdFile = Path.GetFileName(it.UhdFile ?? c.PreviewFile);
                        c.Width = it.Width;
                        c.Height = it.Height;
                        c.Author = it.Author;
                        copy.items.Add(c);
                    }
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    string json = ser.Serialize(copy);
                    string file = DailyFile;
                    string tmp = file + ".tmp";
                    File.WriteAllText(tmp, json, Encoding.UTF8);
                    if (File.Exists(file)) File.Delete(file);
                    File.Move(tmp, file);
                }
                catch { }
            }
        }

        public static string LastDailyUpdateDate()
        {
            PexelsManifest daily = ReadDailyRaw();
            if (!string.IsNullOrEmpty(daily.date)) return daily.date;
            return ReadBundleRaw().date ?? "";
        }

        public static int TodayAddedCount(string key)
        {
            string today = TodayKey();
            PexelsManifest daily = ReadDailyRaw();
            int n = 0;
            foreach (BingItem it in daily.items)
            {
                if (it == null || it.Date != today) continue;
                if (key == "recommend" || it.Category == key) n++;
            }
            return n;
        }

        public static bool IsDailyUpdateDue()
        {
            string today = TodayKey();
            return string.CompareOrdinal(LastDailyUpdateDate(), today) < 0;
        }

        static void AddUnique(List<BingItem> dest, HashSet<string> seen, List<BingItem> src)
        {
            if (src == null) return;
            foreach (BingItem it in src)
            {
                if (it == null) continue;
                string k = CardKey(it);
                if (seen.Contains(k)) continue;
                seen.Add(k);
                dest.Add(it);
            }
        }

        static List<BingItem> LoadLocalItems(string key)
        {
            if (key == "recommend") return LoadRecommend();
            List<BingItem> result = new List<BingItem>();
            HashSet<string> seen = new HashSet<string>();
            List<BingItem> daily = LoadDailyForDisplay();
            List<BingItem> bundle = ResolveBundleItems();
            List<BingItem> dKey = new List<BingItem>();
            List<BingItem> bKey = new List<BingItem>();
            // 每日新增按时间倒序排在前面
            for (int i = daily.Count - 1; i >= 0; i--)
                if (daily[i].Category == key) dKey.Add(daily[i]);
            foreach (BingItem it in bundle)
                if (it.Category == key) bKey.Add(it);
            AddUnique(result, seen, dKey);
            AddUnique(result, seen, bKey);

            if (key == "minimal" || key == "4k")
                AddUnique(result, seen, LoadBuiltinMinimal());

            if (result.Count == 0) return LoadFallback(key);
            return result;
        }

        static List<BingItem> LoadRecommend()
        {
            List<BingItem> result = new List<BingItem>();
            HashSet<string> seen = new HashSet<string>();
            List<BingItem> daily = LoadDailyForDisplay();
            for (int i = daily.Count - 1; i >= 0 && result.Count < 10; i--)
                AddUnique(result, seen, new List<BingItem>(new BingItem[] { daily[i] }));

            List<BingItem> bundle = ResolveBundleItems();
            Dictionary<string, List<BingItem>> pools = new Dictionary<string, List<BingItem>>();
            foreach (string k in BundleCategoryOrder)
            {
                List<BingItem> pool = new List<BingItem>();
                foreach (BingItem it in bundle) if (it.Category == k) pool.Add(it);
                pools[k] = pool;
            }
            int idx = 0;
            while (result.Count < 30)
            {
                bool any = false;
                foreach (string k in BundleCategoryOrder)
                {
                    List<BingItem> pool = pools[k];
                    if (idx < pool.Count)
                    {
                        any = true;
                        AddUnique(result, seen, new List<BingItem>(new BingItem[] { pool[idx] }));
                        if (result.Count >= 30) break;
                    }
                }
                if (!any) break;
                idx++;
            }
            if (result.Count == 0) return LoadFallback("recommend");
            return result;
        }

        struct BuiltinDef { public string File; public string Title; }
        static BuiltinDef[] BuiltinDefs()
        {
            BuiltinDef[] arr = new BuiltinDef[BuiltinMinimal.Length];
            for (int i = 0; i < BuiltinMinimal.Length; i++)
            {
                arr[i].File = BuiltinMinimal[i][0];
                arr[i].Title = BuiltinMinimal[i][1];
            }
            return arr;
        }

        static List<BingItem> LoadBuiltinMinimal()
        {
            List<BingItem> list = new List<BingItem>();
            BuiltinDef[] defs = BuiltinDefs();
            for (int i = 0; i < defs.Length; i++)
            {
                string file = Path.Combine(Paths.BuiltinWallDir, defs[i].File);
                if (!File.Exists(file)) continue;
                BingItem it = new BingItem();
                it.Id = string.Format("min_{0:00}", i + 1);
                it.Source = "builtin";
                it.Category = "minimal";
                it.Date = it.Id;
                it.Title = defs[i].Title;
                it.Copyright = "原创 AI 壁纸 · CC0 公共领域 · 3840×2160";
                it.PreviewFile = file;
                it.UhdFile = file;
                list.Add(it);
            }
            return list;
        }

        static List<BingItem> LoadFallback(string key)
        {
            List<BingItem> list = new List<BingItem>();
            if (key == "recommend")
            {
                string[][] rec = new string[][]
                {
                    new string[] { "11_雪山晨雾.jpg", "雪山晨雾" },
                    new string[] { "12_银河沙漠.jpg", "银河沙漠" },
                    new string[] { "13_现代建筑.jpg", "现代建筑" },
                    new string[] { "14_雪林红狐.jpg", "雪林红狐" },
                    new string[] { "15_花间人像.jpg", "花间人像" },
                    new string[] { "16_海岸跑车.jpg", "海岸跑车" },
                    new string[] { "17_春日花语.jpg", "春日花语" },
                    new string[] { "18_霓虹光波.jpg", "霓虹光波" },
                    new string[] { "01_晨雾渐变.jpg", "晨雾渐变" },
                    new string[] { "03_暗夜金岭.jpg", "暗夜金岭" }
                };
                for (int i = 0; i < rec.Length; i++)
                    AddBuiltin(list, "rec_" + i, rec[i][0], rec[i][1], "recommend");
                return list;
            }
            foreach (string[] row in FallbackFiles)
            {
                if (row[0] == key)
                {
                    AddBuiltin(list, "cat_" + key, row[1], row[2], key);
                    break;
                }
            }
            if (list.Count == 0) AddBuiltin(list, "cat_" + key, "01_晨雾渐变.jpg", "晨雾渐变", key);
            return list;
        }

        static void AddBuiltin(List<BingItem> list, string id, string file, string title, string key)
        {
            string full = Path.Combine(Paths.BuiltinWallDir, file);
            if (!File.Exists(full)) return;
            BingItem it = new BingItem();
            it.Id = id;
            it.Source = "builtin";
            it.Category = key;
            it.Date = id;
            it.Title = title;
            it.Copyright = "原创 AI 壁纸 · CC0 公共领域";
            it.PreviewFile = full;
            it.UhdFile = full;
            list.Add(it);
        }

        // ---------- 在线缓存（换一批翻页） ----------

        static string CacheFile(string key)
        {
            return Path.Combine(Paths.OnlineCacheDir, "pexels_" + key + ".json");
        }

        public static List<BingItem> LoadCache(string key)
        {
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
                    if (it.Source == "builtin")
                    {
                        string bf = Path.Combine(Paths.BuiltinWallDir, Path.GetFileName(it.PreviewFile ?? ""));
                        if (!File.Exists(bf)) continue;
                        it.PreviewFile = bf;
                        it.UhdFile = bf;
                        list.Add(it);
                    }
                    else
                    {
                        it.Source = "pexels";
                        string name = Path.GetFileName(it.PreviewFile ?? "");
                        string full = Path.Combine(Paths.PexelsLocalDir, name);
                        string uhdName = Path.GetFileName(it.UhdFile ?? name);
                        string uhdFull = Path.Combine(Paths.PexelsLocalDir, uhdName);
                        it.PreviewFile = full;
                        it.UhdFile = uhdFull;
                        if (File.Exists(it.PreviewFile)) list.Add(it);
                    }
                }
            }
            catch { }
            return list;
        }

        public static void SaveCache(string key, List<BingItem> items)
        {
            if (items == null) return;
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

        public static void CleanLegacyCache()
        {
            // 删除旧版必应 / 360 壁纸缓存，避免旧版权图片继续留在本地或显示
            try
            {
                string data = Paths.DataDir;
                string[] dirs = { Path.Combine(data, "bing"), Path.Combine(data, "online360") };
                foreach (string d in dirs)
                {
                    try { if (Directory.Exists(d)) Directory.Delete(d, true); }
                    catch { }
                }
                try
                {
                    string od = Paths.OnlineCacheDir;
                    if (Directory.Exists(od))
                    {
                        foreach (string f in Directory.GetFiles(od, "cache_*.json"))
                        {
                            try { File.Delete(f); } catch { }
                        }
                    }
                }
                catch { }
            }
            catch { }
        }

        // ---------- 对外读取 ----------

        public static List<BingItem> Fetch(string key, int page)
        {
            WallCategory cat = Find(key);
            if (cat == null) return new List<BingItem>();

            if (page <= 0)
                return LoadLocalItems(key);

            // 「换一批」：从 Pexels 搜索下一页，作为在线补充
            string query;
            if (key == "recommend") query = RecommendQueries[Math.Abs(page) % RecommendQueries.Length];
            else query = cat.Query;
            int width = key == "4k" ? 2560 : 1920;
            return FetchPexelsOnline(query, 20, page + 1, key, width);
        }

        // ---------- Pexels 接口 ----------

        static string SetWidth(string url, int width)
        {
            if (string.IsNullOrEmpty(url)) return url;
            if (Regex.IsMatch(url, "[?&]w=\\d+"))
                return Regex.Replace(url, "([?&])w=\\d+", "${1}w=" + width);
            return url + (url.IndexOf('?') >= 0 ? "&" : "?") + "w=" + width;
        }

        static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        static int GetInt(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return 0;
            int n = 0;
            int.TryParse(Convert.ToString(d[key]), out n);
            return n;
        }

        static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return null;
            return d[key] as Dictionary<string, object>;
        }

        static List<BingItem> FetchPexelsOnline(string query, int perPage, int apiPage, string key, int width)
        {
            if (perPage < 1) perPage = 20;
            if (perPage > 24) perPage = 24;
            string url = PexelsApi + "query=" + Uri.EscapeDataString(query) +
                "&page=" + Math.Max(1, apiPage) +
                "&per_page=" + perPage +
                "&orientation=landscape&locale=en-US";
            string json = PexelsHttpGet(url);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            List<BingItem> result = new List<BingItem>();
            if (root == null || !root.ContainsKey("data")) return result;
            object[] arr = root["data"] as object[];
            if (arr == null) return result;
            string today = TodayKey();

            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                Dictionary<string, object> a = GetDict(d, "attributes");
                if (a == null) a = d;
                string id = GetStr(a, "id");
                if (id == "") id = GetStr(d, "id");
                if (id == "") continue;

                int w = GetInt(a, "width");
                int h = GetInt(a, "height");
                if (w > 0 && h > 0 && (w < h || w < 1100)) continue;

                Dictionary<string, object> img = GetDict(a, "image");
                string large = GetStr(img, "large");
                string medium = GetStr(img, "medium");
                if (large == "") continue;
                string full = SetWidth(large, width);
                string prev = medium == "" ? full : SetWidth(medium, 750);

                Dictionary<string, object> user = GetDict(a, "user");
                string author = (GetStr(user, "first_name") + " " + GetStr(user, "last_name")).Trim();
                if (author == "") author = "Pexels 摄影师";

                string title = GetStr(a, "alt").Trim();
                if (title == "") title = GetStr(a, "title").Trim();
                if (title == "") title = "Pexels 精选壁纸";
                title = Regex.Replace(title, "\\s+", " ");
                if (title.Length > 24) title = title.Substring(0, 24).Trim() + "…";

                BingItem it = new BingItem();
                it.Id = id;
                it.Source = "pexels";
                it.Category = key;
                it.Title = title;
                it.Author = author;
                it.Copyright = "Pexels License · 摄影：" + author;
                it.Date = today;
                it.PreviewUrl = prev;
                it.UhdUrl = full;
                it.PreviewFile = Path.Combine(Paths.PexelsLocalDir, "online_" + id + ".jpg");
                it.UhdFile = Path.Combine(Paths.PexelsLocalDir, "online_" + id + "_full.jpg");
                it.Width = w;
                it.Height = h;
                result.Add(it);
            }
            return result;
        }

        static string PexelsHttpGet(string url)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = Ua;
                    req.Accept = "application/json";
                    req.Referer = "https://www.pexels.com/";
                    req.Headers["Secret-Key"] = PexelsSecret;
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 20000;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        return sr.ReadToEnd();
                }
                catch (WebException ex)
                {
                    HttpWebResponse r = ex.Response as HttpWebResponse;
                    int code = r == null ? 0 : (int)r.StatusCode;
                    if (attempt == 0 && (code == 429 || code >= 500))
                    {
                        if (r != null) r.Close();
                        System.Threading.Thread.Sleep(1500);
                        continue;
                    }
                    if (r != null) r.Close();
                    throw new Exception("Pexels 图库暂时不可用（HTTP " + code + "）");
                }
            }
            throw new Exception("Pexels 图库暂时不可用");
        }

        // ---------- 每日自动新增 10 张 ----------

        static string DailyQuery(string key)
        {
            if (key == "minimal") return "minimalist";
            if (key == "4k") return "4k nature";
            WallCategory cat = Find(key);
            return cat == null ? "wallpaper" : cat.Query;
        }

        public static int UpdateDailyIfNeeded(bool force)
        {
            lock (DailyUpdateLock)
            {
                string today = TodayKey();
                PexelsManifest daily = ReadDailyRaw();
                string last = string.IsNullOrEmpty(daily.date) ? (ReadBundleRaw().date ?? "") : daily.date;
                if (!force && string.CompareOrdinal(last, today) >= 0) return 0;

                HashSet<string> existing = new HashSet<string>();
                foreach (BingItem it in ResolveBundleItems()) existing.Add(it.Id);
                foreach (BingItem it in ResolveDailyItems(daily)) existing.Add(it.Id);

                int skip = DateTime.Now.DayOfYear % DailyKeys.Length;
                int added = 0;
                for (int i = 0; i < DailyKeys.Length; i++)
                {
                    if (i == skip) continue;
                    string key = DailyKeys[i];

                    bool alreadyToday = false;
                    foreach (BingItem it in daily.items)
                    {
                        if (it != null && it.Date == today && it.Category == key) { alreadyToday = true; break; }
                    }
                    if (alreadyToday) continue;

                    int cursor = 1;
                    daily.cursors.TryGetValue(key, out cursor);
                    if (cursor < 1) cursor = 1;
                    string query = DailyQuery(key);
                    int width = key == "4k" ? 2560 : 1920;
                    BingItem chosen = null;

                    for (int attempt = 0; attempt < 5 && chosen == null; attempt++)
                    {
                        List<BingItem> cands = null;
                        for (int netTry = 0; netTry < 3 && cands == null; netTry++)
                        {
                            try { cands = FetchPexelsOnline(query, 24, cursor, key, width); }
                            catch
                            {
                                if (netTry < 2) System.Threading.Thread.Sleep(900);
                            }
                        }
                        if (cands == null) break;
                        cursor++;
                        foreach (BingItem c in cands)
                        {
                            if (c == null || string.IsNullOrEmpty(c.Id) || existing.Contains(c.Id)) continue;
                            string localFile = Path.Combine(Paths.PexelsLocalDir, "pexels_" + c.Id + ".jpg");
                            try
                            {
                                if (!File.Exists(localFile) || new FileInfo(localFile).Length < 10000)
                                    DownloadFile(c.UhdUrl, localFile);
                                if (!File.Exists(localFile) || new FileInfo(localFile).Length < 10000) continue;
                                c.PreviewFile = localFile;
                                c.UhdFile = localFile;
                                c.Source = "pexels";
                                c.Category = key;
                                c.Date = today;
                                chosen = c;
                                break;
                            }
                            catch
                            {
                                try { if (File.Exists(localFile)) File.Delete(localFile); }
                                catch { }
                            }
                        }
                    }
                    daily.cursors[key] = cursor;
                    if (chosen != null)
                    {
                        daily.items.Add(chosen);
                        existing.Add(chosen.Id);
                        added++;
                    }
                    daily.version = 1;
                    SaveDailyRaw(daily);
                }

                int todayCount = 0;
                foreach (BingItem it in daily.items)
                    if (it != null && it.Date == today) todayCount++;
                if (todayCount >= 10) daily.date = today;
                daily.version = 1;
                SaveDailyRaw(daily);
                return added;
            }
        }

        // ---------- 图片下载 ----------

        public static void EnsurePreview(BingItem it)
        {
            if (it == null) return;
            if (it.Source == "builtin") return;
            if (!string.IsNullOrEmpty(it.PreviewFile) && File.Exists(it.PreviewFile) && new FileInfo(it.PreviewFile).Length > 2000) return;
            if (string.IsNullOrEmpty(it.PreviewUrl)) throw new Exception("没有预览图地址");
            DownloadFile(it.PreviewUrl, it.PreviewFile);
        }

        public static string EnsureFull(BingItem it)
        {
            if (it.Source == "builtin")
                return (File.Exists(it.UhdFile) ? it.UhdFile : it.PreviewFile);
            if (!string.IsNullOrEmpty(it.UhdFile) && File.Exists(it.UhdFile) && new FileInfo(it.UhdFile).Length > 2000)
                return it.UhdFile;
            try
            {
                if (!string.IsNullOrEmpty(it.UhdUrl) && !string.IsNullOrEmpty(it.UhdFile))
                {
                    DownloadFile(it.UhdUrl, it.UhdFile);
                    return it.UhdFile;
                }
            }
            catch { }
            EnsurePreview(it);
            return it.PreviewFile;
        }

        public static void DownloadFile(string url, string dest)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(dest)) throw new Exception("下载地址为空");
            string dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = dest + ".part";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = Ua;
                req.Referer = "https://www.pexels.com/";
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
}