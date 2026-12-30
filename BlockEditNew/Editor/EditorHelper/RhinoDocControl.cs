/*
 * 文件：BlockEditNew/Editor/EditorHelper/RhinoDocControl.cs
 * 职责：监听 RhinoDoc.CloseDocument，在正在编辑的文档被关闭时强制 Cancel 当前编辑事务。
 * 全局位置：Process_Base.m_DocControl 持有；Init/InitFromCrash 调用 RegisterDocEvent，Save/Cancel 开头的 ClearAllEvent 调用 ClearDocEvent。它是「编辑事务收尾」的兜底路径。
 * 关键概念：用 RuntimeSerialNumber 确认关闭的正是本进程编辑的文档；ProcessStack.IsNotEmpty 表示确有编辑态。
 * 注意事项：只 Cancel 栈顶进程；正常 Save/Cancel 会先注销事件，因此该回调只在用户直接关闭文档时生效。方法内注释提到 Document 唤起顺序与栈顺序可能不一致，但当前实现只处理栈顶。
 */
using BlockEditNew.Editor.Stacks;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 编辑事务与文档生命周期的桥：文档被关闭时确保编辑态被取消，避免 ProcessStack 残留。
    /// </summary>
    /// <remarks>每个 Process_Base 一个实例；事件在 Init 注册，在 Save/Cancel 开始前注销。</remarks>
    class RhinoDocControl
    {
        /// <summary>所属编辑事务，用于比对文档序列号与读取 DebugName。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public RhinoDocControl(Process_Base owner)
        {
            m_Owner = owner;
        }

        /// <summary>订阅 RhinoDoc.CloseDocument（先 -= 再 +=，防止重复挂接）。</summary>
        public void RegisterDocEvent()
        {
            Rhino.RhinoDoc.CloseDocument -= RhinoDoc_CloseDocument;
            Rhino.RhinoDoc.CloseDocument += RhinoDoc_CloseDocument;
        }
        /// <summary>
        /// 关闭文档回调：若关闭的是本进程正在编辑的文档且编辑栈非空，打印警告并 Cancel 栈顶进程。
        /// </summary>
        private void RhinoDoc_CloseDocument(object sender, Rhino.DocumentEventArgs e)
        {
            // 同一个文档上可能叠了多层编辑（块中块/组中组）。CloseDocument 只触发一次，
            // 因此要循环取消属于该文档的每一层；只 Cancel 栈顶会留下仍引用已关闭文档的编辑态。
            int guard = ProcessStack.Count + 1;
            while (ProcessStack.IsNotEmpty && guard-- > 0)
            {
                Process_Base process = ProcessStack.CurrentProcess;
                if (process.Doc.RuntimeSerialNumber != e.DocumentSerialNumber)
                {
                    break;
                }

                int countBefore = ProcessStack.Count;
                Rhino.RhinoApp.WriteLine($"Warning while edit {process.DebugName}: The document being edited is closed. The edit session will be terminated.");
                process.Cancel();

                // Cancel 正常会出栈；若因为异常没有出栈，立即停止，避免死循环。
                if (ProcessStack.Count >= countBefore)
                {
                    Rhino.RhinoApp.WriteLine($"Debug: Cancel '{process.DebugName}' did not pop the process stack after document close.");
                    break;
                }
            }
        }
        /// <summary>注销关闭文档回调；在 Save/Cancel 开始时调用，避免收尾过程被重入。</summary>
        public void ClearDocEvent()
        {
            Rhino.RhinoDoc.CloseDocument -= RhinoDoc_CloseDocument;
        }
    }
}
