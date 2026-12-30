/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/LayerToBlockCommand.cs
 * 职责：把每个图层上的物体整体打包成以图层路径命名的图块，并把这些图块实例统一放到新建的 "BlockLayers" 图层上。
 * 全局位置：独立辅助命令 LayerToBlock，由命令行或菜单按钮触发；不进入 ProcessStack，属于图层批量整理工具。
 * 关键概念：每个图层对应一个名为 "LayerBlock: 全路径" 的 InstanceDefinition；同名定义存在则用 ModifyGeometry 覆盖，
 *           再检查 "BlockLayers" 层上是否已有对应实例，没有才新建（避免重复实例）。
 * 注意事项：默认只处理可见且未锁定的图层（allLayer=false 时启用过滤）；
 *           同名定义会被覆盖，重复运行可能改变已有实例的几何；
 *           图块原点取该层所选物体合并后的包围盒中心（Z 取最小）；没有有效包围盒时退回世界原点。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "LayerToBlock"：把每个图层的物体打包为一个图块定义并放置实例，
    /// 实例统一归入容器图层 "BlockLayers"。通过选项决定是否包含锁定/隐藏的图层与物体。
    /// </summary>
    public class LayerToBlockCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public LayerToBlockCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("c55b3866-33e3-4851-99d0-df4a1073a276");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static LayerToBlockCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "LayerToBlock"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "LayerToBlock";

        /// <summary>
        /// 命令入口：准备/复用容器图层 "BlockLayers"，逐层收集物体创建或更新实例定义，
        /// 保证每层在容器层上至多一个实例并选中它们，最后刷新视图。
        /// </summary>
        /// <returns>用户取消选项返回 Cancel，否则 Success。</returns>
        /// <remarks>副作用：创建图层与图块定义，可能覆盖同名定义；选中所有新建/命中的实例。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.LayerToBlockCommand);
            CommandSetting setting = new CommandSetting(doc, Localize.LayerToBlock, this);
            string allLayersString = Localize.AllLayers;
            string allObjectsString = Localize.AllObjects;
            setting.AddBool(allLayersString, false, Localize.NoLockedHiddenLayer, allLayersString);
            setting.AddBool(allObjectsString, false, Localize.NoLockedHiddenObject, allObjectsString);
            if (setting.LoopSetting() == GetResult.Cancel) return Result.Cancel;
            bool allLayer = setting.GetBool(allLayersString);
            bool allObject = setting.GetBool(allObjectsString);

            List<Guid> newBlockGuids = new List<Guid>();

            Layer layerNew = new Layer()
            {
                Name = "BlockLayers",
            };
            int newLayerIndex = doc.Layers.FindByFullPath("BlockLayers", -1);
            if (newLayerIndex == -1) newLayerIndex = doc.Layers.Add(layerNew);
            else doc.Layers.ForceLayerVisible(newLayerIndex);



            foreach (Layer layer in doc.Layers)
            {
                if (layer.IsReference || !layer.IsValid || layer.Index == newLayerIndex) continue;
                if (!allLayer && (!layer.IsVisible || layer.IsLocked)) continue;
                int layerIndex = layer.Index;
                ObjectEnumeratorSettings filter = new ObjectEnumeratorSettings()
                {
                    LayerIndexFilter = layerIndex,
                    LockedObjects = allObject,
                    ReferenceObjects = false,
                    HiddenObjects = allObject,
                    IncludeGrips = false,
                    IncludePhantoms = false,
                };
                BoundingBox box = BoundingBox.Empty;
                string name = "LayerBlock: " + layer.FullPath.Replace("::", " / ");

                List<GeometryBase> geos = new List<GeometryBase>();
                List<ObjectAttributes> attrs = new List<ObjectAttributes>();
                foreach (RhinoObject obj in doc.Objects.GetObjectList(filter))
                {
                    geos.Add(obj.Geometry);
                    attrs.Add(obj.Attributes);
                    BoundingBox objectBox = obj.Geometry.GetBoundingBox(true);
                    if (objectBox.IsValid) box.Union(objectBox);
                }
                if (geos.Count > 0)
                {
                    Point3d pt = box.IsValid ? box.PointAt(0.5, 0.5, 0) : Point3d.Origin;
                    InstanceDefinition definition = doc.InstanceDefinitions.Find(name);
                    int index;
                    if (definition == null)
                    {
                        index = doc.InstanceDefinitions.Add(name, "", pt, geos, attrs);
                    }
                    else
                    {
                        doc.InstanceDefinitions.ModifyGeometry(definition.Index, geos, attrs);
                        index = definition.Index;
                    }

                    Guid parentId = doc.InstanceDefinitions[index].Id;
                    bool notFind = true;
                    foreach (RhinoObject robj in doc.Objects.FindByLayer(doc.Layers.FindIndex(newLayerIndex)))
                    {
                        if (robj.ObjectType == ObjectType.InstanceReference && ((InstanceReferenceGeometry)robj.Geometry).ParentIdefId == parentId)
                        {
                            notFind = false;
                            newBlockGuids.Add(robj.Id);
                            break;
                        }
                    }
                    if (notFind)
                    {
                        ObjectAttributes attr = new ObjectAttributes();
                        attr.LayerIndex = newLayerIndex;
                        Guid id = doc.Objects.AddInstanceObject(index, Transform.Translation((Vector3d)pt), attr);
                        newBlockGuids.Add(id);
                    }

                }
            }
            if (newBlockGuids.Count > 0) doc.Objects.Select(newBlockGuids);

            doc.Views.Redraw();
            return Result.Success;
        }
    }
}
