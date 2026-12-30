/*
 * 文件：BlockEditNew/Commands/OrangePetals/Scatter.cs
 * 职责：按目标 Mesh/Brep 的面积做加权随机撒点，把源几何（或整组、整个图块实例）复制摆放上去，支持随机自转与是否保持 Z 轴。
 * 全局位置：OrangePetals 独立放置工具，与图块/组编辑事务无关；由按钮或命令 Scatter 触发，先实时预览、选项确认后再烘焙进文档。
 * 关键概念：GetTransforms 用面积占比决定每个三角面撒多少个点，并在面内用重心坐标随机取点与法线；transform 统一由 PlaneToPlane(WorldXY, plane) 生成；seed 保证可复现。
 * 注意事项：预览由 PreviewSolidWires 托管，取消/结束时必须 Clear 并停用；命令入口已调用 Usage.Mark。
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
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// Scatter 命令实现；在目标网格/曲面/闭合曲线上随机布置源几何的副本，常用于铺装、散布构件。
    /// </summary>
    /// <remarks>命令实例持有预览 conduit；静态变换工具方法（GetTransforms 等）不依赖实例状态，可被其它命令复用。</remarks>
    public class Scatter : Command
    {
        static Scatter _instance;
        /// <summary>构造时记录命令单例并创建预览 conduit（默认未启用）。</summary>
        public Scatter()
        {
            _instance = this;
            this.conduit = new PreviewSolidWires();
        }
        /// <summary>预览用的 DisplayConduit；命令运行期间加入待撒几何，取消或完成后 Clear 并停用。</summary>
        private readonly PreviewSolidWires conduit; 
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("6734634a-50c4-427f-8385-f31c4f76891b");
        /// <summary>当前命令实例（只读访问器）。</summary>
        public static Scatter Instance
        {
            get { return _instance; }
        }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName
        {
            get { return "Scatter"; }
        }
        /// <summary>
        /// 命令主流程：依次选择源几何与目标几何，把目标归一为 Brep/Mesh（闭合曲线先 MakeClosed 再转网格），收集源几何（成组时取整组成员），随后用 GetOption 循环调整数量/种子/是否旋转/是否保持 Z 轴并实时预览，确认后调用 BakeResult 烘焙。
        /// </summary>
        /// <remarks>
        /// 注意：keepZAxis 只读取默认值、确认后未写回 Settings；对 Curve 目标调用 MakeClosed 会就地改写目标几何。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.Scatter);
            Result result;
            result = RhinoGet.GetOneObject("Select Scattor Geometry", false, ObjectType.AnyObject, out ObjRef geoObj);
            if (result == Result.Success)
            {
                doc.Objects.Select(geoObj, false);
                doc.Views.Redraw();
                result = RhinoGet.GetOneObject("Select Target Geometry", false, ObjectType.AnyObject, out ObjRef targetObj);
                if (result == Result.Success)
                {
                    doc.Objects.Select(targetObj, false);
                    GeometryBase target = targetObj.Geometry();
                    if (target == null) return Result.Failure;
                    Brep targetBrep = null;
                    Mesh targetMesh = null;
                    switch (target.ObjectType)
                    {
                        case ObjectType.Brep:
                            targetBrep = target as Brep;
                            break;
                        case ObjectType.Curve:
                            Curve curve = target as Curve;
                            curve.MakeClosed(0);
                            Polyline pl = CastCurveToPolyline(curve);
                            targetMesh = Mesh.CreateFromClosedPolyline(pl);
                            if (targetMesh == null)
                            {
                                RhinoApp.WriteLine("Cannot Get Mesh From Input Curve");
                                return Result.Failure;
                            }
                            break;
                        case ObjectType.Mesh:
                            targetMesh = target as Mesh;
                            break;
                        case ObjectType.Surface:
                            Surface srf = target as Surface;
                            targetBrep = srf.ToBrep();
                            break;
                        case ObjectType.Extrusion:
                            Extrusion extrusion = target as Extrusion;
                            targetBrep = extrusion.ToBrep();
                            break;
                        default:
                            RhinoApp.WriteLine("Cannot Get TargetGeo From " + target.ObjectType.ToString());
                            return Result.Failure;
                    }
                    this.conduit.Clear();
                    conduit.Enabled = true;
                    //获取Scattor几何体列表
                    List<GeometryBase> geosToScattor = new List<GeometryBase>();
                    List<ObjectAttributes> geosAttributes = new List<ObjectAttributes>();
                    GetGroupsObj(doc, geoObj, out List<RhinoObject> groupMembers, out List<Guid> groupIds);
                    if (groupMembers.Count > 1)
                    {
                        foreach (RhinoObject obj in groupMembers)
                        {
                            geosToScattor.Add(obj.Geometry);
                            doc.Objects.Select(obj.Id, true);
                            geosAttributes.Add(obj.Attributes);
                        }
                    }
                    else
                    {
                        geosToScattor.Add(geoObj.Geometry());
                        geosAttributes.Add(geoObj.Object().Attributes);
                    }
                    /*
                    int[] groupsBelong = geoObj.Object().GetGroupList();
                    if(groupsBelong!=null)
                    {
                        //From Geometry is Group
                        HashSet<Guid> ids = new HashSet<Guid>();
                        foreach (int groupIndex in groupsBelong)
                        {
                            foreach(RhinoObject obj in doc.Groups.GroupMembers(groupIndex))
                            {
                                if(!ids.Contains(obj.Id))
                                {
                                    ids.Add(obj.Id);
                                    geosToScattor.Add(obj.Geometry);
                                    doc.Objects.Select(obj.Id, true);
                                    geosAttributes.Add(obj.Attributes);
                                }
                            }
                        }
                        
                    }
                    else
                    {
                        geosToScattor.Add(geoObj.Geometry());
                        geosAttributes.Add(geoObj.Object().Attributes);
                    }*/
                    //获取Scattor几何体列表
                    BoundingBox box = BoundingBox.Empty;
                    foreach (GeometryBase geometry in geosToScattor)
                    {
                        box.Union(geometry.GetBoundingBox(true));
                    }
                    List<Transform> transes = new List<Transform>();
                    doc.Views.Redraw();
                    Random randomSeed = new Random();
                    int scattorCount = base.Settings.GetInteger("scattorCount", 10);
                    int seed = randomSeed.Next(100);
                    bool scattorRotate = base.Settings.GetBool("scattorRotate", true);
                    bool keepZAxis = base.Settings.GetBool("keepZAxis", true);
                    OptionInteger optionCount = new OptionInteger(scattorCount, 1, 100000);
                    OptionInteger optionSeed = new OptionInteger(seed, 0, 100000);
                    OptionToggle optionRotate = new OptionToggle(scattorRotate, "Rigid", "Rotate");
                    OptionToggle optionZAxis = new OptionToggle(keepZAxis, "KeepZAxis", "FlowZAxis");
                    GetOption gp = new GetOption();
                    gp.SetCommandPrompt("ScattorOption:");
                    gp.AcceptNothing(true);
                    if (!PreviewResult(doc, scattorRotate, keepZAxis, scattorCount, box, geosToScattor, targetBrep, targetMesh, seed, ref transes))
                    {
                        this.conduit.Clear();
                        conduit.Enabled = false;
                        return Result.Failure;
                    }
                    for (; ; )
                    {
                        gp.ClearCommandOptions();
                        int indexScattorCount = gp.AddOptionInteger("ScattorCount", ref optionCount);
                        int indexScattorSeed = gp.AddOptionInteger("RandomSeed", ref optionSeed);
                        int indexKeepZAxis = gp.AddOptionToggle("KeepZAxis", ref optionZAxis);
                        int indexScattorRotate = gp.AddOptionToggle("IfRotate", ref optionRotate);
                        GetResult res = gp.Get();
                        if (res == GetResult.Option)
                        {
                            CommandLineOption option = gp.Option();
                            if (option != null)
                            {
                                if (option.Index == indexScattorCount)
                                {
                                    scattorCount = optionCount.CurrentValue;
                                }
                                else if (option.Index == indexScattorRotate)
                                {
                                    scattorRotate = optionRotate.CurrentValue;
                                }
                                else if (option.Index == indexScattorSeed)
                                {
                                    seed = optionSeed.CurrentValue;
                                }
                                else if (option.Index == indexKeepZAxis)
                                {
                                    keepZAxis = optionZAxis.CurrentValue;
                                }
                                doc.Views.Redraw();
                                PreviewResult(doc, scattorRotate, keepZAxis, scattorCount, box, geosToScattor, targetBrep, targetMesh, seed, ref transes);
                            }
                            continue;
                        }
                        if (res != GetResult.Nothing)
                        {
                            this.conduit.Clear();
                            conduit.Enabled = false;
                            return Result.Cancel;
                        }
                        break;
                    }
                    base.Settings.SetInteger("scattorCount", scattorCount);
                    base.Settings.SetBool("scattorRotate", scattorRotate);
                    BakeResult(doc, transes, geosAttributes);
                    optionCount.Dispose();
                    optionRotate.Dispose();
                    optionZAxis.Dispose();
                    optionSeed.Dispose();
                    this.conduit.Clear();
                    conduit.Enabled = false;
                    return Result.Success;
                }
                else return result;
            }
            else return result;
        }
        /// <summary>
        /// 按预览得到的变换列表烘焙结果：对每个变换用 doc.Objects.Transform(ObjectId, trans, false) 生成一份保留原物的变换副本；源物体多于一个时，还会为本次变换新建一个组并把该组的所有副本加入其中。
        /// </summary>
        private void BakeResult(RhinoDoc doc, List<Transform> transes, List<ObjectAttributes> geosAttributes)
        {
            foreach (Transform trans in transes)
            {
                //int i = 0;
                int groupIndex = -1;
                if (geosAttributes.Count > 1)
                {
                    //there is group to deal with
                    groupIndex = doc.Groups.Add();
                }
                foreach (ObjectAttributes attr in geosAttributes)
                {
                    Guid newid = doc.Objects.Transform(attr.ObjectId, trans, false);
                    ObjectAttributes attributes = attr.Duplicate();
                    if (groupIndex != -1)
                    {
                        attributes.RemoveFromAllGroups();
                        attributes.AddToGroup(groupIndex);
                    }
                    doc.Objects.ModifyAttributes(newid, attributes, true);
                }
            }
        }
        /// <summary>把一份几何及其在每个变换下的副本加入预览 conduit；返回基础几何是否被接受（类型不受支持时返回 false）。</summary>
        /// <remarks>副本只加入 conduit 而不释放，统一由 conduit.Clear 处理；conduit 内保存的是引用，调用方不要在预览期间 Dispose。</remarks>
        private bool PreviewGeometry(GeometryBase geo, List<Transform> transes)
        {
            if (this.conduit.AddPreviewGeometry(geo))
            {
                foreach (Transform trans in transes)
                {
                    GeometryBase geoPreview = geo.Duplicate();
                    geoPreview.Transform(trans);
                    this.conduit.AddPreviewGeometry(geoPreview);
                }
                return true;
            }
            else return false;
        }
        /// <summary>
        /// 清理旧预览并按当前参数重算变换：Brep 目标先三角化、Mesh 目标直接采样；随后把源几何（图块实例会递归展开）在每种变换下复制并加入预览。返回是否至少加入了一份几何，供调用方判断是否中止。
        /// </summary>
        /// <remarks>副作用：改写 transes、重设 conduit 内容并重绘视图；失败时打印提示。</remarks>
        private bool PreviewResult(RhinoDoc doc, bool rotate, bool keepZAxis, int count, BoundingBox box, List<GeometryBase> geosToScattor, Brep targetBrep, Mesh targetMesh, int seed, ref List<Transform> transes)
        {
            this.conduit.Clear();
            bool hasObject = false;
            if (targetBrep != null) transes = GetTransforms(rotate, keepZAxis, count, box.PointAt(0.5, 0.5, 0), targetBrep, seed);
            else transes = GetTransforms(rotate, keepZAxis, count, box.PointAt(0.5, 0.5, 0), targetMesh, seed);
            foreach (GeometryBase ge in geosToScattor)
            {
                if (ge.ObjectType == ObjectType.InstanceReference)
                {
                    InstanceReferenceGeometry instance = ge as InstanceReferenceGeometry;
                    InstanceDefinition instanceDefinition = doc.InstanceDefinitions.FindId(instance.ParentIdefId);
                    List<GeometryBase> geosInInstance = new List<GeometryBase>();
                    GetGeosFromInstance(doc, instanceDefinition, instance.Xform, ref geosInInstance);
                    foreach (GeometryBase geo in geosInInstance)
                    {
                        bool previewSuccess = PreviewGeometry(geo, transes);
                        hasObject = hasObject || previewSuccess;
                    }
                }
                else hasObject = PreviewGeometry(ge, transes) || hasObject;
            }
            doc.Views.Redraw();
            if (!hasObject)
            {
                RhinoApp.WriteLine("No Object Can Be Transformed");
                return false;
            }
            else return true;
        }
        /// <summary>曲线离散化时的角度容差（弧度），供 CastCurveToPolyline 使用。</summary>
        public const double angleTolerange = 0.01;
        /// <summary>
        /// convert nurbs curve to polyline
        /// automaticly analysis the curvature and tolerance
        /// </summary>
        /// <remarks>
        /// 中文补充：先尝试直接取多段线；失败时以控制多边形最短边长作为容差调用 ToPolyline 离散化，闭合曲线还会把末点补回首点以保持闭合。
        /// </remarks>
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
        /// 递归展开图块定义：把定义内每个非实例对象 Duplicate 后乘以累积 transform 加入结果；嵌套图块把父变换与子实例变换相乘后继续递归。
        /// </summary>
        /// <remarks>展开的是几何副本，因此调用方可安全变换或 Dispose；返回值通过 ref 列表累积。</remarks>
        public static void GetGeosFromInstance(RhinoDoc doc, InstanceDefinition instance, Transform transform, ref List<GeometryBase> geos)
        {
            foreach (RhinoObject obj in instance.GetObjects())
            {
                if (obj.ObjectType == ObjectType.InstanceReference)
                {
                    InstanceReferenceGeometry subInstance = obj.Geometry as InstanceReferenceGeometry;
                    InstanceDefinition subInstanceDefinition = doc.InstanceDefinitions.FindId(subInstance.ParentIdefId);
                    GetGeosFromInstance(doc, subInstanceDefinition, transform * subInstance.Xform, ref geos);
                }
                else
                {
                    GeometryBase geo = obj.DuplicateGeometry();
                    geo.Transform(transform);
                    geos.Add(geo);
                }
            }
        }
        /// <summary>
        /// 在三角网格上按面积加权撒 count 个点并生成摆放变换：先把四边面三角化，随机打乱面序，按“面积/平均份”决定每个面放几个点，再在面内用重心坐标随机取点、按 keepZAxis 选择世界 Z 或面法线，最后与源坐标系的 PlaneToPlane 得到变换。
        /// </summary>
        /// <remarks>
        /// 可疑点：AreaMassProperties.Compute(mesh,...).Area 未判空；fraction = totalArea / count 在 count 为 0 时会得到无穷大（命令选项下限为 1，正常不会触发）。此处只记录，未改动。
        /// </remarks>
        public static List<Transform> GetTransforms(bool rotate, bool keepZAxis, int count, Point3d from, Mesh mesh, int seed)
        {
            Random random = new Random(seed);
            List<Transform> transes = new List<Transform>();
            mesh.Faces.ConvertQuadsToTriangles();
            mesh.Faces.CullDegenerateFaces();
            mesh.Compact();
            //Below Code From 
            //https://discourse.mcneel.com/t/populate-geometry-in-rhinocommon/75724/5
            List<double> areas = new List<double>();
            int cc = mesh.Faces.Count;
            for (int i = 0; i < cc; i++)
            {
                Point3d p0 = mesh.Vertices[mesh.Faces[i].A];
                Point3d p1 = mesh.Vertices[mesh.Faces[i].B];
                Point3d p2 = mesh.Vertices[mesh.Faces[i].C];
                Vector3d cp = Vector3d.CrossProduct(p0 - p1, p2 - p1);
                areas.Add(0.5 * cp.Length);
            }
            List<Plane> planes = new List<Plane>();
            double totalArea = AreaMassProperties.Compute(mesh, true, false, false, false).Area;
            double fraction = totalArea / count;
            double resto = 0;
            int[] faceRange = Enumerable.Range(0, cc).ToArray();
            for (int i = 0; i < cc; i++)
            {
                int index1 = random.Next(cc);
                int index2 = random.Next(cc);
                int t = faceRange[index2];
                faceRange[index2] = faceRange[index1];
                faceRange[index1] = t;
            }
            foreach (int i in faceRange)
            {
                double nn = Math.Floor((areas[i] + resto) / fraction);
                for (int j = 0; j < nn; j++)
                {
                    double par0 = Math.Pow(random.NextDouble(), 1.5);
                    double par1 = Math.Pow(random.NextDouble(), 1.5);
                    double par2 = Math.Pow(random.NextDouble(), 1.5);
                    double tot = 1 / (par0 + par1 + par2);
                    par0 *= tot;
                    par1 *= tot;
                    par2 *= tot;
                    Vector3d normal;
                    if (keepZAxis) normal = Vector3d.ZAxis;
                    else normal = mesh.NormalAt(i, par0, par1, par2, 0);
                    Point3d pt = mesh.PointAt(i, par0, par1, par2, 0);
                    planes.Add(new Plane(pt, normal));
                }
                resto += areas[i] - nn * fraction;
            }
            //Code From Done!!
            count = Math.Min(planes.Count, count);
            for (int i = 0; i < count; i++)
            {
                Plane planeFrom = Plane.WorldXY;
                if (rotate) planeFrom.Rotate(6.28 * random.NextDouble(), Vector3d.ZAxis);
                planeFrom.Origin = from;
                transes.Add(Transform.PlaneToPlane(planeFrom, planes[i]));
            }
            return transes;
        }
        /// <summary>把 Brep 以 QualityRenderMesh 参数网格化后，委托给 Mesh 版 GetTransforms 采样。</summary>
        /// <remarks>可疑点：Mesh.CreateFromBrep 返回 null 或空数组时，mesh.Append 可能抛异常。此处只记录，未改动。</remarks>
        public static List<Transform> GetTransforms(bool rotate, bool keepZAxis, int count, Point3d from, Brep brep, int seed)
        {
            Mesh[] meshes = Mesh.CreateFromBrep(brep, MeshingParameters.QualityRenderMesh);
            Mesh mesh = new Mesh();
            mesh.Append(meshes);
            return GetTransforms(rotate, keepZAxis, count, from, mesh, seed);
        }
        /// <summary>
        /// Surface 版撒点重载：用 FrameAt(random, random) 在参数域内均匀取点并生成坐标架（keepZAxis 时把 Z 轴改回世界 Z），再与源坐标系配对成变换。
        /// </summary>
        /// <remarks>当前文件内未被调用；参数域为 0..1 时才真正均匀。</remarks>
        public static List<Transform> GetTransforms(bool rotate, bool keepZAxis, int count, Point3d from, Surface surface, int seed)
        {
            Random random = new Random(seed);
            List<Transform> transes = new List<Transform>();
            List<Plane> planes = new List<Plane>();
            for (int i = 0; i < count; i++)
            {
                surface.FrameAt(random.NextDouble(), random.NextDouble(), out Plane planeTo);
                if (keepZAxis) planeTo.ZAxis = Vector3d.ZAxis;
                planes.Add(planeTo);
            }
            for (int i = 0; i < count; i++)
            {
                Plane planeFrom = Plane.WorldXY;
                if (rotate) planeFrom.Rotate(6.28 * random.NextDouble(), Vector3d.ZAxis);
                planeFrom.Origin = from;
                transes.Add(Transform.PlaneToPlane(planeFrom, planes[i]));
            }
            return transes;
        }
        /// <summary>
        /// 收集物体所属所有组的成员：遍历 obj 的组列表，用 guids 去重后把成员追加到 groupMembers。
        /// </summary>
        /// <remarks>物体不属于任何组时两个输出列表均为空；返回顺序为“组列表顺序 + 组内成员顺序”。</remarks>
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
