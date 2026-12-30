/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockEditFromCrashCommand.cs
 * 职责：提供手动触发的崩溃恢复命令 BlockEditFromCrash，在打开「编辑中途崩溃/未正常退出」的文件后重建编辑态。
 * 全局位置：正常路径由 BlockEditNew_Plugin.ReadDocument 依据 3dm 自定义 chunk 中的栈深度自动调用 RecoverHelper.RecoverEditing(count)；本命令是用户手动兜底，传入 -1 表示层数未知、按物体 UserData 中实际记录恢复。
 * 关键概念：RecoverHelper.RecoverEditing(-1)、ProcessStack.IsNotEmpty（已有编辑时不重复恢复）、InEditInfo/ObjInfo_Stack 里的逐层记账。
 * 注意事项：类默认为 internal（未写 public），没有单例字段；提示信息是硬编码英文；恢复前若栈非空则直接返回 Nothing。
 */
using System;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 崩溃恢复的手动入口命令，把文档中残留的 BlockEditUserData 逐层还原为可继续编辑的进程栈。
    /// </summary>
    /// <remarks>
    /// 恢复过程不修改原物体几何，只重建记账与进程；若数据不完整，RecoverHelper 会弹错误框并中止。
    /// </remarks>
    class BlockEditFromCrashCommand: Command
    {
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        /// <remarks>命令对外可见，用户可在崩溃后手动执行。</remarks>
        public override Guid Id => new Guid("629d7404-89db-4b57-ae92-3faaf697b52d");
        /// <summary>
        /// 命令的外部名称，用户宏与恢复流程按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockEditFromCrash";
        /// <summary>
        /// 命令入口：确认当前没有编辑进程后，用 RecoverHelper 按 UserData 恢复全部编辑层。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；RecoverHelper 会执行 UndoHelper.ActiveUndo、逐层 ProcessStack.Push、
        /// 重新挂接 InEditUI 预览并重绘。已有编辑进程时打印英文提示并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.BlockEditFromCrashCommand);
            if(ProcessStack.IsNotEmpty)
            {
                RhinoApp.WriteLine("There is block edit process running.");
                return Result.Nothing;
            }
            RecoverHelper recover = new RecoverHelper(doc);
            recover.RecoverEditing(-1);
            return Result.Success;
        }
    }
}
