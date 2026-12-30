/*
 * 文件：BlockEditNew/Settings/CustomSettings.cs
 * 职责：定义全部用户设置项及其持久化编号。
 * 全局位置：SettingsManager 按枚举值把设置逐行写入 BlockEditNewSettings.txt；UI 与命令通过 SettingsManager.Get/Set 读写；设置对话框由 BlockEditSettingsCommand 打开。
 * 关键概念：枚举的整数值就是设置文件中的行号，属于不可逆的持久化契约。
 * 注意事项：只能追加新值，不能修改/删除/重排已有值；已废弃项必须保留占位（如 EnableGroupCancel = 17），否则老用户设置会整体错位。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Settings
{
    /// <summary>
    /// 全部用户设置项。枚举值不是普通编号，而是设置文件中的"行号"：值 N 对应 BlockEditNewSettings.txt 的第 N 行，决定老用户设置的读写位置。
    /// </summary>
    /// <remarks>
    /// 不可逆契约：只能追加新枚举值，永远不要修改、删除或重排已有值。已废弃项要保留占位与数值，
    /// 是否在设置对话框中展示由 SettingsManager.DefaultValue 的符号决定（负数表示不展示）。
    /// </remarks>
    enum CustomSettings : int
    {
        // ---- 一级菜单里显示哪些按钮 ----
        MenuLevel_ShowSaveCancel = 0,
        MenuLevel_ShowLockHide = 1,
        MenuLevel_ShowAddRemove = 2,
        MenuLevel_ChangeOriginObject = 3,
        MenuLevel_UniqueObject = 4,
        Disable_GroupEdit_with_DoubleClick = 5,
        Disable_Save_with_DoubleClick = 6,
        Disable_MenuButtons = 7,
        TrimLongName = 8,
        ShowSubBlockNames = 9,
        EscCancel = 10,
        EscSave = 11,
        /// <summary>
        /// 这个设置的值用来临时记录当前的编辑状态。而不是用户的设置
        /// </summary>
        // ---- 编辑过程的临时状态（不是用户设置，只是随设置文件一起持久化）----
        EditState_HiddenOrLock = 12,
        /// <summary>
        /// 这个设置的值用来临时记录当前的编辑状态。而不是用户的设置
        /// </summary>
        EditState_ShowSameBlockWhenHidden = 13,
        /// <summary>
        /// 这个设置的值用来临时记录当前的编辑状态。而不是用户的设置
        /// </summary>
        BlockEdit_AddIsCut = 14,
        // ---- 菜单布局 ----
        MenuFixedOnLeftCorner = 15,
        MenuFixedOnRightCorner = 16,
        EnableGroupCancel = 17,  // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
        Disable_BlockAskHiddenLockObject = 18, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
        DoubleWidthOfBoundaryCurve = 19,
        /// <summary>
        /// 这个是用户是否开启了，显示SameInstance的功能的设置
        /// </summary>
        ShowSameBlock_FeatureOn = 20,
        ShowHiddenObjectWhenAddObject = 21,
        EnableGroupSaveWithLockHiddenObject = 22, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
        EnableSaveNothingAsDelete = 23, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
        DonateButtonOnFirstLevel = 24,
        PreviewButtonLargerScale = 25,

        HackNeededNotification_NeedToShowFirstTime = 26,
        HideBoundingBoxBorderLines = 27,  

        CPlaneAlignWithBlock = 28,
        MenuLevel_CPlaneAlignButton = 29,

        EnableGroupInBlockSaveChecker = 30,
    }
}
