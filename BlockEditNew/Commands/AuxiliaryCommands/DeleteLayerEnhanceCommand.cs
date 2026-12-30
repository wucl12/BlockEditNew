/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/DeleteLayerEnhanceCommand.cs
 * 职责：删除图层前先处理图层上的内容——把图块定义子物体与文档物体各自“迁移到目标层”或“直接删除”，然后再删图层。
 * 全局位置：独立辅助命令 DeleteLayerEnhance，由命令行或菜单按钮触发；是 Rhino 原生 DeleteLayer 的增强替代，不进入 ProcessStack。
 * 关键概念：两个独立开关 InLayerBlocks（定义内子物体）与 InLayerObjects（文档物体）；
 *           只有存在需要“迁移”的对象时才要求用户再选一个目标图层；
 *           迁移定义子物体会改写共享的 InstanceDefinition，被清空的定义会整体删除。
 * 注意事项：整个过程关闭重绘并在 finally 中恢复；删除多个图层时按下标循环删除；
 *           当两个开关都选“删除”时不会选择目标层，命令末尾仍会访问目标层（见 RunCommand）；
 *           CommandSetting 创建后未调用 Dispose。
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

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "DeleteLayerEnhance"：先让用户决定图层内“块定义子物体”和“文档物体”各自如何处置（迁移或删除），
    /// 再选择要删除的图层（可多选），执行清理后删除图层并汇报计数。
    /// </summary>
    public class DeleteLayerEnhanceCommand : Command
    {
        /// <summary>
        /// 命令英文名 "DeleteLayerEnhance"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "DeleteLayerEnhance";
        public override Guid Id => new Guid("66aef240-0be7-41f0-8ad0-5edc0d00a972");
        /// <summary>
        /// 命令入口：弹出 CommandSetting 收集两个处置开关，多选要删除的图层，必要时再选迁移目标层；
        /// 随后遍历所有 InstanceDefinition 迁移或裁剪子物体（被清空的定义整体删除），
        /// 再遍历文档物体迁移或删除，最后逐个删除图层并打印统计信息。
        /// </summary>
        /// <returns>任一对话框取消返回 Cancel，正常完成返回 Success。</returns>
        /// <remarks>副作用：改写 InstanceDefinitions（可能删除定义）、移动/删除物体、删除图层；全程 RedrawEnabled=false，finally 恢复。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {

            CommandSetting setting = new CommandSetting(doc, "DeleteLayerOptions", this);
            setting.AddBool("InLayerBlocks", false, "MoveToNewLayer", "Delete");
            setting.AddBool("InLayerObjects", true, "MoveToNewLayer", "Delete");
            if (setting.LoopSetting() == GetResult.Cancel) return Result.Cancel;
            bool deleteInLayerBlocks = setting.GetBool("InLayerBlocks");
            bool deleteInLayerObjects = setting.GetBool("InLayerObjects");

            if (!Rhino.UI.Dialogs.ShowSelectMultipleLayersDialog(null, Localize.SelectLayersToDelete, false, out int[] deletedLayersIndices) || deletedLayersIndices.Length == 0)
            {
                return Result.Cancel;
            }

            int moveToIndex = -1;
            if (!(deleteInLayerBlocks && deleteInLayerObjects))
            {
                bool setCurrentLayer = false;
                if (!Rhino.UI.Dialogs.ShowSelectLayerDialog(ref moveToIndex, Localize.SelectLayersToMoveTo, true, false, ref setCurrentLayer) || moveToIndex < 0)
                {
                    return Result.Cancel;
                }
            }

            Usage.Mark(UI.Elemets.ButtonType.DeleteLayerEnhanceCommand);
            int countdefinition = 0;
            int countObject = 0;
            int deletedDefinitionCount = 0;

            doc.Views.RedrawEnabled = false;
            try
            {
                if (!deleteInLayerBlocks)
                {
                    foreach (InstanceDefinition definition in doc.InstanceDefinitions)
                    {
                        bool definitionModified = false;
                        List<GeometryBase> geos = new List<GeometryBase>();
                        List<ObjectAttributes> newAttributes = new List<ObjectAttributes>();

                        foreach (RhinoObject obj in definition.GetObjects())
                        {
                            geos.Add(obj.Geometry);
                            ObjectAttributes currentAttributes = obj.Attributes;
                            if (deletedLayersIndices.Contains(currentAttributes.LayerIndex))
                            {
                                definitionModified = true;
                                currentAttributes.LayerIndex = moveToIndex;
                            }
                            newAttributes.Add(currentAttributes);
                        }
                        if (definitionModified)
                        {
                            doc.InstanceDefinitions.ModifyGeometry(definition.Index, geos, newAttributes);
                            countdefinition++;
                        }
                    }
                }
                else
                {
                    List<InstanceDefinition> deletedDefinitions = new List<InstanceDefinition>();
                    foreach (InstanceDefinition definition in doc.InstanceDefinitions)
                    {

                        bool definitionModified = false;
                        List<GeometryBase> geos = new List<GeometryBase>();
                        List<ObjectAttributes> newAttributes = new List<ObjectAttributes>();

                        foreach (RhinoObject obj in definition.GetObjects())
                        {
                            if (deletedLayersIndices.Contains(obj.Attributes.LayerIndex))
                            {
                                definitionModified = true;
                            }
                            else
                            {
                                geos.Add(obj.Geometry);
                                newAttributes.Add(obj.Attributes);
                            }
                        }
                        if (definitionModified)
                        {
                            if (geos.Count == 0)
                            {
                                deletedDefinitions.Add(definition);
                            }
                            else
                            {
                                doc.InstanceDefinitions.ModifyGeometry(definition.Index, geos, newAttributes);
                            }
                            countdefinition++;
                        }
                    }
                    foreach (InstanceDefinition definition in deletedDefinitions)
                    {
                        doc.InstanceDefinitions.Delete(definition);
                    }
                    deletedDefinitionCount = deletedDefinitions.Count;
                }
                //此时图层中没有嵌套的Block物体了

                if (!deleteInLayerObjects)
                {
                    foreach (RhinoObject obj in doc.Objects)
                    {
                        if (deletedLayersIndices.Contains(obj.Attributes.LayerIndex))
                        {
                            obj.Attributes.LayerIndex = moveToIndex;
                            obj.CommitChanges();
                            countObject++;
                        }
                    }
                }
                else
                {
                    foreach (RhinoObject obj in doc.Objects)
                    {
                        if (deletedLayersIndices.Contains(obj.Attributes.LayerIndex))
                        {
                            doc.Objects.Delete(obj, true, true);
                            countObject++;
                        }
                    }
                }

                foreach (int deleteLayerIndex in deletedLayersIndices)
                {
                    doc.Layers.Delete(deleteLayerIndex, true);
                }
            }
            finally
            {
                doc.Views.RedrawEnabled = true;
            }
            string info = "";
            string layerName = doc.Layers[moveToIndex].Name;
            if (!deleteInLayerBlocks)
            {
                info += string.Format(Localize.MovedDefinitionSubObjectToLayer, countdefinition, layerName);
            }
            else
            {
                info += string.Format(Localize.DefinitionHaveSubObjectDeleted, countdefinition, deletedDefinitionCount);
            }
            info += "\n";
            if (!deleteInLayerObjects)
            {
                info += string.Format(Localize.MovedObjectToLayer, countObject, layerName);
            }
            else
            {
                info += string.Format(Localize.DeletedObjects, countObject);
            }
            RhinoApp.WriteLine(info);

            return Result.Success;

        }
    }
}
