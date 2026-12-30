/*
 * 文件：BlockEditNew/Editor/Block/BlockProcess.cs
 * 职责：图块（InstanceObject）编辑事务的具体实现：炸开实例、登记物体、隐藏实例引用、插入块原点，并在保存时把结果写回 InstanceDefinition。
 * 全局位置：由 Starter_Block 在双击图块时构造，或由 RecoverHelper 在崩溃恢复时构造；继承 Process_Base 的生命周期模板，实现 PerformInit / PerformSave / PerformCancel / CleanAtLastOrFail。
 * 关键概念：InstanceInfoHelper（被编辑实例的定义与变换）、ExplodeHelper_Block（炸开并记账）、SaveBlockHelper（写回定义）、OriginHelper_Block（块原点物体）、CPlaneAlignHelper（CPlane 对齐）、SameInstanceHelper（同名实例显示）。
 * 注意事项：PerformSave 中若原点被修改，必须在写回前先恢复外部物体状态，否则写回会连带改动所有同名实例引用，使 Undo 记录到错误的锁定/隐藏状态；CleanAtLastOrFail 负责删除所有临时炸开物体。
 */

using System;
using System.Collections.Generic;
using BlockEditNew.Editor.Block.BlockHelper;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.UI.Menu;
using BlockEditNew.UI.Elemets;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Block
{
    /// <summary>
    /// 图块编辑事务。它把一次 InstanceObject 编辑展开成「炸开实例 + 隐藏引用 + 插入原点」的可编辑场景，
    /// 结束时把用户改动合并回 InstanceDefinition，并无条件还原文档（删除临时物体、恢复外部状态）。
    /// </summary>
    class BlockProcess : Process_Base
    {
        /// <summary>被编辑实例的定义索引、变换与 id 等元信息，是本层多数 Helper 的输入。</summary>
        public InstanceInfoHelper InstanceInfo { get; }
        /// <summary>把实例炸开成真实物体并登记为本层 InEditObjects。</summary>
        public ExplodeHelper_Block ExplodeHelper { get; }
        /// <summary>管理承载「块原点」的临时物体，保存时决定是否改写定义原点。</summary>
        public OriginHelper_Block BlockOrigin { get; }
        /// <summary>用户是否请求把本次编辑变成「创建唯一副本」；置位后保存不回写原定义。</summary>
        public bool MakeUnique { get; set; } = false;
        /// <summary>图块定义改名逻辑。</summary>
        public override NameChanger_Base NameHelper { get; }
        /// <summary>本层扫描/登记的物体集合。</summary>
        public override ProcessObjectsControl ProcessObjects { get; }
        /// <summary>进入时按块定义 CPlane 对齐文档，退出时恢复原 CPlane。</summary>
        public CPlaneAlignHelper CPlaneHelper { get; } 
        /// <summary>查找并管理文档中同一定义的其他实例，供「同名块显示」模式使用。</summary>
        public SameInstanceHelper SameBlockHelper { get; }
        /// <summary>
        /// 触发本层编辑的源物体：这里只有一个被编辑的图块实例 id；扫描时归类为 IsBlockInstanceReference，不算外部物体。
        /// </summary>
        protected override IEnumerable<Guid> ObjsToBeEdit { get; }
        /// <summary>新增物体处理（含把外部物体「剪切进来」）的图块实现。</summary>
        public override AddHelper_Base AddHelper => m_AddHelper_Block;

        /// <summary>AddHelper 的实际对象。</summary>
        readonly AddHelper_Block m_AddHelper_Block;
        /// <summary>被删除物体处理的图块实现。</summary>
        public override RemoveHelper_Base RemoveHelper => m_RemoveHelper_Block;
        /// <summary>RemoveHelper 的实际对象。</summary>
        readonly RemoveHelper_Block m_RemoveHelper_Block;
        /// <summary>图块预览框与按钮布局的绘制。</summary>
        public override ProcessPreview_Base ProcessPreview { get; }
        /// <summary>图块编辑的记账控制（基类 EditInfoControl）。</summary>
        public override EditInfoControl EditInfo { get; }
        /// <summary>
        /// 绑定被编辑实例并创建全部图块专用 Helper；同时把当前文档的 Undo 序号记为「打开时的序号」，
        /// 供 UndoHelper 在退出时清理编辑期间产生的 Undo。
        /// </summary>
        /// <param name="doc">实例所在文档。</param>
        /// <param name="instanceObject">要编辑的图块实例，其 Attributes.Space 决定 CurrentEditSpace。</param>
        public BlockProcess(RhinoDoc doc, InstanceObject instanceObject)
            : base(EditType.BlockEdit, doc, instanceObject.Attributes.Space)
        {
            InstanceInfo = new InstanceInfoHelper(instanceObject);
            EditInfo = new EditInfoControl(this);
            SameBlockHelper = new SameInstanceHelper(this);
            ExplodeHelper = new ExplodeHelper_Block(this);
            BlockOrigin = new OriginHelper_Block(this);
            m_AddHelper_Block = new AddHelper_Block(this);
            m_RemoveHelper_Block = new RemoveHelper_Block(this);
            NameHelper = new NameChanger_Block(this);
            ObjsToBeEdit = new Guid[] { instanceObject.Id };
            ProcessPreview = new Preview_Block(this);
            ProcessObjects = new ProcessObjectsControl(this);
            CPlaneHelper = new CPlaneAlignHelper(this);
            UndoHelper.RecordOpenUndoSerialNumber(doc.NextUndoRecordSerialNumber);
        }
        /// <summary>
        /// 恢复路径：不炸开也不加原点，只重新查找同名实例，并把本层需要保持锁定/隐藏的物体状态重新施加到文档。
        /// </summary>
        protected override void PerformInitFromCrash()
        {
            // Get External Same Definitions
            SameBlockHelper.FindSameDefinitionInstances();
            Utils.LockExceptHidden(ProcessObjects.KeepLockedObjects);
            Utils.Hide(ProcessObjects.KeepHiddenObjects);
        }
        /// <summary>
        /// 正常进入图块编辑：清掉残留的块原点、应用外部物体状态、炸开实例并登记、隐藏实例引用、插入新原点、
        /// 查找同名实例、按 CPlane 对齐，最后上报打开统计。
        /// </summary>
        /// <remarks>顺序不可随意调整：原点须在炸开之后插入，并先隐藏实例引用以免用户误选。</remarks>
        protected override void PerformInit()
        {
            // 如果是从Recover中恢复，未保存的Rename/Unique/ChangeOrigin等都不会留下
            ProcessObjects.DeleteOriginPoints();

            // 应用外部物体的状态
            OutsideControl.ApplyOutsideObjectState(false);

            // Record exploded objects
            ExplodeHelper.ExplodeObjectsAndRecord(InstanceInfo);

            // Hide Block Instance References
            Utils.Hide(ProcessObjects.BlockInstanceReferences);

            // Lock Origin Point
            BlockOrigin.AddOriginPoint(InstanceInfo.InstanceXform);

            // Get External Same Definitions
            SameBlockHelper.FindSameDefinitionInstances();

            CPlaneHelper.ApplyToCurrent(Doc);

            Usage.Mark(ButtonType.OpenBlock);
            if (IsSameNestedEdit) Usage.Mark(ButtonType.OpenSubBlock);
        }
        /// <summary>
        /// 把编辑结果写回图块定义：挑选可保存物体、清理编辑期 Undo、恢复「外部剪切」物体状态、处理被删除物体，
        /// 然后带 Undo 地写回定义并提交原点/改名，最后删除临时物体。
        /// </summary>
        /// <remarks>
        /// 关键顺序：若原点发生变化，必须先 CleanEditInfo + 恢复外部物体状态 + 把实例恢复正常，
        /// 否则写回会连带改动所有同名实例引用，使 Undo 记录到错误的锁定/隐藏状态。
        /// </remarks>
        protected override void PerformSave()
        {
            // outside objects contains outside in current process and add as cut.
            // add as cut are removed in SaveBlockHelper.SaveBlockWithUndo(this, toSaveObjects);
            // and recover outside state is 
            // so outsideObjects are not used
            RhinoObject[] toSaveObjects = SaveBlockHelper.ScanSavedObjects(this);
            UndoHelper.DeleteInEditUndos(Doc);
            m_AddHelper_Block.RecoverAddAsCutObjectsState();
            m_RemoveHelper_Block.SaveBeforeUndo_DeleteRemoved();

            if(BlockOrigin.IsOriginChanged)
            {
                // 需要在Save前恢复外部物体的状态
                // 因为 如果 IsOriginChanged 
                // 会在 Save 时修改 Outside 的物体（所有相同的InstanceReference）状态
                // 这样会导致 Undo 记录错误的Lock/Hide物体
                ProcessObjects.CleanEditInfo();
                OutsideControl.RecoverOutsideObjectsState();
                Utils.Normal(InstanceInfo.InstanceId);
            }

            SaveBlockHelper.SaveBlockPreUndo(this, toSaveObjects);

            // with undo
            using (new UndoHelper.RecordUndoAtSaving($"Save {DebugName}", Doc))
            {
                m_AddHelper_Block.RecUndoEvent_AddAsCutOutside();
                m_RemoveHelper_Block.SaveInUndo_UndeleteRemoved();

                SaveBlockHelper.SaveBlockWithUndo(this, toSaveObjects);
                if(toSaveObjects.Length>0)
                {
                    // 如果是空块，则直接删除了已经，不进行操作
                    BlockOrigin.CommitChangeOriginPoint();
                    NameHelper.SaveName();
                }
            }
            UndoHelper.IncreaseUndoNumber();
            Utils.DeleteRhinoObjects(toSaveObjects);
            RhinoApp.WriteLine(Localize.BlockEditSaved); 
        }
        /// <summary>
        /// 取消图块编辑：删除编辑期 Undo、恢复外部剪切物体状态、删除编辑中的临时物体，使文档回到进入前的状态。
        /// </summary>
        protected override void PerformCancel()
        {
            UndoHelper.DeleteInEditUndos(Doc);
            m_AddHelper_Block.RecoverAddAsCutObjectsState();
            Utils.DeleteRhinoObjects(ProcessObjects.RemovedObjects);
            RhinoApp.WriteLine(Localize.BlockEditCanceled);
        }
        /// <summary>
        /// Save / Cancel 都要执行的最终清理：恢复 CPlane、删除块原点与编辑中物体、清除本层记账、还原外部物体状态。
        /// </summary>
        /// <remarks>Save 时被移除物体已写回，Cancel 时所有 InEditObjects 都在此删除。</remarks>
        protected override void CleanAtLastOrFail()
        {
            CPlaneHelper.Recover(Doc);
            ProcessObjects.DeleteOriginPoints();
            ProcessObjects.CleanEditInfo();
            OutsideControl.RecoverOutsideObjectsState();
            Utils.Normal(InstanceInfo.InstanceId);
            // Save 则删除了 Remove 的所有。Cancel则删除所有。
            Utils.DeleteRhinoObjects(ProcessObjects.InEditObjects);
        }
    }
}
