/*
 * 文件：BlockEditNew/Editor/Stacks/Process_Base.cs
 * 职责：所有编辑事务（图块 / 组）的抽象基类，定义 Init / Save / Cancel / InitFromCrash 的公共流程与一组子类 Hook。
 * 全局位置：上游由 Starter_Block / Starter_Group 在双击时构造，或由 RecoverHelper 在打开 3dm 时构造；下游通过 EditInfoControl、ProcessObjectsControl、OutsideObjectsHelper、FocusHelper、RhinoDocControl 完成扫描、炸开、保存与恢复，是「进入编辑 -> 操作 -> 保存/取消 -> 退出」的中枢。
 * 关键概念：ProcessHash（本次编辑事务的唯一短标识，写入 ObjInfo_Stack 用于区分层级）、StackIndex / ParentProcess（嵌套关系）、ProcessType（块或组）、ObjectWatcher.PauseHelper（暂停记账，避免自身操作被当成用户编辑）。
 * 注意事项：Save / Cancel 用 try/finally 保证 EnsureQuit 一定执行（清理 + 出栈 + 恢复父级预览 + 恢复 Undo + 重绘）；Init 的失败路径不会自动出栈，需调用方处理；所有方法都假定运行在 Rhino UI 主线程。
 */

using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.UI;
using BlockEditNew.UI.Elemets;
using BlockEditNew.UI.Menu;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Stacks
{
    /// <summary>
    /// 单层编辑事务的抽象基类：统一生命周期的时序（Init -> 用户操作 -> Save/Cancel -> EnsureQuit），
    /// 并把「块」与「组」的差异留给 PerformInit / PerformSave / PerformCancel 等抽象 Hook。
    /// </summary>
    /// <remarks>
    /// 具体子类为 BlockProcess 与 GroupProcess。实例只应由 Starter_* 或 RecoverHelper 创建；
    /// 一个实例从入栈到出栈只走一次生命周期，出栈后不应再使用。
    /// </remarks>
    abstract class Process_Base
    {

        /// <summary>
        /// 本次编辑事务的随机短标识。写入每个物体 ObjInfo_Stack 的 ProcessHash，用于判断记账信息
        /// 是否属于当前这层事务（粘贴、恢复等跨事务场景会不匹配）。
        /// </summary>
        public ushort ProcessHash { get; } = ObjInfoHelper.GetShortGuid();
        /// <summary>本层是图块编辑还是组编辑，决定可用的 Helper、按钮与统计口径。</summary>
        public EditType ProcessType { get; }
        /// <summary>用于日志与报错的可读名称，形如 "Block: '名字'" 或 "Group: '名字'"。</summary>
        public string DebugName => ProcessType == EditType.BlockEdit ? $"Block: '{NameHelper.Name}'" : $"Group: '{NameHelper.Name}'";
        /// <summary>本层编辑所属的 RhinoDoc；嵌套层始终指向同一个文档。</summary>
        public RhinoDoc Doc { get; }
        /// <summary>入栈时由 ProcessStack.Push 分配的层号，等于 ObjInfo_Stack 中的下标；-1 表示尚未入栈。</summary>
        public int StackIndex { get; private set; } = -1;
        /// <summary>
        /// 入栈前的上一层事务；栈底（最外层）为 null。
        /// </summary>
        /// <remarks>用于沿父级复制记账信息、生成嵌套 ObjInfo，以及退出时把预览交还父级。</remarks>
        public Process_Base ParentProcess { get; private set; }
        /// <summary>本层的物体记账入口（图块用 EditInfoControl，组用 EditInfoControl_Group）。</summary>
        public abstract EditInfoControl EditInfo  { get;}
        /// <summary>父层与本层编辑类型相同（块中块 / 组中组），用于统计与显示模式的差异化处理。</summary>
        public bool IsSameNestedEdit => ParentProcess != null && ParentProcess.ProcessType == ProcessType;
        /// <summary>外部物体显示模式控制器；构造时从设置中恢复上次使用的模式。</summary>
        public ShowHideModeControl ShowHideMode { get; }
        /// <summary>按显示模式锁定/隐藏外部物体，并在退出时还原其原始状态。</summary>
        public OutsideObjectsHelper OutsideControl { get; }
        /// <summary>跨流程复用的文档/物体操作工具（隐藏、锁定、删除、读取状态等）。</summary>
        public UtilsHelper Utils { get; }
        /// <summary>本层扫描得到的物体分类集合（在编辑中/保持隐藏/保持锁定/外部/被移除等）。</summary>
        public abstract ProcessObjectsControl ProcessObjects { get; }
        /// <summary>本层的改名逻辑（图块定义名或组名）。</summary>
        public abstract NameChanger_Base NameHelper { get; }
        /// <summary>触发本层编辑的「源物体」Id：图块实例 id 或组内原始物体 id；扫描时单独归类，不算外部物体。</summary>
        protected abstract IEnumerable<Guid> ObjsToBeEdit { get; }
        /// <summary>本层所在的工作视窗空间（模型空间或某个图纸空间），所有物体操作都限定在此空间。</summary>
        public ActiveSpace CurrentEditSpace { get; }
        /// <summary>新增物体（含从外部剪切/复制进来）的记账处理。</summary>
        public abstract AddHelper_Base AddHelper { get; }
        /// <summary>被删除物体的记账处理与保存时恢复。</summary>
        public abstract RemoveHelper_Base RemoveHelper { get; }
        /// <summary>本层在视口中的预览绘制（范围框、名称、按钮定位）。</summary>
        public abstract ProcessPreview_Base ProcessPreview { get; }

        /// <summary>监听正在编辑的文档被关闭，以便及时 Cancel 收尾。</summary>
        readonly RhinoDocControl m_DocControl;
        /// <summary>Focus（只查看选中物体并隐藏其余）状态的记录与恢复。</summary>
        public FocusHelper ObjectsFocus { get; }
        /// <summary>
        /// 建立一层编辑事务的上下文并实例化各 Helper；此阶段不修改文档，真正的进入动作在 Init()。
        /// </summary>
        /// <param name="processType">块编辑或组编辑。</param>
        /// <param name="doc">正在编辑的文档。</param>
        /// <param name="currentEditSpace">打开编辑时物体所在的空间。</param>
        public Process_Base(EditType processType, RhinoDoc doc, ActiveSpace currentEditSpace)
        {
            ProcessType = processType;
            CurrentEditSpace = currentEditSpace;
            Doc = doc;
            Utils = new UtilsHelper(this);
            ShowHideMode = new ShowHideModeControl(this);
            OutsideControl = new OutsideObjectsHelper(this);
            ObjectsFocus = new FocusHelper(this);
            m_DocControl = new RhinoDocControl(this);

        }
        /// <summary>
        /// 结束编辑并写回模型：暂停物体监视、注销文档事件、先退出 Focus，再执行子类 PerformSave，最后无条件 EnsureQuit 出栈。
        /// </summary>
        /// <returns>PerformSave 未抛异常时为 true；异常被捕获并提示后返回 false，但出栈与清理仍会执行。</returns>
        /// <remarks>副作用：修改文档、写 Undo、删除临时物体、恢复外部物体状态并重绘。</remarks>
        public bool Save()
        {
            using (new ObjectWatcher.PauseHelper())
            {
                bool re = true;
                ClearAllEvent();
                try
                {
                    ObjectsFocus.BeforeProcessEnding();
                    PerformSave();
                    Usage.Mark(ButtonType.SaveTotal);
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"Bug Error: Save '{DebugName}' Failed. Please Contact author: wucl12@foxmail.com\n" + ex.Message);
                    re = false;
                }
                finally
                {
                    EnsureQuit();
                }
                return re;
            }
        }
        /// <summary>
        /// 放弃本次编辑：与 Save 同构，但走 PerformCancel。图块会回滚；组的 PerformCancel 有意调用保存。
        /// </summary>
        /// <returns>PerformCancel 未抛异常时为 true；异常被捕获后仍会 EnsureQuit 出栈。</returns>
        public bool Cancel()
        {
            using (new ObjectWatcher.PauseHelper())
            {
                bool re = true;
                ClearAllEvent();
                try
                {
                    ObjectsFocus.BeforeProcessEnding();
                    PerformCancel();
                    Usage.Mark(ButtonType.CancelTotal);
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"Bug Error: Cancel '{DebugName}' Failed. Please Contact author: wucl12@foxmail.com\n" + ex.Message);
                    re = false;
                }
                finally
                {
                    EnsureQuit();
                }
                return re;
            }
        }
        /// <summary>
        /// 崩溃恢复专用的进入流程：不修改任何原有物体，只按已有记账信息重建本层上下文并重新接管监视与 UI。
        /// </summary>
        /// <returns>成功重建为 true；失败时会把本层从栈中弹出并返回 false。</returns>
        /// <remarks>由 RecoverHelper.RecoverEditing 在打开 3dm 后逐层调用，不会执行 PerformInit 的炸开/隐藏动作。</remarks>
        public bool InitFromCrash()
        {
            // Init, try not to change any origin objects
            using (new ObjectWatcher.PauseHelper())
            {
                bool re = true;
                try
                {
                    StackIndex = ProcessStack.Push(this, out Process_Base parentProcess);
                    ParentProcess = parentProcess;
                    Doc.Objects.UnselectAll();
                    ProcessObjects.ScanObjects(StackIndex, ObjsToBeEdit, inRecoverMode:true);
                    PerformInitFromCrash();
                    EscapeHelper.RegisterEvent();
                    m_DocControl.RegisterDocEvent();
                    Usage.Mark(ButtonType.InitFromCrash);
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"But Error: Init '{DebugName}' Failed. Please Contact author: wucl12@foxmail.com\n" + ex.Message);
                    re = false;
                    if (!ProcessStack.Pop(this))
                    {
                        RhinoApp.WriteLine($"Debug '{DebugName}' Error: Cannot pop current process from stack.");
                    }
                }
                return re;
            }
        }
        /// <summary>
        /// 崩溃恢复中途失败时的轻量清理：只注销本层注册的事件并执行子类清理，
        /// 不调用 CleanAtLastOrFail（恢复出来的物体是模型里真实的物体，不是临时炸开的副本，不能删除）。
        /// </summary>
        public void CleanAfterRecoveryFailed()
        {
            try
            {
                ClearAllEvent();
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"Debug '{DebugName}' Error: cannot clear doc event after failed recover\n" + ex.Message);
            }
            try
            {
                CleanAfterRecoveryFailedCore();
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"Debug '{DebugName}' Error: cannot clean after failed recover\n" + ex.Message);
            }
        }
        /// <summary>子类在恢复失败时的附加清理（例如注销组 Undo 事件、删除新建的空组）；不得删除模型物体。</summary>
        protected virtual void CleanAfterRecoveryFailedCore() { }

        /// <summary>
        /// 正常进入编辑：注册自定义 Undo 事件、入栈并记录父进程、扫描分类文档物体、执行子类 PerformInit，
        /// 最后接管视口预览并注册 Esc 与文档事件。
        /// </summary>
        /// <returns>流程未抛异常时为 true；异常被记录后返回 false。</returns>
        /// <remarks>不变量：入栈成功后 StackIndex / ParentProcess 才有效。若 PerformInit 中途抛异常，会先调用 <see cref="RollbackFailedInit"/> 做子类回滚，再 EnsureQuit 出栈，避免插件卡在编辑态；已完成的文档改动可能无法完全回滚，靠 Undo 兜底。</remarks>
        public bool Init()
        {
            using (new ObjectWatcher.PauseHelper())
            {
                bool re = true;
                try
                {
                    using (new UndoHelper.RecordUndoGeneral($"Init '{DebugName}'", Doc))
                    {
                        Doc.AddCustomUndoEvent($"Init '{DebugName}'", Undo, this);
                    }
                    StackIndex = ProcessStack.Push(this, out Process_Base parentProcess);
                    ParentProcess = parentProcess;
                    //ProcessObjects.CleanEditInfo(); // 删除 可能由于 Cut Paste 了之前的内部的物体，导致新的物体信息混杂了旧的物体信息。// 由于直接在 ScanObjects 中处理，不再需要这一行了。

                    UndoHelper.ActiveUndo(Doc, now: true);
                    Doc.Objects.UnselectAll();
                    ProcessObjects.ScanObjects(StackIndex, ObjsToBeEdit);
                    PerformInit();
                    InEditUI.Instance.LinkCurrentPreview(this);
                    Doc.Views.Redraw();
                    //UndoRedoControl.RegisterEvent();
                    EscapeHelper.RegisterEvent();
                    m_DocControl.RegisterDocEvent();
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"But Error: Init '{DebugName}' Failed. Please Contact author: wucl12@foxmail.com\n" + ex.Message);
                    re = false;
                    // 已经入栈时才需要收尾；未入栈说明失败在 Push 之前，只留下错误信息即可。
                    if (StackIndex >= 0 && ProcessStack.CurrentProcess == this)
                    {
                        try
                        {
                            RollbackFailedInit();
                        }
                        catch (Exception rollbackEx)
                        {
                            RhinoApp.WriteLine($"Debug '{DebugName}' Error: rollback after failed init failed\n" + rollbackEx.Message);
                        }
                        try
                        {
                            EnsureQuit();
                        }
                        catch (Exception quitEx)
                        {
                            RhinoApp.WriteLine($"Debug '{DebugName}' Error: quit after failed init failed\n" + quitEx.Message);
                        }
                    }
                }
                return re;
            }
        }
        /// <summary>
        /// 自定义 Undo 事件回调：当撤销回到本层进入点、且本层仍是栈顶时，把「撤销」当作「取消编辑」处理，
        /// 并清空 redo 记录，避免出现「编辑态仍在、内容却已回滚」的错乱。
        /// </summary>
        void Undo(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is Process_Base process && ProcessStack.CurrentProcess == process)
            {
                Cancel();
                args.Document.ClearRedoRecords();
            }
        }
        /// <summary>
        /// 注销本层注册的文档事件（目前是文档关闭事件），确保异常路径下没有悬挂回调导致崩溃。
        /// </summary>
        void ClearAllEvent()
        {
            m_DocControl.ClearDocEvent();
        }

        /// <summary>
        /// 收尾的唯一出口：先执行子类清理 CleanAtLastOrFail，再出栈、把预览交还父级、恢复 Undo 状态并重绘。
        /// </summary>
        /// <remarks>用 try/finally 包裹：即使清理抛异常也一定出栈，避免插件卡在编辑态。</remarks>
        void EnsureQuit()
        {
            try
            {
                CleanAtLastOrFail();
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"Quit and Clean '{DebugName}' Failed. Please Contact author: wucl12@foxmail.com\n" + ex.Message);
            }
            finally
            {
                if (!ProcessStack.Pop(this))
                {
                    RhinoApp.WriteLine($"Debug '{DebugName}' Error: Cannot pop current process from stack.");
                }
                InEditUI.Instance.LinkCurrentPreview(ParentProcess);

                UndoHelper.ActiveUndo(Doc);
                Doc.Views.Redraw();
            }
        }
        /// <summary>出栈前的最后清理（删除临时物体、还原外部状态、清记账等）；由 EnsureQuit 调用，即使抛异常也会继续出栈。</summary>
        protected abstract void CleanAtLastOrFail();
        /// <summary>子类特有的进入动作（如炸开实例、解组、插入块原点）；由 Init 在物体扫描之后调用。</summary>
        protected abstract void PerformInit();
        /// <summary>PerformInit 抛异常时的子类补救：在 EnsureQuit 之前调用，应尽力把已经动过的文档恢复到可继续工作的状态。</summary>
        /// <remarks>基类默认什么都不做；此时 ProcessObjects 已完成扫描、PerformInit 可能只执行了一半，实现必须容忍半完成状态，不能抛异常（抛了会被 Init 捕获并记录）。</remarks>
        protected virtual void RollbackFailedInit() { }
        /// <summary>子类特有的恢复动作；必须只读、不修改原有物体，由 InitFromCrash 调用。</summary>
        protected abstract void PerformInitFromCrash();
        /// <summary>子类特有的保存动作：把编辑结果写回图块定义或组；由 Save 在暂停记账、注销事件之后调用。</summary>
        protected abstract void PerformSave();
        /// <summary>子类特有的取消动作：回滚本层改动；由 Cancel 调用（组的实现会转调保存）。</summary>
        protected abstract void PerformCancel();

    }
}