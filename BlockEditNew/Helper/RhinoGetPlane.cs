/*
 * 文件：BlockEditNew/Helper/RhinoGetPlane.cs
 * 职责：提供“分三步取一个平面”的命令行向导，以及平面旋转/绘制相关的几何与显示辅助。
 * 全局位置：编辑态“改原点”流程中 OriginHelper_Block.GetChangeOriginTransform 在用户选择“用平面”时调用 RhinoGetPlane.GetPlane；向导内部依赖 CommandSetting 同级的 GetPoint 派生类与 Localize 文案。
 * 关键概念：GetPlaneUtils（本地化转发 + DrawPlane + 保持原点旋转轴）、RhinoGetPlane.GetPlane（原点→X 轴→Y 轴三段交互）、GetPlaneOrigin/GetPlaneXAxis/GetPlaneYAxis（GetPoint 子类，MouseMove 实时重算、DynamicDraw 实时预览）。
 * 注意事项：Plane 是 struct，Set_Y/RotatePlaneX/Y 的就地修改只作用于副本；任一步取消都返回 Plane.Unset；选项比较用英文名（englishName == GetPlaneUtils.WorldXY 等），因此文案随语言变化时必须同步。
 */
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 平面取点交互的公用零件：转发平面相关的本地化文案，提供在视口里画平面示意网格的 DrawPlane，
    /// 以及保持原点、只旋转 X 或 Y 轴的三个纯几何辅助方法。RhinoGetPlane 与三个 GetPoint 子类都依赖它。
    /// </summary>
    static class GetPlaneUtils
    {
        /// <summary>“世界 XY 平面”文案，同时作为命令行选项的英文名参与结果比较。</summary>
        public static string WorldXY => Localize.WorldXY;
        /// <summary>“世界 ZX 平面”文案，兼作选项识别名。</summary>
        public static string WorldZX => Localize.WorldZX;
        /// <summary>“世界 YZ 平面”文案，兼作选项识别名。</summary>
        public static string WorldYZ => Localize.WorldYZ;
        /// <summary>取平面原点步骤的命令行提示。</summary>
        public static string OriginOfPlane => Localize.OriginOfPlane;
        /// <summary>取 Y 轴方向步骤的命令行提示。</summary>
        public static string PlaneYAxis => Localize.PlaneYAxisDirection;
        /// <summary>取 X 轴方向步骤的命令行提示。</summary>
        public static string PlaneXAxis => Localize.PlaneXAxisDirection;
        /// <summary>“平行于世界 XY 平面”选项文案，兼作选项识别名。</summary>
        public static string ParallelXY => Localize.ParallelXY;
        /// <summary>“平行于世界 YZ 平面”选项文案，兼作选项识别名。</summary>
        public static string ParallelYZ => Localize.ParallelYZ;
        /// <summary>“平行于世界 ZX 平面”选项文案，兼作选项识别名。</summary>
        public static string ParallelZX => Localize.ParallelZX;
        /// <summary>“平行于工作平面”选项文案，兼作选项识别名。</summary>
        public static string ParallelGrid => Localize.ParallelGrid;
        /// <summary>
        /// 在视口里把平面画成 11×11 的示意网格：普通格线为灰色，X 轴画深红并带箭头、Y 轴画深绿并带箭头。
        /// 供三个 GetPoint 子类的 DynamicDraw 做实时预览。
        /// </summary>
        /// <param name="pl">目标显示管线。</param>
        /// <param name="vp">用于换算“屏幕约 20 像素”对应的世界尺寸，使网格不随缩放消失。</param>
        /// <param name="p">要绘制的平面，假定原点有效。</param>
        /// <remarks>只做绘制、不修改文档；vp.GetWorldToScreenScale 失败时静默返回。</remarks>
        public static void DrawPlane(DisplayPipeline pl, RhinoViewport vp, Plane p)
        {
            if (!vp.GetWorldToScreenScale(p.Origin, out double pixelsPerUnit))
            {
                return;
            }
            double num = 10.0;
            if (num * pixelsPerUnit < 20.0)
            {
                num = 20.0 / pixelsPerUnit;
            }
            num *= 0.2;
            int num2 = -5;
            do
            {
                Point3d from = p.PointAt(-5.0 * num, num2 * num);
                Point3d to = p.PointAt(5.0 * num, num2 * num);
                if (num2 == 0)
                {
                    Point3d origin = p.Origin;
                    Point3d point3d = p.PointAt(5.5 * num, num2 * num);
                    Point3d point3d2 = p.PointAt(5.0 * num, (num2 - 0.25) * num);
                    Point3d point3d3 = p.PointAt(5.0 * num, (num2 + 0.25) * num);
                    pl.DrawLine(from, origin, Color.Gray);
                    pl.DrawLine(origin, to, Color.DarkRed, 3);
                    pl.DrawPolygon(new Point3d[3]
                    {
                point3d2,
                point3d,
                point3d3
                    }, Color.DarkRed, filled: true);
                }
                else
                {
                    pl.DrawLine(from, to, Color.Gray);
                }
                num2++;
            }
            while (num2 <= 5);
            int num3 = -5;
            do
            {
                Point3d from2 = p.PointAt(num3 * num, -5.0 * num);
                Point3d to2 = p.PointAt(num3 * num, 5.0 * num);
                if (num3 == 0)
                {
                    Point3d origin2 = p.Origin;
                    Point3d point3d4 = p.PointAt(num3 * num, 5.5 * num);
                    Point3d point3d5 = p.PointAt((num3 - 0.25) * num, 5.0 * num);
                    Point3d point3d6 = p.PointAt((num3 + 0.25) * num, 5.0 * num);
                    pl.DrawLine(from2, origin2, Color.Gray);
                    pl.DrawLine(origin2, to2, Color.DarkGreen, 3);
                    pl.DrawPolygon(new Point3d[3]
                    {
                point3d5,
                point3d4,
                point3d6
                    }, Color.DarkGreen, filled: true);
                }
                else
                {
                    pl.DrawLine(from2, to2, Color.Gray);
                }
                num3++;
            }
            while (num3 <= 5);
        }
        /// <summary>
        /// 在保持原点、并把 y_axis 单位化后作为新 Y 轴的前提下重建直角坐标系；
        /// 通过比较原 X 轴与新算出的 X 轴是否反向来决定整体取反，使新 Z 轴尽量延续原平面的朝向。
        /// </summary>
        /// <param name="P">基准平面，其 ZAxis 参与叉乘以确定新 X 轴。</param>
        /// <param name="y_axis">期望的新 Y 轴方向，无需单位化。</param>
        /// <returns>调整后的平面（就是就地修改后的 P）。</returns>
        /// <remarks>会就地改写 P 的三条轴；y_axis 为零向量时结果未定义，调用方需自行过滤。</remarks>
        public static Plane Set_Y(Plane P, Vector3d y_axis)
        {
            Vector3d vector3d = Vector3d.CrossProduct(y_axis, P.ZAxis);
            Vector3d vector3d2 = Vector3d.CrossProduct(vector3d, y_axis);
            _ = vector3d.Unitize();
            _ = y_axis.Unitize();
            _ = vector3d2.Unitize();
            if (P.XAxis.IsParallelTo(vector3d, Math.PI / 2.0) < 0)
            {
                P.XAxis = -vector3d;
                P.YAxis = y_axis;
                P.ZAxis = -vector3d2;
            }
            else
            {
                P.XAxis = vector3d;
                P.YAxis = y_axis;
                P.ZAxis = vector3d2;
            }
            return P;
        }
        /// <summary>原点不动，把 Y 轴指向给定点来重建平面；点与原点重合时原样返回输入平面。</summary>
        /// <param name="plane">基准平面（struct，按值传入，不污染调用者）。</param>
        /// <param name="pt">决定新 Y 轴方向的世界坐标点。</param>
        /// <returns>新平面；退化输入时返回原 plane。</returns>
        public static Plane RotatePlaneY(Plane plane, Point3d pt)
        {
            Vector3d y_axis = pt - plane.Origin;
            if (y_axis.IsZero)
            {
                return plane;
            }
            return Set_Y(plane, y_axis);
        }
        /// <summary>绕平面原点把 X 轴旋转到指向给定点，其余两轴随之旋转；点与原点重合时原样返回。</summary>
        /// <param name="plane">基准平面（struct，按值传入，就地变换的只是副本）。</param>
        /// <param name="pt">决定新 X 轴方向的世界坐标点。</param>
        /// <returns>旋转后的平面；退化输入时返回原 plane。</returns>
        public static Plane RotatePlaneX(Plane plane, Point3d pt)
        {
            Vector3d endDirection = pt - plane.Origin;
            if (endDirection.IsZero)
            {
                return plane;
            }
            Transform xform = Transform.Rotation(plane.XAxis, endDirection, plane.Origin);
            _ = plane.Transform(xform);
            return plane;
        }
    }
    /// <summary>
    /// 三段式“取平面”向导：先取原点（任意点，或直接选世界 XY/YZ/ZX），再取 X 轴方向（任意点，或选平行于工作平面/世界平面），最后点选 Y 轴方向。
    /// 任一步取消都返回 Plane.Unset；编辑态的“改原点”流程通过 OriginHelper_Block 调用它。
    /// </summary>
    static class RhinoGetPlane
    {
        /// <summary>依次弹出“平面原点 → X 轴方向 → Y 轴方向”三个交互步骤并组装出最终平面。</summary>
        /// <returns>用户选定的平面；任一步按 Esc、或返回非点结果时得到 Plane.Unset。</returns>
        /// <remarks>
        /// 副作用：占用命令行做交互；前两步的选项若被选中，会直接用对应世界/平行平面提前返回，跳过后续步骤。
        /// </remarks>
        public static Plane GetPlane()
        {
            Plane plane = Plane.Unset;
            GetPlaneOrigin getPlaneOrigin = new GetPlaneOrigin();
            switch (getPlaneOrigin.Get())
            {
                case GetResult.Point:
                    plane = getPlaneOrigin.Plane;
                    plane.Origin = getPlaneOrigin.Point();
                    break;
                case GetResult.Option:
                    {
                        string englishName = getPlaneOrigin.Option().EnglishName;
                        if (englishName == GetPlaneUtils.WorldXY) return Plane.WorldXY;
                        if (englishName == GetPlaneUtils.WorldZX) return Plane.WorldZX;
                        if (englishName == GetPlaneUtils.WorldYZ) return Plane.WorldYZ;
                        break;
                    }
                default:
                    return Plane.Unset;
            }
            Plane plane2 = plane;
            GetPlaneXAxis getPlaneXAxis = new GetPlaneXAxis(plane);
            switch (getPlaneXAxis.Get())
            {
                case GetResult.Point:
                    plane2 = GetPlaneUtils.RotatePlaneX(plane, getPlaneXAxis.Point());
                    break;
                case GetResult.Option:
                    {
                        string englishName2 = getPlaneXAxis.Option().EnglishName;
                        if (englishName2 == GetPlaneUtils.ParallelGrid) return plane;
                        if (englishName2 == GetPlaneUtils.ParallelXY) return new Plane(plane.Origin, Vector3d.XAxis, Vector3d.YAxis);
                        if (englishName2 == GetPlaneUtils.ParallelYZ) return new Plane(plane.Origin, Vector3d.YAxis, Vector3d.ZAxis);
                        if (englishName2 == GetPlaneUtils.ParallelZX) return new Plane(plane.Origin, Vector3d.ZAxis, Vector3d.XAxis);
                        break;
                    }
                default:
                    return Plane.Unset;
            }
            Plane plane3 = plane2;
            GetPlaneYAxis getPlaneYAxis = new GetPlaneYAxis(plane2);
            switch (getPlaneYAxis.Get())
            {
                case GetResult.Point:
                    plane3 = GetPlaneUtils.RotatePlaneY(plane2, getPlaneYAxis.Point());
                    break;
                default:
                    return Plane.Unset;
                case GetResult.Option:
                    break;
            }
            return plane3;
        }
    }
    /// <summary>
    /// 取 X 轴方向的 GetPoint 子类：以原点为基点，鼠标移动时实时旋转平面并在视口预览，
    /// 同时提供“平行于工作平面 / 世界 XY / YZ / ZX”四个快捷选项。
    /// </summary>
    class GetPlaneXAxis : GetPoint
    {
        private Plane m_basis;

        private Plane m_plane;

        /// <summary>当前交互中算出（或回显）的平面；尚无有效点时保持 Plane.Unset。</summary>
        public Plane Plane => m_plane;

        /// <summary>绑定基准平面、注册鼠标移动与动态绘制回调、添加四个平行选项，并把基点固定在该平面上。</summary>
        /// <param name="p">原点与初始坐标系已确定的基准平面。</param>
        public GetPlaneXAxis(Plane p)
        {
            m_basis = Plane.Unset;
            m_plane = Plane.Unset;
            m_basis = p;
            m_plane = p;
            SetCommandPrompt(GetPlaneUtils.PlaneXAxis);
            MouseMove += LocalMouseMove;
            DynamicDraw += LocalDynamicDraw;
            SetBasePoint(p.Origin, showDistanceInStatusBar: false);
            _ = AddOption(GetPlaneUtils.ParallelGrid);
            _ = AddOption(GetPlaneUtils.ParallelXY);
            _ = AddOption(GetPlaneUtils.ParallelYZ);
            _ = AddOption(GetPlaneUtils.ParallelZX);
        }
        /// <summary>鼠标移动回调：按当前点重算 m_plane，使 DynamicDraw 能实时显示新方向。</summary>
        private void LocalMouseMove(object sender, GetPointMouseEventArgs e)
        {
            m_plane = GetPlaneUtils.RotatePlaneX(m_basis, e.Point);
        }
        /// <summary>动态绘制回调：m_plane 有效时在视口里画出平面示意网格与坐标轴。</summary>
        private void LocalDynamicDraw(object sender, GetPointDrawEventArgs e)
        {
            if (m_plane.IsValid)
            {
                GetPlaneUtils.DrawPlane(e.Display, e.Viewport, m_plane);
            }
        }
    }
    /// <summary>
    /// 取 Y 轴方向的 GetPoint 子类：X 轴已定，用 Constrain 把取点限制在过原点、法向为 X 轴的平面内，
    /// 鼠标移动时实时重算 Y 轴并预览；与 GetPlaneXAxis 不同，它不提供平行选项。
    /// </summary>
    class GetPlaneYAxis : GetPoint
    {
        private Plane m_basis;

        private Plane m_plane;

        /// <summary>当前交互中算出（或回显）的平面；尚无有效点时保持 Plane.Unset。</summary>
        public Plane Plane => m_plane;

        /// <summary>
        /// 绑定基准平面并设置回调，同时用 Constrain(new Plane(p.Origin, p.XAxis)) 把取点限制在过原点、以 X 轴为法向的平面内，
        /// 从而保证新 Y 轴始终垂直于既有 X 轴。
        /// </summary>
        /// <param name="p">X 轴方向已确定的平面。</param>
        public GetPlaneYAxis(Plane p)
        {
            m_basis = Plane.Unset;
            m_plane = Plane.Unset;
            m_basis = p;
            m_plane = p;
            SetCommandPrompt(GetPlaneUtils.PlaneYAxis);
            MouseMove += LocalMouseMove;
            DynamicDraw += LocalDynamicDraw;
            SetBasePoint(p.Origin, showDistanceInStatusBar: false);
            _ = Constrain(new Plane(p.Origin, p.XAxis), allowElevator: false);
        }
        /// <summary>鼠标移动回调：按当前点重算 m_plane，使 DynamicDraw 能实时显示新方向。</summary>
        private void LocalMouseMove(object sender, GetPointMouseEventArgs e)
        {
            m_plane = GetPlaneUtils.RotatePlaneY(m_basis, e.Point);
        }
        /// <summary>动态绘制回调：m_plane 有效时在视口里画出平面示意网格与坐标轴。</summary>
        private void LocalDynamicDraw(object sender, GetPointDrawEventArgs e)
        {
            if (m_plane.IsValid)
            {
                GetPlaneUtils.DrawPlane(e.Display, e.Viewport, m_plane);
            }
        }
    }
    /// <summary>
    /// 取平面原点的 GetPoint 子类：默认沿用当前视口工作平面的方向，只把原点移动到鼠标点；
    /// 另提供世界 XY / YZ / ZX 三个选项，选中后直接以世界平面作为结果。
    /// </summary>
    class GetPlaneOrigin : GetPoint
    {
        private Plane m_plane;

        /// <summary>当前交互中算出（或回显）的平面；尚无有效点时保持 Plane.Unset。</summary>
        public Plane Plane => m_plane;

        /// <summary>注册鼠标移动与动态绘制回调，并添加世界 XY/YZ/ZX 三个平面选项。</summary>
        public GetPlaneOrigin()
        {
            m_plane = Plane.Unset;
            SetCommandPrompt(GetPlaneUtils.OriginOfPlane);
            MouseMove += LocalMouseMove;
            DynamicDraw += LocalDynamicDraw;
            _ = AddOption(GetPlaneUtils.WorldXY);
            _ = AddOption(GetPlaneUtils.WorldYZ);
            _ = AddOption(GetPlaneUtils.WorldZX);
        }
        /// <summary>鼠标移动回调：按当前点重算 m_plane，使 DynamicDraw 能实时显示新方向。</summary>
        private void LocalMouseMove(object sender, GetPointMouseEventArgs e)
        {
            m_plane = e.Viewport.ConstructionPlane();
            m_plane.Origin = e.Point;
        }
        /// <summary>动态绘制回调：m_plane 有效时在视口里画出平面示意网格与坐标轴。</summary>
        private void LocalDynamicDraw(object sender, GetPointDrawEventArgs e)
        {
            if (m_plane.IsValid)
            {
                GetPlaneUtils.DrawPlane(e.Display, e.Viewport, m_plane);
            }
        }
    }
}
