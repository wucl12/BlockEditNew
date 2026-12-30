/*
 * 文件：BlockEditNew/Commands/OrangePetals/ExtractBlockMember.cs
 * 职责：把图块实例中被拾取的子物体（InstanceDefinitionPart）提取成独立的文档物体。
 * 全局位置：独立小工具，不参与编辑事务；用户交互多选图块并预先拾取子物体，命令复制其几何到文档顶层。
 * 关键概念：GetSelectedSubObjects() 返回被拾取的 ComponentIndex；只有 ComponentIndexType.InstanceDefinitionPart 才处理；GetSubObjects() 与 ComponentIndex.Index 一一对应。
 * 注意事项：提取出的物体直接来自实例定义几何，可能与定义共享数据；成功时先选择原图块再追加选中新物体；文件末尾保留了一段注释掉的 GetSubObj 草稿。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
//using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// 命令：把用户在图块实例上拾取的子物体提取为独立物体，便于单独编辑已拾取的图块部件。
    /// </summary>
    public class ExtractBlockMember : Command
    {
        /// <summary>命令单例的底层字段，由构造函数回填。</summary>
        static ExtractBlockMember _instance;
        /// <summary>Rhino 构造命令实例时把 this 记入静态 _instance。</summary>
        public ExtractBlockMember()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("63734c18-50ae-4517-900e-5c8f0b2dc7fb");
        /// <summary>命令单例，供其它命令或交互流程取用。</summary>
        public static ExtractBlockMember Instance
        {
            get { return _instance; }
        }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName
        {
            get { return "ExtractBlockMember"; }
        }
        /// <summary>
        /// 命令入口：交互多选图块后，遍历每个物体被拾取的子物体，仅对 InstanceDefinitionPart 类型的子物体把其几何 Add 到文档。
        /// 成功提取至少一个时，选中原图块并把新物体加入选择集，返回 Result.Success；否则返回 Result.Nothing。
        /// </summary>
        /// <remarks>副作用：向文档添加新物体并重写选择集。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ExtractBlockMember);
            Result result = RhinoGet.GetMultipleObjects("Get Block Members", false, ObjectType.AnyObject, out ObjRef[] objs);
            if (result == Result.Success)
            {
                int count = 0;
                List<Guid> ids = new List<Guid>();
                foreach (ObjRef obj in objs)
                {
                    RhinoObject robj = obj.Object();
                    ComponentIndex[] componentIndices = robj.GetSelectedSubObjects();
                    if (componentIndices != null)
                    {
                        RhinoObject[] subObjs = robj.GetSubObjects();
                        foreach (ComponentIndex index in componentIndices)
                        {
                            if (index.ComponentIndexType == ComponentIndexType.InstanceDefinitionPart)
                            {
                                ids.Add(doc.Objects.Add(subObjs[index.Index].Geometry));
                                count++;
                            }
                        }
                    }
                }
                if (count > 0)
                {
                    doc.Objects.Select(objs, false);
                    doc.Objects.Select(ids, true);
                    return Result.Success;
                }
                else return Result.Nothing;
            }
            else return Result.Nothing;
        }
        //bool GetSubObj(RhinoObject robj, GeometryBase geo, ComponentIndex index)
        //{
        //    return robj is InstanceObject;
        //}
    }
}
