/*
 * 文件：BlockEditNew/UI/Menu/ButtonControl.cs
 * 职责：编辑态菜单的按钮模型与交互总控：声明全部按钮（含二级菜单项），负责布局失效、鼠标按下/抬起命中与点击分派。
 * 全局位置：由 InEditUI 的构造函数创建，随 InEditUI 进程级单例一直存在；InEditUI 收到鼠标事件后转发给 CaptureMouseDown/CaptureMouseUp，绘制则交给 Painter；点击最终经 InEditUI.RunCommandWhileEditing 执行编辑态命令，或直接回调 InEditUI 的捐赠图片与 AttentionRaiser。
 * 关键概念：ButtonType（既是按钮标识，也是 Usage.Mark 的上传统计编号）、ButtonPositionType（一级 / 半宽 / 二级 / 禁用，决定按钮出现在哪一层菜单）、LayoutIndex（同级菜单的排序与布局顺序，-1 表示不参与排布）、currentClickedButton（本次点击按下的按钮）。
 * 注意事项：按钮的可见性与位置只在重新布局时更新，因此改动按钮状态的代码必须先让 Painter.ExpireLayout、由下一次绘制触发 Layout；PerformClick 会执行命令，而命令可能立刻结束本次编辑（此时 m_Owner 的预览已被清空）。
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using BlockEditNew.Commands.EditorCommands;
using BlockEditNew.Helper;
using BlockEditNew.UI.Elemets;
using Rhino.Display;
using Rhino.UI;

namespace BlockEditNew.UI.Menu
{
    /// <summary>
    /// 编辑态按钮菜单的控制器：持有全部 Button 实例，负责鼠标命中、按下状态与点击后的命令分派；
    /// 排版与绘制不在本类，交给 ButtonPainter。
    /// </summary>
    /// <remarks>
    /// 生命周期与 InEditUI 相同（进程级单例），按钮对象跨编辑层复用：每次 LinkCurrentPreview 都会 Reset，
    /// 位置、可见性与文案由下一次 Layout 依当前层与设置重新计算。
    /// </remarks>
    class ButtonControl
    {
        /// <summary>按钮文字的基础字号（未乘 DpiScale），各 ButtonText 的构造都以它为基准做微调。</summary>
        readonly static float m_ButtonsTextHeight = 11f;
        /// <summary>一级菜单右侧的圆形展开箭头：切换二级菜单显示，点击回调由 ButtonPainter 构造时挂到 ExpandButtonClicked。</summary>
        public ButtonExtend ExtendButton { get; } = new ButtonExtend(20, 1.5f);
        /// <summary>菜单顶部的模式标签（“编辑图块 / 嵌套块 / 编辑组 / 嵌套组”），只有它附带显示版本号；不响应点击。</summary>
        public ButtonText TagButton { get; } = new ButtonText(ButtonType.None, m_ButtonsTextHeight * 0.9f, 1, bold: true, textYOffset: -2, showVersion: true);
        /// <summary>名称按钮：显示当前预览名（长名可按设置截断），有改名时字色变 GreenYellow；点击执行 BlockChangeName。</summary>
        public ButtonText NameButton { get; } = new ButtonText(ButtonType.ClickName, m_ButtonsTextHeight, 2);
        /// <summary>外部物体显示模式按钮：按 ShowHideMode 循环切换隐藏 / 锁定 / 同名块显示，按钮文案随当前模式变化。</summary>
        public ButtonText ChangeLockHideButton { get; } = new ButtonText(ButtonType.ChangeLockHide, m_ButtonsTextHeight, 3);
        /// <summary>修改块原点按钮（组编辑下被禁用）；原点已改动时文案提示“保存后生效”并变绿。</summary>
        public ButtonText ChangeOriginalButton { get; } = new ButtonText(ButtonType.ChangeOrigin, m_ButtonsTextHeight, 4);
        /// <summary>唯一化按钮（组编辑下被禁用）：把本次编辑结果写成新定义而不是改回原定义；已置位时文案与颜色变化。</summary>
        public ButtonText UniqueButton { get; } = new ButtonText(ButtonType.Unique, m_ButtonsTextHeight, 5);
        /// <summary>把外部物体加入本层编辑（AddObject），可设为半宽按钮与 Remove 并排。</summary>
        public ButtonText AddObjectButton { get; } = new ButtonText(ButtonType.AddObject, m_ButtonsTextHeight, 6);
        /// <summary>把物体标记为本层移除（RemoveObject），保存时从定义 / 组中剔除。</summary>
        public ButtonText RemoveObjectButton { get; } = new ButtonText(ButtonType.RemoveObject, m_ButtonsTextHeight, 7);
        /// <summary>取消按钮：执行 BlockCancel，丢弃本层改动（组编辑下被禁用，因为组的“取消”即保存）。</summary>
        public ButtonText CancelButton { get; } = new ButtonText(ButtonType.CancelButton, m_ButtonsTextHeight, 8);
        /// <summary>保存按钮：执行 BlockSave，把本层改动写回图块定义或组并退出编辑。</summary>
        public ButtonText SaveButton { get; } = new ButtonText(ButtonType.SaveButton, m_ButtonsTextHeight, 9);
        /// <summary>二级菜单项：按块定义 CPlane 对齐文档（AlignCPlaneCommand）；组编辑下被禁用。</summary>
        public ButtonText AlignCplaneButton { get; } = new ButtonText(ButtonType.AlignCPlaneCommand, m_ButtonsTextHeight, 10)
        {
            ButtonPosition = ButtonPositionType.SecondLevel
        };
        /// <summary>二级菜单项：显示当前版本与最新版本信息，发现新版本时由 Painter 画红点；点击后按需打开项目介绍页。</summary>
        public ButtonText VersionButton { get; } = new ButtonText(ButtonType.ClickVersion, m_ButtonsTextHeight, 11)
        {
            ButtonPosition = ButtonPositionType.SecondLevel
        }; 
        /// <summary>二级菜单项：打开插件设置面板（BlockEditSettings）。</summary>
        public ButtonText SettingsButton { get; } = new ButtonText(ButtonType.ChangeSettings, m_ButtonsTextHeight, 12)
        {
            ButtonPosition = ButtonPositionType.SecondLevel
        };
        /// <summary>捐赠按钮：默认在二级菜单，点击后由 InEditUI.Donate 显示捐赠图片。</summary>
        public ButtonText DonateButton { get; } = new ButtonText(ButtonType.Donate, m_ButtonsTextHeight, 13);
        /// <summary>服务器通知按钮（LayoutIndex = -1，不参与布局排序）：默认 Visible=false，仅当 AttentionRaiser.HasAttention 时由 Layout 打开，点击触发 AttentionRaiser.Raise。</summary>
        public ButtonText AttentionButton { get; } = new ButtonText(ButtonType.AttentionClick, m_ButtonsTextHeight, -1, bold: true)
        {
            Visible = false,
        };

        /// <summary>“空白处点击 / 取消”的回调签名：cancel 为 true 表示事件已被消费，调用方无需再处理（用于捐赠图片的取消）。</summary>
        public delegate void OnBlankClicked(out bool cancel);
        /// <summary>捐赠按钮被点击时的回调，由 InEditUI 构造时接到 PreviewDonate.OnDonateClick。</summary>
        public Action<RhinoView> DonateButtonClicked { get; set; }
        /// <summary>需要取消 / 关闭捐赠图片时的回调；CaptureMouseDown 与 Reset 都会先调用它，返回 cancel=true 表示这次事件已被捐赠图片消费。</summary>
        public OnBlankClicked DonateButtonCanceled { get; set; }
        /// <summary>展开箭头被点击时的回调，由 ButtonPainter 的构造函数设置为切换二级菜单。</summary>
        public Action ExpandButtonClicked { get; set; }
        /// <summary>
        /// 遍历全部按钮（固定登记顺序）。命中测试、可见性批量设置、绘制都依赖它，新增按钮必须在此登记，否则既画不出也点不到。
        /// </summary>
        /// <remarks>用 yield 返回，每次访问属性都重新枚举；顺序与 LayoutIndex 无关，仅代表登记次序。</remarks>
        public IEnumerable<Button> AllButtons
        {
            get
            {
                yield return TagButton;
                yield return NameButton;
                yield return SaveButton;
                yield return CancelButton;

                yield return AddObjectButton;
                yield return RemoveObjectButton;
                yield return ChangeLockHideButton;

                yield return ChangeOriginalButton;
                yield return UniqueButton;

                yield return AlignCplaneButton;

                yield return ExtendButton;
                yield return VersionButton;

                yield return DonateButton;
                yield return SettingsButton;

                yield return AttentionButton;
            }
        }
        /// <summary>本控制器的排版与绘制器，一对一绑定；InEditUI 通过 Buttons.Painter 触发绘制与布局失效。</summary>
        public ButtonPainter Painter { get; }
        /// <summary>所属的 InEditUI；按钮点击最终通过它执行命令、重绘并访问预览。</summary>
        readonly InEditUI m_Owner;
        /// <summary>绑定宿主 InEditUI 并创建配套的 ButtonPainter（Painter 会在其构造中接管 ExpandButtonClicked）。</summary>
        /// <param name="owner">按钮菜单所属的 InEditUI，非空。</param>
        public ButtonControl(InEditUI owner)
        {
            m_Owner = owner;
            Painter = new ButtonPainter(this);
        }
        /// <summary>
        /// 每进入一层新编辑（InEditUI.LinkCurrentPreview）时重置菜单：让布局失效、收起二级菜单，并让捐赠图片取消显示。
        /// </summary>
        /// <remarks>不重置按钮文案与颜色，那些会在下一次 Layout 中按新层的状态重算。</remarks>
        public void Reset()
        {
            Painter.ExpireLayout();
            Painter.ShowSecondLevel = false;
            DonateButtonCanceled?.Invoke(out bool cancel);
        }
        /// <summary>OnMouseDown 命中的按钮；只有它的 OnMouseUp 才会触发命令，点击结束后立即清空。</summary>
        Button currentClickedButton = null;
        /// <summary>
        /// 处理鼠标按下：先让捐赠图片有机会消费这次点击，再按登记顺序找出第一个命中且可见的按钮，把它记为按下状态。
        /// </summary>
        /// <param name="clickPoint">视口坐标下的点击位置。</param>
        /// <returns>命中按钮或捐赠图片时为 true，调用方（MouseClickWatcher）应吃掉这次事件。</returns>
        /// <remarks>命中依赖按钮最近一次绘制时算出的 BoundScaled，因此必须先有过一次 Layout / Draw。</remarks>
        public bool CaptureMouseDown(PointF clickPoint)
        {
            if (DonateButtonCanceled != null)
            {
                DonateButtonCanceled.Invoke(out bool cancel);
                if (cancel) return true;
            }
            foreach (Button button in AllButtons)
            {
                if (button.OnMouse(clickPoint))
                {
                    ResetButtons();
                    button.ButtonDown = true;
                    currentClickedButton = button;
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 处理鼠标抬起：只有抬起位置仍在按下时命中的那个按钮上才执行点击，随后无条件清除按下状态。
        /// </summary>
        /// <param name="clickPoint">视口坐标下的抬起位置。</param>
        /// <param name="view">事件发生的视图，传给命令执行以确定目标文档。</param>
        /// <returns>确实完成了一次按钮点击时为 true。</returns>
        /// <remarks>副作用：执行编辑态命令（可能结束本次编辑）并重绘。无论是否触发命令都会清空 currentClickedButton，避免右键点击被误判为长按。</remarks>
        public bool CaptureMouseUp(PointF clickPoint, RhinoView view)
        {
            if (currentClickedButton != null)
            {
                if (currentClickedButton.OnMouse(clickPoint))
                {
                    ButtonType invokeType = currentClickedButton.Type;
                    PerformClick(invokeType, view);// 最后进行Perform Click，因为有可能在这个过程中，使 InEditUI.Pause 暂停了Mouse Event。预先恢复原状

                    currentClickedButton.ButtonDown = false; //  这两行要加上，否则右键点击按钮可能会生效
                    currentClickedButton = null; //  这两行要加上，否则右键点击按钮可能会生效
                    return true;
                }
                currentClickedButton.ButtonDown = false;
                currentClickedButton = null;
            }
            return false;
        }
        /// <summary>把所有按钮的按下状态清零；在记录新的按下按钮之前调用，避免同时高亮多个按钮。</summary>
        void ResetButtons()
        {
            foreach (Button button0 in AllButtons) button0.ButtonDown = false;
        }
        /// <summary>
        /// 执行一次按钮点击：先按 ButtonType 打点统计并让布局失效（点击可能改变状态），
        /// 再分派到对应编辑态命令或回调，最后重绘视口。
        /// </summary>
        /// <param name="invokeType">被点击按钮的 ButtonType，同时作为上传统计编号。</param>
        /// <param name="view">点击发生的视图，其 Document 决定命令在哪个文档上执行。</param>
        /// <remarks>命令执行后本次编辑可能已经结束，因此重绘放在所有分支之后，且不假设预览仍然存在。</remarks>
        void PerformClick(ButtonType invokeType, RhinoView view)
        {
            Usage.Mark(invokeType);
            Painter.ExpireLayout();
            switch (invokeType)
            {
                case ButtonType.CancelButton:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockCancelCommand.Instance);
                    break;
                case ButtonType.AddObject:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockAddCommand.Instance);
                    break;
                case ButtonType.SaveButton:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockSaveCommand.Instance);
                    break;
                case ButtonType.RemoveObject:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockRemoveCommand.Instance);
                    break;
                case ButtonType.ClickName:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockChangeNameCommand.Instance);
                    break;
                case ButtonType.ClickVersion:
                    ShowVersion();
                    break;
                case ButtonType.ChangeLockHide:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockLockHideOutsideCommand.Instance);
                    break;
                case ButtonType.Unique:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockUniqueCommand.Instance);
                    break;
                case ButtonType.AlignCPlaneCommand:
                    m_Owner.RunCommandWhileEditing(view.Document, AlignCPlaneWithBlockCommand.Instance);
                    break;
                case ButtonType.ChangeOrigin:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockChangeOriginCommand.Instance);
                    break;
                case ButtonType.Donate:
                    DonateButtonClicked?.Invoke(view);
                    break;
                case ButtonType.ChangeSettings:
                    m_Owner.RunCommandWhileEditing(view.Document, BlockEditSettingsCommand.Instance);
                    break;
                case ButtonType.Extend:
                    ExpandButtonClicked?.Invoke();
                    break;
                case ButtonType.AttentionClick:
                    AttentionRaiser.Raise();
                    break;
                default:
                    break;
            }
            m_Owner.RedrawAll();
        }
        /// <summary>
        /// 弹出“版本信息”对话框：有新版时显示本地与最新版本对比，否则显示当前版本与反馈邮箱；用户确认后打开项目介绍页。
        /// </summary>
        /// <remarks>副作用：可能用默认浏览器打开 https://wucl12.cn/BlockEditNew/ ；版本状态来自后台更新检查结果 Verify。</remarks>
        static void ShowVersion()
        {
            string downloadString = "Food4Rhino:\nhttps://www.food4rhino.com/en/app/block-edit-new\n\nIntroduction Site:\nhttps://wucl12.cn/BlockEditNew/";
            string message, title;
            if (Verify.HasNewVersion)
            {
                title = Localize.FindNewVersion;
                message = string.Format(
                    Localize.CurrentVersionIsNewVersionCanBeFound
                    , Verify.VersionWR, Verify.NewVersion);
            }
            else
            {
                title = Verify.CheckedNewVersion ? Localize.CurrentReleaseIsLatest : Localize.CannotGetLatestVersion;
                message = string.Format(
                    Localize.CurrentVersionIsAnyBugOrSuggestion
                    , Verify.VersionWR);
            }
            if(Dialogs.ShowEditBox(title, message, downloadString, true, out string _))
            {
                Process.Start("https://wucl12.cn/BlockEditNew/");
            }
        }
    }
}