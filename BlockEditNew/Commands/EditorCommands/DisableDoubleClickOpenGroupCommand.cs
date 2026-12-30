/*
 * 文件：BlockEditNew/Commands/EditorCommands/DisableDoubleClickOpenGroupCommand.cs
 * 职责：翻转设置 Disable_GroupEdit_with_DoubleClick，控制「双击是否打开组编辑」。
 * 全局位置：设置由 Starter_Group.StartGourpEdit_OnDoubleClick 在用户双击组时读取，本命令只是用户切换开关的入口，可由宏或工具栏按钮调用。
 * 关键概念：CustomSettings.Disable_GroupEdit_with_DoubleClick（行号持久化）、SettingsManager.Get/Set、Starter_Group 的双击流程。
 * 注意事项：命令没有单例也没有构造函数（靠命令名调用）；提示文案按切换前后状态输出，容易与变量名 preState 的语义混淆（preState 为旧值）；命令带 NotUndoable。
 */
using System;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 切换「禁用双击打开组」设置的命令，属纯设置型命令，不参与编辑事务。
    /// </summary>
    /// <remarks>
    /// 禁用后仍可通过 GroupEdit 命令手动进入组编辑，只是双击不再触发。
    /// </remarks>
    [CommandStyle(Style.NotUndoable)]
    public class DisableDoubleClickOpenGroupCommand : Command
    {
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("b299b659-e008-4822-b951-be9420f566ba");
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "DisableDoubleClickOpenGroup";
        /// <summary>
        /// 命令入口：取反设置、写盘、上传统计，并按新状态打印中英文提示。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；SettingsManager.Set 会立即写设置文件，下次双击组时生效。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.GroupEditDisableCommand);

            bool preState = SettingsManager.Get(CustomSettings.Disable_GroupEdit_with_DoubleClick);
            SettingsManager.Set(CustomSettings.Disable_GroupEdit_with_DoubleClick, !preState);

            if (!preState)
                RhinoApp.WriteLine(Localize.EnabledGroupDoubleClickEdit);
            else
                RhinoApp.WriteLine(Localize.DisabledGroupDoubleClickEdit);

            return Result.Success;
        }

    }
}
