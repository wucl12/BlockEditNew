/*
 * 文件：BlockEditNew/Commands/OrangePetals/ProjectMesh.cs
 * 职责：把选中的 Mesh 顶点沿世界 Z 轴投影到指定的 Brep/Mesh 目标面上，使网格“贴合”目标几何。
 * 全局位置：OrangePetals 独立小工具，与图块/组编辑无关；由按钮或命令 ProjectMesh 触发，直接替换文档中的 Mesh 物体。
 * 关键概念：Intersection.ProjectPointsToBrepsEx / ProjectPointsToMeshesEx 返回命中点数组与命中顶点索引数组；Filter 是 GetMultipleObjects 的自定义选择过滤器。
 * 注意事项：选择目标前会先清空当前选择；投影逐顶点就地改写，未命中的返回值处理存在可疑点，见 RunCommand 的 remarks。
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
    /// ProjectMesh 命令实现；先选要被投影的 Mesh，再选 Brep/Mesh 目标，最后按 Z 轴把顶点压到目标面上。
    /// </summary>
    public class ProjectMesh : Command
    {
        /// <summary>命令单例的静态后备字段，由构造函数赋值。</summary>
        static ProjectMesh _instance;
        /// <summary>构造时记录命令单例。</summary>
        public ProjectMesh()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("ae3bfddc-1337-461e-9f84-8d641efa789f");
        /// <summary>当前命令实例（只读访问器）。</summary>
        public static ProjectMesh Instance
        {
            get { return _instance; }
        }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName
        {
            get { return "ProjectMesh"; }
        }
        /// <summary>
        /// GetMultipleObjects 的自定义选择过滤器：只允许选取 Mesh 或 Brep 作为投影目标。
        /// </summary>
        /// <remarks>geo 与 index 由 Rhino 传入，这里未使用，仅按 obj.ObjectType 判定。</remarks>
        bool Filter(RhinoObject obj, GeometryBase geo, ComponentIndex index)
        {
            if (obj.ObjectType == ObjectType.Mesh || obj.ObjectType == ObjectType.Brep) return true;
            return false;
        }
        /// <summary>
        /// 先选一批 Mesh 作为被投影对象，清空选择后要求选择 Brep/Mesh 目标；随后对每个 Mesh 的顶点按世界 Z 方向分别向目标 Brep 和目标 Mesh 投影，并 Replace 原物体。
        /// </summary>
        /// <remarks>
        /// 可疑点：ProjectPointsToBrepsEx/ToMeshesEx 对未命中顶点会返回 Unset 点与索引 -1，这里未过滤 indices[i] &lt; 0 就直接 SetVertex，可能写入无效点或抛异常；另外 Brep 与 Mesh 目标会分两轮各移动一次顶点。此处只记录，未改动。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ProjectMesh);
            Result result = RhinoGet.GetMultipleObjects("Select Meshes", false, ObjectType.Mesh, out ObjRef[] geoObjsMesh);
            if (result == Result.Success)
            {
                doc.Objects.UnselectAll();
                doc.Views.Redraw();
                result = RhinoGet.GetMultipleObjects("Select Targets", false, Filter, out ObjRef[] geoTargetObjs);
                if (result == Result.Success)
                {
                    foreach (ObjRef geoObj in geoObjsMesh)
                    {
                        Mesh mesh = geoObj.Mesh();
                        Brep[] brepTargets = geoTargetObjs.Where(x => x.Object().ObjectType == ObjectType.Brep).Select(x => x.Brep()).ToArray();
                        Point3d[] pts = Rhino.Geometry.Intersect.Intersection.ProjectPointsToBrepsEx(brepTargets, mesh.Vertices.ToPoint3dArray(), Vector3d.ZAxis, 0.001, out int[] indices);
                        for (int i = 0; i < indices.Length; i++)
                        {
                            mesh.Vertices.SetVertex(indices[i], pts[i]);
                        }
                        Mesh[] meshesTargets = geoTargetObjs.Where(x => x.Object().ObjectType == ObjectType.Mesh).Select(x => x.Mesh()).ToArray();
                        Point3d[] pts2 = Rhino.Geometry.Intersect.Intersection.ProjectPointsToMeshesEx(meshesTargets, mesh.Vertices.ToPoint3dArray(), Vector3d.ZAxis, 0.001, out int[] indices2);
                        for (int i = 0; i < indices2.Length; i++)
                        {
                            mesh.Vertices.SetVertex(indices2[i], pts2[i]);
                        }
                        doc.Objects.Replace(geoObj.ObjectId, mesh);
                        //doc.Objects.AddMesh(mesh, geoObj.Object().Attributes);
                        //doc.Objects.Delete(geoObj, true);
                    }
                    return Result.Success;
                }
                else return Result.Cancel;
            }
            else return Result.Cancel;
        }
    }
}
