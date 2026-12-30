using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QingBi
{
    public class UpdateInfo
    {
        public string Version = "";
        public string Notes = "";
        public string PageUrl = "";
        public string DownloadUrl = "";
        public string Source = "";
    }

    /// <summary>检查 GitHub 上的新版本：优先读仓库 update.json，失败时回退到 Releases API。</summary>
    public static class UpdateService
    {
        public const string Owner = "lx986620310";
        public const string Repo = "qingbi";
        public const string RepoUrl = "https://github.com/lx986620310/qingbi";
        public const string ReleasesUrl = "https://github.com/lx986620310/qingbi/releases";
        public const string LatestReleaseUrl = "https://github.com/lx986620310/qingbi/releases/latest";
        public const string ReleaseApiUrl = "https://api.github.com/repos/lx986620310/qingbi/releases/latest";

        static readonly string[] ManifestUrls =
        {
            "https://raw.githubusercontent.com/lx986620310/qingbi/main/update.json",
            "https://github.com/lx986620310/qingbi/raw/main/update.json",
            "https://cdn.jsdelivr.net/gh/lx986620310/qingbi@main/update.json"
        };

        public static string CurrentVersion
        {
            get
            {
                try
                {
                    Version v = Assembly.GetExecutingAssembly().GetName().Version;
                    if (v != null) return v.Major + "." + v.Minor;
                }
                catch { }
                return "1.6";
            }
        }

        public static string NormalizeVersion(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Length > 0 && (s[0] == 'v' || s[0] == 'V')) s = s.Substring(1);
            int cut = s.IndexOfAny(new char[] { '-', '+', ' ' });
            if (cut >= 0) s = s.Substring(0, cut);
            return s.Trim();
        }

        static int[] ParseVersion(string s)
        {
            s = NormalizeVersion(s);
            string[] parts = s.Split('.');
            int[] nums = new int[4];
            for (int i = 0; i < nums.Length && i < parts.Length; i++)
            {
                int n = 0;
                string p = parts[i].Trim();
                for (int k = 0; k < p.Length && p[k] >= '0' && p[k] <= '9'; k++) n = n * 10 + (p[k] - '0');
                nums[i] = n;
            }
            return nums;
        }

        public static int CompareVersions(string a, string b)
        {
            int[] pa = ParseVersion(a);
            int[] pb = ParseVersion(b);
            for (int i = 0; i < pa.Length; i++)
            {
                if (pa[i] != pb[i]) return pa[i] > pb[i] ? 1 : -1;
            }
            return 0;
        }

        /// <summary>在后台线程调用；成功返回远端最新版本信息，失败抛出异常。</summary>
        public static UpdateInfo CheckForUpdate()
        {
            List<Task<UpdateInfo>> tasks = new List<Task<UpdateInfo>>();
            foreach (string u in ManifestUrls)
            {
                string url = u;
                tasks.Add(Task.Factory.StartNew<UpdateInfo>(delegate { return FetchManifest(url); }));
            }
            tasks.Add(Task.Factory.StartNew<UpdateInfo>(delegate { return FetchLatestRelease(); }));

            DateTime deadline = DateTime.UtcNow.AddSeconds(9);
            while (tasks.Count > 0)
            {
                int remain = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                if (remain <= 0) break;
                int idx;
                try { idx = Task.WaitAny(tasks.ToArray(), remain); }
                catch { break; }
                if (idx < 0) break;
                Task<UpdateInfo> t = tasks[idx];
                tasks.RemoveAt(idx);
                try
                {
                    if (t.Status == TaskStatus.RanToCompletion && t.Result != null && !string.IsNullOrEmpty(t.Result.Version))
                        return t.Result;
                }
                catch { }
            }
            throw new Exception("连接更新服务器超时，请稍后重试");
        }

        static UpdateInfo FetchManifest(string url)
        {
            Dictionary<string, object> d = FetchJson(url);
            if (d == null) return null;
            string ver = NormalizeVersion(GetString(d, "version"));
            if (string.IsNullOrEmpty(ver)) return null;

            UpdateInfo info = new UpdateInfo();
            info.Version = ver;
            info.Source = url;
            info.Notes = GetText(d, "notes");
            info.PageUrl = GetString(d, "url");
            info.DownloadUrl = GetString(d, "installer");
            if (string.IsNullOrEmpty(info.DownloadUrl)) info.DownloadUrl = GetString(d, "download");
            if (string.IsNullOrEmpty(info.PageUrl)) info.PageUrl = LatestReleaseUrl;
            return info;
        }

        static UpdateInfo FetchLatestRelease()
        {
            Dictionary<string, object> d = FetchJson(ReleaseApiUrl);
            if (d == null) return null;
            string ver = NormalizeVersion(GetString(d, "tag_name"));
            if (string.IsNullOrEmpty(ver)) return null;

            UpdateInfo info = new UpdateInfo();
            info.Version = ver;
            info.Source = ReleaseApiUrl;
            info.Notes = GetText(d, "body");
            info.PageUrl = GetString(d, "html_url");
            if (string.IsNullOrEmpty(info.PageUrl)) info.PageUrl = LatestReleaseUrl;
            info.DownloadUrl = info.PageUrl;

            object assetsObj;
            if (d.TryGetValue("assets", out assetsObj) && assetsObj is object[])
            {
                foreach (object o in (object[])assetsObj)
                {
                    Dictionary<string, object> asset = o as Dictionary<string, object>;
                    if (asset == null) continue;
                    string name = GetString(asset, "name");
                    string dl = GetString(asset, "browser_download_url");
                    if (string.IsNullOrEmpty(dl)) continue;
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        (name.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("安装", StringComparison.Ordinal) >= 0))
                    {
                        info.DownloadUrl = dl;
                        break;
                    }
                }
            }
            return info;
        }

        static Dictionary<string, object> FetchJson(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "QingBi/" + CurrentVersion + " (Windows; update-check)";
            req.Accept = "application/json, text/plain, */*";
            req.Timeout = 6000;
            req.ReadWriteTimeout = 6000;
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            try { req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore); } catch { }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(stream, Encoding.UTF8))
            {
                string json = sr.ReadToEnd();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                return ser.Deserialize<Dictionary<string, object>>(json);
            }
        }

        static string GetString(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return "";
            return Convert.ToString(v).Trim();
        }

        static string GetText(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return "";
            object[] arr = v as object[];
            if (arr != null)
            {
                StringBuilder sb = new StringBuilder();
                foreach (object o in arr)
                {
                    if (o != null) sb.AppendLine(Convert.ToString(o));
                }
                return sb.ToString().Trim();
            }
            return Convert.ToString(v).Trim();
        }
    }
}