/*
 * 文件：BlockEditNew/Editor/EditorHelper/UtilsHelper.cs
 * 职责：编辑层对 Rhino 文档物体的低层封装——按 Guid/RhinoObject 删除物体、读写 Normal/Locked/Hidden 三态，并提供只解锁或只显示的组合操作。
 * 全局位置：Process_Base.Utils 持有；被 OutsideObjectsHelper、FocusHelper、AddHelper_Base、ProcessObjectsControl、ShowHideModeControl 以及 Block/Group 各 helper 广泛调用，是编辑过程中显示状态改动的集中出口。贯穿「进入编辑 -> 操作 -> 保存/取消」全程。
 * 关键概念：ObjectState 三态表达不了「隐藏且锁定」，Hide 会先解锁、Lock 会先显示（Lock(Guid) 无条件 Show），所以状态转换有方向性；所有写操作以 commit=true 立即提交，会触发 ObjectWatcher.ModifyObjectAttributes，进而可能回写 KeepHidden/KeepLock。
 * 注意事项：本类不写 Undo、不主动重绘，调用方需自行包 UndoHelper；Hidden 与 Locked 组合状态在恢复时可能只能还原出其中一种。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 文档物体操作的薄封装：删除物体与 Normal/Hidden/Locked 三态读写，统一走 ObjRef + ObjectTable，避免各处重复样板代码。
    /// </summary>
    /// <remarks>每个 Process_Base 一个实例；所有方法立即提交，不写 Undo，也不主动重绘。</remarks>
    class UtilsHelper
    {
        /// <summary>所属编辑事务，文档与编辑空间都从它取得。</summary>
        readonly Process_Base m_Owner;
        /// <summary>当前文档的物体表，所有删除与显示状态操作都落在它上面。</summary>
        Rhino.DocObjects.Tables.ObjectTable Objects => m_Owner.Doc.Objects;
        /// <summary>绑定所属编辑事务。</summary>
        public UtilsHelper(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>逐个删除给定物体（跳过 null），以静默方式立即提交。</summary>
        public void DeleteRhinoObjects(IEnumerable<RhinoObject> objs)
        {
            foreach (RhinoObject obj in objs)
            {
                if (obj != null)
                {
                    ObjRef oRef = new ObjRef(obj);
                    Objects.Delete(oRef, true, true);
                    oRef.Dispose();
                }
            }
        }
        /// <summary>按 ID 逐个删除物体。</summary>
        public void DeleteRhinoObjects(IEnumerable<Guid> ids)
        {
            foreach (Guid id in ids)
            {
                ObjRef oRef = new ObjRef(id);
                Objects.Delete(oRef, true, true);
                oRef.Dispose();
            }
        }
        /// <summary>按 ID 删除单个物体。</summary>
        public void DeleteRhinoObject(Guid id)
        {
            ObjRef oRef = new ObjRef(id);
            Objects.Delete(oRef, true, true);
            oRef.Dispose();
        }
        /// <summary>删除单个物体（obj 为 null 时什么都不做）。</summary>
        public void DeleteRhinoObject(RhinoObject obj)
        {
            if (obj != null)
            {
                ObjRef oRef = new ObjRef(obj);
                Objects.Delete(oRef, true, true);
                oRef.Dispose();
            }
        }
        /// <summary>
        /// 把物体状态映射成 ObjectState：优先判断锁定，其次隐藏，都不是则为 Normal。
        /// 同一物体「隐藏且锁定」时只会得到 Locked，这是三态模型的固有信息损失。
        /// </summary>
        public ObjectState GetObjectState(RhinoObject obj)
        {
            if (obj.IsLocked) return ObjectState.Locked;
            if (obj.IsHidden) return ObjectState.Hidden;
            return ObjectState.Normal;
        }
        /// <summary>按状态分派到 Lock / Hide / Normal。</summary>
        public void SetObjectState(ObjectState state, RhinoObject obj)
        {
            if (state == ObjectState.Locked) Lock(obj);
            else if (state == ObjectState.Hidden) Hide(obj);
            else if (state == ObjectState.Normal) Normal(obj);
        }
        /// <summary>按状态分派到按 ID 的 Lock / Hide / Normal。</summary>
        public void SetObjectState(ObjectState state, Guid id)
        {
            if (state == ObjectState.Locked) Lock(id);
            else if (state == ObjectState.Hidden) Hide(id);
            else if (state == ObjectState.Normal) Normal(id);
        }
        /// <summary>隐藏物体：已隐藏直接返回；若被锁定先解锁再隐藏，保证隐藏一定生效。</summary>
        public void Hide(RhinoObject obj)
        {
            if (obj.IsHidden) return;
            ObjRef objRef = new ObjRef(obj);
            if (obj.IsLocked) Objects.Unlock(objRef, true);
            Objects.Hide(objRef, true);
            objRef.Dispose();
        }
        /// <summary>按 ID 批量隐藏（不判断当前状态，总是先解锁再隐藏）。</summary>
        public void Hide(IEnumerable< Guid> ids)
        {
            foreach(Guid id in ids)
            {
                ObjRef objRef = new ObjRef(id);
                Objects.Unlock(objRef, true);
                Objects.Hide(objRef, true);
                objRef.Dispose();
            }
        }
        /// <summary>按 ID 隐藏单个物体（总是先解锁再隐藏）。</summary>
        public void Hide(Guid id)
        {
            ObjRef objRef = new ObjRef(id);
            Objects.Unlock(objRef, true);
            Objects.Hide(objRef, true);
            objRef.Dispose();
        }
        /// <summary>按 ID 查找物体；返回是否找到，未找到时 obj 为 null。</summary>
        public bool FindId(Guid id, out RhinoObject obj)
        {
            obj = Objects.FindId(id);
            return obj != null;
        }
        /// <summary>批量按 ID 查找并过滤掉未找到的项；返回是否至少找到一个。</summary>
        public bool FindId(IEnumerable<Guid> ids, out RhinoObject[] objs)
        {
            objs = ids.Select(x => Objects.FindId(x)).Where(x => x != null).ToArray();
            return objs.Length > 0;
        }
        /// <summary>只恢复可见、不解除锁定：已 Normal 直接返回，锁定中的物体保持原样。</summary>
        public void NormalExceptLocked(RhinoObject obj)
        {
            if (obj.IsNormal) return;
            ObjRef objRef = new ObjRef(obj);
            if (!obj.IsLocked) Objects.Show(objRef, true);
            objRef.Dispose();
        }
        /// <summary>只解除锁定、不改变隐藏：已 Normal 直接返回，仅锁定中的物体执行 Unlock（隐藏物体仍隐藏）。</summary>
        public void NormalExceptHidden(RhinoObject obj)
        {
            if (obj.IsNormal) return;
            ObjRef objRef = new ObjRef(obj);
            if (obj.IsLocked) Objects.Unlock(objRef, true);
            objRef.Dispose();
        }
        /// <summary>把物体恢复为可见且未锁定；已 Normal 直接返回。</summary>
        public void Normal(RhinoObject obj)
        {
            if (obj.IsNormal) return;
            ObjRef objRef = new ObjRef(obj);
            if (obj.IsLocked) Objects.Unlock(objRef, true);
            Objects.Show(objRef, true);
            objRef.Dispose();
        }
        /// <summary>按 ID 无条件 Unlock + Show，恢复为可见且未锁定。</summary>
        public void Normal(Guid id)
        {
            ObjRef objRef = new ObjRef(id);
            Objects.Unlock(objRef, true);
            Objects.Show(objRef, true);
            objRef.Dispose();
        }
        /// <summary>锁定物体：已锁定直接返回；原本隐藏时先 Show 再 Lock。</summary>
        public void Lock(RhinoObject obj)
        {
            if (obj.IsLocked) return;

            ObjRef objRef = new ObjRef(obj);
            if (obj.IsHidden) Objects.Show(objRef, true);
            Objects.Lock(objRef, true);
            objRef.Dispose();
        }
        /// <summary>按 ID 无条件 Show + Lock。</summary>
        public void Lock(Guid id)
        {
            ObjRef objRef = new ObjRef(id);
            Objects.Show(objRef, true);
            Objects.Lock(objRef, true);
            objRef.Dispose();
        }
        /// <summary>按 ID 批量锁定，但不改变隐藏状态（与 Lock(Guid) 不同，不做 Show）。</summary>
        public void LockExceptHidden(IEnumerable<Guid> ids)
        {
            foreach(Guid id in ids)
            {
                ObjRef objRef = new ObjRef(id);
                Objects.Lock(objRef, true);
                objRef.Dispose();
            }
        }
    }
}
