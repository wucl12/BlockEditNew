/*
 * 文件：BlockEditNew/Commands/OrangePetals/IsPlanar.cs
 * 职责：检测曲线是否平面；若非平面，则让用户指定一个平面，把曲线的所有 NURBS 控制点投影到该平面上再替换原物体。
 * 全局位置：OrangePetals 独立小工具，不参与图块/组编辑；由按钮或命令触发，直接修改文档中的曲线物体。
 * 关键概念：Curve.IsPlanar(tolerance) 的容差语义；NurbsCurve.Points 的控制点索引与权重；Plane.ClosestPoint 的投影。
 * 注意事项：EnglishName 为 IsPlanarCurve，与类名及 ButtonType.IsPlanar 不同，属既有外部契约不能改；投影会重排控制点，可能显著改变原曲线形状。
 */
using System;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// “平面化曲线”命令；先用容差判定所选曲线是否平面，非平面时询问目标平面并把 NURBS 控制点投影上去。
    /// </summary>
    public class IsPlanar : Command
    {
        /// <summary>命令单例的静态后备字段，由构造函数赋值。</summary>
        static IsPlanar _instance;
        /// <summary>构造时记录命令单例。</summary>
        public IsPlanar()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("74b18fa1-7578-4cf9-af89-9e7e51f45759");
        /// <summary>当前命令实例（只读访问器）。</summary>
        public static IsPlanar Instance
        {
            get { return _instance; }
        }
        /// <summary>命令行中显示与调用的英文命令名（注意与类名不同，见文件头）。</summary>
        public override string EnglishName
        {
            get { return "IsPlanarCurve"; }
        }
        /// <summary>
        /// 读取/询问 PlanarTolerance 后选择一条曲线；容差小于等于 0 用曲线自身默认精度判定，否则用给定容差。
        /// 若判定为非平面，则要求拾取一个平面，把曲线转为 NURBS 后逐点按权重投影到该平面，最后 Replace 原物体。
        /// </summary>
        /// <remarks>
        /// 副作用：写入 RhinoApp 命令行、可能替换文档物体（含 Undo）。取消平面拾取或曲线选择时返回 Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.IsPlanar);
            CommandSetting setting = new CommandSetting(doc, "Planar Curve Setting", this);
            setting.AddDouble("PlanarTolerance", 0, 0);
            setting.LoopSetting();
            double tolerance = setting.GetDouble("PlanarTolerance");
            setting.Dispose();

            Result result;
            result = RhinoGet.GetOneObject("Select crv to be tested", false, ObjectType.Curve, out ObjRef crvObj);
            if (result == Result.Success)
            {
                Curve crv = crvObj.Curve();
                bool planar;
                if (tolerance <= 0) planar = crv.IsPlanar();
                else planar = crv.IsPlanar(tolerance);
                RhinoApp.WriteLine(string.Format("Planar = {0}", planar));
                if (!planar)
                {
                    result = RhinoGet.GetPlane(out Plane plane);
                    if (result == Result.Success)
                    {
                        NurbsCurve ncrv = crv.ToNurbsCurve();
                        for (int i = 0; i < ncrv.Points.Count; i++)
                        {
                            ncrv.Points.GetPoint(i, out Point3d pt);
                            double w = ncrv.Points.GetWeight(i);
                            ncrv.Points.SetPoint(i, plane.ClosestPoint(pt), w);
                        }
                        doc.Objects.Replace(crvObj, ncrv);
                    }
                    else return Result.Nothing;
                }
            }
            else return Result.Nothing;
            return Result.Success;
        }
    }
}
