/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/RemoveHelper_Group.cs
 * 职责：实现「把物体移出当前编辑的组」——不删除物体，只摘掉组关系并把它重新归类为 Group 的外部物体。
 * 全局位置：GroupProcess 构造时挂在 Process_Base.RemoveHelper 上；BlockRemoveCommand -> RemoveHelper_Base.PerformRemove 完成交互后回调本文件的 RemoveObjectsToOutside；与 AddHelper_Group 互为逆操作，保存时由 UngroupHelper.RecoverGroup 决定最终成组成员。
 * 关键概念：移除 = 去掉 InEditInfo.IsGroupSourceObj、改写为 InEditInfo.Outside | InEditInfo.IsOutside_Normal，并驱动 OutsideControl.ApplyOutsideObjectState 刷新显隐；CustomUndoEvent 负责把物体放回组。
 * 注意事项：Undo 在当前层与父层的恢复方式不同（当前层回写 EditInfo，父层直接 AddToGroup 并 TrimNestedEditInfo）；此文件不处理 Block 的 IsInstanceDefinitionGeometry 物体。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 组编辑的「移除」策略：与图块不同，组内物体被移除后仍留在文档中，只是重新变回外部物体。
    /// </summary>
    /// <remarks>由 GroupProcess 构造并长期持有，只在执行 BlockRemoveCommand 期间被调用。</remarks>
    class RemoveHelper_Group : RemoveHelper_Base
    {
        /// <summary>所属的组编辑事务，用于访问 EditInfo、ProcessObjects、OutsideControl 与 GroupInfo。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用。</summary>
        public RemoveHelper_Group(GroupProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 把选中物体从当前组挪到组外：改写 InEditInfo（去掉 IsGroupSourceObj，标为 Outside | IsOutside_Normal），刷新外部物体显隐，并登记可回滚的自定义 Undo。
        /// </summary>
        /// <remarks>
        /// 副作用：修改文档物体的属性与 UserData、重新应用外部物体显示状态、向文档追加 CustomUndoEvent。
        /// 执行顺序刻意为「先改 InEditInfo 再记 Undo」——这样 KeepGroupInUndoHelper 的 Undo 事件被唤起时，InEditObjects 已不含这些物体。
        /// </remarks>
        protected override void RemoveObjectsToOutside(RhinoObject[] toRemoveObjs)
        {
            if (toRemoveObjs.Length == 0) return;
            //先移除所选物体到Group外
            //再记录Undo，同时会唤起 KeepGroupInUndoHelper.Command_UndoRedo，此时InEditObj应该不包含 toRemoveObjs
            List<UndoRemoveGroupTag> tags = new List<UndoRemoveGroupTag>();
            foreach (RhinoObject obj in toRemoveObjs)
            {
                m_Owner.EditInfo.CheckObjectEditInfo(obj, out InEditInfo currentProcessEditInfo, out _);
                if (currentProcessEditInfo != InEditInfo.None)
                {
                    tags.Add(new UndoRemoveGroupTag(obj.Id, currentProcessEditInfo, m_Owner));
                    m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.IsGroupSourceObj, false, true);
                    m_Owner.ProcessObjects.RecObject(obj, InEditInfo.Outside | InEditInfo.IsOutside_Normal, false, true);
                }
                // else 如果当前的 EditInfo 是 None,已经在 CanRemoveObjectsFilter 中过滤了
            }
            m_Owner.OutsideControl.ApplyOutsideObjectState();

            using (new UndoHelper.RecordUndoGeneral($"RemoveObjects '{m_Owner.DebugName}'", m_Owner.Doc))
            {
                m_Owner.Doc.AddCustomUndoEvent($"RemoveObjects '{m_Owner.DebugName}'", PerformUndo, tags.ToArray());
            }
        }

        /// <summary>把本类的位置过滤回调交给基类的 GetObject 使用。</summary>
        protected override GetObjectGeometryFilter GetCanRemoveObjectsFilter => CanRemoveObjectsFilter;

        /// <summary>选择过滤器：只有当前编辑层 EditInfo 不为 None 的物体才允许被移除（已在组外的物体不能再移除）。</summary>
        bool CanRemoveObjectsFilter(RhinoObject obj, GeometryBase geo, ComponentIndex componentIndex)
        {
            // 如果当前的 EditInfo 是 None，则不能被移除
            m_Owner.EditInfo.CheckObjectEditInfo(obj, out InEditInfo currentProcessEditInfo, out _);
            return currentProcessEditInfo != InEditInfo.None;
        }
        /// <summary>移除操作的自定义 Undo 回调：把 Tag 中的凭据逐条恢复，并按当前编辑层级决定是回写 EditInfo 还是恢复组关系。</summary>
        void PerformUndo(object obj, CustomUndoEventArgs args)
        {
            if (args.Tag is UndoRemoveGroupTag[] tags)
            {
                int currentStackIndex = ProcessStack.CurrentProcessIndex;
                // 恢复组关系发生在 Undo 回调里，关闭录制，避免它再生成一条 Undo 记录。
                UndoHelper.WithoutUndoRecording(args.Document, () => tags.Apply(tag => tag.PerformUndo(args.Document, currentStackIndex)));
            }
        }

        /// <summary>单个被移除物体的撤销凭据：记录物体 ID、移除前的 InEditInfo 与组索引，供 Undo 时精确回滚。</summary>
        readonly struct UndoRemoveGroupTag
        {
            readonly Guid m_Id;
            readonly InEditInfo m_ToRecoverInfo;
            readonly GroupProcess m_Owner;
            readonly int m_GroupIndex;
            /// <summary>在移除发生的瞬间捕获物体 ID、移除前的 EditInfo 与所在组索引（组索引取自 owner.GroupInfo）。</summary>
            public UndoRemoveGroupTag(Guid id, InEditInfo info, GroupProcess owner)
            {
                m_Id = id;
                m_ToRecoverInfo = info;
                m_Owner = owner;
                m_GroupIndex = owner.GroupInfo.GroupIndex;
            }

            /// <summary>
            /// 把物体恢复到移除之前：若 Undo 仍停留在原编辑层，则回写 InEditInfo；若已经退到父层，则直接把物体重新加入原组。
            /// </summary>
            /// <remarks>父层分支会跳过 InstanceDefinitionGeometry，避免把定义几何体错误地加进文档组。</remarks>
            public void PerformUndo(RhinoDoc doc, int currentStackIndex)
            {
                RhinoObject obj = doc.Objects.FindId(m_Id);
                if (obj is null || obj.IsDeleted) return;

                if (currentStackIndex == m_Owner.StackIndex)
                {
                    // 在当前Group编辑的Process中Undo
                    // 将 Group 外的物体，放回 Group
                    // 恢复 InEditInfo:
                    //  去掉 InEditInfo.Outside | InEditInfo.IsOutside_Normal 标记
                    //  添加 InEditInfo.IsGroupSourceObj 标记
                    // 
                    m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.Outside | InEditInfo.IsOutside_Normal | InEditInfo.KeepHidden | InEditInfo.KeepLock, true, true);
                    m_Owner.ProcessObjects.RecObject(obj, m_ToRecoverInfo, true, true);
                    return;
                }
                // 在当前 Group 编辑的父级中Undo
                // 恢复 Group 关系
                if (!obj.IsInstanceDefinitionGeometry)
                {
                    obj.Attributes.AddToGroup(m_GroupIndex);
                    obj.TrimNestedEditInfo(currentStackIndex);
                    obj.CommitChanges();
                }

            }

        }

    }
}
