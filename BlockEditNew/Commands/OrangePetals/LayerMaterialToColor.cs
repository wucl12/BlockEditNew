/*
 * 文件：BlockEditNew/Commands/OrangePetals/LayerMaterialToColor.cs
 * 职责：把选中图层所绑定渲染材质的 DiffuseColor 写回为图层颜色。
 * 全局位置：独立小工具，不参与编辑事务；命令入口读取 doc.Layers 的选中项，逐个改写 Layer.Color 后提交。与 LayerColorToMaterial 互为反向操作（材质→图层 vs 图层→材质）。
 * 关键概念：Layers.GetSelected 取选中图层索引；RenderMaterialIndex == -1 表示该层未绑定材质；Material.IsReference 表示引用材质，必须跳过。
 * 注意事项：只改图层颜色，不改材质本身；引用材质静默跳过；不主动 Redraw，依赖命令结束后 Rhino 的常规重绘。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 命令：把选中图层的渲染材质漫反射色同步到图层颜色，方便按材质统一图层显示配色。
    /// 与 <see cref="LayerColorToMaterial"/> 方向相反。
    /// </summary>
    public class LayerMaterialToColor : Command
    {
        /// <summary>Rhino 构造命令实例时回填静态 Instance 单例。</summary>
        public LayerMaterialToColor()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("89d66f7e-72e6-472e-a267-7f5c858feed6");
        /// <summary>命令单例，由构造函数回填。</summary>
        public static LayerMaterialToColor Instance { get; private set; }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "LayerMaterialToColor";
        /// <summary>
        /// 命令入口：若图层面板中有选中图层，就逐层把其材质漫反射色写回图层颜色。
        /// 材质索引为 -1 或材质为引用对象时静默跳过该层；未选中任何图层时返回 Result.Nothing。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.LayerMaterialToColor);
            var layers = doc.Layers;
            if (!layers.GetSelected(out List<int> layerIndices)) return Result.Nothing;
            foreach (int layerIndex in layerIndices)
            {
                Layer layer = layers.FindIndex(layerIndex);
                int materialIndex = layer.RenderMaterialIndex;
                if (materialIndex != -1)
                {
                    Material material = doc.Materials.FindIndex(materialIndex);
                    if (material == null || material.IsReference) continue;
                    layer.Color = material.DiffuseColor;
                    layers.Modify(layer, layerIndex, true);
                }
            }
            return Result.Success;
        }
    }
}
