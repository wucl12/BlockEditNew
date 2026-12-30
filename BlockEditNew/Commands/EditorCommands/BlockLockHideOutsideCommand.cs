/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockLockHideOutsideCommand.cs
 * 职责：实现编辑态「Lock/Hide Outside」按钮对应的 BlockLockHideOutside 命令，循环切换编辑层之外物体的显示状态。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；转发给 Process_Base.ShowHideMode.NextState()，由 ShowHideModeControl 计算下一个模式、持久化设置并调用 OutsideObjectsHelper.ApplyOutsideObjectState 立即生效。
 * 关键概念：ShowHideMode 枚举（LockOutSide / HiddenOutSide / Hidden_ExceptSameBlocks / 两个 Swapping 态）、CustomSettings.EditState_HiddenOrLock 与 EditState_ShowSameBlockWhenHidden。
 * 注意事项：模式会被记入设置，下次进入编辑沿用；NextState 内部自己开 Undo 记录，命令本身标 NotUndoable；未处于编辑态时返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态外部物体显示模式的循环切换命令，Block 与 Group 编辑共用。
    /// </summary>
    /// <remarks>
    /// 实际状态机在 ShowHideModeControl 中；同名块相关的 Swap 态由 ShowSameBlockCommand 单独驱动。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockLockHideOutsideCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockLockHideOutsideCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockLockHideOutsideCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockLockHideOutside";
        /// <summary>
        /// 命令入口：切换当前编辑进程的外部物体显示模式。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；NextState 会写设置、改变外部物体的显示/锁定状态并开 Undo 记录。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.ChangeLockHideCMD);
                process.ShowHideMode.NextState();
                return Result.Success;
            }
            else
            {
                RhinoApp.WriteLine(Localize.NoBlockGroupOpened);
                return Result.Nothing;
            }
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("7f1b921f-0413-4b3f-9002-763727f33d18");
    }
}
