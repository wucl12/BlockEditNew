/*
 * 文件：BlockEditNew/Editor/Types/ShowHideMode.cs
 * 职责：定义编辑期间「外部物体如何显示」的模式：锁定、隐藏、隐藏但保留同名块、交换显示/隐藏同名块。
 * 全局位置：ShowHideModeControl 持有当前模式；OutsideObjectsHelper.ApplyOutsideObjectState 按它对外部物体施加 Lock/Hide；按钮与设置项通过 ShowHideModeControl.NextState / SwapSameBlockShowHide 切换。
 * 关键概念：Swapping_ShowSameBlock / Swapping_HideSameBlock 是临时交换态，退出时回到 previousModeWhenEnterSwapping；模式选择经 SettingsManager（EditState_HiddenOrLock、EditState_ShowSameBlockWhenHidden）记忆。
 * 注意事项：只有 BlockProcess 支持 Hide_ExceptSameBlocks 与 Swapping_*，GroupProcess 会退化为普通 HiddenOutSide。
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Editor.Types
{
    /// <summary>
    /// 编辑期间外部物体的显示模式；ShowHideModeControl.NextState 按固定环形顺序在其中切换。
    /// </summary>
    /// <remarks>
    /// Hidden_ExceptSameBlocks 与 Swapping_* 仅对图块编辑有效；Swapping_* 是临时态，
    /// ShowHideModeControl 用 previousModeWhenEnterSwapping 记录进入前的模式以便退出时还原。
    /// </remarks>
    enum ShowHideMode
    {
        // ---- 锁定所有外部物体（默认的 Lock 模式）----
        LockOutSide,
        // ---- 隐藏所有外部物体 ----
        HiddenOutSide,
        // ---- 隐藏外部，但保留与当前编辑实例同定义的其他实例可见（仅图块）----
        Hidden_ExceptSameBlocks,
        // ---- 临时把同名块显示出来（交换态）----
        Swapping_ShowSameBlock,
        // ---- 临时把同名块隐藏起来（交换态）----
        Swapping_HideSameBlock,
    }
}
