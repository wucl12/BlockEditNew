/*
 * 文件：BlockEditNew/Commands/EditorCommands/ShowSameBlockCommand.cs
 * 职责：编辑态「Show Same Block」按钮对应的 ShowSameBlock 命令，在编辑某个图块时切换同名图块实例的显示/隐藏（Swap 模式）。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；转发给 Process_Base.ShowHideMode.SwapSameBlockShowHide()，由 ShowHideModeControl 维护 Swapping_ShowSameBlock / Swapping_HideSameBlock 两个临时态并立即应用。
 * 关键概念：ShowHideMode.Swapping_*、previousModeWhenEnterSwapping（退出 Swap 时恢复的模式）、InstanceDefinitions[...].GetReferences(0).Length（同名实例计数）。
 * 注意事项：同名实例少于 2 个时 SwapSameBlockShowHide 返回 false，命令返回 Result.Nothing 且没有任何提示；Swap 态不会被 SaveCurrentState 持久化，退出编辑后回落。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 用于在编辑中对比同名图块实例的显示切换命令，只在图块编辑（BlockProcess）下有意义。
    /// </summary>
    /// <remarks>
    /// 与 BlockLockHideOutsideCommand 共用同一个 ShowHideModeControl 状态机，但走的是不写入设置的 Swap 分支。
    /// </remarks>
    [CommandStyle(Style.NotUndoable)]
    public class ShowSameBlockCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public ShowSameBlockCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("d82d0dbb-26f1-4cb0-9140-a68030b476b9");
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static ShowSameBlockCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "ShowSameBlock";

        /// <summary>
        /// 命令入口：让当前编辑进程切换同名块的显示状态，并据此返回结果。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；切换会调用 OutsideObjectsHelper.ApplyOutsideObjectState 改动物体显示并让按钮布局失效。
        /// 无编辑进程或同名实例不足 2 个（返回 false）时返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.SwapShowSameBlockCommand);
            bool re = ProcessStack.CurrentProcess?.ShowHideMode.SwapSameBlockShowHide() ?? false;
            return re ? Result.Success : Result.Nothing;
        }
    }
}
