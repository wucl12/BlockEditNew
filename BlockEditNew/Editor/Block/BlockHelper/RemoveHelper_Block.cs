/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/RemoveHelper_Block.cs
 * 职责：实现 Block 编辑中“从块内移除物体到父级”的行为与配套 Undo：移除时隐藏并打 IsRemovedInEdit，保存时把物体交还给父级或文档。
 * 全局位置：BlockProcess 构造时创建并作为 RemoveHelper 返回；RemoveHelper_Base.PerformRemove 选完物体后回调 RemoveObjectsToOutside；PerformSave 依次调用 SaveBeforeUndo_DeleteRemoved 与 SaveInUndo_UndeleteRemoved。
 * 关键概念：RemovedObjects 保存被移除物体的 id；KeepHidden 与 IsRemovedInEdit 是它们在本层的标志；“放到父级”对顶层块而言就是放回文档。
 * 注意事项：保存与撤销两条路径都依赖 UndoHelper 的记录顺序，改动时务必回归 Undo/Redo；SaveBeforeUndo_DeleteRemoved 把物体从 InEditObjects 移除后只在父级记 NewAdded，父级为空则该物体仅留在文档。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// Block 编辑的移除策略：把选中的块内物体标记为“本层移除、保存时交还父级”，
    /// 并实现“先恢复为正常再交还”与“撤销时 UnDelete”这一对配套逻辑。
    /// </summary>
    /// <remarks>
    /// 继承 RemoveHelper_Base，只负责选定之后的事务；顶层块没有 ParentProcess，物体直接回到文档。
    /// </remarks>
    class RemoveHelper_Block: RemoveHelper_Base
    {
        readonly BlockProcess m_Owner;
        /// <summary>
        /// 绑定 BlockProcess，后续记账与文档操作都通过它完成。
        /// </summary>
        public RemoveHelper_Block(BlockProcess owner) : base(owner)
        {
            m_Owner = owner;
        }

        /// <summary>
        /// 把选中物体标记为移除：记入 KeepHidden 与 IsRemovedInEdit（立即隐藏），并注册自定义 Undo 以便撤销该标记。
        /// </summary>
        /// <param name="toRemoveObjs">用户选中、要从当前层移除的物体。</param>
        /// <remarks>
        /// 储存时放到父级中；真正的归属变更发生在 PerformSave 的 SaveBeforeUndo_DeleteRemoved 中。
        /// </remarks>
        protected override void RemoveObjectsToOutside(RhinoObject[] toRemoveObjs)
        {
            if (toRemoveObjs.Length == 0) return;

            foreach (var obj in toRemoveObjs)
            {
                // 把该物体添加到隐藏，同时记录 IsRemovedInEdit
                m_Owner.ProcessObjects.RecObject(obj, InEditInfo.KeepHidden | InEditInfo.IsRemovedInEdit);
            }
            using (new UndoHelper.RecordUndoGeneral($"RemoveObjects '{m_Owner.DebugName}'", m_Owner.Doc))
            {
                m_Owner.Doc.AddCustomUndoEvent($"RemoveObjects '{m_Owner.DebugName}'", UndoNextState, toRemoveObjs.Select(x => x.Id).ToArray());
            }
        }
        /// <summary>
        /// 自定义 Undo 回调：撤销“移除”操作，去掉物体的 KeepHidden 与 IsRemovedInEdit 标记并恢复显示。
        /// </summary>
        /// <remarks>
        /// 副作用：修改 EditInfo、恢复物体显隐、清空 Redo 记录。
        /// </remarks>
        void UndoNextState(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is Guid[] idsOfRemoved && m_Owner.Utils.FindId(idsOfRemoved, out RhinoObject[] removedObjs))
            {
                // UnRecObject 会写回 EditInfo 并恢复显隐，属于文档修改；
                // 在 Undo 回调里保持录制会让这次恢复又被记一条 Undo，
                // 用户第二次按 Undo 时物体就会再次被隐藏（实测复现），因此临时关闭录制。
                UndoHelper.WithoutUndoRecording(args.Document, () =>
                {
                    foreach (var obj in removedObjs)
                    {
                        m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.KeepHidden | InEditInfo.IsRemovedInEdit, true, false);
                    }
                    m_Owner.Doc.ClearRedoRecords();
                });
            }
        }
        /// <summary>本层是否真的移除过物体；决定保存时是否需要登记自定义 Undo 事件。</summary>
        bool hasRemovedObject = false;
        /// <summary>
        /// 保存前处理被移除的物体：把它们恢复为正常状态、从本层 InEditObjects 中剔除，并改用 NewAdded 记录到父级（顶层则留在文档）。
        /// </summary>
        /// <remarks>
        /// 必须在 UndoHelper.RecordUndoAtSaving 之前调用。物体自身的 BlockEditUserData 会在流程结束时由 CleanAtLastOrFail 统一清理，所以这里不清理。
        /// </remarks>
        public void SaveBeforeUndo_DeleteRemoved()
        {
            // 储存时，放到父级中。
            if (m_Owner.Utils.FindId(m_Owner.ProcessObjects.RemovedObjects, out RhinoObject[] toRemoveObjs))
            {
                toRemoveObjs.Apply(obj =>
                {
                    m_Owner.Utils.Normal(obj);
                    m_Owner.ProcessObjects.InEditObjects.Remove(obj.Id);
                    m_Owner.ParentProcess?.ProcessObjects.RecObject(obj, InEditInfo.NewAdded);
                    //obj.ClearUserData(m_Owner); 这行会在结束后由 CleanAtLastOrFail() => ProcessObjects.ClearUserData(); 完成
                });
                hasRemovedObject = true;
            }
        }
        /// <summary>
        /// 在 Save Undo 记录期间登记自定义事件，使撤销保存时重新删除这些被交还给父级的物体。
        /// </summary>
        /// <remarks>
        /// 只有 hasRemovedObject 为 true 时才登记；此时物体的本层 EditInfo 已被移除，归属嵌套编辑中的父层。
        /// </remarks>
        public void SaveInUndo_UndeleteRemoved()
        {
            // 储存时，放到父级中。
            // 在 Undo 之前，已经从当前储存的 InEdit 中去除，并且删除了 Removed 的物体的本 Process 的 EditInfo。这样这个物体就属于Nested Edit中 Created 的物体
            // deletedObjsRuntimeSerialNumber.Apply(number => m_Owner.Doc.Objects.Undelete(number));
            if (hasRemovedObject)
            {
                m_Owner.Doc.AddCustomUndoEvent($"Removed Object {m_Owner.DebugName}", RemoveObjectsAtSaving_UndoTag.Event, new RemoveObjectsAtSaving_UndoTag(m_Owner.Doc, m_Owner.ProcessObjects.RemovedObjects));
            }
        }
        /// <summary>
        /// 保存时“移除物体”的 Undo 载荷：记录文档与被交还物体的 id，撤销时按 id 重新删除它们。
        /// </summary>
        readonly struct RemoveObjectsAtSaving_UndoTag
        {
            RhinoDoc Document { get; }
            Guid[] ObjectIds { get; }
            /// <summary>
            /// 快照物体 id 与文档引用，避免撤销发生时源集合已变化。
            /// </summary>
            public RemoveObjectsAtSaving_UndoTag(RhinoDoc doc, IEnumerable<Guid> ids)
            {
                ObjectIds = ids.ToArray();
                Document = doc;
            }
            /// <summary>
            /// 撤销主体：先清空 Redo 记录，再逐个删除这些物体，使编辑撤销后它们不会残留在父级或文档中。
            /// </summary>
            void PerformUndo()
            {
                Document.ClearRedoRecords();
                foreach (Guid id in ObjectIds)
                {
                    ObjRef oRef = new ObjRef(id);
                    Document.Objects.Delete(oRef, true, true);
                    oRef.Dispose();
                }
            }
            /// <summary>
            /// 自定义 Undo 事件的静态入口：从 args.Tag 取出载荷并执行 PerformUndo。
            /// </summary>
            public static void Event(object sender, CustomUndoEventArgs args)
            {
                if (args.Tag is RemoveObjectsAtSaving_UndoTag tag)
                {
                    tag.PerformUndo();
                }
            }
        }
    }
}
