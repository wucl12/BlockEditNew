/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/UniqueBlocksCommand.cs
 * 职责：把选中的图块实例按原定义分组，为每组复制出一份独立的新图块定义，并用新定义替换这些实例，使它们不再与其它实例共享定义。
 * 全局位置：独立辅助命令 UniqueBlocks，由命令行或菜单按钮触发；与编辑态内的唯一化操作语义相近，但作用于文档级多选，不进入 ProcessStack。
 * 关键概念：blocksToUniqueGroups 以原 InstanceDefinition.Id 为键聚合实例；对每组复制定义内几何与属性、创建新定义、
 *           按原实例的 Xform 重新放置实例，最后删除旧实例。
 * 注意事项：linked/reference 定义会被拒绝并打印提示（此时不做任何修改）；
 *           替换后实例 Id 全部改变，组、图层、颜色等靠 Attributes 复制保留；
 *           成功/失败信息为硬编码英文，未接入 Localize。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "UniqueBlocks"：把共享同一定义的选中实例各自复制出一份新定义，从而“断开”它们之间的定义共享。
    /// 只处理文档级别（IsSelected(false)==2，即完全选中）的图块实例。
    /// </summary>
    public class UniqueBlocksCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public UniqueBlocksCommand()
        {
            Instance = this;
        }
        /// <summary>命令单例，由构造函数写入。</summary>
        public static UniqueBlocksCommand Instance { get; private set; }
        public override Guid Id => new Guid("197484a7-834c-4fff-8aa0-c31e9e44683a");
        /// <summary>
        /// 命令英文名 "UniqueBlocks"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "UniqueBlocks";
        /// <summary>
        /// 命令入口：扫描全部选中（完全选中）的图块实例，按 InstanceDefinition.Id 聚合，
        /// 再逐组调用 UniqueOneGroupOfBlocks 建立独立定义。
        /// </summary>
        /// <returns>没有任何选中图块时打印 "No Blocks Selected" 并返回 Nothing，否则 Success。</returns>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {

            Usage.Mark(UI.Elemets.ButtonType.UniqueBlocksCommand);
            Dictionary<Guid, List<InstanceObject>> blocksToUniqueGroups = new Dictionary<Guid, List<InstanceObject>>();

            foreach (RhinoObject obj in doc.Objects)
            {
                if (obj is InstanceObject instanceObject && obj.IsSelected(false) == 2)
                {
                    if (blocksToUniqueGroups.ContainsKey(instanceObject.InstanceDefinition.Id))
                    {
                        blocksToUniqueGroups[instanceObject.InstanceDefinition.Id].Add(instanceObject);
                    }
                    else
                    {
                        blocksToUniqueGroups[instanceObject.InstanceDefinition.Id] = new List<InstanceObject>() { instanceObject };
                    }
                }
            }
            if (blocksToUniqueGroups.Count == 0)
            {
                RhinoApp.WriteLine("No Blocks Selected");
                return Result.Nothing;
            }
            foreach (var instances in blocksToUniqueGroups.Values)
            {
                UniqueOneGroupOfBlocks(doc, instances);
            }

            return Result.Success;

        }

        /// <summary>
        /// 为共享同一原定义的一组实例创建一份新的独立定义：先拒绝 linked/reference 定义，
        /// 复制原定义内所有物体的几何与属性新建 InstanceDefinition，
        /// 再按每个原实例的变换放置新实例、删除旧实例并选中新实例。
        /// </summary>
        /// <param name="instances">共享同一定义的实例集合；集合为空或原定义为链接块时直接返回。</param>
        /// <remarks>副作用：关闭/恢复重绘与当前选择集，删除旧实例；新定义名由 GetUnusedInstanceDefinitionName 自动避重。</remarks>
        void UniqueOneGroupOfBlocks(RhinoDoc doc, List<InstanceObject> instances)
        {
            if (instances.Count > 0)
            {
                InstanceDefinition oldParent = instances[0].InstanceDefinition;

                if (oldParent.ArchiveFileStatus != InstanceDefinitionArchiveFileStatus.NotALinkedInstanceDefinition || oldParent.IsReference)
                {
                    string message = $"Cannot make unique linked block of block {instances[0].Id}";
                    RhinoApp.WriteLine(message);
                    return;
                }

                doc.Objects.UnselectAll();
                doc.Views.RedrawEnabled = false;


                string name = doc.InstanceDefinitions.GetUnusedInstanceDefinitionName(oldParent.Name);

                // Create A New Block Instance Definition
                List<GeometryBase> geos = new List<GeometryBase>();
                List<ObjectAttributes> attrs = new List<ObjectAttributes>();
                foreach (RhinoObject obj in oldParent.GetObjects())
                {
                    geos.Add(obj.Geometry);
                    attrs.Add(obj.Attributes);
                }
                int index = doc.InstanceDefinitions.Add(name, oldParent.Description, Point3d.Origin, geos, attrs);

                //Replace Old with New Definition
                List<Guid> newIDs = new List<Guid>();
                foreach (InstanceObject obj in instances)
                {
                    InstanceReferenceGeometry refGeo = obj.Geometry as InstanceReferenceGeometry;
                    newIDs.Add(doc.Objects.AddInstanceObject(index, refGeo.Xform, obj.Attributes));
                    doc.Objects.Delete(obj, true);
                }

                doc.Objects.Select(newIDs, true);

                doc.Views.RedrawEnabled = true;


                RhinoApp.WriteLine($"Uniqued {instances.Count} blocks from \"{oldParent.Name}\" into \"{name}\"");
                return;
            }
        }

    }
}
