/*
 * 文件：BlockEditNew/Helper/UpdateCheck/UpdateChecker.cs
 * 职责：通过 HTTPS 读取 wucl12.cn 上的公开静态 JSON，检查新版本与全局公告。不连接旧 TCP 8999，也不发送任何标识。
 * 全局位置：由 UsageBootstrap 在用户同意后调用 Start()；OnShutdown 调用 Stop()。与 NetInfo.cs 一起组成可整体删除的 UpdateCheck 文件夹。
 * 关键概念：启动约 1 分钟后首查、之后每 30 分钟；GET 不携带安装编号、设备编号、Cookie 等；JSON 字段为 plugin、latest、notice{id,zh,en,url}；结果交给 Verify（版本状态）与 AttentionRaiser（公告）。
 * 注意事项：公告是全局单条，没有按人/按次的阅读统计；同一 Rhino 会话内按正文 MD5 去重由 AttentionRaiser 负责。notice.url 只接受 https 绝对地址；latest 必须是 15 位的 yyyy.MM.dd.HHmm。
 */
using System;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BlockEditNew.Helper
{
    /// <summary>通过公开静态 JSON 做的版本检查与公告拉取。</summary>
    static class UpdateChecker
    {
        /// <summary>启动后首次检查前的等待时间。</summary>
        static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);
        /// <summary>两次检查之间的间隔。</summary>
        static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);
        /// <summary>保证同一时刻只有一次检查在进行。</summary>
        static readonly SemaphoreSlim CheckLock = new SemaphoreSlim(1, 1);
        /// <summary>整个进程共用的 HTTP 客户端；不设置任何标识类请求头。</summary>
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        static Timer timer;
        static int started;

        /// <summary>启动周期检查（幂等）。</summary>
        public static void Start()
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            timer = new Timer(OnTimer, null, FirstCheckDelay, CheckInterval);
        }

        /// <summary>停止周期检查（插件卸载时调用；已经开始的检查会自然结束）。</summary>
        public static void Stop()
        {
            Timer current = Interlocked.Exchange(ref timer, null);
            if (current != null) current.Dispose();
        }

        static void OnTimer(object state)
        {
            Task.Run(async delegate { await CheckAsync().ConfigureAwait(false); });
        }

        static async Task CheckAsync()
        {
            await CheckLock.WaitAsync().ConfigureAwait(false);
            try
            {
                string json = await DownloadAsync().ConfigureAwait(false);
                if (string.IsNullOrEmpty(json)) return;
                UpdateManifest manifest = Parse(json);
                Apply(manifest);
            }
            catch (Exception ex)
            {
#if DEBUG
                System.Diagnostics.Debug.WriteLine("BlockEditNew update check failed: " + ex.Message);
#endif
            }
            finally
            {
                CheckLock.Release();
            }
        }

        /// <summary>HTTPS GET 公开文件；非 2xx、空内容或超过 64 KiB 时静默放弃。</summary>
        static async Task<string> DownloadAsync()
        {
            using (HttpResponseMessage response = await Http.GetAsync(NetInfo.ManifestUrl).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode) return null;
                byte[] bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                if (bytes == null || bytes.Length == 0 || bytes.Length > 64 * 1024) return null;
                return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            }
        }

        static UpdateManifest Parse(string json)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
            {
                var serializer = new DataContractJsonSerializer(typeof(UpdateManifest));
                return serializer.ReadObject(stream) as UpdateManifest;
            }
        }

        /// <summary>应用清单：plugin 不匹配则忽略；latest 必须是 15 位版本；notice 按界面语言取 zh/en。</summary>
        static void Apply(UpdateManifest manifest)
        {
            if (manifest == null) return;
            if (!string.IsNullOrEmpty(manifest.Plugin) &&
                !string.Equals(manifest.Plugin, "blockeditnew", StringComparison.Ordinal)) return;

            string latest = manifest.Latest == null ? null : manifest.Latest.Trim();
            if (Verify.IsValidVersion(latest))
            {
                Verify.CheckedNewVersion = true;
                if (latest.CompareTo(Verify.VersionWR) > 0)
                {
                    Verify.NewVersion = latest;
                    Verify.HasNewVersion = true;
                }
                else
                {
                    Verify.NewVersion = null;
                    Verify.HasNewVersion = false;
                }
            }

            UpdateNotice notice = manifest.Notice;
            if (notice != null)
            {
                bool english = Localize.RunningInEnglish;
                string message = english ? notice.En : notice.Zh;
                if (string.IsNullOrWhiteSpace(message)) message = english ? notice.Zh : notice.En;
                if (!string.IsNullOrWhiteSpace(message))
                {
                    string url = IsHttpsUrl(notice.Url) ? notice.Url.Trim() : "";
                    AttentionRaiser.RecordMessage(message, url);
                }
            }
        }

        static bool IsHttpsUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            return Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps;
        }
    }

    /// <summary>update.json 的根对象。</summary>
    [DataContract]
    sealed class UpdateManifest
    {
        [DataMember(Name = "plugin")] public string Plugin { get; set; }
        [DataMember(Name = "latest")] public string Latest { get; set; }
        [DataMember(Name = "notice")] public UpdateNotice Notice { get; set; }
    }

    /// <summary>可选的单条全局公告。</summary>
    [DataContract]
    sealed class UpdateNotice
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "zh")] public string Zh { get; set; }
        [DataMember(Name = "en")] public string En { get; set; }
        [DataMember(Name = "url")] public string Url { get; set; }
    }
}
