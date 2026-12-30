/*
 * 文件：BlockEditNew/UI/Elemets/ButtonExtend.cs
 * 职责：菜单右上角那个圆形箭头按钮，点击后展开/收起第二层按钮。
 * 全局位置：由 ButtonControl 以 new ButtonExtend(20, 1.5f) 创建，ButtonPainter.Layout 每轮把 Extended 与 ShowSecondLevel 同步并给它定位，DrawPainter 每帧绘制；点击经 ButtonControl.PerformClick 的 ButtonType.Extend 分支调用 ButtonPainter.ExpandButtonClick 翻转层数。
 * 关键概念：尺寸 = 半径（宽高与圆角都等于 radius，所以画出来是正圆）；Extended 决定箭头指向与颜色；ButtonPosition 固定为 Extend，不参与第一层的等宽拉伸。
 * 注意事项：箭头用线段手工拼成、长度随 dpiScale 缩放，因此在不同 DPI 下保持视觉等大。
 */
using System.Drawing;
using Rhino.Display;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 展开/收起第二层菜单的圆形箭头按钮。继承 <see cref="Button"/>，只额外负责箭头本身的绘制与展开状态。
    /// </summary>
    /// <remarks>整个插件只由 ButtonControl 创建一个实例并长期复用；按钮的宽高一旦构造后不再变化。</remarks>
    class ButtonExtend : Button
    {
        /// <summary>箭头线宽（未缩放逻辑像素），Draw 时会乘 dpiScale。</summary>
        readonly float _arrowWidth;
        /// <summary>折叠态（白）与展开态（GreenYellow）的箭头颜色，用颜色提示当前是否已展开第二层。</summary>
        readonly Color m_ExtendColor = Color.White;
        readonly Color m_ExtendColor2 = Color.GreenYellow;
        /// <summary>第二层是否已展开。ButtonPainter 每轮布局把它同步为 ShowSecondLevel，箭头据此翻转并变色。</summary>
        public bool Extended { get; set; } = false;
        /// <summary>创建圆形展开按钮：radius 同时作为宽、高与圆角半径；ButtonPosition 固定为 Extend，因此不会被第一层的等宽逻辑拉伸。</summary>
        public ButtonExtend(float radius, float arrowWidth = 2)
            : base(ButtonType.Extend, -1)
        {
            SetWidthHeight(radius, radius, cornerRadius: radius);
            _arrowWidth = arrowWidth;
            ButtonPosition = ButtonPositionType.Extend;
        }
        /// <summary>
        /// 先调用 base.Draw 画出圆形底板，再用两条线段拼出箭头；展开时以负半径翻转方向、颜色换成 GreenYellow。
        /// 始终按 dpiScale 缩放，保持固定屏幕大小。
        /// </summary>
        public override void Draw(DisplayPipeline display, float dpiScale)
        {
            base.Draw(display, dpiScale);

            float arrowWidthScaled = _arrowWidth* dpiScale;
            float radiusScaled = Extended ? -BoundScaled.Width / 2 : BoundScaled.Width / 2;
            PointF arrowR = new PointF(CenterScaled.X + radiusScaled * 0.25f, CenterScaled.Y);
            display.Draw2dLine(arrowR, 
                new PointF(arrowR.X - radiusScaled * 0.35f, arrowR.Y + radiusScaled * 0.35f),
                Extended ? m_ExtendColor2 : m_ExtendColor, arrowWidthScaled);

            display.Draw2dLine(arrowR,
                new PointF(arrowR.X - radiusScaled * 0.35f, arrowR.Y - radiusScaled * 0.35f), 
                Extended ? m_ExtendColor2 : m_ExtendColor, arrowWidthScaled);
        }

        /// <summary>调试/日志用的可读名称，与 ButtonText.ToString 的形式对应。</summary>
        public override string ToString()
        {
            return "ExtendButton";
        }
    }
}
