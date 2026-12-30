/*
 * 文件：BlockEditNew/Helper/AttentionRaiser.cs
 * 职责：保存服务器下发的一条通知（消息 + 可选 URL），在菜单上点亮“有消息”按钮，并负责按用户点击弹窗、必要时打开网址。
 * 全局位置：上游是 Helper/UpdateCheck/UpdateChecker.cs 读取公开静态 JSON 后调用 RecordMessage；下游是 UI/Menu/ButtonPainter 依据 HasAttention 画 AttentionButton、ButtonControl 在点击该按钮时调用 Raise。
 * 关键概念：attentionIds（按消息内容 MD5 去重，保证同一条消息每个 Rhino 会话只提醒一次）、HasAttention（供 UI 查询是否有未读消息）、m_Message/m_Url（待展示内容）。
 * 注意事项：全部为静态状态，随 Rhino 会话存活，不写盘也不参与崩溃恢复；去重键只取消息正文而不含 URL；Raise 结束后立即清空消息与 HasAttention，UI 需自行重绘。
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Rhino.UI;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 通知收集与弹出器：接收 UpdateChecker 从公开静态清单拿到的一条提醒，缓存并在菜单按钮上做出提示，用户点击时再用 Rhino 对话框（或浏览器）呈现。
    /// 同一 Rhino 会话内按消息正文去重，避免重复打扰。
    /// </summary>
    static class AttentionRaiser
    {
        /// <summary>已提醒过的消息指纹集合（消息正文的 MD5），用于同一会话内去重。</summary>
        readonly static HashSet<Guid> attentionIds = new HashSet<Guid>();
        /// <summary>是否存在尚未展示给用户的通知；ButtonPainter 用它决定是否点亮 AttentionButton，Raise 后复位为 false。</summary>
        public static bool HasAttention { get; private set; } = false;

        /// <summary>待展示的通知正文（已 Trim）；仅在 HasAttention 为 true 期间有效。</summary>
        static string m_Message;
        /// <summary>待展示通知附带的网址；为空时只弹纯文本提示，非空时提供“确定即打开”的交互。</summary>
        static string m_Url;

        /// <summary>
        /// 接收并缓存一条通知，同时点亮菜单上的提醒按钮。
        /// 同一 Rhino 会话内对相同正文只接受一次：去重命中或消息为空时直接返回，不改变任何状态。
        /// </summary>
        /// <param name="message">通知正文；空白字符串会被忽略。</param>
        /// <param name="url">可选网址，由用户点击按钮后决定是否打开。</param>
        /// <remarks>
        /// 副作用：写入 m_Message/m_Url 与 HasAttention，并使按钮布局失效后重绘整个视口。
        /// 本方法只改静态状态与重绘请求，真正的弹窗推迟到 Raise。
        /// </remarks>
        public static void RecordMessage(string message, string url)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            Guid id = GetID(message);
            if (attentionIds.Contains(id)) return;
            attentionIds.Add(id);
            m_Message = message.Trim();
            m_Url = url.Trim();
            HasAttention = true;
            // RecordMessage 由 UpdateChecker 的后台检查线程调用，而 InEditUI 是 DisplayConduit、Redraw 也要求
            // 在 UI 线程执行；这里统一切回主线程，避免在后台线程构造/操作 UI。
            Rhino.RhinoApp.InvokeOnUiThread(new Action(RefreshUI));
        }

        /// <summary>
        /// 在 UI 线程刷新通知按钮：无编辑层时只置状态，等下一次进入编辑时由 Layout 读取 HasAttention。
        /// </summary>
        static void RefreshUI()
        {
            // - AttentionRaiser.RecordMessage 改经 RhinoApp.InvokeOnUiThread 回 UI 线程刷新
            // - 无编辑层时只置通知状态，进入编辑时由 Layout 点亮通知按钮
            // - 验证：后台通知不再构造 InEditUI；编辑中通知可点亮；
            if (!Editor.Stacks.ProcessStack.IsNotEmpty) return;
            UI.InEditUI.Instance.Buttons.Painter.ExpireLayout();
            UI.InEditUI.Instance.RedrawAll();
        }

        /// <summary>
        /// 实际向用户呈现通知：有 URL 时弹“确定/取消”对话框并在确定后打开浏览器，无 URL 时弹只读信息框。
        /// 由 ButtonControl 在用户点击提醒按钮时调用；展示后清空消息并复位 HasAttention。
        /// </summary>
        public static void Raise()
        {
            if (string.IsNullOrEmpty(m_Url))
            {
                RaiseWithoutURL(m_Message);
            }
            else
            {
                RaiseWithURL(m_Message, m_Url);
            }
            m_Message = null;
            m_Url = null;
            HasAttention = false;
        }
        /// <summary>无网址通知的展示路径：用只读编辑框显示正文，避免用户误改。</summary>
        static void RaiseWithoutURL(string message)
        {
            Dialogs.ShowEditBox(Localize.Attention, Localize.AttentionWillOnlyShowThreeTimes, message, true, out string _);
        }
        /// <summary>带网址通知的展示路径：正文与链接一起显示，用户点“确定”后用默认浏览器打开该 URL。</summary>
        /// <remarks>副作用：可能启动外部进程（Process.Start）；只允许 https 绝对地址，src 由 UpdateChecker 从公开 JSON 中过滤。</remarks>
        static void RaiseWithURL(string message, string url)
        {
            ShowMessageResult re = Dialogs.ShowMessage(message + Environment.NewLine + Environment.NewLine + Localize.ClickOKToOpenURL + Environment.NewLine + url, Localize.AttentionWillOnlyShowThreeTimes, ShowMessageButton.OKCancel, ShowMessageIcon.Information);
            if(re == ShowMessageResult.OK && IsHttpsUrl(url))
            {
                Process.Start(url);
            }
        }
        /// <summary>只允许用系统默认浏览器打开 https 绝对地址，避免 file:// 等本地协议。</summary>
        static bool IsHttpsUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            return Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps;
        }
        /// <summary>把消息正文的 UTF-8 字节做 MD5，并直接解释为 Guid 作为去重指纹；不同正文等价于不同指纹。</summary>
        static Guid GetID(string message)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hashBytes = md5.ComputeHash(Encoding.UTF8.GetBytes(message));
                return new Guid(hashBytes);
            }
        }
    }
}