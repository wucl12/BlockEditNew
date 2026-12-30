/*
 * 文件：BlockEditNew/Commands/EditorCommands/Debug_ShowBlockEditUserData.cs
 * 职责：DEBUG 专用调试命令，开关 DebugPreview 这个 DisplayConduit，在视口上叠加显示每个物体携带的 BlockEditUserData / ObjInfo 记账内容。
 * 全局位置：整个文件被 #if DEBUG 包住，只在 Debug 构建存在；属于排查 EditInfo 记账问题的工具，不参与「进入编辑 -> 操作 -> 保存/取消 -> 退出」的任何环节。
 * 关键概念：DebugPreview.Instance（DisplayConduit）、BlockEditUserData / ObjInfo_Stack、GetEditUserData。
 * 注意事项：Release 构建不编译本文件，但其 GUID 与命令名仍属已占用资源，新增命令不可复用；切换后由命令自己触发 doc.Views.Redraw()。
 */
#if DEBUG
using System;
using BlockEditNew.UI;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 用于显示物体上 BlockEditNew 自定义 UserData 的调试命令，仅在 Debug 构建可用。
    /// </summary>
    /// <remarks>
    /// 每次执行都是「取反」式开关，没有参数；状态保存在 DebugPreview 单例里，跨命令调用持续有效。
    /// </remarks>
    public class Debug_ShowBlockEditUserData : Command
    {
        /// <summary>
        /// 命令的外部名称，调试时按它调用；虽只用于内部测试，仍属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "Debug_ShowBlockEditUserData";
        /// <summary>
        /// 命令入口：翻转 DebugPreview 的启用状态并重绘，让调试叠加层立刻出现或消失。
        /// </summary>
        /// <remarks>副作用：改变 DebugPreview 单例的 Enabled；不涉及编辑进程与 Undo。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            DebugPreview.Instance.Enabled = !DebugPreview.Instance.Enabled;
            doc.Views.Redraw();
            return Result.Success;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("1dc54767-048e-4f79-aed1-03b82ab3d625");
    }
}
#endif