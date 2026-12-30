/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockDisableMenuButtonsCommand.cs
 * 职责：翻转「无按钮模式」设置 Disable_MenuButtons，让编辑态的按钮菜单整体隐藏或恢复。
 * 全局位置：不依赖编辑进程，可由用户宏或 UI 直接运行；只改设置并重绘，真正的显示开关由 InEditUI.LinkCurrentPreview 读取 Disable_MenuButtons 后赋给 InEditUI.DisableMenuButtons。
 * 关键概念：SettingsManager.Get/Set（Set 默认立即写盘）、CustomSettings.Disable_MenuButtons（行号持久化）、InEditUI.DisableMenuButtons。
 * 注意事项：正在编辑时改设置不会立即生效，要等下一次 LinkCurrentPreview（重新进入编辑层）；命令带 NotUndoable，不能撤销。
 */
using System;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{

    /// <summary>
    /// 切换编辑态按钮菜单显示状态的开关命令，属于纯设置型命令，不参与编辑事务。
    /// </summary>
    /// <remarks>
    /// 与其它编辑命令不同，它不需要 ProcessStack 中有进程，任何时刻都能执行。
    /// </remarks>
    [CommandStyle(Style.NotUndoable)]
    public class BlockDisableMenuButtonsCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例。
        /// </summary>
        public BlockDisableMenuButtonsCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("357da532-f92c-410c-ae84-ca438a7e9663");
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static BlockDisableMenuButtonsCommand Instance { get; private set; }

        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockDisableMenuButtons";

        /// <summary>
        /// 命令入口：取反设置、写盘、上传统计、重绘，并按新状态给出中英文提示。
        /// </summary>
        /// <remarks>
        /// 副作用：SettingsManager.Set 会写设置文件；Usage.Mark 记一次统计；doc.Views.Redraw() 立即刷新视口。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {

            bool disableMenuButtons = !SettingsManager.Get(CustomSettings.Disable_MenuButtons);
            SettingsManager.Set(CustomSettings.Disable_MenuButtons, disableMenuButtons);
            Usage.Mark(UI.Elemets.ButtonType.DisableMenuButtonsCMD);
            doc.Views.Redraw();

            if (disableMenuButtons)
                RhinoApp.WriteLine(Localize.DisabledMenuButtons);
            else
                RhinoApp.WriteLine(Localize.EnabledMenuButtons);
            return Result.Success;
        }
    }

}
