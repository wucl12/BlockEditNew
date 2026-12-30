/*
 * 文件：BlockEditNew/UI/Elemets/PreviewBoxes.cs
 * 职责：编辑态范围框预览：把当前被编辑内容的包围盒画成“只保留各边两端 10% 的角标线”，并给出菜单定位点、同定义实例提示线与参与视口缩放的 ZoomBoundingBox。
 * 全局位置：ProcessPreview_Base 在构造时创建（Preview_Block / Preview_Group 共用），子类在 Init/UpdatePreivewBox 里填数据；InEditUI.PostDrawObjects 调用 Draw 画框，ButtonPainter 用 GetBoundingBoxTopCenter 决定菜单弹在哪，InEditUI.CalculateBoundingBox 用 ZoomBoundingBox 决定缩放范围。
 * 关键概念：所有坐标都是世界坐标的 3D；线宽 BoundaryCurveThickness 与是否隐藏边框 HideBoundingBoxBorderLines 来自 CustomSettings；是否画同定义实例的浅灰提示线取决于当前 ShowHideMode 是否为 Hidden_ExceptSameBlocks。
 * 注意事项：Draw 需要“先有 previewEdges”，而 previewEdges 只由 SetInstanceBox / UpdatePreviewBoxFromObjectsInCPlane 写入；SetInstanceBox 与 UpdatePreviewBoxFromObjectsInCPlane 对 ZoomBoundingBox 一个用 Union、一个用赋值重置，混用会让缩放范围忽大忽小。
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Settings;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 一次编辑事务的范围框预览与菜单定位数据。由 ProcessPreview_Base 为每个进程各持有一个，
    /// 图块/组在进入编辑（Init）与文档变化（UpdatePreivewBox）时重新灌入数据。
    /// </summary>
    /// <remarks>只在绘制/布局线程（Rhino 主线程）使用，无锁；Clear 后所有字段回到空状态，等待下一次灌入。</remarks>
    class PreviewBoundingBox
    {
        /// <summary>范围框的角标线段（每边只画两端 10%）。为 null 时 Draw 直接跳过，是“数据是否已准备好”的判据。</summary>
        Line[] previewEdges;
        /// <summary>范围框的 8 个角点；当 InEditUI 隐藏了菜单按钮时，Draw 用这些点代替角标线提示编辑范围。</summary>
        Point3d[] previewPoints;
        /// <summary>同一定义的其它实例的范围框角标线；仅在 Hidden_ExceptSameBlocks 模式下以浅灰细线提示。</summary>
        Line[] sameInstanceEdgeLines;

        /// <summary>
        /// 用来对Button的显示到顶部位置做计算
        /// </summary>
        Point3d[] m_MenuLocationPoints;
        /// <summary>拥有本预览的编辑进程。Draw 时用它取 ProcessType（决定角点颜色）与 ShowHideMode（决定是否画同定义实例线）。</summary>
        readonly Process_Base m_OwnerProcess;
        /// <summary>绑定所属编辑进程；此时还没有任何几何数据，需要子类随后调用 SetInstanceBox 或 UpdatePreviewBoxFromObjectsInCPlane 灌入。</summary>
        public PreviewBoundingBox(Process_Base process)
        {
            m_OwnerProcess = process;
        }
        /// <summary>
        /// 求出菜单应当出现的视口位置：把 8 个定位角点投影到屏幕，取它们水平方向的平均值作为 x，
        /// 取“最上沿再往上四分之一框高”作为 y，使菜单落在被编辑对象正上方。
        /// </summary>
        /// <remarks>没有数据时退回视口左上角；x 的 0.125 系数是按 8 个角点硬编码的，角点数变化会算错中心。</remarks>
        public PointF GetBoundingBoxTopCenter(RhinoViewport viewport)
        {
            if (m_MenuLocationPoints == null)
            {
                return viewport.Bounds.Location;
            }
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            float x = 0;

            foreach (Point3d corner in m_MenuLocationPoints)
            {
                Point2d client = viewport.WorldToClient(corner);
                float clientY = (float)client.Y;
                x += (float)client.X;
                if (minY > clientY) minY = clientY;
                if (maxY < clientY) maxY = clientY;
            }
            x *= 0.125f;
            return new PointF(x, minY + (minY - maxY) / 4);
        }
        /// <summary>供 InEditUI 参与视口缩放范围的并集包围盒；由各 Update 方法逐步 Union（或整体覆盖）。</summary>
        public BoundingBox ZoomBoundingBox { get; private set; } = BoundingBox.Empty;
        /// <summary>
        /// 进入图块编辑时灌入初始数据：用实例包围盒 boundingBox 生成菜单定位点，把定义包围盒放大 1.1 后并入 ZoomBoundingBox，
        /// 再把定义包围盒的角标线与角点按实例变换 xForm 搬到世界位置。
        /// </summary>
        /// <remarks>定义包围盒留在定义坐标系、只对线点做变换，ZoomBoundingBox 因此与实例空间不一致（用于缩放）；本方法不刷新线宽/隐藏设置，首次 UpdateMenuLocationPoints 之前用的是默认值。</remarks>
        public void SetInstanceBox(BoundingBox definitionBoundingBox, BoundingBox boundingBox, Transform xForm)
        {
            SetMenuLocationPoints(boundingBox);
            definitionBoundingBox.Transform(Transform.Scale(definitionBoundingBox.Center, 1.1));
            ZoomBoundingBox.Union(definitionBoundingBox);
            Line[] edges = GetPreviewEdges(definitionBoundingBox);
            previewPoints = definitionBoundingBox.GetCorners();
            if (edges != null)
            {
                List<Line> lines = new List<Line>();
                foreach (Line li in edges.Where(x => x.IsValid && x.Length > 0))
                {
                    li.Transform(xForm);
                    if (li.IsValid && li.Length > 0) lines.Add(li);
                }
                for (int i = 0; i < previewPoints.Length; i++)
                {
                    previewPoints[i].Transform(xForm);
                }
                previewEdges = lines.ToArray();

            }
        }
        /// <summary>
        /// 依据当前参与保存的物体重算菜单定位点与缩放范围：合并各物体包围盒、放大 1.1 后并入 ZoomBoundingBox，
        /// 并按 CustomSettings 刷新范围框线宽（4 或 2）与是否隐藏边框。
        /// </summary>
        /// <remarks>objects 为空时直接返回、保留旧定位点；只更新菜单位置与缩放范围，不重建 previewEdges。</remarks>
        public void UpdateMenuLocationPoints(RhinoObject[] objects)
        {
            if (objects.Length == 0) return;
            BoundingBox bbox = BoundingBox.Empty;
            foreach (BoundingBox sbox in objects
                .Select(x => x.Geometry.GetBoundingBox(true)))
            {
                bbox.Union(sbox);
            }
            SetMenuLocationPoints(bbox);
            bbox.Transform(Transform.Scale(bbox.Center, 1.1));
            ZoomBoundingBox.Union(bbox);
            BoundaryCurveThickness = SettingsManager.Get(CustomSettings.DoubleWidthOfBoundaryCurve) ? 4 : 2;
            HideBoundingBoxBorderLines = SettingsManager.Get(CustomSettings.HideBoundingBoxBorderLines);
        }
        /// <summary>记录同一定义其它实例的范围框角标线并并入缩放范围，同时刷新隐藏边框设置；这些线只在 Hidden_ExceptSameBlocks 模式下绘制。</summary>
        public void SetSameInstance(BoundingBox[] sameInstanceBoxes)
        {
            List<Line> sameInstanceLinesList = new List<Line>();
            foreach (BoundingBox box in sameInstanceBoxes)
            {
                sameInstanceLinesList.AddRange(GetPreviewEdges(box));
                ZoomBoundingBox.Union(box);
            }
            sameInstanceEdgeLines = sameInstanceLinesList.ToArray();
            HideBoundingBoxBorderLines = SettingsManager.Get(CustomSettings.HideBoundingBoxBorderLines);
        }
        /// <summary>
        /// 组编辑（以及需要跟随 CPlane 的场合）用：当 CPlane 不是世界轴对齐时，把物体的包围盒投影到 CPlane 上得到 Box，
        /// 放大 1.1 后作为范围框；否则退回世界坐标包围盒。
        /// </summary>
        /// <remarks>CPlane 分支只并入 ZoomBoundingBox（累积），回退分支直接给 ZoomBoundingBox 赋值（覆盖）；objects 为空时依旧按世界包围盒路径执行。</remarks>
        public void UpdatePreviewBoxFromObjectsInCPlane(RhinoViewport activeViewport, RhinoObject[] objects)
        {
            Plane cPlane = activeViewport.ConstructionPlane();
            if (objects.Length > 0 && NotPerpPlane(cPlane))
            {
                objects[0].Geometry.GetBoundingBox(cPlane, out Box cbox);
                for (int i = 1; i < objects.Length; i++)
                {
                    objects[i].Geometry.GetBoundingBox(cPlane, out Box cboxi);
                    if (cboxi.IsValid)
                    {
                        cbox.Union(cboxi.PointAt(0, 0, 0));
                        cbox.Union(cboxi.PointAt(1, 1, 1));
                    }
                }
                cbox.Transform(Transform.Scale(cbox.Center, 1.1));
                previewPoints = cbox.GetCorners();
                previewEdges = GetPreviewEdges(cbox);
            }
            else
            {
                BoundingBox bbox = BoundingBox.Empty;
                foreach(RhinoObject obj in objects) bbox.Union(obj.Geometry.GetBoundingBox(false));
                bbox.Transform(Transform.Scale(bbox.Center, 1.1));

                ZoomBoundingBox = bbox;
                previewPoints = ZoomBoundingBox.GetCorners();
                previewEdges = GetPreviewEdges(ZoomBoundingBox);
            }
        }
        /// <summary>范围框线宽（像素）：由 DoubleWidthOfBoundaryCurve 设置决定取 4，否则 2。</summary>
        public int BoundaryCurveThickness { get; set; } = 2;
        /// <summary>是否隐藏范围框角标线。InEditUI 在隐藏菜单按钮时会据此改画右上角的圆形提示标记。</summary>
        public bool HideBoundingBoxBorderLines { get; private set; } = false;
        /// <summary>
        /// 绘制范围框：先按进程的编辑类型取色，画出所有角标线；drawPoints 为 true（即菜单按钮被隐藏）时补画 8 个角点；
        /// 图块编辑且处于 Hidden_ExceptSameBlocks 模式时，再画同定义实例的浅灰提示线。
        /// </summary>
        /// <remarks>HideBoundingBoxBorderLines 为 true 或 previewEdges 尚未生成时什么都不画。</remarks>
        public void Draw(DrawEventArgs e, bool drawPoints)
        {
            if (previewEdges != null && !HideBoundingBoxBorderLines)
            {
                EditType mode = m_OwnerProcess.ProcessType;
                ShowHideMode showHideMode = m_OwnerProcess.ShowHideMode.CurrentMode;

                foreach (Line li in previewEdges)
                {
                    e.Display.DrawLine(li, Color.Silver, BoundaryCurveThickness);
                }
                if (drawPoints)
                {
                    Color color = mode == EditType.BlockEdit ? Color.RoyalBlue : Color.Teal;
                    e.Display.DrawPoints(previewPoints, PointStyle.RoundSimple, color, color, 4, 0, 0, 0, true, true);
                }
                if (mode == EditType.BlockEdit && sameInstanceEdgeLines != null && showHideMode == ShowHideMode.Hidden_ExceptSameBlocks)
                {
                    foreach (Line li in sameInstanceEdgeLines)
                    {
                        e.Display.DrawLine(li, Color.LightGray, 1);
                    }
                }
            }
        }
        /// <summary>清空全部几何与定位点，并把 ZoomBoundingBox 复位为空。编辑结束（InEditUI.Clear 链）时调用。</summary>
        public void Clear()
        {
            previewEdges = null;
            previewPoints = null;
            m_MenuLocationPoints = null;
            sameInstanceEdgeLines = null;
            ZoomBoundingBox = BoundingBox.Empty;
        }
        /// <summary>把包围盒的 8 个角点存为菜单定位点，供 GetBoundingBoxTopCenter 投影求菜单位置。</summary>
        void SetMenuLocationPoints(BoundingBox value)
        {
            m_MenuLocationPoints = value.GetCorners();
        }
        /// <summary>把包围盒的 12 条边各拆成两端 10% 的小段，组成“角标”式线框（共 24 段），并滤掉长度近似为 0 的退化段。</summary>
        static Line[] GetPreviewEdges(BoundingBox box)
        {
            return new Line[]
            {
                new Line(box.PointAt(0, 0, 0), box.PointAt(0.1, 0, 0)),new Line(box.PointAt(0.9, 0, 0), box.PointAt(1, 0, 0)),
                new Line(box.PointAt(0, 0, 0), box.PointAt(0, 0.1, 0)),new Line(box.PointAt(0, 0.9, 0), box.PointAt(0, 1, 0)),
                new Line(box.PointAt(1, 0.1, 0), box.PointAt(1, 0, 0)),new Line(box.PointAt(1, 1, 0), box.PointAt(1, 0.9, 0)),
                new Line(box.PointAt(0.1, 1, 0), box.PointAt(0, 1, 0)),new Line(box.PointAt(1, 1, 0), box.PointAt(0.9, 1, 0)),

                new Line(box.PointAt(0, 0, 0), box.PointAt(0, 0, 0.1)),new Line(box.PointAt(0, 0, 0.9), box.PointAt(0, 0, 1)),
                new Line(box.PointAt(1, 0, 0), box.PointAt(1, 0, 0.1)),new Line(box.PointAt(1, 0, 0.9), box.PointAt(1, 0, 1)),
                new Line(box.PointAt(1, 1, 0), box.PointAt(1, 1, 0.1)),new Line(box.PointAt(1, 1, 0.9), box.PointAt(1, 1, 1)),
                new Line(box.PointAt(0, 1, 0), box.PointAt(0, 1, 0.1)),new Line(box.PointAt(0, 1, 0.9), box.PointAt(0, 1, 1)),

                new Line(box.PointAt(0, 0, 1), box.PointAt(0.1, 0, 1)),new Line(box.PointAt(0.9, 0, 1), box.PointAt(1, 0, 1)),
                new Line(box.PointAt(0, 0, 1), box.PointAt(0, 0.1, 1)),new Line(box.PointAt(0, 0.9, 1), box.PointAt(0, 1, 1)),
                new Line(box.PointAt(1, 0.1, 1), box.PointAt(1, 0, 1)),new Line(box.PointAt(1, 1, 1), box.PointAt(1, 0.9, 1)),
                new Line(box.PointAt(0.1, 1, 1), box.PointAt(0, 1, 1)),new Line(box.PointAt(1, 1, 1), box.PointAt(0.9, 1, 1)),

            }.Where(x => x.Length > 0.00001).ToArray();
        }
        /// <summary>判断平面是否“不与世界轴对齐”：X/Y 轴各分量的绝对值之和超过 1 即认为 CPlane 被旋转过，此时才值得按 CPlane 求包围盒。</summary>
        static bool NotPerpPlane(Plane plane)
        {
            return Math.Abs(plane.XAxis.X) + Math.Abs(plane.XAxis.Y) + Math.Abs(plane.XAxis.Z) > 1.000001 ||
                Math.Abs(plane.YAxis.X) + Math.Abs(plane.YAxis.Y) + Math.Abs(plane.YAxis.Z) > 1.000001;
        }
        /// <summary>GetPreviewEdges 的 Box 重载：用于已投影到 CPlane 的 Box，生成同样的 24 段角标线。</summary>
        static Line[] GetPreviewEdges(Box box)
        {
            return new Line[]
            {
                new Line(box.PointAt(0, 0, 0), box.PointAt(0.1, 0, 0)),new Line(box.PointAt(0.9, 0, 0), box.PointAt(1, 0, 0)),
                new Line(box.PointAt(0, 0, 0), box.PointAt(0, 0.1, 0)),new Line(box.PointAt(0, 0.9, 0), box.PointAt(0, 1, 0)),
                new Line(box.PointAt(1, 0.1, 0), box.PointAt(1, 0, 0)),new Line(box.PointAt(1, 1, 0), box.PointAt(1, 0.9, 0)),
                new Line(box.PointAt(0.1, 1, 0), box.PointAt(0, 1, 0)),new Line(box.PointAt(1, 1, 0), box.PointAt(0.9, 1, 0)),

                new Line(box.PointAt(0, 0, 0), box.PointAt(0, 0, 0.1)),new Line(box.PointAt(0, 0, 0.9), box.PointAt(0, 0, 1)),
                new Line(box.PointAt(1, 0, 0), box.PointAt(1, 0, 0.1)),new Line(box.PointAt(1, 0, 0.9), box.PointAt(1, 0, 1)),
                new Line(box.PointAt(1, 1, 0), box.PointAt(1, 1, 0.1)),new Line(box.PointAt(1, 1, 0.9), box.PointAt(1, 1, 1)),
                new Line(box.PointAt(0, 1, 0), box.PointAt(0, 1, 0.1)),new Line(box.PointAt(0, 1, 0.9), box.PointAt(0, 1, 1)),

                new Line(box.PointAt(0, 0, 1), box.PointAt(0.1, 0, 1)),new Line(box.PointAt(0.9, 0, 1), box.PointAt(1, 0, 1)),
                new Line(box.PointAt(0, 0, 1), box.PointAt(0, 0.1, 1)),new Line(box.PointAt(0, 0.9, 1), box.PointAt(0, 1, 1)),
                new Line(box.PointAt(1, 0.1, 1), box.PointAt(1, 0, 1)),new Line(box.PointAt(1, 1, 1), box.PointAt(1, 0.9, 1)),
                new Line(box.PointAt(0.1, 1, 1), box.PointAt(0, 1, 1)),new Line(box.PointAt(1, 1, 1), box.PointAt(0.9, 1, 1)),

            }.Where(x => x.Length > 0.00001).ToArray();
        }
    }
}
