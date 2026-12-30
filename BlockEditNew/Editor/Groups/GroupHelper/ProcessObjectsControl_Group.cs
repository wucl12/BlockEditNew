/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/ProcessObjectsControl_Group.cs
 * 职责：组编辑的物体集合管理器，在基类记账之外补上「嵌套组编辑时新增物体要穿透登记到父层」的规则。
 * 全局位置：GroupProcess 构造函数创建并挂到 Process_Base.ProcessObjects；被 UngroupHelper、AddHelper_Group、RemoveHelper_Group、KeepGroupInUndoHelper 以及保存流程读写。
 * 关键概念：InEditObjects / KeepHiddenObjects / KeepLockedObjects / OutsideObjects 等集合由基类维护；本类只在 AppendInEditObjects 这一个入口追加穿透行为。
 * 注意事项：只有当父进程也是 GroupProcess（IsSameNestedEdit）时才向上穿透；Block 与 Group 混嵌时不穿透，否则会污染父层的记账。
 */
using System;
using BlockEditNew.Editor.EditorHelper;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 组编辑专用的记账集合管理器：继承基类的全部集合语义，只改写「把物体加入 InEditObjects」时的层级传播。
    /// </summary>
    /// <remarks>生命周期与 GroupProcess 相同。</remarks>
    class ProcessObjectsControl_Group : ProcessObjectsControl
    {
        /// <summary>所属的组编辑事务，用于判定是否处于嵌套组编辑以及访问父进程。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用。</summary>
        public ProcessObjectsControl_Group(GroupProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 当向Group中添加物体时，如果是嵌套编辑，则也要添加到父级的编辑对象中
        /// </summary>
        public override void AppendInEditObjects(Guid id)
        {
            base.AppendInEditObjects(id);
            if(m_Owner.IsSameNestedEdit)
            {
                m_Owner.ParentProcess.ProcessObjects.AppendInEditObjects(id);
            }
        }
    }
}
