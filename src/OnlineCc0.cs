using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace QingBi
{
    public class BingItem
    {
        public string Id = "";
        public string Source = "cc0";
        public string Title = "";
        public string Copyright = "";
        public string Date = "";
        public string PreviewUrl = "";
        public string UhdUrl = "";
        public string PreviewFile = "";
        public string UhdFile = "";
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

    // 在线精选：只使用 Openverse 的 CC0 / 公共领域（pdm）图片，或软件自带的原创 AI 壁纸。
    // 不再抓取必应每日、360 壁纸等版权归第三方所有的图库。
    public static class OnlineService
    {
        const string Ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) QingBi/1.6";
        const string Api = "https://api.openverse.org/v1/images/?";

        static readonly WallCategory[] AllCategories = new WallCategory[]
        {
            new WallCategory("recommend", "推荐", ""),
            new WallCategory("landscape", "风景", "landscape"),
            new WallCategory("nature", "自然", "nature"),
            new WallCategory("animal", "动物", "animal"),
            new WallCategory("beauty", "美女专区", "woman portrait"),
            new WallCategory("car", "汽车", "car"),
            new WallCategory("fresh", "小清新", "flowers"),
            new WallCategory("abstract", "炫酷", "abstract"),
            new WallCategory("space", "星空", "space"),
            new WallCategory("architecture", "建筑", "architecture"),
            new WallCategory("minimal", "简约4K", ""),
            new WallCategory("4k", "4K专区", "landscape")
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

        static readonly string[][] RecommendQueries = new string[][]
        {
            new string[] { "landscape", "自然风光" },
            new string[] { "abstract", "抽象艺术" },
            new string[] { "space", "星空宇宙" },
            new string[] { "architecture", "建筑" }
        };

        public static WallCategory[] Categories { get { return AllCategories; } }

        public static WallCategory Find(string key)
        {
            foreach (WallCategory c in AllCategories)
                if (c.Key == key) return c;
            return null;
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
                it.Date = it.Id;
                it.Title = defs[i].Title;
                it.Copyright = "原创 AI 壁纸 · CC0 公共领域 · 3840×2160";
                it.PreviewUrl = "";
                it.UhdUrl = "";
                it.PreviewFile = file;
                it.UhdFile = file;
                list.Add(it);
            }
            return list;
        }

        public static string CardKey(BingItem it)
        {
            if (it == null) return "";
            if (it.Source == "builtin") return "min:" + it.Id;
            return "cc0:" + it.Id;
        }

        // 随软件附带的原创 AI 分类壁纸（CC0），在 Openverse 不可用或返回空时作为离线兜底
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

        static List<BingItem> LoadFallback(string key)
        {
            List<BingItem> list = new List<BingItem>();
            if (key == "recommend")
            {
                // 推荐兜底：8 张分类原创图 + 2 张简约壁纸，共 10 张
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
                    AddBuiltin(list, "rec_" + i, rec[i][0], rec[i][1]);
                return list;
            }
            foreach (string[] row in FallbackFiles)
            {
                if (row[0] == key)
                {
                    AddBuiltin(list, "cat_" + key, row[1], row[2]);
                    break;
                }
            }
            if (list.Count == 0) AddBuiltin(list, "cat_" + key, "01_晨雾渐变.jpg", "晨雾渐变");
            return list;
        }

        static void AddBuiltin(List<BingItem> list, string id, string file, string title)
        {
            string full = Path.Combine(Paths.BuiltinWallDir, file);
            if (!File.Exists(full)) return;
            BingItem it = new BingItem();
            it.Id = id;
            it.Source = "builtin";
            it.Date = id;
            it.Title = title;
            it.Copyright = "原创 AI 壁纸 · CC0 公共领域";
            it.PreviewUrl = "";
            it.UhdUrl = "";
            it.PreviewFile = full;
            it.UhdFile = full;
            list.Add(it);
        }

        static string CacheFile(string key)
        {
            return Path.Combine(Paths.OnlineCacheDir, "cc0_" + key + ".json");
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
                        it.Source = "cc0";
                        it.PreviewFile = Path.Combine(Paths.OnlineCC0Dir, "cc0_" + it.Id + ".jpg");
                        it.UhdFile = Path.Combine(Paths.OnlineCC0Dir, "cc0_" + it.Id + "_full.jpg");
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

        public static List<BingItem> Fetch(string key, int page)
        {
            WallCategory cat = Find(key);
            if (cat == null) return new List<BingItem>();

            if (key == "minimal")
                return LoadBuiltinMinimal();

            if (key == "4k")
            {
                // 每批混入随软件附带的原创简约 4K，再用 CC0 大图补足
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
                try { online = FetchOpenverse("landscape", Math.Max(1, 24 - picked.Count), p, true); }
                catch { if (picked.Count == 0) throw; }
                List<BingItem> mixed = new List<BingItem>();
                mixed.AddRange(picked);
                if (online != null) mixed.AddRange(online);
                return mixed;
            }

            if (key == "recommend")
            {
                // 每次只发一个请求，避免触发 Openverse 匿名接口的频率限制；「换一批」轮换主题
                string q = RecommendQueries[Math.Abs(page) % RecommendQueries.Length][0];
                try
                {
                    List<BingItem> list = FetchOpenverse(q, 20, page, false);
                    if (list != null && list.Count > 0) return list;
                }
                catch { }
                return LoadFallback("recommend");
            }

            try
            {
                List<BingItem> list = FetchOpenverse(cat.Query, 20, page, false);
                if (list != null && list.Count > 0) return list;
            }
            catch { }
            return LoadFallback(key);
        }

        static void AddUnique(List<BingItem> dest, HashSet<string> seen, List<BingItem> src)
        {
            if (src == null) return;
            foreach (BingItem it in src)
            {
                string k = CardKey(it);
                if (seen.Contains(k)) continue;
                seen.Add(k);
                dest.Add(it);
            }
        }

        static List<BingItem> FetchOpenverse(string query, int count, int page, bool largeOnly)
        {
            List<BingItem> result = new List<BingItem>();
            int pageSize = Math.Min(20, Math.Max(1, count));
            string url = Api + "q=" + Uri.EscapeDataString(query) +
                "&license=cc0,pdm&page_size=" + pageSize + "&page=" + (page + 1) +
                (largeOnly ? "&size=large" : "");
            string json = HttpGet(url);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("results")) return result;
            object[] arr = root["results"] as object[];
            if (arr == null) return result;

            foreach (object o in arr)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string id = GetStr(d, "id");
                string license = GetStr(d, "license").ToLowerInvariant();
                if (id == "" || (license != "cc0" && license != "pdm")) continue;

                string full = GetStr(d, "url");
                string prev = GetStr(d, "thumbnail");
                if (prev == "") prev = full;
                if (full == "") full = prev;
                if (full == "" || prev == "") continue;

                // 有些原始文件是 tif/svg 等不常见格式，直接使用缩略图（jpg/png）更稳
                string lowFull = full.ToLowerInvariant();
                if (!(lowFull.EndsWith(".jpg") || lowFull.EndsWith(".jpeg") || lowFull.EndsWith(".png") || lowFull.EndsWith(".webp")))
                    full = prev;

                string src = GetStr(d, "source");
                string title = GetStr(d, "title").Trim();
                if (title.Length > 20) title = title.Substring(0, 20);
                if (title == "") title = "CC0 壁纸";

                BingItem it = new BingItem();
                it.Id = id;
                it.Source = "cc0";
                it.Date = id;
                it.Title = title;
                it.Copyright = (license == "pdm" ? "公共领域 · " : "CC0 公共领域 · ") + (src == "" ? "Openverse" : src);
                it.PreviewUrl = prev;
                it.UhdUrl = full;
                it.PreviewFile = Path.Combine(Paths.OnlineCC0Dir, "cc0_" + id + ".jpg");
                it.UhdFile = Path.Combine(Paths.OnlineCC0Dir, "cc0_" + id + "_full.jpg");
                result.Add(it);
            }
            return result;
        }

        static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }

        public static void EnsurePreview(BingItem it)
        {
            if (it.Source == "builtin") return;
            if (File.Exists(it.PreviewFile) && new FileInfo(it.PreviewFile).Length > 2000) return;
            DownloadFile(it.PreviewUrl, it.PreviewFile);
        }

        public static string EnsureFull(BingItem it)
        {
            if (it.Source == "builtin")
                return (File.Exists(it.UhdFile) ? it.UhdFile : it.PreviewFile);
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
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = Ua;
                    req.Accept = "application/json";
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 20000;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        return sr.ReadToEnd();
                }
                catch (WebException ex)
                {
                    HttpWebResponse r = ex.Response as HttpWebResponse;
                    if (attempt == 0 && r != null && (int)r.StatusCode == 429)
                    {
                        r.Close();
                        System.Threading.Thread.Sleep(2200);
                        continue;
                    }
                    if (r != null && (int)r.StatusCode == 429)
                        throw new Exception("CC0 图库访问太频繁，请稍后再试");
                    throw;
                }
            }
            throw new Exception("CC0 图库暂时不可用");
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
}