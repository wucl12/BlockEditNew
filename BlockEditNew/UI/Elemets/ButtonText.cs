/*
 * 文件：BlockEditNew/UI/Elemets/ButtonText.cs
 * 职责：承载菜单文案的文字按钮：按文字尺寸与档位最小宽度自适应大小、绘制文字，并为 TagButton 额外绘制版本号副标签。
 * 全局位置：ButtonControl 为每个菜单项创建一个 ButtonText（名称/保存/取消/设置……），ButtonPainter.Layout 每轮 UpdateContent 刷新文案与颜色，DrawPainter 每帧绘制；ButtonText.Empty 是布局占位对象。
 * 关键概念：最小宽度按 ButtonPosition 分三档（整行 106 / 半宽 halfMinimalWidth / 展开层 52），实际宽度取“最小宽度”与“文字宽度 + 2*pad”的较大者；尺寸变化后必须让 ButtonPainter 重新布局。
 * 注意事项：测量用 _fontName（可粗可细），但 Draw 画正文时硬编码 FontNameBold，非粗体按钮的实测宽度会略小于绘制字宽；showVersion 的按钮靠 Button.Draw 的无描边分支把背景向下拉长来衬托版本号，两者必须配合。
 */
using System;
using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 文字按钮：在菜单里显示 Localize 文案（保存/取消/名称/设置……），并在必要时把按钮拉平到同层最大宽度。
    /// 继承 <see cref="Button"/>，所有几何与命中测试复用基类。
    /// </summary>
    /// <remarks>文案与颜色不是构造参数，而是每轮布局由 ButtonPainter 通过 <see cref="UpdateContent"/> 重新写入，因此同一实例会反复复用。</remarks>
    class ButtonText : Button
    {
        /// <summary>独占一行的第一层按钮最小宽度（逻辑像素）。</summary>
        static readonly float minimalWidth = 106;
        /// <summary>第一层并排（HalfLeft/HalfRight）时单个按钮的最小宽度：由 minimalWidth 对半再扣掉半个间隙，使两块并排后仍等于 106。</summary>
        static readonly float halfMinimalWidth = minimalWidth / 2 - pad / 2;
        /// <summary>展开层（SecondLevel）按钮的最小宽度，比第一层窄，以便多行纵向排布。</summary>
        static readonly float extendMinimalWidth = 52;
        /// <summary>正文与测量默认使用的字体；Bold 变体用于真正绘制。</summary>
        public static string FontName { get; } = "Microsoft YaHei";
        public static string FontNameBold { get; } = "Microsoft YaHei Bold";
        /// <summary>是否在按钮下方再画一行版本号（只有 TagButton 打开），背景由基类的无描边分支向下延伸来承载。</summary>
        readonly bool _showVersion;
        /// <summary>版本号文字颜色，压暗处理以免抢正文的视觉焦点。</summary>
        readonly static Color versionTextColor = Color.FromArgb(100, 100, 100);
        /// <summary>
        /// 按布局档位返回最小宽度：整行用 minimalWidth、半宽用 halfMinimalWidth、展开层用 extendMinimalWidth。
        /// UpdateContent 用它和实测文字宽度取较大者。
        /// </summary>
        /// <remarks>未列出的档位（含 Extend/Disable）会落到 default，与 FirstLevel 同宽。</remarks>
        static float GetMinimalWidth(ButtonPositionType buttonPosition)
        {
            switch (buttonPosition)
            {
                default:
                case ButtonPositionType.FirstLevel:
                    return minimalWidth;
                case ButtonPositionType.FirstLevelHalfLeft:
                case ButtonPositionType.FirstLevelHalfRight:
                    return halfMinimalWidth;
                case ButtonPositionType.SecondLevel:
                    return extendMinimalWidth;
            }
        }
        // ---- 文案与度量：由构造函数定高/字体，UpdateContent 每次布局写入内容与颜色 ----
        /// <summary>正文行高（逻辑像素），同时决定按钮最小高度。</summary>
        readonly float _textHeight;
        string _text;
        Color _textColor;
        /// <summary>
        /// 空文字按钮（ButtonType.None、LayoutIndex = -1），用于占位；它没有文案也没有调用过 SetWidthHeight，尺寸为 0。
        /// </summary>
        /// <remarks>每次访问都会新建实例；当前仓库内没有调用点。</remarks>
        public static ButtonText Empty => new ButtonText(ButtonType.None, -1);
        /// <summary>正文相对按钮中心的垂直微调（TagButton 用 -2 把文字上提）；_fontName 是测量用字体，由 bold 参数选择。</summary>
        readonly float _textYOffset;
        readonly string _fontName;
        /// <summary>仅供 Empty 使用的私有构造：不设文案、字体与尺寸。</summary>
        ButtonText(ButtonType type, int layoutIndex) : base(type, layoutIndex)
        {
        }
        /// <summary>创建文字按钮：固定行高（决定高度基准）与层级排序键，可选粗体测量、文字纵向微调、以及是否附带版本号副标签。</summary>
        public ButtonText(ButtonType type, float textHeight, int layoutIndex, bool bold = false, float textYOffset = 0, bool showVersion = false) : base(type, layoutIndex)
        {
            _textHeight = textHeight;
            _fontName = bold ? FontNameBold : FontName;
            _textYOffset = textYOffset;
            _showVersion = showVersion;
        }
        /// <summary>
        /// 每轮布局刷新按钮内容：写入文案/文字色/底色，重新测量文字，并把宽高设为
        /// “档位最小宽度与文字宽度 + 2*pad 的较大者”和“行高 * 1.3 与文字高度较大者 + 2*pad”。
        /// </summary>
        /// <remarks>会改变按钮尺寸，因此调用后需要重新布局（ButtonPainter 正是在 Layout 里调用它）。
        /// 注意 ButtonPosition 必须已在调用前确定，否则最小宽度会按错误的档位计算。</remarks>
        public void UpdateContent(string text, Color textColor, Color backgrounColor)
        {
            _text = text;
            _textColor = textColor;
            m_BackColor = backgrounColor;
            SizeF size = GetStringSize(text, _textHeight, _fontName);
            float minimalWidthFixed = GetMinimalWidth(ButtonPosition);
            SetWidthHeight(Math.Max(minimalWidthFixed, size.Width + pad * 2), Math.Max(_textHeight * 1.3f, size.Height) + pad * 2);
        }
        /// <summary>强制设定宽度（高度通常保持不变），并保留当前圆角与描边宽度；ButtonPainter 用它把同层按钮拉平，TagButton 也用它缩窄。</summary>
        public void UpdateWidth(float width, float height)
        {
            SetWidthHeight(width, height, CornerRadius, EdgeWidth);
        }
        /// <summary>
        /// 绘制按钮与文字。showVersion 时先补一块背景（承载版本号）、再画底板、最后在按钮下方画版本号；
        /// 随后统一用粗体绘制正文，位置为按钮中心加 _textYOffset，尺寸按 dpiScale 缩放。
        /// </summary>
        /// <remarks>正文固定使用 FontNameBold，而测量时用的是 _fontName；非粗体按钮可能比实测宽度略窄。</remarks>
        public override void Draw(DisplayPipeline display, float dpiScale)
        {
            float textHeightScaled = _textHeight * dpiScale;
            if (_showVersion)
            {
                float heightScaled = Height * dpiScale;
                float widthScaled = Width * dpiScale;

                Point2d center = new Point2d(CenterScaled.X, CenterScaled.Y + heightScaled * 1.38);
                PointF conterF = new PointF((float)center.X, (float)(CenterScaled.Y + heightScaled * 1.1));

                display.DrawRoundedRectangle(conterF, widthScaled, heightScaled, CornerRadius * dpiScale, m_BackColor, 0, m_BackColor);

                base.Draw(display, dpiScale);

                display.Draw2dText(Version.version, versionTextColor, center, true, (int)(textHeightScaled * 0.6), FontName);
            }
            else
            {
                base.Draw(display, dpiScale);
            }
            display.Draw2dText(_text, _textColor, new Point2d(CenterScaled.X, CenterScaled.Y + _textYOffset), true, (int)textHeightScaled, FontNameBold);

        }
        /// <summary>调试/日志用的名称，包含当前文案（未布局时可能为空串）。</summary>
        public override string ToString()
        {
            return "Button " + _text;
        }
    }
}
