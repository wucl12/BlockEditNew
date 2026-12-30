/*
 * 文件：BlockEditNew/Commands/OrangePetals/ExtendBothSide.cs
 * 职责：把用户选中的多条曲线沿两端各延长指定长度，并原地替换原物体。
 * 全局位置：OrangePetals 独立小工具，不参与图块/组的编辑事务；由工具栏按钮或直接输入命令 ExtendBothSide 触发，内部只依赖 RhinoCommon 的 Curve.Extend。
 * 关键概念：CommandSetting 统一收集参数并让 GetOption 记住上次输入；CurveExtensionStyle.Smooth 让延长段与曲线在端点处切线连续。
 * 注意事项：Length 为 0 或负数时直接跳过选择（仍返回 Success）；每条曲线通过 doc.Objects.Replace 换掉，会各产生一条 Undo 记录。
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
    /// ExtendBothSide 命令实现；单例只用于让 CommandSetting 回读上次参数与提供统一入口，插件不持久化它的状态。
    /// </summary>
    /// <remarks>
    /// 命令 Guid 与 EnglishName 是用户宏/按钮的外部契约，不可更改。
    /// </remarks>
    public class ExtendBothSide : Command
    {
        /// <summary>构造时把 Rhino 创建的命令实例登记到 Instance，供其它代码读取命令级 Settings。</summary>
        public ExtendBothSide()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定所依赖的稳定标识。</summary>
        public override Guid Id => new Guid("9397b160-9dc4-427b-8ebf-c206aab1812b");
        /// <summary>当前命令实例；由构造函数赋值，插件加载后由 Rhino 创建。</summary>
        public static ExtendBothSide Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "ExtendBothSide";
        /// <summary>
        /// 命令主流程：读取记忆的 Length，若为正数则要求至少选择一条曲线，逐条平滑延长两端并替换物体。
        /// </summary>
        /// <remarks>
        /// 副作用：修改文档物体（Replace，含 Undo）。用户取消选择时仍返回 Success，只是什么都不做。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ExtendBothSide);
            CommandSetting setting = new CommandSetting(doc, "ExtendSetting", this);
            setting.AddDouble("Length", 1, 0);
            setting.LoopSetting();
            double length = setting.GetDouble("Length");
            if (length > 0 && RhinoGet.GetMultipleObjects("SelCrv", true, ObjectType.Curve, out ObjRef[] objs) == Result.Success)
            {
                foreach (ObjRef obj in objs)
                {
                    Curve crv = obj.Curve();
                    doc.Objects.Replace(obj.ObjectId, crv.Extend(CurveEnd.Both, length, CurveExtensionStyle.Smooth));
                }
            }
            return Result.Success;
        }
    }
}
