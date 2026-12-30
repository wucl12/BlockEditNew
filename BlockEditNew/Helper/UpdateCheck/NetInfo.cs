/*
 * 文件：BlockEditNew/Helper/UpdateCheck/NetInfo.cs
 * 职责：版本检查与公告所用的公开静态 JSON 地址。
 * 全局位置：UpdateChecker 通过 HTTPS GET 读取 ManifestUrl；它是更新检查唯一硬编码的服务器位置。
 * 关键概念：地址 https://wucl12.cn/BlockEditNew/update.json，只读公开文件，不携带任何标识、Cookie 或用户数据。
 * 注意事项：这个文件由服务器会话维护；客户端每 30 分钟读一次，文件内容最长约 30 分钟后在所有客户端生效。删除 Helper/UpdateCheck 文件夹即移除版本检查与公告。
 */
namespace BlockEditNew.Helper
{
    /// <summary>版本检查使用的公开静态文件地址。</summary>
    static class NetInfo
    {
        /// <summary>公开的更新清单（HTTPS GET）。</summary>
        public const string ManifestUrl = "https://wucl12.cn/BlockEditNew/update.json";
    }
}
