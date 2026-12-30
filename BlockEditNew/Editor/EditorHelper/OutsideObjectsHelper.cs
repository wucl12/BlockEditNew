/*
 * 文件：BlockEditNew/Editor/EditorHelper/OutsideObjectsHelper.cs
 * 职责：按当前 ShowHideMode 统一设置编辑层之外物体（OutsideObjects）的隐藏/锁定状态，并在退出编辑时把它们恢复原状。
 * 全局位置：Process_Base.OutsideControl 持有；被 ShowHideModeControl（切模式）、FocusHelper（取消 Focus）、RemoveHelper_Group 以及 BlockProcess/GroupProcess 的 Init/Save 调用。属于「进入编辑」初始化与「编辑中操作」两环。
 * 关键概念：OutsideObjects 是 Guid 到 ObjectState（进入编辑前的原始状态）的字典；DetailViewObject（PageView 视图物体）一律锁定以免被隐藏；ShowHideMode 决定具体策略，图块层还支持只隐藏/显示同名块实例。
 * 注意事项：所有方法都直接改文档物体显示状态，其正确性依赖 ScanObjects/RecObject 事先建立的 OutsideObjects 原始状态；本类不写 Undo、不主动清除记录。
 */
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 外部物体显示状态的执行器：把 ShowHideMode 的策略翻译成对每个外部物体的 Hide/Lock 调用，或恢复其进入编辑前的状态。
    /// </summary>
    /// <remarks>无自身状态，全部依据 ProcessObjects.OutsideObjects 与 ShowHideModeControl.CurrentMode。</remarks>
    class OutsideObjectsHelper
    {
        /// <summary>所属编辑事务，读取其外部物体字典与显示模式。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public OutsideObjectsHelper(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 把每个仍存在的外部物体恢复到进入编辑前记录的状态（OutsideObjects 中的 ObjectState）；物体已删除时跳过。
        /// </summary>
        /// <remarks>由 BlockProcess/GroupProcess 的保存或取消路径调用，是退出编辑时恢复现场的关键一步。</remarks>
        public void RecoverOutsideObjectsState()
        {
            foreach (var kvp in m_Owner.ProcessObjects.OutsideObjects)
            {
                if (m_Owner.Utils.FindId(kvp.Key, out RhinoObject obj))
                {
                    m_Owner.Utils.SetObjectState(kvp.Value, obj);
                }
            }
        }
        /// <summary>
        /// 按当前 ShowHideMode 应用外部物体状态：Hidden 类模式隐藏（同名块模式保留同类实例）、Lock 模式锁定、
        /// Swapping 模式只切换同名块实例的显示/锁定；redraw=false 用于批量中间步骤避免重复重绘。
        /// </summary>
        public void ApplyOutsideObjectState(bool redraw = true)
        {
            switch (m_Owner.ShowHideMode.CurrentMode)
            {
                case ShowHideMode.Hidden_ExceptSameBlocks:
                    if (m_Owner is BlockProcess blockProces)
                        Hide_ExceptSameBlock(blockProces);
                    else
                        HiddenOutSide();
                    break;
                case ShowHideMode.LockOutSide:
                    LockOutside();
                    break;
                case ShowHideMode.HiddenOutSide:
                    HiddenOutSide();
                    break;
                case ShowHideMode.Swapping_ShowSameBlock:
                    ShowHideSameBlockOnly(true);
                    break;
                case ShowHideMode.Swapping_HideSameBlock:
                    ShowHideSameBlockOnly(false);
                    break;
            }
            if(redraw) m_Owner.Doc.Views.Redraw();
        }

        /// <summary>
        /// Swapping 模式：只处理与当前编辑图块定义相同的实例——isShow 时锁定以保持可见，否则隐藏；PageView 视图物体始终锁定。
        /// </summary>
        /// <remarks>非 BlockProcess（组编辑）时什么都不做。</remarks>
        void ShowHideSameBlockOnly(bool isShow)
        {
            if(m_Owner is BlockProcess owner)
            {
                int definitionIndex = owner.InstanceInfo.DefinitionIndex;
                foreach (var kvp in m_Owner.ProcessObjects.OutsideObjects)
                {
                    if (m_Owner.Utils.FindId(kvp.Key, out RhinoObject obj))
                    {
                        if (obj is DetailViewObject)
                        {
                            // 跳过PageView里面的视图物体
                            owner.Utils.Lock(obj);
                        }
                        else if (obj is InstanceObject instanceObject
                        && instanceObject.InstanceDefinition.Index == definitionIndex)
                        {
                            if(isShow)owner.Utils.Lock(obj);
                            else owner.Utils.Hide(obj);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Hidden_ExceptSameBlocks 模式：隐藏所有外部物体，但把与当前定义相同、且原本未被隐藏的实例锁定保留可见；PageView 视图物体锁定。
        /// </summary>
        void Hide_ExceptSameBlock(BlockProcess owner)
        {
            int definitionIndex = owner.InstanceInfo.DefinitionIndex;

            foreach (var kvp in m_Owner.ProcessObjects.OutsideObjects)
            {
                if (m_Owner.Utils.FindId(kvp.Key, out RhinoObject obj))
                {
                    if (obj is DetailViewObject)
                    {
                        // 跳过PageView里面的视图物体
                        owner.Utils.Lock(obj);
                    }
                    else if (obj is InstanceObject instanceObject
                        && instanceObject.InstanceDefinition.Index == definitionIndex
                        && kvp.Value != ObjectState.Hidden)
                    {
                        owner.Utils.Lock(obj);
                    }
                    else
                    {
                        owner.Utils.Hide(obj);
                    }
                }
            }
        }
        /// <summary>LockOutSide 模式：原本记录为 Hidden 的外部物体保持隐藏，其余全部锁定。</summary>
        void LockOutside()
        {
            foreach (var kvp in m_Owner.ProcessObjects.OutsideObjects)
            {
                if (m_Owner.Utils.FindId(kvp.Key, out RhinoObject obj))
                {
                    if (kvp.Value == ObjectState.Hidden)
                    {
                        //物体原本模式是Hidden
                        m_Owner.Utils.Hide(obj);
                    }
                    else
                    {
                        m_Owner.Utils.Lock(obj);
                    }
                }
            }
        }
        /// <summary>HiddenOutSide 模式：隐藏所有外部物体；PageView 视图物体改为锁定，避免破坏图纸布局。</summary>
        void HiddenOutSide()
        {
            foreach (var kvp in m_Owner.ProcessObjects.OutsideObjects)
            {
                if (m_Owner.Utils.FindId(kvp.Key, out RhinoObject obj))
                {
                    if (obj is DetailViewObject)
                    {
                        // 跳过PageView里面的视图物体
                        m_Owner.Utils.Lock(obj);
                    }
                    else
                    {
                        m_Owner.Utils.Hide(obj);
                    }
                }
            }
        }
    }
}
