/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs
 * 职责：把选中的物体沿世界 Z 轴挪动，使其包围盒底面中心落到用户指定的“地面”物体上；
 *       文件末尾还定义了供其它命令复用的 AdditionalCommandsHelper。
 * 全局位置：独立辅助命令 GroundObjects，由命令行或菜单按钮触发；不进入 ProcessStack；
 *           AdditionalCommandsHelper（曲线离散化、取组员）被其它辅助命令跨文件调用。
 * 关键概念：地面由 Brep/Extrusion/Surface/Mesh 提供，闭合曲线会先离散成 Mesh；落点取包围盒水平中心 (0.5, 0.5, 0)，
 *           再与地面求交并计算纯 Z 方向平移；同组物体作为整体一起移动。
 * 注意事项：组分支按 |Z| 最大挑交点、单体分支按 Z 最大挑交点，两者口径不一致；
 *           命令体带有 TODO: complete command；求交无结果时以原落点回退，物体实际不平移。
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

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "GroundObjects"：让用户先选“要放置的物体”、再选“作为地面的物体”，
    /// 然后把前者在 Z 方向平移到后者表面；成组物体会整体平移以免被拆散。
    /// </summary>
    public class GroundObjectsCommand : Command
    {
        /// <summary>命令单例，由构造函数写入。</summary>
        static GroundObjectsCommand _instance;
        /// <summary>
        /// 保存当前命令对象到静态字段 _instance。
        /// </summary>
        public GroundObjectsCommand()
        {
            _instance = this;
        }
        public override Guid Id => new Guid("4144967e-f0ef-4a4f-988a-caaa903c4086");

        /// <summary>命令单例，需在命令执行前由 Rhino 实例化。</summary>
        public static GroundObjectsCommand Instance
        {
            get { return _instance; }
        }

        /// <summary>
        /// 命令英文名 "GroundObjects"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName
        {
            get { return "GroundObjects"; }
        }

        /// <summary>
        /// 命令入口：两次选取（待放置物体、地面物体）后，把地面几何整理成 Brep 列表与 Mesh 列表，
        /// 然后对每个待放置物体求包围盒水平中心到地面的投影交点并计算平移；同组物体只处理一次。
        /// </summary>
        /// <returns>地面无法解析为任何有效几何时返回 Nothing；两次选取任一取消返回 Cancel；否则 Success。</returns>
        /// <remarks>副作用：直接 Transform 文档物体（保留属性）；已在 groupIds 中登记过的组成员会被跳过。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.GroundObjectsCommand);
            // TODO: complete command.
            Result result = RhinoGet.GetMultipleObjects(Localize.SelectObjectsToPutOnGround, false, ObjectType.AnyObject, out ObjRef[] objRefs);
            if (result == Result.Success)
            {
                doc.Objects.Select(objRefs, false);
                doc.Views.Redraw();
                result = RhinoGet.GetMultipleObjects(Localize.SelectObjectsAsGround, false, ObjectType.AnyObject, out ObjRef[] tarRefs);
                if (result == Result.Success)
                {
                    doc.Objects.Select(tarRefs, false);
                    doc.Views.Redraw();

                    List<Brep> groundBreps = new List<Brep>();
                    List<Mesh> groundMeshes = new List<Mesh>();
                    foreach (ObjRef objRef in tarRefs)
                    {
                        GeometryBase geo = objRef.Geometry();
                        if (geo != null)
                        {
                            switch (geo)
                            {
                                default:
                                    break;
                                case Brep bp:
                                    groundBreps.Add(bp);
                                    break;
                                case Extrusion ex:
                                    groundBreps.Add(ex.ToBrep());
                                    break;
                                case Surface srf:
                                    groundBreps.Add(srf.ToBrep());
                                    break;
                                case Curve crv:
                                    if (crv.IsClosed)
                                    {
                                        groundMeshes.Add(Mesh.CreateFromClosedPolyline(AdditionalCommandsHelper.CastCurveToPolyline(crv)));
                                    }
                                    break;
                                case Mesh mesh:
                                    groundMeshes.Add(mesh);
                                    break;
                            }
                        }
                    }

                    if (groundBreps.Count + groundMeshes.Count == 0)
                    {
                        RhinoApp.WriteLine(Localize.InvalidObjectsAsGround);
                        return Result.Nothing;
                    }

                    HashSet<Guid> groupIds = new HashSet<Guid>();

                    foreach (ObjRef objRef in objRefs)
                    {
                        GeometryBase geo = objRef.Geometry();
                        if (groupIds.Contains(objRef.ObjectId) || geo == null)
                        {
                            //pass dealed group members
                            continue;
                        }

                        AdditionalCommandsHelper.GetGroupsObj(doc, objRef, out List<RhinoObject> groupMembers, out List<Guid> ids);
                        if (groupMembers.Count > 1)
                        {
                            //Deal With Group
                            BoundingBox box = BoundingBox.Empty;
                            foreach (RhinoObject rhinoObject in groupMembers) box.Union(rhinoObject.Geometry.GetBoundingBox(true));
                            groupIds.UnionWith(ids);

                            Point3d pt = box.PointAt(0.5, 0.5, 0);
                            Point3d[] pts = new Point3d[1] { pt };
                            List<Point3d> pts2 = new List<Point3d>();
                            var range1 = Rhino.Geometry.Intersect.Intersection.ProjectPointsToBreps(groundBreps, pts, Vector3d.ZAxis, 0.001);
                            if (range1 != null) pts2.AddRange(range1);
                            var range2 = Rhino.Geometry.Intersect.Intersection.ProjectPointsToMeshes(groundMeshes, pts, Vector3d.ZAxis, 0.001);
                            if (range2 != null) pts2.AddRange(range2);
                            if (pts2.Count == 0) pts2.Add(pt);
                            Point3d pt2 = pts2.OrderBy(x => Math.Abs(x.Z)).Last();
                            Transform trans = Transform.Translation(pt2 - pt);

                            foreach (RhinoObject rhinoObject in groupMembers) doc.Objects.Transform(rhinoObject, trans, true);
                        }
                        else
                        {
                            BoundingBox box = geo.GetBoundingBox(true);
                            Point3d pt = box.PointAt(0.5, 0.5, 0);
                            Point3d[] pts = new Point3d[1] { pt };
                            List<Point3d> pts2 = new List<Point3d>();
                            var range1 = Rhino.Geometry.Intersect.Intersection.ProjectPointsToBreps(groundBreps, pts, Vector3d.ZAxis, 0.001);
                            if (range1 != null) pts2.AddRange(range1);
                            var range2 = Rhino.Geometry.Intersect.Intersection.ProjectPointsToMeshes(groundMeshes, pts, Vector3d.ZAxis, 0.001);
                            if (range2 != null) pts2.AddRange(range2);
                            if (pts2.Count == 0) pts2.Add(pt);
                            Point3d pt2 = pts2.OrderBy(x => x.Z).Last();
                            doc.Objects.Transform(objRef, Transform.Translation(pt2 - pt), true);

                        }

                    }
                }
                else return Result.Cancel;
            }
            else return Result.Cancel;

            return Result.Success;
        }
    }


    /// <summary>
    /// 辅助命令共用的静态工具集：提供曲线转多段线与“取物体所在组的全部成员”两个功能。
    /// 目前被 GroundObjects 使用，也被其它 Auxiliary/OrangePetals 命令复用。
    /// </summary>
    static class AdditionalCommandsHelper
    {
        /// <summary>曲线离散为多段线时使用的角度容差（弧度）。</summary>
        public const double angleTolerange = 0.01;
        /// <summary>
        /// convert nurbs curve to polyline
        /// automaticly analysis the curvature and tolerance
        /// </summary>
        /// <param name="curve"></param>
        /// <returns></returns>
        /// <summary>
        /// 把曲线转为多段线：优先直接取原生 Polyline；否则用 NURBS 控制多边形的最小边长推算容差，
        /// 调用 ToPolyline 离散后再取其控制多边形；闭合曲线若离散结果不闭合则强制首尾重合。
        /// </summary>
        /// <returns>curve 为 null 时返回 null，否则返回近似多段线。</returns>
        public static Polyline CastCurveToPolyline(Curve curve)
        {
            if (curve == null) return null;
            if (!curve.TryGetPolyline(out Polyline polyline))
            {
                double minLength = double.MaxValue;
                Polyline controlPolygon = curve.ToNurbsCurve().ToNurbsCurve().Points.ControlPolygon();
                for (int i = 1; i < controlPolygon.Count; i++)
                {
                    double lengthSquare = controlPolygon[i].DistanceToSquared(controlPolygon[i - 1]);
                    if (lengthSquare < minLength)
                    {
                        minLength = lengthSquare;
                    }
                }
                minLength = Math.Sqrt(minLength);
                //polyline = curve.ToNurbsCurve().Points.ControlPolygon();
                polyline = curve.ToPolyline(minLength * 0.1, angleTolerange, minLength * 0.1, 0).ToNurbsCurve().Points.ControlPolygon();
                if (curve.IsClosed && !polyline.IsClosed) polyline.Last = polyline.First;
            }
            return polyline;
        }

        /// <summary>
        /// 取 objRef 所引用的物体所属的所有 Rhino 组，汇总全部组员并按 Id 去重，
        /// 通过 out 参数返回成员物体与 Id 列表；物体不属于任何组时返回两个空列表。
        /// </summary>
        public static void GetGroupsObj(RhinoDoc doc, ObjRef objRef, out List<RhinoObject> groupMembers, out List<Guid> guids)
        {
            groupMembers = new List<RhinoObject>();
            guids = new List<Guid>();
            RhinoObject obj = objRef.Object();
            int[] groupList = obj.GetGroupList();
            if (groupList != null)
            {
                foreach (int groupIndex in groupList)
                {
                    foreach (RhinoObject obj0 in doc.Groups.GroupMembers(groupIndex))
                    {
                        if (!guids.Contains(obj0.Id))
                        {
                            guids.Add(obj0.Id);
                            groupMembers.Add(obj0);
                        }
                    }
                }
            }
        }
    }
}
