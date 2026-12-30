/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/AddHelper_Block.cs
 * 职责：实现 Block 编辑中“添加外部物体”的具体行为，含复制添加与 AddAsCut（剪切进块）两条路径，以及配套的自定义 Undo。
 * 全局位置：BlockProcess 构造时创建并作为 AddHelper 返回；AddHelper_Base.PerformAdd 负责选物体与临时显隐，本类在回调 AddToEditing 中落地；保存时 PerformSave 会调用 RecoverAddAsCutObjectsState 与 RecUndoEvent_AddAsCutOutside。
 * 关键概念：AddAsCut 的原外部物体带 IsOutsideAsCut 与 KeepHidden，不会被写回定义；“复制品”带 From_OutsideAdded 与 NewAdded，才真正进块；AddUndoTag 与 AddAsCutUndoSavingTag 承载自定义 Undo 数据。
 * 注意事项：原物体带 Group 时必须先 RemoveFromAllGroups 并提示用户，因为块内不能保留嵌套组；AddCustomUndoEvent 必须与 UndoHelper.RecordUndoGeneral 成对，否则 Undo 会错位；AddAsCutUndoSavingTag 构造函数把刚读到的 Info 立刻覆盖为 default，使 PerformUndo 永远直接返回。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// Block 编辑的添加策略：把外部物体以“复制”或“剪切（AddAsCut）”方式并入当前编辑层，
    /// 并注册自定义 Undo，使撤销时能删除复制品、恢复被剪切外部物体的显示状态。
    /// </summary>
    /// <remarks>
    /// 继承 AddHelper_Base：基类负责交互与外部物体的临时显隐，本类只处理选中之后的事务。
    /// </remarks>
    class AddHelper_Block : AddHelper_Base
    {
        readonly BlockProcess m_Owner;
        /// <summary>
        /// 绑定 BlockProcess，之后所有记账与文档操作都通过它完成。
        /// </summary>
        public AddHelper_Block(BlockProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 把用户选中的外部物体并入当前编辑层：为每个物体 Duplicate 出复制品并登记 From_OutsideAdded 与 NewAdded；
        /// 当 addAsCut 为 true 时，还把原物体登记为 IsOutsideAsCut 与 KeepHidden，等待保存时删除或撤销时还原。
        /// </summary>
        /// <param name="addAsCut">true 表示剪切添加，原外部物体随后会被删除。</param>
        /// <param name="addedObjs">用户选中的外部物体。</param>
        /// <param name="doNotRecoverOutsideAddObjectState">输出：是否跳过基类对添加物体的显隐回滚；本实现始终置 false。</param>
        /// <remarks>
        /// 副作用：新增文档物体、修改原物体属性与显隐状态、写入 EditInfo、注册自定义 Undo；原物体带组时弹出提示。
        /// </remarks>
        protected override void AddToEditing(bool addAsCut, RhinoObject[] addedObjs, out bool doNotRecoverOutsideAddObjectState)
        {
            doNotRecoverOutsideAddObjectState = false;
            if (addedObjs.Length == 0) return;

            List<Guid> duplicated = new List<Guid>();
            List<Guid> asCuts = new List<Guid>();

            if (addedObjs.Any(x => x.Attributes.GroupCount > 0))
            {
                Rhino.UI.Dialogs.ShowMessage(Localize.CannotKeepNestedGroupInBlock, Localize.Warning);
            }

            foreach (RhinoObject obj in addedObjs)
            {
                // 需要处理 Add 带 Group 的问题。
                // 复制之后，要变成新的 Group

                Guid newDupObjID = m_Owner.Doc.Objects.Duplicate(obj);
                duplicated.Add(newDupObjID);
                if (m_Owner.Utils.FindId(newDupObjID, out RhinoObject newObj))
                {

                    newObj.Attributes.RemoveFromAllGroups();
                    newObj.CommitChanges();

                    m_Owner.ProcessObjects.RecObject(newObj, InEditInfo.From_OutsideAdded | InEditInfo.NewAdded, applyHideLockState: false, appendEditInfoToObj: true);
                    if (addAsCut)
                    {
                        asCuts.Add(obj.Id);
                        m_Owner.ProcessObjects.RecObject(obj, InEditInfo.IsOutsideAsCut | InEditInfo.KeepHidden, applyHideLockState: true, appendEditInfoToObj: true);
                        // 当 process 结束时 Add 的原物体，会被 CleanAtLastOrFail 恢复原样：
                        // 当取消时，还是属于 Outside，就会被 Recover
                        // 当保存时，就会被删除
                    }
                }
            }
            AddUndoTag undoTag = new AddUndoTag(duplicated, asCuts);
            using (new UndoHelper.RecordUndoGeneral($"Add '{m_Owner.DebugName}'", m_Owner.Doc))
            {
                m_Owner.Doc.AddCustomUndoEvent($"Add '{m_Owner.DebugName}'", UndoAdd, undoTag);
            }
        }
        /// <summary>
        /// 一次“添加”在自定义 Undo 中需要的数据：复制品 id（撤销时删除）与被剪切外部物体 id（撤销时恢复状态）。
        /// </summary>
        readonly struct AddUndoTag
        {
            public Guid[] CutDuplicated { get; }
            public Guid[] OutsideAsCut { get; }
            /// <summary>
            /// 把待删除的复制品与待还原的外部物体冻结为数组快照，避免撤销时源集合已变化。
            /// </summary>
            public AddUndoTag(IEnumerable<Guid> newObjs, IEnumerable<Guid> asCut)
            {
                CutDuplicated = newObjs.ToArray();
                OutsideAsCut = asCut.ToArray();
            }
        }
        /// <summary>
        /// 自定义 Undo 回调：删除本次添加产生的复制品并清掉它们的 EditInfo，同时把被剪切的外部物体按当前 ShowHideMode 还原为 Hidden 或 Locked。
        /// </summary>
        /// <remarks>
        /// 关于 Add Undo 在 Nested 多层时是否恢复 State：由于 Block 结束后会清除所有 InEditUndo，所以不需要考虑超过当前层的恢复问题。
        /// 副作用：删除文档物体、修改 EditInfo、清空 Redo 记录。
        /// </remarks>
        void UndoAdd(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is AddUndoTag tag)
            {
                // 这里删除复制品、恢复外部物体的显隐与 EditInfo，都会修改文档；
                // 若在 Undo 回调里直接改，Rhino 会把这次修改又录成一条 Undo，
                // 导致用户第二次按 Undo 时把刚删掉的复制品“撤销回来”（实测重复出现）。
                // 因此临时关闭录制，让本次恢复不进入撤销历史。
                UndoHelper.WithoutUndoRecording(args.Document, () =>
                {
                    //  对于添加的Cut的复制品，进行删除。并从ProcessObjects中移除
                    if (m_Owner.Utils.FindId(tag.CutDuplicated, out RhinoObject[] cutDuplicatedObjs))
                    {
                        m_Owner.Utils.DeleteRhinoObjects(cutDuplicatedObjs);
                        foreach (RhinoObject obj in cutDuplicatedObjs)
                        {
                            m_Owner.ProcessObjects.ClearRec(obj);
                        }
                    }
                    // 对于添加Cut的外部物体
                    if (m_Owner.Utils.FindId(tag.OutsideAsCut, out RhinoObject[] outsideAsCut))
                    {
                        ObjectState state = m_Owner.ShowHideMode.CurrentMode == ShowHideMode.LockOutSide ? ObjectState.Locked : ObjectState.Hidden;

                        foreach (RhinoObject obj in outsideAsCut)
                        {
                            m_Owner.ProcessObjects.UnRecObject(obj, InEditInfo.IsOutsideAsCut | InEditInfo.KeepHidden, false, false);
                            m_Owner.Utils.SetObjectState(state, obj.Id);
                        }
                    }
                    m_Owner.Doc.ClearRedoRecords();
                });
            }
        }
        /// <summary>
        /// 从当前 Process 记录的外部物体中筛出可添加者；引用父级定义的实例与 Light 不可添加，改为放进 outsideButCannotAdding。
        /// </summary>
        /// <param name="outsideButCannotAdding">输出：添加过程中必须保持隐藏或锁定的外部物体。</param>
        /// <returns>可被添加的外部物体集合。</returns>
        protected override HashSet<RhinoObject> GetCanAddedObjectsFromOutside(out HashSet<RhinoObject> outsideButCannotAdding)
        {
            HashSet<RhinoObject> canAddedObjects = new HashSet<RhinoObject>();
            outsideButCannotAdding = new HashSet<RhinoObject>();
            foreach (Guid id in m_Owner.ProcessObjects.OutsideObjects.Keys)
            {
                if (m_Owner.Utils.FindId(id, out RhinoObject obj) && (!obj.IsDeleted))
                {
                    if (m_Owner.InstanceInfo.IsParentBlock(obj) || obj.ObjectType == ObjectType.Light) outsideButCannotAdding.Add(obj);
                    else canAddedObjects.Add(obj);
                }
            }
            return canAddedObjects;
        }
        /// <summary>
        /// 交给选择器的几何过滤器：把命中范围限制在外部物体且排除父级块实例。
        /// </summary>
        protected override GetObjectGeometryFilter GetCanAddObjectsFilter => CanAddObjectsFilter;

        /// <summary>
        /// 过滤实现：物体既不能是父级块实例，又必须出现在 ProcessObjects.OutsideObjects 中。
        /// </summary>
        bool CanAddObjectsFilter(RhinoObject obj, GeometryBase geo, ComponentIndex componentIndex)
        {
            return (!m_Owner.InstanceInfo.IsParentBlock(obj)) && m_Owner.ProcessObjects.OutsideObjects.ContainsKey(obj.Id);
        }
        /// <summary>
        /// 保存 Block 时为每个被剪切进来的外部物体准备的数据：物体、文档与它当前层的 ObjInfo，
        /// 供撤销时把物体 UnDelete 并把 EditInfo 裁回当前层。
        /// </summary>
        /// <remarks>
        /// 历史：构造函数末尾曾无条件执行 m_ObjInfo = default，覆盖刚读到的 Info，使 PerformUndo 永远直接返回。
        /// 2026-12-06 复核：
        /// 1) ObjectTable.Delete(ObjRef, quiet, ignoreModes) 的删除本身是可撤销的（ignoreModes 只决定是否删除锁定/隐藏物体），
        ///    撤销保存记录时 Rhino 会自行 UnDelete 被剪切的外部物体，本类型对“把物体恢复回来”并非必需；
        /// 2) 实测：启用与否，Undo/Redo/再次进块/取消的表现一致；
        ///    启用只会额外清掉物体上残留的 BlockEditUserData（撤销后带着旧 ProcessHash 的脏数据）；
        /// 3) 该清理在 Undo 回调里修改 Attributes，风险高于收益，因此继续保持禁用。
        /// 若要启用，需回归：AddAsCut + 保存 + Undo + Redo + 再次进块 + 再次 AsCut 全链路。
        /// </remarks>
        readonly struct AddAsCutUndoSavingTag
        {
            // 当恢复时，添加到当前层的InEdit中去，如果有
            readonly RhinoDoc m_Doc;
            readonly RhinoObject m_Obj;
            readonly ObjInfo m_ObjInfo;
            /// <summary>
            /// 读取物体当前的 EditInfo，连同文档引用一起保存；物体为空或没有 Info 时保持 default。
            /// </summary>
            public AddAsCutUndoSavingTag(RhinoObject obj)
            {
                m_Doc = obj.Document;
                m_Obj = obj;
                if (obj.GetAllEditInfo( out ObjInfo info) && info.ObjId == obj.Id)
                {
                    m_ObjInfo = info;
                }
                m_ObjInfo = default; // 有意禁用：删除可撤销，Rhino 会恢复物体；见类型 remarks 的复核结论
            }
            /// <summary>
            /// Undo 主体：先 Undelete 物体，把它的 EditInfo 裁到当前编辑层，再按该层记录恢复隐藏、锁定或普通状态。
            /// </summary>
            /// <remarks>
            /// 有意先删除物体、再登记 UndoSaveAddAsCut，这样 Undelete 会由本回调接管而不是交给 Rhino，可避免 ObjectWatcher 误报外部物体被修改。
            /// </remarks>
            public void PerformUndo()
            {
                int nestedIndex = ProcessStack.CurrentProcessIndex + 1;
                if (m_ObjInfo.IsValid && nestedIndex < m_ObjInfo.InfoStack.Length)
                {
                    // 应该所有情况，都是 nestedIndex < m_ObjInfo.InfoStack.Length，
                    // 这意味着 AddAsCut 物体的 Info 和 Process 是对应的。

                    // 关于Undelete，有一个很有意思的事。在RecordUndo中，如果先记录了 UndoSaveAddAsCut，
                    // 再删除物体，那么在Undo时，Undelete会先触发，然后才是 UndoSaveAddAsCut。
                    // 所以先删除物体，再记录 UndoSaveAddAsCut，会使得 接下来的 Undelete 由该
                    // 函数处理，而不是由 Rhino 处理。这样可以确保 ObjectWatcher 不会误报外部物体被修改。

                    m_Doc.Objects.Undelete(m_Obj.RuntimeSerialNumber);
                    RhinoObject obj = m_Doc.Objects.FindId(m_Obj.Id);
                    if (obj != null)
                    {
                        // 正在恢复 AddAsCut 的外部物体。
                        // 需要恢复 EditInfo 为当前 Process 的 Info
                        Process_Base currentProcess = ProcessStack.CurrentProcess;
                        if(currentProcess is null)
                        {
                            // 目前没有 Process，可以删除所有的 EditInfo
                            obj.CleanAllEditInfo();
                        }
                        else
                        {
                            currentProcess.EditInfo.TrimNestedEditInfo(obj);
                        }

                        InEditInfo info = m_ObjInfo.InfoStack[nestedIndex].EditInfo;
                        if (info.HasFlag(InEditInfo.IsOutside_Hidden) && (!obj.IsHidden))
                        {
                            ObjRef oRef = new ObjRef(obj);
                            m_Doc.Objects.Unlock(oRef, true);
                            m_Doc.Objects.Hide(oRef, true);
                            oRef.Dispose();
                            return;
                        }
                        if (info.HasFlag(InEditInfo.IsOutside_Locked) && (!obj.IsLocked))
                        {
                            ObjRef oRef = new ObjRef(obj);
                            m_Doc.Objects.Show(oRef, true);
                            m_Doc.Objects.Lock(oRef, true);
                            oRef.Dispose();
                            return;
                        }
                        if (info.HasFlag(InEditInfo.IsOutside_Normal) && !obj.IsNormal)
                        {
                            ObjRef oRef = new ObjRef(obj);
                            m_Doc.Objects.Unlock(oRef, true);
                            m_Doc.Objects.Show(oRef, true);
                            oRef.Dispose();
                            return;
                        }
                    }

                }
            }
        }
        /// <summary>
        /// 自定义 Undo 入口：暂停 ObjectWatcher 后依次执行每个 AddAsCutUndoSavingTag 的恢复逻辑。
        /// </summary>
        void UndoSaveAddAsCut(object obj, CustomUndoEventArgs args)
        {
            if (args.Tag is AddAsCutUndoSavingTag[] tags && tags.Length > 0)
            {
                using (ObjectWatcher.PauseHelper pause = new ObjectWatcher.PauseHelper())
                {
                    tags.Apply(x => x.PerformUndo());
                }
            }
        }
        /// <summary>
        /// 保存或取消前，把所有 AddAsCut 外部物体恢复到进入编辑时记录的状态（Recover addascut objects state for undo before undo record）。
        /// </summary>
        /// <remarks>
        /// 遍历 ProcessObjects.OutsideObjectsAddAsCut，按 OutsideObjects 中保存的 ObjectState 逐个还原；物体已不存在则跳过。
        /// </remarks>
        public void RecoverAddAsCutObjectsState()
        {
            // Save Cancel 前，将所有的 add as cut 状态恢复
            foreach (Guid id in m_Owner.ProcessObjects.OutsideObjectsAddAsCut)
            {
                if (m_Owner.Utils.FindId(id, out _))
                {
                    if (m_Owner.ProcessObjects.OutsideObjects.TryGetValue(id, out ObjectState state))
                    {
                        m_Owner.Utils.SetObjectState(state, id);
                    }
                }
            }
        }
        /// <summary>
        /// 保存 Block 并记录 Save Undo 时调用：删除所有被剪切进来的外部物体，并登记自定义 Undo，让撤销时把它们 UnDelete 回来。
        /// </summary>
        /// <remarks>
        /// 必须在 UndoHelper.RecordUndoAtSaving 的作用域内调用，否则 UndoTag 与 Undo 记录对不上；没有 AddAsCut 物体时直接返回。
        /// </remarks>
        public void RecUndoEvent_AddAsCutOutside()
        {
            // 如果没有 AddAsCut 的外部物体，直接返回
            if (m_Owner.ProcessObjects.OutsideObjectsAddAsCut.Count == 0) return;
            List<AddAsCutUndoSavingTag> undoTags = new List<AddAsCutUndoSavingTag>();

            foreach (Guid id in m_Owner.ProcessObjects.OutsideObjectsAddAsCut)
            {
                if (m_Owner.Utils.FindId(id, out RhinoObject obj))
                {
                    // 对于所有 AddAsCut 的物体，删除它们，并记录 UndoTag
                    AddAsCutUndoSavingTag tag = new AddAsCutUndoSavingTag(obj);
                    undoTags.Add(tag);
                    m_Owner.Utils.DeleteRhinoObject(obj);
                }
            }
            if (undoTags.Count > 0)
            {
                m_Owner.Doc.AddCustomUndoEvent($"Save AddAsCut while editing '{m_Owner.DebugName}'", UndoSaveAddAsCut, undoTags.ToArray());
            }
        }
    }
}
