/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockEditNewCommand.cs
 * 职责：插件的主入口命令，选中一个图块实例并开启图块编辑事务。
 * 全局位置：是「进入编辑」流程的起点——UI/双击图块经 Rhino 命令机制进入；先用 Starter_Block.GetBlockToEdit 选块并做各种合法性校验，再 new BlockProcess(doc, instanceObject).Init() 入栈。
 * 关键概念：Starter_Block（选块 + 校验：非 Static 定义、不可编辑自身所在定义、空间一致、实例变换可逆）、BlockProcess、CompatibleHelper.NeedToHack。
 * 注意事项：EnglishName 在 Rhino 版本低于 8.20.25107 时伪装成原生命令 BlockEdit（NeedToHack），但 GUID 固定不变；Init() 返回 false 时命令返回 Failure，此时进程是否仍留在栈上取决于 Init 的异常路径。
 */
using System;
using BlockEditNew.Editor.Block;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 进入图块编辑的主命令，命令名会依 Rhino 版本在 BlockEditNew / BlockEdit 之间切换。
    /// </summary>
    /// <remarks>
    /// 命令只负责发起，编辑事务的生命周期由 ProcessStack 中的 BlockProcess 持有。
    /// </remarks>
    [CommandStyle(Style.DoNotRepeat | Style.NotUndoable)]
    public class BlockEditNewCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供其它代码通过 Instance 触发进入编辑。
        /// </summary>
        public BlockEditNewCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockEditNewCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称：旧版 Rhino 下借用原生命令名 BlockEdit 以接管双击行为，新版使用 BlockEditNew。
        /// 用户宏依赖该名称，不得随意调整判断条件。
        /// </summary>
        public override string EnglishName => Helper.CompatibleHelper.NeedToHack ? "BlockEdit" : "BlockEditNew";

        /// <summary>
        /// 命令入口：选块（含合法性校验）后创建 BlockProcess 并 Init 进入编辑。
        /// </summary>
        /// <remarks>
        /// 副作用：Init 会炸开实例、登记物体记账、隐藏实例引用、插入块原点、挂接 InEditUI 预览并写入 Undo 记录。
        /// 选择失败或 Init 失败时返回 Result.Failure。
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
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("ca63a3f4-579d-4dcf-98bc-c3236d95c622");
    }
}
