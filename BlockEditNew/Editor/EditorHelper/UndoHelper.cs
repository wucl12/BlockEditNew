/*
 * 文件：BlockEditNew/Editor/EditorHelper/UndoHelper.cs
 * 职责：集中管理编辑事务的 Undo 记录边界——打开/结束保存用的 Undo、删除编辑期间产生的 Undo，以及 Rhino 未正常结束 Undo 时的兜底。
 * 全局位置：BlockProcess/GroupProcess 在打开（RecordOpenUndoSerialNumber）、保存（RecordUndoAtSaving / IncreaseUndoNumber / DeleteInEditUndos）时使用；Init/NextState/Focus/Add/Remove 等 helper 用 RecordUndoGeneral 包裹单次操作；RecoverHelper 与 Process_Base.EnsureQuit 调用 ActiveUndo。
 * 关键概念：PreviousNumber_OpenOrSave 是进入编辑时或保存时的 Undo 序号，DeleteInEditUndos 用它清除区间内记录；CannotEndUndo 标记 Rhino 拒绝结束 Undo 的异常；RecordUndoGeneral / RecordUndoAtSaving 都靠 using 与 Dispose 成对。
 * 注意事项：序号语义是刻意设计的，改动保存逻辑必须回归 Undo/Redo；ActiveUndo 依赖 Rhino 主线程 Idle，不保证立即结束；静态字段意味着同一时刻只支持一个编辑事务。
 */
using System;
using Rhino;
using Rhino.UI;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 编辑事务 Undo 边界的工具集：以 RhinoDoc 的 Undo 序号为锚点，把整个编辑过程折叠成可整体撤销/重做的历史区间。
    /// </summary>
    /// <remarks>纯静态类但持有进程级状态，与 ProcessStack 的单例模型一致：同一时刻只支持一个文档的编辑事务。</remarks>
    static class UndoHelper 
    {
        /// <summary>
        /// 保存阶段的 Undo 记录块：构造时 BeginUndoRecord，Dispose 时 EndUndoRecord，并把锚点序号更新为本次记录号。
        /// </summary>
        /// <remarks>结束失败会置位 CannotEndUndo，留给 ActiveUndo 在 Idle 时补结束；必须用 using 保证 Dispose。</remarks>
        public class RecordUndoAtSaving : IDisposable
        {
            /// <summary>记录所在的文档。</summary>
            readonly RhinoDoc m_Doc;
            /// <summary>在 doc 上以 name 打开一条 Undo 记录，并把它记忆为当前锚点序号。</summary>
            public RecordUndoAtSaving(string name, RhinoDoc doc)
            {
                m_Doc = doc; 
                PreviousNumber_OpenOrSave = doc.BeginUndoRecord(name);
            }
            /// <summary>结束本次 Undo 记录；失败时置位 CannotEndUndo 并打印调试信息。</summary>
            public void Dispose()
            {
                CannotEndUndo = !m_Doc.EndUndoRecord(PreviousNumber_OpenOrSave);
                if (CannotEndUndo)
                {
                    string message = $"!!!Debug BlockEdit Cannot End Current Undo = {PreviousNumber_OpenOrSave}";
                    RhinoApp.WriteLine(message);
                }
            }
        }
        /// <summary>通用的一次性 Undo 记录块：用 using 作用域包裹一次编辑操作，Dispose 时结束记录。</summary>
        public class RecordUndoGeneral : IDisposable
        {
            /// <summary>记录所在的文档。</summary>
            readonly RhinoDoc m_Doc;
            /// <summary>BeginUndoRecord 返回的记录号，Dispose 时用它结束记录。</summary>
            readonly uint number;
            /// <summary>在 doc 上以 name 打开一条 Undo 记录。</summary>
            public RecordUndoGeneral(string name, RhinoDoc doc)
            {
                m_Doc = doc;
                number = doc.BeginUndoRecord(name);
            }
            /// <summary>结束本次 Undo 记录（忽略返回值，不做兜底）。</summary>
            public void Dispose()
            {
                m_Doc.EndUndoRecord(number);
            }
        }

        /// <summary>当前锚定的 Undo 序号：进入编辑时记录、保存时更新，删除编辑期间记录时作为下界。</summary>
        static uint PreviousNumber_OpenOrSave { get; set; }
        /// <summary>
        /// 记录进入编辑处的 Undo 序号，作为「编辑期间产生的记录」的下界。由 BlockProcess/GroupProcess 在 Init 时调用。
        /// </summary>
        public static void RecordOpenUndoSerialNumber(uint number)
        {
            PreviousNumber_OpenOrSave = number;
        }
        /// <summary>
        /// 为了将NestBLock的内容
        /// </summary>
        /// <summary>保存结束后把锚点序号 +1，跳过保存自身产生的那条 Undo 记录，避免嵌套退出时误删父级的保存记录。</summary>
        public static void IncreaseUndoNumber()
        {
            PreviousNumber_OpenOrSave++;
        }
        /// <summary>
        /// 这里有一个已知BUG。Nest 编辑Block时，删除无法删掉打开Nest之前的Parent中的Undo，见下图，退出ProcessC时，无法删掉ProcessA，因为要保留B的save的undo
        /// </summary>
        /// <summary>
        /// 清除从 PreviousNumber_OpenOrSave 起、编辑期间产生的所有 Undo 记录（保留作为锚点的记录本身），把一次编辑折叠成可整体撤销的历史区间。
        /// </summary>
        /// <remarks>已知限制见方法内示意图：嵌套编辑退出内层时，无法删除父层中早于锚点的记录。</remarks>
        public static void DeleteInEditUndos(RhinoDoc doc)
        {
            /*
             * O                                         +
             * |             O             +             |
             * |  process A  |  process B  |  process C  |
             * |             |             |             |
             * |             ———————————————             |
             * —————————--——————————————————————————————--
             */
            doc.ClearUndoRecords(PreviousNumber_OpenOrSave, true);
        }
        /// <summary>标记 Rhino 拒绝结束当前 Undo 记录，需要在 Idle 时再尝试结束。</summary>
        static bool CannotEndUndo = false;
        /// <summary>
        /// 在自定义 Undo 回调里修改文档时，临时关闭 Undo 录制，避免这些修改又生成一条新的 Undo 记录。
        /// </summary>
        /// <remarks>必须在调用结束后恢复原值；否则会影响用户后续编辑的撤销历史。</remarks>
        public static void WithoutUndoRecording(RhinoDoc doc, Action action)
        {
            bool enabled = doc.UndoRecordingEnabled;
            doc.UndoRecordingEnabled = false;
            try
            {
                action();
            }
            finally
            {
                doc.UndoRecordingEnabled = enabled;
            }
        }

        /// <summary>
        /// 处理 Rhino 未正常结束 Undo 的情况：若存在未结束记录则手动 EndUndoRecord。
        /// now 为 true 时立即执行，否则挂到 RhinoApp.Idle 上等主线程空闲再结束。
        /// </summary>
        /// <remarks>由 Process_Base.Init/EnsureQuit 与 RecoverHelper 调用；EndUndoRecord 只能在 Rhino 主线程执行。</remarks>
        public static void ActiveUndo(RhinoDoc doc, bool now = false)
        {
            void ActiveUndoIdle(object sender, EventArgs args)
            {
                RhinoApp.Idle -= ActiveUndoIdle;
                if (doc.UndoRecordingIsActive)
                {
                    bool endUndo = doc.EndUndoRecord(doc.CurrentUndoRecordSerialNumber);
                    if (endUndo) CannotEndUndo = false;
#if DEBUG
                    string message = string.Format("Debug: BlockEdit Manually End Undo {0}", endUndo ? "Success" : "Fail");
                    RhinoApp.WriteLine(message);
                    Dialogs.ShowMessage(message, "Undo Ending Message");
#endif
                }
                else
                {
                    CannotEndUndo = false;
                }
            }
            if (CannotEndUndo || doc.UndoRecordingIsActive)
            {
                if (now)
                {
                    ActiveUndoIdle(null, EventArgs.Empty);
                }
                else
                {
                    RhinoApp.Idle -= ActiveUndoIdle;
                    RhinoApp.Idle += ActiveUndoIdle;
                }
            }
        }
    }
}
