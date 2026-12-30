/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockCancelCommand.cs
 * 职责：实现编辑态菜单「Cancel」按钮对应的 BlockCancel 命令，放弃本次编辑并回滚到进入编辑前的状态。
 * 全局位置：UI/Menu/ButtonControl 的 Cancel 按钮经 InEditUI.RunCommandWhileEditing 触发，也可被用户宏调用；转发给 Process_Base.Cancel()，后者走 PerformCancel -> EnsureQuit（出栈、恢复父级预览、恢复 Undo），处于「编辑中操作 -> 保存/取消 -> 退出」的取消分支。
 * 关键概念：ProcessStack.CurrentProcess、Process_Base.Cancel()（try/finally 保证出栈）、ButtonType.CancelCMD（上传统计编号）。
 * 注意事项：组的「取消」在 GroupProcess.PerformCancel 里实际调用 PerformSave，这是有意设计而非 bug；未处于编辑态时只提示并返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态「Cancel」按钮背后的命令，用于中途放弃编辑事务。
    /// </summary>
    /// <remarks>
    /// 只负责转发与统计，真正的回滚逻辑在各 EditType 的 PerformCancel 实现中；与 BlockSaveCommand 构成一对出口。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockCancelCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockCancelCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值；UI 命中测试用它触发取消。
        /// </summary>
        public static BlockCancelCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockCancel";

        /// <summary>
        /// 命令入口：把取消请求转交给当前编辑进程，并按其成败返回结果。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；Cancel() 会清理文档事件、回滚物体状态并出栈，随后父级预览重新接管。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.CancelCMD);
                if (process.Cancel())
                {
                    return Result.Success;
                }
                else
                {
                    return Result.Failure;
                }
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
        public override Guid Id => new Guid("a2385bea-1ab7-4495-96c8-8719d7540e08");
    }
}
