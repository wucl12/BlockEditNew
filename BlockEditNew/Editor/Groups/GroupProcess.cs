/*
 * 文件：BlockEditNew/Editor/Groups/GroupProcess.cs
 * 职责：Rhino 组编辑事务的具体实现：暂时解组、在 Undo 中保住组关系，保存时重新成组并可选改名。
 * 全局位置：由 Starter_Group 在双击组时构造，或由 RecoverHelper 恢复时构造；继承 Process_Base 的生命周期，实现 PerformInit / PerformSave / PerformCancel / CleanAtLastOrFail。
 * 关键概念：GroupInfoHelper（组名、成员与初始 id）、UngroupHelper_Group（解组/成组）、KeepGroupInUndoHelper（保证撤销过程中组关系不丢）、ProcessObjectsControl_Group（组专用物体分类）、EditInfoControl_Group（组记账跨层穿透）。
 * 注意事项：组的「取消」被有意实现为保存（PerformCancel 直接调用 PerformSave），以保留用户对组名与组成的修改；CleanAtLastOrFail 会取消全部选择，避免退出后残留选择集。
 */

using System;
using System.Collections.Generic;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Groups.GroupHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.UI.Elemets;
using BlockEditNew.UI.Menu;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.Groups
{
    /// <summary>
    /// 组编辑事务。组在 Rhino 中只是物体属性的集合，本类用「解组 -> 编辑 -> 重新成组」来模拟编辑，
    /// 并借助 KeepGroupInUndoHelper 在 Undo/Redo 过程中维持组成员关系。
    /// </summary>
    class GroupProcess : Process_Base
    {
        /// <summary>被编辑组的索引、名称与打开时的成员 id；ObjsToBeEdit 直接取它的 InitialIds。</summary>
        public GroupInfoHelper GroupInfo { get; }
        /// <summary>组改名逻辑；NameHelper.HasNewName 决定保存时是否需要写改名 Undo。</summary>
        public override NameChanger_Base NameHelper { get; }
        /// <summary>组编辑的新增物体处理实现。</summary>
        public override AddHelper_Base AddHelper { get; }
        /// <summary>组编辑的删除物体处理实现。</summary>
        public override RemoveHelper_Base RemoveHelper { get; }
        /// <summary>组预览框与按钮布局的绘制。</summary>
        public override ProcessPreview_Base ProcessPreview { get; }
        /// <summary>打开编辑时组内的原始物体 id；扫描时归类为 IsGroupSourceObj。</summary>
        protected override IEnumerable<Guid> ObjsToBeEdit => GroupInfo.InitialIds;
        /// <summary>组编辑专用的物体分类集合。</summary>
        public override ProcessObjectsControl ProcessObjects { get; }
        /// <summary>负责临时解组与保存时重新成组。</summary>
        public UngroupHelper_Group UngroupHelper { get; }
        /// <summary>注册自定义 Undo 事件，保证编辑期间撤销不会丢失组关系。</summary>
        public KeepGroupInUndoHelper KeepGroupInUndo { get; }
        /// <summary>组编辑的记账控制（EditInfoControl_Group，组信息对各层穿透）。</summary>
        public override EditInfoControl EditInfo { get; }
        /// <summary>打开组时的 Undo 序号，用于判断编辑期间是否新增过 Undo 记录。</summary>
        readonly uint m_UndoSerialNumberWhenOpen;
        /// <summary>
        /// 绑定被编辑组并创建全部组专用 Helper；同时记录打开时的 Undo 序号并登记给 UndoHelper，
        /// 以便退出时清理编辑期间产生的 Undo。
        /// </summary>
        /// <param name="doc">组所在文档。</param>
        /// <param name="groupIndex">组索引。</param>
        /// <param name="groupObjects">组内物体，用于建立 GroupInfoHelper。</param>
        /// <param name="space">打开编辑时物体所在的空间。</param>
        public GroupProcess(RhinoDoc doc, int groupIndex, RhinoObject[] groupObjects, ActiveSpace space)
            : base(EditType.GroupEdit, doc, space)
        {
            GroupInfo = new GroupInfoHelper(doc, groupIndex, groupObjects);
            EditInfo = new EditInfoControl_Group(this);
            NameHelper = new NameChanger_Group(this);
            ProcessPreview = new Preview_Group(this);
            AddHelper = new AddHelper_Group(this);
            RemoveHelper = new RemoveHelper_Group(this);
            UngroupHelper = new UngroupHelper_Group(this);
            KeepGroupInUndo = new KeepGroupInUndoHelper(this);
            m_UndoSerialNumberWhenOpen = doc.NextUndoRecordSerialNumber;
            ProcessObjects = new ProcessObjectsControl_Group(this);
            UndoHelper.RecordOpenUndoSerialNumber(m_UndoSerialNumberWhenOpen);
        }
        /// <summary>
        /// 恢复路径：不重复解组（崩溃前文档已处于解组状态），只重新注册 Undo 事件并恢复外部物体状态。
        /// </summary>
        protected override void PerformInitFromCrash()
        {
            // 不需要 ungroup 了
            // UngroupHelper.Ungroup();
            KeepGroupInUndo.RegisterEvent();
            // 应用外部物体的状态
            OutsideControl.ApplyOutsideObjectState(false);
        }
        /// <summary>
        /// 正常进入组编辑：临时解组、注册防丢组关系的 Undo 事件、应用外部物体状态，最后上报打开统计。
        /// </summary>
        protected override void PerformInit()
        {
            UngroupHelper.Ungroup();
            KeepGroupInUndo.RegisterEvent();
            // 应用外部物体的状态
            OutsideControl.ApplyOutsideObjectState(false);

            Usage.Mark(ButtonType.OpenGroup);
            if (IsSameNestedEdit) Usage.Mark(ButtonType.OpenSubGroup);
        }
        /// <summary>
        /// 保存组编辑结果：清理编辑期 Undo（仅当期间恰好新增过一次 Undo 记录时）、在需要时带 Undo 地改名，
        /// 最后把成员重新成组。
        /// </summary>
        protected override void PerformSave()
        {
            if(Doc.NextUndoRecordSerialNumber == m_UndoSerialNumberWhenOpen + 1)
            {
                UndoHelper.DeleteInEditUndos(Doc);
            }
            if(NameHelper.HasNewName)
            {
                using (new UndoHelper.RecordUndoAtSaving($"Change Group Name {DebugName}", Doc))
                {
                    NameHelper.SaveName();
                }
            }
            UngroupHelper.RecoverGroup();
        }
        /// <summary>
        /// 组的「取消」被有意实现为保存：直接调用 PerformSave，保留用户对组名、组成与物体属性的修改。
        /// </summary>
        /// <remarks>这是产品决策而非缺陷，见仓库 AGENTS.md 的说明；不要「顺手」改成真正回滚。</remarks>
        protected override void PerformCancel()
        {
            // Disable group cancel function
            PerformSave();
        }
        /// <summary>Init 失败时先把已经摘出组的成员尽量加回原组，避免用户看到「组没了」；随后基类 EnsureQuit 会做常规清理。</summary>
        /// <remarks>PerformInit 的顺序是解组→注册事件→应用外部状态，失败多半发生在解组之后；RecoverGroup 少于 2 个可保存物体时按既有规则不重建。</remarks>
        protected override void RollbackFailedInit()
        {
            UngroupHelper.RecoverGroup();
        }
        /// <summary>
        /// 恢复失败时的附加清理：注销 KeepGroupInUndo 事件；如果恢复时新建的空组还没有成员，把它删掉，避免组表残留。
        /// </summary>
        protected override void CleanAfterRecoveryFailedCore()
        {
            KeepGroupInUndo.UnRegisterEvent();
            Group group = Doc.Groups.FindIndex(GroupInfo.GroupIndex);
            if (group != null && Doc.Groups.GroupObjectCount(GroupInfo.GroupIndex) == 0)
            {
                Doc.Groups.Delete(group);
            }
        }

        /// <summary>
        /// 最终清理：注销 KeepGroupInUndo 的 Undo 事件、清除本层记账、还原外部物体状态并取消全部选择。
        /// </summary>
        protected override void CleanAtLastOrFail()
        {
            KeepGroupInUndo.UnRegisterEvent();
            ProcessObjects.CleanEditInfo();
            OutsideControl.RecoverOutsideObjectsState();
            Doc.Objects.UnselectAll();// 结束的时候，如果点按钮，取消所有物体的选择。
        }
    }
}
