/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/UngroupHelper_Group.cs
 * 职责：组编辑的开合动作——进入时把成员从 Rhino Group 中临时摘出，保存时再按当前物体集合重新成组。
 * 全局位置：GroupProcess 构造时创建为 UngroupHelper；PerformInit 先调 Ungroup 再登记 Undo 事件，PerformSave 末尾调 RecoverGroup；崩溃恢复路径刻意跳过 Ungroup。
 * 关键概念：打开组 = RemoveFromGroup + 标 InEditInfo.IsGroupSourceObj；恢复组 = AddToGroup(GroupInfo.GroupIndex)，成员取自 ProcessObjects.AllCanSaveObjects()。
 * 注意事项：可保存物体少于 2 个时不重建组，避免留下单成员组；RecoverGroup 会把通过 Add 新进的物体也一并加入组，这是设计意图。
 */
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Helper;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 负责组的「解组 / 重组」这一对操作：编辑期间组关系被临时打断，退出编辑时再统一恢复。
    /// </summary>
    /// <remarks>两个方法都直接修改文档对象的 Attributes 并 CommitChanges，调用方需处于编辑事务中。</remarks>
    class UngroupHelper_Group
    {
        /// <summary>所属的组编辑事务，用于取初始成员、组索引与可保存物体集合。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用。</summary>
        public UngroupHelper_Group(GroupProcess process)
        {
            m_Owner = process;
        }

        /// <summary>
        /// 进入组编辑时把初始成员逐一移出 Rhino Group，并标记 InEditInfo.IsGroupSourceObj，使后续增删改都在「无组属性」的物体上进行。
        /// </summary>
        /// <remarks>副作用：修改并提交每个成员的 Attributes（组关系）；影响 Undo 记录，故必须在编辑事务内调用。</remarks>
        public void Ungroup()
        {
            if(m_Owner.Utils.FindId(m_Owner.GroupInfo.InitialIds, out RhinoObject[] objs))
            {
                objs.Apply(obj =>
                {
                    obj.Attributes.RemoveFromGroup(m_Owner.GroupInfo.GroupIndex);
                    obj.CommitChanges();
                    // 移除组内物体从该组中移除
                    m_Owner.ProcessObjects.RecObject(obj, InEditInfo.IsGroupSourceObj);
                });
            }
        }

        /// <summary>
        /// 保存时把当前所有「可保存物体」重新加入原组，使组反映编辑结果。
        /// </summary>
        /// <remarks>
        /// 只要存在至少 2 个可保存物体就会重建组；GroupIndex 若在编辑期间失效则无法生效。
        /// 这是保存路径的最后一步，调用后组关系即被持久化。
        /// </remarks>
        public void RecoverGroup()
        {
            RhinoObject[] robjs = m_Owner.ProcessObjects.AllCanSaveObjects();
            if(robjs.Length < 2)
            {
                // 当 Group 只有一个物体时，不恢复组
                return;
            }
            robjs.Apply(obj =>
            {
                obj.Attributes.AddToGroup(m_Owner.GroupInfo.GroupIndex);
                obj.CommitChanges();
            });
        }
    }
}
