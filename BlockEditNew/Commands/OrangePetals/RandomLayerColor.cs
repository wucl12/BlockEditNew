/*
 * 文件：BlockEditNew/Commands/OrangePetals/RandomLayerColor.cs
 * 职责：给图层面板中当前选中的每个图层随机分配一种颜色。
 * 全局位置：OrangePetals 独立小工具，与编辑事务无关；由按钮或命令 RandomLayerColor 触发，只改动 Layer 表并重绘视图。
 * 关键概念：图层“选中”是文档级选择状态（doc.Layers.GetSelected），与物体选择无关；Modify 的第三个参数 true 表示触发图层事件。
 * 注意事项：颜色分量用 random.Next(255)，取值 0..254，取不到纯通道 255（既有实现如此，未改动）。
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// RandomLayerColor 命令实现；把工具栏/Layer 面板中选中的图层批量染成随机色，用于快速区分图层。
    /// </summary>
    public class RandomLayerColor : Command
    {
        /// <summary>构造时登记命令单例，便于其它代码读取命令级 Settings。</summary>
        public RandomLayerColor()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("9c2a570f-8a40-4143-9161-a05333bb70c7");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static RandomLayerColor Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "RandomLayerColor";
        /// <summary>
        /// 取图层面板中已选中的图层索引，逐个用随机 RGB 改写颜色并 Modify 写回，最后重绘所有视图；没有选中图层时静默返回 Success。
        /// </summary>
        /// <remarks>
        /// 副作用：修改图层表颜色（Modify 传入 true 会触发图层事件）；doc.Views.Redraw 刷新所有视图。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.RandomLayerColor);
            doc.Layers.GetSelected(out List<int> layerIndices);
            if (layerIndices.Count > 0)
            {
                Random random = new Random();
                foreach (int layerIndex in layerIndices)
                {
                    Color color = Color.FromArgb(random.Next(255), random.Next(255), random.Next(255));
                    Layer layer = doc.Layers[layerIndex];
                    layer.Color = color;
                    doc.Layers.Modify(layer, layerIndex, true);
                }
            }
            doc.Views.Redraw();
            return Result.Success;
        }
    }
}
