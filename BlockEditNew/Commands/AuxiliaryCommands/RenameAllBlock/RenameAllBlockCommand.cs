/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockCommand.cs
 * 职责：批量重命名功能的入口命令，负责打开或置前无模态的 RenameAllBlockForm。
 * 全局位置：用户输入 RenameAllBlock（命令行或按钮）后进入；它只管窗口生命周期，预览与执行分别在 RenameAllBlockForm 与 PerformBlockRenameCommand 中发生。
 * 关键概念：form 字段缓存窗口实例，用 IsClosed 判断是否需要重建；Usage.Mark 只在真正新建窗口时记一次。
 * 注意事项：窗口无模态，文档切换或关闭期间表单持有的 RhinoDoc 引用可能失效；命令本身不改文档，也不加 CommandStyle 限制。
 */
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using System;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// “批量重命名图块”的对外命令入口。本身不做任何改名，只保证同一时间最多存在一个表单窗口。
    /// </summary>
    /// <remarks>
    /// 表单以 Show() 无模态显示，因此命令立即返回 Success；重复调用只把已有窗口置前。
    /// 窗口关闭后 <see cref="form"/> 仍持有已关闭对象，靠 <see cref="RenameAllBlockForm.IsClosed"/> 识别并重建。
    /// </remarks>
    public class RenameAllBlockCommand:Command
    {
        /// <summary>命令英文名，用户宏与按钮通过它调用；不得修改。</summary>
        public override string EnglishName => "RenameAllBlock";
        /// <summary>Rhino 命令 GUID，属于外部契约，不得修改。</summary>
        public override Guid Id => new Guid("0907970b-f833-496f-8ddf-0271f3e72c9f");
        /// <summary>当前表单实例；为 null 或已关闭时会在 <see cref="RunCommand"/> 中重建。</summary>
        RenameAllBlockForm form;
        /// <summary>首次调用（或上次窗口已关闭）时新建并显示 <see cref="RenameAllBlockForm"/>，否则把已有窗口置前。</summary>
        /// <remarks>
        /// 副作用：新建窗口时 Usage.Mark(RenameBlockOpenFormCommand)，重复置前不重复计数。
        /// doc 被原样交给表单长期持有；若之后文档关闭，表单内的引用即失效（当前没有做失效检测）。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if(form is null || form.IsClosed)
            {
                Usage.Mark(UI.Elemets.ButtonType.RenameBlockOpenFormCommand);
                form = new RenameAllBlockForm(doc);
                form.Show();
                return Result.Success;
            }
            form?.BringToFront();

            return Result.Success;
        }

    }
}
