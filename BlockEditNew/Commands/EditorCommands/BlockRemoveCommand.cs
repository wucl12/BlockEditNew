/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockRemoveCommand.cs
 * 职责：实现编辑态「Cut / Remove」按钮对应的 BlockRemove 命令，把编辑层内的物体移出到父层（不是删除文档物体）。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；转发给 Process_Base.RemoveHelper.PerformRemove()，由 RemoveHelper_Base 选物体并调用 RemoveObjectsToOutside，属于「编辑中操作」环节。
 * 关键概念：RemoveHelper_Base、ProcessObjects.OutsideObjects（被排除的可移出集合）、InEditInfo 的记账标志。
 * 注意事项：命令带 NotUndoable + DoNotRepeat，用户取消选择时 PerformRemove 内部静默返回；未处于编辑态时返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态「Cut / Remove」按钮背后的命令，与 BlockAddCommand 互为逆操作（把物体退回父级而不是删掉）。
    /// </summary>
    /// <remarks>
    /// 具体语义（移除后物体归父层的实例还是外部）由 Block/Group 各自的 RemoveHelper 派生类决定。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockRemoveCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockRemoveCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockRemoveCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockRemove";
        /// <summary>
        /// 命令入口：把移出请求交给当前编辑进程的 RemoveHelper。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；PerformRemove 会弹选择提示、修改物体记账与显示状态，Undo 记录由移出逻辑内部负责。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.RemoveObjectCMD);
                process.RemoveHelper.PerformRemove();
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
        public override Guid Id => new Guid("328aa9be-55f2-4718-88c2-a48cd2968255");
    }
}
