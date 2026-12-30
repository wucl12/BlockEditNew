/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockSaveCommand.cs
 * 职责：实现编辑态「Save」对应的 BlockSave 命令，把当前编辑层的改动合并回图块定义 / 组并退出该层。
 * 全局位置：三条路径共用它——菜单 Save 按钮、双击空白（MouseClickWatcher 里 RunCommandWhileEditing）、Esc（当设置 EscSave 开启）；转发给 Process_Base.Save()，内部 PerformSave -> EnsureQuit 出栈，是「保存/取消 -> 退出」的保存分支。
 * 关键概念：Process_Base.Save（ObjectWatcher.PauseHelper 暂停监听、ClearAllEvent 清文档事件、finally EnsureQuit）、ButtonType.SaveCMD 与 SaveTotal 统计。
 * 注意事项：返回值取决于 Save() 的布尔结果；Save 内部用 try/catch/finally 保证异常时也会出栈，避免卡在编辑态；命名混淆点：双击空白触发的是保存而非关闭文档。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 结束当前编辑层并提交改动的命令，是插件最常用的出口。
    /// </summary>
    /// <remarks>
    /// 真正的合并逻辑在各 EditType 的 PerformSave 中（如 SaveBlockHelper、RecoverGroup）。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockSaveCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/MouseClickWatcher 通过 Instance 直接调用。
        /// </summary>
        public BlockSaveCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例；双击空白保存依赖它，不能改成按名字调用以外的其它形态。
        /// </summary>
        public static BlockSaveCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockSave";

        /// <summary>
        /// 命令入口：把保存请求转交给当前编辑进程，并按成败返回结果。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；Save() 会暂停 ObjectWatcher、清文档事件、写回定义/组、恢复外部物体状态并出栈、重绘。
        /// 未处于编辑态时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                Usage.Mark(UI.Elemets.ButtonType.SaveCMD);
                if(process.Save())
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
        public override Guid Id => new Guid("d3c59a49-73bd-44dc-b2fb-65a6b8aca19b");
    }
}
