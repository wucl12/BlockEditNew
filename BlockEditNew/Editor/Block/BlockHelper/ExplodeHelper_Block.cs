/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/ExplodeHelper_Block.cs
 * 职责：进入图块编辑时，把图块定义里的子物体按实例变换复制成真正的文档物体（即“炸开”），并逐个登记进 ProcessObjects。
 * 全局位置：BlockProcess 构造时创建，PerformInit 中 ExplodeObjectsAndRecord 是编辑流程的第一个实质性动作；产生的物体带 InEditInfo.Exploded，保存时由 SaveBlockHelper 逆变换后写回定义。
 * 关键概念：InstanceInfoHelper 提供定义子物体列表与实例变换；嵌套的 InstanceObject 子物体不是复制几何，而是重新 AddInstanceObject 以保留引用。
 * 注意事项：故意不用 Rhino 原生的 AddExplodedInstancePieces，因为原生炸开会丢失 UserString；当变换行列式为负且非纯镜像时要翻转 Brep/Mesh 补正法线；CreateInstanceObject 失败返回 null，调用方目前只把 id 收集到 invalidObjects 后丢弃。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.Stacks;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 图块编辑的“炸开”执行者：遍历图块定义的子物体，在文档中生成带实例变换的等价物体，并逐个记账。
    /// </summary>
    /// <remarks>
    /// 在 BlockProcess.PerformInit 中被调用一次，此时 ObjectWatcher 处于暂停状态，可以直接操作文档。
    /// </remarks>
    class ExplodeHelper_Block
    {
        readonly Process_Base m_Owner;
        /// <summary>
        /// 绑定发起炸开的 Process，后续文档操作都通过它的 Doc 与 ProcessObjects 完成。
        /// </summary>
        public ExplodeHelper_Block(Process_Base process)
        {
            m_Owner = process;
        }
        /// <summary>
        /// 炸开实例的全部定义子物体：逐个生成文档物体，成功者以 InEditInfo.Exploded 记入 ProcessObjects，失败者只收集 id（当前实现未再使用）。
        /// </summary>
        /// <param name="instanceInfo">被编辑实例的快照，提供子物体列表与实例变换。</param>
        /// <remarks>
        /// 副作用：只向文档新增物体，不删除定义中的原始物体。代码注释说明了为何弃用原生 AddExplodedInstancePieces（会丢 UserString）。
        /// </remarks>
        public void ExplodeObjectsAndRecord(InstanceInfoHelper instanceInfo)
        {
            // 不用原生的，不会丢失UserString
            // Do not use the original, it will lose UserString
            // var ids = doc.Objects.AddExplodedInstancePieces(instanceObject, false, false);
            // explodedObjects.UnionWith(ids);
            RhinoObject[] childObjects = instanceInfo.GetChildObjects();
            List<Guid> invalidObjects = new List<Guid>();

            foreach (RhinoObject childObject in childObjects)
            {
                RhinoObject explodedObject = CreateInstanceObject(childObject, instanceInfo.InstanceXform);
                if (explodedObject != null)
                {
                    m_Owner.ProcessObjects.RecObject(explodedObject, InEditInfo.Exploded);
                }
                else
                {
                    invalidObjects.Add(childObject.Id);
                }
            }
        }
        /// <summary>
        /// 由定义子物体生成对应的文档物体：InstanceObject 走 AddInstanceObject 以保留嵌套引用，其余走 ObjectTable.Transform 复制；任何一步失败都返回 null（Fail returns null）。
        /// 返回的物体在必要时已被翻转，以保证法线朝向正确。
        /// </summary>
        /// <param name="sourceObject">定义中的源物体。</param>
        /// <param name="xform">作用到源物体上的实例变换。</param>
        /// <remarks>
        /// 当变换行列式为负且不是纯镜像（行列式与 -1 的差超过 0.000001）时，对非实体 Brep 与 Mesh 调用 Flip，抵消非等比缩放导致的翻面。
        /// </remarks>
        RhinoObject CreateInstanceObject(RhinoObject sourceObject, Transform xform)
        {
            if (sourceObject == null)
            {
                return null;
            }
            Guid explodedObjectId;
            if (sourceObject is InstanceObject sourceInstanceObject)
            {
                InstanceDefinition instanceDefinition = sourceInstanceObject.InstanceDefinition;
                explodedObjectId = m_Owner.Doc.Objects.AddInstanceObject(instanceDefinition.Index, xform * sourceInstanceObject.InstanceXform, sourceInstanceObject.Attributes);
            }
            else
            {
                try
                {
                    explodedObjectId = m_Owner.Doc.Objects.Transform(sourceObject.Id, xform, false);
                }
                catch
                {
                    return null;
                }
            }
            RhinoObject explodedObject = m_Owner.Doc.Objects.Find(explodedObjectId);
            if (explodedObject == null)
            {
                return null;
            }

            if(xform.Determinant < 0 && Math.Abs(xform.Determinant + 1) > 0.000001)// 当不等比缩放，且Mirror时，需要反转。纯 Mirror 时不用。但是有容差。
            {
                // 补丁，非等比缩放的Transform，会使Brep/Mesh翻面
                if (explodedObject is BrepObject bpObject && !bpObject.BrepGeometry.IsSolid)
                {
                    bpObject.BrepGeometry.Flip();
                    bpObject.CommitChanges();
;               }
                if(explodedObject is MeshObject meshObject)
                {
                    meshObject.MeshGeometry.Flip(true,true,true);
                    meshObject.CommitChanges();
                }
            }


            // 这一段复制自官方。但是没有启用？原因待调查
            //if (explodedObject is HatchObject hatchObject)
            //{
            //    Hatch hatchGeometry = hatchObject.HatchGeometry;
            //    if (hatchGeometry != null)
            //    {
            //        hatchGeometry.ScalePattern(xform);
            //        Point3d basePoint = hatchGeometry.BasePoint;
            //        basePoint.Transform(xform);
            //        hatchGeometry.BasePoint = basePoint;
            //        double patternRotation = hatchGeometry.PatternRotation;
            //        double u = Math.Cos(patternRotation);
            //        double v = Math.Sin(patternRotation);
            //        Plane plane = hatchGeometry.Plane;
            //        Vector3d vector3d = plane.PointAt(u, v) - plane.Origin;
            //        vector3d.Unitize();
            //        vector3d.Transform(xform);
            //        u = plane.XAxis * vector3d;
            //        v = plane.YAxis * vector3d;
            //        patternRotation = Math.Atan2(v, u);
            //        hatchGeometry.PatternRotation = patternRotation;
            //        hatchObject.CommitChanges();
            //    }
            //}
            return explodedObject;
        }
    }
}
