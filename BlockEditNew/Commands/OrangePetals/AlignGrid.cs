/*
 * 文件：BlockEditNew/Commands/OrangePetals/AlignGrid.cs
 * 职责：把 Mesh 顶点（可选整个图块实例）吸附到指定步长的网格平面，并可按当前 CPlane 或 WorldXY 对齐。
 * 全局位置：OrangePetals 独立对齐工具，与图块/组编辑事务无关；由按钮或命令 AlignGrid 触发，直接改写 Mesh、重建图块定义或重新放置实例。
 * 关键概念：roundNumber 是网格步长；Round 系列方法先把点换算到对齐平面局部坐标、按步长取整，再换算回世界坐标；OnlyMesh 只接受“全部由 Mesh 组成且变换为刚体”的实例。
 * 注意事项：修改图块时走“删除定义 -> 按原对象重建定义”的路径，会改变定义索引且只保留原定义内的 Mesh；读取布尔选项时要留意 NoBlock/Include、Cplane/WorldXY 的取值方向。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// AlignGrid 命令实现；把网格顶点或图块实例吸附到给定步长的栅格平面上，便于模型对齐与模块化。
    /// </summary>
    /// <remarks>命令把对齐平面与步长保存为实例字段（alignPlane / roundNumber）供多个 Round 重载共享，因此这些方法不可重入。</remarks>
    public class AlignGrid : Command
    {
        /// <summary>构造时记录命令单例。</summary>
        public AlignGrid()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("732b47a4-d191-47c7-b3ef-0b8a7d52cc14");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static AlignGrid Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "AlignGrid";
        /// <summary>
        /// 命令主流程：读取对齐平面、是否含图块、网格步长；对选中的 Mesh 逐顶点取整，对符合条件的图块实例则先对齐其定义内全部 Mesh，再按取整后的位置平面重建并重新插入实例，最后选中所有新/改物体。
        /// </summary>
        /// <remarks>
        /// 可疑点（只记录未改）：if (referenceGeometries != null || referenceGeometries.Length &gt; 0) 用了逻辑或，includeBlock 为 false 时 referenceGeometries 恒为 null，会因求值 null.Length 抛 NullReferenceException（疑似应为 &amp;&amp;）；Replace 之后仍把旧 ObjectId 收集进 newIDs；重建定义时会丢失原定义中非 Mesh 的对象。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.AlignGrid);
            CommandSetting commandSetting = new CommandSetting(doc,  "Align Setting", this);
            commandSetting.AddBool("AlignPlane", true, "Cplane", "WorldXY");
            commandSetting.AddBool("Block", true, "NoBlock", "Include");
            commandSetting.AddDouble("RoundNumber", 1, 0.0001, 100000);
            commandSetting.LoopSetting();
            bool useWorldPlane = commandSetting.GetBool("AlignPlane");
            bool includeBlock = commandSetting.GetBool("Block");
            roundNumber = commandSetting.GetDouble("RoundNumber");
            if (useWorldPlane) alignPlane = Plane.WorldXY;
            else alignPlane = doc.Views.ActiveView.ActiveViewport.ConstructionPlane();
            ObjRef[] objsMesh;
            ObjRef[] referenceGeometries = null;
            Result result;
            if (includeBlock)
            {
                result = RhinoGet.GetMultipleObjects("Select Blocks and Mesh", false, ObjectType.AnyObject, out ObjRef[] objsAny);
                if (result == Result.Success)
                {
                    referenceGeometries = objsAny.
                        Where(x => x.Object().ObjectType == ObjectType.InstanceReference).
                        Where(x => OnlyMesh(doc, (InstanceReferenceGeometry)x.Geometry())).
                        ToArray();
                    objsMesh = objsAny.Where(x => x.Object().ObjectType == ObjectType.Mesh).ToArray();
                }
                else objsMesh = null;
            }
            else
            {
                result = RhinoGet.GetMultipleObjects("Select Meshes", false, ObjectType.Mesh, out objsMesh);
                if (result != Result.Success) return Result.Nothing;
            }
            List<Guid> newIDs = new List<Guid>();
            bool nothing = true;
            if (objsMesh != null)
            {
                foreach (ObjRef objMesh in objsMesh)
                {
                    Mesh mesh = objMesh.Mesh();
                    AlignOneMesh(alignPlane, ref mesh);
                    doc.Objects.Replace(objMesh.ObjectId, mesh);
                    newIDs.Add(objMesh.ObjectId);
                }
                nothing = false;
            }
            if (referenceGeometries != null || referenceGeometries.Length > 0)
            {
                Dictionary<Guid, int> ids = new Dictionary<Guid, int>();
                foreach (ObjRef referenceGeoRef in referenceGeometries)
                {
                    InstanceReferenceGeometry referenceGeo = referenceGeoRef.Geometry() as InstanceReferenceGeometry;
                    InstanceDefinition definition = doc.InstanceDefinitions.FindId(referenceGeo.ParentIdefId);
                    int index;
                    if (!ids.ContainsKey(referenceGeo.ParentIdefId))
                    {
                        List<Mesh> meshesInDifition = new List<Mesh>();
                        List<ObjectAttributes> attributes = new List<ObjectAttributes>();
                        //Align Definition
                        foreach (RhinoObject objMeshInDefinition in definition.GetObjects())
                        {
                            attributes.Add(objMeshInDefinition.Attributes);
                            if (objMeshInDefinition.Geometry is Mesh mesh)
                            {
                                AlignOneMesh(Plane.WorldXY, ref mesh);
                                meshesInDifition.Add(mesh);
                            }
                        }
                        string name = definition.Name;
                        doc.InstanceDefinitions.Delete(definition);
                        index = doc.InstanceDefinitions.Add(name, "", Point3d.Origin, meshesInDifition, attributes);
                        ids.Add(referenceGeo.ParentIdefId, index);
                    }
                    else
                    {
                        index = ids[referenceGeo.ParentIdefId];
                    }
                    //Align Reference
                    Plane blockPlane = Plane.WorldXY;
                    blockPlane.Transform(referenceGeo.Xform);
                    Point3d origin = Round(blockPlane.Origin);
                    double multi = Math.Max(roundNumber, 1);
                    Point3d xDir = Round(origin + blockPlane.XAxis * multi);
                    Point3d yDir = Round(origin + blockPlane.YAxis * multi);
                    blockPlane = new Plane(origin, xDir, yDir);
                    if (blockPlane.IsValid)
                    {
                        newIDs.Add(doc.Objects.AddInstanceObject(index, Transform.PlaneToPlane(Plane.WorldXY, blockPlane), referenceGeoRef.Object().Attributes));
                        doc.Objects.Delete(referenceGeoRef, true);
                    }
                }
                nothing = false;
            }
            doc.Objects.Select(newIDs);
            if (nothing)
            {
                RhinoApp.WriteLine("No Valid Object Selected");
            }
            return Result.Success;
        }
        /// <summary>网格步长，来自 RoundNumber 选项，供 Round 系列方法与图块原点取整使用。</summary>
        double roundNumber = 1;
        /// <summary>本次运行使用的对齐平面：WorldXY，或活动视口的 ConstructionPlane。</summary>
        Plane alignPlane = Plane.WorldXY;
        /// <summary>把 Mesh 的每个顶点按给定平面做步长取整，就地改写网格顶点表；mesh 为 null 时直接返回。</summary>
        void AlignOneMesh(Plane plane, ref Mesh mesh)
        {
            if (mesh == null) return;
            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                mesh.Vertices.SetVertex(i, Round(mesh.Vertices[i], plane));
            }
        }
        /// <summary>把点换算到给定平面的局部坐标系，按 roundNumber 对三个坐标分别四舍五入，再换算回世界坐标。</summary>
        Point3d Round(Point3d pt, Plane plane)
        {
            plane.RemapToPlaneSpace(pt, out Point3d ptPlane);
            ptPlane.X = Math.Round(ptPlane.X / roundNumber) * roundNumber;
            ptPlane.Y = Math.Round(ptPlane.Y / roundNumber) * roundNumber;
            ptPlane.Z = Math.Round(ptPlane.Z / roundNumber) * roundNumber;
            return plane.PointAt(ptPlane.X, ptPlane.Y, ptPlane.Z);
        }
        /// <summary>与 Round(Point3d, Plane) 等价，但固定使用命令当前的对齐平面 alignPlane。</summary>
        Point3d Round(Point3d pt)
        {
            alignPlane.RemapToPlaneSpace(pt, out Point3d ptPlane);
            ptPlane.X = Math.Round(ptPlane.X / roundNumber) * roundNumber;
            ptPlane.Y = Math.Round(ptPlane.Y / roundNumber) * roundNumber;
            ptPlane.Z = Math.Round(ptPlane.Z / roundNumber) * roundNumber;
            return alignPlane.PointAt(ptPlane.X, ptPlane.Y, ptPlane.Z);
        }
        /// <summary>
        /// 判断图块实例是否适合自动对齐：要求其变换为刚体（无缩放/错切），且定义内所有对象都是 Mesh。
        /// </summary>
        /// <remarks>FindId 未命中时 definition 为 null，随后 GetObjects 会抛异常，上游未做防御。</remarks>
        bool OnlyMesh(RhinoDoc doc, InstanceReferenceGeometry reference)
        {
            if (reference.Xform.IsRigid(0.0000001) == TransformRigidType.NotRigid) return false;
            InstanceDefinition definition = doc.InstanceDefinitions.FindId(reference.ParentIdefId);
            return null == definition.GetObjects().FirstOrDefault(x => x.ObjectType != ObjectType.Mesh);
        }
    }
}
