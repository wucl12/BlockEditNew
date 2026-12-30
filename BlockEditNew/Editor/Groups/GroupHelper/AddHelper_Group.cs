/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/AddHelper_Group.cs
 * 职责：实现「把外部物体加入当前编辑的组」这一步在 Group 编辑下的落地语义（复制加入 / 剪切加入）。
 * 全局位置：GroupProcess 构造时挂在 Process_Base.AddHelper 上；BlockAddCommand -> AddHelper_Base.PerformAdd 负责交互与显隐，选中结果回调到本文件的 AddToEditing；本文件再驱动 ProcessObjectsControl 的 Rec/UnRecObject 并登记自定义 Undo。
 * 关键概念：addAsCut=true：直接把 Outside 物体改记为 From_OutsideAdded，物体本身进入组；addAsCut=false：用 Doc.Objects.Duplicate 复制一份进组，原物体留在外部。两种路径都通过 Doc.AddCustomUndoEvent 记录撤销。
 * 注意事项：复制路径依赖 ObjectWatcher 捕获 Add 事件来补记 NewAdded（源码中该段调用被注释掉）；剪切路径的撤销会 TrimNestedEditInfo，多层嵌套组的 GroupIndex 处理仍有 #warning WIP 标记，属于已知未完成项。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// Group 编辑的「添加物体」策略：与 AddHelper_Block 不同，这里的 AsCut 不经过复制，而是把外部物体原地改成组内物体。
    /// </summary>
    /// <remarks>
    /// 由 GroupProcess 构造并长期持有，只在执行 BlockAddCommand 期间被 AddHelper_Base.PerformAdd 调用一次。
    /// </remarks>
    class AddHelper_Group : AddHelper_Base
    {
        /// <summary>所属的组编辑事务，用于访问 Doc、ProcessObjects、Utils、ShowHideMode 与 GroupInfo。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用，不做任何文档改动。</summary>
        public AddHelper_Group(GroupProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 把用户选中的外部物体真正并入当前组：按 addAsCut 分两条分支，各自写入 EditInfo 并登记能反向恢复的自定义 Undo。
        /// </summary>
        /// <remarks>
        /// 副作用：修改文档对象（复制或改记 EditInfo）、修改组内物体集合、向文档追加 CustomUndoEvent。
        /// 剪切分支把 doNotRecoverOutsideAddObjectState 置为 true，通知 AddHelper_Base 不要把这些物体恢复成 Outside 的隐藏/锁定状态。
        /// </remarks>
        protected override void AddToEditing(bool addAsCut, RhinoObject[] addedObjs, out bool doNotRecoverOutsideAddObjectState)
        {
            doNotRecoverOutsideAddObjectState = false;
            if (addedObjs.Length == 0) return;

            if (addAsCut)
            {
                // Move outside objects to inside
                List<AddCutUndoTag> tags = new List<AddCutUndoTag>();

                foreach (RhinoObject obj in addedObjs)
                {
                    if (obj.GetAllEditInfo(out ObjInfo info) && info.ObjId == obj.Id)
                    {
                        tags.Add(new AddCutUndoTag(obj.Id, info, m_Owner));
                        m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.Outside | InEditInfo.KeepHidden | InEditInfo.KeepLock, true, false);
                        m_Owner.ProcessObjects.RecObject(obj, InEditInfo.From_OutsideAdded, true, true);
                    }
                }
                using (new UndoHelper.RecordUndoGeneral($"AddObjects '{m_Owner.DebugName}'", m_Owner.Doc))
                {
                    m_Owner.Doc.AddCustomUndoEvent($"AddObjects '{m_Owner.DebugName}'", UndoAddAsCut, tags.ToArray());
                }
                doNotRecoverOutsideAddObjectState = true;
            }
            else
            {
                List<Guid> duplicated = new List<Guid>();
                foreach (RhinoObject obj in addedObjs)
                {
                    Guid newDupObjID = m_Owner.Doc.Objects.Duplicate(obj);
                    duplicated.Add(newDupObjID);

                    // Object Watcher is On
                    // if (m_Owner.Utils.FindId(newDupObjID, out RhinoObject newObj))
                    //    m_Owner.ProcessObjects.RecObject(newObj, InEditInfo.NewAdded,
                    //    applyHideLockState: false, appendEditInfoToObj: true);

                }
                AddDuplicatedUndoTag tag = new AddDuplicatedUndoTag(duplicated.ToArray());
                using (new UndoHelper.RecordUndoGeneral($"AddObjects '{m_Owner.DebugName}'", m_Owner.Doc))
                {
                    m_Owner.Doc.AddCustomUndoEvent($"AddObjects '{m_Owner.DebugName}'", tag.Undo, tag);
                }
            }
        }

        /// <summary>剪切加入（AddAsCut）的自定义 Undo 回调：逐条把物体恢复成加入前的 EditInfo 与显隐状态，并清空 Redo。</summary>
        void UndoAddAsCut(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is AddCutUndoTag[] tags)
            {
                int currentProcessIndex = ProcessStack.CurrentProcessIndex;
                // Undo 回调里改文档会再生成一条 Undo 记录，下一次 Undo 会把刚做的移除又撤销回来；
                // 这里临时关闭录制，让本次恢复不进入撤销历史。
                UndoHelper.WithoutUndoRecording(args.Document, () =>
                {
                    foreach (AddCutUndoTag tag in tags)
                    {
                        tag.PerformUndo(args.Document, currentProcessIndex);
                    }
                    args.Document.ClearRedoRecords();
                });
            }
        }

        /// <summary>一次「剪切加入」中单个物体的撤销凭据：记录物体 ID、加入前的 ObjInfo 与所属 Process，并提供恢复逻辑。</summary>
        /// <remarks>结构不可变，可安全放进 CustomUndoEvent 的 Tag。</remarks>
        readonly struct AddCutUndoTag
        {
            readonly Guid m_Id;
            readonly ObjInfo m_ObjInfo;
            readonly GroupProcess m_Owner;

            /// <summary>
            /// Group Edit 在 AddAsCut 时，把 Outside 的物体 AddAsCut，记录 Undo
            /// </summary>
            public AddCutUndoTag(Guid id, ObjInfo info, GroupProcess owner)
            {
                m_Id = id;
                m_ObjInfo = info;
                m_Owner = owner;
            }
            /// <summary>
            /// 把物体恢复到「剪切进组之前」的状态；恢复动作取决于 Undo 发生在当前编辑层还是父层。
            /// </summary>
            /// <remarks>
            /// 当前层：撤回 From_OutsideAdded 标记，按 ShowHideMode 重新隐藏/锁定，并回写原来的 EditInfo。
            /// 父层：先 TrimNestedEditInfo 丢掉更深层的记录，再按父层记录的 IsOutside_Locked/IsOutside_Hidden 恢复显隐，最后把物体移出组。
            /// </remarks>
            public void PerformUndo(RhinoDoc doc, int currentProcessIndex)
            {
                // Group Edit 时，Undo Add As Cut 的 Outside 物体
                // 将物体 InEditInfo 的 Duplicated_OutsideAdded 状态中，恢复成 Outside
                RhinoObject obj = doc.Objects.FindId(m_Id);
                if (obj is null) return;
                if (m_Owner.StackIndex != currentProcessIndex)
                {
                    // Undo已经不发生在当前层级了

                    // 去除无关的 Info
                    obj.TrimNestedEditInfo(currentProcessIndex);

                    int parentStackIndex = currentProcessIndex + 1;
                    // 恢复LockHide模式
                    if (parentStackIndex < m_ObjInfo.InfoStack.Length)
                    {
                        // 由于做了不允许添加Lock/Hide的外部物体,所以只有父级的物体可以被添加到Group中去。
                        // 所以其实Lock和Hide是不会发生的。这里的逻辑有待进一步梳理。

                        // 当前层级的 Info：
                        InEditInfo processInfo = m_ObjInfo.InfoStack[parentStackIndex].EditInfo;
                        if (processInfo.HasFlag(InEditInfo.IsOutside_Locked))
                        {
                            m_Owner.Utils.Lock(m_Id);
                            return;
                        }
                        if (processInfo.HasFlag(InEditInfo.IsOutside_Hidden))
                        {
                            m_Owner.Utils.Hide(m_Id);
                            return;
                        }
                    }
#warning WIP 已知BUG，需要处理一下多层的Group的移除GroupIndex
                    obj.Attributes.RemoveFromGroup(m_Owner.GroupInfo.GroupIndex);
                    obj.CommitChanges();
                    m_Owner.Utils.Normal(m_Id);
                }
                else
                {
                    // Undo还发生在当前层级
                    // 从InEdit中去除
                    m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.From_OutsideAdded | InEditInfo.Modified, false, true);

                    InEditInfo processInfo = m_ObjInfo.InfoStack[currentProcessIndex].EditInfo;
                    // 重新记录EditInfo
                    m_Owner.ProcessObjects.RecObject(obj, processInfo, true, true);

                    if (m_Owner.ShowHideMode.CurrentMode == ShowHideMode.LockOutSide)
                    {
                        m_Owner.Utils.Lock(m_Id);
                    }
                    else
                    {
                        m_Owner.Utils.Hide(m_Id);
                    }
                }
            }
        }


        /// <summary>一次「复制加入」中新建副本的撤销凭据：只保存副本 ID 列表，Undo 时删除这些副本。</summary>
        readonly struct AddDuplicatedUndoTag
        {
            readonly Guid[] duplicatedIds;
            /// <summary>记录本次复制产生的新副本 ID，供撤销时逐个删除。</summary>
            public AddDuplicatedUndoTag(Guid[] ids)
            {
                duplicatedIds = ids;
            }
            /// <summary>CustomUndoEvent 回调入口，从 Tag 取出凭据并转交 PerformUndo。</summary>
            public void Undo(object sender, CustomUndoEventArgs args)
            {
                if (args.Tag is AddDuplicatedUndoTag tag)
                {
                    // 删除副本同样发生在 Undo 回调里，关闭录制避免它变成新的一条 Undo。
                    UndoHelper.WithoutUndoRecording(args.Document, () => tag.PerformUndo(args.Document));
                }
            }
            /// <summary>删除所有本次复制出来的副本物体（连带其 UserData），完成复制加入的撤销。</summary>
            void PerformUndo(RhinoDoc doc)
            {
                foreach (Guid id in duplicatedIds)
                {
                    ObjRef objRef = new ObjRef(id);
                    doc.Objects.Delete(objRef, true, true);
                    objRef.Dispose();
                }
            }
        }
        /// <summary>
        /// 从当前层登记的外部物体中筛出可加入组的部分，并把不可加入的返回给基类用于保持锁定。
        /// </summary>
        /// <remarks>组编辑的规则比图块简单：外部物体中只有带 IsOutside_Locked 的会被排除，其余都可加入。</remarks>
        protected override HashSet<RhinoObject> GetCanAddedObjectsFromOutside(out HashSet<RhinoObject> outsideButCannotAdding)
        {
            HashSet<RhinoObject> canAddedObjects = new HashSet<RhinoObject>();
            outsideButCannotAdding = new HashSet<RhinoObject>();
            foreach (Guid id in m_Owner.ProcessObjects.OutsideObjects.Keys)
            {
                if (m_Owner.Utils.FindId(id, out RhinoObject obj) && (!obj.IsDeleted))
                {
                    if (obj.ContainsInfo(InEditInfo.IsOutside_Locked)) outsideButCannotAdding.Add(obj);
                    else canAddedObjects.Add(obj);
                }
            }
            return canAddedObjects;
        }
    }
}
