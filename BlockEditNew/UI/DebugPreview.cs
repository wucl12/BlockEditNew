/*
 * 文件：BlockEditNew/UI/DebugPreview.cs
 * 职责：Debug 专用的视口内调试绘制——把文档中每个物体的记账信息（BlockEditUserData / ObjInfo）以及当前编辑层的十一类物体集合直接画在视口上。
 * 全局位置：不参与生产流程，只在 Debug 构建中存在；由开发者手动打开 PreviewOn / PreviewHidden 开关，读取 ProcessStack.CurrentProcess.ProcessObjects 的快照，因此只有处于编辑态时才有内容可看。
 * 关键概念：ObjInfo_Stack / BlockEditUserData 的读取、ProcessObjectsControl 的各 Guid 集合（InEdit / Outside / OutsideCut / KeepHidden / KeepLock / Origin / Removed / Added / Instance / GroupSource）、DisplayConduit.PostDrawObjects。
 * 注意事项：整个文件被 #if DEBUG 包裹，Release 构建不会编译；这里只读不写——若在此修改文档或记账会污染正常的编辑事务。
 */
#if DEBUG
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using Rhino.Display;
using Rhino.DocObjects;

namespace BlockEditNew.UI
{
    /// <summary>
    /// 调试用的 DisplayConduit：在视口中把当前编辑栈的层级、每个物体的记账内容，以及 ProcessObjectsControl 中十一类物体集合的 id 逐个列出。
    /// 与 InEditUI 并列注册，但只有 Debug 构建存在，用来排查「物体为什么被当成外部物体」「为什么没被保存」这类记账问题。
    /// </summary>
    /// <remarks>
    /// 单例（Instance 懒加载）；绘制发生在 PostDrawObjects，此时文档正在被渲染，只应做只读查询。
    /// </remarks>
    class DebugPreview : DisplayConduit
    {
        /// <summary>单例缓存；由 Instance 懒加载创建。</summary>
        static DebugPreview _instance;
        /// <summary>调试预览的唯一实例；首次访问时创建并复用，不随编辑开始/结束而释放。</summary>
        public static DebugPreview Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new DebugPreview();
                }
                return _instance;
            }
        }
        /// <summary>私有构造：保证只能通过 Instance 取得唯一实例。</summary>
        DebugPreview()
        {
        }
        /// <summary>调试绘制的总开关；关闭时 PostDrawObjects 直接返回，连提示文字也不画。</summary>
        public static bool PreviewOn { get; set; } = true;
        /// <summary>是否把隐藏物体也纳入遍历（传给 ObjectEnumeratorSettings.HiddenObjects），用于检查隐藏物体的记账。</summary>
        public static bool PreviewHidden { get; set; } = true;

        /// <summary>文字区的纵向起点（像素），每次绘制时按 DpiScale 重新计算，避免在高 DPI 下与 Rhino 命令行重叠。</summary>
        static int yOffset = 45;
        /// <summary>
        /// 每个视口的绘制回调：先按 DpiScale 重置文字起点，再把每个物体的「可见性 + 短 id + ObjInfo」贴在它包围盒上的随机位置，
        /// 最后若是编辑态，则额外列出编辑栈深度与当前层的各分类集合。
        /// </summary>
        /// <remarks>
        /// 只对当前活动视口绘制（其余视口直接返回）；物体文字的落点由 Id 的哈希决定，因此同一物体在不同会话中位置会变化。
        /// 非编辑态时（ProcessStack 为空）只画一行 “Empty Group/Block Process” 作为状态提示。
        /// </remarks>
        protected override void PostDrawObjects(DrawEventArgs e)
        {
            if (e.RhinoDoc is null || e.Display.Viewport is null || e.Display.Viewport.Id != e.RhinoDoc.Views.ActiveView.ActiveViewportID) return;
            yOffset = (int)(e.Display.DpiScale * 25.0);
            if (!PreviewOn)
            {
                //e.Display.Draw2dText("Debug Mode (BlockEditNew Internal Test) ", Color.Red, new Rhino.Geometry.Point2d(10, yOffset), false, 14);
                return;
            }
            ObjectEnumeratorSettings settings = new ObjectEnumeratorSettings()
            {
                HiddenObjects = PreviewHidden,
                IncludeLights = true,
                ReferenceObjects = true,
            };
            foreach (RhinoObject obj in e.RhinoDoc.Objects.GetObjectList(settings))
            {
                string ss = (obj.Attributes.Visible ? "● " : "○ ") + FormatID(obj.Id) + (obj.IsValid?"":"_InValid");
                if (obj.GetEditUserData(out BlockEditUserData data))
                {
                    ObjInfo info = data.ReadObjInfo();
                    if (info.ObjId != obj.Id) ss += $"(X) {FormatID(info.ObjId)}";
                    ss += info.ToString();
                }
                int hash = obj.Id.GetHashCode();
                double t = Math.Max(Math.Min(1,Math.Abs(hash / 3000000000.0)),0);
                //ss += Math.Round(t, 2);
                
                e.Display.Draw2dText(ss, obj.Attributes.Visible ? Color.Orange:Color.Gray, obj.Geometry.GetBoundingBox(false).PointAt(t, 1-t, 1.2), true, 13, "Microsoft YaHei");
            }
            if(ProcessStack.IsNotEmpty)
            {
                string processStackCount = string.Join("", Enumerable.Repeat('●', ProcessStack.Count));
                e.Display.Draw2dText(processStackCount, Color.Red, new Rhino.Geometry.Point2d(10, yOffset), false, 14);
                ProcessObjectsControl objHelper = ProcessStack.CurrentProcess.ProcessObjects;
                Preview(e.Display, objHelper.InEditObjects, "InEdit", 10);
                Preview(e.Display, objHelper.OutsideObjects.Keys, "Outside", 100);
                Preview(e.Display, objHelper.OutsideObjectsAddAsCut, "OutsideCut", 200);
                Preview(e.Display, objHelper.KeepHiddenObjects, "KeepHidden", 300);
                Preview(e.Display, objHelper.KeepLockedObjects, "KeepLock", 400);
                Preview(e.Display, objHelper.BlockOriginPoints, "OriginPoints", 500);
                Preview(e.Display, objHelper.RemovedObjects, "Removed", 600);
                Preview(e.Display, objHelper.Duplicated_OutsideAdded, "Added", 700);
                Preview(e.Display, objHelper.BlockInstanceReferences, "Instance", 800);
                Preview(e.Display, objHelper.GroupSourceObjects, "GroupSource", 900);
            }
            else
            {
                e.Display.Draw2dText("Empty Group/Block Process", Color.Red, new Rhino.Geometry.Point2d(10, yOffset), false, 14);
            }
        }
        /// <summary>
        /// 把一个分类集合（物体 Guid 列表）纵向列在指定横坐标处，用于肉眼核对某类集合是否与预期一致。
        /// </summary>
        /// <param name="display">当前绘制管线。</param>
        /// <param name="ids">要展示的物体 id 集合，元素顺序即显示顺序。</param>
        /// <param name="name">列标题（如 “InEdit”），写在最上方。</param>
        /// <param name="x">该列的横坐标（像素），纵向起点统一用 yOffset+10。</param>
        static void Preview(DisplayPipeline display, IEnumerable<Guid>ids, string name,double x)
        {
            string ss0 = name+"\n";
            foreach (Guid id in ids)
            {
                ss0 += FormatID(id) + "\n";
            }
            display.Draw2dText(ss0, Color.Red, new Rhino.Geometry.Point2d(x, yOffset+10), false, 14);
        }
        /// <summary>把 Guid 截成前三位，让长列表在视口里也能排下；仅用于调试显示，不保证可区分。</summary>
        static string FormatID(Guid id)
        {
            return $"ID {id.ToString().Substring(0, 3)}";
        }
    }
}
#endif