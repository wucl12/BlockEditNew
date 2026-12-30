/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/LinkedBlock_ShellExecuteForm.cs
 * 职责：一个只显示提示文字的模态 Eto 对话框，在外部 Rhino 进程编辑链接图块期间阻塞主界面，进程退出后自动关闭。
 * 全局位置：仅由 EditLinkedBlockHelper.EditInNewInstanceOfRhinoWindows 调用；不涉及 ProcessStack 与 EditInfo，属于纯 UI 等待器。
 * 关键概念：外部 Process 的 Exited 事件经 Application.Instance.AsyncInvoke 回到 UI 线程关闭对话框；CanClose 与 Closing 处理器共同阻止用户提前关闭。
 * 注意事项：若进程在 EnableRaisingEvents 生效前就已退出，Exited 不会触发，对话框不会自动关闭（进程已退出时 Closing 仍允许用户手动关闭）；文案来自 Rhino 的 Localization.LocalizeString（编号 65、66），不是项目的 Localize。
 */
using Eto.Drawing;
using Eto.Forms;
using Rhino.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// “等待外部 Rhino 关闭”的模态等待框：把外部进程的生命周期映射为对话框的生命周期，
    /// 进程存活时用户无法关闭，进程退出后自动关闭。
    /// </summary>
    /// <remarks>
    /// 生命周期极短：构造后立即 ShowModal，随后在 finally 中 Dispose；所有成员只在 UI 线程访问。
    /// </remarks>
    class LinkedBlock_ShellExecuteForm : Dialog
    {
        /// <summary>正在被等待的外部 Rhino 进程。</summary>
        private System.Diagnostics.Process Process { get; set; }
        /// <summary>是否允许关闭；只有进程已退出时才会被置为 true。</summary>
        private bool CanClose { get; set; }
        /// <summary>对话框的根布局容器（字段名拼写保持原样）。</summary>
        private TableLayout MainLaout { get; set; }
        /// <summary>提示文字标签。</summary>
        private Label MessageLabel { get; set; }
        /// <summary>
        /// 以 Rhino 主窗口为父窗口显示模态等待框；无论正常结束还是抛异常，都在 finally 中 Dispose 实例。
        /// </summary>
        /// <param name="process">已启动、正在编辑外部文件的 Rhino 进程。</param>
        public static void ShowForm(System.Diagnostics.Process process)
        {
            LinkedBlock_ShellExecuteForm shellExecuteForm = new LinkedBlock_ShellExecuteForm(process);
            try
            {
                shellExecuteForm.ShowModal(RhinoEtoApp.MainWindow);
            }
            finally
            {
                shellExecuteForm?.Dispose();
            }
        }
        /// <summary>
        /// 组装界面并订阅外部进程的 Exited 事件；进程退出时通过 AsyncInvoke 回到 UI 线程关闭自身。
        /// </summary>
        /// <param name="process">被等待的进程，会为其启用 Exited 事件。</param>
        /// <remarks>
        /// 若进程在订阅之前就已退出，Exited 不会触发，对话框将不会自动关闭；此时 Process.HasExited 已为 true，用户仍可手动关闭。
        /// </remarks>
        private LinkedBlock_ShellExecuteForm(System.Diagnostics.Process process)
        {
            Process = process;
            InitializeComponent();
            Closing += ShellExecuteFormClosing;
            process.EnableRaisingEvents = true;
            process.Exited += delegate
            {
                Application.Instance.AsyncInvoke(CloseDialog);
            };
        }
        /// <summary>
        /// 拦截关闭：只要进程仍在运行且尚未标记 CanClose，就取消关闭请求，防止用户在外部编辑完成前关掉等待框。
        /// </summary>
        private void ShellExecuteFormClosing(object sender, CancelEventArgs e)
        {
            if (!CanClose && (Process == null || !Process.HasExited))
            {
                e.Cancel = true;
            }
        }
        /// <summary>
        /// 创建控件：设置标题、禁用缩放、把提示标签放进带内边距的 TableLayout。
        /// </summary>
        /// <remarks>
        /// 文案使用 Rhino 的 Localization.LocalizeString（以本窗体为上下文，编号 65 与 66）。
        /// </remarks>
        private void InitializeComponent()
        {
            Title = Localization.LocalizeString("Editing Linked Block", this, 65);
            Resizable = false;
            ShowInTaskbar = false;

            MessageLabel = new Label
            {
                Text = Localization.LocalizeString("Waiting for the instance of Rhino which is editing the linked block to close.", this, 66)
            };
            TableLayout val = new TableLayout
            {
                Padding = new Padding(20, 40),
                Spacing = new Size(5, 5)
            };
            val.Rows.Add(new TableRow(new TableCell[1] { MessageLabel }));
            MainLaout = val;
            Content = MainLaout;
        }
        /// <summary>
        /// 由进程 Exited 事件异步触发：先置 CanClose 再调用 Close，从而绕过 Closing 中的取消逻辑。
        /// </summary>
        private void CloseDialog()
        {
            CanClose = true;
            Close();
        }
    }
}
