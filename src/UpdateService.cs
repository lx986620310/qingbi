using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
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
        public long InstallerSize = 0;
        public string Sha256 = "";
    }

    /// <summary>检查 GitHub 上的新版本：优先读仓库 update.json，失败时回退到 Releases API。</summary>
    public static class UpdateService
    {
        static UpdateService()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 768 | 192); }
            catch { }
        }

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
                return "1.7";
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

            Task<UpdateInfo> primary = tasks[0]; // raw.githubusercontent.com 为主线路，避免被 CDN 旧缓存带偏
            DateTime primaryDeadline = DateTime.UtcNow.AddSeconds(5);
            DateTime hardDeadline = DateTime.UtcNow.AddSeconds(10);
            bool primaryDone = false;
            UpdateInfo best = null;
            while (tasks.Count > 0)
            {
                DateTime until = primaryDone ? hardDeadline : primaryDeadline;
                int remain = (int)(until - DateTime.UtcNow).TotalMilliseconds;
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
                    {
                        if (t == primary) return t.Result;
                        if (best == null || CompareVersions(t.Result.Version, best.Version) > 0) best = t.Result;
                    }
                }
                catch { }
                if (t == primary)
                {
                    primaryDone = true;
                    if (primaryDone && best != null) return best;
                }
            }
            if (best != null) return best;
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
            info.InstallerSize = GetLong(d, "installer_size");
            if (info.InstallerSize <= 0) info.InstallerSize = GetLong(d, "installerSize");
            if (info.InstallerSize <= 0) info.InstallerSize = GetLong(d, "size");
            info.Sha256 = GetString(d, "sha256");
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
                        info.InstallerSize = GetLong(asset, "size");
                        string digest = GetString(asset, "digest");
                        if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) info.Sha256 = digest.Substring(7).Trim();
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

        static long GetLong(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return 0;
            try { return Convert.ToInt64(v); }
            catch
            {
                long n;
                if (long.TryParse(Convert.ToString(v).Trim(), out n)) return n;
                return 0;
            }
        }

        public static bool IsInstallerUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            try
            {
                Uri u = new Uri(url);
                return u.AbsolutePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>下载新版安装包到临时目录，自动重试 3 次，校验大小与 SHA256；成功返回安装包路径。</summary>
        public static string DownloadInstaller(UpdateInfo info, Action<int, long, long> progress)
        {
            Exception last = null;
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try { return DownloadInstallerOnce(info, progress); }
                catch (Exception ex)
                {
                    last = ex;
                    if (attempt < 3)
                    {
                        try { progress(-1, 0, 0); } catch { }
                        System.Threading.Thread.Sleep(1000 * attempt);
                    }
                }
            }
            throw new Exception("下载失败：" + (last != null ? last.Message : "请稍后重试"));
        }

        static string DownloadInstallerOnce(UpdateInfo info, Action<int, long, long> progress)
        {
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl)) throw new Exception("更新清单中没有安装包地址");
            if (!IsInstallerUrl(info.DownloadUrl)) throw new Exception("更新清单中没有可下载的安装包");

            string dir = Path.Combine(Path.GetTempPath(), "QingBiUpdate");
            Directory.CreateDirectory(dir);
            string finalPath = Path.Combine(dir, "QingBi-Setup-v" + NormalizeVersion(info.Version) + ".exe");
            string partPath = finalPath + ".part";
            try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
            req.UserAgent = "QingBi/" + CurrentVersion + " (Windows; self-update)";
            req.Accept = "application/octet-stream, */*";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 30000;
            req.KeepAlive = false;
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            try { req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore); } catch { }

            long received = 0;
            long total = info.InstallerSize;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if (resp.StatusCode != HttpStatusCode.OK) throw new Exception("更新服务器返回 " + (int)resp.StatusCode);
                    if (resp.ContentLength > 0) total = resp.ContentLength;
                    if (info.InstallerSize > 0 && resp.ContentLength > 0 && resp.ContentLength != info.InstallerSize)
                        throw new Exception("安装包大小与更新清单不一致");
                    using (Stream stream = resp.GetResponseStream())
                    using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buf = new byte[65536];
                        int lastPct = -2;
                        while (true)
                        {
                            int n = stream.Read(buf, 0, buf.Length);
                            if (n <= 0) break;
                            fs.Write(buf, 0, n);
                            received += n;
                            if (received > 512L * 1024 * 1024) throw new Exception("安装包过大，已停止下载");
                            int pct = total > 0 ? (int)Math.Min(100, received * 100 / total) : -1;
                            if (progress != null && pct != lastPct)
                            {
                                lastPct = pct;
                                try { progress(pct, received, total); } catch { }
                            }
                        }
                    }
                }

                if (info.InstallerSize > 0 && received != info.InstallerSize)
                    throw new Exception("安装包大小不正确，请重试");
                if (received < 1024) throw new Exception("下载的安装包无效，请重试");

                if (!string.IsNullOrEmpty(info.Sha256))
                {
                    string expected = info.Sha256.Trim().ToLowerInvariant();
                    string actual = "";
                    using (FileStream fs = new FileStream(partPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (SHA256 sha = SHA256.Create())
                    {
                        byte[] hash = sha.ComputeHash(fs);
                        actual = BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                    }
                    if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("安装包校验失败（SHA256 不一致），已取消更新");
                }

                byte[] head = new byte[2];
                using (FileStream fs = new FileStream(partPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (fs.Read(head, 0, 2) != 2 || head[0] != (byte)'M' || head[1] != (byte)'Z')
                        throw new Exception("下载的文件不是有效的 Windows 安装包");
                }

                try { if (File.Exists(finalPath)) File.Delete(finalPath); } catch { }
                File.Move(partPath, finalPath);
                return finalPath;
            }
            catch
            {
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                throw;
            }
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