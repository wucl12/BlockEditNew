/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs
 * 职责：把选中的图块实例递归炸开成普通物体，并按“每个实例/每个嵌套实例一层组”的方式重新组织成 Rhino 组（块 → 组）。
 * 全局位置：独立辅助命令 BlockToGroup，由命令行或菜单按钮触发；与 GroupToBlockCommand 互为逆操作。
 * 关键概念：AddExploedeInstanceToDoc 自行实现实例炸开（原计划调用 AddExplodedInstancePieces，
 *           因属性丢失而改用自实现）；groupIndexes 承载祖先组编号，使嵌套结构在组层面原样还原。
 * 注意事项：只处理 InstanceReference；定义内无法转换的子物体会打印无效提示并跳过；
 *           count 用实例字段累计本次创建的组数，命令不可重入；命令体带有 TODO: complete command。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "BlockToGroup"：把选中的图块实例炸开，并为每层实例创建对应的 Rhino 组。
    /// 嵌套图块会被递归展开，父子组关系通过 groupIndexes 传递。
    /// </summary>
    public class BlockToGroupCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public BlockToGroupCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("673ca022-8c51-4a3c-bf69-ba9b86fac39d");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static BlockToGroupCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "BlockToGroup"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "BlockToGroup";

        /// <summary>
        /// 命令入口：让用户选择至少一个图块实例，关闭重绘后逐个调用 ExplodeToGroup，
        /// 最后恢复重绘并打印创建的组数量。
        /// </summary>
        /// <returns>未选中对象时返回 Nothing，否则 Success。</returns>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.BlockToGroupCommand);
            // TODO: complete command.
            GetObject getObject = new GetObject()
            {
                GeometryFilter = ObjectType.InstanceReference,
            };
            getObject.EnablePreSelect(true, true);
            getObject.SetCommandPrompt("Select blocks");
            GetResult result = getObject.GetMultiple(1, -1);
            if (result != GetResult.Object) return Result.Nothing;


            List<InstanceObject> objs = new List<InstanceObject>();
            foreach (ObjRef objRef in getObject.Objects())
            {
                objs.Add((InstanceObject)objRef.Object());
            }
            count = 0;
            doc.Views.RedrawEnabled = false;
            foreach (InstanceObject obj in objs)
            {
                ExplodeToGroup(doc, obj, null);
            }
            doc.Views.RedrawEnabled = true;
            RhinoApp.WriteLine($"Created {count} Groups");
            return Result.Success;
        }
        /// <summary>本次命令已创建的组数量，供结果提示使用。</summary>
        int count = 0;

        /// <summary>
        /// 递归炸开一个实例：先用 AddExploedeInstanceToDoc 把定义内子物体按实例变换复制到文档，
        /// 删除原实例并打印无法转换的子物体；当新物体多于一个时为它们新建一个组，
        /// 并把 groupIndexes 中的祖先组一并加入；若某个新物体仍是实例则继续递归。
        /// </summary>
        /// <param name="groupIndexes">上层递归传入的祖先组编号；顶层调用为 null。</param>
        void ExplodeToGroup(RhinoDoc doc, InstanceObject instance, int[] groupIndexes)
        {
            // 替换原生函数，可能导致属性丢失的问题
            // Guid[] ids = doc.Objects.AddExplodedInstancePieces(instance, false, true);
            Guid[] ids = AddExploedeInstanceToDoc(instance, out Guid[] invalidIds);
            doc.Objects.Delete(instance, true, true);
            foreach (Guid id in invalidIds)
            {
                string ss = Localize.FindInvalidObject + id.ToString();
                RhinoApp.WriteLine(ss);
            }
            int groupIndex = -1;
            if (ids.Length > 1)
            {
                groupIndex = doc.Groups.Add();
                count++;
            }
            foreach (Guid id in ids)
            {

                RhinoObject obj = doc.Objects.FindId(id);
                if (groupIndex != -1) obj.Attributes.AddToGroup(groupIndex);
                if (groupIndexes != null) foreach (int parentIndex in groupIndexes) obj.Attributes.AddToGroup(parentIndex);
                obj.CommitChanges();

                if (obj is InstanceObject subInstance)
                {
                    List<int> ints = new List<int>();
                    if (groupIndex != -1) ints.Add(groupIndex);
                    if (groupIndexes != null) ints.AddRange(groupIndexes);
                    if (ints.Count > 0) ExplodeToGroup(doc, subInstance, ints.ToArray());
                    else ExplodeToGroup(doc, subInstance, null);
                }
            }
        }
        /// <summary>
        /// 遍历实例定义中的所有子物体，逐个用 CreateInstanceObject 按实例变换复制到文档。
        /// </summary>
        /// <param name="invalidIds">定义中存在但未能成功转换的子物体 Id 列表。</param>
        /// <returns>成功复制到文档的新物体 Id 数组。</returns>
        Guid[] AddExploedeInstanceToDoc(InstanceObject instance, out Guid[] invalidIds)
        {
            RhinoObject[] subObjects = instance.InstanceDefinition.GetObjects();
            List<Guid> invalidObjects = new List<Guid>();
            List<Guid> explodedIds = new List<Guid>();
            foreach (RhinoObject subObject in subObjects)
            {
                RhinoObject explodedObject = CreateInstanceObject(subObject, instance.InstanceXform);
                if (explodedObject != null)
                {
                    explodedIds.Add(explodedObject.Id);
                }
                else
                {
                    invalidObjects.Add(subObject.Id);
                }
            }
            invalidIds = invalidObjects.ToArray();
            return explodedIds.ToArray();
        }
        /// <summary>
        /// 把一个定义内的子物体（可能是嵌套实例，也可能是普通物体）按 xform 变换复制到当前活动文档，
        /// 返回新物体；失败返回 null。逻辑从 BlockProcess 迁移而来：
        /// 嵌套实例用 AddInstanceObject 并叠加变换，普通物体用 Transform 复制。
        /// </summary>
        /// <remarks>内部固定使用 RhinoDoc.ActiveDoc，而非调用方文档；调用期间必须保证活动文档正确。</remarks>
        RhinoObject CreateInstanceObject(RhinoObject sourceObject, Transform xform)
        {
            RhinoDoc doc = RhinoDoc.ActiveDoc;
            Guid explodedObjectId;
            if (sourceObject is InstanceObject sourceInstanceObject)
            {
                InstanceDefinition instanceDefinition = sourceInstanceObject.InstanceDefinition;
                explodedObjectId = doc.Objects.AddInstanceObject(instanceDefinition.Index, xform * sourceInstanceObject.InstanceXform, sourceInstanceObject.Attributes);
            }
            else
            {
                try
                {
                    explodedObjectId = doc.Objects.Transform(sourceObject.Id, xform, false);
                }
                catch
                {
                    return null;
                }
            }
            RhinoObject explodedObject = doc.Objects.Find(explodedObjectId);
            if (explodedObject == null)
            {
                return null;
            }
            return explodedObject;
        }

    }
}
