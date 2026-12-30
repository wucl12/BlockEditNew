/*
 * 文件：BlockEditNew/Commands/EditorCommands/BlockFocusCommand.cs
 * 职责：编辑态「Focus」按钮，也兼作全局的 Focus/Unfocus（等效 Rhino 的 Isolate/Unisolate）：只显示被关注的物体，隐藏其余物体。
 * 全局位置：有编辑进程时转发给 Process_Base.ObjectsFocus（FocusHelper）.Focus(selectedObjs)；没有编辑进程时命令自带一套全局实现，直接在文档层面改显示状态、记录原状态并注册 Undo 事件。
 * 关键概念：ObjectState（Locked/Normal/Hidden）、m_FocusObjectsStates（命令单例上，记录首次 Focus 前每个物体的状态）、FocusUndoTag + RhinoDoc.AddCustomUndoEvent（Undo 时恢复记录并清空 redo）、UndoHelper.RecordUndoGeneral。
 * 注意事项：全局分支与 FocusHelper 的逻辑高度重复但语义不同——全局分支不剔除 OutsideObjects，也不调用 OutsideObjectsHelper.ApplyOutsideObjectState；两处的 FocusUndoTag/Undo 回调必须与各自的 Undo 记录成对，改动时都要回归 Undo/Redo；m_FocusObjectsStates 是单例字段，跨多次命令执行持续存在。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 物体聚焦命令：编辑中由 FocusHelper 承担，编辑外则由本类直接实现全局 Focus/Unfocus。
    /// </summary>
    /// <remarks>
    /// 这里的「全局」分支是命令内部的一套独立实现，与 Editor/EditorHelper/FocusHelper.cs 中的代码重复，修改任一处都应同步另一半。
    /// </remarks>
    [CommandStyle(Style.NotUndoable)]
    public class BlockFocusCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例；m_FocusObjectsStates 的生命周期也挂在该单例上。
        /// </summary>
        public BlockFocusCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("c1c0f4f1-d941-4932-b5e6-4d2bb62f582b");
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值，也是全局 Focus 状态记录的宿主。
        /// </summary>
        public static BlockFocusCommand Instance { get; private set; }

        /// <summary>
        /// 命令的外部名称，用户宏与按钮按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "BlockFocus";
        /// <summary>
        /// 第一次Focus时，记录物体的状态
        /// </summary>
        readonly Dictionary<Guid, ObjectState> m_FocusObjectsStates = new Dictionary<Guid, ObjectState>();
        /// <summary>
        /// 命令入口：根据是否存在编辑进程分成两条路径——编辑中交给 FocusHelper，编辑外执行本类的全局 Focus/Unfocus。
        /// </summary>
        /// <remarks>
        /// 编辑中：selectedObjs 先被 FocusHelper 剔除 OutsideObjects，再对可保存物体记录原状态并只显示选中项。
        /// 编辑外：选中非空时记录所有物体原状态、选中项设 Normal、其余设 Hidden（并注册 Focus 的 Undo 事件）；
        /// 选中为空且存在历史记录时按记录恢复（注册 Unfocus 的 Undo 事件）并清空记录；两者都不满足时只打印提示。
        /// 副作用：Usage.Mark 记一次统计、开 Undo 记录、改变文档物体的显示/锁定状态，最后 doc.Views.Redraw()。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.BlockFocusCommand);
            HashSet<Guid> selectedObjs = doc.Objects.GetSelectedObjects(true, false).Select(x => x.Id).ToHashSet();
            Process_Base process = ProcessStack.CurrentProcess;
            if (process != null)
            {
                process.ObjectsFocus.Focus(selectedObjs);
            }
            else
            {
                // 等效于Isolate/Unisolate
                var allObj = doc.Objects.GetObjectList(new ObjectEnumeratorSettings()
                {
                    HiddenObjects = true,
                    LockedObjects = true,
                    NormalObjects = true,
                    DeletedObjects = false,
                    IncludeLights = true,
                    IncludeGrips = false,
                    ReferenceObjects = true,//包含WorkSession
                });
                if (selectedObjs != null && selectedObjs.Count > 0)
                {
                    // 这是 Focus 的时候
                    // 关注其中几个物体，并隐藏其他所有物体
                    using (new UndoHelper.RecordUndoGeneral("Focus Global", doc))
                    {
                        FocusUndoTag focusUndo = new FocusUndoTag(m_FocusObjectsStates);
                        doc.AddCustomUndoEvent($"Focus Global", Undo, focusUndo);
                        foreach (var rObj in allObj)
                        {
                            if (!m_FocusObjectsStates.ContainsKey(rObj.Id))
                            {
                                // 不在记录的 Lock或者Hidden 物体，进行记录
                                m_FocusObjectsStates[rObj.Id] = GetObjectState(rObj);
                            }

                            if (selectedObjs.Contains(rObj.Id))
                            {
                                SetObjectState(doc, ObjectState.Normal, rObj);
                            }
                            else
                            {
                                SetObjectState(doc, ObjectState.Hidden, rObj);
                            }
                        }
                    }
                    RhinoApp.WriteLine($"BlockFocus: Focused on {selectedObjs.Count} objects and hide {m_FocusObjectsStates.Count} objects.");
                }
                else
                {
                    // 取消Focus
                    if (m_FocusObjectsStates.Count > 0)
                    {
                        using (new UndoHelper.RecordUndoGeneral("Unfocus Global", doc))
                        {
                            FocusUndoTag focusUndo = new FocusUndoTag(m_FocusObjectsStates);
                            doc.AddCustomUndoEvent($"Unfocus Global", Undo, focusUndo);
                            foreach (RhinoObject robj in allObj)
                            {
                                // 将 没有记录的物体设置为 Normal 状态
                                if (!m_FocusObjectsStates.TryGetValue(robj.Id, out ObjectState originalState))
                                {
                                    SetObjectState(doc, ObjectState.Normal, robj);
                                }
                                else
                                {
                                    // 记录过的物体，但是当前状态已经是Normal了，就不恢复了
                                    if (!robj.IsNormal)
                                    {
                                        // 将有记录的物体设置为记录的状态
                                        SetObjectState(doc, originalState, robj);
                                    }
                                }
                            }
                        }

                        RhinoApp.WriteLine($"Recovered {m_FocusObjectsStates.Count} objects state to original.");
                        m_FocusObjectsStates.Clear();
                    }
                    else
                    {

                        RhinoApp.WriteLine("BlockFocus: No focus record before and nothing happened.");
                    }
                }
            }
            doc.Views.Redraw();
            return Result.Success;
        }

        /// <summary>
        /// 自定义 Undo 事件携带的快照：保存执行聚焦前的 Guid -> ObjectState 记录，撤销时据此还原 m_FocusObjectsStates。
        /// </summary>
        /// <remarks>
        /// 只在堆外传递数据，不持有文档引用；与 Undo 回调的 args.Tag 配套使用。
        /// </remarks>
        readonly struct FocusUndoTag
        {
            /// <summary>
            /// 聚焦前各物体的状态快照，为避免后续字典被修改而复制成数组。
            /// </summary>
            public KeyValuePair<Guid, ObjectState>[] StatesBackup { get; }
            /// <summary>
            /// 由当前状态字典生成不可变快照，供 Undo 回调还原记录。
            /// </summary>
            public FocusUndoTag(Dictionary<Guid, ObjectState> states)
            {
                StatesBackup = states.ToArray();
            }

        }
        /// <summary>
        /// 全局 Focus 的自定义 Undo 回调：把 m_FocusObjectsStates 还原到该次操作前的快照。
        /// </summary>
        /// <remarks>
        /// 副作用：清空当前记录再按快照重填；顺带 ClearRedoRecords，撤销后不允许重做这次聚焦。
        /// </remarks>
        public void Undo(object obj, CustomUndoEventArgs args)
        {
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
        /// 把 RhinoObject 的当前显示状态归类为 ObjectState，供聚焦前记录使用。
        /// </summary>
        /// <remarks>优先级为 Locked > Hidden > Normal；锁定且隐藏的物体按 Locked 记录，恢复时 SetObjectState 会同时处理。</remarks>
        static ObjectState GetObjectState(RhinoObject obj)
        {
            if (obj.IsLocked) return ObjectState.Locked;
            if (obj.IsHidden) return ObjectState.Hidden;
            return ObjectState.Normal;
        }

        /// <summary>
        /// 把 RhinoObject 置为指定的 ObjectState，必要时先解锁/显示，用后立即 Dispose 临时 ObjRef。
        /// </summary>
        /// <remarks>
        /// 副作用：直接改动文档物体的隐藏与锁定状态（不开 Undo，Undo 由调用方负责）；状态已满足时直接返回，避免冗余提交。
        /// </remarks>
        static void SetObjectState(RhinoDoc doc, ObjectState state, RhinoObject obj)
        {
            if (state == ObjectState.Locked)
            {
                if (obj.IsLocked) return;
                ObjRef objRef = new ObjRef(obj);
                if (obj.IsHidden) doc.Objects.Show(objRef, true);
                doc.Objects.Lock(objRef, true);
                objRef.Dispose();
            }
            else if (state == ObjectState.Hidden)
            {
                if (obj.IsHidden) return;
                ObjRef objRef = new ObjRef(obj);
                if (obj.IsLocked) doc.Objects.Unlock(objRef, true);
                doc.Objects.Hide(objRef, true);
                objRef.Dispose();
            }
            else if (state == ObjectState.Normal)
            {
                if (obj.IsNormal) return;
                ObjRef objRef = new ObjRef(obj);
                if (obj.IsLocked) doc.Objects.Unlock(objRef, true);
                doc.Objects.Show(objRef, true);
                objRef.Dispose();
            }
        }
    }
}
