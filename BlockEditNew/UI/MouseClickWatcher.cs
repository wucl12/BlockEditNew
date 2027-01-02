/*
 * 文件：BlockEditNew/UI/MouseClickWatcher.cs
 * 职责：全局鼠标回调，把左键单击转成编辑态按钮操作，把双击转成「进入组编辑」或「保存并退出编辑」。
 * 全局位置：BlockEditNew_Plugin.OnLoad 把它的 Enabled 置为 true，它是「进入编辑」与「退出编辑」两条流程的鼠标入口：OnMouseDown/OnEndMouseUp 把点击转发给 InEditUI 的按钮命中测试；OnMouseDoubleClick 在双击空白时执行 BlockSaveCommand，否则交给 Starter_Group.StartGourpEdit_OnDoubleClick 延迟到 RhinoApp.Idle 启动组编辑。
 * 关键概念：allowDoubleClick_NotClickOnButtons（本回合的点击是否落在按钮上）、ProcessStack.IsNotEmpty（是否处于编辑态）、ActiveSpace 与视口类型的匹配（模型空间 / 图纸空间之间双击保存的限制）、CustomSettings.Disable_Save_with_DoubleClick。
 * 注意事项：鼠标回调里不能直接 ExecuteCommand，组编辑必须延迟到 Idle；OnMouseDown 命中按钮时必须 e.Cancel=true，否则 Rhino 会继续把这次点击当作普通点击处理；双击保存要求当前没有选中物体。
 */
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Commands.EditorCommands;
using BlockEditNew.Editor.Groups;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.UI;

namespace BlockEditNew.UI
{
    /// <summary>
    /// Rhino 的鼠标回调实现：编辑态下接管左键的按下/抬起（做按钮命中与执行）与双击（保存退出或进入组编辑）。
    /// 它自身不保存任何编辑状态，所有判断都实时读取 <see cref="ProcessStack"/> 与设置。
    /// </summary>
    /// <remarks>
    /// 单例，由插件 OnLoad 注册后常驻；运行在 Rhino 主线程的鼠标事件上下文。
    /// 双击保存的跨空间分支会弹模态对话框，属于会阻塞事件循环的操作。
    /// </remarks>
    class MouseClickWatcher : MouseCallback
    {
        /// <summary>单例缓存；由 Instance 懒加载创建。</summary>
        static MouseClickWatcher _instance;
        /// <summary>鼠标监视器的唯一实例；插件加载时注册并一直复用，不随编辑开始/结束而释放。</summary>
        public static MouseClickWatcher Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new MouseClickWatcher();
                }
                return _instance;
            }
        }
        /// <summary>私有构造：保证只能通过 Instance 取得唯一实例。</summary>
        MouseClickWatcher()
        {
        }
        /// <summary>
        /// 本次按下是否发生在按钮之外。OnMouseDown 命中按钮时置为 false，使随后的 OnMouseDoubleClick 不再把它当作“双击空白”。
        /// </summary>
        /// <remarks>每次 OnMouseDown 都重置为 true；它是跨越 down/doubleclick 两个回调的即时状态，不跨会话保留。</remarks>
        bool allowDoubleClick_NotClickOnButtons = true;
        /// <summary>
        /// 左键按下时先假定“这不是点在按钮上”，再交给 InEditUI 做按钮命中测试；命中则记录状态并吃掉这次事件。
        /// </summary>
        /// <remarks>副作用：命中按钮时 e.Cancel = true，阻止 Rhino 继续处理该点击（例如开始框选）。仅在编辑态（栈非空）才转发。</remarks>
        protected override void OnMouseDown(MouseCallbackEventArgs e)
        {
            allowDoubleClick_NotClickOnButtons = true;
            if (e.MouseButton == MouseButton.Left && ProcessStack.IsNotEmpty && InEditUI.Instance.CaptureMouseDown(e.ViewportPoint))
            {
                allowDoubleClick_NotClickOnButtons = false;
                //RhinoApp.WriteLine("allowDoubleClick_NotClickOnButtons = false");
                e.Cancel = true;
            }
        }
        /// <summary>
        /// 鼠标抬起时把位置交给 InEditUI 完成按钮点击（只有按下与抬起落在同一按钮上才算点击）。
        /// </summary>
        /// <remarks>不设置 e.Cancel：保存/取消之类的命令可能在 CaptureMouseUp 中被执行，从而让编辑栈瞬间清空，此处仍按进入时的快照判断。</remarks>
        protected override void OnEndMouseUp(MouseCallbackEventArgs e)
        {
            if (ProcessStack.IsNotEmpty)
            {
                InEditUI.Instance.CaptureMouseUp(e.ViewportPoint, e.View);
            }
        }
        /// <summary>
        /// 左键双击的统一处理入口：先判断“双击保存”是否被设置禁用；若正在编辑、允许双击保存且当前没有选中物体，
        /// 则在空间匹配的前提下执行保存退出；其余情况一律尝试进入组编辑。
        /// </summary>
        /// <remarks>
        /// 流程要点：
        /// 1. 只在左键、无 Ctrl/Shift、且上一次按下不在按钮上时生效；
        /// 2. 保存分支要求当前视口没有选中任何可见普通物体（NoSelect），因此“双击空白”不会误伤选中物体；
        /// 3. 图纸空间主视口内拒绝双击保存（键盘输入会被页面视图占用），编辑空间与视口类型不一致时，提示保存行为；
        /// 4. 无论保存还是进入组编辑都会按需设置 e.Cancel，避免 Rhino 再触发自己的双击行为（如打开属性面板）。
        /// 5. 所有插件的鼠标回调共用同一个 e，后写入的 Cancel 生效；若其他插件已把 e.Cancel 置为 true，说明这次双击已被处理，此处直接返回，不保存、不进入组编辑，也不改写 Cancel。
        /// </remarks>
        protected override void OnMouseDoubleClick(MouseCallbackEventArgs e)
        {
            if (e.Cancel) return; // 其他插件已处理这次双击
            if (e.MouseButton == MouseButton.Left && !e.CtrlKeyDown && !e.ShiftKeyDown && allowDoubleClick_NotClickOnButtons)
            {
                bool disableDoubleClickToSave = SettingsManager.Get(CustomSettings.Disable_Save_with_DoubleClick);
                if (disableDoubleClickToSave)
                {
                    Usage.Mark(ButtonType.DoubleClickSaveDisabledState);
                }

                if (ProcessStack.IsNotEmpty && (!disableDoubleClickToSave))
                {
                    // double click to exit
                    ObjectEnumeratorSettings settings = new ObjectEnumeratorSettings()
                    {
                        VisibleFilter = true,
                        NormalObjects = true,
                        ViewportFilter = e.View.ActiveViewport
                    };
                    
                    if (NoSelect(e.View.Document.Objects.GetObjectList(settings))) // not need to deal with different space select
                    {
                        if (IsPageViewMainViewport(e.View))
                        {
                            // If in PageView，disable double click to save.
                            RhinoApp.WriteLine(Localize.CannotUseDoubleClickToSaveWhenInPageview);
                            return;
                        }
                        e.Cancel = true;
                        if (ProcessStack.CurrentProcess.CurrentEditSpace == ActiveSpace.ModelSpace)
                        {
                            if (e.View.ActiveViewport.ViewportType ==  ViewportType.PageViewMainViewport)
                            {
                                RhinoApp.WriteLine(Localize.DoubleClickSaveBlockGroupInAnotherSpace);
                                Dialogs.ShowMessage(Localize.DoubleClickSaveBlockGroupInAnotherSpace, Localize.Warning);
                            }
                        }
                        else if (ProcessStack.CurrentProcess.CurrentEditSpace == ActiveSpace.PageSpace)
                        {
                            if (e.View.ActiveViewport.ViewportType == ViewportType.StandardModelingViewport || e.View.ActiveViewport.ViewportType ==  Rhino.Display.ViewportType.DetailViewport)
                            {
                                RhinoApp.WriteLine(Localize.DoubleClickSaveBlockGroupInAnotherSpace);
                                Dialogs.ShowMessage(Localize.DoubleClickSaveBlockGroupInAnotherSpace, Localize.Warning);
                            }
                        }
                        Usage.Mark(ButtonType.SaveUseDoubleClick);
                        e.Cancel = InEditUI.Instance.RunCommandWhileEditing(e.View.Document, BlockSaveCommand.Instance);
                        return;
                    }
                }
                // StartGroup
                Starter_Group.StartGourpEdit_OnDoubleClick(e.View.Document, out bool cancel);
                e.Cancel = cancel;
            }
        }
        /// <summary>判断给定物体集合里是否有被选中的物体（IsSelected(true) 即包含子物体层面），用于区分“双击空白”与“双击选中物体”。</summary>
        bool NoSelect(IEnumerable<RhinoObject> objs)
        {
            return !objs.Any(x => x.IsSelected(true) > 0);
        }
        /// <summary>判断视图是否为「图纸空间主视口」（RhinoPageView 且活动视口类型为 PageViewMainViewport）；该空间下双击不用于保存。</summary>
        static bool IsPageViewMainViewport(RhinoView view)
        {
           return view is RhinoPageView && view.ActiveViewport.ViewportType == ViewportType.PageViewMainViewport;// Is Page View Main Viewport
        }
    }
}
