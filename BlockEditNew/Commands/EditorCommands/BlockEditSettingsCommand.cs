/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockEditSettingsCommand.cs
 * 职责：打开插件的用户设置对话框，并阻塞式地校验互斥选项（Esc 取消/Esc 保存、菜单固定左上/右上），有冲突就重新弹出。
 * 全局位置：编辑态菜单的 Settings 按钮经 InEditUI.RunCommandWhileEditing 触发，也可由用户宏直接运行；只操作 SettingsManager，不进入编辑事务。
 * 关键概念：SettingsManager.ShowSettingsDialog（用 ShowCheckListBox 勾选，最后一项才写盘）、CustomSettings 的互斥对、Localize 中英文提示。
 * 注意事项：冲突时用 while(true) 反复弹设置窗，用户若点取消且两处冲突依旧存在会再次被弹出，可能形成难以退出的循环；命令带 NotUndoable。
 */
using System;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 打开并校验用户设置的命令，确保互斥选项不会同时为真。
    /// </summary>
    /// <remarks>
    /// 设置以 CustomSettings 枚举值作为行号持久化，具体写盘由 SettingsManager 负责。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class BlockEditSettingsCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public BlockEditSettingsCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockEditSettingsCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockEditSettings";

        /// <summary>
        /// 命令入口：弹出设置对话框，若 Esc 两项或菜单固定两角同时勾选则提示并重新弹出，直至无冲突。
        /// </summary>
        /// <remarks>
        /// 副作用：可能多次写设置文件（ShowSettingsDialog 最后一次勾选才 writeNow）；结束时 Usage.Mark 记一次统计并重绘视口。
        /// 对话框被用户取消时不会写入任何值，因此已有冲突不会因此消失，循环仅靠用户改勾选来退出。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            SettingsManager.ShowSettingsDialog(Localize.RunningInEnglish);
            while (true)
            {
                bool conflictESC = SettingsManager.Get(CustomSettings.EscCancel) && SettingsManager.Get(CustomSettings.EscSave);
                bool conflictCorner = SettingsManager.Get(CustomSettings.MenuFixedOnLeftCorner) && SettingsManager.Get(CustomSettings.MenuFixedOnRightCorner);
                if (conflictESC)
                {
                    Rhino.UI.Dialogs.ShowMessage(Localize.CannotCheckEscCancelAndSaveAtSameTime, Localize.Error);
                    SettingsManager.ShowSettingsDialog(Localize.RunningInEnglish);
                }
                else if (conflictCorner)
                {
                    Rhino.UI.Dialogs.ShowMessage(Localize.CannotCheckBothFixMenuCornerAtSameTime, Localize.Error);
                    SettingsManager.ShowSettingsDialog(Localize.RunningInEnglish);
                }
                else break;
            }
            Usage.Mark(ButtonType.ChangeSettingsCMD);
            doc.Views.Redraw();
            return Result.Success;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("a8db922e-48ae-4862-b22f-daed2fb776fe");
    }
}
