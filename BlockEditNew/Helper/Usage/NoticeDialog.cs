/*
 * 文件：BlockEditNew/Helper/Usage/NoticeDialog.cs
 * 职责：首次运行或协议版本变化时的 Eto 同意对话框：短标题 + 可滚动完整说明 + 同意/不同意按钮 + 关闭前确认。
 * 全局位置：UsageBootstrap.OnRhinoIdle（Rhino 首次空闲）调用；返回 true 表示同意，false 表示用户选择不同意。
 * 关键概念：文案取自 PluginStats.PluginStatsAgreement（NotificationZh/En、TextZh/En），界面标签来自 Localize；以 Rhino.UI.RhinoEtoApp.MainWindow 为父窗口。
 * 注意事项：按钮等宽、不设默认按钮；直接关闭窗口会弹出确认，确认后视为同意并关闭，取消则保持窗口打开；同意前由调用方保证不发起任何网络请求。
 */
using System.ComponentModel;
using Eto.Drawing;
using Eto.Forms;
using PluginStats;
using Rhino.UI;

namespace BlockEditNew.Helper
{
    /// <summary>PluginStats 首次使用通知与关闭确认。</summary>
    static class NoticeDialog
    {
        /// <summary>显示同意窗口。返回 true 表示用户明确同意（点击同意按钮或在关闭确认中选择同意）。</summary>
        public static bool Show()
        {
            bool english = Localize.RunningInEnglish;
            var dialog = new Dialog<bool>();
            dialog.Title = Localize.UsageNoticeTitle;
            dialog.Resizable = true;
            dialog.Padding = new Padding(12);
            dialog.MinimumSize = new Size(600, 460);
            dialog.ClientSize = new Size(720, 560);
            var notification = new Label
            {
                Text = english ? PluginStatsAgreement.NotificationEn : PluginStatsAgreement.NotificationZh,
                Wrap = WrapMode.Word,
            };
            var fullText = new TextArea
            {
                Text = english ? PluginStatsAgreement.TextEn : PluginStatsAgreement.TextZh,
                ReadOnly = true,
                Wrap = true,
                Height = 360,
            };
            bool explicitChoice = false;
            bool confirmingClose = false;
            dialog.Closing += delegate(object sender, CancelEventArgs e)
            {
                if (explicitChoice) return;
                e.Cancel = true;
                if (confirmingClose) return;
                confirmingClose = true;
                Application.Instance.AsyncInvoke(delegate
                {
                    bool confirmed = ConfirmClose();
                    confirmingClose = false;
                    if (!confirmed) return;
                    explicitChoice = true;
                    dialog.Close(true);
                });
            };
            var agreeButton = new Button { Text = Localize.UsageNoticeAgree };
            agreeButton.Click += delegate
            {
                explicitChoice = true;
                dialog.Close(true);
            };
            var declineButton = new Button { Text = Localize.UsageNoticeDecline };
            declineButton.Click += delegate
            {
                explicitChoice = true;
                dialog.Close(false);
            };
            var buttonLayout = new StackLayout(
                new StackLayoutItem(agreeButton, true),
                new StackLayoutItem(declineButton, true))
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
            };

            var layout = new DynamicLayout { Spacing = new Size(0, 8) };
            layout.Add(notification);
            layout.Add(fullText, true, true);
            layout.Add(buttonLayout, true, false);
            dialog.Content = layout;

            return dialog.ShowModal(RhinoEtoApp.MainWindow);
        }

        /// <summary>用户尝试直接关闭授权窗口时的二次确认；返回 true 表示确认关闭并视为同意。</summary>
        static bool ConfirmClose()
        {
            var dialog = new Dialog<bool>();
            dialog.Title = Localize.UsageNoticeCloseTitle;
            dialog.Resizable = true;
            dialog.Padding = new Padding(12);
            dialog.MinimumSize = new Size(480, 200);
            dialog.ClientSize = new Size(580, 240);
            var message = new Label
            {
                Text = Localize.UsageNoticeCloseMessage,
                Wrap = WrapMode.Word,
            };
            var cancelButton = new Button { Text = Localize.UsageNoticeCloseCancel };
            cancelButton.Click += delegate { dialog.Close(false); };
            var agreeButton = new Button { Text = Localize.UsageNoticeCloseAgree };
            agreeButton.Click += delegate { dialog.Close(true); };
            var buttonLayout = new StackLayout(
                new StackLayoutItem(cancelButton, true),
                new StackLayoutItem(agreeButton, true))
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
            };

            var layout = new DynamicLayout { Spacing = new Size(0, 8) };
            layout.Add(message, false, true);
            layout.Add(buttonLayout, true, false);
            dialog.Content = layout;

            return dialog.ShowModal(RhinoEtoApp.MainWindow);
        }
    }
}
