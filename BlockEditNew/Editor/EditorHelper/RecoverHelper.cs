/*
 * 文件：BlockEditNew/Editor/EditorHelper/RecoverHelper.cs
 * 职责：崩溃恢复——从文档中残留的 BlockEditUserData 读出编辑栈的各层，重建 BlockProcess/GroupProcess 并调用 InitFromCrash。
 * 全局位置：BlockEditNew_Plugin.ReadDocument 读到自定义 chunk 中的栈深度后调用 RecoverEditing(count)，用户手动执行的 BlockEditFromCrashCommand 用 RecoverEditing(-1)。它是「打开含未完成编辑的文件」路径的入口，之后交给 Process_Base.InitFromCrash 与 InEditUI 恢复界面。
 * 关键概念：ObjInfo_Stack 的下标即层级 StackIndex；IsBlockInstanceReference 用于重建图块层，IsGroupSourceObj 用于重建组层；processCount 为 -1 表示深度未知、不做数量校验。
 * 注意事项：恢复过程不修改原物体（InitFromCrash 只重建记账）；数据不完整或冲突时弹窗报错并 return，可能留下部分已恢复的层；开始时若仍有残留编辑栈会先 ClearAll。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.Groups;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.UI;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 崩溃恢复的协调器：扫描全文档的 UserData、按层还原编辑事务，并把结果接到 ProcessStack 与 InEditUI。
    /// </summary>
    /// <remarks>每次恢复针对一个 RhinoDoc；恢复过程会清空现有编辑栈，调用方需保证此时没有正在进行的编辑。</remarks>
    class RecoverHelper
    {
        /// <summary>单个物体在一层中的恢复素材：该层的 InEditInfo 与对应 RhinoObject。</summary>
        readonly struct ObjectRecoverInfo
        {
            /// <summary>该物体在所属层上的位标志。</summary>
            public InEditInfo EditInfo { get; }
            /// <summary>恢复时重新解析出的 RhinoObject（来自同一次文档遍历）。</summary>
            public RhinoObject Obj { get; }
            /// <summary>物体存在且该层确实带有记账时才算有效素材。</summary>
            public bool Valid => Obj != null && EditInfo != InEditInfo.None;
            /// <summary>打包一层素材。</summary>
            public ObjectRecoverInfo(InEditInfo editInfo, RhinoObject obj)
            {
                EditInfo = editInfo;
                Obj = obj;
            }
        }
        /// <summary>按 StackIndex 聚合的一层恢复信息：层类型、编辑空间以及属于该层的所有物体。</summary>
        class RecoverProcessInfo
        {
            /// <summary>该层在编辑栈中的下标，等于 ObjInfo_Stack 的索引。</summary>
            public int ProcessIndex { get; }
            /// <summary>属于该层、带有非 None 记账的物体。</summary>
            public List<ObjectRecoverInfo> AllObjects { get; } = new List<ObjectRecoverInfo>();
            /// <summary>该层是图块编辑还是组编辑，决定重建哪种 Process。</summary>
            public EditType EditType { get; }
            /// <summary>记录该层物体所在的 Rhino 空间（模型还是布局）。</summary>
            public ActiveSpace CurrentSpace { get; }
            /// <summary>打包一层的恢复信息。</summary>
            public RecoverProcessInfo(int processIndex, EditType editType, ActiveSpace space)
            {
                ProcessIndex = processIndex;
                EditType = editType;
                CurrentSpace = space;
            }
        }
        /// <summary>待恢复的目标文档。</summary>
        readonly RhinoDoc doc;
        /// <summary>绑定要恢复的文档。</summary>
        public RecoverHelper(RhinoDoc rhinoDoc)
        {
            doc = rhinoDoc;
        }
        /// <summary>
        /// 恢复入口：收集各层数据，逐层构造 BlockProcess/GroupProcess 并 InitFromCrash；全部成功后把预览 UI 接到最内层。
        /// </summary>
        /// <param name="processCount">WriteDocument 记录的层数；小于 0 表示深度未知（手动命令），不做数量校验。</param>
        /// <remarks>
        /// processCount 与实读层数不一致时只提示、不中止。图块层要求恰有一个实例引用且空间与记录一致；组层会新建空组再交入源物体。
        /// 副作用：清空已有 ProcessStack、改动组表、调用 UndoHelper.ActiveUndo(now:true) 收束 Undo 记录。
        /// </remarks>
        public void RecoverEditing(int processCount)
        {
            RecoverProcessInfo[] processInfos = GetProcessRecoverInfos();
            if (processInfos == null || processInfos.Length == 0)
            {
                ShowError("Recover Editing Error: RecoverEditing No Data.");
                return;// 可能手动运行 BlockEditFromCrashCommand ，实际上无数据。或者错误从 Paste 中调用了这个函数
            }
            if (processCount > 0 && processCount != processInfos.Length)
            {
                // 当 processCount < 0 时，可能从崩溃中恢复，不知道崩溃前有多少层，此时不检查数量。
                ShowError("Debug: ErrorAt Recover Block Editing, cannot finding enough object info to recover editing.");
            }
            // 先只读校验所有层：任何一层数据不完整都必须在 Push 之前返回。
            // 旧实现边校验边 Push，后面的层失败时，前面已恢复的层会留在 ProcessStack 里，形成无 UI 的半编辑态。
            if (!ValidateRecoverInfos(processInfos, out string validateError))
            {
                ShowError(validateError);
                return;
            }
            UndoHelper.ActiveUndo(doc, now: true);

            if (ProcessStack.IsNotEmpty)
            {
                ShowError("Debug: ErrorAt Recover Block Editing, the document to recovered has uncleared editing process.");
                ProcessStack.ClearAll();
            }
            for (int i = 0; i < processInfos.Length; i++)
            {
                RecoverProcessInfo recoverProcess = processInfos[i];
                Process_Base process;
                try
                {
                    if (recoverProcess.EditType == EditType.BlockEdit)
                    {
                        ObjectRecoverInfo blockInstance = recoverProcess.AllObjects.First(x => x.EditInfo.HasFlag(InEditInfo.IsBlockInstanceReference));
                        process = new BlockProcess(doc, (InstanceObject)blockInstance.Obj);
                    }
                    else
                    {
                        ObjectRecoverInfo[] groupObjects = recoverProcess.AllObjects.Where(x => x.EditInfo.HasFlag(InEditInfo.IsGroupSourceObj)).ToArray();
                        int newGroupIndex = doc.Groups.Add();
                        try
                        {
                            process = new GroupProcess(doc, newGroupIndex, groupObjects.Select(x => x.Obj).ToArray(), recoverProcess.CurrentSpace);
                        }
                        catch
                        {
                            // 构造失败时 GroupProcess 还没有对象负责清理新建的空组，先在这里删掉。
                            doc.Groups.Delete(newGroupIndex);
                            throw;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ProcessStack.AbortRecovery();
                    UndoHelper.ActiveUndo(doc);
                    ShowError("Recover Editing Error: Cannot create process.\n" + ex.Message);
                    return;
                }
                if (!process.InitFromCrash())
                {
                    // 失败层已自行 Pop；这里把此前成功恢复的层一并撤销，避免半编辑态。
                    ProcessStack.AbortRecovery();
                    UndoHelper.ActiveUndo(doc);
                    ShowError("Recover Editing Error: Cannot Init Process");
                    return;
                }
            }
            if(ProcessStack.IsNotEmpty)
            {
                InEditUI.Instance.LinkCurrentPreview(ProcessStack.CurrentProcess);
                InEditUI.Instance.UpdatePreivewBox();
                doc.Views.Redraw();
            }
        }

        /// <summary>
        /// 只读校验所有待恢复层：块层恰有一个可用的 InstanceObject 且空间一致，组层至少有一个组源物体。
        /// 必须在修改 ProcessStack / 组表之前调用，失败时文档与编辑栈都保持原样。
        /// </summary>
        bool ValidateRecoverInfos(RecoverProcessInfo[] processInfos, out string error)
        {
            for (int i = 0; i < processInfos.Length; i++)
            {
                RecoverProcessInfo recoverProcess = processInfos[i];
                if (recoverProcess.EditType == EditType.BlockEdit)
                {
                    ObjectRecoverInfo[] instances = recoverProcess.AllObjects
                        .Where(x => x.EditInfo.HasFlag(InEditInfo.IsBlockInstanceReference))
                        .ToArray();
                    if (instances.Length > 1)
                    {
                        error = $"Recover Editing Error: More than one in-edit block instace are found at stack {i}.";
                        return false;
                    }
                    if (instances.Length == 0)
                    {
                        error = $"Recover Editing Error: No in-edit block instace in stack {i}.";
                        return false;
                    }
                    if (!(instances[0].Obj is InstanceObject instance))
                    {
                        error = $"Recover Editing Error: In-edit block instace is not an InstanceObject at stack {i}.";
                        return false;
                    }
                    if (instance.Attributes.Space != recoverProcess.CurrentSpace)
                    {
                        error = $"Recover Editing Error: Active space is not corresponded at stack {i}.";
                        return false;
                    }
                }
                else
                {
                    if (!recoverProcess.AllObjects.Any(x => x.EditInfo.HasFlag(InEditInfo.IsGroupSourceObj)))
                    {
                        error = $"Recover Editing Error: No in-edit group objects in stack {i}.";
                        return false;
                    }
                }
            }
            error = null;
            return true;
        }
        /// <summary>同时输出到 Rhino 命令行与弹窗，提示恢复失败原因。</summary>
        void ShowError(string message)
        {
            RhinoApp.WriteLine(message);
            Rhino.UI.Dialogs.ShowMessage(message, "Recover Editing Error");
        }
        /// <summary>
        /// 遍历文档物体，按 ObjInfo_Stack 下标把所有带 ProcessType 的层收进字典，再展开成下标连续的数组。
        /// </summary>
        /// <returns>按下标连续的层数组；下标不连续说明数据损坏，返回 null；无任何数据返回空数组。</returns>
        RecoverProcessInfo[] GetProcessRecoverInfos()
        {
            Dictionary<int, RecoverProcessInfo> sorter = new Dictionary<int, RecoverProcessInfo>();
            foreach (RhinoObject obj in doc.Objects.GetObjectList(
                        new ObjectEnumeratorSettings()
                        {
                            IncludeGrips = false,
                            HiddenObjects = true,
                            IncludeLights = true,
                            LockedObjects = true,
                            DeletedObjects = false,
                            ReferenceObjects = true,//包含WorkSession
                        }))
            {
                if (obj.GetAllEditInfo(out ObjInfo info))
                {
                    if (info.ObjId != obj.Id)
                    {
#if DEBUG
                        RhinoApp.WriteLine("Debug: Found Previous Info Object");
#endif
                        continue;
                    }
                    for (int index = 0; index < info.InfoStack.Length; index++)
                    {
                        ObjInfo_Stack stack = info.InfoStack[index];
                        if (stack.ProcessType != EditType.None)
                        {
                            if (!sorter.TryGetValue(index, out RecoverProcessInfo processInfo))
                            {
                                processInfo = new RecoverProcessInfo(index, stack.ProcessType, obj.Attributes.Space);
                                sorter.Add(index, processInfo);
                            }
                            processInfo.AllObjects.Add(new ObjectRecoverInfo(stack.EditInfo, obj));
                        }
                    }
                }
            }
            if (sorter.Count == 0)
            {
                return Array.Empty<RecoverProcessInfo>();
            }
            RecoverProcessInfo[] processInfos = new RecoverProcessInfo[sorter.Count];

            for (int i = 0; i < sorter.Count; i++)
            {
                if (!sorter.TryGetValue(i, out RecoverProcessInfo processInfo))
                {
                    RhinoApp.WriteLine("Bug Error: Cannot recover block editing process, cannot find whole stack info");
                    return null;
                }
                processInfos[i] = processInfo;
            }
            return processInfos;
        }
    }
}
