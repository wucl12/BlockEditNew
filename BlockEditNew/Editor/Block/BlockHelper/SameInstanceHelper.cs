/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/SameInstanceHelper.cs
 * 职责：找出文档中与被编辑实例“同定义”的其它实例，记录它们（放大 5% 后）的包围盒，供预览绘制时高亮同名块。
 * 全局位置：BlockProcess 构造时创建，PerformInit 与 PerformInitFromCrash 都会调用 FindSameDefinitionInstances；结果由 Preview_Block 读取来画其它同名实例的范围框。
 * 关键概念：数据来源是 ProcessObjects.OutsideObjects（只统计当前层之外的外部物体），所以当前实例本身不会入选；SameDefinitionBoundingBoxes 是只增不减的快照。
 * 注意事项：嵌套编辑时父层物体的显示状态由 ShowHideMode 决定，OutsideObjects 中是否含隐藏项会影响实际高亮范围；AllDefinitionCount 采用 Length 加一，隐含假设当前实例一定存在。
 */
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 同定义实例的收集器：把文档中与被编辑实例引用同一 InstanceDefinition 的外部实例包围盒收集起来，
    /// 供预览框提示“还有哪些实例会随这次编辑一起变化”。
    /// </summary>
    /// <remarks>
    /// 只在 Init 与 InitFromCrash 时刷新一次；编辑过程中新增或删除的实例不会被感知。
    /// </remarks>
    class SameInstanceHelper
    {
        readonly BlockProcess m_Owner;
        /// <summary>
        /// 绑定拥有者 BlockProcess，后续通过它访问 ProcessObjects 与 InstanceInfo。
        /// </summary>
        public SameInstanceHelper(BlockProcess owner)
        {
            m_Owner = owner;
        }
        /// <summary>同定义外部实例的包围盒集合（已按中心放大 1.05 倍，绘制时留边）；没有找到时为空数组。</summary>
        public BoundingBox[] SameDefinitionBoundingBoxes { get; private set; } = Array.Empty<BoundingBox>();

        /// <summary>同定义实例总数，含当前正在编辑的实例（因此是收集数量加一）。</summary>
        public int AllDefinitionCount => SameDefinitionBoundingBoxes.Length + 1;

        /// <summary>
        /// 扫描所有外部物体，收集引用同一 InstanceDefinition 的实例包围盒（按中心放大 1.05 倍后保存）。
        /// </summary>
        /// <remarks>
        /// 记录和这个实例相同的其他实例：当不是 NestedEdit 时，查看所有实例；当是 NestedEdit 时，只查看可见实例。
        /// 只读取文档，不修改任何物体；结果写入 SameDefinitionBoundingBoxes。
        /// </remarks>
        public void FindSameDefinitionInstances()
        {
            List<BoundingBox> sameDefinitionBoxes = new List<BoundingBox>();

            if(m_Owner.Utils.FindId(m_Owner.ProcessObjects.OutsideObjects.Keys, out RhinoObject[] objs))
            {
                foreach (InstanceObject ins in objs.Where(x => x is InstanceObject instance && instance.InstanceDefinition.Index == m_Owner.InstanceInfo.DefinitionIndex)
                    .Cast<InstanceObject>())
                {
                    BoundingBox sameDefinitionBox = ins.Geometry.GetBoundingBox(true);
                    sameDefinitionBox.Transform(Transform.Scale(sameDefinitionBox.Center, 1.05));
                    sameDefinitionBoxes.Add(sameDefinitionBox);
                }
                if (sameDefinitionBoxes.Count > 0) SameDefinitionBoundingBoxes = sameDefinitionBoxes.ToArray();
            }
        }
    }
}
