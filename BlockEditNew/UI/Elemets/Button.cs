/*
 * 文件：BlockEditNew/UI/Elemets/Button.cs
 * 职责：定义编辑态浮层菜单里所有按钮的基类：身份、逻辑尺寸、配色，以及逻辑坐标到 DPI 缩放屏幕矩形的换算。
 * 全局位置：ButtonControl 构造时创建全部按钮实例，ButtonPainter.Layout 按 CustomSettings 给它们派档并写尺寸/文案，ButtonPainter.DrawPainter 每帧调用 UpdateDrawingLocation + Draw；命中测试由 ButtonControl.CaptureMouseDown/Up 走 OnMouse，最终绘制发生在 InEditUI（DisplayConduit）里。
 * 关键概念：BoundScaled/CenterScaled 是乘过 dpiScale 的屏幕矩形，只有 UpdateDrawingLocation 会刷新；DrawOffsetVector 是未缩放的行内偏移。
 * 注意事项：按钮是长生命周期对象、跨帧复用，颜色/文案/可见性每轮 Layout 重设；OnMouse 读的是上一次绘制留下的 BoundScaled，若布局改变（按钮位置或设置变化）必须先 ButtonPainter.ExpireLayout() 触发布局，再重绘，否则点击区域会与看到的位置错位。
 */
using System.Drawing;
using BlockEditNew.Editor.Types;
using Rhino.Display;
using Rhino.Geometry;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 浮层菜单按钮的基类：持有 ButtonType 身份，管理逻辑宽高/圆角/描边与配色，
    /// 并把布局阶段算出的偏移换算成随 DPI 缩放的屏幕矩形。ButtonText（文字按钮）与 ButtonExtend（展开箭头）都继承它。
    /// </summary>
    /// <remarks>
    /// 生命周期：ButtonControl 构造时创建 → ButtonPainter.Layout 写入尺寸、位置、ButtonPosition 与文案
    /// → 每帧 UpdateDrawingLocation 后 Draw。对象长期复用，不在绘制过程中修改身份字段。
    /// </remarks>
    class Button
    {
        /// <summary>按钮的稳定身份。ButtonControl.PerformClick 用它 switch 到具体命令，Usage.Mark 也用它累计使用统计。</summary>
        public ButtonType Type { get; private set; }
        /// <summary>文字与按钮边缘之间的统一留白（未缩放）。ButtonText 的尺寸计算与 halfMinimalWidth 都依赖它；静态可写，不要在运行期改。</summary>
        public static float pad = 2.5f;
        // ---- 尺寸与样式：都是未乘 DPI 的逻辑像素，pivot 与 dpiScale 在绘制时才叠加 ----
        float _width;
        float _height;
        float _cornerRadius = 4;
        float _edgeWidth;
        bool _drawEdge = true;
        /// <summary>右上角提醒红点的颜色（见 DrawRedDot），用于“有新版本 / 有通知”。</summary>
        readonly Color _redDotColor = Color.FromArgb(250, 60, 60);
        /// <summary>描边色与背景色（默认白边黑底）。由 SetColor 成组写入，派生类也会直接改写 m_BackColor 作为按钮底色。</summary>
        protected Color m_EdgeColor = Color.White;
        protected Color m_BackColor = Color.Black;
        /// <summary>“本次点击尚未结束”的标记。ButtonControl 在 CaptureMouseDown/CaptureMouseUp 里成对维护，当前没有代码读取它来改变绘制。</summary>
        public bool ButtonDown { get; set; } = false;
        /// <summary>逻辑宽高与圆角、描边宽度（未乘 DPI）。ButtonPainter 会把同一层的按钮统一拉平到该层最大宽度。</summary>
        public float Width => _width;
        public float Height => _height;
        public float CornerRadius => _cornerRadius;
        public float EdgeWidth => _edgeWidth;
        /// <summary>按钮归属的布局档位，决定它画在第一层还是展开层、以及是否被 Button.Visible 隐藏。每次 Layout 由 ButtonPainter 重设。</summary>
        public ButtonPositionType ButtonPosition { get; set; } = ButtonPositionType.FirstLevel;
        /// <summary>在同一层级内的排序键（ButtonPainter 按它 OrderBy 决定上下顺序）；构造时注入，之后只读。</summary>
        public int LayoutIndex { get; }
        bool _visible = true;
        /// <summary>是否参与绘制与命中测试。getter 叠加了档位判断：ButtonPosition 为负数（Disable）时一律不可见，setter 只改用户侧的 _visible。</summary>
        public bool Visible
        {
            get => _visible && (int)ButtonPosition > 0;
            set => _visible = value;
        }
        /// <summary>最近一次 UpdateDrawingLocation 得到的屏幕矩形与中心（已乘 dpiScale）。Draw 与 OnMouse 都依赖它。</summary>
        protected RectangleF BoundScaled { get; private set; }
        protected PointF CenterScaled { get; private set; }
        /// <summary>按钮左上角相对菜单包围盒左上角的偏移（未缩放），由 ButtonPainter 逐行累加写入；命中测试与绘制都由它定位。</summary>
        public PointF DrawOffsetVector { get; set; }
        /// <summary>
        /// 用 Rhino 的 TextEntity 量出 text 以指定字体、指定行高绘制时的像素宽高；
        /// ButtonText.UpdateContent 用它撑开按钮，PreviewNameTag 用它决定标签底板大小。
        /// </summary>
        /// <remarks>内部按 height / 1.2 设 TextHeight，测完立即 Dispose TextEntity。这是“测量字体”，与调用方真正绘制时用的字体不一致就会导致文字溢出。</remarks>
        public static SizeF GetStringSize(string text, double height, string fontName)
        {
            TextEntity textEntity = new TextEntity()
            {
                PlainText = text,
                Font = new Rhino.DocObjects.Font(fontName),
                Plane = Plane.WorldXY,
                TextHeight = height / 1.2,
            };
            BoundingBox box = textEntity.GetBoundingBox(true);

            //SizeF size = new SizeF((float)textEntity.TextModelWidth, (float)box.Diagonal.Y);
            SizeF size = new SizeF((float)box.Diagonal.X, (float)box.Diagonal.Y);
            textEntity.Dispose();
            return size;
        }
        /// <summary>
        /// 命中测试：判断点击点是否落在按钮上一次绘制出的矩形内。ButtonControl.CaptureMouseDown 与 CaptureMouseUp 用它配对一次点击。
        /// </summary>
        /// <remarks>不可见按钮（含 ButtonPosition 为负）直接返回 false；在首次 UpdateDrawingLocation 之前 BoundScaled 为空矩形。</remarks>
        public bool OnMouse(PointF mouseLocation)
        {
            return Visible && BoundScaled.Contains(mouseLocation);
        }
        /// <summary>按当前编辑类型返回菜单底色：图块编辑偏蓝紫、组编辑偏青，让用户一眼分辨所处层级；ButtonPainter 每轮 Layout 调用。</summary>
        public static Color GetModeColor(EditType mode)
        {
            return mode == EditType.BlockEdit ? Color.FromArgb(70, 70, 90) : Color.FromArgb(70, 90, 90);
            //return mode == EditType.BlockEdit ? Color.FromArgb(135, 50, 20) : Color.FromArgb(73, 79, 142);
        }
        /// <summary>一次性设置背景色、描边色与是否绘制描边；ButtonPainter 在每次 Layout 时用它重设主题色。</summary>
        public void SetColor(Color backgrounColor, Color edgeColor, bool drawEdge)
        {
            m_BackColor = backgrounColor;
            m_EdgeColor = edgeColor;
            _drawEdge = drawEdge;
        }
        /// <summary>记录按钮身份与层级排序键；尺寸、位置与配色留待 ButtonPainter.Layout 填充。</summary>
        public Button(ButtonType type, int layoutIndex)
        {
            Type = type;
            LayoutIndex = layoutIndex;
        }
        /// <summary>设置逻辑宽高与圆角半径、描边宽度。派生类构造时调用，ButtonText 在文案变化后也会用它重算尺寸。</summary>
        protected void SetWidthHeight(float width, float height, float cornerRadius = 4, float edgeWidth = 1.5f)
        {
            _width = width;
            _height = height;
            _edgeWidth = edgeWidth;
            _cornerRadius = cornerRadius;
        }
        /// <summary>
        /// 把逻辑尺寸与 DrawOffsetVector 换算成屏幕坐标：以菜单包围盒左上角 boundingRecPivot 为原点、整体乘 dpiScale，结果写入 BoundScaled/CenterScaled。
        /// ButtonPainter.DrawPainter 在每帧绘制每个可见按钮之前调用一次。
        /// </summary>
        /// <remarks>本方法只刷新几何，不改变逻辑尺寸；同一帧内的命中测试用的仍是上一次布局的结果。</remarks>
        public void UpdateDrawingLocation(PointF boundingRecPivot, float dpiScale)
        {
            float WidthScaled = _width * dpiScale;
            float HeightScaled = _height * dpiScale;
            PointF pivot = new PointF(boundingRecPivot.X + DrawOffsetVector.X * dpiScale, boundingRecPivot.Y + DrawOffsetVector.Y * dpiScale);
            BoundScaled = new RectangleF(pivot.X, pivot.Y, WidthScaled, HeightScaled);
            CenterScaled = new PointF(pivot.X + WidthScaled / 2, pivot.Y + HeightScaled / 2);
        }
        /// <summary>
        /// 绘制按钮底板：_drawEdge 为 true 时画带描边的圆角矩形；为 false 时（TagButton 那种无边框样式）
        /// 把背景矩形下移 1/4 高并拉长到 1.5 倍高，为下方的版本号文字留出同色衬底。
        /// </summary>
        /// <remarks>虚方法：ButtonText / ButtonExtend 重写时通常先调用 base.Draw 再叠加自己的内容。</remarks>
        public virtual void Draw(DisplayPipeline display, float dpiScale)
        {
            if (Visible)
            {
                float widthScaled = _width * dpiScale;
                float heightScaled = _height * dpiScale;
                float cornerRadiusScaled = _cornerRadius * dpiScale;

                if (_drawEdge)
                    display.DrawRoundedRectangle(CenterScaled, widthScaled, heightScaled, cornerRadiusScaled, m_EdgeColor, _edgeWidth * dpiScale, m_BackColor);
                else
                {
                    //display.DrawRoundedRectangle(center, WidthScaled, HeightScaled, cornerRadiusScaled, edgeColor, edgeWidthScaled, backColor);
                    display.DrawRoundedRectangle(new PointF(CenterScaled.X, CenterScaled.Y + heightScaled / 4), widthScaled, heightScaled * 1.5f, cornerRadiusScaled, m_EdgeColor, 0, m_BackColor);
                }
            }
        }
        /// <summary>在按钮右上方画一个实心圆点，表示“有新版本”或“有通知”。ButtonPainter 只在 Verify.HasNewVersion / AttentionRaiser.HasAttention 时调用。</summary>
        public void DrawRedDot(DisplayPipeline display, float dpiScale)
        {
            if (Visible)
            {
                float offset = 4 * dpiScale;
                float radius = offset * 2;
                PointF pt = new PointF(BoundScaled.Right - offset, BoundScaled.Y + offset);
                display.DrawRoundedRectangle(pt, radius, radius, radius, _redDotColor, 0, _redDotColor);
            }
        }
    }
}
