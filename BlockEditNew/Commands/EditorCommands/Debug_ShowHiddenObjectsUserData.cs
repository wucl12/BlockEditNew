/*
 * 文件：BlockEditNew/Commands/EditorCommands/Debug_ShowHiddenObjectsUserData.cs
 * 职责：DEBUG 专用调试命令，切换 DebugPreview 是否把隐藏物体也纳入 UserData 叠加显示。
 * 全局位置：整个文件被 #if DEBUG 包住，只在 Debug 构建存在；与 Debug_ShowBlockEditUserData 配合使用，属于排查 EditInfo 记账的工具。
 * 关键概念：DebugPreview.PreviewHidden（静态属性）、ObjectEnumeratorSettings.HiddenObjects、BlockEditUserData。
 * 注意事项：Release 构建不编译本文件；这些调试命令改变的是静态状态，会影响之后所有调试绘制，调试结束记得切回。
 */
#if DEBUG
using System;
using BlockEditNew.UI;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 用于切换「调试预览是否包含隐藏物体」的 DEBUG 命令，仅在 Debug 构建可用。
    /// </summary>
    /// <remarks>
    /// 隐藏物体往往正是编辑记账最容易出错的对象（KeepHidden / IsRemovedInEdit 等），因此需要单独开关。
    /// </remarks>
    public class Debug_ShowHiddenObjectsUserData : Command
    {
        /// <summary>
        /// 命令的外部名称，调试时按它调用；虽只用于内部测试，仍属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "Debug_ShowHiddenObjectsUserData";
        /// <summary>
        /// 命令入口：翻转 DebugPreview.PreviewHidden 并重绘。
        /// </summary>
        /// <remarks>副作用：改变 DebugPreview 的静态开关；不涉及编辑进程与 Undo。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            DebugPreview.PreviewHidden = !DebugPreview.PreviewHidden;
            doc.Views.Redraw();
            return Result.Success;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("17fb5496-4c6a-4d0b-a4ca-0f64387d6c89");
    }
}
#endif