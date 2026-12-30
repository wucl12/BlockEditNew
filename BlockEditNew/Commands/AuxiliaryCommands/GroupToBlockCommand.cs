/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/GroupToBlockCommand.cs
 * 职责：把用户选择的若干 Rhino 组（含嵌套组）转换成图块实例（组 → 块），并处理组之间的包含/重叠关系。
 * 全局位置：独立辅助命令 GroupToBlock，由命令行或菜单按钮触发；与 BlockToGroupCommand 互为逆操作；
 *           执行前先调用 Starter_Group.CleanGroups 修复坏组。
 * 关键概念：GroupRelation 用 parents/children/overLaps 描述一个组在“组嵌套森林”中的位置；
 *           只有顶层组（IsTopParent）与独立组（IsStandalong）作为递归入口，ToBlock 会先转换子组再把子块实例并入父块。
 * 注意事项：成员重叠但既非子集也非超集时判为 overlapError，选中冲突组并弹窗取消；
 *           转换过程中会 Transform 并删除文档物体，最后原组关系随物体删除而消失；
 *           转换完成后新增图块的内部几何来自组员几何的复制。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Groups;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "GroupToBlock"：把选中的组（含嵌套）转换为图块实例。
    /// 先清理坏组、解析组嵌套关系，确认无非法重叠后从顶层/独立组开始递归转换。
    /// </summary>
    public class GroupToBlockCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public GroupToBlockCommand()
        {
            Instance = this;
        }

        public override Guid Id => new Guid("7249190c-ef39-47c3-93f4-6790016495f2");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static GroupToBlockCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "GroupToBlock"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "GroupToBlock";
        /// <summary>
        /// 命令入口：清理坏组 → 让用户按组选择物体 → 汇总涉及的组编号（剔除成员不足 2 的组）→
        /// 构造 GroupRelation 森林并两两检查关系；若发现“重叠但非嵌套”则选中冲突组弹窗并取消，
        /// 否则从顶层/独立组开始递归 ToBlock，最后打印转换数量。
        /// </summary>
        /// <returns>选择失败返回 Nothing，关系冲突返回 Cancel，成功返回 Success。</returns>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.GroupToBlockCommand);
            Starter_Group.CleanGroups(doc);

            GetObject getObject = new GetObject()
            {
                GroupSelect = true,
                SubObjectSelect = false,
                ReferenceObjectSelect = false,
            };
            getObject.EnablePreSelect(true, true);
            getObject.SetCommandPrompt("Select groups");
            getObject.SetCustomGeometryFilter(GroupObjectFilter);
            GetResult result = getObject.GetMultiple(1, -1);

            if (result != GetResult.Object) return Result.Nothing;
            HashSet<int> groups = new HashSet<int>();
            foreach (ObjRef objRef in getObject.Objects())
            {
                groups.UnionWith(objRef.Object().Attributes.GetGroupList());
            }
            var Groups = doc.Groups;

            groups.RemoveWhere(x => Groups.GroupObjectCount(x) < 2);

            GroupRelation[] groupRelations = groups.Select(groupIndex => new GroupRelation(groupIndex, Groups.FindIndex(groupIndex).Name, Groups.GroupMembers(groupIndex))).ToArray();

            int count = groupRelations.Length;
            int count_1 = count - 1;


            bool hasError = false;
            for (int i = 0; i < count_1; i++)
            {
                GroupRelation relation1 = groupRelations[i];

                for (int j = i + 1; j < count; j++)
                {
                    GroupRelation relation2 = groupRelations[j];
                    hasError = hasError || relation1.CheckRelation(relation2);
                }
            }
            doc.Views.RedrawEnabled = false;
            if (hasError)
            {

                doc.Objects.UnselectAll();
                foreach (GroupRelation relation in groupRelations)
                {
                    if (relation.overlapError)
                    {
                        doc.Objects.Select(relation.groupIDs);
                    }
                }
                string message = Localize.FindOverlapGroupButNotNested;
                doc.Views.RedrawEnabled = true;
                Dialogs.ShowMessage(message, Localize.Error);

                return Result.Cancel;
            }
            Dictionary<int, GroupRelation> relationDict = groupRelations.ToDictionary(x => x.index, x => x);
            foreach (GroupRelation relation in groupRelations.Where(x => x.IsTopParent || x.IsStandalong))
            {
                relation.ToBlock(doc, relationDict);
            }
            RhinoApp.WriteLine($"Converted {groupRelations.Length} groups to blocks");
            doc.Views.RedrawEnabled = true;
            return Result.Success;
        }

        /// <summary>
        /// GetObject 的自定义几何过滤器：只接受至少属于一个组的物体。
        /// </summary>
        bool GroupObjectFilter(RhinoObject obj, GeometryBase geo, ComponentIndex index)
        {
            return obj.Attributes.GroupCount > 0;
        }

    }

    /// <summary>
    /// 描述一个 Rhino 组在“组嵌套森林”中的位置：记录组编号、成员 Id、名称与合并包围盒，
    /// 通过 CheckRelation 计算与其它组的父子或非法重叠关系，最终由 ToBlock 把该组（及其子组）实例化为图块。
    /// </summary>
    class GroupRelation
    {
        /// <summary>组在文档中的编号（Rhino Group.Index）。</summary>
        public int index;
        /// <summary>该组全部成员的物体 Id 集合，用于判定组之间的包含/重叠关系。</summary>
        public HashSet<Guid> groupIDs;
        /// <summary>包含本组的父组编号。</summary>
        readonly List<int> parents;
        /// <summary>本组包含的子组编号。</summary>
        readonly List<int> children;
        /// <summary>与本组成员相交（含父子关系）的组编号。</summary>
        readonly List<int> overLaps;
        /// <summary>检测到“成员重叠但既非子集也非超集”的非法嵌套时为 true。</summary>
        public bool overlapError = false;
        /// <summary>所有组员精确包围盒的并集，用作新块的原点与变换基准。</summary>
        BoundingBox box = BoundingBox.Empty;
        /// <summary>本组转换成图块后产生的新实例 Id；Guid.Empty 表示尚未转换或转换失败。</summary>
        Guid blockID;
        /// <summary>目标图块定义名，初始取自组名；与既有定义重名时会在 ToBlock 中自动改名。</summary>
        string name;
        /// <summary>独立组：与任何其它组都没有共同成员，可作为转换入口。</summary>
        public bool IsStandalong => overLaps.Count == 0;
        /// <summary>顶层组：与子组有交集但没有父组，可作为转换入口。</summary>
        public bool IsTopParent => overLaps.Count > 0 && parents.Count == 0;

        /// <summary>
        /// 由组编号、组名与该组成员物体构造：记录成员 Id，合并成员精确包围盒得到 box，
        /// 并初始化父子/重叠列表与空的 blockID。
        /// </summary>
        public GroupRelation(int index, string name, RhinoObject[] objs)
        {
            this.index = index;
            this.name = name;
            groupIDs = objs.Select(x => x.Id).ToHashSet();
            foreach (var obj in objs)
            {
                box.Union(obj.Geometry.GetBoundingBox(true));
            }
            parents = new List<int>();
            children = new List<int>();
            overLaps = new List<int>();
            blockID = Guid.Empty;
        }

        /// <summary>
        /// 计算与另一个组的关系：成员集合有交集时互相登记 overLaps；
        /// 再按真子集/真超集判定父子关系，两者都不是则把双方标记为 overlapError。
        /// </summary>
        /// <returns>本对象的 overlapError（注意：调用会同时修改 another 的状态）。</returns>
        public bool CheckRelation(GroupRelation another)
        {
            if (another.groupIDs.Overlaps(groupIDs))
            {
                overLaps.Add(another.index);
                another.overLaps.Add(index);
                if (another.groupIDs.IsProperSubsetOf(groupIDs))
                {
                    another.parents.Add(index);
                    children.Add(another.index);
                }
                else if (another.groupIDs.IsProperSupersetOf(groupIDs))
                {
                    parents.Add(another.index);
                    another.children.Add(index);
                }
                else
                {
                    overlapError = true;
                    another.overlapError = true;
                }
            }
            return overlapError;
        }

        /// <summary>
        /// 把本组（先递归转换所有子组）转换为图块：以包围盒中心为原点建立与世界 XY 对齐的平面，
        /// 将保留的物体变换到该平面、复制几何与属性创建 InstanceDefinition，再在平面处放置实例并删除原始组员。
        /// 已经转换过（blockID 非空）则直接返回。
        /// </summary>
        /// <param name="relations">组编号到 GroupRelation 的映射，用于查找子组。</param>
        /// <remarks>副作用：Transform/Delete 文档物体；定义名冲突时自动改名；失败只打印提示不抛异常。</remarks>
        public void ToBlock(RhinoDoc doc, Dictionary<int, GroupRelation> relations)
        {
            if (blockID != Guid.Empty) return;
            HashSet<Guid> savedIds = groupIDs.ToHashSet();
            foreach (int ii in children)
            {
                GroupRelation child = relations[ii];
                child.ToBlock(doc, relations);
                savedIds.Add(child.blockID);
                savedIds.ExceptWith(child.groupIDs);
            }

            Plane plane = Plane.WorldXY;
            plane.Origin = box.Center;

            Transform trans = Transform.PlaneToPlane(plane, Plane.WorldXY);

            List<GeometryBase> geos = new List<GeometryBase>();
            List<ObjectAttributes> attrs = new List<ObjectAttributes>();

            foreach (Guid id in savedIds)
            {
                Guid id2 = doc.Objects.Transform(id, trans, true);
                RhinoObject obj = doc.Objects.FindId(id2);
                geos.Add(obj.Geometry.Duplicate());
                attrs.Add(obj.Attributes.Duplicate());
            }
            if (doc.InstanceDefinitions.Find(name) != null)
                name = doc.InstanceDefinitions.GetUnusedInstanceDefinitionName(name);
            int definitionIndex = doc.InstanceDefinitions.Add(name, "from group", Point3d.Origin, geos, attrs);
            if (definitionIndex == -1)
            {
                RhinoApp.WriteLine(Localize.CannotCreateBlockFromGroup + name);
                return;
            }

            Guid newID = doc.Objects.AddInstanceObject(definitionIndex, Transform.PlaneToPlane(Plane.WorldXY, plane));
            if (newID == Guid.Empty)
            {
                RhinoApp.WriteLine(Localize.CannotCreateBlockFromGroup + name);
                return;
            }

            foreach (Guid id in savedIds) doc.Objects.Delete(new ObjRef(id), true, true);
            blockID = newID;
        }
    }
}
