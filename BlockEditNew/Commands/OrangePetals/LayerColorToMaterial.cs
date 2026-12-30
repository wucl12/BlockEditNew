/*
 * 文件：BlockEditNew/Commands/OrangePetals/LayerColorToMaterial.cs
 * 职责：把选中图层的颜色写入其绑定材质；若图层尚未绑定材质，则新建同名材质并绑定。
 * 全局位置：独立小工具，不参与编辑事务；命令入口遍历 doc.Layers 选中项，直接修改材质表与图层表。与 LayerMaterialToColor 互为反向操作。
 * 关键概念：RenderMaterialIndex == -1 表示未绑定材质；Material.IsReference 为引用材质需跳过；新建材质用 doc.Materials.Add(material, false)。
 * 注意事项：新材质以图层名命名，可能与已有材质重名；只改图层/材质表，不改物体属性（物体仍按“按图层材质”解析到该材质）；不主动 Redraw。
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using BlockEditNew.Helper;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 命令：把选中图层颜色同步到其渲染材质；没有材质的图层会现场新建一个材质并绑定。
    /// 与 <see cref="LayerMaterialToColor"/> 方向相反。
    /// </summary>
    public class LayerColorToMaterial : Command
    {
        /// <summary>Rhino 构造命令实例时回填静态 Instance 单例。</summary>
        public LayerColorToMaterial()
        {
            Instance = this;
        }
        /// <summary>命令单例，由构造函数回填。</summary>
        public static LayerColorToMaterial Instance { get; private set; }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("6aef558e-2c64-4404-bd7b-5a8efa78f7d2");
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "LayerColorToMaterial";
        /// <summary>
        /// 命令入口：对每个选中图层，若已有可写材质则改其 DiffuseColor；若没有材质则新建一个以图层名命名的材质并绑定到该图层。
        /// 未选中图层时返回 Result.Nothing。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.LayerColorToMaterial);
            var layers = doc.Layers;
            if (!layers.GetSelected(out List<int> layerIndices)) return Result.Nothing;
            foreach (int layerIndex in layerIndices)
            {
                Layer layer = layers.FindIndex(layerIndex);
                Color color = layer.Color;
                int materialIndex = layer.RenderMaterialIndex;
                if (materialIndex != -1)
                {
                    Material material = doc.Materials.FindIndex(materialIndex);
                    if (material == null || material.IsReference) continue;
                    material.DiffuseColor = color;
                    doc.Materials.Modify(material, materialIndex, true);
                }
                else
                {
                    Material material = new Material();
                    material.DiffuseColor = color;
                    material.Name = layer.Name;
                    materialIndex = doc.Materials.Add(material, false);
                    layer.RenderMaterialIndex = materialIndex;
                    layers.Modify(layer, layerIndex, true);
                }
            }
            return Result.Success;
        }
    }
}
