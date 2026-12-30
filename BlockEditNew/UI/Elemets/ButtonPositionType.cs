/*
 * 文件：BlockEditNew/UI/Elemets/ButtonPositionType.cs
 * 职责：定义菜单按钮在编辑态浮层菜单中的档位（第一层 / 第一层半宽 / 第二层 / 展开箭头 / 禁用）。
 * 全局位置：ButtonPainter.Layout 在每次重排时按 CustomSettings 把每个按钮指到某一档；Button.Visible、ButtonControl 的命中测试与 ButtonText 的宽度计算都读它；最终由 InEditUI（DisplayConduit）在视口上绘制。
 * 关键概念：数值本身没有算术含义，只是分类；Button.Visible 用 (int)ButtonPosition > 0 判断可见，所以负值即“隐藏”。
 * 注意事项：新增档位时必须同步 ButtonText.GetMinimalWidth（否则落到 default = FirstLevel 的宽度）与 ButtonPainter.Layout 的分派；HalfLeft/HalfRight 只影响绘图顺序感，真正决定并排布局的是 PaintTwin。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 菜单按钮的布局档位。ButtonPainter.Layout 每次重排时按设置把按钮指到某一档，
    /// Button.Visible、鼠标命中测试以及 ButtonText 的最小宽度都依据它。
    /// </summary>
    /// <remarks>
    /// 只有数值 &gt; 0 的档位会被绘制（见 <see cref="Button.Visible"/>）；<see cref="Disable"/> = -1 是刻意的哨兵值。
    /// </remarks>
    enum ButtonPositionType : int
    {
        // ---------------- 可见档位（> 0） ----------------
        /// <summary>独占一行的第一层按钮，宽度取 ButtonText.minimalWidth（106）。组编辑里的 Save 会落到此档。</summary>
        FirstLevel = 1,
        /// <summary>与搭档按钮并排、占第一层左半格；宽度取 halfMinimalWidth，配对后由 PaintTwin 统一拉伸到该层最大宽度。</summary>
        FirstLevelHalfLeft = 2,
        /// <summary>与搭档按钮并排、占第一层右半格；语义与 HalfLeft 相同，只有 PaintTwin 的左右槽位区分。</summary>
        FirstLevelHalfRight = 3,
        /// <summary>展开菜单（点击 Extend 箭头后）里的按钮，ShowSecondLevel 为 false 时整体隐藏。</summary>
        SecondLevel = 4,
        /// <summary>展开/收起第二层的圆形箭头按钮，仅 ButtonExtend 使用；它的宽高由半径决定，不参与 FirstLevel 的等宽拉伸。</summary>
        Extend = 5,
        // <0 means disable
        /// <summary>禁用档：负值让 Button.Visible 直接为 false。组编辑会把 Cancel / ChangeOrigin / Unique / AlignCPlane 等不适用的按钮指到这里。</summary>
        Disable = -1,
    }
}