/*
 * 文件：BlockEditNew/UI/InEditUI.cs
 * 职责：编辑态的视口界面总控（DisplayConduit）：绘制预览范围框、按钮菜单与捐赠图片，并把鼠标点击分发给 ButtonControl。
 * 全局位置：Process_Base.Init 成功后调用 LinkCurrentPreview 接管绘制与交互，EnsureQuit 时用 LinkCurrentPreview（父层或 null）交还；MouseClickWatcher 把 OnMouseDown/OnEndMouseUp 转发到 CaptureMouseDown/CaptureMouseUp；按钮点击最终经 RunCommandWhileEditing 在正确的文档上执行编辑态命令，或直接回调捐赠图片。
 * 关键概念：m_CurrentProcessPreview（当前层的预览，独立于可能已经出栈的 Process）、m_Pause（文档操作 / ObjectWatcher 期间暂停绘制与鼠标事件，避免自触发）、DisableMenuButtons（用户关闭按钮菜单时只画一个空间角标）、ActiveSpace 与视口类型的匹配（模型空间只画模型/详情视口，图纸空间只画图纸主视口）。
 * 注意事项：所有对外入口都先判空、判暂停；RedrawAll 与 UpdatePreivewBox 都会访问 CurrentProcess.Doc，必须保证预览仍然有效；UpdatePreivewBox 会延迟到 RhinoApp.Idle 执行一次，避免同一帧内重复计算范围框。
 */
using System;
using System.Drawing;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using BlockEditNew.UI.Menu;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Runtime;

namespace BlockEditNew.UI
{
    /// <summary>
    /// 编辑态的视口 UI 总控：作为 DisplayConduit，在空间匹配的视口里绘制范围框、按钮菜单与捐赠图片；
    /// 同时充当鼠标事件的转发点，把点击交给 ButtonControl 完成命中与命令执行。
    /// </summary>
    /// <remarks>
    /// 进程级单例：整个 Rhino 会话只有一个实例，切换编辑层时只更换 m_CurrentProcessPreview，而不是新建 UI。
    /// m_Pause 是全局暂停开关（PauseHelper 的 using 作用域），暂停期间不绘制、不响应鼠标，供 ObjectWatcher 等“自己修改文档”的代码使用。
    /// </remarks>
    class InEditUI : DisplayConduit
    {
        /// <summary>单例缓存；由 Instance 懒加载创建。</summary>
        static InEditUI _instance;
        /// <summary>编辑态 UI 的唯一实例；插件各处（Process_Base、MouseClickWatcher、AttentionRaiser）都通过它访问预览与按钮。</summary>
        public static InEditUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new InEditUI();
                }
                return _instance;
            }
        }
        /// <summary>私有构造：创建按钮菜单控制器，并把捐赠按钮的点击 / 取消回调接到 PreviewDonate 上。</summary>
        /// <remarks>构造期间不注册任何 Rhino 事件，DisplayConduit 的启停由插件或编辑流程负责。</remarks>
        InEditUI()
        {
            Buttons = new ButtonControl(this)
            {
                DonateButtonClicked = Donate.OnDonateClick,
                DonateButtonCanceled = Donate.DonateButtonCanceled
            };
        }
        /// <summary>当前编辑层的预览；为 null 表示不在编辑态（退出后由 LinkCurrentPreview(null) 清空）。</summary>
        ProcessPreview_Base m_CurrentProcessPreview;
        /// <summary>按钮菜单控制器；其位置与文案每次重新布局时按当前预览更新。</summary>
        public ButtonControl Buttons { get; }
        /// <summary>捐赠图片的显示对象；DrawOverlay 每帧询问其是否有内容，Clear 时释放位图。</summary>
        public PreviewDonate Donate { get; set; } = new PreviewDonate();
        /// <summary>用户设置“禁用按钮菜单”：为 true 时既不响应按钮点击，改为在视口角上画一个区分块/组的角标。</summary>
        public bool DisableMenuButtons { get; set; } = false;
        /// <summary>
        /// 暂停 UI 与鼠标交互的 RAII 帮手：构造时置暂停并重绘（让范围框与按钮立即消失），Dispose 时恢复并请求刷新范围框。
        /// </summary>
        /// <remarks>供 ObjectWatcher.PauseHelper 等“自己动文档”的代码 using 使用；它不是线程同步原语，嵌套使用时后 Dispose 的会提前恢复。</remarks>
        public class PauseHelper : IDisposable
        {
            /// <summary>进入暂停：置位 m_Pause 并立即重绘，使当前帧刷新为“无 UI”状态。</summary>
            public PauseHelper()
            {
                m_Pause = true;
                Instance.RedrawAll();
            }
            /// <summary>结束暂停：清位 m_Pause 并请求在空闲时刷新一次范围框（编辑期间物体可能已变化）。</summary>
            public void Dispose()
            {
                m_Pause = false;
                Instance.UpdatePreivewBox();
            }
        }
        /// <summary>全局暂停标志：为 true 时 CanDraw、RunCommandWhileEditing 与鼠标捕获全部直接拒绝；由 PauseHelper 成对置位 / 清除。</summary>
        static bool m_Pause = false;
        /// <summary>
        /// 请求刷新当前层的范围框：把一次性回调挂到 RhinoApp.Idle 上，等本帧事件处理完再算。
        /// </summary>
        /// <remarks>先退订再订阅，保证同一批变化最多只触发一次刷新；无预览或处于暂停时直接忽略。</remarks>
        public void UpdatePreivewBox()
        {
            if (m_CurrentProcessPreview is null || m_Pause) return;
            RhinoApp.Idle -= UpdatePreviewBox_OnIdle;
            RhinoApp.Idle += UpdatePreviewBox_OnIdle;
        }
        /// <summary>Idle 回调本体：先把自己从事件上摘掉，再刷新范围框并重绘视口。</summary>
        void UpdatePreviewBox_OnIdle(object sender, EventArgs args)
        {
            RhinoApp.Idle -= UpdatePreviewBox_OnIdle;
            m_CurrentProcessPreview?.UpdatePreivewBox();
            RedrawAll();
        }
        /// <summary>重绘当前编辑文档的所有视图；无预览时什么都不做，因此可在命令执行后的任意时刻安全调用。</summary>
        public void RedrawAll()
        {
            m_CurrentProcessPreview?.CurrentProcess.Doc.Views.Redraw();
        }
        /// <summary>
        /// 在编辑态下执行一个 Rhino 命令（按钮与鼠标双击保存都走这里）。
        /// 先做状态校验（是否在编辑、是否暂停、是否已有命令在运行），并核对触发事件的文档与编辑所属文档是否一致。
        /// </summary>
        /// <param name="activeDoc">触发事件的文档（通常来自 RhinoView.Document）。</param>
        /// <param name="command">要执行的命令单例，其 EnglishName 作为执行目标。</param>
        /// <returns>在正确的文档上发起了命令为 true；被拒绝或文档不匹配时为 false。</returns>
        /// <remarks>
        /// 文档不匹配时（跨文档拖拽、浮动视口等）会弹框提示、仍然把命令执行到 activeDoc 上再返回 false，
        /// 因此返回 false 不代表命令没有执行。已有命令运行时只写命令行并返回 false。
        /// </remarks>
        public bool RunCommandWhileEditing(RhinoDoc activeDoc, Command command)
        {
            if (m_CurrentProcessPreview is null || m_Pause) return false;
            if (Command.InCommand())
            {
                RhinoApp.WriteLine(Localize.CannotExecuteWhileInCommand);
                return false;
            }
            Process_Base currentProcess = m_CurrentProcessPreview.CurrentProcess;

            if (activeDoc.RuntimeSerialNumber != currentProcess.Doc.RuntimeSerialNumber)
            {
                Rhino.UI.Dialogs.ShowMessage($"Debug while edit {currentProcess.DebugName}: \nButton event should be kept in the rhino doc where edit opened with. \nPlease contact author: wucl12@foxmail.com.", Localize.Warning);
                RhinoApp.ExecuteCommand(activeDoc, command.EnglishName);
                return false;
            }
            RhinoApp.ExecuteCommand(activeDoc, command.EnglishName);
            return true;
        }
        /// <summary>鼠标按下入口：未编辑、已暂停或用户禁用了菜单时直接返回 false，否则转发给按钮菜单做命中测试。</summary>
        /// <returns>命中了某个按钮（或捐赠图片）时为 true，调用方应吃掉这次事件。</returns>
        public bool CaptureMouseDown(PointF clickPoint)
        {
            if (m_CurrentProcessPreview is null || m_Pause || DisableMenuButtons) return false;
            return Buttons.CaptureMouseDown(clickPoint);
        }
        /// <summary>鼠标抬起入口：把点击交给按钮菜单完成一次点击，随后请求刷新范围框（按钮可能改变了编辑状态）。</summary>
        /// <param name="clickPoint">视口坐标下的抬起位置。</param>
        /// <param name="view">事件发生的视图，其 Document 是执行命令的目标。</param>
        /// <returns>确实触发了一次按钮点击时为 true。</returns>
        /// <remarks>副作用：可能执行编辑态命令（从而结束本次编辑），并在最后安排一次范围框刷新与重绘。</remarks>
        public bool CaptureMouseUp(PointF clickPoint, RhinoView view)
        {
            if (m_CurrentProcessPreview is null || m_Pause || DisableMenuButtons) return false;
            bool re = Buttons.CaptureMouseUp(clickPoint, view);
            UpdatePreivewBox(); 
            return re;
        }
        /// <summary>
        /// 把 UI 切换到指定编辑层的预览：重置按钮菜单、绑定新的 ProcessPreview 并执行一次 Init，同时读取“禁用按钮菜单”设置。
        /// 传入 null 表示退出编辑，清空当前预览，让绘制与鼠标入口全部失效。
        /// </summary>
        /// <param name="baseProcess">新的当前层；EnsureQuit 会传入父层（可能为 null）。</param>
        /// <remarks>
        /// 调用时机：Process_Base.Init 成功之后、EnsureQuit 出栈之后。
        /// 副作用：替换 m_CurrentProcessPreview（旧对象由调用方 Dispose）、重置按钮菜单；禁用菜单时会打点 MenuDisabledState。
        /// </remarks>
        public void LinkCurrentPreview(Process_Base baseProcess)
        {
            if (baseProcess is null)
            {
                m_CurrentProcessPreview = null; // 当退出时，清空。让其他调用即使停止。
                return;
            }
//#if DEBUG
//            Localize.m_RunningInEnglish = !Localize.m_RunningInEnglish;
//#endif
            Buttons.Reset();
            m_CurrentProcessPreview = baseProcess.ProcessPreview;
            m_CurrentProcessPreview.Init();
            // Init settings
            DisableMenuButtons = SettingsManager.Get(CustomSettings.Disable_MenuButtons);
            if (DisableMenuButtons) Usage.Mark(ButtonType.MenuDisabledState);

        }
        /// <summary>
        /// 把当前层的预览范围框并入视口的缩放范围：进入/刷新编辑层后执行 Zoom Extents 时，范围会包含整层内容而不是只有已选物体。
        /// </summary>
        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
        {
            if (CanDraw(e))
            {
                e.IncludeBoundingBox(m_CurrentProcessPreview.PreviewBox.ZoomBoundingBox);
            }
        }
        /// <summary>
        /// 绘制范围框（禁用菜单时同时画顶点标记），再转发给本层预览绘制其特有内容（块轴向、子块名称等）。
        /// </summary>
        /// <remarks>每帧对每个匹配视口调用，必须只读；不满足 CanDraw 条件时直接跳过。</remarks>
        protected override void PostDrawObjects(DrawEventArgs e)
        {
            if (CanDraw(e))
            {
                m_CurrentProcessPreview.PreviewBox.Draw(e, DisableMenuButtons);
                m_CurrentProcessPreview.PostDrawObjects(e);
            }
        }
        /// <summary>
        /// 在叠加层绘制 2D 内容：捐赠图片、按钮菜单；若用户禁用了菜单，则只在视口右上角画一个区分块/组的小圆角方块。
        /// </summary>
        /// <remarks>只对文档的活动视口绘制，避免同一文档的多个视口重复叠加；颜色按 ProcessType 区分（块偏蓝、组偏青）。</remarks>
        protected override void DrawOverlay(DrawEventArgs e)
        {
            if (CanDraw(e) && e.Display.Viewport.Id == e.RhinoDoc.Views.ActiveView.ActiveViewportID)
            {
                Donate.Draw(e.Display);
                if(!DisableMenuButtons) 
                {
                    Buttons.Painter.DrawPainter(m_CurrentProcessPreview, e); 
                }
                else if(m_CurrentProcessPreview.PreviewBox.HideBoundingBoxBorderLines)
                {
                    float radius = 15 * e.Display.DpiScale;
                    PointF pt = new PointF(e.Display.Viewport.Bounds.Width - radius * 0.7f, e.Display.Viewport.Bounds.Top + radius * 0.7f);

                    Color color = m_CurrentProcessPreview.CurrentProcess.ProcessType == EditType.BlockEdit ? Color.FromArgb(50, 50, 180) : Color.FromArgb(50, 100, 100);
                    e.Display.DrawRoundedRectangle(pt, radius, radius, radius*0.4f, Color.White,2 * e.Display.DpiScale, color);
                }
            }
        }
        /// <summary>统一的绘制前置条件：文档与视口存在、有当前预览、未暂停，且视口类型与当前编辑空间匹配。</summary>
        bool CanDraw(DrawEventArgs e)
        {
            return (!(e.RhinoDoc is null)) && 
                (!(e.Viewport is null)) && 
                (!(m_CurrentProcessPreview is null)) &&
                (!m_Pause) &&
                MatchSpace(e.Viewport.ViewportType, m_CurrentProcessPreview.CurrentProcess.CurrentEditSpace);
        }
        /// <summary>
        /// 判断视口类型是否属于给定编辑空间：模型空间对应标准建模视口与详情视口，图纸空间只对应图纸主视口。
        /// </summary>
        /// <remarks>编辑与操作严格限定在同一空间，否则视口里看到的内容与记账集合会对不上。</remarks>
        bool MatchSpace(ViewportType viewportType, ActiveSpace space)
        {
            if (space == ActiveSpace.ModelSpace)
            {
                return viewportType == ViewportType.StandardModelingViewport || viewportType == ViewportType.DetailViewport;
            }
            else if (space == ActiveSpace.PageSpace)
            {
                return viewportType == ViewportType.PageViewMainViewport;
            }
            return false;
        }
        /// <summary>释放当前预览并清理捐赠图片；由编辑栈清空（最后一层退出）时调用，之后 UI 不再持有任何层的数据。</summary>
        public void Clear()
        {
            m_CurrentProcessPreview?.Dispose();
            Donate.Clear();
        }
    }
}
