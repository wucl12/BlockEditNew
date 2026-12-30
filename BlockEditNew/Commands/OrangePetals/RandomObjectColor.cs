/*
 * 文件：BlockEditNew/Commands/OrangePetals/RandomObjectColor.cs
 * 职责：给用户选中的物体随机指定一个“按物体”显示色。
 * 全局位置：OrangePetals 独立小工具，不进入图块/组编辑事务；由按钮或命令触发，直接修改物体属性并留在文档里。
 * 关键概念：ObjectAttributes.ColorSource 决定颜色来源，只有设为 ColorFromObject 时 ObjectColor 才会生效；属性先 Duplicate 再整体写回，避免污染原属性对象。
 * 注意事项：图块实例引用（InstanceReference）被显式跳过，其显示色由定义或图层控制；返回值逻辑存在可疑点，见 RunCommand 的 remarks。
 */
using System;
using System.Drawing;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// RandomObjectColor 命令实现；为每个选中物体指定独立随机颜色，用于在视口中区分单个物体。
    /// </summary>
    public class RandomObjectColor : Command
    {
        /// <summary>构造时登记命令单例。</summary>
        public RandomObjectColor()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("d3bae9b6-a83f-411b-a603-fd3c6bc2082b");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static RandomObjectColor Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "RandomObjectColor";
        /// <summary>
        /// 要求选择一批物体，跳过图块实例引用，为其余每个物体复制属性、把 ColorSource 设为 ColorFromObject 并写入随机颜色。
        /// </summary>
        /// <remarks>
        /// 可疑点：局部变量 i 始终为 0，结尾 if (i &gt; 0) 永不成立，因此即使成功也总返回 Result.Nothing（疑似漏写 i++）。此处只记录，未改动。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.RandomObjectColor);
            Result result = RhinoGet.GetMultipleObjects("Select Objects", false, ObjectType.AnyObject, out ObjRef[] objs);
            int i = 0;
            if (result == Result.Success)
            {
                Random random = new Random();
                foreach (ObjRef obj in objs)
                {
                    RhinoObject rObj = obj.Object();
                    if (rObj.ObjectType == ObjectType.InstanceReference) continue;
                    Color color = Color.FromArgb(random.Next(255), random.Next(255), random.Next(255));
                    ObjectAttributes attributes = rObj.Attributes.Duplicate();
                    attributes.ColorSource = ObjectColorSource.ColorFromObject;
                    attributes.ObjectColor = color;
                    doc.Objects.ModifyAttributes(obj, attributes, true);
                }
            }
            if (i > 0) return Result.Success;
            else return Result.Nothing;
        }
    }
}
