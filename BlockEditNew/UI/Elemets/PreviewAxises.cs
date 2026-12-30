/*
 * 文件：BlockEditNew/UI/Elemets/PreviewAxises.cs
 * 职责：在视口里绘制“图块实例的坐标轴”三维预览：实例 XY 平面上的着色方块 + 三根带缩放数值的箭头。
 * 全局位置：Preview_Block 在构造时用当前实例的 InstanceXform 建一根（彩色），用户改原点时用新变换再建一根灰色（SetNewInstanceAxis）；每根都在 Preview_Block.PostDrawObjects（InEditUI 的 DisplayConduit）里 Draw，Dispose 时释放。
 * 关键概念：箭头长度按世界坐标与屏幕像素的换算取固定屏幕长度；xScale/yScale/zScale 是变换后的真实轴长，只有不等于 1（即实例被非等比例缩放）时才在箭头端点画数值。
 * 注意事项：含有 Rhino DisplayMaterial / Mesh，必须 Dispose（Preview_Block.Dispose 负责）；Draw 每帧都会 DuplicateMesh，副本未释放；退化变换（某轴长为 0）会把线置为 Line.Unset，此时其 Direction 为零向量，用于构造文字平面会得到无效平面。
 */
using Rhino.Display;
using Rhino.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 单个实例的坐标轴预览对象：把 WorldXY 的三根轴按给定 Transform 变换到实例空间，
    /// 以固定屏幕大小绘制箭头与缩放数值，并在实例 XY 平面上画一块半透明方块。
    /// </summary>
    /// <remarks>一个实例只使用一次，几何在构造时算好、之后不再变化；颜色由 drawGray 决定（当前实例为彩色，待应用的新原点为灰色）。</remarks>
    class PreviewAxises : IDisposable
    {
        /// <summary>变换后的三根轴（From 为实例原点）。长度为 0 的轴在构造末尾会被置为 Line.Unset，Draw 时跳过。</summary>
        Line xLine;
        Line yLine;
        Line zLine;
        /// <summary>变换后的实例 XY 平面，用于生成着色的方块网格。</summary>
        Plane instancePlane;
        /// <summary>三道轴在变换后的真实长度（即实例沿各轴的缩放），仅在标注文字时使用，构造后只读。</summary>
        readonly double xScale, yScale, zScale;
        /// <summary>true 时整组预览用灰色系绘制（表示“尚未生效的新原点”）；由构造函数赋值，之后只读。</summary>
        readonly bool drawGray = false;
        /// <summary>实例 XY 平面上的单位方块网格，构造时生成一次；Draw 中按屏幕比例缩放后着色绘制，Dispose 释放。</summary>
        Mesh mesh;
        /// <summary>方块的两种材质：彩色（当前实例）与灰色（候选新原点），透明度 0.5。</summary>
        readonly DisplayMaterial material = new DisplayMaterial(Color.Blue, 0.5);
        readonly DisplayMaterial grayMaterial = new DisplayMaterial(Color.Gray, 0.5);

        /// <summary>
        /// 以 xForm 构造一根实例坐标轴预览：把 WorldXY 的三根轴与平面变换过去，记下变换后的轴长，
        /// 把箭头长度归一化成 sqrt(轴长 / 平均轴长)（保留相对比例又不会过长），再生成方块网格，
        /// 最后把零长度的轴置为无效。
        /// </summary>
        /// <remarks>不修改文档或数据库，只持有显示资源；退化变换会让对应轴在 Draw 中被跳过。</remarks>
        public PreviewAxises(Transform xForm, bool drawGray = false)
        {
            this.drawGray = drawGray;
            instancePlane = Plane.WorldXY;
            xLine = new Line(instancePlane.Origin, instancePlane.XAxis + instancePlane.Origin);
            yLine = new Line(instancePlane.Origin, instancePlane.YAxis + instancePlane.Origin);
            zLine = new Line(instancePlane.Origin, instancePlane.ZAxis + instancePlane.Origin);

            xLine.Transform(xForm);
            yLine.Transform(xForm);
            zLine.Transform(xForm);
            instancePlane.Transform(xForm);

            double xLength = xLine.Length;
            double yLength = yLine.Length;
            double zLength = zLine.Length;



            xScale = xLength;
            yScale = yLength;
            zScale = zLength;

            double aveLength = (xLength + yLength + zLength) / 3;



            //aveLength *= aveLength;
            //aveLength = Math.Max(aveLength, xLength);
            //aveLength = Math.Max(aveLength, yLength);
            //aveLength = Math.Max(aveLength, zLength);

            if (aveLength > 0)
            {
                double inverseLength = 1 / aveLength;
                Vector3d xDir = xLine.Direction;
                xDir.Unitize();
                Vector3d yDir = yLine.Direction;
                yDir.Unitize();
                Vector3d zDir = zLine.Direction;
                zDir.Unitize();
                xLine.To = xLine.From + xDir * Math.Sqrt(xLength * inverseLength);
                yLine.To = yLine.From + yDir * Math.Sqrt(yLength * inverseLength);
                zLine.To = zLine.From + zDir * Math.Sqrt(zLength * inverseLength);
            }
            CreateMesh();
            if (xLength == 0) xLine = Line.Unset;
            if (yLength == 0) yLine = Line.Unset;
            if (zLength == 0) zLine = Line.Unset;
        }
        /// <summary>用实例平面原点与归一化后的 X/Y 轴方向拼出一个四边形网格并重建法线，供 Draw 作半透明底板。由构造函数调用一次。</summary>
        void CreateMesh()
        {
            Point3d pt0 = instancePlane.Origin;
            Vector3d v1 = xLine.Direction;
            Vector3d v2 = yLine.Direction;
            v1.Unitize();
            v2.Unitize();

            Point3d pt1 = pt0 + v1;
            Point3d pt2 = pt0 + v1 + v2;
            Point3d pt3 = pt0 + v2;

            mesh = new Mesh();
            mesh.Vertices.Add(pt0);
            mesh.Vertices.Add(pt1);
            mesh.Vertices.Add(pt2);
            mesh.Vertices.Add(pt3);
            mesh.Faces.AddFace(0, 1, 2, 3);
            mesh.RebuildNormals();
        }
        /// <summary>把轴长格式化成箭头旁的标注：极小（小于 0.001）或极大（大于 1000）用科学计数法，其余保留两位小数。</summary>
        string GetScale(double x)
        {
            if (x < 0.001 || x > 1000)
            {
                return string.Format("{0:e1}", x);
            }
            return Math.Round(x, 2).ToString();
        }
        /// <summary>
        /// 每帧绘制：先按 GetWorldToScreenScale 把 40 * DpiScale 像素折算成世界长度，缩放并着色画出平面方块；
        /// 再对三根轴逐根判断（有效且不与相机方向平行时）画箭头，实例在该轴被非等比例缩放（scale 不等于 1）时在箭头端点标数值。
        /// </summary>
        /// <remarks>副作用：每帧 DuplicateMesh 出一个临时网格，未 Dispose（交给 GC）；相机正对该轴时该轴不画，避免箭头缩成一点。</remarks>
        public void Draw(DrawEventArgs e)
        {
            double scale = 40 * e.Display.DpiScale;
            if (e.Display.Viewport.GetWorldToScreenScale(instancePlane.Origin, out double pixelPerUnit))
            {
                scale /= pixelPerUnit;
            }
            Vector3d cameraVec = e.Display.Viewport.CameraDirection;
            Mesh mesh2 = mesh.DuplicateMesh();
            mesh2.Transform(Transform.Scale(xLine.From, scale * 0.4));
            e.Display.DrawMeshShaded(mesh2, drawGray ? grayMaterial : material);

            if (xLine.IsValid && cameraVec.IsParallelTo(xLine.Direction, 0.001) == 0)
            {
                Line xLineDraw = new Line(xLine.From, xLine.Direction * scale + xLine.From);
                if (xScale != 1)
                {
                    Plane xTextPlane = new Plane(xLineDraw.To, xLine.Direction, yLine.Direction);

                    e.Display.Draw3dText(GetScale(xScale), Color.White, xTextPlane, scale / 4, "Arial");
                }
                e.Display.DrawArrow(xLineDraw, drawGray ? Color.Gray : Color.Red, 12, 0);
            }
            if (yLine.IsValid && cameraVec.IsParallelTo(yLine.Direction, 0.001) == 0)
            {
                Line yLineDraw = new Line(yLine.From, yLine.Direction * scale + yLine.From);
                if (yScale != 1)
                {
                    Plane yTextPlane = new Plane(yLineDraw.To, yLine.Direction, zLine.Direction);

                    e.Display.Draw3dText(GetScale(yScale), Color.White, yTextPlane, scale / 4, "Arial");
                }
                e.Display.DrawArrow(yLineDraw, drawGray ? Color.Gray : Color.Green, 12, 0);
            }
            if (zLine.IsValid && cameraVec.IsParallelTo(zLine.Direction, 0.001) == 0)
            {
                Line zLineDraw = new Line(zLine.From, zLine.Direction * scale + zLine.From);
                if (zScale != 1)
                {
                    Plane zTextPlane = new Plane(zLineDraw.To, zLine.Direction, yLine.Direction);

                    e.Display.Draw3dText(GetScale(zScale), Color.White, zTextPlane, scale / 4, "Arial");
                }
                e.Display.DrawArrow(zLineDraw, drawGray ? Color.Gray : Color.Blue, 12, 0);
            }
        }
        /// <summary>释放材质与网格等显示资源；由 Preview_Block.Dispose 调用，重复调用依赖 ?. 保护。</summary>
        public void Dispose()
        {
            material?.Dispose();
            mesh?.Dispose();
            grayMaterial?.Dispose();
        }
    }
}
