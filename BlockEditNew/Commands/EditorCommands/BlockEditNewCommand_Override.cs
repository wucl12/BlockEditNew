/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockEditNewCommand_Override.cs
 * 职责：隐藏命令 BlockDblClk_OverrideCommand，用于替换/接管 Rhino 原生「双击图块进入编辑」的行为。
 * 全局位置：与 BlockEditNewCommand 实现逐字相同，是兼容层的一部分（配合 CompatibleHelper.NeedToHack 让旧版 Rhino 走 BlockEdit）；命令带 Style.Hidden，不出现在命令自动补全里。
 * 关键概念：Starter_Block.GetBlockToEdit、BlockProcess、Style.Hidden。
 * 注意事项：与 BlockEditNewCommand 是完全重复的代码，任何逻辑修改都必须同步两处，否则新旧 Rhino 行为不一致；GUID 与命令名同样是外部契约。
 */
using System;
using BlockEditNew.Editor.Block;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 隐藏的双击覆盖命令，逻辑与 BlockEditNewCommand 相同，供 Rhino 双击图块时调用。
    /// </summary>
    /// <remarks>
    /// 之所以独立成一个命令，是为了在旧版 Rhino 上保留 BlockEditNew 主命令名的同时接管原生双击行为。
    /// </remarks>
    [CommandStyle(Style.DoNotRepeat | Style.NotUndoable | Style.Hidden)]
    public class BlockEditNewCommand_Override : Command
    {
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("7FA6C73D-437A-4290-9754-CD7D81F84C6D");
        /// <summary>
        /// 隐藏命令名，Rhino 双击图块时按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockDblClk_OverrideCommand";
        /// <summary>
        /// 命令入口：与 BlockEditNewCommand 一致，选块校验后创建 BlockProcess 并 Init。
        /// </summary>
        /// <remarks>
        /// 副作用同 BlockEditNewCommand：Init 会炸开实例、登记记账、插入块原点并挂接预览。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Result result = Starter_Block.GetBlockToEdit(doc, out var instanceObject);
            if (result == Result.Success)
            {
                BlockProcess blockProcess = new BlockProcess(doc, instanceObject);
                if (!blockProcess.Init())
                {
                    result = Result.Failure;
                }
            }
            return result;
        }
    }
}
