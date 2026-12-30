/*
 * 文件：BlockEditNew/Editor/EditInfo/ObjectWatcher.cs
 * 职责：订阅 Rhino 文档事件，把编辑期间用户对物体的新增/删除/替换/恢复/改属性/灯光变化翻译成 EditInfo 记账，并阻止用户取消 KeepHidden/KeepLock。
 * 全局位置：进入第一层编辑时置 Enabled=true，保存/取消期间用 PauseHelper 暂停，退出后置 false；它是 EditInfo 的主要“写入者”之一。
 * 关键概念：单例 + 全局 m_Pause 开关；所有回调只作用于 ProcessStack.CurrentProcess，并要求对象 Space 与当前编辑空间一致（部分事件还要求文档 RuntimeSerialNumber 一致）。
 * 注意事项：事件必须在编辑结束时成对退订，否则会跨编辑泄漏（见 Enabled 的备注）；PauseHelper 不是可重入的嵌套计数器。
 */
using System;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// 编辑会话期间的文档事件监听器（单例）。它不保存业务状态，只负责把 Rhino 事件转成当前 Process 的 EditInfo 变更。
    /// </summary>
    /// <remarks>只应在 Rhino UI 线程使用；回调里统一通过 ProcessStack.CurrentProcess 取当前层，空栈时提前返回。</remarks>
    class ObjectWatcher
    {
        static ObjectWatcher m_Instance;
        /// <summary>懒加载的全局唯一实例；插件生命周期内复用同一个订阅者。</summary>
        public static ObjectWatcher Instance
        {
            get
            {
                if (m_Instance == null) m_Instance = new ObjectWatcher();
                return m_Instance;
            }
        }
        /// <summary>私有构造：只能通过 Instance 获取。</summary>
        ObjectWatcher()
        {
        }
        bool m_Enabled = false;
        /// <summary>
        /// 事件订阅总开关。置 true 时挂上文档事件（已为 true 则直接返回，避免重复订阅），置 false 时摘下。</summary>
        /// <remarks>订阅与退订必须一一对应；早期版本漏退 ReplaceRhinoObject，会让处理器在退出编辑后继续存活。</remarks>
        public bool Enabled
        {
            get => m_Enabled;
            set
            {
                if (value)
                {
                    if (m_Enabled == value) return;
                    RhinoDoc.AddRhinoObject += RhinoDoc_AddRhinoObject;
                    RhinoDoc.UndeleteRhinoObject += RhinoDoc_UndeleteRhinoObject;
                    RhinoDoc.DeleteRhinoObject += RhinoDoc_DeleteRhinoObject;
                    RhinoDoc.ModifyObjectAttributes += RhinoDoc_ModifyObjectAttributes;
                    RhinoDoc.ReplaceRhinoObject += RhinoDoc_ReplaceRhinoObject;
                    RhinoDoc.LightTableEvent += RhinoDoc_LightTableEvent;
                }
                else
                {
                    RhinoDoc.AddRhinoObject -= RhinoDoc_AddRhinoObject;
                    RhinoDoc.UndeleteRhinoObject -= RhinoDoc_UndeleteRhinoObject;
                    RhinoDoc.DeleteRhinoObject -= RhinoDoc_DeleteRhinoObject;
                    RhinoDoc.ModifyObjectAttributes -= RhinoDoc_ModifyObjectAttributes;
                    RhinoDoc.ReplaceRhinoObject -= RhinoDoc_ReplaceRhinoObject;
                    RhinoDoc.LightTableEvent -= RhinoDoc_LightTableEvent;
                }
                m_Enabled = value;
            }
        }

        /// <summary>
        /// 灯光表变化事件：Added 走 AddObjectIsNew 判断是否本层新建，其它事件一律给灯光补 Modified；在图块（非组）编辑中任何灯光变化都会在空闲时提示“灯光无法保存进图块”。
        /// </summary>
        /// <remarks>只按 Space 过滤，不比较文档序列号；灯光不是 RhinoObject，因此走的是 EditInfo 对 LightObject 的重载。</remarks>
        private void RhinoDoc_LightTableEvent(object sender, Rhino.DocObjects.Tables.LightTableEventArgs e)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            LightObject lightObject = e.NewState;
            if (m_Pause
                || lightObject is null
                || process is null
                || e.Document.RuntimeSerialNumber != process.Doc.RuntimeSerialNumber
                || lightObject.Attributes.Space != process.CurrentEditSpace
                    ) return;

            if(process.ProcessType != Types.EditType.GroupEdit)
            {
                void PopMessageWhenIdle(object obj, EventArgs arg)
                {
                    RhinoApp.Idle -= PopMessageWhenIdle;
                    Rhino.UI.Dialogs.ShowMessage(Helper.Localize.CannotSaveLightObjectsToBlock, Helper.Localize.Warning);
                }
                RhinoApp.Idle += PopMessageWhenIdle;
            }
            switch (e.EventType)
            {
                case Rhino.DocObjects.Tables.LightTableEventType.Added:
                    if (process.EditInfo.AddObjectIsNew(lightObject))
                    {
                        process.ProcessObjects.AppendInEditObjects(lightObject.Id);
                    }
                    return;
                default:
                    InEditInfo re = process.EditInfo.AppendEditInfo(lightObject, InEditInfo.Modified);// 添加灯光的 EditInfo Modified
                    if (re.HasFlag(InEditInfo.Outside))
                    {
                        RhinoApp.Idle += RhinoApp_Idle;
                    }
                    else if (re != InEditInfo.None) process.ProcessObjects.AppendInEditObjects(lightObject.Id);
                    return;
            }
        }
        /// <summary>物体被替换（Replace/部分变换）事件：给新物体补 Modified；若新物体其实是外部物体则弹警告，否则登记进 ProcessObjects（登记的是 e.ObjectId）。</summary>
        private void RhinoDoc_ReplaceRhinoObject(object sender, RhinoReplaceObjectEventArgs e)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (m_Pause
                || process is null
                || e.Document.RuntimeSerialNumber != process.Doc.RuntimeSerialNumber
                || e.NewRhinoObject.Attributes.Space != process.CurrentEditSpace)
                return;
            InEditInfo re = process.EditInfo.AppendEditInfo(e.NewRhinoObject, InEditInfo.Modified); // 添加 Replace 的 EditInfo Modified
            if (re.HasFlag(InEditInfo.Outside))
            {
                RhinoApp.Idle += RhinoApp_Idle;
            }
            else if (re != InEditInfo.None) process.ProcessObjects.AppendInEditObjects(e.ObjectId);
        }
        /// <summary>新增物体事件：交给 EditInfo.AddObjectIsNew 判断是本层新建还是粘贴/移动；只有确认新建才登记进 ProcessObjects。</summary>
        private void RhinoDoc_AddRhinoObject(object sender, RhinoObjectEventArgs e)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (m_Pause
                || process is null
                || e.TheObject.Document.RuntimeSerialNumber != process.Doc.RuntimeSerialNumber
                || e.TheObject.Attributes.Space != process.CurrentEditSpace)
                return;
            if (process.EditInfo.AddObjectIsNew(e.TheObject))
            {
                process.ProcessObjects.AppendInEditObjects(e.ObjectId);
            }
        }
        /// <summary>取消删除（Undelete）事件：把恢复出来的物体标为 Modified；外部物体被恢复时弹警告。</summary>
        private void RhinoDoc_UndeleteRhinoObject(object sender, RhinoObjectEventArgs e)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (m_Pause
                || process is null
                || e.TheObject.Document.RuntimeSerialNumber != process.Doc.RuntimeSerialNumber
                || e.TheObject.Attributes.Space != process.CurrentEditSpace)
                return;
            InEditInfo re = process.EditInfo.AppendEditInfo(e.TheObject, InEditInfo.Modified); // 添加 Undelete 的 EditInfo Modified
            if (re.HasFlag(InEditInfo.Outside))
            {
                RhinoApp.Idle += RhinoApp_Idle;
            }
            else if (re != InEditInfo.None) process.ProcessObjects.AppendInEditObjects(e.ObjectId);
        }
        /// <summary>删除物体事件：给被删物体补 Modified（它仍留在 ProcessObjects 中，等保存时处理）；删除外部物体则弹警告。</summary>
        private void RhinoDoc_DeleteRhinoObject(object sender, RhinoObjectEventArgs e)
        {
            Process_Base process = ProcessStack.CurrentProcess;
            if (m_Pause
                || process is null
                || e.TheObject.Document.RuntimeSerialNumber != process.Doc.RuntimeSerialNumber
                || e.TheObject.Attributes.Space != process.CurrentEditSpace)
                return;
            InEditInfo re = process.EditInfo.AppendEditInfo(e.TheObject, InEditInfo.Modified); // 添加 Delete 的 EditInfo Modified
            if (re.HasFlag(InEditInfo.Outside))
            {
                RhinoApp.Idle += RhinoApp_Idle;
            }
        }
        /// <summary>一次性 Idle 回调：提示用户外部物体被意外修改，随后立刻退订，避免反复弹窗。</summary>
        private void RhinoApp_Idle(object sender, EventArgs e)
        {
            RhinoApp.Idle -= RhinoApp_Idle;
            Rhino.UI.Dialogs.ShowMessage(Helper.Localize.OutsideObjectsModifiedUnexpectedly, Helper.Localize.Warning);
        }
        /// <summary>
        /// 属性修改事件：如果用户试图取消隐藏/解锁带 KeepHidden / KeepLock 的物体，立即把它 Hide/Lock 回去，保证编辑期间这些物体不可见、不可选。
        /// </summary>
        /// <remarks>优先判定 Hidden（因为父子层可能同时要求隐藏与锁定）；提交后再 Hide/Lock 会再次触发本事件，但那时 Mode 已匹配，不会无限递归。</remarks>
        private void RhinoDoc_ModifyObjectAttributes(object sender, RhinoModifyObjectAttributesEventArgs e)
        {
            if ((!m_Pause) && ProcessStack.IsNotEmpty)
            {
                // 优先 Hide：比如既有Hide，又有Lock（父级的Block Origin）
                if (e.NewAttributes.Mode != ObjectMode.Hidden)
                {
                    // On Shown
                    if (e.RhinoObject.ContainsInfo(InEditInfo.KeepHidden))
                    {
                        e.RhinoObject.CommitChanges();
                        e.Document.Objects.Hide(new ObjRef(e.RhinoObject), true);
                        return;
                    }
                }
                if (e.NewAttributes.Mode != ObjectMode.Locked)
                {
                    // On Unlock
                    if (e.RhinoObject.ContainsInfo(InEditInfo.KeepLock))
                    {
                        e.RhinoObject.CommitChanges();
                        e.Document.Objects.Lock(new ObjRef(e.RhinoObject), true);
                        return;
                    }
                }
            }
        }


        /// <summary>
        /// using 作用域的暂停开关：构造时置 m_Pause、Dispose 时复位，用于在保存/取消等自身会触发文档事件的阶段屏蔽记账。
        /// </summary>
        /// <remarks>不是可重入的引用计数；嵌套 using 会让内层 Dispose 提前恢复监听。</remarks>
        public class PauseHelper : IDisposable
        {
            /// <summary>进入暂停：让此后所有事件回调直接返回。</summary>
            public PauseHelper()
            {
                Instance.m_Pause = true;
            }
            /// <summary>退出暂停，恢复事件处理；不是可重入的，嵌套使用会导致提前恢复。</summary>
            public void Dispose()
            {
                Instance.m_Pause = false;
            }
        }
        /// <summary>为 true 时所有事件回调直接返回；由 PauseHelper 读写。</summary>
        bool m_Pause = false;
    }
}
