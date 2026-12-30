/*
 * 文件：BlockEditNew/Commands/OrangePetals/SelContain.cs
 * 职责：实现透明选择命令 SelContain——把包围在其他物体内部（按包围盒中心判定）的对象选出来。
 * 全局位置：OrangePetals 独立选择工具，可通过 CommandStyle(Transparent) 在其它命令运行途中执行；继承 SelCommand，由 Rhino 遍历候选物体并回调 SelFilter。
 * 关键概念：先用当前已选物体构造 ContainMent 容器（实体用 Brep.IsPointInside，闭合曲面用射线，闭合曲线投影后用 Curve.Contains），再在 SelFilter 中测试每个候选的中心点。
 * 注意事项：容器只认 Curve/Surface/Brep/Extrusion 且必须闭合或为实体；SetCurveContain 会对传入曲线做 Transform，存在就地改写文档几何的风险，见该方法的 remarks。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Commands.OrangePetals
{
    [CommandStyle(Style.Transparent)]
    /// <summary>
    /// SelContain 是透明的“选择被包含物体”命令；用当前选中物体构造容器，再让 Rhino 对所有候选物体调用 SelFilter 判定其包围盒中心是否落入任一容器。
    /// </summary>
    /// <remarks>
    /// CommandStyle(Style.Transparent) 允许在其它命令运行途中执行；继承 SelCommand 后 Rhino 负责遍历与最终选择，本类只提供过滤逻辑。
    /// </remarks>
    public class SelContain : SelCommand
    {
        /// <summary>构造时记录命令单例；实例本身还缓存上次构造的容器列表。</summary>
        public SelContain()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("a0479767-9ac6-47b7-b88a-0c6757a0dd7f");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static SelContain Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "SelContain";
        /// <summary>
        /// 清空上一次的容器缓存，用当前选中物体重新构造 ContainMent 列表，然后取消所有选择，等待 Rhino 以透明方式对候选物体逐一回调 SelFilter。
        /// </summary>
        /// <remarks>副作用：改写 contains 缓存与文档选择集；没有可识别的容器时仍返回 Success。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.SelContain);
            contains.Clear();
            foreach (RhinoObject obj in doc.Objects.GetSelectedObjects(false, false).Where(x => IsContainObject(x)))
            {
                contains.Add(new ContainMent(obj));
            }
            doc.Objects.UnselectAll();
            return Result.Success;
        }
        /// <summary>本次运行构造的容器列表；由 RunCommand 填充，SelFilter 只读遍历。</summary>
        readonly List<ContainMent> contains = new List<ContainMent>();
        /// <summary>判断物体类型是否可作为容器：曲线、曲面、Brep、挤出体四类。</summary>
        bool IsContainObject(RhinoObject rhObj)
        {
            switch (rhObj.ObjectType)
            {
                case ObjectType.Curve:
                case ObjectType.Surface:
                case ObjectType.Brep:
                case ObjectType.Extrusion:
                    return true;
            }
            return false;
        }
        /// <summary>
        /// SelCommand 的过滤回调：取候选物体的精确包围盒中心，若落在任一容器内且不是容器自身，则判定为“被包含”。
        /// </summary>
        /// <remarks>以包围盒中心代表整个物体，对细长或非凸物体可能误判。</remarks>
        protected override bool SelFilter(RhinoObject rhObj)
        {
            Point3d pt = rhObj.Geometry.GetBoundingBox(true).Center;
            foreach (ContainMent ment in contains)
            {
                if ((!ment.Same(rhObj)) && ment.Contain(pt)) return true;
            }
            return false;
        }
        /// <summary>
        /// 单个容器的判定器，按物体类型选择三种包含检测策略：实体（Solid）用 Brep.IsPointInside；闭合但非实体的曲面用射线往返判定（ray）；闭合曲线则投影到拟合平面后用 Curve.Contains。
        /// </summary>
        /// <remarks>构造时算好 Brep/Curve 与平面并缓存；同一容器会被多个候选点的 SelFilter 复用。</remarks>
        class ContainMent
        {
            readonly Guid id;
            bool Solid = false;
            bool ray = false;
            Plane plane;
            readonly Brep containBrep;
            Curve containCurve;
            /// <summary>判断物体是否为构造本容器的那个物体，用于在 SelFilter 中排除容器自身。</summary>
            public bool Same(RhinoObject obj)
            {
                return obj.Id == id;
            }
            /// <summary>容器是否构造成功：Solid 模式要求有效 Brep，ray 模式要求 Brep 与有效平面，曲线模式要求有效平面与曲线。</summary>
            public bool Valid
            {
                get
                {
                    if (Solid)
                    {
                        return containBrep != null;
                    }
                    else if (ray)
                    {
                        return containBrep != null && plane.IsValid;
                    }
                    else
                    {
                        return plane.IsValid && containCurve != null;
                    }
                }
            }
            /// <summary>
            /// 按 ObjectType 分派构造：实体曲面/挤出体/Brep 走 Solid 分支，闭合但非实体的曲面走 ray 分支，单环轮廓走曲线分支；无法处理时留空使 Valid 为 false。
            /// </summary>
            /// <remarks>可疑点：曲面非闭合且非实体时直接取 srf.ToBrep().Loops[0]，Loops 为空会抛 IndexOutOfRange。此处只记录，未改动。</remarks>
            public ContainMent(RhinoObject obj)
            {
                id = obj.Id;
                switch (obj.ObjectType)
                {
                    case ObjectType.Curve:
                        {
                            Curve crv = obj.Geometry as Curve;
                            SetCurveContain(crv);
                            Solid = false;
                            return;
                        }
                    case ObjectType.Surface:
                        {
                            Surface srf = obj.Geometry as Surface;
                            if (srf.IsSolid)
                            {
                                containBrep = srf.ToBrep();
                                Solid = true;
                                return;
                            }
                            else if (srf.IsClosed(0) || srf.IsClosed(1))
                            {
                                ray = true;
                                Interval Us = srf.Domain(0);
                                Interval Vs = srf.Domain(1);
                                Point3d[] pts = new Point3d[]
                                    {
                                srf.PointAt(Us.T0, Vs.T0),
                                srf.PointAt(Us.T1, Vs.T1),
                                srf.PointAt(Us.T0, Vs.T1),
                                srf.PointAt(Us.T1, Vs.T0),
                                    };
                                if (Plane.FitPlaneToPoints(pts, out plane) == PlaneFitResult.Failure)
                                {
                                    plane = Plane.Unset;
                                    return;
                                }
                                containBrep = srf.ToBrep();
                                Solid = false;
                                return;
                            }
                            else
                            {
                                SetCurveContain(srf.ToBrep().Loops[0].To3dCurve());
                                return;
                            }
                        }
                    case ObjectType.Extrusion:
                        {
                            Extrusion extrusion = obj.Geometry as Extrusion;
                            if (extrusion.IsSolid)
                            {
                                containBrep = extrusion.ToBrep();
                                Solid = true;
                                return;
                            }
                            return;
                        }
                    case ObjectType.Brep:
                        {
                            Brep brep = obj.Geometry as Brep;
                            if (brep.IsSolid)
                            {
                                containBrep = brep;
                                Solid = true;
                                return;
                            }
                            else if (brep.Surfaces.Count == 1)
                            {
                                if (brep.Loops.Count == 1)
                                {
                                    SetCurveContain(brep.Loops[0].To3dCurve());
                                    return;
                                }
                                else
                                {
                                    Surface srf = brep.Surfaces[0];
                                    ray = true;
                                    Interval Us = srf.Domain(0);
                                    Interval Vs = srf.Domain(1);
                                    Point3d[] pts = new Point3d[]
                                        {
                                        srf.PointAt(Us.T0, Vs.T0),
                                        srf.PointAt(Us.T1, Vs.T1),
                                        srf.PointAt(Us.T0, Vs.T1),
                                        srf.PointAt(Us.T1, Vs.T0),
                                        };
                                    if (Plane.FitPlaneToPoints(pts, out plane) == PlaneFitResult.Failure)
                                    {
                                        plane = Plane.Unset;
                                        return;
                                    }
                                    containBrep = brep;
                                    Solid = false;
                                    return;
                                }
                            }
                            else return;
                        }
                }
            }
            /// <summary>
            /// 把闭合曲线拟合出一个平面并投影上去，作为后续 Curve.Contains 的判定基准；曲线不闭合或无法拟合平面时把 plane 置为 Unset 使容器失效。
            /// </summary>
            /// <remarks>
            /// 可疑点：直接对传入的 Curve 调用 Transform（就地改写）；当传入的是文档物体自身的几何时可能污染模型。此处只记录，未改动。
            /// </remarks>
            private void SetCurveContain(Curve crv)
            {
                if (crv == null || (!crv.IsClosed) || Plane.FitPlaneToPoints(crv.ToNurbsCurve().Points.ControlPolygon(), out plane) == PlaneFitResult.Failure)
                {
                    plane = Plane.Unset;
                    return;
                }
                Transform transform = Transform.PlanarProjection(plane);
                crv.Transform(transform);
                containCurve = crv;
                Solid = false;
                ray = false;
            }
            /// <summary>
            /// 判断点是否在容器内：Solid 用 Brep.IsPointInside；ray 模式分别沿平面法线正反两侧发射单次射线，命中任一方向即视为在上方或下方；曲线模式用 Curve.Contains 并接受 Inside/Coincident。
            /// </summary>
            public bool Contain(Point3d pt)
            {
                if (Valid)
                {
                    if (Solid)
                    {
                        return containBrep.IsPointInside(pt, 0.00001, false);
                    }
                    else
                    {
                        if (ray)
                        {
                            Ray3d ray = new Ray3d(pt + plane.Normal, -plane.Normal);
                            GeometryBase[] geos = new GeometryBase[] { containBrep };
                            Point3d[] result = Rhino.Geometry.Intersect.Intersection.RayShoot(ray, geos, 1);
                            if (result != null) return true;
                            ray = new Ray3d(pt, plane.Normal);
                            result = Rhino.Geometry.Intersect.Intersection.RayShoot(ray, geos, 1);
                            return result != null;
                        }
                        else
                        {
                            PointContainment pointContainment = containCurve.Contains(pt, plane, 0.00001);
                            return pointContainment == PointContainment.Inside || pointContainment == PointContainment.Coincident;
                        }
                    }
                }
                return false;
            }
        }
    }
}
