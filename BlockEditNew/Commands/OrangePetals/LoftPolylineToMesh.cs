/*
 * 文件：BlockEditNew/Commands/OrangePetals/LoftPolylineToMesh.cs
 * 职责：把多条“段数相同的多段线”按选择顺序桥接成一张 Mesh（类 loft）。
 * 全局位置：OrangePetals 独立建模小工具，不参与图块/组编辑；由按钮或命令触发，结果以新 Mesh 加入文档。
 * 关键概念：用每两条相邻多段线的对应顶点构造四边形面；要求所有多段线顶点数一致；数量大于两条时可选 ClosedLoft 首尾相接闭合成环。
 * 注意事项：选择顺序决定桥接方向，命令不做排序；段数不一致或含非多段线曲线会立即中止并返回 Nothing。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// LoftPolylineToMesh 命令实现；把若干条同段数的多段线手工桥接为网格，作为 Rhino Loft/NetworkSrf 的轻量替代。
    /// </summary>
    public class LoftPolylineToMesh : Command
    {
        /// <summary>构造时记录命令单例。</summary>
        public LoftPolylineToMesh()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("b7126aa7-7103-4309-91c4-422e3f6a94cc");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static LoftPolylineToMesh Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "LoftPolylineToMesh";
        /// <summary>
        /// 要求选择多条曲线，全部转成多段线并校验段数一致；至少两条，多于两条时可选 ClosedLoft 把首尾相接；随后按相邻多段线对应顶点桥接四边形网格并重算法线，最后以第一条曲线的属性加入文档。
        /// </summary>
        /// <remarks>
        /// 副作用：向文档添加 Mesh 物体。曲线不是多段线、段数不一致或数量不足时打印原因并返回 Nothing。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.LoftPolylineToMesh);
            Result result = RhinoGet.GetMultipleObjects("Select Loft Polylines", false, ObjectType.Curve, out ObjRef[] crvRefs);
            if (result == Result.Success)
            {
                List<Polyline> pls = new List<Polyline>();
                int count = -1;
                foreach (ObjRef crvRef in crvRefs)
                {
                    Curve crv = crvRef.Curve();
                    if (crv.TryGetPolyline(out Polyline polyline))
                    {
                        if (count == -1) count = polyline.Count;
                        else if (count != polyline.Count)
                        {
                            RhinoApp.WriteLine("Polyline Curve Does Not Have Same Segments");
                            return Result.Nothing;
                        }
                        pls.Add(polyline);
                    }
                    else
                    {
                        RhinoApp.WriteLine("Found None Polyline");
                        return Result.Nothing;
                    }
                }
                if (pls.Count < 2)
                {
                    RhinoApp.WriteLine("At Least Select Two Polyline");
                    return Result.Nothing;
                }
                else if (pls.Count > 2)
                {
                    CommandSetting setting = new CommandSetting(doc, "Polyline Loft Setting", this);
                    setting.AddBool("ClosedLoft", true, "Open", "Closed");
                    setting.LoopSetting();
                    if (setting.GetBool("ClosedLoft"))
                    {
                        pls.Add(pls[0]);
                    }
                }
                Mesh mesh = new Mesh();
                mesh.Vertices.AddVertices(pls[0]);
                int ptCount = pls[0].Count;
                for (int i = 0; i < pls.Count - 1; i++)
                {
                    Polyline pl = pls[i + 1];
                    mesh.Vertices.AddVertices(pl);
                    for (int n = 0; n < ptCount - 1; n++)
                    {
                        int a = i * ptCount + n;
                        int b = i * ptCount + n + 1;
                        int c = ptCount * (i + 1) + n + 1;
                        int d = ptCount * (i + 1) + n;
                        mesh.Faces.AddFace(a, b, c, d);
                        //RhinoApp.WriteLine(string.Format("i = {0}, n = {1}, Mesh: {2},{3},{4},{5}",i,n,a,b,c,d));
                    }
                }
                mesh.RebuildNormals();
                ObjectAttributes attr = crvRefs[0].Object().Attributes.Duplicate();
                doc.Objects.AddMesh(mesh, attr);
            }
            return result;
        }
    }
}
