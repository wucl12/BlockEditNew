/*
 * 文件：BlockEditNew/Editor/EditorHelper/ProcessObjectsControl.cs
 * 职责：当前编辑层的物体名册——扫描文档把每个物体分类进 InEdit/KeepHidden/KeepLock/Outside/Removed 等集合，并提供维护集合与查询可保存物体的方法。
 * 全局位置：Process_Base.ProcessObjects 持有（BlockProcess/GroupProcess 各自派生）；Process_Base.Init/InitFromCrash 调用 ScanObjects 建立名册，ObjectWatcher 的事件与 Add/Remove/Focus/ShowHide 等 helper 在编辑过程中维护它，保存时以 AllCanSaveObjects() 决定写入定义的物体。
 * 关键概念：集合一律以 Guid 存储（避免崩溃恢复时 RhinoObject 失效）；OutsideObjects 额外记录进入编辑前的 ObjectState；InEditObjects 是本层可保存候选，AllCanSaveObjects 从中剔除 KeepHidden/KeepLock 与已删除或 InstanceDefinition 内部几何；CurrentEditSpace 决定只看布局空间还是模型空间。
 * 注意事项：集合的成员资格与物体的 InEditInfo 位标志必须同步（RecObject 两者一起改，UnRecObject/ClearRec 一起清）；ScanObjects 必须先把当前 Process 自身的物体（实例引用 / 组源物体）排除，否则图块本身会被当成外部物体。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino;
using Rhino.DocObjects;


namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 单层编辑的物体名册：把文档物体按角色分组，是「哪些物体属于本层、哪些是外部、保存时写哪些」的唯一事实来源。
    /// </summary>
    /// <remarks>每个 Process_Base 一个实例，随编辑事务创建销毁；所有集合以 Guid 为键以兼容文档崩溃恢复。</remarks>
    class ProcessObjectsControl
    {
        /// <summary>
        /// 外部的 AddAsCut 物体。
        /// 对Block：Added是复制品，但是这个物体需要被隐藏。所以同时也会出现在 KeepHiddenObjects 里，之后需要被删掉。
        /// </summary>
        public HashSet<Guid> OutsideObjectsAddAsCut { get; } = new HashSet<Guid>();
        /// <summary>
        /// 从OutsideAsCut添加而来，这是过程中复制的新物体 (Block)
        /// 从OutsideAsCut剪贴而来，直接修改列表（Group）
        /// </summary>
        public HashSet<Guid> Duplicated_OutsideAdded { get; } = new HashSet<Guid>();
        /// <summary>
        /// 在编辑中的物体，储存时，从这部分物体中选择被储存的物体。
        /// 这里的物体可能已经删除
        /// </summary>
        public HashSet<Guid> InEditObjects { get; } = new HashSet<Guid>();
        /// <summary>
        /// 隐藏的物体，包含 Origin Block Instance，
        /// Remove 的 InEditObjects,
        /// 父级的 Locked Point物体，在本级被Hidden
        /// 使用 ID 避免 Crash 时 Obj 的 ControlByDocument 就无法访问的错误
        /// </summary>
        public HashSet<Guid> KeepHiddenObjects { get; } = new HashSet<Guid>();
        /// <summary>
        /// 参考的锁定的物体，包含 Point Objects
        ///  使用 ID 避免 Crash 时 Obj 的 ControlByDocument 就无法访问的错误
        /// </summary>
        public HashSet<Guid> KeepLockedObjects { get; } = new HashSet<Guid>();
        /// <summary>
        /// 被标记为 InEdit_Removed 的物体，储存时，放到父级中。
        /// </summary>
        public HashSet<Guid> RemovedObjects { get; } = new HashSet<Guid>();
        /// <summary>
        /// 属于 Block / ParentBlock 的 Instance Reference
        /// </summary>
        public HashSet<Guid> BlockInstanceReferences { get; } = new HashSet<Guid>();
        /// <summary>
        /// 属于 Group 打开时的源物体
        /// </summary>
        public HashSet<Guid> GroupSourceObjects { get; } = new HashSet<Guid>();
        /// <summary>
        /// 属于 Block 的原点物体
        /// </summary>
        public HashSet<Guid> BlockOriginPoints { get; } = new HashSet<Guid>();
        /// <summary>外部物体 ID 到其进入编辑前 ObjectState 的映射，退出编辑时据此恢复显示状态。</summary>
        public Dictionary<Guid, ObjectState> OutsideObjects { get; } = new Dictionary<Guid, ObjectState>();

        /// <summary>所属编辑事务，提供 EditInfo、Utils、CurrentEditSpace 与文档。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public ProcessObjectsControl(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 在 Process Init 前扫描，导致Block本身被扫描进Outside里
        /// 在 Process Recover 前扫描。
        /// </summary>
        /// <remarks>
        /// 由 Process_Base.Init / InitFromCrash 调用；非 recover 模式会写物体 UserData，recover 模式只读重建、不改文档。
        /// stackIndex 用于日志与 EditInfo 的层定位，应与 m_Owner.StackIndex 一致。
        /// </remarks>
        public void ScanObjects(int stackIndex, IEnumerable<Guid> objsToBeEdit, bool inRecoverMode = false)
        {
            foreach (RhinoObject obj in AllObjects())
            {
                // 跳过处理属于当前Process的本身物体，包括Block本身，或者Group本身
                if (objsToBeEdit.Contains(obj.Id))
                {
                    InEditInfo sourceObjInfo = m_Owner.ProcessType == EditType.BlockEdit ?
                        InEditInfo.IsBlockInstanceReference :
                        InEditInfo.IsGroupSourceObj;
                    RecObject(obj, sourceObjInfo, applyHideLockState: false, appendEditInfoToObj: (!inRecoverMode));
                    continue;
                }
                GetEditInfoResult result = m_Owner.EditInfo.CheckObjectEditInfo(obj, out InEditInfo currentProcessEditInfo, out ObjInfo objInfo);
                switch (result)
                {
                    case GetEditInfoResult.Valid:
                        break;

                    case GetEditInfoResult.FromPreviousObject:

                        // 当从 Block 内复制，退出后粘贴（此时ID一致），并将粘贴的块再复制一次（复制的ID不一致）。
                        m_Owner.EditInfo.CleanProcessEditInfo(obj); // 先删除这个物体的原本的EditInfo
                        RecOutsideState(obj);// 再记录为外部物体
                        break;
                    case GetEditInfoResult.FromAnotherProcess://是当前的 Process Index
                        if (inRecoverMode)
                        {
                            // 当 Recover Mode时，所有的 物体都是来自之前的Process，ProcessHash是不同的
                            // 默认当成 Valid
                            break;
                        }
                        // 当 Paste 在外部，然后打开时。
                        // 所以记录为外部物体
                        m_Owner.EditInfo.CleanProcessEditInfo(obj); // 先删除这个物体的原本的EditInfo
                        RecOutsideState(obj);// 再记录为外部物体
                        continue;
                    case GetEditInfoResult.NoObjInfo:
                        RhinoApp.WriteLine($"BlockEdiNew Warning '{m_Owner.DebugName}': EditInfo is invalid when init objects, at stack '{stackIndex}' for object '{obj.Id}'.");
                        RecOutsideState(obj);
                        continue;
                    case GetEditInfoResult.NoUserData:
                        RecOutsideState(obj);
                        continue;
                    case GetEditInfoResult.ParentStackInfo:
                        //包括 Parent 的物体
                        RecOutsideState(obj);
                        if (objInfo.LastEditInfo.HasFlag(InEditInfo.IsBlockOriginPoint))
                        {
                            // 父级的 Locked 的物体（Origin Point）,需要在本级保持 Hidden.
                            // 不记录InEditInfo.IsBlockOriginPoint，因为Init会删除仅本级的OriginPoint。不包括父级
                            RecObject(obj, InEditInfo.KeepHidden, applyHideLockState: (!inRecoverMode), appendEditInfoToObj: (!inRecoverMode));
                        }
                        continue;
                    case GetEditInfoResult.InvalidStackIndex:
                    default:
                        RhinoApp.WriteLine($"Bug Error '{m_Owner.DebugName}': {EnumString.Get(result)} when init objects, at stack '{stackIndex}' for object '{obj.Id}'.");
                        continue;
                }
                if (currentProcessEditInfo == InEditInfo.None)
                {
                    if (objInfo.InfoStack.Length > m_Owner.StackIndex + 1)
                    {
                        // 这个物体是恢复过程中，处于嵌套编辑的物体，且是旧版本的物体，。并不在当前层中。
#if DEBUG
                        RhinoApp.WriteLine($"Debug Nested None Info '{m_Owner.DebugName}': at stack '{stackIndex}' for object '{obj.Id}'."); 
#endif
                        continue;
                    }

                    RhinoApp.WriteLine($"Bug Error '{m_Owner.DebugName}': EditInfo: '{currentProcessEditInfo}' is not valid, at stack '{stackIndex}' for object '{obj.Id}'.");
                    continue;
                }
                RecObject(obj, currentProcessEditInfo, applyHideLockState: false, appendEditInfoToObj: false);
            }
        }
        /// <summary>
        /// RecObject 的逆操作：按 info 把物体从对应集合移除，并可选地把它恢复为 Normal、从 InEditObjects 剔除。
        /// </summary>
        public void UnRecObject(RhinoObject obj, InEditInfo info, bool undoHideLockState, bool removeFromInEdit)
        {
            if (obj == null || obj.Attributes.Space != m_Owner.CurrentEditSpace) return;
            Guid id = obj.Id;
            m_Owner.EditInfo.RemoveEditInfo(obj, info);
            if (info.HasFlag(InEditInfo.KeepHidden))
            {
                KeepHiddenObjects.Remove(id);
                if (undoHideLockState) m_Owner.Utils.Normal(id);
            }
            if (info.HasFlag(InEditInfo.KeepLock))
            {
                KeepLockedObjects.Remove(id);
                if (undoHideLockState) m_Owner.Utils.Normal(id);
            }
            if (info.HasFlag(InEditInfo.IsBlockInstanceReference))
            {
                BlockInstanceReferences.Remove(id);
            }
            if (info.HasFlag(InEditInfo.IsGroupSourceObj))
            {
                GroupSourceObjects.Remove(id);
            }
            if (info.HasFlag(InEditInfo.IsBlockOriginPoint))
            {
                BlockOriginPoints.Remove(id);
            }
            if (info.HasFlag(InEditInfo.IsRemovedInEdit))
            {
                RemovedObjects.Remove(id);
            }
            if (info.HasFlag(InEditInfo.IsOutsideAsCut))
            {
                OutsideObjectsAddAsCut.Remove(id);
            }
            if (info.HasFlag(InEditInfo.From_OutsideAdded))
            {
                Duplicated_OutsideAdded.Remove(id);
            }
            if (info.HasFlag(InEditInfo.Outside))
            {
                OutsideObjects.Remove(id);
            }
            if (removeFromInEdit)
            {
                InEditObjects.Remove(id);
            }
        }
        /// <summary>把物体从本名册所有集合中清除，并擦掉本层的 UserData 记账（物体已删除或移出本层时使用）。</summary>
        public void ClearRec(RhinoObject obj)
        {
            if (obj == null || obj.Attributes.Space != m_Owner.CurrentEditSpace) return;
            Guid id = obj.Id;
            m_Owner.EditInfo.CleanProcessEditInfo(obj);
            BlockOriginPoints.Remove(id);
            BlockInstanceReferences.Remove(id);
            GroupSourceObjects.Remove(id);
            Duplicated_OutsideAdded.Remove(id);
            InEditObjects.Remove(id);
            KeepLockedObjects.Remove(id);
            KeepHiddenObjects.Remove(id);
            OutsideObjectsAddAsCut.Remove(id);
            RemovedObjects.Remove(id);
        }
        /// <summary>
        /// 将物体设置为和EditInfo相同的 Lock/Hide 状态。
        /// 并添加到对应的List中去。
        /// </summary>
        /// <remarks>
        /// 副作用：applyHideLockState 为 true 时直接 Hide/Lock 文档物体；appendEditInfoToObj 为 true 时写物体 UserData。
        /// KeepHidden/KeepLock/Origin/Outside 会使物体不算「本层可保存」，其余情况加入 InEditObjects。
        /// </remarks>
        public void RecObject(RhinoObject obj, InEditInfo info, bool applyHideLockState = true, bool appendEditInfoToObj = true)
        {
            if (obj == null || obj.Attributes.Space != m_Owner.CurrentEditSpace) return;
            Guid id = obj.Id;

            bool isInEdit = true;

            if (info.HasFlag(InEditInfo.IsBlockInstanceReference))
            {
                isInEdit = false;
                info |= InEditInfo.KeepHidden;
                BlockInstanceReferences.Add(id);
            }

            if (info.HasFlag(InEditInfo.KeepHidden))
            {
                isInEdit = false;
                KeepHiddenObjects.Add(id);
                if (applyHideLockState) m_Owner.Utils.Hide(id);
            }
            else if (info.HasFlag(InEditInfo.KeepLock))
            {
                isInEdit = false;
                KeepLockedObjects.Add(id);
                if (applyHideLockState) m_Owner.Utils.Lock(id);
            }

            if (info.HasFlag(InEditInfo.IsOutsideAsCut))
            {
                isInEdit = false;
                OutsideObjectsAddAsCut.Add(id);
            }
            if (info.HasFlag(InEditInfo.Outside))
            {
                isInEdit = false;
                SetOutside(obj, info);
            }
            if (info.HasFlag(InEditInfo.IsGroupSourceObj))
            {
                GroupSourceObjects.Add(id);
            }
            if (info.HasFlag(InEditInfo.IsBlockOriginPoint))
            {
                isInEdit = false;
                BlockOriginPoints.Add(id);
            }
            if (info.HasFlag(InEditInfo.IsRemovedInEdit))
            {
                RemovedObjects.Add(id);
            }
            if (info.HasFlag(InEditInfo.From_OutsideAdded))
            {
                Duplicated_OutsideAdded.Add(id);
            }
            if (isInEdit) InEditObjects.Add(id);
            if (appendEditInfoToObj) m_Owner.EditInfo.AppendEditInfo(obj, info);
        }
        /// <summary>把物体当前显示状态记入 OutsideObjects，并按 Normal/Locked/Hidden 追加对应的 IsOutside_* 位标志。</summary>
        void RecOutsideState(RhinoObject obj)
        {
            ObjectState state = m_Owner.Utils.GetObjectState(obj);
            OutsideObjects[obj.Id] = state;
            switch (state)
            {
                case ObjectState.Normal:
                    m_Owner.EditInfo.AppendEditInfo(obj, InEditInfo.Outside | InEditInfo.IsOutside_Normal);
                    return;
                case ObjectState.Locked:
                    m_Owner.EditInfo.AppendEditInfo(obj, InEditInfo.Outside | InEditInfo.IsOutside_Locked);
                    return;
                case ObjectState.Hidden:
                    m_Owner.EditInfo.AppendEditInfo(obj, InEditInfo.Outside | InEditInfo.IsOutside_Hidden);
                    return;
            }
        }
        /// <summary>
        /// data may come from recovery
        /// </summary>
        /// <remarks>崩溃恢复专用：从 UserData 的 IsOutside_* 位反解出显示状态，不读文档当前状态。</remarks>
        void SetOutside(RhinoObject obj, InEditInfo info)
        {
            if (info.HasFlag(InEditInfo.IsOutside_Normal))
            {
                OutsideObjects[obj.Id] = ObjectState.Normal;
                return;
            }
            if (info.HasFlag(InEditInfo.IsOutside_Hidden))
            {
                OutsideObjects[obj.Id] = ObjectState.Hidden;
                return;
            }
            if (info.HasFlag(InEditInfo.IsOutside_Locked))
            {
                OutsideObjects[obj.Id] = ObjectState.Locked;
                return;
            }
        }
        /// <summary>删除本层记录的所有图块原点物体（退出编辑时清理插入的辅助点）。</summary>
        public void DeleteOriginPoints()
        {
            m_Owner.Utils.DeleteRhinoObjects(BlockOriginPoints);
        }
        /// <summary>对文档中所有物体执行本层的 CleanProcessEditInfo，用于退出时清除本层记账残留。</summary>
        public void CleanEditInfo()
        {
            m_Owner.EditInfo.CleanProcessEditInfo(AllObjects());
        }
        /// <summary>
        /// 把一个物体补充为本层可保存物体；若它同时被标记为 KeepHidden/KeepLock 或属于外部物体则忽略。
        /// </summary>
        /// <remarks>由 ObjectWatcher 在 Add/Replace 事件判定为新增后调用。</remarks>
        public virtual void AppendInEditObjects(Guid id)
        {
            if (KeepHiddenObjects.Contains(id) || KeepLockedObjects.Contains(id) || OutsideObjects.ContainsKey(id)) return;
            InEditObjects.Add(id);
        }
        /// <summary>
        /// 包括可见的不可见的， InEditObjects
        /// Keep Hidden 和 Keep Lock 是不包含的（排除Remove的物体）
        /// 从ID查询Obj
        /// </summary>
        /// <returns>保存流程（BlockProcess/GroupProcess）遍历的物体数组；已删除与 InstanceDefinition 内部几何会被过滤掉。</returns>
        public RhinoObject[] AllCanSaveObjects()
            => InEditObjects
            .Where(x => (!KeepHiddenObjects.Contains(x)) && (!KeepLockedObjects.Contains(x)))
            .Select(x => m_Owner.Doc.Objects.FindId(x))
            .Where(x => x != null && !x.IsInstanceDefinitionGeometry) // 不包括删除的和InstanceDefinition
            .ToArray();
        /// <summary>枚举当前编辑空间内所有物体（含隐藏、锁定、WorkSession 参照），是 ScanObjects 与清理逻辑的遍历源。</summary>
        public IEnumerable<RhinoObject> AllObjects() => m_Owner.Doc.Objects.GetObjectList(
            new ObjectEnumeratorSettings()
            {
                IncludeGrips = false,
                HiddenObjects = true,
                IncludeLights = true,
                LockedObjects = true,
                DeletedObjects = false,
                ReferenceObjects = true,//包含WorkSession
            }).Where(x => x.Attributes.Space == m_Owner.CurrentEditSpace);
    }
}
