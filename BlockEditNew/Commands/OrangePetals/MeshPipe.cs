/*
 * 文件：BlockEditNew/Commands/OrangePetals/MeshPipe.cs
 * 职责：沿一或多条曲线生成圆形截面的 Mesh 管，并在调半径时提供实时线框预览。
 * 全局位置：OrangePetals 独立建模工具；由按钮或命令 MeshPipe 触发，复用 CommandSetting/PreviewSolidWires 做参数循环与预览，结果作为新 Mesh 加入文档并自动选中。
 * 关键概念：CastCurveToPolyline 把曲线离散成多段线；Pipe 用 12 边形截面沿 GetPerpendicularFrames 扫掠，逐环拼接四边形面片。
 * 注意事项：m_PreviewCurves 保存文档曲线引用，只在下次命令开始时 Dispose；面片索引按 12 边硬编码，生成的管不做封口。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// MeshPipe 命令实现；用自绘网格代替 Rhino 的 Pipe，便于控制面数与预览性能。
    /// </summary>
    /// <remarks>持有预览曲线缓存，是命令实例上的可变状态，插件只用单例运行它。</remarks>
    public class MeshPipe : Command
    {
        /// <summary>构造时记录命令单例。</summary>
        public MeshPipe()
        {
            Instance = this;
        }
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static MeshPipe Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "MeshPipe"; 
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("f92291cf-3732-48a4-9429-7e2ca300c053");
        /// <summary>
        /// 选择曲线后重建预览缓存，进入 CommandSetting 的半径参数循环；每次改半径都通过事件重算预览，确认后把生成的 Mesh 管加入文档并整体选中。
        /// </summary>
        /// <remarks>
        /// 副作用：改写 m_PreviewCurves、向文档添加 Mesh 物体并改变选择集；用户取消时返回 Cancel。预览几何由 CommandSetting 内部的 PreviewSolidWires 托管。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.MeshPipe);
            RhinoGet.GetMultipleObjects("Select Curve to create pipe", true, ObjectType.Curve, out ObjRef[] objRefs);
            if (objRefs == null || objRefs.Length == 0)
            {
                RhinoApp.WriteLine("No curves selected.");
                return Result.Cancel;
            }
            foreach (Curve crv in m_PreviewCurves) crv.Dispose();
            m_PreviewCurves.Clear();
            m_PreviewCurves.AddRange(objRefs.Select(x => x.Curve()));
            using (CommandSetting settings = new CommandSetting(doc, "MeshPipeRadius", this, true, true))
            {
                settings.AddDouble("Radius", 10.0, lowLimit: 0.0);
                settings.CommandChangedEvent += Settings_CommandChangedEvent;
                GetResult re = settings.LoopSetting();
                if (re == GetResult.Cancel) return Result.Cancel;
                double radius = settings.GetDouble("Radius");
                List<Guid> newIds = new List<Guid>();
                foreach (Mesh mesh in GetMeshes(m_PreviewCurves, radius))
                {
                    newIds.Add(doc.Objects.AddMesh(mesh));
                }
                doc.Objects.UnselectAll();
                doc.Objects.Select(newIds);
                return Result.Success;
            }
        }
        /// <summary>
        /// 逐条曲线跳过无效与过短（长度小于半径的 1%）者，离散成多段线后统一交给 Pipe 生成管网格；返回空列表表示没有任何有效输入。
        /// </summary>
        /// <remarks>
        /// 可疑点：if (pl != null || pl.IsValid) 用了逻辑或，当 CastCurveToPolyline 返回 null 时仍会求值 pl.IsValid 而抛 NullReferenceException（疑似应为 &amp;&amp;）。此处只记录，未改动。
        /// </remarks>
        List<Mesh> GetMeshes(List<Curve> curves, double radius)
        {
            List<Polyline> polylines = new List<Polyline>();
            foreach (Curve oneCurve in curves)
            {
                if (oneCurve == null || (!oneCurve.IsValid)) continue;
                double length = oneCurve.GetLength();
                if (length < radius * 0.01)
                {
                    RhinoApp.WriteLine($"Input Curve is too Short (Curve Length {length} < Radius/100 {radius * 0.01})");
                    continue;
                }
                Polyline pl = CastCurveToPolyline(oneCurve, radius);
                if (pl != null || pl.IsValid)
                {
                    if (pl.Count < 2)
                    {
                        RhinoApp.WriteLine("Polyline must contains more than 1 vertex");
                        continue;
                    }
                    polylines.Add(pl);
                }
                else
                {
                    RhinoApp.WriteLine("Can not Get Polyline from Curve");
                    continue;
                }
            }
            if (polylines.Count == 0)
            {
                RhinoApp.WriteLine("No valid polylines cast from curves.");
            }
            return Pipe(polylines, radius);
        }
        /// <summary>本次命令缓存的待成管曲线；引用文档几何，Next 次运行时才统一 Dispose，避免重复选择。</summary>
        readonly List<Curve> m_PreviewCurves = new List<Curve>();
        /// <summary>
        /// 挂到 CommandSetting.CommandChangedEvent 的预览回调：按当前 Radius 重新生成管网格并加入预览 conduit。
        /// </summary>
        /// <remarks>每次参数变化都会被调用，依赖 m_PreviewCurves 已被填充。</remarks>
        private void Settings_CommandChangedEvent(RhinoDoc doc, CommandSetting setting, PreviewSolidWires previewer)
        {
            double previewRadius = setting.GetDouble("Radius");
            foreach (Mesh mesh in GetMeshes(m_PreviewCurves, previewRadius))
            {
                previewer.AddPreviewGeometry(mesh);
            }
        }
        /// <summary>
        /// 把曲线转为多段线：本身就带多段线时直接返回，否则按最小线段长度离散化。
        /// </summary>
        Polyline CastCurveToPolyline(Curve curve, double minSegmentLength)
        {
            if (curve == null) return null;
            if (!curve.TryGetPolyline(out Polyline polyline))
            {
                polyline = curve.ToPolyline(minSegmentLength * 0.1, 0.01, minSegmentLength, 0).ToPolyline();
            }
            return polyline;
        }
        /// <summary>批量入口：先构造一次单位圆截面，再对每条多段线调用单条 Pipe 生成网格。</summary>
        List<Mesh> Pipe(List<Polyline> polylines, double Radius)
        {
            Polyline rawPolyline = CreateCircle(Radius);
            List<Mesh> MeshPipes = new List<Mesh>();
            foreach (Polyline polyline in polylines) MeshPipes.Add(Pipe(polyline, rawPolyline));
            return MeshPipes;
        }
        /// <summary>在 WorldXY 平面生成 12 边形近似圆，作为管道截面。</summary>
        Polyline CreateCircle(double radius)
        {
            Vector3d vector0 = new Vector3d(radius, 0, 0);
            List<Point3d> points = new List<Point3d>();
            for (int i = 0; i < 12; i++)
            {
                points.Add(new Point3d(vector0));
                vector0.Rotate(Math.PI / 6, Vector3d.ZAxis);
            }
            return new Polyline(points);
        }
        /// <summary>
        /// 核心扫掠：对多段线拟合 3 次插值 NURBS 曲线，在其垂直坐标架处放置截面圆，逐环按固定 12 边拓扑拼面；多段线闭合时把首环顶点接回尾环以缝合接缝。
        /// </summary>
        /// <remarks>
        /// 面片索引与 12 边截面硬编码绑定；管壁两端不封口。polyline.Count 为 2 时把第二个坐标架参数改为曲线定义域末端，避免参数越界。
        /// </remarks>
        Mesh Pipe(Polyline polyline, Polyline polylineCircle)
        {
            List<Point3d> meshPoints = new List<Point3d>();
            NurbsCurve curve = NurbsCurve.CreateInterpolatedCurve(polyline.ToArray(), 3).ToNurbsCurve();
            List<double> frameParameters = new List<double>();
            for (int t = 0; t < polyline.Count; t++)
            {
                frameParameters.Add(t);
            }
            if (polyline.Count == 2) frameParameters[1] = curve.Domain[1];
            Plane[] frames;
            frames = curve.GetPerpendicularFrames(frameParameters);
            foreach (Plane frame in frames)
            {
                Polyline polyNew = new Polyline(polylineCircle);
                polyNew.Transform(Transform.PlaneToPlane(Plane.WorldXY, frame));
                meshPoints.AddRange(polyNew.ToArray());
            }
            List<int[]> facePtUnits = new List<int[]>()
            {
                new int[4] { 11, 0, 12, 23 }
            };
            for (int n = 0; n < 11; n++)
            {
                facePtUnits.Add(new int[4] { n, n + 1, n + 13, n + 12 });
            }
            Mesh meshPipe = new Mesh();
            meshPipe.Vertices.AddVertices(meshPoints);
            for (int n = 0; n < frames.Length - 1; n++)
            {
                int number = n * 12;
                foreach (int[] unit in facePtUnits)
                {
                    meshPipe.Faces.AddFace(unit[0] + number, unit[1] + number, unit[2] + number, unit[3] + number);
                }
            }
            if (polyline.IsClosed)
            {
                int number = meshPipe.Vertices.Count - 12;
                for (int i = 0; i < 12; i++)
                {
                    meshPipe.Vertices[i] = meshPipe.Vertices[i + number];
                }
            }
            return meshPipe;
        }
    }
}
