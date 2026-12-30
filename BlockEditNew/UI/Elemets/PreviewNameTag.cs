/*
 * 文件：BlockEditNew/UI/Elemets/PreviewNameTag.cs
 * 职责：在被编辑图块内部为每个子图块实例画一个屏幕空间的小名字标签，方便辨认嵌套图块。
 * 全局位置：Preview_Block 在开启 CustomSettings.ShowSubBlockNames 时从 AllCanSaveObjects 里挑出 InstanceObject 各建一个标签，并在 PostDrawObjects（InEditUI 的 DisplayConduit 回调）里逐个 Draw。
 * 关键概念：标签锚点 = 实例包围盒内一个伪随机点，随机数由“定义 Index”派生，因此同一定义的标签每次落在同一位置且倾向分散；底板尺寸用 Button.GetStringSize 量出后各加 2 像素边距。
 * 注意事项：测量用 Microsoft YaHei，而 Draw2dText 未指定字体（用 Rhino 默认字体），两者不一致时底板可能装不下文字；矩形锚在投影点的左上角、文字锚在该点中心，二者并不重合。
 */
using System;
using System.Drawing;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 子图块实例的名称标签：把定义名画在实体内一个固定（按定义 Index 伪随机）的位置，
    /// 让用户在一屏多个嵌套图块里快速分辨各自是谁。
    /// </summary>
    /// <remarks>构造时一次性算好锚点与底板尺寸，之后每帧只做世界坐标到屏幕坐标的投影，不持有 RhinoObject。</remarks>
    class PreviewNameTag
    {
        /// <summary>测量文字尺寸用的字体（绘制时并未指定该字体）。</summary>
        static string FontName { get; } = "Microsoft YaHei";
        /// <summary>标签文字，取实例定义名（InstanceDefinition.Name）；实例被改名不会反映到已创建的标签上。</summary>
        readonly string name;
        /// <summary>标签锚点的世界坐标：实例包围盒按定义 Index 生成的伪随机参数取点（各分量落在 0.25 到 0.75）。</summary>
        Point3d center;
        /// <summary>文字行高（绘制时会乘 DpiScale）。底板尺寸 = 文字尺寸各加 2 像素，见 m_Width / m_Height。</summary>
        readonly int textHeight = 9;
        readonly float m_Width;
        readonly float m_Height;
        /// <summary>半透明深色底板，保证白色文字在任意视口背景下可读。</summary>
        static readonly Color backColor = Color.FromArgb(150, 70, 70, 90);
        /// <summary>
        /// 为一个子图块实例建立标签：读定义名、以定义 Index 为种子求锚点、按行高测量文字并算出底板尺寸。
        /// 由 Preview_Block.SetNameTags 在 Init 与每次 UpdatePreivewBox 时调用。
        /// </summary>
        public PreviewNameTag(InstanceObject instance)
        {
            name = instance.InstanceDefinition.Name;
            int seed = instance.InstanceDefinition.Index;
            center = instance.Geometry.GetBoundingBox(true).PointAt(Get(seed), Get(seed + 1), Get(seed + 2));
            SizeF size = Button.GetStringSize(name, textHeight, FontName);
            m_Width = 2 + size.Width;
            m_Height = 2 + size.Height;
        }
        /// <summary>在 PostDraw 阶段绘制标签：把世界坐标锚点投影到屏幕，按 DpiScale 画圆角底板，再画文字。</summary>
        /// <remarks>底板以投影点为左上角向外展开，而文字以该点为中心，所以文字看起来偏在底板的右下侧。</remarks>
        public void Draw(DrawEventArgs e)
        {
            Point2d location = e.Viewport.WorldToClient(center);
            e.Display.DrawRoundedRectangle(new PointF((float)location.X, (float)location.Y), m_Width * e.Display.DpiScale, m_Height * e.Display.DpiScale, 3 * e.Display.DpiScale, Color.Black, 0, backColor);
            e.Display.Draw2dText(name, Color.White, center, true, (int)(textHeight * e.Display.DpiScale));
        }
        /// <summary>进程级共享的 1000 个伪随机数（0.25 到 0.75），静态初始化一次，避免每帧或每标签重新随机导致标签跳动。</summary>
        static readonly double[] randoms = FastRandom();
        /// <summary>生成 1000 个落在 [0.25, 0.75) 的随机值作为锚点参数表；由静态字段 randoms 在首次使用前初始化。</summary>
        static double[] FastRandom()
        {
            double[] numbers = new double[1000];
            Random R = new Random();
            for (int i = 0; i < 1000; i++)
            {
                numbers[i] = R.NextDouble() * 0.5 + 0.25;
            }
            return numbers;
        }
        /// <summary>取第 i 个锚点参数；对 1000 取模，因此定义 Index 很大的文档也能取到值（负数会越界）。</summary>
        static double Get(int i)
        {
            return randoms[i % 1000];
        }
    }
}
