/*
 * 文件：BlockEditNew/Helper/Usage/UsageSink.cs
 * 职责：IUsageSink 的实现，把 ButtonType 数值交给 PluginStatsClient.CountFeature(ushort)。
 * 全局位置：UsageBootstrap 在客户端就绪后创建并赋给 Usage.Sink；每次 Usage.Mark 都经过这里。
 * 关键概念：CountFeature 只做内存累计、不抛异常；active 与定时/退出刷新由 SDK 负责。
 * 注意事项：这里不发送功能名，只发送数值编号；名称由服务端映射表还原。
 */
using PluginStats;

namespace BlockEditNew.Helper
{
    /// <summary>把门面调用转交给 PluginStats SDK 的统计接收器。</summary>
    sealed class UsageSink : IUsageSink
    {
        readonly PluginStatsClient client;

        public UsageSink(PluginStatsClient client)
        {
            this.client = client;
        }

        /// <summary>记录一次功能使用；featureId 为 ButtonType 的数值。</summary>
        public void Mark(ushort featureId)
        {
            client.CountFeature(featureId);
        }
    }
}
