/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/OriginHelper_Block.cs
 * 职责：Block 编辑中“块原点”的承载与“改原点”功能：插入锁定原点物体作为可视锚点，并支持在不移动实例的前提下重设图块定义原点。
 * 全局位置：BlockProcess 构造时创建；PerformInit 用 AddOriginPoint 放原点；用户点“改原点”按钮时走 PerformChangeOrigin 交互并在预览中显示新轴；PerformSave 里 CommitChangeOriginPoint 才真正改写定义几何与相关实例，CleanAtLastOrFail 用 DeleteOriginPoints 清理原点。
 * 关键概念：m_ChangeOriginTransform 是暂存的改原点变换（定义空间），决定预览轴与保存时的几何搬移；m_StayStillWhenChangeBlockOrigin 决定是否保持已有实例原位；ChangeOriginUnfoInfo 记录撤销所需的旧变换与新原点 id。
 * 注意事项：改原点只在保存时生效，取消即丢弃；CommitChangeOriginPoint 会重写定义几何，再遍历重建同类实例、修补直接包含该定义的父定义，但 DefinitionContainsChild 只检查一层，更深层的嵌套定义不会被修补；m_StayStillWhenChangeBlockOrigin 在每次查看交互时都被重置为 true，用户选择不会被记住。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Helper;
using BlockEditNew.UI;
using BlockEditNew.UI.Menu;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.DocObjects.Tables;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.UI;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 图块原点的管理器：维护编辑期间的原点占位物体，并把用户选定的新原点变换应用到定义几何与所有相关实例。
    /// </summary>
    /// <remarks>
    /// 与 BlockProcess 同生命周期。改原点变换先暂存于 m_ChangeOriginTransform，直到保存时才提交；预览轴通过 Preview_Block.SetNewInstanceAxis 显示。
    /// </remarks>
    class OriginHelper_Block
    {
        /// <summary>
        /// 一次“改原点”的撤销载荷：上一版原点变换与本次新建的预览原点物体 id，撤销时据此回退变换并删除多余原点。
        /// </summary>
        readonly struct ChangeOriginUnfoInfo
        {
            public Transform PreviousTransform { get; }
            public Guid NewLocationPointID { get; }
            /// <summary>
            /// 记录改动前的原点变换与本次新建的原点物体 id。
            /// </summary>
            public ChangeOriginUnfoInfo(Transform trans, Guid id)
            {
                PreviousTransform = trans;
                NewLocationPointID = id;
            }
        }
        /// <summary>
        /// 暂存的改原点变换（定义空间）。为 Unset 或单位变换时表示原点未改变；保存时由 CommitChangeOriginPoint 消费。
        /// </summary>
        Transform m_ChangeOriginTransform = Transform.Unset;
        /// <summary>
        /// 改原点时是否让已有实例保持原位（true 保持不动，false 随新原点移动）。每次交互开始时会被重置为 true。
        /// </summary>
        bool m_StayStillWhenChangeBlockOrigin = true;
        /// <summary>
        /// 原点是否已改变：仅当暂存变换有效且不是单位变换时为 true。保存与预览都以此为准。
        /// </summary>
        public bool IsOriginChanged => (m_ChangeOriginTransform.IsValid && !m_ChangeOriginTransform.IsIdentity);

        readonly BlockProcess m_Owner;
        /// <summary>
        /// 绑定 BlockProcess，后续通过它访问 InstanceInfo、ProcessObjects、预览与文档。
        /// </summary>
        public OriginHelper_Block(BlockProcess owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 在 xForm 变换后的世界原点处插入点物体，作为本层的块原点标记，并登记为 IsBlockOriginPoint 与 KeepLock。
        /// </summary>
        /// <param name="xForm">把定义原点映射到世界位置的变换（通常为实例变换，或改原点后的新变换）。</param>
        /// <returns>新建原点物体的 Id，供撤销与清理使用。</returns>
        /// <remarks>
        /// 副作用：向文档新增点物体并写入 EditInfo；退出编辑时由 ProcessObjects.DeleteOriginPoints 统一删除。
        /// </remarks>
        public Guid AddOriginPoint(Transform xForm)
        {
            Point3d pt = Point3d.Origin;
            pt.Transform(xForm);
            Guid id = m_Owner.Doc.Objects.AddPoint(pt);
            m_Owner.Utils.FindId(id, out RhinoObject obj);
            m_Owner.ProcessObjects.RecObject(obj, InEditInfo.IsBlockOriginPoint | InEditInfo.KeepLock);
            return id;
        }
        /// <summary>
        /// “改原点”按钮的入口：与用户交互取得新的原点变换，在 Undo 记录中暂存它，并让预览框画出新的实例轴。取消或变换退化时不做任何改动。
        /// </summary>
        /// <remarks>
        /// 副作用：新增预览原点物体、写入 EditInfo、注册自定义 Undo、更新 Preview_Block 的轴；整个交互在暂停 InEditUI 绘制的情况下进行。
        /// 这里只暂存变换，真正的几何改写推迟到保存时的 CommitChangeOriginPoint。
        /// </remarks>
        public void PerformChangeOrigin()
        {
            using (new InEditUI.PauseHelper())
            {
                if (m_Owner.ProcessPreview is Preview_Block previewBlock
                    && GetChangeOriginTransform(m_Owner.InstanceInfo.InverseTransform, out Transform newTransform, out Guid newPointId)
                    && newTransform.IsValid && (!newTransform.IsIdentity))
                {
                    using (new UndoHelper.RecordUndoGeneral($"ChangeOrigin '{m_Owner.DebugName}'", m_Owner.Doc))
                    {
                        m_Owner.Doc.AddCustomUndoEvent($"ChangeOrigin '{m_Owner.DebugName}'", Undo, new ChangeOriginUnfoInfo(m_ChangeOriginTransform, newPointId));
                    }
                    m_ChangeOriginTransform = newTransform;
                    previewBlock.SetNewInstanceAxis(m_Owner.InstanceInfo.InstanceXform * m_ChangeOriginTransform);
                }
            }
        }
        /// <summary>
        /// 自定义 Undo 回调：回退到上一版原点变换、删除本次新建的原点物体，并把预览轴恢复为旧状态（无改动时清空）。
        /// </summary>
        /// <remarks>
        /// 副作用：修改暂存变换、删除文档物体、让按钮布局失效并清空 Redo 记录。
        /// </remarks>
        void Undo(object sender, CustomUndoEventArgs args)
        {
            if (args.Tag is ChangeOriginUnfoInfo info && m_Owner.ProcessPreview is Preview_Block previewBlock)
            {
                m_ChangeOriginTransform = info.PreviousTransform;
                // 自定义 Undo 回调里删点也会被 Rhino 录成一条新的 Undo，导致第二次 Undo 空转、Redo 失效。
                UndoHelper.WithoutUndoRecording(m_Owner.Doc, () =>
                {
                    m_Owner.Utils.DeleteRhinoObject(info.NewLocationPointID);
                });
                if (IsOriginChanged && m_ChangeOriginTransform.IsValid) previewBlock.SetNewInstanceAxis(m_Owner.InstanceInfo.InstanceXform * m_ChangeOriginTransform);
                else previewBlock.SetNewInstanceAxis(Transform.Unset);
                InEditUI.Instance.Buttons.Painter.ExpireLayout();
                m_Owner.Doc.ClearRedoRecords();
            }
        }
        /// <summary>
        /// 与用户交互取得新的块原点：可选“点”或“平面”两种输入方式，并可切换是否让已有实例保持原位；
        /// 成功时输出把定义空间搬向新原点的变换，以及用于显示的预览点 id。
        /// </summary>
        /// <param name="inverseTransform">实例逆变换，用于把世界坐标的新原点换算回定义空间。</param>
        /// <param name="newTransform">输出：定义空间的改原点变换；取消或退化时为 Transform.Unset。</param>
        /// <param name="newPointId">输出：新建预览原点物体的 Id，失败时为 Guid.Empty。</param>
        /// <returns>是否取得了有效的新原点。</returns>
        /// <remarks>
        /// 副作用：弹出命令行选项、按需新建原点物体；每次调用都会把 m_StayStillWhenChangeBlockOrigin 先重置为 true 再读取用户选择。
        /// </remarks>
        bool GetChangeOriginTransform(Transform inverseTransform, out Transform newTransform, out Guid newPointId)
        {
            newTransform = Transform.Unset;
            newPointId = Guid.Empty;
            bool setPoint = true;
            m_StayStillWhenChangeBlockOrigin = true;
            string prompt = Localize.ChangeBlockOrigin;
            CommandSetting setting = new CommandSetting(m_Owner.Doc, prompt);
            string optionNamePointOrPlane = Localize.PointOrPlane;
            string optionNameStayStill = Localize.KeepSameBlocksStayStill;

            setting.AddBool(optionNamePointOrPlane, setPoint, Localize.UsePlane, Localize.UsePoint);
            setting.AddBool(optionNameStayStill, m_StayStillWhenChangeBlockOrigin, Localize.ChangeWithNewOrigin, Localize.StayStill);
            if (setting.LoopSetting() == GetResult.Cancel)
            {
                return false;
            }
            setPoint = setting.GetBool(optionNamePointOrPlane);
            m_StayStillWhenChangeBlockOrigin = setting.GetBool(optionNameStayStill);

            Result result = Result.Success;
            Point3d newOrigin = Point3d.Unset;
            Plane newPlane = Plane.Unset;
            if (setPoint)
            {
                result = RhinoGet.GetPoint(Localize.SetNewBlockOriginPoint, false, out newOrigin);
            }
            else
            {
                newPlane = RhinoGetPlane.GetPlane();
            }
            if (result == Result.Success && (newOrigin.IsValid || newPlane.IsValid))
            {
                Vector3d newPointForPreview;
                if (setPoint)
                {
                    Point3d pt = Point3d.Origin;
                    newPointForPreview = newOrigin - pt;
                    newOrigin.Transform(inverseTransform);
                    if (pt.DistanceToSquared(newOrigin) > 0)
                    {
                        newTransform = Transform.Translation(newOrigin - pt);
                    }
                    else
                    {
                        newTransform = Transform.Unset;
                        return false;
                    }
                }
                else
                {
                    newPointForPreview = newPlane.Origin - Point3d.Origin;

                    newPlane.Transform(inverseTransform);
                    newTransform = Transform.PlaneToPlane(Plane.WorldXY, newPlane);
                }
                newPointId = AddOriginPoint(Transform.Translation(newPointForPreview));
                return true;
            }
            return false;
        }
        //#ChangeOrigin
        // 需要放在历史记录里
        /// <summary>
        /// 保存阶段的改原点提交：先用暂存变换的逆把定义内所有几何搬移到位，再把文档中所有引用该定义的实例、以及父定义中对它的引用重建到新位置；
        /// 用户选择“随新原点移动”时跳过实例位置修补。执行完毕清空暂存变换。
        /// </summary>
        /// <remarks>
        /// 副作用：改写 InstanceDefinition 几何与属性、删除并重建实例物体、修改包含该定义的父定义。
        /// 仅在 IsOriginChanged 且暂存变换可逆时执行；定义缺失或 ModifyGeometry 失败会回退并提示。DefinitionContainsChild 只检查直接子实例，间接嵌套的父定义不会被修补。
        /// </remarks>
        public void CommitChangeOriginPoint()
        {
            //ChangeOriginTransform = Transform.Translation(newOrigin - pt);
            //从原点移向新的点
            //所有的图块应该transform
            //所有图块内的物体应该InverseTransform
            int definitionIndex = m_Owner.InstanceInfo.DefinitionIndex;

            if (IsOriginChanged && m_ChangeOriginTransform.TryGetInverse(out Transform instanceGeoTransform))
            {
                //Plane transformPlane = Plane.WorldXY;
                //transformPlane.Transform(ChangeOriginTransform);

                InstanceDefinitionTable definitions = m_Owner.Doc.InstanceDefinitions;

                InstanceDefinition thisDefinition = definitions[definitionIndex];
                if (thisDefinition is null || thisDefinition.IsDeleted)
                {
                    m_ChangeOriginTransform = Transform.Unset;
                    return;
                }

                List<GeometryBase> newDefinitionGeos = new List<GeometryBase>();
                List<ObjectAttributes> newDefinitionAttrs = new List<ObjectAttributes>();

                foreach (RhinoObject subObj in thisDefinition.GetObjects())
                {
                    GeometryBase geometryBase = subObj.Geometry.Duplicate();
                    //geometryBase.Transform(Transform.PlaneToPlane(transformPlane, Plane.WorldXY));
                    geometryBase.Transform(instanceGeoTransform);
                    newDefinitionGeos.Add(geometryBase);
                    newDefinitionAttrs.Add(subObj.Attributes.Duplicate());
                }
                if (definitions.ModifyGeometry(definitionIndex, newDefinitionGeos, newDefinitionAttrs))
                {
                    if (!m_StayStillWhenChangeBlockOrigin)
                    {
                        m_ChangeOriginTransform = Transform.Unset;
                        return;
                    }
                    //更改剩余所有物体的移动
                    int containedInstanceIndex = thisDefinition.Index;
                    foreach (InstanceObject instance in m_Owner.Doc.Objects.GetObjectsByType<InstanceObject>(SettingsAllObject))
                    {
                        if (instance.InstanceDefinition.Index == containedInstanceIndex)
                        {
                            Transform xForm = instance.InstanceXform;

                            ObjectAttributes objectAttributes = instance.Attributes.Duplicate();
                            //在最外层的该物体
                            m_Owner.Utils.DeleteRhinoObject(instance);
                            m_Owner.Doc.Objects.AddInstanceObject(containedInstanceIndex, xForm * m_ChangeOriginTransform, objectAttributes);
                        }
                    }
                    foreach (InstanceDefinition definition in definitions)
                    {
                        if (definition.Index == containedInstanceIndex) continue;
                        if (DefinitionContainsChild(definition, containedInstanceIndex))
                        {
                            //这个定义包含这个需要移动的图块
                            List<GeometryBase> newGeosSub = new List<GeometryBase>();
                            List<ObjectAttributes> newAttrsSub = new List<ObjectAttributes>();

                            foreach (RhinoObject subObj in definition.GetObjects())
                            {
                                GeometryBase geometryBase = subObj.Geometry;
                                if (subObj is InstanceObject instance && instance.InstanceDefinition.Index == containedInstanceIndex)
                                {
                                    InstanceReferenceGeometry refGeo = geometryBase as InstanceReferenceGeometry;
                                    InstanceReferenceGeometry newRefGeo =
                                        new InstanceReferenceGeometry(refGeo.ParentIdefId, instance.InstanceXform * m_ChangeOriginTransform);
                                    newGeosSub.Add(newRefGeo);
                                }
                                else newGeosSub.Add(geometryBase.Duplicate());
                                newAttrsSub.Add(subObj.Attributes.Duplicate());
                            }
                            definitions.ModifyGeometry(definition.Index, newGeosSub, newAttrsSub);
                        }
                    }
                }
                else
                {
                    Dialogs.ShowMessage(Localize.CannotChangeOriginPoint, Localize.Error);
                }
            }
            m_ChangeOriginTransform = Transform.Unset;

        }
        /// <summary>
        /// 判断某个定义是否直接包含指定索引的子定义（只看一层，不递归）。
        /// </summary>
        /// <param name="parent">待检查的父定义。</param>
        /// <param name="containedInstanceIndex">要找的子定义索引。</param>
        /// <returns>直接包含时返回 true。</returns>
        bool DefinitionContainsChild(InstanceDefinition parent, int containedInstanceIndex)
        {
            foreach (RhinoObject obj in parent.GetObjects())
            {
                if (obj is InstanceObject)
                {
                    InstanceObject instance = obj as InstanceObject;
                    if (instance.InstanceDefinition.Index == containedInstanceIndex) return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 遍历文档实例物体时的枚举设置：包含隐藏、锁定与灯光对象，不含夹点与已删除对象。
        /// </summary>
        ObjectEnumeratorSettings SettingsAllObject => new ObjectEnumeratorSettings()
        {
            IncludeGrips = false,
            HiddenObjects = true,
            IncludeLights = true,
            LockedObjects = true,
            DeletedObjects = false,
        };
    }
}
