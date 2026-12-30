/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/BlockChangeLayerCommand.cs
 * 职责：把选中的图块实例整层迁移到用户指定的图层——连同实例定义内部的所有子物体一起改写图层。
 * 全局位置：独立辅助命令 ChangeBlockLayer，由命令行或菜单按钮直接触发，不进入 ProcessStack 编辑流程；
 *           与 BlockInCPlane、LayerToBlock、DeleteLayerEnhance 同属“图层整理”类工具。
 * 关键概念：目标图层由 Rhino 的“已选中图层”（doc.Layers.GetSelected）决定；对嵌套实例递归处理，
 *           并用 InstanceDefinitions.ModifyGeometry 把变换后的子物体写回共享的 InstanceDefinition。
 * 注意事项：修改的是图块定义本身，会波及文档中引用该定义的所有实例；仅在恰好选中一个图层时才继续，
 *           但完全没有选中图层时不会提示，而是默默使用默认索引 0（见 RunCommand）。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "ChangeBlockLayer"：把选中的图块实例迁移到用户选中的一个图层上。
    /// 对实例内部的嵌套图块递归改写，并通过 ModifyGeometry 把子物体新图层写回实例定义，
    /// 因此会同时影响文档中共享该定义的所有实例。
    /// </summary>
    public class BlockChangeLayerCommand : Command
    {
        /// <summary>
        /// 命令英文名 "ChangeBlockLayer"，是用户宏、按钮与追踪编号绑定的外部契约，不可更改。
        /// </summary>
        public override string EnglishName
        {
            get { return "ChangeBlockLayer"; }
        }
        /// <summary>
        /// 命令入口：提示选择若干 InstanceReference，取当前“已选中图层”中唯一的那个作为目标，
        /// 再逐个调用 ChangeObjectLayer 执行迁移。
        /// </summary>
        /// <returns>透传 RhinoGet 的选取结果；选中图层数不为 1 时返回 Cancel。</returns>
        /// <remarks>副作用：直接改写图块定义，无法用一次性 Undo 精确回退到迁移前（依赖 Rhino 的记录）。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            int currentLayerIndex = 0;
            Result result = RhinoGet.GetMultipleObjects(Localize.SelectBlocksToChangeLayer, true, ObjectType.InstanceReference, out ObjRef[] objrefs);
            if (result == Result.Success)
            {
                Usage.Mark(UI.Elemets.ButtonType.BlockChangeLayerCommand);
                if (doc.Layers.GetSelected(out List<int> indices))
                {
                    if (indices.Count == 1)
                        currentLayerIndex = indices[0];
                    else
                    {
                        RhinoApp.WriteLine(Localize.PleaseSelectOneLayer);
                        return Result.Cancel;
                    }
                };
                foreach (ObjRef objref in objrefs)
                {
                    ChangeObjectLayer(objref.Object(), currentLayerIndex);
                }

            }
            return result;
        }

        /// <summary>
        /// 把单个物体（或整个图块实例）迁到 currentLayerIndex 指定的图层。
        /// 对 InstanceObject：先取其全部子物体，用实例变换的逆把子物体几何搬回定义坐标系，递归迁移子物体，
        /// 提交实例自身属性后用 ModifyGeometry 把子物体几何与属性写回实例定义。
        /// 对普通物体只改 Attributes.LayerIndex 并 CommitChanges。
        /// </summary>
        /// <remarks>副作用：修改共享 InstanceDefinition；实例变换不可逆时静默返回，子物体保持原图层。</remarks>
        void ChangeObjectLayer(RhinoObject obj, int currentLayerIndex)
        {
            if (obj is InstanceObject instance)
            {
                RhinoObject[] subs = instance.GetSubObjects();
                if (!instance.InstanceXform.TryGetInverse(out Rhino.Geometry.Transform transform)) return;
                foreach (RhinoObject subObj in subs)
                {
                    ChangeObjectLayer(subObj, currentLayerIndex);
                    subObj.Geometry.Transform(transform);
                }
                instance.Attributes.LayerIndex = currentLayerIndex;
                instance.CommitChanges();

                obj.Document.InstanceDefinitions.ModifyGeometry(instance.InstanceDefinition.Index, subs.Select(x => x.Geometry), subs.Select(x => x.Attributes));
            }
            else
            {
                obj.Attributes.LayerIndex = currentLayerIndex;
                obj.CommitChanges();
            }
        }
        public override Guid Id => new Guid("5f0f68da-a695-457e-af92-baf8f16e9bd5");
    }
}
