/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs
 * 职责：把用户选中的每一个独立物体分别打包成一个独立的图块实例，并选中新生成的实例。
 * 全局位置：独立辅助命令 BlockSelectedObjects，由命令行或菜单按钮触发；不进入 ProcessStack，
 *           与 BlockInCPlane 同属“把散件变成块”的工具。
 * 关键概念：每个物体以自身包围盒的最小角点作为定义内坐标原点，几何与属性直接写入新 InstanceDefinition，
 *           随后在同一位置放置实例并删除原物体，从而在视觉上不改变几何位置。
 * 注意事项：类头部的 includeBlock 是编译期常量 false，当前不允许把已有图块再打包；
 *           命令体带有 TODO: complete command；选取提示使用硬编码英文而非 Localize。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "BlockSelectedObjects"：对选中的每个物体分别建立一个图块定义与实例。
    /// 定义名取自动编号的 "No." 系列，实例按原包围盒角点定位，原物体随即被删除。
    /// </summary>
    public class BlockSelectedObjects : Command
    {
        /// <summary>命令单例，由构造函数写入。</summary>
        static BlockSelectedObjects _instance;
        /// <summary>
        /// 保存当前命令对象到静态字段 _instance。
        /// </summary>
        public BlockSelectedObjects()
        {
            _instance = this;
        }
        public override Guid Id => new Guid("f42268d7-4072-45dd-84a2-30b846983712");

        /// <summary>
        /// 命令单例，需在 RunCommand 之前由 Rhino 实例化后才有值。
        /// </summary>
        public static BlockSelectedObjects Instance
        {
            get { return _instance; }
        }

        /// <summary>
        /// 命令英文名 "BlockSelectedObjects"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName
        {
            get { return "BlockSelectedObjects"; }
        }

        /// <summary>
        /// RhinoGet 的物体过滤器：排除图纸空间（Layout）物体；includeBlock 为 false 时排除已有图块实例；
        /// 只放行 Brep/Surface/Extrusion/TextDot/Annotation/Curve/Point/SubD/Mesh/Hatch。
        /// </summary>
        bool Filter(RhinoObject obj, GeometryBase geo, ComponentIndex index)
        {
            if (obj.Attributes.Space != ActiveSpace.ModelSpace) return false;
            if (!includeBlock && obj.ObjectType == ObjectType.InstanceReference)
            {
                return false;
            }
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
                    //case ObjectType.InstanceReference:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 是否允许把已有图块实例当作普通物体再次打包。当前恒为 false（readonly 且没有写入点）。
        /// </summary>
        readonly bool includeBlock = false;
        /// <summary>
        /// 命令入口：选取物体后，对每个 ObjRef 取精确包围盒的最小角点作为定义原点，新建定义、原地放置实例、
        /// 删除原物体，最后统一选中新实例并刷新视图。
        /// </summary>
        /// <returns>至少生成了一个实例时返回 Success，否则 Nothing。</returns>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // TODO: complete command.
            Usage.Mark(UI.Elemets.ButtonType.BlockSelectedObjects);

            Result result = RhinoGet.GetMultipleObjects("Select objects to block", true, Filter, out ObjRef[] objrefs);
            doc.Objects.UnselectAll();
            if (result == Result.Success && objrefs != null)
            {
                List<Guid> ids = new List<Guid>();
                foreach (ObjRef objref in objrefs)
                {
                    RhinoObject obj = objref.Object();
                    Point3d pt = obj.Geometry.GetBoundingBox(false).Min;
                    string name = doc.InstanceDefinitions.GetUnusedInstanceDefinitionName("No.");
                    int index = doc.InstanceDefinitions.Add(name, "", pt, obj.Geometry, obj.Attributes);
                    Guid id = doc.Objects.AddInstanceObject(index, Transform.Translation((Vector3d)pt), obj.Attributes);
                    ids.Add(id);
                    doc.Objects.Delete(objref, true, true);
                }
                if (ids.Count > 0)
                {
                    doc.Objects.Select(ids);
                    doc.Views.Redraw();
                    RhinoApp.WriteLine(string.Format(Localize.TransformedBlocks, ids.Count));
                    return Result.Success;
                }
            }
            doc.Views.Redraw();
            return Result.Nothing;
        }
    }
}
