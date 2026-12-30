/*
 * 文件：BlockEditNew/UI/Elemets/PreviewDonate.cs
 * 职责：编辑态视口里的赞助图片浮层：懒加载位图、按视口高度缩放，并在任意空白/按钮点击时关闭。
 * 全局位置：由 InEditUI 持有（Donate 属性），构造时把 OnDonateClick 接到 ButtonControl.DonateButtonClicked、把 DonateButtonCanceled 接到 ButtonControl.DonateButtonCanceled；InEditUI.DrawOverlay 每帧调用 Draw，编辑结束时 Clear。
 * 关键概念：displayBitmap 非空 == 赞助图正在显示，因此它同时是显示状态与“取消本次点击”的信号（DonateButtonCanceled 的 out cancel）。
 * 注意事项：位图来自 Properties.Resources，包装成 DisplayBitmap 后原 Bitmap 会被 Dispose；打开/关闭语义完全依赖 displayBitmap 是否为 null，清理时不要只 Dispose 不置空。
 */
using System.Drawing;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Display;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 赞助（Donate）按钮的图片浮层。点击 Donate 按钮时按当前语言加载中/英图片并画在视口左上角，
    /// 之后任何一次点击都会把它关掉并消费这次点击。
    /// </summary>
    /// <remarks>整个编辑会话共用 InEditUI 上的一个实例；位图只在第一次点击时创建，View 尺寸变化不会触发重新缩放。</remarks>
    class PreviewDonate
    {
        /// <summary>当前显示的赞助图；null 表示浮层未打开。它同时是“是否有内容可画”和“下一次点击是否应被消费”的判据。</summary>
        DisplayBitmap displayBitmap;
        /// <summary>
        /// 按当前界面语言选择 Resources.DonateCN / DonateEN，再按“视口高度减 100 对应 831 基准”等比缩放，
        /// 用 DisplayBitmap 包装后交给 Draw；视口不够高时才生成缩小副本，否则直接用原图。
        /// </summary>
        /// <remarks>副作用：包装完成后会 Dispose 掉原始或缩放后的 Bitmap（DisplayBitmap 自己持有渲染所需数据）。
        /// 缩放只看高度，不看宽度与 DPI，极宽或高 DPI 视口下可能显示不全。</remarks>
        void InitBitmap(RhinoView view)
        {
            Bitmap bitmap = Localize.RunningInEnglish ? Properties.Resources.DonateEN : Properties.Resources.DonateCN;
            float h = view.Bounds.Height;
            float scale = (float)(h - 100) / 831f;
            if (scale < 1)
            {
                Bitmap newSize = new Bitmap(bitmap, new Size((int)(626 * scale), (int)(831 * scale)));
                bitmap.Dispose();
                bitmap = newSize;
            }
            displayBitmap = new DisplayBitmap(bitmap);
            bitmap.Dispose();
        }
        /// <summary>Donate 按钮的回调：仅在浮层尚未打开时加载并显示图片（重复点击不重新加载）。由 ButtonControl 经 InEditUI 转发。</summary>
        public void OnDonateClick(RhinoView view)
        {
            if (displayBitmap is null) InitBitmap(view);
        }
        /// <summary>
        /// 询问并执行“关闭赞助浮层”：浮层打开时输出 cancel = true 并释放位图，表示这次鼠标事件已被消费；未打开时输出 false 放行。
        /// ButtonControl.CaptureMouseDown 与 Reset 都会调用它。
        /// </summary>
        public void DonateButtonCanceled(out bool cancel)
        {
            cancel = !(displayBitmap is null);
            if (cancel)
            {
                displayBitmap.Dispose();
                displayBitmap = null;
            }
        }
        /// <summary>在视口固定位置 (50, 50) 绘制赞助图；未打开时什么都不做。由 InEditUI.DrawOverlay 每帧调用。</summary>
        /// <remarks>位置是硬编码的屏幕像素，不随 DPI 或视口大小缩放。</remarks>
        public void Draw(DisplayPipeline display)
        {
            if(!(displayBitmap is null)) display.DrawBitmap(displayBitmap, 50, 50);
        }
        /// <summary>编辑结束时释放位图资源。由 InEditUI.Clear 调用。</summary>
        /// <remarks>只 Dispose 不置 null，字段仍指向已释放对象；若之后仍调用 Draw 或 DonateButtonCanceled 会重复 Dispose。</remarks>
        public void Clear()
        {
            displayBitmap?.Dispose();
        }
    }
}
