/*
 * 文件：BlockEditNew/UI/Menu/ButtonPainter.cs
 * 职责：按钮菜单的排版与绘制：按设置决定每个按钮放在一级菜单还是二级菜单，计算菜单整体尺寸与各按钮偏移，并在视口角上或物体上方把菜单画出来。
 * 全局位置：由 ButtonControl 构造时创建并随之驻留；InEditUI.DrawOverlay 每帧调用 DrawPainter，任何按钮状态变化（点击、改设置、切换编辑层）通过 ButtonControl.Painter.ExpireLayout 置脏，由下一次绘制重排。
 * 关键概念：ButtonPositionType（一级 / 半宽 / 二级 / 禁用）、IPaintUnit（PaintUnit 表示单个按钮，PaintTwin 表示并排的双按钮，统一负责等宽化与偏移）、m_ExpireLayout（延迟布局脏标志）、BoundingRecSize（未乘 DpiScale 的菜单整体尺寸）、ShowSecondLevel（二级菜单是否展开）。
 * 注意事项：Layout 只在绘制帧内执行且依赖预览数据；二级菜单展开时刻意不改变菜单高度（见代码内注释）；按钮的 Visible 在 Layout 中被整体覆写，直接改 Visible 会被下一次布局覆盖；DrawPainter 里每个按钮的 UpdateDrawingLocation 会写 BoundScaled，命中测试依赖它。
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using BlockEditNew.Editor.Block;
using BlockEditNew.Editor.Types;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using Rhino.Display;

namespace BlockEditNew.UI.Menu
{
    /// <summary>
    /// 编辑态菜单的排版器与绘制器：把 ButtonControl 的按钮按用户设置分配到一级 / 二级菜单，计算每个按钮相对菜单左上角的偏移，
    /// 并在需要时把整个菜单画到视口坐标上。
    /// </summary>
    /// <remarks>
    /// 与 ButtonControl 一对一，生命周期同为进程级。布局是延迟的：ExpireLayout 只置脏，DrawPainter 时才真正 Layout，
    /// 因此设置改动、编辑层切换、按钮状态变化后无需立即重排。
    /// </remarks>
    class ButtonPainter
    {
        /// <summary>被排版与绘制的按钮集合所有者，同时提供所有按钮实例与布局失效入口。</summary>
        readonly ButtonControl m_Owner;
        /// <summary>绑定按钮集合，并把展开箭头的点击回调接成自己的 ExpandButtonClick（切换二级菜单）。</summary>
        /// <param name="owner">按钮控制器，非空。</param>
        public ButtonPainter(ButtonControl owner)
        {
            m_Owner = owner;
            owner.ExpandButtonClicked = ExpandButtonClick;
        }
        /// <summary>菜单整体的未缩放尺寸（宽 × 高），由 Layout 计算；绘制时需再乘 DpiScale * DpiScaleEnlarge 才能与按钮对齐。</summary>
        public SizeF BoundingRecSize { get; private set; }
        /// <summary>菜单与视口左右边缘之间的留白（逻辑像素，未乘 DpiScale），固定定位时使用。</summary>
        readonly static float sideGap = 5;
        /// <summary>菜单与视口上边缘之间的留白（逻辑像素），避免与视口标签重叠。</summary>
        readonly static float m_topGap = 15;
        /// <summary>菜单距视口下边缘的最小留白，用于把跟随物体的菜单夹回可视范围。</summary>
        readonly static float bottomGap = 5;

        /// <summary>同级按钮之间的固定间距（逻辑像素）；PaintTwin 计算并排双按钮总宽时也引用它，因此是公开常量。</summary>
        public readonly static float ButtonGap = 2.5f;

        /// <summary>布局脏标志：true 表示下一次 DrawPainter 需要重新 Layout；初始为 true 以保证首次绘制前必有一次排版。</summary>
        bool m_ExpireLayout = true;
        /// <summary>二级菜单是否展开；由展开箭头切换，ButtonControl.Reset 时收起。它参与按钮可见性判定。</summary>
        public bool ShowSecondLevel { get; set; } = false;

        /// <summary>按钮额外放大倍数：设置 PreviewButtonLargerScale 打开时为 1.3，否则为 1；在每次 Layout 时重新读取。</summary>
        public float DpiScaleEnlarge = 1f;

        /// <summary>
        /// 对当前编辑层做一次完整排版：按 CustomSettings 的 MenuLevel_* 系列设置决定每个按钮属于一级 / 二级菜单或禁用，
        /// 更新可见性与文案配色，然后按 LayoutIndex 排序、等宽化并算出所有按钮的偏移向量与菜单整体尺寸。
        /// </summary>
        /// <param name="preview_Base">当前层的预览对象，用于取得编辑类型（块 / 组）、标签、改名状态与显示模式。</param>
        /// <remarks>
        /// 调用时机：仅由 DrawPainter 在 m_ExpireLayout 为 true 时调用，因此必须保证此时预览数据已就绪。
        /// 副作用：直接改写每个按钮的 ButtonPosition / Visible / 文案 / 颜色 / DrawOffsetVector，并写 BoundingRecSize；不触碰文档。
        /// 不变量：每一层菜单至少要有一个可见的 ButtonText（一级由 TagButton 保证、二级由 Version/Settings 保证），否则后面的 Max / 索引会抛异常。
        /// 二级菜单展开时不改变菜单高度，是为了避免展开 / 收起时整块菜单跳动。
        /// </remarks>
        void Layout(ProcessPreview_Base preview_Base)
        {
            // 需要注意，在多个视窗中的关系
            DpiScaleEnlarge = SettingsManager.Get(CustomSettings.PreviewButtonLargerScale) ? 1.3f : 1;

            // Dispatch position
            bool isGroupEdit = preview_Base is Preview_Group group;
            bool saveCancelFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_ShowSaveCancel);
            m_Owner.SaveButton.ButtonPosition = saveCancelFirstLevel ? (isGroupEdit ? ButtonPositionType.FirstLevel : ButtonPositionType.FirstLevelHalfRight) : ButtonPositionType.SecondLevel;
            m_Owner.CancelButton.ButtonPosition = isGroupEdit ? ButtonPositionType.Disable : (saveCancelFirstLevel ? ButtonPositionType.FirstLevelHalfLeft : ButtonPositionType.SecondLevel);

            bool addRemoveButtonFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_ShowAddRemove);
            m_Owner.AddObjectButton.ButtonPosition = addRemoveButtonFirstLevel ? ButtonPositionType.FirstLevelHalfLeft : ButtonPositionType.SecondLevel;
            m_Owner.RemoveObjectButton.ButtonPosition = addRemoveButtonFirstLevel ? ButtonPositionType.FirstLevelHalfRight : ButtonPositionType.SecondLevel;

            bool changeLockHideFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_ShowLockHide);
            m_Owner.ChangeLockHideButton.ButtonPosition = changeLockHideFirstLevel ? ButtonPositionType.FirstLevel : ButtonPositionType.SecondLevel;

            bool changeOriginFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_ChangeOriginObject);
            m_Owner.ChangeOriginalButton.ButtonPosition = isGroupEdit ? ButtonPositionType.Disable : (changeOriginFirstLevel ? ButtonPositionType.FirstLevel : ButtonPositionType.SecondLevel);

            bool uniqueButtonFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_UniqueObject);
            m_Owner.UniqueButton.ButtonPosition = isGroupEdit ? ButtonPositionType.Disable : (uniqueButtonFirstLevel ? ButtonPositionType.FirstLevel : ButtonPositionType.SecondLevel);

            bool alignCPlaneButtonFirstLevel = SettingsManager.Get(CustomSettings.MenuLevel_CPlaneAlignButton);
            m_Owner.AlignCplaneButton.ButtonPosition = isGroupEdit ? ButtonPositionType.Disable : (alignCPlaneButtonFirstLevel ? ButtonPositionType.FirstLevel : ButtonPositionType.SecondLevel);

            bool donateButtonInFirstLevel = SettingsManager.Get(CustomSettings.DonateButtonOnFirstLevel);
            m_Owner.DonateButton.ButtonPosition = donateButtonInFirstLevel ? ButtonPositionType.FirstLevel : ButtonPositionType.SecondLevel;

            // Set Visible
            m_Owner.AllButtons.Apply(x => x.Visible = x.ButtonPosition != ButtonPositionType.SecondLevel || ShowSecondLevel);
            // m_Owner.AllButtons.Apply(x => x.Visible = (x.ButtonPosition == ButtonPositionType.SecondLevel) ? ShowSecondLevel : true); 原本的逻辑，判断一致

            m_Owner.AttentionButton.Visible = AttentionRaiser.HasAttention;

            // Update Color and Texts
            Color modeColor = Button.GetModeColor(preview_Base.CurrentProcess.ProcessType);
            Color white = Color.White;
            Color gray = Color.LightGray;
            m_Owner.ExtendButton.SetColor(modeColor, white, true);
            m_Owner.TagButton.UpdateContent(preview_Base.Tag, modeColor, white);
            m_Owner.TagButton.SetColor(white, modeColor, false);
            bool hasNewName = preview_Base.CurrentProcess.NameHelper.HasNewName;
            string name = preview_Base.CurrentProcess.NameHelper.CurrentPreviewName(SettingsManager.Get(CustomSettings.TrimLongName));

            m_Owner.NameButton.UpdateContent(name, hasNewName ? Color.GreenYellow : white, modeColor);
            m_Owner.SaveButton.UpdateContent(Localize.Save, white, modeColor);
            m_Owner.CancelButton.UpdateContent(Localize.Cancel, white, modeColor);
            m_Owner.AddObjectButton.UpdateContent(Localize.Add, white, modeColor);
            m_Owner.RemoveObjectButton.UpdateContent(Localize.Remove, white, modeColor);

            string lockHideSwapString;
            switch (preview_Base.CurrentProcess.ShowHideMode.CurrentMode)
            {
                default:
                case ShowHideMode.HiddenOutSide:
                    lockHideSwapString = Localize.LockHideSwap_Hide;
                    break;
                case ShowHideMode.LockOutSide:
                    lockHideSwapString = Localize.LockHideSwap_Lock;
                    break;
                case ShowHideMode.Hidden_ExceptSameBlocks:
                    lockHideSwapString = Localize.LockHideSwap_HideWithoutSameBlock;
                    break;
                case ShowHideMode.Swapping_ShowSameBlock:
                    lockHideSwapString = Localize.LockHideSwap_SwapSameBlockShow;
                    break;
                case ShowHideMode.Swapping_HideSameBlock:
                    lockHideSwapString = Localize.LockHideSwap_SwapSameBlockHide;
                    break;
            }
            m_Owner.ChangeLockHideButton.UpdateContent(lockHideSwapString, white, modeColor);
            if (preview_Base.CurrentProcess is BlockProcess blockProces)
            {
                bool originChanged = blockProces.BlockOrigin.IsOriginChanged;
                m_Owner.ChangeOriginalButton.UpdateContent(originChanged ? Localize.ChangeOriginApplyAfterSave : Localize.ChangeOrigin, originChanged ? Color.GreenYellow : white, modeColor);
                m_Owner.UniqueButton.UpdateContent(blockProces.MakeUnique ? Localize.UniqueApplyAfterSave : Localize.Unique, blockProces.MakeUnique ? Color.GreenYellow : white, modeColor);
                bool alignCPlane = SettingsManager.Get(CustomSettings.CPlaneAlignWithBlock);
                m_Owner.AlignCplaneButton.UpdateContent((alignCPlane ? Localize.AlignCplaneOn : Localize.AlignCplaneOff), alignCPlane ? white : gray, modeColor);
            }
            m_Owner.VersionButton.UpdateContent(Verify.HasNewVersion ? Localize.FindNewVersion : Localize.Version, white, modeColor);

            if (AttentionRaiser.HasAttention)
            {
                m_Owner.AttentionButton.UpdateContent(Localize.Attention, Color.Red, modeColor);
            }

            m_Owner.DonateButton.UpdateContent(Localize.Donate, white, modeColor);
            m_Owner.SettingsButton.UpdateContent(Localize.Settings, white, modeColor);

            // Add To PaintUnit

            IEnumerable<IPaintUnit> firstLevelsList = m_Owner.AllButtons
                .Where(x => x.Visible && x.ButtonPosition == ButtonPositionType.FirstLevel && x is ButtonText)
                .Cast<ButtonText>()
                .Select(x => (IPaintUnit)new PaintUnit(x));

            if (saveCancelFirstLevel && (!isGroupEdit))
                firstLevelsList = firstLevelsList.Append(new PaintTwin(m_Owner.CancelButton, m_Owner.SaveButton));
            if (addRemoveButtonFirstLevel)
                firstLevelsList = firstLevelsList.Append(new PaintTwin(m_Owner.AddObjectButton, m_Owner.RemoveObjectButton));

            IPaintUnit[] firstLevels = firstLevelsList.OrderBy(x => x.LayoutIndex).ToArray();

            IPaintUnit[] secondLevels = m_Owner.AllButtons
                .Where(x => x.Visible && x.ButtonPosition == ButtonPositionType.SecondLevel && x is ButtonText)
                .Cast<ButtonText>()
                .Select(x => (IPaintUnit)new PaintUnit(x))
                .OrderBy(x => x.LayoutIndex)
                .ToArray();

            float maxWidthFirstLevel = firstLevels.Max(x => x.Width);
            firstLevels.Apply(x => x.UpdateWidth(maxWidthFirstLevel));

            float sumHeightFirstlevel = firstLevels.Sum(x => x.Height) + ButtonGap * (firstLevels.Length - 2);

            m_Owner.ExtendButton.Extended = ShowSecondLevel;

            if (ShowSecondLevel) // && secondLevels.Length > 0
            {
                float maxWidthSecondLevel = secondLevels.Max(x => x.Width);
                float maxWidth = maxWidthFirstLevel + ButtonGap * 2 + maxWidthSecondLevel + m_Owner.ExtendButton.Width;
                float sumHeightSecondLevel = secondLevels.Sum(x => x.Height) + ButtonGap * (secondLevels.Length - 1);

                // 注释下两行，让展开的菜单不改变按钮高度变化
                // float maxHeight = Math.Max(sumHeightFirstlevel, sumHeightSecondLevel);
                // BoundingRecSize = new SizeF(maxWidth, maxHeight);
                BoundingRecSize = new SizeF(maxWidth, sumHeightFirstlevel);

                // calculate offset vector of first level
                float firstLevelY = 0;
                float lastY = 0;
                for (int i = 0; i < firstLevels.Length; i++)
                {
                    // Set button offset from left up
                    firstLevels[i].SetOffset(0, firstLevelY);
                    lastY = firstLevelY;
                    firstLevelY += firstLevels[i].Height + ButtonGap;
                }
                m_Owner.ExtendButton.DrawOffsetVector = new PointF(maxWidthFirstLevel + ButtonGap, lastY);

                // calculate offset vector of second level
                float secondLevelX = maxWidthFirstLevel + ButtonGap * 2 + m_Owner.ExtendButton.Width;
                int start = Math.Max(0, firstLevels.Length - secondLevels.Length);
                float secondLevelY = firstLevels[start].Offset.Y;
                for (int i = 0; i < secondLevels.Length; i++)
                {
                    secondLevels[i].SetOffset(secondLevelX, secondLevelY);
                    secondLevelY += secondLevels[i].Height + ButtonGap;
                }
            }
            else
            {
                // Only first level
                float maxWidth = maxWidthFirstLevel + ButtonGap + m_Owner.ExtendButton.Width;
                float maxHeight = sumHeightFirstlevel;
                BoundingRecSize = new SizeF(maxWidth, maxHeight);

                // calculate offset vector of first level
                float firstLevelY = 0;
                for (int i = 0; i < firstLevels.Length; i++)
                {
                    // Set button offset from left up
                    firstLevels[i].SetOffset(0, firstLevelY);
                    firstLevelY += firstLevels[i].Height + ButtonGap;
                }
                m_Owner.ExtendButton.DrawOffsetVector = new PointF(maxWidthFirstLevel + ButtonGap, firstLevels[firstLevels.Length - 1].Offset.Y);
            }
            // Shrink size of tag button
            PointF tagButtonOffset = m_Owner.TagButton.DrawOffsetVector;
            tagButtonOffset.X += ButtonGap * 4;
            tagButtonOffset.Y += ButtonGap * 3;
            m_Owner.TagButton.UpdateWidth(maxWidthFirstLevel - ButtonGap * 8, m_Owner.TagButton.Height);
            m_Owner.TagButton.DrawOffsetVector = tagButtonOffset;

        }
        /// <summary>展开箭头点击回调：翻转二级菜单的显示状态；不主动重绘，交给随后的鼠标处理流程。</summary>
        void ExpandButtonClick()
        {
            ShowSecondLevel = !ShowSecondLevel;
        }
        /// <summary>把布局标记为过期，下一次 DrawPainter 会重新 Layout；在按钮状态或设置变化后调用，开销极小。</summary>
        public void ExpireLayout()
        {
            m_ExpireLayout = true;
        }
        /// <summary>
        /// 每帧的菜单绘制入口：必要时先重排，按设置选定菜单锚点（固定左上 / 固定右上 / 跟随物体顶部居中），
        /// 更新每个可见按钮的缩放后位置并逐个绘制，最后给“有新版本 / 有通知”的按钮补红点。
        /// </summary>
        /// <param name="previewer">当前层预览，提供 PreviewBox.GetBoundingBoxTopCenter 作为跟随模式的锚点。</param>
        /// <param name="e">绘制参数，提供 Display 与 Viewport.Bounds。</param>
        /// <remarks>
        /// 副作用：把每个按钮的 BoundScaled / CenterScaled 写入视口坐标，ButtonControl 的命中测试依赖这一步，因此未绘制过的按钮点不到。
        /// 跟随模式下锚点会被夹在视口边界内（左、右、上、下四个方向都有留白约束）。
        /// </remarks>
        public void DrawPainter(ProcessPreview_Base previewer, DrawEventArgs e)
        {
            if (m_ExpireLayout)
            {
                //RhinoApp.WriteLine($"Layout {e.Viewport.Name}");
                Layout(previewer);
                m_ExpireLayout = false;
            }
            float dpiScale = e.Display.DpiScale * DpiScaleEnlarge;

            PointF boundingRecPivot;
            //RhinoApp.WriteLine($"Draw Button {e.Viewport.Name}");
            // Locate Pivot
            if (SettingsManager.Get(CustomSettings.MenuFixedOnLeftCorner))
            {
                boundingRecPivot = new PointF(e.Viewport.Bounds.Left + sideGap, e.Viewport.Bounds.Top + m_topGap * e.Display.DpiScale);
            }
            else if (SettingsManager.Get(CustomSettings.MenuFixedOnRightCorner))
            {
                boundingRecPivot = new PointF(e.Viewport.Bounds.Right - BoundingRecSize.Width * dpiScale - sideGap, e.Viewport.Bounds.Top + m_topGap * e.Display.DpiScale);
            }
            else
            {
                PointF objectsTopCenter = previewer.PreviewBox.GetBoundingBoxTopCenter(e.Viewport);
                SizeF sizeScaled = new SizeF(BoundingRecSize.Width * dpiScale, BoundingRecSize.Height * dpiScale);
                float x = Math.Min(Math.Max(e.Viewport.Bounds.Left + sideGap, objectsTopCenter.X - sizeScaled.Width / 2), e.Viewport.Bounds.Right - sizeScaled.Width - sideGap);
                float y = Math.Min(Math.Max(
                    e.Viewport.Bounds.Top + m_topGap * e.Display.DpiScale, objectsTopCenter.Y - ButtonGap * 10 - sizeScaled.Height),
                    e.Viewport.Bounds.Bottom - sizeScaled.Height - bottomGap);
                boundingRecPivot = new PointF(x, y);
            }
            m_Owner.AllButtons
                .Where(x => x.Visible)
                .Apply(x => { x.UpdateDrawingLocation(boundingRecPivot, dpiScale); x.Draw(e.Display, dpiScale); });

            if (Verify.HasNewVersion)
            {
                m_Owner.ExtendButton.DrawRedDot(e.Display, dpiScale);
                m_Owner.VersionButton.DrawRedDot(e.Display, dpiScale);
            }
            if (AttentionRaiser.HasAttention)
            {
                m_Owner.AttentionButton.DrawRedDot(e.Display, dpiScale);
            }
        }
    }
}
