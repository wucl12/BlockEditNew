/*
 * 文件：BlockEditNew/Commands/OrangePetals/SelectEveryNth.cs
 * 职责：对选中物体按空间顺序每隔 N 个选中一批（如沿曲线等距跳选）。
 * 全局位置：独立小工具，不参与编辑事务；命令交互选物体后，用 Helper/CommandSetting 收集“自动/手动排序”与间隔 N，再更新选择集。
 * 关键概念：SortPoints/InsertPt 用最近参数把散点串成折线；SelectObject.parameter 由 Polyline.ClosestParameter 给出，作为排序键；gap = N + 1（N 表示“每 N 个选 1 个”的间隔数）。
 * 注意事项：SortPoints 假定输入至少 2 个点，否则 pts[1] 会越界；DrawOverly 拼写为历史遗留；SortPtByCurve 目前未被调用（保留的备选实现）。
 */
using System;
using System.Linq;
using System.Drawing;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 命令：把选中物体按空间顺序排序，然后每隔 N 个挑一个重新设置选择集，方便批量抽取规律分布的物体。
    /// </summary>
    public class SelectEveryNth : Command
    {
        /// <summary>构造命令时回填静态 Instance，并创建用于绘制排序路径的 DrawOverly 显示管道。</summary>
        public SelectEveryNth()
        {
            Instance = this;
            overly = new DrawOverly();
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("5dfb8341-a683-411f-9027-ad73f4b656f6");
        /// <summary>命令单例，由构造函数回填。</summary>
        public static SelectEveryNth Instance { get; private set; }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "SelectEveryNth";
        /// <summary>用于在视口叠加显示自动排序路径的显示管道，命令结束时会被 Clear 关闭。</summary>
        readonly DrawOverly overly;
        /// <summary>
        /// 命令入口：先取用户选中的物体，计算包围盒中心点并自动串成折线预览；
        /// 再通过 CommandSetting 询问是否自动排序与间隔 N。手动模式让用户画一条排序路径，自动模式直接使用自动折线。
        /// 随后按“中心点在该路径上的参数”排序，每隔 gap = N + 1 个选中一个，其余取消选择。
        /// </summary>
        /// <remarks>副作用：改写当前选择集；返回结果直接沿用最后一次 RhinoGet 的结果。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.SelectEveryNth);
            Result result = RhinoGet.GetMultipleObjects("Select Objects", false, ObjectType.AnyObject, out ObjRef[] objs);
            if (result == Result.Success)
            {
                Point3d[] pts = objs.Select(x => x.Geometry().GetBoundingBox(false).Center).ToArray();
                overly.SetUpPolyline(SortPoints(pts));
                CommandSetting setting = new CommandSetting(doc, "SelectEveryNth Option", this);
                setting.AddBool("Sort", true, "Manually", "Automatically");
                setting.AddInteger("N", 1, 1, 100000);
                setting.LoopSetting();
                bool auto = setting.GetBool("Sort");
                int gap = setting.GetInteger("N") + 1;
                Polyline sortPolyline = null;
                if (!auto && sortPolyline == null)
                {
                    overly.Clear();
                    if (RhinoGet.GetPolyline(out Polyline pl) == Result.Success) sortPolyline = pl;
                    else sortPolyline = null;
                }
                else
                {
                    sortPolyline = SortPoints(pts);
                }
                if (sortPolyline != null)
                {
                    int count = 0;
                    foreach (SelectObject sObj in objs.Select(x => new SelectObject(x, sortPolyline)).OrderBy(x => x.parameter))
                    {
                        if (count++ % gap == 0)
                        {
                            doc.Objects.Select(sObj.ObjRef, true);
                        }
                        else
                        {
                            doc.Objects.Select(sObj.ObjRef, false);
                        }
                    }
                }
                overly.Clear();
            }
            return result;
        }
    /// <summary>
    /// 排序辅助类型：把一个 ObjRef 与其包围盒中心在排序折线上的最近参数绑定，
    /// 之后按 parameter 升序即可得到沿路径的先后顺序。
    /// </summary>
        class SelectObject
        {
            /// <summary>原始物体引用，最终用于设置选择集。</summary>
            public ObjRef ObjRef;
            /// <summary>物体包围盒中心在排序折线上的最近参数，作为排序键。</summary>
            public double parameter;
            /// <summary>构造时用物体包围盒中心求它在折线上的最近参数，供后续 OrderBy 使用。</summary>
            public SelectObject(ObjRef objRef, Polyline pl)
            {
                ObjRef = objRef;
                this.parameter = pl.ClosestParameter(objRef.Geometry().GetBoundingBox(false).Center);
            }
        }
    /// <summary>
    /// 用于叠加绘制排序路径的显示管道：把折线画成红色箭头示意排序方向，
    /// 仅在折线有效（点数 > 2）时启用。类名 DrawOverly 为历史拼写。
    /// </summary>
        class DrawOverly : DisplayConduit
        {
            Polyline pl;
            /// <summary>清空折线并关闭管道；Enabled 置 false 后 DrawOverlay 不再被调用。</summary>
            public void Clear()
            {
                if (pl != null) pl.Clear();
                pl = null;
                this.Enabled = false;
            }
            /// <summary>设置要显示的折线：仅当折线非空且点数大于 2 时启用管道，否则转而调用 Clear。</summary>
            public void SetUpPolyline(Polyline pl)
            {
                if (pl != null && pl.Count > 2)
                {
                    this.pl = pl;
                    this.Enabled = true;
                }
                else Clear();
            }
            /// <summary>DrawOverlay 回调：把折线各段画成红色箭头，直观展示自动排序的走向。</summary>
            protected override void DrawOverlay(DrawEventArgs e)
            {
                if (pl != null && pl.Count > 2)
                {
                    e.Display.DrawArrows(pl.GetSegments(), Color.Red);
                }
            }
        }
        /// <summary>
        /// 备选排序实现：直接把点按其在给定多段线上的最近参数排序后重建折线。
        /// 当前 RunCommand 未调用它，保留作替代方案。
        /// </summary>
        Polyline SortPtByCurve(Point3d[] pts, Polyline pl)
        {
            return new Polyline(pts.OrderBy(x => pl.ClosestParameter(x)));
        }
        /// <summary>
        /// 用贪心插入把一组散点串成一条近似路径：先放入前两个点，再对每个后续点求其在当前折线上的最近参数，
        /// 由 InsertPt 决定插在头、尾还是中间。结果用于 Pick 出空间上顺序相邻的物体。
        /// </summary>
        /// <remarks>调用方需保证 pts 至少含 2 个点，否则会访问 pts[1] 抛出越界异常。</remarks>
        Polyline SortPoints(Point3d[] pts)
        {
            //Array.Sort(pts, Compare);//预先Sort，效果不佳
            int count = pts.Length;
            Polyline pl = new Polyline(count);
            pl.Add(pts[0]);
            pl.Add(pts[1]);
            for (int i = 2; i < count; i++)
            {
                InsertPt(pl, pts[i]);
            }
            //使用Curve再Sort一遍，效果不佳
            //int degree = Math.Min(count, 11);
            //Curve crv = NurbsCurve.Create(false, degree, pl);
            //for(int i = 0;i < 10;i++)crv = crv.Smooth(1, true, true, true, false, SmoothingCoordinateSystem.World);
            //pl = new Polyline(pl.OrderBy(x=>ClosedParameter(crv,x)));
            return pl;
        }
        /// <summary>
        /// 把点插入折线：先找最近参数与最近的段索引，再比较“插在中段/头/尾”三种接法新增的距离，
        /// 选择使新折线最短的位置插入；相等或退化时退回按索引插入。
        /// </summary>
        void InsertPt(Polyline pl, Point3d pt)
        {
            double parameter = pl.ClosestParameter(pt);
            int closestIndex = (int)Math.Ceiling(parameter);
            if (closestIndex == parameter && parameter > 0) closestIndex++;
            if (closestIndex > 0 && closestIndex < pl.Count)
            {
                double rawSeg = pl[closestIndex - 1].DistanceToSquared(pl[closestIndex]);
                double tMid = pt.DistanceToSquared(pl[closestIndex]) + pt.DistanceToSquared(pl[closestIndex - 1]);
                double tStart = pt.DistanceToSquared(pl.First) + rawSeg;
                double tEnd = pt.DistanceToSquared(pl.Last) + rawSeg;
                //判断添加在头尾还是中间合适
                if (tMid > tStart || tMid > tEnd)
                {
                    if (tStart < tEnd) pl.Insert(0, pt);
                    else pl.Add(pt);
                    return;
                }
            }
            pl.Insert(closestIndex, pt);
        }
    }
}
