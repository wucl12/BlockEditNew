/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/GroupInfoHelper.cs
 * 职责：固化一次组编辑所针对的组身份——组索引、显示名与初始成员 ID 列表。
 * 全局位置：由 GroupProcess 构造函数创建并作为 GroupProcess.GroupInfo 暴露；上游是 Starter_Group/打开组命令，下游被 UngroupHelper、NameChanger、RemoveHelper、KeepGroupInUndoHelper 与预览绘制读取。
 * 关键概念：GroupIndex 是 Rhino 文档内的组编号（可能随 Undo/Redo 或文档变化而失效）；InitialIds 是进入编辑瞬间的组成员快照。
 * 注意事项：GroupIndex 在崩溃恢复路径下指向的是新建的空组，而非原组；组名缺失时用 Localize.GroupFormat 生成占位名，不要在别处再拼一遍。
 */
using System;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 组编辑的「身份快照」：记录要编辑哪个组、叫什么名字、进来时包含哪些物体，供整条编辑流程反复查询。
    /// </summary>
    /// <remarks>构造后所有字段只读；组名与成员的变化由 GroupProcess 在保存时统一处理，本类不主动改文档。</remarks>
    class GroupInfoHelper
    {
        /// <summary>
        /// 如果是正常记录，GroupIndex 为init时的组编号。
        /// 如果是InitFromCrash，则 GroupIndex 为 一个新的空组编号。
        /// </summary>
        public int GroupIndex { get; }
        /// <summary>组的显示名；Rhino 中未命名的组用 Localize.GroupFormat 按索引生成占位名，供按钮与预览显示。</summary>
        public string GroupName { get; }
        /// <summary>进入编辑那一刻的组成员 ID 快照，UngroupHelper 用它定位需要临时退组的物体。</summary>
        public Guid[] InitialIds { get; }
        /// <summary>从文档中读取指定组的信息，并保存初始成员快照；此时不修改任何文档状态。</summary>
        public GroupInfoHelper(RhinoDoc doc, int groupIndex, RhinoObject[] groupObjects)
        {
            GroupIndex = groupIndex;
            Group group = doc.Groups.FindIndex(groupIndex);
            GroupName = string.IsNullOrEmpty(group.Name) ? string.Format(Localize.GroupFormat, groupIndex) : group.Name;
            InitialIds = groupObjects.Select(x => x.Id).ToArray();
        }
    }
}
