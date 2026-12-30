/*
 * 文件：BlockEditNew/Editor/EditorHelper/FocusHelper.cs
 * 职责：实现编辑态的 Focus/Isolate——只显示选中物体、隐藏其余物体，再次调用可恢复；并让显示状态随自定义 Undo 一起回滚。
 * 全局位置：Process_Base.ObjectsFocus 持有；BlockFocusCommand.RunCommand 在编辑态调用 Focus()，Process_Base 在 Save/Cancel 前调用 BeforeProcessEnding() 先恢复显示。属于「编辑中操作」环节。
 * 关键概念：m_FocusObjectsStates 记录 Focus 前每个物体（含外部物体）的 ObjectState，只有第一次 Focus 时记录；FocusUndoTag 把该快照塞进 Rhino 自定义 Undo；m_FocusObjectsStates 非空即表示当前处于 Focus 状态。
 * 注意事项：Focus 会直接改物体 Hidden/Locked 状态并写 Undo；Undo 回调会 ClearRedoRecords；恢复时外部物体先交回 OutsideControl.ApplyOutsideObjectState，避免被错误地恢复成 Normal。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 编辑层的聚焦显示控制器：隐藏非选中物体、显示选中物体，并记录/恢复它们的显示状态。
    /// </summary>
    /// <remarks>每个 Process_Base 一个实例；m_FocusObjectsStates 非空即代表处于 Focus 状态。</remarks>
    class FocusHelper
    {
        /// <summary>所属编辑事务，物体名册、显示工具与文档都从它取得。</summary>
        readonly Process_Base owner;
        /// <summary>绑定所属编辑事务。</summary>
        public FocusHelper(Process_Base owner)
        {
            this.owner = owner;
        }

        /// <summary>
        /// 挂到 Rhino 自定义 Undo 事件上的快照：撤销 Focus/Unfocus 时用它把 m_FocusObjectsStates 还原到操作前的状态。
        /// </summary>
        readonly struct FocusUndoTag 
        {
            public KeyValuePair<Guid, ObjectState>[] StatesBackup { get; }
            public FocusUndoTag(Dictionary<Guid, ObjectState> states)
            {
                StatesBackup = states.ToArray();
            }
            
        }
        /// <summary>
        /// 自定义 Undo 回调：恢复点击 Focus 时的状态快照，并清空 Redo（显示状态无法安全重放）。
        /// </summary>
        void Undo(object obj, CustomUndoEventArgs args)
        {
            // 修复 bug：进入组内，执行focus命令，然后取消选择执行focus命令（等效取消focus操作），执行undo，导致物体被隐藏无法取消focus，退出组不能正常恢复（组外的情况已被修复）
            if (args.Tag is FocusUndoTag tag)
            {
                m_FocusObjectsStates.Clear();
                foreach (var kvp in tag.StatesBackup)
                {
                    m_FocusObjectsStates[kvp.Key] = kvp.Value;
                }
                args.Document.ClearRedoRecords();
            }
        }
        /// <summary>
        /// 第一次Focus时，记录物体的状态
        /// </summary>
        /// <summary>Focus 前的物体状态备份；只在第一次 Focus 时写入，非空表示当前处于 Focus 状态。</summary>
        readonly Dictionary<Guid, ObjectState> m_FocusObjectsStates = new Dictionary<Guid, ObjectState>();
        /// <summary>
        /// Focus 入口：选中集合非空时进入（或更新）Focus——记录当时状态，把非选中物体与全部外部物体隐藏、选中物体设为 Normal；
        /// 选中集合为空且此前已有记录时取消 Focus——按快照恢复。
        /// </summary>
        /// <remarks>
        /// 由 BlockFocusCommand 调用。副作用：改动物体显示/锁定、打开 Undo 记录、注册自定义 Undo 事件，并在 Undo 回调中清空 Redo。
        /// 外部物体先被排除出 selectedObjs，避免把外部物体当作聚焦目标。
        /// </remarks>
        public void Focus(HashSet<Guid> selectedObjs)
        {
            selectedObjs.ExceptWith(owner.ProcessObjects.OutsideObjects.Keys);

            // 如果没有Fucus时，记录当前的状态
            if (selectedObjs != null && selectedObjs.Count > 0)
            {
                RhinoObject[] allCanSave = owner.ProcessObjects.AllCanSaveObjects();

                // 这是 Focus 的时候
                // 关注其中几个物体，并隐藏其他所有物体
                using (new UndoHelper.RecordUndoGeneral($"Focus '{owner.DebugName}'", owner.Doc))
                {
                    FocusUndoTag focusUndo = new FocusUndoTag(m_FocusObjectsStates);
                    owner.Doc.AddCustomUndoEvent($"Focus '{owner.DebugName}'", Undo, focusUndo);
                    foreach (RhinoObject rObj in allCanSave)
                    {
                        if (!m_FocusObjectsStates.ContainsKey(rObj.Id))
                        {
                            // 不在记录的 Lock或者Hidden 物体，进行记录
                            m_FocusObjectsStates[rObj.Id] = owner.Utils.GetObjectState(rObj);
                        }

                        if (selectedObjs.Contains(rObj.Id))
                        {
                            owner.Utils.SetObjectState(ObjectState.Normal, rObj);
                        }
                        else
                        {
                            owner.Utils.SetObjectState(ObjectState.Hidden, rObj);
                        }
                    }

                    foreach (var kvp in owner.ProcessObjects.OutsideObjects)
                    {
                        owner.Utils.SetObjectState(ObjectState.Hidden, kvp.Key);
                    }
                }
                    
            }
            else if (m_FocusObjectsStates.Count > 0)
            {
                // 取消Focus
                using (new UndoHelper.RecordUndoGeneral($"Unfocus '{owner.DebugName}'", owner.Doc))
                {
                    FocusUndoTag focusUndo = new FocusUndoTag(m_FocusObjectsStates);
                    owner.Doc.AddCustomUndoEvent($"Unfocus '{owner.DebugName}'", Undo, focusUndo);
                    RecoverRecordingState();
                }
            }
        }


        /// <summary>
        /// 按 m_FocusObjectsStates 恢复：先让外部物体回到当前显示模式，再逐物体恢复——未记录的恢复为 Normal，
        /// 已记录但用户已改成 Normal 的保持不动。恢复后清空记录。
        /// </summary>
        void RecoverRecordingState()
        {
            if (m_FocusObjectsStates.Count > 0)
            {
                owner.OutsideControl.ApplyOutsideObjectState(false);
                foreach (RhinoObject robj in owner.ProcessObjects.AllCanSaveObjects())
                {
                    // 将 没有记录的物体设置为 Normal 状态
                    if (!m_FocusObjectsStates.TryGetValue(robj.Id, out ObjectState originalState))
                    {
                        owner.Utils.SetObjectState(ObjectState.Normal, robj);
                    }
                    else
                    {
                        // 记录过的物体，但是当前状态已经是Normal了，就不恢复了
                        if (!robj.IsNormal)
                        {
                            // 将有记录的物体设置为记录的状态
                            owner.Utils.SetObjectState(originalState, robj);
                        }
                    }
                }
                m_FocusObjectsStates.Clear();
            }
        }

        /// <summary>
        /// 在Process Save/Cancel 的时候，如果 在Focus状态下，先恢复原样再退出
        /// </summary>
        /// <summary>Save/Cancel 前调用：若处于 Focus 状态先恢复原状再退出，保证退出编辑后文档显示正确。</summary>
        public void BeforeProcessEnding()
        {
            RecoverRecordingState();
        }
    }
}
