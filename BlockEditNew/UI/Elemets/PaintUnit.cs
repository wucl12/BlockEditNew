/*
 * 文件：BlockEditNew/UI/Elemets/PaintUnit.cs
 * 职责：把“按钮”抽象成布局单元（IPaintUnit），让 ButtonPainter 用同一套逻辑排布单个按钮与并排双按钮。
 * 全局位置：ButtonPainter.Layout 在派档之后把每个可见的 ButtonText 包装成 PaintUnit（并排的 Cancel/Save、AddObject/RemoveObject 用 PaintTwin），随后排序、统一拉伸到本层最大宽度、写偏移；按钮真正绘制仍由 Button.Draw 完成。
 * 关键概念：PaintUnit/PaintTwin 是 readonly struct，但内部持有 ButtonText 引用——布局单元只是视图，UpdateWidth/SetOffset 实际改的是共享的按钮对象；ButtonPainter.ButtonGap 是并排两块之间的固定间隙。
 * 注意事项：并排按钮的宽度分配必须让总宽正好等于本层最大宽度，否则菜单包围盒与实际绘制会错位；宽度改变后必须重新 SetOffset（ButtonPainter 在同一次 Layout 里完成）。
 */
using BlockEditNew.UI.Menu;
using System;
using System.Drawing;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 菜单布局单元的抽象：ButtonPainter 只关心“排第几、多宽多高、摆在哪里、怎样被拉伸”，
    /// 不关心背后是一个按钮还是并排的两个按钮。
    /// </summary>
    /// <remarks>Width/Height/Offset 都以未缩放的逻辑像素计；真正的 DPI 缩放在 Button.UpdateDrawingLocation 中完成。</remarks>
    interface IPaintUnit
    {
        /// <summary>同一层级内的排序键：ButtonPainter 按它 OrderBy 后自上而下摆放。</summary>
        int LayoutIndex { get; }
        /// <summary>单元当前宽度（未缩放）。ButtonPainter 取本层最大值后回传给 UpdateWidth。</summary>
        float Width { get; }
        /// <summary>单元当前高度（未缩放）；并排双按钮取两者较高者。</summary>
        float Height { get; }
        /// <summary>单元左上角相对菜单包围盒左上角的偏移（未缩放），对应 Button.DrawOffsetVector。</summary>
        PointF Offset { get; }
        /// <summary>把本单元调整到本层最大宽度 maxWidth：单按钮直接改宽，并排双按钮按间隙与宽度差分配增量。</summary>
        void UpdateWidth(float maxWidth);
        /// <summary>
        /// button offset from bounding rec left up corner
        /// </summary>
        void SetOffset(float x, float y);
    }
    /// <summary>
    /// 单个 ButtonText 的布局单元，是最常见的 <see cref="IPaintUnit"/> 实现（第一层整行按钮与展开层按钮都用它）。
    /// </summary>
    /// <remarks>值类型加引用字段：结构体是临时视图，复制后仍指向同一个按钮实例。</remarks>
    readonly struct PaintUnit : IPaintUnit
    {
        /// <summary>直接转发被包装按钮的排序键。</summary>
        public int LayoutIndex => _button.LayoutIndex;
        /// <summary>被包装的按钮。所有写操作（宽度、偏移）都会落到这个共享对象上。</summary>
        readonly ButtonText _button;
        /// <summary>转发按钮宽度；ButtonPainter 取本层最大值后再回头拉平所有单元。</summary>
        public float Width => _button.Width;
        /// <summary>转发按钮高度，同一层里通常一致。</summary>
        public float Height => _button.Height;
        /// <summary>转发按钮的布局偏移（由 SetOffset 写入）。</summary>
        public PointF Offset => _button.DrawOffsetVector;
        /// <summary>用单个文字按钮构造布局单元；不做任何校验或副作用。</summary>
        public PaintUnit(ButtonText firstLevel)
        {
            _button = firstLevel;
        }
        /// <summary>把按钮宽度改成 maxWidth、高度保持不变（ButtonText.UpdateWidth 保留圆角与描边宽度）。</summary>
        public void UpdateWidth(float maxWidth)
        {
            _button.UpdateWidth(maxWidth, Height);
        }
        /// <summary>把按钮左上角摆到 (x, y)（未缩放）；实际屏幕位置在绘制时乘 dpiScale。</summary>
        public void SetOffset(float x, float y)
        {
            _button.DrawOffsetVector = new PointF(x, y);
        }
    }
    /// <summary>
    /// 并排两个 ButtonText 的布局单元（如 取消加保存、添加加移除）：对外仍表现为一个整体，内部各自维护宽度。
    /// </summary>
    /// <remarks>
    /// 字段名与构造形参是反的：形参 left 存入 _RightButton、形参 right 存入 _LeftButton（见构造函数）。
    /// 真正决定绘制位置的是字段：SetOffset 把 _LeftButton 放在左边、_RightButton 放在它右侧。
    /// </remarks>
    readonly struct PaintTwin : IPaintUnit
    {
        /// <summary>以左槽按钮的排序键代表整个单元（ButtonPainter 构造时传入的两个按钮 LayoutIndex 本就相邻）。</summary>
        public int LayoutIndex => _LeftButton.LayoutIndex;
        /// <summary>右槽按钮（注意：由构造函数的第一个形参 left 赋值）。</summary>
        readonly ButtonText _RightButton;
        /// <summary>左槽按钮（注意：由构造函数的第二个形参 right 赋值），Offset 与 LayoutIndex 都以它为准。</summary>
        readonly ButtonText _LeftButton;
        /// <summary>以左槽按钮的偏移代表整个并排单元（两块共用同一 y）。</summary>
        public PointF Offset => _LeftButton.DrawOffsetVector;
        /// <summary>单元宽度 = 两块按钮宽度之和 + 一个 ButtonPainter.ButtonGap。</summary>
        public float Width => _RightButton.Width + _LeftButton.Width + ButtonPainter.ButtonGap;
        /// <summary>单元高度取两块中较高者；UpdateWidth 时两块都用这个高度。</summary>
        public float Height => Math.Max(_RightButton.Height, _LeftButton.Height);
        /// <summary>
        /// 用两个按钮构造并排单元。注意赋值是交叉的：left 存进 _RightButton、right 存进 _LeftButton，
        /// 因此“左/右”字段的含义与形参名相反；视觉左右由 SetOffset 决定。
        /// </summary>
        public PaintTwin(ButtonText left, ButtonText right)
        {
            _RightButton = left;
            _LeftButton = right;
        }
        /// <summary>
        /// 把本单元撑到 maxWidth：先算出还需要增加的总宽度；若较宽的一方是 _LeftButton，
        /// 增量不超过宽度差时全部给 _RightButton，否则两块对半分（较宽者少分、较窄者多分），使两者最终等宽。
        /// 镜像分支处理 _RightButton 更宽的情况。
        /// </summary>
        /// <remarks>增量为 0 或负（maxWidth 不比自己宽）时不做任何修改；较窄方是 _LeftButton 的分支写成
        /// “_RightButton.Width 加增量”而不是“自身宽度加增量”，与镜像分支的写法不对称，阅读时注意。</remarks>
        public void UpdateWidth(float maxWidth)
        {
            float height = Height;
            float sumWidthIncrease = maxWidth - Width;
            if (sumWidthIncrease > 0)
            {
                float widDiffer = _LeftButton.Width - _RightButton.Width;
                if (widDiffer > 0)
                {
                    // left button is wider
                    if (sumWidthIncrease <= widDiffer)
                    {
                        _RightButton.UpdateWidth(_RightButton.Width + sumWidthIncrease, height);
                    }
                    else
                    {
                        float left = (sumWidthIncrease - widDiffer) / 2;
                        float right = (sumWidthIncrease + widDiffer) / 2;
                        _LeftButton.UpdateWidth(_LeftButton.Width + left, height);
                        _RightButton.UpdateWidth(_RightButton.Width + right, height);
                    }
                }
                else
                {
                    // right button is wider
                    widDiffer = -widDiffer;

                    if (sumWidthIncrease <= widDiffer)
                    {
                        _LeftButton.UpdateWidth(_RightButton.Width + sumWidthIncrease, height);
                    }
                    else
                    {
                        float right = (sumWidthIncrease - widDiffer) / 2;
                        float left = (sumWidthIncrease + widDiffer) / 2;
                        _RightButton.UpdateWidth(_RightButton.Width + right, height);
                        _LeftButton.UpdateWidth(_LeftButton.Width + left, height);
                    }
                }
            }
        }
        /// <summary>左右两块同排摆放：_LeftButton 在 (x, y)，_RightButton 紧接其右一个 ButtonGap 处；两块共用同一次布局的宽度。</summary>
        public void SetOffset(float x, float y)
        {
            _LeftButton.DrawOffsetVector = new PointF(x, y);
            _RightButton.DrawOffsetVector = new PointF(x + _LeftButton.Width + ButtonPainter.ButtonGap, y);
        }
    }
}
