/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockChangeOriginCommand.cs
 * 职责：实现编辑态「Change Block Origin」按钮对应的 BlockChangeOrigin 命令，在编辑中重新指定图块原点。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；仅当当前进程是 BlockProcess 时转发给 BlockProcess.BlockOrigin（OriginHelper_Block）.PerformChangeOrigin()，新轴先暂存，保存时由 CommitChangeOriginPoint 落实，属于「编辑中操作」环节。
 * 关键概念：OriginHelper_Block.IsOriginChanged / m_ChangeOriginTransform（暂存变换）、Preview_Block.SetNewInstanceAxis、InEditUI.PauseHelper（取点期间暂停交互绘制）。
 * 注意事项：组编辑下不可用（返回 Nothing）；无论用户是否成功取点都会打印 Localize.Success，反馈与结果不一致。
 */
using System;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 编辑态「Change Block Origin」按钮背后的命令，只对图块编辑（BlockProcess）生效。
    /// </summary>
    /// <remarks>
    /// 原点变更同样是延迟提交：命令只更新暂存变换与预览轴，文档层面的改动在保存流程完成。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockChangeOriginCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockChangeOriginCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockChangeOriginCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockChangeOrigin";
        /// <summary>
        /// 命令入口：要求当前进程是 BlockProcess，然后委托给 OriginHelper_Block 取新原点。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；PerformChangeOrigin 内部用 InEditUI.PauseHelper 暂停按钮绘制，
        /// 取点成功后开 Undo 记录并更新预览轴；非图块编辑时打印 Localize.NoBlockGroupOpened 并返回 Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if (ProcessStack.CurrentProcess is BlockProcess blockProcess)
            {
                Usage.Mark(UI.Elemets.ButtonType.ChangeOriginCMD);
                blockProcess.BlockOrigin.PerformChangeOrigin();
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
        public override Guid Id => new Guid("7c5771d3-738a-459e-8384-382306299052");
    }
}
