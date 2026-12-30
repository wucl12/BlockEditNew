/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockShowParentCommand.cs
 * 职责：编辑态「Show Parent」按钮对应的 BlockShowParent 命令，把编辑前处于正常状态的外部（父级）物体显示并锁定，方便对照参照。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；直接遍历 Process_Base.ProcessObjects.OutsideObjects（Guid -> ObjectState 字典），不进入 Save/Cancel 流程。
 * 关键概念：OutsideObjects（进入编辑时由 ProcessObjects.ScanObjects 分类登记）、ObjectState.Normal / Hidden / Locked。
 * 注意事项：无编辑进程时不打印任何提示（只上传统计），仍返回 Success 并重绘，属于静默空操作；显式加锁是因为外部物体在编辑期按模式被隐藏/锁定，显示后需保持不可选中。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 用于临时显示并锁定外部物体的编辑态辅助命令，不改变编辑记账，只影响显示与选择状态。
    /// </summary>
    /// <remarks>
    /// 与 BlockLockHideOutsideCommand 的区别：后者是模式切换（写设置、走 ShowHideModeControl），前者是一次性立即动作。
    /// </remarks>
    public class BlockShowParentCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockShowParentCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("0e0751d1-3ca9-4788-bf2d-db5660364102");
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockShowParentCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockShowParent";
        /// <summary>
        /// 命令入口：把 OutsideObjects 中记录为 Normal 的外部物体显示并锁定，然后重绘。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；doc.Objects.Show/Lock 会改动文档物体状态（但不开 Undo 记录），doc.Views.Redraw 刷新视图。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.BlockShowParentCommand);
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                foreach (var kvp in process.ProcessObjects.OutsideObjects)
                {
                    if (kvp.Value == ObjectState.Normal)
                    {
                        doc.Objects.Show(kvp.Key, true);
                        doc.Objects.Lock(kvp.Key, true);
                    }
                }
            }
            doc.Views.Redraw();
            return Result.Success;
        }
    }
}
