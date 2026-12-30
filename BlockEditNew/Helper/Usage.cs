/*
 * 文件：BlockEditNew/Helper/Usage.cs
 * 职责：埋点门面。UI 与命令只调用 Usage.Mark(ButtonType)，真正的统计实现由 IUsageSink 提供。
 * 全局位置：各命令/按钮调用 Usage.Mark；OnLoad 中的 UsageBootstrap.Install 让 Usage.Sink 指向实现。
 * 关键概念：Sink 为 null 时 Mark 什么也不做（关闭统计）；统计实现整体放在可删除的 Helper/Usage 文件夹。
 * 注意事项：门面留在公共层，保证删除实现文件夹后除 OnLoad/OnShutdown 的安装代码外不需要改调用点。
 */
using System.Threading;
using BlockEditNew.UI.Elemets;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 使用统计门面：Mark 每个按钮/命令触发一次计数，由 Sink 决定是否真的上报。
    /// </summary>
    static class Usage
    {
        /// <summary>
        /// 统计接收器。默认为 null，此时不发送任何数据；安装成功后指向实现。
        /// 不希望启用统计时可保持 null，或删除 Helper/Usage 文件夹并去掉 OnLoad/OnShutdown 的安装代码。
        /// </summary>
        public static IUsageSink Sink;

        /// <summary>记录一次按钮/命令使用。可在任意线程调用；没有接收器时直接返回。</summary>
        public static void Mark(ButtonType buttonType)
        {
            IUsageSink sink = Volatile.Read(ref Sink);
            if (sink != null) sink.Mark((ushort)buttonType);
        }
    }
}
