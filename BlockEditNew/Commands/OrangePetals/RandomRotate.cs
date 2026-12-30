/*
 * 文件：BlockEditNew/Commands/OrangePetals/RandomRotate.cs
 * 职责：让用户选中的每个物体绕自身包围盒中心随机旋转一个 0..2π 的角度。
 * 全局位置：OrangePetals 独立小工具，与编辑事务无关；由按钮或命令触发，直接变换文档物体。
 * 关键概念：Transform.Rotation(angle, center) 是绕过 center 且平行于世界 Z 轴的旋转；GetBoundingBox(true) 取精确包围盒。
 * 注意事项：随机数用无参 Random（时间种子），结果不可复现；变换会写入 Undo。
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
    /// RandomRotate 命令实现；对多选物体施加各自独立的随机 Z 轴自转。
    /// </summary>
    public class RandomRotate : Command
    {
        /// <summary>命令单例的静态后备字段，由构造函数赋值。</summary>
        static RandomRotate _instance;
        /// <summary>构造时记录命令单例，供其它代码读取命令级 Settings。</summary>
        public RandomRotate()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("3549aa1e-37c1-43b9-a95e-beedf45db98d");
        /// <summary>当前命令实例（只读访问器）。</summary>
        public static RandomRotate Instance
        {
            get { return _instance; }
        }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName
        {
            get { return "RandomRotate"; }
        }
        /// <summary>
        /// 要求多选物体，逐个取几何（几何为空则跳过）后绕其精确包围盒中心随机旋转，并统计实际处理数量。
        /// </summary>
        /// <remarks>
        /// 副作用：doc.Objects.Transform 就地变换物体（含 Undo）。全部跳过时返回 Nothing，否则返回 Success。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.RandomRotate);
            Result result = RhinoGet.GetMultipleObjects("Select Objects", false, ObjectType.AnyObject, out ObjRef[] objs);
            int i = 0;
            if (result == Result.Success)
            {
                Random random = new Random();
                foreach (ObjRef obj in objs)
                {
                    GeometryBase geo = obj.Geometry();
                    if (geo != null)
                    {
                        Transform rotate = Transform.Rotation(random.NextDouble() * Math.PI * 2, geo.GetBoundingBox(true).Center);
                        doc.Objects.Transform(obj, rotate, true);
                        i++;
                    }
                }
            }
            if (i > 0) return Result.Success;
            else return Result.Nothing;
        }
    }
}
