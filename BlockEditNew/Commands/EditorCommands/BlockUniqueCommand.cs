/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockUniqueCommand.cs
 * 职责：编辑态「Unique Block」按钮对应的 BlockUnique 命令，把当前编辑的图块实例标记为「唯一」，保存时复制出独立定义而不影响其它同名实例。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；仅当当前进程是 BlockProcess 时把 BlockProcess.MakeUnique 置 true，真正的定义复制在 BlockProcess 的保存路径中处理。
 * 关键概念：BlockProcess.MakeUnique（延迟生效的标记）、UndoHelper.RecordUndoGeneral + RhinoDoc.AddCustomUndoEvent、InEditUI.Buttons.Painter.ExpireLayout（按钮布局失效重排）。
 * 注意事项：命令只置标记，因此执行后界面上只能通过按钮状态看出；Undo 回调把标记清回 false 并 ClearRedoRecords；未处于编辑态或非 BlockProcess 时返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.UI;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{

    /// <summary>
    /// 图块「唯一化」开关命令，让保存结果生成新的 InstanceDefinition 而非复用原定义。
    /// </summary>
    /// <remarks>
    /// 逆向操作不是再点一次，而是靠 Undo：命令为置位操作注册了自定义 Undo 事件。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockUniqueCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockUniqueCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockUniqueCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockUnique";
        /// <summary>
        /// 命令入口：把当前 BlockProcess 置为 MakeUnique 并注册一个可撤销的自定义 Undo 事件。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；MakeUnique 会改变保存行为；RecordUndoGeneral 开一条空 Undo 记录，
        /// 撤销该记录时由 Undo 回调清掉标记。非 BlockProcess 时打印 Localize.NoBlockGroupOpened 并返回 Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if (ProcessStack.CurrentProcess is BlockProcess blockProcess)
            {
                Usage.Mark(UI.Elemets.ButtonType.UniqueCMD);
                blockProcess.MakeUnique = true;
                using (new UndoHelper.RecordUndoGeneral("BlockEdit_Unique", doc))
                {
                    doc.AddCustomUndoEvent("BlockEdit_Unique", Undo, blockProcess);
                }
                RhinoApp.WriteLine(Localize.Success);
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
        public override Guid Id => new Guid("172d3137-55ba-4690-8fa8-88a514be2441");

        /// <summary>
        /// 唯一化标记的自定义 Undo 回调：撤销时把 MakeUnique 复位，并让按钮重排以更新显示。
        /// </summary>
        /// <remarks>
        /// args.Tag 是执行命令时传入的 BlockProcess；顺带 ClearRedoRecords 避免撤销后还能重做该标记。
        /// </remarks>
        void Undo(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is BlockProcess blockProcess)
            {
                blockProcess.MakeUnique = false;
                InEditUI.Instance.Buttons.Painter.ExpireLayout();
                blockProcess.Doc.ClearRedoRecords();
            }
        }
    }
}
