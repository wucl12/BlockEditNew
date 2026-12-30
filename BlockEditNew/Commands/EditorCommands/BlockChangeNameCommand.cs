/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockChangeNameCommand.cs
 * 职责：实现编辑态「Change Name」按钮对应的 BlockChangeName 命令，为当前编辑的图块定义或组改名。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；转发给 Process_Base.NameHelper.PerformChangeName，暂存新名并注册 Undo，真正改名在保存时由 NameChanger_Base.SaveName 落盘，属于「编辑中操作」环节。
 * 关键概念：NameChanger_Base.NewName（暂存名，未保存前只影响预览与按钮文案）、UndoHelper 自定义 Undo 事件。
 * 注意事项：PerformChangeName 的返回值被忽略，即使用户在弹出的输入框中取消也返回 Success；未处于编辑态时只提示并返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态「Change Name」按钮背后的命令，改名不立即生效，而是记入编辑事务在保存时统一提交。
    /// </summary>
    /// <remarks>
    /// 对 Block 改的是 InstanceDefinition 名，对 Group 改的是组名，差异由各自的 NameChanger_Base 派生类实现。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockChangeNameCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockChangeNameCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockChangeNameCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockChangeName";

        /// <summary>
        /// 命令入口：把改名请求交给当前编辑进程的 NameHelper 处理。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；PerformChangeName 会弹出输入框，成功时开一条 Undo 记录并更新预览名。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.ChangeNameCMD);
                process.NameHelper.PerformChangeName();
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
        public override Guid Id => new Guid("0456f30e-761b-443f-8982-55d7177d415c");
    }
}
