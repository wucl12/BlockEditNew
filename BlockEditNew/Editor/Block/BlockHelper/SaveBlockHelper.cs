/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs
 * 职责：Block 保存的核心算法：挑出可保存物体、把它们逆变换回定义空间、写回或新建 InstanceDefinition，并处理空块引发的定义删除。
 * 全局位置：全部由 BlockProcess.PerformSave 调用，顺序为 ScanSavedObjects、SaveBlockPreUndo，然后在 UndoHelper.RecordUndoAtSaving 作用域内调用 SaveBlockWithUndo；之后 PerformSave 负责删除剩余物体并输出命令行提示。
 * 关键概念：块内物体处于世界空间，写回定义前必须乘 InstanceInfo.InverseTransform；MakeUnique 时新建定义并 ReplaceInstanceObject，否则原地 ModifyGeometry；可保存集合来自 ProcessObjects.AllCanSaveObjects。
 * 注意事项：Hatch 与 TextEntity 需要特殊逆变换路径，普通几何在镜像实例下要先 FlipGeometry 再逆变换；空块会级联删除只由它构成的父定义；文件内两处 #warning 是已知待办（无效物体检查、清理层级范围）。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// Block 保存流程的静态算法集合：只操作传入的 BlockProcess 与文档，自身不保存状态。
    /// </summary>
    /// <remarks>
    /// 调用顺序强耦合：ScanSavedObjects 必须在 UndoHelper.DeleteInEditUndos 之前；SaveBlockWithUndo 必须在 UndoHelper.RecordUndoAtSaving 作用域内。
    /// </remarks>
    static class SaveBlockHelper
    {
        /// <summary>
        /// 从所有可保存物体中筛选真正要写回定义的对象：引用父级定义的嵌套实例直接删除，其余先恢复为正常状态再纳入结果。
        /// </summary>
        /// <param name="owner">正在保存的 BlockProcess。</param>
        /// <returns>要写回定义的文档物体；此时仍是世界空间，逆变换由 SaveBlockWithUndo 完成。</returns>
        /// <remarks>
        /// AddAsCut 的原物体被标记为 OutsideObjectsAddAsCut 并保持 Hidden，不在这里处理而是标记删除。方法内保留 #warning WIP Check Invalid Objects，提示尚未校验无效物体。
        /// </remarks>
        public static RhinoObject[] ScanSavedObjects(BlockProcess owner)
        {
            List<RhinoObject> toSaveObjects = new List<RhinoObject>();
            //List<RhinoObject> toDeleteObjects = new List<RhinoObject>();

            foreach(RhinoObject inEditObj in owner.ProcessObjects.AllCanSaveObjects())
            {
                if (owner.InstanceInfo.IsParentBlock(inEditObj))
                {
                    owner.Utils.DeleteRhinoObject(inEditObj);
                }
                else
                {
                    owner.Utils.Normal(inEditObj);
                    toSaveObjects.Add(inEditObj);
                }
            }
#warning WIP Check Invalid Objects
            return toSaveObjects.ToArray();
        }
        /// <summary>
        /// 保存前的前置处理：若要保存的物体为空（保存成空块），先把引用该定义的实例清理 EditInfo 并恢复为正常，以便随后删除定义；
        /// 另外在开关 EnableGroupInBlockSaveChecker 打开、物体仍带组、且当前 Rhino 原生不支持块内组（Rhino 9 之前）时提示“块内不能保存组”。
        /// </summary>
        /// <param name="owner">正在保存的 BlockProcess。</param>
        /// <param name="toSaveObjects">ScanSavedObjects 的结果。</param>
        /// <remarks>
        /// 处理当 Save 空 Block 时的删除问题；GetReferences 传 1 而不是 2，否则只扫描 Definitions。方法内 #warning 指出尚未确定应清除所有层还是仅当前层。
        /// </remarks>
        public static void SaveBlockPreUndo(BlockProcess owner, RhinoObject[] toSaveObjects)
        {
            // 处理当 Save 空 Block 时的删除问题
            if (toSaveObjects.Length == 0)
            {
                // 需要把相关的Block都变成Normal才可以删除已经变成空的Block
                InstanceObject[] sameInstances = owner.Doc.InstanceDefinitions[owner.InstanceInfo.DefinitionIndex].GetReferences(1);// 不能是 2，否则只扫描 Definitions
                foreach (InstanceObject robj in sameInstances)
                {
                    // 这样Undo后才能看到。
                    owner.EditInfo.CleanProcessEditInfo(robj);
# warning 需要考虑，是否清除所有层，还是只是这一层
                    owner.Utils.Normal(robj);// 回复正常
                }
            }
            // Rhino 9 起原生块编辑会保留块内组，保存时不再提示；
            // Rhino 8 及更早版本不保留，提示仍然有效。
            if(!CompatibleHelper.CanKeepGroupInBlock && SettingsManager.Get(CustomSettings.EnableGroupInBlockSaveChecker) && toSaveObjects.Any(x=>x.Attributes.GroupCount>0))
            {
                Rhino.UI.Dialogs.ShowMessage(Localize.CannotSaveGroupInBlock, Localize.Warning);
            }
        }
        /// <summary>
        /// 保存主体：把每个物体逆变换回定义空间（Hatch 与 TextEntity 走专门路径，镜像实例下普通几何先翻转），
        /// 再按 MakeUnique 决定新建定义并替换实例，还是原地 ModifyGeometry；没有几何时转而删除定义。
        /// </summary>
        /// <param name="owner">正在保存的 BlockProcess，提供 InstanceInfo、MakeUnique 与文档表。</param>
        /// <param name="toSaveObjects">要写回的文档物体（世界空间）。</param>
        /// <remarks>
        /// 副作用：新增或修改 InstanceDefinition、替换实例物体、清理物体属性上的 BlockEditUserData；必须在 Save Undo 记录的作用域内调用。
        /// MakeUnique 且几何为空时什么都不做（既不新建也不删除）。
        /// </remarks>
        public static void SaveBlockWithUndo(BlockProcess owner, IEnumerable<RhinoObject> toSaveObjects)
        {
            List<GeometryBase> transformedBackGeos = new List<GeometryBase>();
            List<ObjectAttributes> transformedBackAttrs = new List<ObjectAttributes>();
            foreach (RhinoObject subObj in toSaveObjects)
            {
                // Inverse Transform Object
                Transform inverseTransform = owner.InstanceInfo.InverseTransform;
                GeometryBase geometryBase = subObj.DuplicateGeometry();
                if (geometryBase is Hatch hatch)
                {
                    //hatch.ScalePattern(inverseTransform);
                    //Point3d basePoint = hatch.BasePoint;
                    //basePoint.Transform(inverseTransform);
                    //hatch.BasePoint = basePoint;
                    //double patternRotation = hatch.PatternRotation;
                    //double v = Math.Cos(patternRotation);
                    //double u = Math.Sin(patternRotation);
                    //Plane plane = hatch.Plane;
                    //Vector3d vector3d = plane.PointAt(u, v) - plane.Origin;
                    //vector3d.Unitize();
                    //plane.Transform(inverseTransform);
                    //u = plane.XAxis * vector3d;
                    //v = plane.YAxis * vector3d;
                    //patternRotation = Math.Atan2(u, v);
                    //hatch.PatternRotation = patternRotation;
                    hatch.Transform(inverseTransform);
                }
                else if (geometryBase is TextEntity textEntity)
                {
                    DimensionStyle dimensionStyle = owner.Doc.DimStyles.Find(textEntity.DimensionStyleId, ignoreDeleted: true);
                    if (dimensionStyle != null) _ = textEntity.Transform(inverseTransform, dimensionStyle);
                    else textEntity.Transform(inverseTransform);
                }
                else
                {
                    if (owner.InstanceInfo.TransformFlip) FlipGeometry(ref geometryBase);
                    geometryBase.Transform(inverseTransform);
                }
                transformedBackGeos.Add(geometryBase);
                ObjectAttributes objectAttributes = subObj.Attributes.Duplicate();
                objectAttributes.Transform(inverseTransform);

                objectAttributes.CleanUserDataInAttributes(); // Clean BlockEdit User Attributes

                transformedBackAttrs.Add(objectAttributes);
            }
            int definitionIndex = owner.InstanceInfo.DefinitionIndex;
            Guid instanceId = owner.InstanceInfo.InstanceId;
            if (owner.MakeUnique)
            {
                if (transformedBackGeos.Count > 0)
                {
                    string newBlockName = owner.Doc.InstanceDefinitions.GetUnusedInstanceDefinitionName(owner.NameHelper.Name);
                    definitionIndex = owner.Doc.InstanceDefinitions.Add(newBlockName, "", Point3d.Origin, transformedBackGeos, transformedBackAttrs);
                    owner.InstanceInfo.UpdateDefinitionIndex(definitionIndex);
                    // After save, this process is disposed and no longer need to update.
                    // SameDefinitionBoundingBoxes.Clear(); 
                    // FindSameDefinitionsInParentLevel(); 
                    if (!owner.Doc.Objects.ReplaceInstanceObject(owner.InstanceInfo.InstanceId, definitionIndex))
                    {
                        RhinoApp.WriteLine(Localize.CannotModifyBlockDefinition, instanceId);
                    }
                }
            }
            else
            {
                if (transformedBackGeos.Count > 0)
                {
                    if (!owner.Doc.InstanceDefinitions.ModifyGeometry(definitionIndex, transformedBackGeos, transformedBackAttrs))
                    {
                        RhinoApp.WriteLine(Localize.CannotModifyBlockDefinition, instanceId);
                    }
                }
                else
                {
                    DeleteInstanceDefinition(owner.Doc, owner.Utils, definitionIndex, owner.InstanceInfo.DefinitionName);
                }
            }
        }
        /// <summary>
        /// 删除一个图块定义及其全部引用实例；对“子物体全部引用了该定义”的父定义递归删除，避免留下空的嵌套块。
        /// </summary>
        /// <param name="doc">目标文档。</param>
        /// <param name="utils">用于批量删除实例的工具。</param>
        /// <param name="definitionIndex">要删除的定义索引。</param>
        /// <param name="name">定义名，仅用于失败日志。</param>
        /// <remarks>
        /// 先用 GetReferences 传 0 删除不嵌套的实例引用，再检查嵌套父定义；最后 InstanceDefinitions.Delete 失败时输出本地化日志。
        /// </remarks>
        static void DeleteInstanceDefinition(RhinoDoc doc, UtilsHelper utils , int definitionIndex, string name)
        {
            // 先删除所有不嵌套的Instance
            InstanceObject[] sameInstances = doc.InstanceDefinitions[definitionIndex].GetReferences(0);
            utils.DeleteRhinoObjects(sameInstances);

            InstanceObject[] nestedParents = doc.InstanceDefinitions[definitionIndex].GetReferences(1);
            foreach(InstanceObject nestedParent in nestedParents)
            {
                InstanceDefinition nestDefinition = nestedParent.InstanceDefinition;
                bool isInstanceChildAllCurrentInstance = nestDefinition.GetObjects().All(x => x is InstanceObject childInstance && childInstance.InstanceDefinition.Index == definitionIndex);
                if (isInstanceChildAllCurrentInstance)
                {
                    DeleteInstanceDefinition(doc, utils, nestDefinition.Index, nestDefinition.Name);
                }
            }
            if (!doc.InstanceDefinitions.Delete(definitionIndex, true, false))
            {
                // 这里需要把相关的Block都变成Normal才可以删除
                RhinoApp.WriteLine(Localize.CannotDeleteBlockDefinition, $"{name} [{definitionIndex}]");
            }
        }
        /// <summary>
        /// 逆变换前的镜像补正：Extrusion 在不可变形时转成 Brep 再 Flip，Brep 与 Mesh 各按自身方式 Flip。
        /// </summary>
        /// <param name="geo">被就地翻转的几何引用；Extrusion 不可变形时会被替换为 Brep。</param>
        /// <remarks>
        /// 依据 GeometryBase.MakeDeformable 的返回值判断是否需要转换 Extrusion；其它几何类型不做处理。
        /// </remarks>
        static void FlipGeometry(ref GeometryBase geo)
        {
            bool deformable = geo.MakeDeformable();
            switch (geo)
            {
                case Extrusion extrusion:
                    if (!deformable)
                    {
                        Brep bp = extrusion.ToBrep();
                        bp.Flip();
                        geo = bp;
                    }
                    break;
                case Brep brep:
                    brep.Flip();
                    break;
                case Mesh mesh:
                    mesh.Flip(true, true, true);
                    break;
            }
        }
    }
}
