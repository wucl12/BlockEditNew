/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs
 * 职责：把选中的物体按用户点选的平面打包成一个新图块实例，使新图块的坐标系与该平面重合。
 * 全局位置：独立辅助命令 BlockInCPlane，由命令行或菜单按钮触发；不进入 ProcessStack，
 *           与 BlockSelectedObjects、LayerToBlock 同属“把散件组成块”的工具；文件内的 GetOneCPlane 只服务本命令。
 * 关键概念：先用 Transform.ChangeBasis(WorldXY, plane) 把物体搬到世界 XY 以便定义几何，
 *           再用反向变换把实例放回所选平面；交互取点由 GetOneCPlane（GetPoint 子类）完成。
 * 注意事项：打包后中间副本与原物体都会被删除；定义创建失败时只打印提示，命令仍可能返回 Success；
 *           命令体带有 TODO: complete command；Filter 允许把已有图块实例也纳入打包。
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

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "BlockInCPlane"：在用户点选的平面上把所选物体创建为一个图块。
    /// 通过 GetOneCPlane 交互确定新块的原点与朝向，是“随手提取块”的快捷工具。
    /// </summary>
    public class BlockInCPlaneCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public BlockInCPlaneCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("ebd0c643-100e-4d75-bdc9-4002d3d74946");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static BlockInCPlaneCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "BlockInCPlane"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "BlockInCPlane";
        /// <summary>
        /// RhinoGet 的物体过滤器：只接受模型空间（ModelSpace）中指定类型且 IsNormal 的物体，
        /// 其中也包含已有图块实例 InstanceReference。
        /// </summary>
        bool Filter(RhinoObject obj, GeometryBase geo, ComponentIndex index)
        {
            if (obj.Attributes.Space != ActiveSpace.ModelSpace) return false;
            switch (obj.ObjectType)
            {
                case ObjectType.Brep:
                case ObjectType.Surface:
                case ObjectType.Extrusion:
                case ObjectType.TextDot:
                case ObjectType.Annotation:
                case ObjectType.Curve:
                case ObjectType.Point:
                case ObjectType.SubD:
                case ObjectType.Mesh:
                case ObjectType.Hatch:
                case ObjectType.InstanceReference:
                    return obj.IsNormal;
            }
            return false;
        }
        /// <summary>
        /// 命令入口：选择物体 → 交互取一个平面 → 把物体搬到世界 XY → 用这些物体新建 InstanceDefinition
        /// → 在所选平面放置实例 → 删除中间副本与原物体。
        /// </summary>
        /// <returns>原 RhinoGet 的选取结果；取平面被取消时返回 Cancel。</returns>
        /// <remarks>定义创建或物体变换失败只会 WriteLine 提示，不抛异常，也不会提前中断后续删除。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // TODO: complete command.
            Result result = RhinoGet.GetMultipleObjects(Localize.SelectObjectsToBlockInCplane, true, Filter, out ObjRef[] objRefs);
            if (result == Result.Success && objRefs.Length > 0)
            {
                Usage.Mark(UI.Elemets.ButtonType.BlockInCPlaneCommand);
                Plane plane = GetOneCPlane.GetOnePlane();
                if (!plane.IsValid)
                {
                    return Result.Cancel;
                }

                Transform toOrigin = Transform.ChangeBasis(Plane.WorldXY, plane);
                Transform toNew = Transform.ChangeBasis(plane, Plane.WorldXY);

                List<Guid> newIds = new List<Guid>();
                foreach (ObjRef objRef in objRefs)
                {
                    Guid id = doc.Objects.Transform(objRef, toOrigin, false);
                    if (id == Guid.Empty)
                    {
                        RhinoApp.WriteLine($"Error: Connot Add Object {objRef.ObjectId}");
                    }
                    else newIds.Add(id);
                }
                var newObjs = newIds.Select(x => doc.Objects.FindId(x));
                string name = doc.InstanceDefinitions.GetUnusedInstanceDefinitionName();
                int index = doc.InstanceDefinitions.Add(name, "", Point3d.Origin, newObjs.Select(x => x.Geometry), newObjs.Select(x => x.Attributes));
                if (index == -1)
                {
                    RhinoApp.WriteLine("Connot create block");
                }
                else
                {
                    doc.Objects.AddInstanceObject(index, toNew);
                    foreach (ObjRef objRef in objRefs) doc.Objects.Delete(objRef, true, true);
                }
                doc.Objects.Delete(newIds, true);
            }
            return result;
        }
    }

    /// <summary>
    /// 交互式取点类：鼠标移动时实时读取视口 ConstructionPlane 并把其原点改到鼠标点，
    /// 同时动态绘制该平面的 XYZ 箭头，供 BlockInCPlane 确定新图块的原点与朝向。
    /// </summary>
    class GetOneCPlane : GetPoint
    {
        /// <summary>当前预览的平面；Plane.Unset 表示鼠标尚未移动过。</summary>
        Plane m_plane = Plane.Unset;
        /// <summary>
        /// 设置命令行提示，并挂接鼠标移动与动态绘制回调。
        /// </summary>
        public GetOneCPlane()
        {
            SetCommandPrompt(Localize.SelectOriginOfBlock);
            MouseMove += GetOneCPlane_MouseMove;
            DynamicDraw += GetOneCPlane_DynamicDraw;
        }

        /// <summary>
        /// 动态绘制回调：按屏幕像素比例绘制平面原点的点、红/绿/蓝三色 XYZ 轴箭头；箭头长度随视口缩放自适应。
        /// </summary>
        private void GetOneCPlane_DynamicDraw(object sender, GetPointDrawEventArgs e)
        {
            if (m_plane.IsValid)
            {
                double scale = 40 * e.Display.DpiScale;
                if (e.Display.Viewport.GetWorldToScreenScale(m_plane.Origin, out double pixelPerUnit))
                {
                    scale /= pixelPerUnit;
                }
                e.Display.DrawPoint(m_plane.Origin);
                Line xLineDraw = new Line(m_plane.Origin, m_plane.XAxis * scale + m_plane.Origin);
                e.Display.DrawArrow(xLineDraw, System.Drawing.Color.Red, 12, 0);
                Line yLineDraw = new Line(m_plane.Origin, m_plane.YAxis * scale + m_plane.Origin);
                e.Display.DrawArrow(yLineDraw, System.Drawing.Color.Green, 12, 0);
                Line zLineDraw = new Line(m_plane.Origin, m_plane.ZAxis * (scale / 2) + m_plane.Origin);
                e.Display.DrawArrow(zLineDraw, System.Drawing.Color.Blue, 12, 0);
            }
        }

        /// <summary>
        /// 鼠标移动回调：以鼠标所在视口的 ConstructionPlane 为基础，把原点替换成鼠标点，更新预览平面。
        /// </summary>
        private void GetOneCPlane_MouseMove(object sender, GetPointMouseEventArgs e)
        {
            m_plane = e.Viewport.ConstructionPlane();
            m_plane.Origin = e.Point;
        }

        /// <summary>
        /// 静态入口：创建 GetOneCPlane 并等待用户取点；取到点时返回完整平面（原点为点击点），否则返回 Plane.Unset。
        /// </summary>
        public static Plane GetOnePlane()
        {
            GetOneCPlane getPlaneOrigin = new GetOneCPlane();

            switch (getPlaneOrigin.Get())
            {
                case GetResult.Point:
                    Plane plane = getPlaneOrigin.m_plane;
                    plane.Origin = getPlaneOrigin.Point();
                    return plane;
                default:
                    return Plane.Unset;
            }
        }
    }
}
