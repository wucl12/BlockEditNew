/*
 * 文件：BlockEditNew/Commands/OrangePetals/CurveToColumns.cs
 * 职责：把一组开放曲线沿各自路径扫掠出矩形截面的柱体（柱子），并加盖。
 * 全局位置：独立小工具，不参与编辑事务；命令用 Helper/CommandSetting 收集截面/尺寸参数，通过 PreviewSolidWires 实时预览，确认后把 Brep 逐个加入文档。
 * 关键概念：GetPlane 决定每根柱子的起始截面朝向（CPlane 或曲线垂直帧；再按 CPlaneY / 手绘线 / 沿曲线切线旋转 90° 对齐长轴）；GetColumnes 用 Rectangle3d 作为截面做 CreateFromSweep，再 CapPlanarHoles；width/depth 默认取第一条曲线长度的 1/10。
 * 注意事项：CommandSetting 首轮 settings.Dispose() 后立刻新建第二轮设置，属预期但需配对 Dispose；曲线列表在命令实例上复用，每次 RunCommand 会 Clear；空输入时 crvs[0] 存在越界风险。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// 命令：把选中的开放曲线变成矩形截面柱体，截面方向与尺寸通过命令行选项实时调节并预览。
    /// </summary>
    public class CurveToColumns : Command
    {
        /// <summary>Rhino 构造命令实例时回填静态 Instance 单例。</summary>
        public CurveToColumns()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("b316a3c4-30df-4745-99ae-8650d6c47d1b");
        /// <summary>命令单例，由构造函数回填。</summary>
        public static CurveToColumns Instance { get; private set; }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "CurveToColumns";
        /// <summary>
        /// 命令入口：先按过滤器选一组开放曲线，再用 CommandSetting 询问起始平面朝向与长轴方向（自动/手绘线/沿曲线）；
        /// 随后为每条曲线计算基准平面，第二轮设置询问截面宽深并接上 CommandChangedEvent 做实时预览，确认后把生成的柱体加入文档。
        /// 全程取消或某步失败会沿原 Result 返回。
        /// </summary>
        /// <remarks>副作用：向文档添加 Brep，期间持续刷新预览显示管道。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.CurveToColumns);
            Result result = RhinoGet.GetMultipleObjects("Select Curves To Columns", false, new GetObjectGeometryFilter(Filter), out ObjRef[] refs);
            if (result == Result.Success)
            {
                CommandSetting settings = new CommandSetting(doc, "Column Base Settings", this);
                settings.AddBool("StartPlane", true, "Perp", "CPlane");
                settings.AddBool("PlaneDirection", true, "Manually", "CPlaneY");
                settings.AddBool("ManuallyDirection", true, "AlongCurve", "AsLine");
                settings.LoopSetting();
                bool startPlaneParallelUseCPlane = settings.GetBool("StartPlane");
                bool directionAuto = settings.GetBool("PlaneDirection");
                bool directionManuallAsLine = settings.GetBool("ManuallyDirection");
                settings.Dispose();
                Curve alongCrv;
                Line dirLine;
                if (!directionAuto)
                {
                    if (directionManuallAsLine)
                    {
                        result = RhinoGet.GetLine(out dirLine);
                        alongCrv = null;
                        if (result != Result.Success)
                            return result;
                    }
                    else
                    {
                        result = RhinoGet.GetOneObject("Select Along Curve", false, ObjectType.Curve, out ObjRef crvRef);
                        dirLine = Line.Unset;
                        if (result == Result.Success)
                        {
                            alongCrv = crvRef.Curve();
                        }
                        else return result;
                    }
                }
                else
                {
                    alongCrv = null;
                    dirLine = Line.Unset;
                }
                crvs.Clear();
                basePlanes.Clear();
                foreach (ObjRef objRef in refs)
                {
                    Curve crv = objRef.Curve();
                    Plane basePlane = GetPlane(doc, crv, alongCrv, dirLine, startPlaneParallelUseCPlane, directionAuto, directionManuallAsLine);
                    crvs.Add(crv);
                    basePlanes.Add(basePlane);
                }
                double defaultLength = crvs[0].GetLength() / 10;
                width = defaultLength;
                depth = defaultLength;
                settings = new CommandSetting(doc, "Column Size Settings", this);
                settings.AddDouble("Width", defaultLength, lowLimit: 0);
                settings.AddDouble("Depth", defaultLength, lowLimit: 0);
                settings.CommandChangedEvent += Settings_CommandChangedEvent;
                GetResult re = settings.LoopSetting();
                if (re == GetResult.Cancel) return Result.Cancel;
                foreach (Brep brep in GetColumnes())
                {
                    doc.Objects.AddBrep(brep);
                }
            }
            return result;
        }
        /// <summary>当前截面宽度与深度，由第二轮设置或预览回调刷新。</summary>
        double width, depth;
        /// <summary>本次命令待处理的曲线（与 basePlanes 一一对应），每次 RunCommand 前 Clear。</summary>
        readonly List<Curve> crvs = new List<Curve>();
        /// <summary>每条曲线对应的起始截面平面，由 GetPlane 计算。</summary>
        readonly List<Plane> basePlanes = new List<Plane>();
        /// <summary>
        /// 按当前 width/depth 与每条曲线的基准平面构造矩形截面，沿曲线 CreateFromSweep 生成柱体，并对结果 CapPlanarHoles 封盖。
        /// 宽或深不为正时提前中断，返回已生成的列表。
        /// </summary>
        /// <remarks>仅生成新 Brep，不修改文档；供正式执行与预览回调共用。</remarks>
        List<Brep> GetColumnes()
        {
            List<Brep> breps = new List<Brep>();
            Interval w = new Interval(-width / 2, width / 2);
            Interval h = new Interval(-depth / 2, depth / 2);
            for (int i = 0; i < crvs.Count; i++)
            {
                if (width <= 0 || depth <= 0) break;
                Curve shape = new Rectangle3d(basePlanes[i], w, h).ToNurbsCurve();
                Brep[] bps = Brep.CreateFromSweep(crvs[i], shape, false, 0.001);
                breps.AddRange(bps);
            }
            for (int i = 0; i < breps.Count; i++)
            {
                breps[i] = breps[i].CapPlanarHoles(0.0001);
            }
            return breps;
        }
        /// <summary>
        /// CommandSetting 的选项变化回调：读取最新宽深并清空重算柱体，把每个 Brep 交给预览管道绘制。
        /// 由 LoopSetting 在每次选项变动时触发。
        /// </summary>
        private void Settings_CommandChangedEvent(RhinoDoc doc, CommandSetting setting, PreviewSolidWires previewer)
        {
            width = setting.GetDouble("Width");
            depth = setting.GetDouble("Depth");
            foreach (Brep brep in GetColumnes())
            {
                previewer.AddPreviewGeometry(brep);
            }
        }
        /// <summary>选择过滤器：只接受有效、未闭合的 Curve 物体，避免把闭合轮廓误当成扫掠路径。</summary>
        bool Filter(RhinoObject obj, GeometryBase geo, ComponentIndex index)
        {
            return obj.ObjectType == ObjectType.Curve && geo is Curve crv && crv.IsValid && (!crv.IsClosed);
        }
        /// <summary>
        /// 计算某条曲线的起始截面平面：起点取曲线起点；起始平面要么平行于当前 CPlane，要么取曲线起点的垂直帧。
        /// 然后确定截面的长轴方向——自动模式把 CPlane.Y 投影到该平面上；手动模式使用用户给的方向线或沿曲线切线旋转 90°。
        /// 方向退化（投影后近似为零）时保留原平面。
        /// </summary>
        Plane GetPlane(RhinoDoc doc, Curve crv, Curve alongCrv, Line dirLine, bool startPlaneParallelUseCPlane, bool directionAuto, bool directionManuallAsLine)
        {
            Plane cPlane = doc.Views.ActiveView.ActiveViewport.ConstructionPlane();
            Plane plane;
            if (startPlaneParallelUseCPlane)
            {
                plane = cPlane;
                plane.Origin = crv.PointAtStart;
            }
            else
            {
                crv.PerpendicularFrameAt(crv.Domain.T0, out plane);
            }
            if (directionAuto)
            {
                if (!startPlaneParallelUseCPlane)
                {
                    Vector3d yAix = cPlane.YAxis;
                    yAix.Transform(Transform.PlanarProjection(plane));
                    if (!yAix.IsTiny())
                    {
                        Vector3d xAix = Vector3d.CrossProduct(yAix, plane.Normal);
                        plane = new Plane(plane.Origin, xAix, yAix);
                    }
                }
            }
            else
            {
                Vector3d yAix;
                if (directionManuallAsLine)
                {
                    yAix = dirLine.Direction;
                }
                else
                {
                    alongCrv.ClosestPoint(plane.Origin, out double t);
                    yAix = alongCrv.TangentAt(t);
                    yAix.Rotate(Math.PI / 2, plane.Normal);
                }
                yAix.Transform(Transform.PlanarProjection(plane));
                if (!yAix.IsTiny())
                {
                    Vector3d xAix = Vector3d.CrossProduct(yAix, plane.Normal);
                    plane = new Plane(plane.Origin, xAix, yAix);
                }
            }
            return plane;
        }
    }
}
