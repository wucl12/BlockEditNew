/*
 * 文件：BlockEditNew/Helper/Usage/UsageBootstrap.cs
 * 职责：统计与更新检查的同意门控和统计客户端生命周期：读取/写入同意状态、启动时提示一次、同意后创建 PluginStatsClient 并启动 UpdateChecker；不同意状态不再重复询问。
 * 全局位置：BlockEditNew_Plugin.OnLoad 调用 Install()（等待 Rhino 空闲时检查同意状态）；OnShutdown 调用 Shutdown()。
 * 关键概念：用户明确同意前不发起任何网络请求；15 分钟定时上报；退出时最多等 3 秒 FlushAsync；pluginstats.state 与 usage-consent.state 均在 BlockEditNew 设置目录；Endpoint=https://stats.wucl12.cn。
 * 注意事项：整个 Helper/Usage 文件夹可删；删除后把 Usage.Sink 置 null（或删 OnLoad/OnShutdown 的安装代码）即可停止统计。UserId 发送的是旧机器码原值的 SHA-256 十六进制（64 字符），不发送原始机器码。
 */
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using PluginStats;
using Rhino;

namespace BlockEditNew.Helper
{
    /// <summary>PluginStats 客户端在 BlockEditNew 中的生命周期。</summary>
    static class UsageBootstrap
    {
        /// <summary>PluginStats 服务地址（基础地址，SDK 会追加 v1/ingest）。</summary>
        const string Endpoint = "https://stats.wucl12.cn";
        /// <summary>统计里本插件的稳定标识；服务端据此使用 ButtonType 数值名称表。</summary>
        const string PluginId = "blockeditnew";
        /// <summary>累计计数封批发送的间隔；首次 active 会立即尝试发送。</summary>
        static readonly TimeSpan FlushInterval = TimeSpan.FromMinutes(15);
        /// <summary>退出时等待最后一批上传的最长时间。</summary>
        static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(3);

        static int installRequested;
        static int installed;
        static int shutDown;
        static int servicesStarted;
        static PluginStatsClient client;

        /// <summary>请求在 Rhino 第一次空闲时检查同意状态：OnLoad 可能早于主窗口就绪，此时弹 Eto 对话框不安全。</summary>
        public static void Install()
        {
            if (Interlocked.Exchange(ref installRequested, 1) != 0) return;
            RhinoApp.Idle += OnRhinoIdle;
        }

        static void OnRhinoIdle(object sender, EventArgs e)
        {
            RhinoApp.Idle -= OnRhinoIdle;
            if (Volatile.Read(ref shutDown) != 0) return;
            if (Interlocked.Exchange(ref installed, 1) != 0) return;
            UsageConsentState state = UsageConsent.Read();
            if (state == UsageConsentState.Agreed)
            {
                StartGrantedServices();
                return;
            }
            if (state == UsageConsentState.Declined) return;
            if (ShowConsentPrompt()) StartGrantedServices();
        }

        static bool ShowConsentPrompt()
        {
            bool agreed;
            try
            {
                agreed = NoticeDialog.Show();
            }
            catch (Exception ex)
            {
                Log("consent", ex);
                return false;
            }
            if (agreed)
            {
                if (UsageConsent.Write(UsageConsentState.Agreed)) return true;
                Log("consent", new IOException("Could not save consent state."));
                return false;
            }
            UsageConsent.Write(UsageConsentState.Declined);
            return false;
        }

        static void StartGrantedServices()
        {
            if (Volatile.Read(ref shutDown) != 0) return;
            if (Interlocked.Exchange(ref servicesStarted, 1) != 0) return;
            try
            {
                UpdateChecker.Start();
            }
            catch (Exception ex)
            {
                Log("update", ex);
            }
            PluginStatsClient stats = null;
            try
            {
                stats = new PluginStatsClient(CreateOptions());
                stats.Error += OnStatsError;
                if (stats.NeedsNotice) stats.MarkNoticeShown();
                stats.Start();
                client = stats;
                Usage.Sink = new UsageSink(stats);
                stats = null;
            }
            catch (Exception ex)
            {
                Log("install", ex);
                if (stats != null)
                {
                    try { stats.Dispose(); } catch { }
                }
            }
        }

        /// <summary>插件卸载/Rhino 退出：停止计数，尽量把待发批次发完，然后释放客户端。</summary>
        public static void Shutdown()
        {
            if (Interlocked.Exchange(ref shutDown, 1) != 0) return;
            RhinoApp.Idle -= OnRhinoIdle;
            Usage.Sink = null;
            PluginStatsClient stats = Interlocked.Exchange(ref client, null);
            if (stats == null) return;
            try
            {
                Task flush = Task.Run(delegate { return stats.FlushAsync(CancellationToken.None); });
                if (!flush.Wait(ShutdownFlushTimeout)) Log("shutdown", new TimeoutException("Flush timed out."));
            }
            catch (Exception ex)
            {
                Log("shutdown", ex);
            }
            try
            {
                stats.Dispose();
            }
            catch (Exception ex)
            {
                Log("dispose", ex);
            }
        }

        static PluginStatsOptions CreateOptions()
        {
            return new PluginStatsOptions
            {
                Endpoint = Endpoint,
                PluginId = PluginId,
                AppVersion = Verify.VersionWR,
                RhinoVersion = RhinoApp.Version.Major + "." + RhinoApp.Version.Minor,
                Platform = GetPlatform(),
                UserId = GetUserId(),
                StateFilePath = GetStateFilePath(),
                FlushInterval = FlushInterval,
            };
        }

        /// <summary>平台标签：win-x64 / win-arm64 / osx-x64 / osx-arm64。</summary>
        static string GetPlatform()
        {
            string os = Rhino.Runtime.HostUtils.RunningOnWindows ? "win" : "osx";
            return os + "-" + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        }

        /// <summary>旧机器码原值的 SHA-256 十六进制（设备标识，64 字符）；取不到时返回 null，不影响其余统计字段。</summary>
        static string GetUserId()
        {
            try
            {
                return MachineId.HashForReport(MachineId.GetMachineID());
            }
            catch (Exception ex)
            {
                Log("user_id", ex);
                return null;
            }
        }

        /// <summary>设置目录（Windows %APPDATA%\McNeel\Rhinoceros\BlockEditNew，macOS ~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew）。</summary>
        internal static string GetSettingsDirectory()
        {
            if (Rhino.Runtime.HostUtils.RunningOnOSX)
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "McNeel", "Rhinoceros", "BlockEditNew");
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "McNeel", "Rhinoceros", "BlockEditNew");
        }

        static string GetStateFilePath()
        {
            return Path.Combine(GetSettingsDirectory(), "pluginstats.state");
        }

        static void OnStatsError(object sender, PluginStatsErrorEventArgs e)
        {
            Log(e.Operation, e.Exception);
        }

        /// <summary>统计诊断只写调试输出，不弹窗、不打断 Rhino。</summary>
        static void Log(string operation, Exception error)
        {
            Debug.WriteLine("BlockEditNew PluginStats " + operation + ": " + error);
        }
    }
}