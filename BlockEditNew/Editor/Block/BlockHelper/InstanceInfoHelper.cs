/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/InstanceInfoHelper.cs
 * 职责：在进入编辑的瞬间把被编辑图块实例的不可变信息（变换、定义索引与名称、包围盒、父子定义索引）一次性快照下来，供整个编辑事务查询。
 * 全局位置：BlockProcess 构造时创建，是 ExplodeHelper_Block、SaveBlockHelper、OriginHelper_Block、SameInstanceHelper 等 BlockHelper 的公共数据源；MakeUnique 保存后 DefinitionIndex 由 SaveBlockHelper 更新。
 * 关键概念：InstanceXform 与 InverseTransform 互为逆变换；DefinitionIndicesWithParent 是当前编辑栈内各图块定义索引加本实例定义索引，用于识别“父级块”；TransformFlip 表示实例含镜像。
 * 注意事项：构造发生在 ProcessStack.Push 之前，所以 DefinitionIndicesWithParent 必须手动补上自身定义索引；InverseTransform 取不到逆时退化为 Transform.Unset，下游若直接用它逆变换几何会毁坏几何；包围盒是构造时刻快照，编辑期间不会随定义变化更新（DefinitionIndex 是唯一可变项）。
 */
using System;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 被编辑图块实例的只读快照，外加一项可变状态（DefinitionIndex）。它把 Rhino 的 InstanceObject 与 InstanceDefinition API
    /// 收敛成下游 Helper 需要的最小信息集合，避免各处重复查询文档。
    /// </summary>
    /// <remarks>
    /// 生命周期与一次 BlockProcess 相同；除 DefinitionIndex 外所有成员都只在构造函数里赋值。
    /// </remarks>
    class InstanceInfoHelper
    {
        /// <summary>实例自身变换（定义空间到世界空间），直接取自 InstanceObject.InstanceXform。</summary>
        public Transform InstanceXform { get; }
        /// <summary>InstanceXform 的逆，把世界空间映回定义空间；取逆失败时为 Transform.Unset。</summary>
        public Transform InverseTransform { get; }
        /// <summary>被编辑实例的物体 Id，保存与撤销时用来定位实例。</summary>
        public Guid InstanceId { get; }
        /// <summary>实例定义在 InstanceDefinitionTable 中的索引；MakeUnique 保存后会变化，因此是唯一可写状态。</summary>
        public int DefinitionIndex { get; private set; }
        /// <summary>原始 InstanceObject 引用，用于访问定义与子物体。</summary>
        public InstanceObject Instance { get; }
        /// <summary>实例变换是否含镜像（按 InverseTransform.Determinant 判定）；保存写回几何时据此补翻转。</summary>
        public bool TransformFlip { get; }
        /// <summary>定义内所有几何在定义空间的并包围盒。</summary>
        public BoundingBox DefinitionBoundingBox { get; }
        /// <summary>定义名快照，用于显示与改名比对。</summary>
        public string DefinitionName { get; }
        /// <summary>实例各子物体在世界空间的并包围盒。</summary>
        public BoundingBox InstanceBoundingBox { get; }
        /// <summary>当前编辑栈内各图块定义索引加上本实例定义索引，是 IsParentBlock 的判定依据。</summary>
        public int[] DefinitionIndicesWithParent { get; }
        /// <summary>
        /// 对实例做一次性快照：求逆变换、记录定义索引与名称、计算定义与实例包围盒，并把当前编辑栈的定义索引与本实例定义索引合成 DefinitionIndicesWithParent。
        /// </summary>
        /// <param name="instanceObject">即将进入编辑的图块实例。</param>
        /// <remarks>
        /// 无几何副作用。若 InstanceXform 不可逆，InverseTransform 退化为 Transform.Unset 且 TransformFlip 为 false。此时本进程尚未入栈，故需要手动补加自身定义索引。
        /// </remarks>
        public InstanceInfoHelper(InstanceObject instanceObject)
        {
            Instance = instanceObject;
            if (instanceObject.InstanceXform.TryGetInverse(out Transform inverseTrans))
            {
                InverseTransform = inverseTrans;
            }
            else
            {
                InverseTransform = Transform.Unset;
            }
            InstanceId = instanceObject.Id;
            InstanceXform = instanceObject.InstanceXform;
            DefinitionIndex = instanceObject.InstanceDefinition.Index;
            DefinitionName = instanceObject.InstanceDefinition.Name;

            TransformFlip = InverseTransform.Determinant < 0;

            BoundingBox definitionBoundingBox = BoundingBox.Empty;
            foreach (RhinoObject obj in instanceObject.InstanceDefinition.GetObjects())
                definitionBoundingBox.Union(obj.Geometry.GetBoundingBox(true));
            DefinitionBoundingBox = definitionBoundingBox;

            BoundingBox boundingBox = BoundingBox.Empty;
            foreach (RhinoObject subObject in instanceObject.GetSubObjects())
            {
                BoundingBox box0 = subObject.Geometry.GetBoundingBox(true);
                boundingBox.Union(box0);
            }
            InstanceBoundingBox = boundingBox;


            var definitionIndicesWithParent = ProcessStack.GetInEditingDefinitionIndexes();
            definitionIndicesWithParent.Add(DefinitionIndex);
            DefinitionIndicesWithParent = definitionIndicesWithParent.ToArray();

        }
        /// <summary>
        /// 判断物体是否是“父级块”的实例：它引用的定义位于 DefinitionIndicesWithParent 中（包含本实例定义自身）。
        /// </summary>
        /// <remarks>
        /// 保存时这类嵌套实例会被直接删除而非写回定义，以避免自引用形成递归。
        /// </remarks>
        public bool IsParentBlock(RhinoObject rObj)
        {
            return rObj is InstanceObject instance && DefinitionIndicesWithParent.Contains(instance.InstanceDefinition.Index);
        }
        /// <summary>
        /// 返回定义中的全部物体（定义空间坐标，不是文档物体），是炸开逻辑的输入。
        /// </summary>
        public RhinoObject[] GetChildObjects() => Instance.InstanceDefinition.GetObjects();
        /// <summary>
        /// MakeUnique 保存新建定义后，把 DefinitionIndex 更新为新定义的索引，使后续预览与撤销仍指向正确定义。
        /// </summary>
        /// <param name="newIndex">新定义在 InstanceDefinitionTable 中的索引。</param>
        public void UpdateDefinitionIndex(int newIndex)
        {
            DefinitionIndex = newIndex;
        }
    }
}
