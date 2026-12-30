/*
 * 文件：BlockEditNew/Commands/OrangePetals/ReplaceObj.cs
 * 职责：用新几何替换旧物体，同时保留旧物体的属性（图层、颜色、名称、UserText 等）。
 * 全局位置：独立小工具，不参与编辑事务；交互式选两个物体后删旧增新。
 * 关键概念：先选“被替换（属性来源）”再选“替换几何”；Duplicate 旧属性 + DuplicateGeometry 新几何；删除两个原物体后 Add(几何, 属性)。
 * 注意事项：两次选择若命中同一物体则返回 Nothing 以避免自删；替换后 objectId、GUID 与历史全部丢失；若 Add 失败将同时失去两个物体。
 */
using System;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// 命令：以第二个物体的几何替换第一个物体，但沿用第一个物体的全部属性。
    /// 实现方式为“删除两个 + 用旧属性 Add 新几何”，因此不保留原对象身份。
    /// </summary>
    public class ReplaceObj : Command
    {
        /// <summary>命令单例的底层字段，由构造函数回填。</summary>
        static ReplaceObj _instance;
        /// <summary>Rhino 构造命令实例时把 this 记入静态 _instance。</summary>
        public ReplaceObj()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("62f7a16b-dcf5-48ee-bbb6-44e771c1fadf");
        /// <summary>命令单例，供其它命令或交互流程取用。</summary>
        public static ReplaceObj Instance
        {
            get { return _instance; }
        }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName
        {
            get { return "ReplaceObj"; }
        }
        /// <summary>
        /// 命令入口：分两步提示用户选择。第一步选被替换物体（属性来源，同时高亮），第二步选提供几何的物体。
        /// 两者不同时删除二者、以旧属性 Add 新几何并重绘；任一步取消返回 Result.Cancel，选中同一物体返回 Result.Nothing。
        /// </summary>
        /// <remarks>副作用：删除 2 个物体、新增 1 个物体并改变选择集与视图；没有显式 Undo 包装。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ReplaceObj);
            Result result;
            result = RhinoGet.GetOneObject("Select geometry to be replaced and removed ,extracted attributes", false, ObjectType.AnyObject, out ObjRef replacedObj);
            if (result == Result.Success)
            {
                doc.Objects.Select(replacedObj, false);
                doc.Views.Redraw();
                result = RhinoGet.GetOneObject("Select replace geometry, new attributes from replaced object", false, ObjectType.AnyObject, out ObjRef keepGeoObj);
                if (result == Result.Success)
                {
                    Guid replacedID = replacedObj.ObjectId;
                    Guid replaceID = keepGeoObj.ObjectId;
                    if (replacedID == replaceID) return Result.Nothing;
                    ObjectAttributes attributes = replacedObj.Object().Attributes.Duplicate();
                    GeometryBase geo = keepGeoObj.Object().DuplicateGeometry();
                    doc.Objects.Delete(replacedObj, true);
                    doc.Objects.Delete(keepGeoObj, true);
                    doc.Objects.Add(geo, attributes);
                    doc.Views.Redraw();
                    return Result.Success;
                }
                else
                {
                    return Result.Cancel;
                }
            }
            else
            {
                return Result.Cancel;
            }
        }
    }
}
