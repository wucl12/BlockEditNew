/*
 * 文件：BlockEditNew/Commands/EditorCommands/AlignCPlaneWithBlockCommand.cs
 * 职责：编辑态「Align CPlane」按钮对应的 CPlaneAlignWithBlock 命令，切换「打开图块时自动对齐视图工作平面」设置。
 * 全局位置：UI/Menu/ButtonControl 经 InEditUI.RunCommandWhileEditing 触发；仅当当前进程是 BlockProcess 时翻转 CustomSettings.CPlaneAlignWithBlock，设置由进入编辑的流程读取并生效。
 * 关键概念：CustomSettings.CPlaneAlignWithBlock（行号持久化）、SettingsManager.Get/Set、BlockProcess。
 * 注意事项：命令名与文件名不一致（EnglishName 为 CPlaneAlignWithBlock），宏调用要用该名；翻转后不重绘也无文字反馈；非图块编辑时返回 Nothing。
 */
using System;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.EditorCommands
{

    /// <summary>
    /// 图块编辑专用的 CPlane 对齐开关命令，本质是设置项切换而非几何操作。
    /// </summary>
    /// <remarks>
    /// 开关只影响下一次进入图块编辑时的对齐行为，当前视图不会立即改变。
    /// </remarks>
    [CommandStyle(Style.NotUndoable | Style.DoNotRepeat)]
    public class AlignCPlaneWithBlockCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例，供 UI/Menu 通过 Instance 直接调用。
        /// </summary>
        public AlignCPlaneWithBlockCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值。
        /// </summary>
        public static AlignCPlaneWithBlockCommand Instance { get; private set; }
        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "CPlaneAlignWithBlock";
        /// <summary>
        /// 命令入口：在 BlockProcess 下翻转 CPlaneAlignWithBlock 设置。
        /// </summary>
        /// <remarks>
        /// 副作用：Usage.Mark 记一次统计；SettingsManager.Set 会立即写盘。
        /// 非图块编辑时打印 Localize.NoBlockGroupOpened 并返回 Result.Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if (ProcessStack.CurrentProcess is BlockProcess blockProcess)
            {
                Usage.Mark(UI.Elemets.ButtonType.AlignCPlaneCommand);
                bool curState = SettingsManager.Get(CustomSettings.CPlaneAlignWithBlock);
                SettingsManager.Set(CustomSettings.CPlaneAlignWithBlock, !curState);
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
        public override Guid Id => new Guid("a9ce54b2-f30d-478e-a6da-a87128a7f3ac");

    }
}
