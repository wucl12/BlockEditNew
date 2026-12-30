/*
 * 文件：BlockEditNew/Editor/EditorHelper/AddHelper_Base.cs
 * 职责：编辑态「Add」命令的公共骨架——整理外部物体的显示状态、弹出选取框，再把选中物体交给派生类收编进当前编辑层。
 * 全局位置：BlockAddCommand.RunCommand 调用 PerformAdd；具体收编由 AddHelper_Block / AddHelper_Group 实现。与 RemoveHelper_Base 互为逆操作，位于「进入编辑 -> 编辑中操作 -> 保存/取消」的操作环节，本身不结束编辑事务。
 * 关键概念：ShowHideMode.CurrentMode 决定 Add 时按 Hidden 还是 Lock 语义处理外部物体；ProcessObjects.AllCanSaveObjects()/OutsideObjects 划分本层物体与外部物体；ObjectState 保存改动前的状态用于还原；doNotRecoverOutsideAddObjectState 是派生类回传的例外。
 * 注意事项：PerformAdd 会临时隐藏/锁定本层物体与外部物体、修改文档并弹选择提示，整段包在 InEditUI.PauseHelper 中以免预览 UI 重入；Undo 记录由派生类的 AddToEditing 自行打开。
 */
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// Add 命令的抽象基类：统一「选中外部物体 -> 收编进当前编辑层」的通用流程，具体的登记与文档修改留给派生类。
    /// </summary>
    /// <remarks>一个 Process 持有一个派生实例（Process_Base.AddHelper）。本类只在执行 Add 命令时短时工作，不保存跨命令状态。</remarks>
    abstract class AddHelper_Base
    {
        /// <summary>所属编辑事务，后续所有状态查询与文档修改都通过它进行。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public AddHelper_Base(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 派生类实现的实际收编逻辑：把选中的外部物体登记进本层记账（InEditObjects/Outside 等）并改写成可保存进图块定义或组的物体。
        /// </summary>
        /// <param name="addAsCut">true 表示「剪切加入」（外部原件被删或隐藏），false 表示复制加入。</param>
        /// <param name="addedObjs">GetObjectsToAdd 选出的物体。</param>
        /// <param name="doNotRecoverOutsideAddObjectState">回传 true 时，PerformAdd 不再把这些物体恢复成 Add 之前的显示状态。</param>
        protected abstract void AddToEditing(bool addAsCut, RhinoObject[] addedObjs, out bool doNotRecoverOutsideAddObjectState);
        /// <summary>派生类可覆盖的几何过滤器；默认只允许选取「外部物体」。</summary>
        protected virtual GetObjectGeometryFilter GetCanAddObjectsFilter => CanAddObjectsFilter;
        /// <summary>
        /// 派生类统计哪些外部物体可以被加入（返回值），并输出哪些外部物体不能加入（通常因锁定而不可选，会被连同显示状态一起处理）。
        /// </summary>
        protected abstract HashSet<RhinoObject> GetCanAddedObjectsFromOutside(out HashSet<RhinoObject> outsideButCannotAdding);

        /// <summary>
        /// Must be called from Add Command
        /// </summary>
        /// <summary>
        /// Add 命令主流程：先按当前显示模式把本层可保存物体统一隐藏/锁定、并把可加入的外部物体解锁或显示，然后弹出选取框；
        /// 选取成功后交给 AddToEditing 收编，最后（除例外）把临时改动还原。
        /// </summary>
        /// <remarks>
        /// 由 BlockAddCommand 调用，必须从命令上下文执行，因为内部用 GetObject.GetMultiple 阻塞取交互。
        /// 副作用：修改文档物体的 Hidden/Locked 状态、可能弹出提示框；整段用 InEditUI.PauseHelper 暂停视口预览绘制以避重入。
        /// </remarks>
        public void PerformAdd()
        {
            RhinoApp.WriteLine(Localize.AddOutsideObjects);

            HashSet<RhinoObject> addingPrepared = GetCanAddedObjectsFromOutside(out HashSet<RhinoObject> outsideButCannotAdding);

            if (m_Owner.ShowHideMode.CurrentMode == ShowHideMode.LockOutSide)
            {
                // When clicking Add, and it is Lock, the outside already hidden objects will not appear in the Adding part.
                addingPrepared.RemoveWhere(x => x.IsHidden);
            }
            if (addingPrepared.Count == 0)
            {
                Dialogs.ShowMessage(Localize.NoObjetToAdd, Localize.Cancel);
                return;
            }
            // Find new objects and hide/lock them
            // if the new object is locked and hidden, ignore them
            Dictionary<RhinoObject, ObjectState> lockHideCurrent = new Dictionary<RhinoObject, ObjectState>();

            if (m_Owner.ShowHideMode.CurrentMode != ShowHideMode.LockOutSide)
            {
                // when adding objects, if the current display state is hidden or partially hidden, the existing objects are hidden.
                foreach (RhinoObject newObject in m_Owner.ProcessObjects.AllCanSaveObjects())
                {
                    lockHideCurrent[newObject] = m_Owner.Utils.GetObjectState(newObject);
                    m_Owner.Utils.Hide(newObject);
                }
            }
            else
            {
                // when adding objects, if the current display state is locked
                foreach (RhinoObject newObject in m_Owner.ProcessObjects.AllCanSaveObjects())
                {
                    lockHideCurrent[newObject] = m_Owner.Utils.GetObjectState(newObject);
                    m_Owner.Utils.Lock(newObject); //Keep hidden object hide
                }
            }
            // For all outside objects
            // Show the objects that can be added / or unlock them
            // The objects that cannot be added are kept and confirmed to be locked/hidden
            if (m_Owner.ShowHideMode.CurrentMode != ShowHideMode.LockOutSide)
            {
                bool skipHiddenObject = !SettingsManager.Get(CustomSettings.ShowHiddenObjectWhenAddObject);

                // When adding objects, if the current display state is hidden or partially hidden, the objects that cannot be added are hidden.
                foreach (RhinoObject obj in outsideButCannotAdding) if (!obj.IsLocked) m_Owner.Utils.Hide(obj);
                foreach (RhinoObject obj in addingPrepared)
                {
                    if (skipHiddenObject && m_Owner.ProcessObjects.OutsideObjects.ContainsKey(obj.Id))
                    {
                        if (m_Owner.ProcessObjects.OutsideObjects[obj.Id] == ObjectState.Normal) m_Owner.Utils.NormalExceptLocked(obj);
                    }
                    else
                    {
                        m_Owner.Utils.NormalExceptLocked(obj);
                    }
                }
            }
            else
            {
                foreach (RhinoObject obj in outsideButCannotAdding) m_Owner.Utils.Lock(obj);
                foreach (RhinoObject obj in addingPrepared) m_Owner.Utils.NormalExceptHidden(obj);
            }
            using (new InEditUI.PauseHelper())
            {
                Result result = GetObjectsToAdd(out RhinoObject[] addedObjs, out bool addAsCut);
                bool doNotRecoverOutsideAddObjectState = false;
                if (result == Result.Success)
                {
                    AddToEditing(addAsCut, addedObjs, out doNotRecoverOutsideAddObjectState);
                }
                // Recover the changed original hidden and locked objects
                if (m_Owner.ShowHideMode.CurrentMode == ShowHideMode.LockOutSide)
                {
                    // If lock, recover the lock state
                    foreach (RhinoObject obj in addingPrepared)
                    {
                        if (doNotRecoverOutsideAddObjectState && addedObjs.Any(x => x.Id == obj.Id)) continue;
                        m_Owner.Utils.Lock(obj);
                    }
                }
                else
                {
                    // If the object is hidden, it will be hidden again
                    foreach (RhinoObject obj in addingPrepared)
                    {
                        if (doNotRecoverOutsideAddObjectState && addedObjs.Any(x => x.Id == obj.Id)) continue;
                        m_Owner.Utils.Hide(obj);
                    }

                }
                foreach (var kvp in lockHideCurrent) m_Owner.Utils.SetObjectState(kvp.Value, kvp.Key);

            }
        }
        /// <summary>
        /// 弹出 Rhino 的物体选取提示，返回选中物体并解析「AsCopy / AsCut」选项（结果记忆到 CustomSettings.BlockEdit_AddIsCut）。
        /// </summary>
        /// <returns>用户取消或未选到物体时返回 Result.Failure 并给出空数组。</returns>
        private Result GetObjectsToAdd(out RhinoObject[] objects, out bool addAsCut)
        {
            string prompt = Localize.SelectObjectsToAdd;
            GetObject getObject = new GetObject();
            getObject.SetCommandPrompt(prompt);

            addAsCut = SettingsManager.Get(CustomSettings.BlockEdit_AddIsCut);
            OptionToggle toggle = new OptionToggle(addAsCut, Localize.AsCopy, Localize.AsCut);
            int optionIndex = getObject.AddOptionToggle(Localize.Adding, ref toggle);

            getObject.SubObjectSelect = false;
            getObject.GroupSelect = true;
            getObject.ReferenceObjectSelect = false;
            GetObjectGeometryFilter filter = GetCanAddObjectsFilter;
            if (filter != null) getObject.SetCustomGeometryFilter(filter);

            GetResult result = GetResult.Option;
            while (result == GetResult.Option)
            {
                result = getObject.GetMultiple(1, 0);
            }
            List<RhinoObject> rObjs = new List<RhinoObject>();
            if (result != GetResult.Object || getObject.ObjectCount == 0)
            {
                objects = rObjs.ToArray();
                return Result.Failure;
            }

            addAsCut = toggle.CurrentValue;
            SettingsManager.Set(CustomSettings.BlockEdit_AddIsCut, addAsCut);

            for (int i = 0; i < getObject.ObjectCount; i++)
            {
                ObjRef objectRef = getObject.Object(i);
                if (objectRef != null)
                {
                    rObjs.Add(objectRef.Object());
                }
            }
            objects = rObjs.ToArray();
            return Result.Success;
        }
        /// <summary>默认过滤器：只有属于 OutsideObjects 的物体才可被 Add 选中，防止把本层物体重复加入。</summary>
        bool CanAddObjectsFilter(RhinoObject obj, GeometryBase geo, ComponentIndex componentIndex)
        {
            return m_Owner.ProcessObjects.OutsideObjects.ContainsKey(obj.Id);
        }
    }
}
