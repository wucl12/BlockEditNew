/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/LayerVisibleInvertCommand.cs
 * 职责：一次性反转文档中所有图层的可见性（可见变隐藏、隐藏变可见）。
 * 全局位置：独立辅助命令 LayerVisibleInvert，由命令行或菜单按钮触发；标有 Transparent/DoNotRepeat，
 *           可在其它命令运行过程中以透明方式执行；不进入 ProcessStack 编辑流程。
 * 关键概念：直接遍历 doc.Layers 翻转 IsVisible，翻转期间关闭 RedrawEnabled，结束后统一 Redraw。
 * 注意事项：属性采用 [CommandStyle(Style.DoNotRepeat | Style.Transparent)]，因此不会被 Rhino 压入命令重复栈；
 *           图层数量很多时仍会逐层产生 Undo 记录。
 */
using System;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    [CommandStyle(Style.DoNotRepeat | Style.Transparent)]
    /// <summary>
    /// Rhino 命令 "LayerVisibleInvert"：翻转所有图层的可见性开关。
    /// 设计为透明、不可重复命令，便于在其它命令进行中临时调用。
    /// </summary>
    public class LayerVisibleInvertCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public LayerVisibleInvertCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("7368eefa-2efb-44f1-a0ee-88caa679adf2");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static LayerVisibleInvertCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "LayerVisibleInvert"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "LayerVisibleInvert";

        /// <summary>
        /// 命令入口：关闭重绘，逐层翻转 IsVisible，恢复重绘并刷新视图。
        /// </summary>
        /// <remarks>副作用：改写所有图层的可见性；不判断图层是否被引用/锁定。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.LayerVisibleInvertCommand);
            doc.Views.RedrawEnabled = false;
            foreach (Layer layer in doc.Layers)
            {
                layer.IsVisible = !layer.IsVisible;
            }
            doc.Views.RedrawEnabled = true;
            doc.Views.Redraw();
            return Result.Success;
        }
    }
}
