/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockAddCommand.cs
 * 职责：实现编辑态菜单「Add」按钮对应的 BlockAdd 命令，把编辑层之外选中的物体收编进当前正在编辑的图块/组。
 * 全局位置：UI/Menu/ButtonControl 的 Add 按钮经 InEditUI.RunCommandWhileEditing 触发，也可被用户宏直接调用；命令本身只做入口校验，真正的收编逻辑在 Process_Base.AddHelper.PerformAdd，属于「进入编辑 -> 编辑中操作 -> 保存/取消」中的操作环节。
 * 关键概念：ProcessStack.CurrentProcess（当前编辑层）、AddHelper_Base（按 Block/Group 派生）、ButtonType.AddObjectCMD（同时是上传统计编号）。
 * 注意事项：命令带 NotUndoable + DoNotRepeat，Undo 记录由 PerformAdd 内部单独用 UndoHelper 打开；未处于编辑态时只提示并返回 Nothing，不算失败。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态「Add」按钮背后的命令：选中外部物体后把它们登记进当前编辑层，使其可被保存进图块定义 / 组。
    /// </summary>
    /// <remarks>
    /// 自身不持有编辑状态，所有逻辑转发给 Process_Base.AddHelper；与 BlockRemoveCommand 互为逆操作。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockAddCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI 通过 Instance 直接调用（避免用字符串名 RunCommand）。
        /// </summary>
        public BlockAddCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例；UI/Menu 命中测试通过它调用命令，Rhino 也会在加载时构造并赋值。
        /// </summary>
        public static BlockAddCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮都按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockAdd";
        /// <summary>
        /// 命令入口：仅当存在正在进行的编辑进程时，交给当前进程的 AddHelper 收集并收编外部物体。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记录一次按钮使用（可能触发后台联网上报）；PerformAdd 会弹选择提示、改动物体显示/锁定状态并写入 Undo 记录。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.AddObjectCMD);
                process.AddHelper.PerformAdd();
                return Result.Success;
            }
            else
            {
                RhinoApp.WriteLine(Localize.NoBlockGroupOpened);
                return Result.Nothing;
            }
        }
        /// <summary>
        /// 命令 GUID，是 Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("de55c080-9a23-4090-b010-d89d3cb5b3f1");
    }
}
