/*
 * 文件：BlockEditNew/Commands/OrangePetals/MoveLayers.cs
 * 职责：把源图层上的物体（含图块定义内部的物体与实例）重新指到目标图层，并可选择删除源图层。
 * 全局位置：独立小工具，不参与编辑事务；交互流程依赖 Rhino 图层面板的选中状态与 Helper/CommandSetting 收集命令行选项。
 * 关键概念：图层索引改写走 Attributes.LayerIndex + CommitChanges；图块实例要先拿子物体几何、按实例变换的逆回到定义空间，再用 InstanceDefinitions.ModifyGeometry 写回；删除层前若删到当前层会先把当前层切到目标。
 * 注意事项：对图块实例的改写会作用于所有引用同一 InstanceDefinition 的实例；GetString 收集的文本并未直接用于定位目标图层，实际目标取自图层面板选中项；非事务操作，出错即部分完成。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 移动图层，包括其中的图块。
    /// 把源图层上的物体与图块定义内部物体重新指到目标图层，可选删除源图层；命令行选项由 CommandSetting 收集。
    /// </summary>
    /// <remarks>
    /// 不进入 BlockEditNew 的编辑事务，直接修改文档；改写图块定义会影响所有引用该定义的实例。
    /// </remarks>
    public class MoveLayers : Command
    {
        /// <summary>Rhino 构造命令实例时回填静态 Instance 单例。</summary>
        public MoveLayers()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("2f3a782a-41a3-4502-86ba-8b9f75af5abf");
        /// <summary>命令单例，由构造函数回填。</summary>
        public static MoveLayers Instance { get; private set; }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "MoveLayers";
        /// <summary>
        /// 命令入口：清空并让用户在图层面板选源图层，再用 CommandSetting 询问是否删除源层；随后选目标图层，
        /// 逐个源图层把其物体（含图块定义内部物体）改到目标层，必要时删除源层并重绘。
        /// 选择不足或取消时返回 Result.Cancel；正常结束返回 Result.Success。
        /// </summary>
        /// <remarks>副作用：改写物体/图块定义的图层归属，可能删除图层；属于非事务式批量修改。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.MoveLayers);
            var Layers = doc.Layers;
            var Objects = doc.Objects;
            Layers.Select(null, true);
            string output = "";
            CommandSetting commandSetting = new CommandSetting(doc, "Select Sources Layers", this);
            commandSetting.AddBool("Source_Layers", false, "Keep", "Delete");
            commandSetting.LoopSetting();
            bool deleteLayers = commandSetting.GetBool("Source_Layers");
            if (Layers.GetSelected(out List<int> indices))
            {
                if (indices.Count < 1)
                {
                    RhinoApp.WriteLine("Select at least one layer");
                    return Result.Cancel;
                }
                else
                {
                    Layers.Select(null, true);
                    Rhino.Input.RhinoGet.GetString("Select Target Layer", true, ref output);
                    if (Layers.GetSelected(out List<int> targets) && targets.Count > 0)
                    {
                        int targetIndex = targets[0];
                        for (int i = 0; i < indices.Count; i++)
                        {
                            int index = indices[i];
                            if (index == targetIndex) continue;
                            RhinoObject[] objs = Objects.FindByLayer(Layers[index]);
                            foreach (RhinoObject obj in objs)
                                ChangeObjectLayer(doc, obj, targetIndex);
                            MoveDefinition(doc, index, targetIndex);
                            if (deleteLayers)
                            {
                                if (Layers.CurrentLayerIndex == index) Layers.SetCurrentLayerIndex(targetIndex, true);
                                Layers.Delete(index, true);
                            }
                        }
                        doc.Views.Redraw();
                    }
                    else
                    {
                        return Result.Cancel;
                    }
                }
            }
            ;
            return Result.Success;
        }
        /// <summary>
        /// 遍历所有图块定义，把定义内部图层为 layerIndex 的物体改到 targetIndex，
        /// 使图块实例即便被“移动图层”也能同步更新其内部几何的图层。
        /// </summary>
        /// <remarks>会修改共享的 InstanceDefinition，对所有引用实例生效。</remarks>
        void MoveDefinition(RhinoDoc doc, int layerIndex, int targetIndex)
        {
            foreach (var defintion in doc.InstanceDefinitions)
            {
                foreach (RhinoObject obj in defintion.GetObjects().Where(x => x.Attributes.LayerIndex == layerIndex))
                    ChangeObjectLayer(doc, obj, targetIndex);
            }
        }
        /// <summary>
        /// 递归改写单个物体的图层：普通物体直接设 Attributes.LayerIndex 并提交；
        /// 图块实例则递归处理其子物体、用实例变换的逆把子几何还原到定义空间，更新实例属性并调用 ModifyGeometry 写回定义。
        /// </summary>
        /// <remarks>无法求逆变换时直接返回，实例定义保持不变；副作用是修改文档与共享定义。</remarks>
        static void ChangeObjectLayer(RhinoDoc doc, RhinoObject obj, int currentLayerIndex)
        {
            if (obj is InstanceObject instance)
            {
                RhinoObject[] subs = instance.GetSubObjects();
                if (!instance.InstanceXform.TryGetInverse(out Rhino.Geometry.Transform transform)) return;
                foreach (RhinoObject subObj in subs)
                {
                    ChangeObjectLayer(doc, subObj, currentLayerIndex);
                    subObj.Geometry.Transform(transform);
                }
                instance.Attributes.LayerIndex = currentLayerIndex;
                instance.CommitChanges();
                doc.InstanceDefinitions.ModifyGeometry(instance.InstanceDefinition.Index, subs.Select(x => x.Geometry), subs.Select(x => x.Attributes));
            }
            else
            {
                obj.Attributes.LayerIndex = currentLayerIndex;
                obj.CommitChanges();
            }
        }
    }
}
