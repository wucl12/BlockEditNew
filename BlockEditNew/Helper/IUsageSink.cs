/*
 * 文件：BlockEditNew/Helper/IUsageSink.cs
 * 职责：统计接收器接口，把埋点门面与具体实现（PluginStats SDK）隔开。
 * 全局位置：Usage.Sink 的类型；实现位于 Helper/Usage/UsageSink.cs。
 * 关键概念：featureId 就是 ButtonType 的数值（1-65535 的 ushort）。
 * 注意事项：实现必须快速、非阻塞且不抛异常；网络与线程细节在实现内部处理。
 */
namespace BlockEditNew.Helper
{
    /// <summary>接收一次功能使用计数。</summary>
    interface IUsageSink
    {
        /// <summary>记录一次功能使用；featureId 是旧 ButtonType 的数值。</summary>
        void Mark(ushort featureId);
    }
}
