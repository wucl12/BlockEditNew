/*
 * 文件：BlockEditNew/Helper/Usage/UsageConsent.cs
 * 职责：保存用户对使用统计的同意状态（按协议版本）；供 UsageBootstrap 在联网前读取与写入。
 * 全局位置：UsageBootstrap.OnRhinoIdle（Rhino 启动后的首次空闲）调用 Read；用户选择同意/不同意后调用 Write。
 * 关键概念：Unset / Agreed / Declined；缺少文件、协议版本不同或内容损坏都按 Unset 处理；Declined 状态会持续生效，不会在编辑时再次弹窗。
 * 注意事项：只保存同意状态与协议版本，不保存使用计数；读写本文件不发起任何网络请求。
 */
using System;
using System.IO;
using System.Text;
using PluginStats;

namespace BlockEditNew.Helper
{
    enum UsageConsentState
    {
        Unset = 0,
        Agreed = 1,
        Declined = 2,
    }

    static class UsageConsent
    {
        const string FileName = "usage-consent.state";

        /// <summary>读取当前协议版本的同意状态；任何异常都按未选择处理。</summary>
        public static UsageConsentState Read()
        {
            try
            {
                string path = GetPath();
                if (!File.Exists(path)) return UsageConsentState.Unset;
                int version = -1;
                string consent = null;
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim();
                    string value = raw.Substring(eq + 1).Trim();
                    if (string.Equals(key, "version", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(value, out version);
                    }
                    else if (string.Equals(key, "consent", StringComparison.OrdinalIgnoreCase))
                    {
                        consent = value.ToLowerInvariant();
                    }
                }
                if (version != PluginStatsAgreement.Version) return UsageConsentState.Unset;
                if (consent == "agreed") return UsageConsentState.Agreed;
                if (consent == "declined") return UsageConsentState.Declined;
                return UsageConsentState.Unset;
            }
            catch
            {
                return UsageConsentState.Unset;
            }
        }

        /// <summary>保存同意状态；返回 false 表示未能落盘，调用方不应因此启动联网。</summary>
        public static bool Write(UsageConsentState state)
        {
            if (state != UsageConsentState.Agreed && state != UsageConsentState.Declined) return false;
            try
            {
                string path = GetPath();
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string text =
                    "version=" + PluginStatsAgreement.Version.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" +
                    "consent=" + (state == UsageConsentState.Agreed ? "agreed" : "declined") + "\n";
                string temp = path + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        static string GetPath()
        {
            return Path.Combine(UsageBootstrap.GetSettingsDirectory(), FileName);
        }
    }
}