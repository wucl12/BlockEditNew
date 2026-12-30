/*
 * 文件：BlockEditNew/Commands/OrangePetals/PreviewSolidWires.cs
 * 职责：可复用的 DisplayConduit 预览容器，收集 Brep/Mesh/Curve/Point 并以黄色线框绘制，同时维护整体包围盒。
 * 全局位置：由 Helper/CommandSetting 的预览机制（CommandChangedEvent）以及 Scatter、CurveToColumns 等命令使用；用于参数调节时即时显示结果。
 * 关键概念：几何所有权归本类，Clear() 会 Dispose 其中所有几何；box 累积所有加入几何的包围盒，供 CalculateBoundingBox 保证预览始终可见。
 * 注意事项：AddPreviewGeometry 对 Brep/Surface/Extrusion 会转成 Brep 并持有；Clear 时 Dispose 这些几何，务必只放入“预览副本”，不要放入仍被文档引用的对象。
 */
using System.Collections.Generic;
using System.Drawing;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 预览用显示管道：命令把待预览的几何放进来，它负责画成黄色线框并撑开包围盒，Clear 时统一释放。
    /// 不参与编辑事务，也不修改文档，纯粹是临时视觉反馈。
    /// </summary>
    class PreviewSolidWires : DisplayConduit
    {
        /// <summary>初始化四个几何容器并把包围盒置为 BoundingBox.Empty。</summary>
        public PreviewSolidWires()
        {
            this.breps = new List<Brep>();
            this.curves = new List<Curve>();
            this.meshs = new List<Mesh>();
            this.points = new List<Rhino.Geometry.Point>();
            this.box = BoundingBox.Empty;
        }
        /// <summary>
        /// 清空并 Dispose 所有已收集的 Brep/Mesh/Curve，清空点集合并复位包围盒。
        /// 由命令在结束预览、取消或重新计算前调用。</summary>
        public void Clear()
        {
            foreach (Brep brep in breps) brep.Dispose();
            this.breps.Clear();
            foreach (Mesh mesh in meshs) mesh.Dispose();
            this.meshs.Clear();
            foreach (Curve curve in curves) curve.Dispose();
            this.curves.Clear();
            this.points.Clear();
            this.box = BoundingBox.Empty;
        }
        /// <summary>已收集的 Brep 预览（Surface/Extrusion 已转 Brep）。</summary>
        public List<Brep> breps;
        /// <summary>已收集的 Mesh 预览。</summary>
        public List<Mesh> meshs;
        /// <summary>已收集的 Curve 预览。</summary>
        public List<Curve> curves;
        /// <summary>已收集的点预览。</summary>
        public List<Rhino.Geometry.Point> points;
        /// <summary>所有加入几何的并集包围盒，用于让视图缩放覆盖预览内容。</summary>
        BoundingBox box;
        /// <summary>
        /// 按几何类型把对象加入对应容器：Brep 直接存，Surface/Extrusion 转为 Brep，Curve/Mesh/Point 原样存。
        /// 无论何种类型都会先把其包围盒并入 box；不支持的类型返回 false 且不加入任何内容。
        /// </summary>
        /// <returns>类型受支持并已加入时为 true，否则 false。</returns>
        public bool AddPreviewGeometry(GeometryBase geometry)
        {
            box.Union(geometry.GetBoundingBox(false));
            switch (geometry.ObjectType)
            {
                case ObjectType.Brep:
                    this.breps.Add(geometry as Brep);
                    return true;
                case ObjectType.Surface:
                    Surface srf = geometry as Surface;
                    this.breps.Add(srf.ToBrep());
                    return true;
                case ObjectType.Extrusion:
                    Extrusion extrusion = geometry as Extrusion;
                    this.breps.Add(extrusion.ToBrep());
                    return true;
                case ObjectType.Curve:
                    this.curves.Add(geometry as Curve);
                    return true;
                case ObjectType.Mesh:
                    this.meshs.Add(geometry as Mesh);
                    return true;
                case ObjectType.Point:
                    this.points.Add(geometry as Rhino.Geometry.Point);
                    return true;
                default:
                    return false;
            }
        }
        /// <summary>把累积的包围盒交给显示管道，使视图缩放能包含所有预览几何。</summary>
        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
        {
            e.IncludeBoundingBox(box);
        }
        /// <summary>
        /// 绘制回调：统一用黄色绘制 Brep/Mesh 线框、Curve 和点；在线框绘制阶段执行，位于真实物体之后。
        /// </summary>
        protected override void PostDrawObjects(DrawEventArgs e)
        {
            foreach (Brep brep in this.breps)
            {
                e.Display.DrawBrepWires(brep, Color.Yellow);
            }
            foreach (Mesh mesh in this.meshs)
            {
                e.Display.DrawMeshWires(mesh, Color.Yellow);
            }
            foreach (Curve crv in this.curves)
            {
                e.Display.DrawCurve(crv, Color.Yellow);
            }
            foreach (Rhino.Geometry.Point point in this.points)
            {
                e.Display.DrawPoint(point.Location, Color.Yellow);
            }
        }
    }
}
