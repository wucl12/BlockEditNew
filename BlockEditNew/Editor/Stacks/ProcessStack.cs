/*
 * 文件：BlockEditNew/Editor/Stacks/ProcessStack.cs
 * 职责：维护「当前打开了哪些编辑层」的全局静态栈，并在首个编辑层入栈 / 最后一层出栈时开关 ObjectWatcher 与 InEditUI。
 * 全局位置：Process_Base.Init / InitFromCrash 调用 Push 入栈，Save / Cancel 经 EnsureQuit 调用 Pop 出栈；UI、追踪、崩溃恢复、外部物体判定都通过 CurrentProcess / Count 感知当前层级。
 * 关键概念：栈底到栈顶即编辑嵌套层级；空栈表示未处于编辑态；CurrentProcessIndex = Count - 1（空栈为 -1）。
 * 注意事项：Push / Pop 必须成对，否则插件会卡在编辑态；栈是进程级静态状态，无同步锁，仅在 Rhino UI 主线程访问。
 */

using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Groups;
using BlockEditNew.UI;
using Rhino;

namespace BlockEditNew.Editor.Stacks
{
    /// <summary>
    /// 编辑事务栈。所有对「当前编辑层」的查询都从这里出发，并负责在首层入栈时启动
    /// ObjectWatcher / InEditUI、在最后一层出栈时关闭并清空它们。
    /// </summary>
    /// <remarks>
    /// 整个 Rhino 进程共享一份静态栈；Rhino 为单线程 UI 模型，故未做线程同步。
    /// </remarks>
    static class ProcessStack
    {
        /// <summary>下层在前、上层在后；只有栈顶进程处于可操作状态。</summary>
        static readonly List<Process_Base> stack = new List<Process_Base>();
        /// <summary>当前（最内层）编辑事务；未处于编辑态时为 null。</summary>
        public static Process_Base CurrentProcess => stack.Count > 0 ? stack[stack.Count - 1] : null;
        /// <summary>
        /// 栈顶下标，空栈时为 -1；等价于 Count - 1，也是 ObjInfo_Stack 中当前层的位置。
        /// </summary>
        public static int CurrentProcessIndex => stack.Count - 1;
        /// <summary>当前打开的编辑层数；0 表示未处于编辑态，也是 WriteDocument 是否写恢复 chunk 的依据。</summary>
        public static int Count => stack.Count;
        /// <summary>是否处于编辑态（栈非空）。</summary>
        public static bool IsNotEmpty => stack.Count > 0;

        /// <summary>取出栈中所有组编辑层，供需要一次性处理全部组的命令使用。</summary>
        public static GroupProcess[] AllGroupProcess => stack.Where(x => x is GroupProcess).Cast<GroupProcess>().ToArray();

        /// <summary>
        /// 收集当前栈中所有图块编辑层对应的 InstanceDefinition 索引，用于判断某个定义是否正被编辑
        /// （例如同名块显示模式与防止重复进入同一定义）。
        /// </summary>
        /// <returns>去重后的定义索引集合；栈中没有图块层时为空集。</returns>
        public static HashSet<int> GetInEditingDefinitionIndexes()
        {
            HashSet<int> indexes = new HashSet<int>();
            foreach (Process_Base process in stack)
            {
                if (process is BlockProcess blockEditProcess)
                {
                    indexes.Add(blockEditProcess.InstanceInfo.DefinitionIndex);
                }
            }
            return indexes;
        }
        /// <summary>首个编辑层入栈时启动物体记账监视与视口 UI 接管（DisplayConduit）。</summary>
        static void BeforeStackCreated()
        {
            ObjectWatcher.Instance.Enabled = true;
            InEditUI.Instance.Enabled = true;
            
        }
        /// <summary>最后一层出栈时收尾：注销 Esc 事件、停止记账监视、关闭并清空预览 UI。</summary>
        static void AfterStackCleared()
        {
            EscapeHelper.CleanEvent();
            ObjectWatcher.Instance.Enabled = false;
            InEditUI.Instance.Enabled = false;
            InEditUI.Instance.Clear();
            // 崩溃恢复失败走 AbortRecovery 时不会经过 EnsureQuit 的 LinkCurrentPreview(ParentProcess)，
            // 这里显式清空预览引用，避免 UI 关闭后仍持有已 Dispose 的 preview。
            InEditUI.Instance.LinkCurrentPreview(null);
        }
        /// <summary>把一层编辑事务压栈并返回其 StackIndex，同时输出入栈前的父进程（栈空时为 null）。</summary>
        /// <remarks>首次入栈会触发 BeforeStackCreated，务必与 Pop 成对使用。</remarks>
        public static int Push(Process_Base process, out Process_Base parentProcess)
        {
            if (Count == 0) BeforeStackCreated();
            parentProcess = CurrentProcess;
            int stackIndex = stack.Count;
            stack.Add(process);
            return stackIndex;
        }
        /// <summary>仅当 toPop 就是栈顶时才出栈；移除最后一层会触发 AfterStackCleared。</summary>
        /// <returns>成功出栈为 true；toPop 不是栈顶时返回 false 且不做任何改动。</returns>
        public static bool Pop(Process_Base toPop)
        {
            if (toPop == CurrentProcess)
            {
                stack.RemoveAt(stack.Count - 1);
                if (Count == 0) AfterStackCleared();
                return true;
            }
            return false;
        }

        /// <summary>
        /// 强制清空整个编辑栈：逐层 Cancel 后再清空列表，用于文档被关闭或恢复前发现残留编辑态等异常收尾。
        /// </summary>
        /// <remarks>Cancel 内部也会出栈，因此本方法的遍历与删除顺序是易错点（详见文件外的已知问题）。</remarks>
        public static void ClearAll()
        {
            // 从栈顶往下逐层 Cancel：Cancel 内部的 EnsureQuit 会调用 Pop，只有栈顶才能成功出栈。
            // 不能在 foreach 里 Cancel（Cancel 会改集合，枚举器会抛 InvalidOperationException，导致清理中途终止）。
            Process_Base[] snapshot = stack.ToArray();
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                Process_Base process = snapshot[i];
                try
                {
                    process.Cancel();
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"Debug ClearAll: Cancel '{process.DebugName}' Failed: {ex.Message}");
                }
                finally
                {
                    // Cancel 正常时已经 Pop；若失败或 Pop 被拒绝，这里兜底移除，保证不残留。
                    stack.Remove(process);
                }
            }
            stack.Clear();
            // 兜底：Cancel 全部失败时 Pop 没有触发 AfterStackCleared，这里保证 UI / 事件监听被关闭。
            AfterStackCleared();
        }

        /// <summary>
        /// 崩溃恢复中途失败时使用：从栈顶到底只做恢复专用清理（注销事件、删除恢复时新建的空组），
        /// 然后清空栈并关闭 UI / 监视器。不能调用 Cancel：恢复层的物体是模型里的真实物体，Cancel 会删除它们。
        /// </summary>
        public static void AbortRecovery()
        {
            Process_Base[] snapshot = stack.ToArray();
            if (snapshot.Length == 0) return;
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                try
                {
                    snapshot[i].CleanAfterRecoveryFailed();
                }
                catch (Exception ex)
                {
                    RhinoApp.WriteLine($"Debug AbortRecovery: Clean '{snapshot[i].DebugName}' Failed: {ex.Message}");
                }
            }
            stack.Clear();
            AfterStackCleared();
        }
    }
}
