/*
 * 文件：BlockEditNew/Helper/Verify.cs
 * 职责：插件版本号与"是否有新版本"的状态。
 * 全局位置：UpdateChecker 用 IsValidVersion/VersionWR 判断服务器返回；UI 的版本按钮读取 HasNewVersion/NewVersion/CheckedNewVersion；UsageBootstrap 用 VersionWR 作为 AppVersion。
 * 关键概念：版本采用 yyyy.MM.dd.HHmm（来自自动生成的 Version.version），用字符串比较判断新旧。
 * 注意事项：本文件留在公共层，UI 与统计层都依赖它；机器码算法已移到 MachineId.cs，实例 GUID 在 UpdateChecker.cs。
 */
using System;

namespace BlockEditNew.Helper
{
    /// <summary>版本号工具与更新检查状态。</summary>
    static class Verify
    {
        static readonly string versionWR = Version.version.Replace(" ", "0");
        /// <summary>本地插件版本（yyyy.MM.dd.HHmm），用于与服务器返回的版本号做字符串比较。</summary>
        public static string VersionWR
        {
            get
            {
                return versionWR;
            }
        }
        public static string NewVersion;
        public static bool HasNewVersion = false;
        public static bool CheckedNewVersion = false;
        /// <summary>校验服务器返回的版本号格式：长度 15、含点、恰好 4 段。</summary>
        public static bool IsValidVersion(string version)
        {
            if (string.IsNullOrEmpty(version) || version.Length != 15 || !version.Contains(".")) return false;
            string[] subs = version.Split('.');
            return subs.Length == 4;
        }
    }
}
