/*
 * 文件：BlockEditNew/Editor/EditorHelper/ShowHideModeControl.cs
 * 职责：维护当前编辑层的「外部物体显示模式」（Lock / Hidden / 同名块保留 / Swapping），并把模式变化持久化到设置、触发外部物体状态重应用。
 * 全局位置：Process_Base.ShowHideMode 持有；构造时按设置恢复上次模式，BlockLockHideOutsideCommand 调用 NextState 循环切换，ShowSameBlockCommand 调用 SwapSameBlockShowHide，真正执行在 OutsideObjectsHelper.ApplyOutsideObjectState。
 * 关键概念：CustomSettings.EditState_HiddenOrLock 与 EditState_ShowSameBlockWhenHidden 持久化上次模式（枚举值即设置行号，不可重排）；Hidden_ExceptSameBlocks 与 Swapping_* 需要 ShowSameBlock_FeatureOn 且仅图块编辑可用；previousModeWhenEnterSwapping 记住进入 Swapping 前的模式。
 * 注意事项：NextState/SwapSameBlockShowHide 会写设置、改文档显示并注册自定义 Undo；Undo 回调会 ClearRedoRecords。
 */
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using BlockEditNew.Settings;
using BlockEditNew.UI;
using Rhino.Commands;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 编辑层显示模式的状态机：在 Lock / Hidden / Hidden_ExceptSameBlocks / Swapping_* 之间切换，并把选择同步到设置与外部物体。
    /// </summary>
    /// <remarks>模式本身不直接改物体，所有显示改动委托 Process_Base.OutsideControl；两个持久化设置的数值是外部契约，不可重排。</remarks>
    class ShowHideModeControl
    {
        /// <summary>当前显示模式，取值与持久化设置同步。</summary>
        ShowHideMode m_CurrentMode;
        public ShowHideMode CurrentMode => m_CurrentMode;

        /// <summary>所属进程的编辑类型，决定同名块相关模式是否可用。</summary>
        readonly EditType m_EditType;
        /// <summary>所属编辑事务，用于应用外部物体状态与读取 DebugName。</summary>
        readonly Process_Base m_Owner;
        /// <summary>
        /// 当初始化的时候，读取设置的值
        /// </summary>
        public ShowHideModeControl(Process_Base process)
        {
            m_Owner = process;
            m_EditType = process.ProcessType;

            // 是否是Hidden 否则是 Lock，Hidden可能包含ShowSameBlock
            if (SettingsManager.Get(CustomSettings.EditState_HiddenOrLock))
            {
                // Hidden Mode

                // 是否是ShowSameBlock
                bool previousStateIsShowSameBlockOutside =
                    ShowSameBlockFeatureIsOn // 已经开启了 Hide_ExceptSameBlock 功能
                    && SettingsManager.Get(CustomSettings.EditState_ShowSameBlockWhenHidden); // 上次模式是 Hide_ExceptSameBlock

                m_CurrentMode = previousStateIsShowSameBlockOutside ? ShowHideMode.Hidden_ExceptSameBlocks : ShowHideMode.HiddenOutSide;
            }
            else
            {
                // Lock Mode
                m_CurrentMode = ShowHideMode.LockOutSide;
            }
        }
        /// <summary>
        /// 已经开启了 Hide_ExceptSameBlock 功能
        /// </summary>
        bool ShowSameBlockFeatureIsOn => m_EditType == EditType.BlockEdit && SettingsManager.Get(CustomSettings.ShowSameBlock_FeatureOn);
        /// <summary>
        /// 在显示模式间循环（由 LockHideOutside 按钮触发）：计算下一模式、保存到设置、应用到外部物体，并登记自定义 Undo 以便撤销回上一模式。
        /// </summary>
        public void NextState()
        {
            ShowHideMode previousModeForUndo = m_CurrentMode;
            m_CurrentMode = NextMode();
            SaveCurrentState();
            m_Owner.OutsideControl.ApplyOutsideObjectState();

            using (new UndoHelper.RecordUndoGeneral($"NextState '{m_Owner.DebugName}'", m_Owner.Doc))
            {
                m_Owner.Doc.AddCustomUndoEvent($"NextState '{m_Owner.DebugName}'", UndoNextState, previousModeForUndo);
            }
        }
        /// <summary>自定义 Undo 回调：回到上一模式，重新保存设置并应用到外部物体，刷新按钮布局并清空 Redo。</summary>
        void UndoNextState(object sender, CustomUndoEventArgs args)
        {
            if(args.Tag is ShowHideMode previousMode)
            {
                m_CurrentMode = previousMode;
                SaveCurrentState();
                m_Owner.OutsideControl.ApplyOutsideObjectState();
                InEditUI.Instance.Buttons.Painter.ExpireLayout();
                m_Owner.Doc.ClearRedoRecords();
            }
        }
        /// <summary>
        /// 计算下一个模式：Hidden_ExceptSameBlocks 到 LockOutSide；HiddenOutSide 在支持同名块时到 Hidden_ExceptSameBlocks、否则到 LockOutSide；
        /// LockOutSide 到 HiddenOutSide；Swapping_* 退回到进入 Swapping 前的模式。
        /// </summary>
        public ShowHideMode NextMode()
        {
            switch (m_CurrentMode)
            {
                default:
                case ShowHideMode.Hidden_ExceptSameBlocks:
                    return ShowHideMode.LockOutSide;
                case ShowHideMode.HiddenOutSide:
                    return ShowSameBlockFeatureIsOn ? ShowHideMode.Hidden_ExceptSameBlocks : ShowHideMode.LockOutSide;
                case ShowHideMode.LockOutSide:
                    return ShowHideMode.HiddenOutSide;
                case ShowHideMode.Swapping_ShowSameBlock:
                case ShowHideMode.Swapping_HideSameBlock:
                    // 从 Swap 模式退出，回到之前的状态
                    return previousModeWhenEnterSwapping;
            }
        }
        /// <summary>把当前模式折算成两个持久化设置：是否非 Lock、是否为 Hidden_ExceptSameBlocks。</summary>
        void SaveCurrentState()
        {
            // 不是Lock时，就储存当前状态是 Hidden （Hidden except same instance）
            SettingsManager.Set(CustomSettings.EditState_HiddenOrLock, m_CurrentMode != ShowHideMode.LockOutSide);
            // 只有是 show same instance，才储存当前状态
            SettingsManager.Set(CustomSettings.EditState_ShowSameBlockWhenHidden, m_CurrentMode == ShowHideMode.Hidden_ExceptSameBlocks);
        }
        /// <summary>
        /// ShowSameBlock 命令入口：在同名块「显示/隐藏」之间切换；首次从普通模式进入时记住 previousModeWhenEnterSwapping。
        /// </summary>
        /// <returns>非图块编辑、定义引用数少于 2 或处于未知模式时返回 false，命令据此返回 Nothing。</returns>
        public bool SwapSameBlockShowHide()
        {
            if(!(m_Owner is BlockProcess blockProcess)) return false;
            int count = m_Owner.Doc.InstanceDefinitions[blockProcess.InstanceInfo.DefinitionIndex].GetReferences(0).Length;
            if (count < 2) return false;
            switch (m_CurrentMode)
            {
                case ShowHideMode.Swapping_ShowSameBlock:
                    m_CurrentMode = ShowHideMode.Swapping_HideSameBlock;
                    break;
                case ShowHideMode.Swapping_HideSameBlock:
                    m_CurrentMode = ShowHideMode.Swapping_ShowSameBlock;
                    break;

                case ShowHideMode.Hidden_ExceptSameBlocks:
                case ShowHideMode.LockOutSide:
                    previousModeWhenEnterSwapping = m_CurrentMode;
                    m_CurrentMode = ShowHideMode.Swapping_HideSameBlock;
                    break;
                case ShowHideMode.HiddenOutSide:
                    previousModeWhenEnterSwapping = m_CurrentMode;
                    m_CurrentMode = ShowHideMode.Swapping_ShowSameBlock;
                    break;
                default: 
                    return false;

            }
            InEditUI.Instance.Buttons.Painter.ExpireLayout();
            m_Owner.OutsideControl.ApplyOutsideObjectState();
            return true;
        }

        /// <summary>进入 Swapping 前的模式，NextMode 退出 Swapping 时还原；默认值与进入 Swapping_ShowSameBlock 分支一致。</summary>
        ShowHideMode previousModeWhenEnterSwapping = ShowHideMode.Swapping_ShowSameBlock;

    }
}
