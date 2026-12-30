/*
 * 文件：BlockEditNew/Commands/OrangePetals/PreivewOnViewPort.cs
 * 职责：极简 DisplayConduit，在视口固定位置逐行绘制 2D 文本，充当对象信息浮层。
 * 全局位置：只被 ShowObjectInfoOnScreen 命令构造并控制 Enabled；选择/取消选择事件驱动 Set 与 Clear，与 BlockEditNew 的编辑栈和 Undo 无关。
 * 关键概念：infos 是要绘制的文本行；height 同时作为字号与行距基准；MultipleItem 为 true 时在末尾追加 "..."，表示还有更多条目未显示。
 * 注意事项：类名与字段名中的 "Preivew" 是历史拼写错误，已被 ShowObjectInfoOnScreen 引用，不可重命名；绘制坐标使用屏幕像素、以视口左上角为原点。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 在视口左上角绘制若干行 2D 文本的轻量显示管道，供 ShowObjectInfoOnScreen 显示所选对象的信息。
    /// 不修改任何文档数据，只负责把调用方给到的字符串画出来。
    /// </summary>
    class PreivewOnViewPort : DisplayConduit
    {
        /// <summary>文本字号，同时决定行距（实际行距为 1.5 * height）。</summary>
        public int height = 20;
        /// <summary>文本颜色，由 ShowObjectInfoOnScreen 按用户设置写入。</summary>
        public Color color = Color.White;
        /// <summary>为 true 时在最后一行文本下方再画一个 "..."，提示被截断的条目。</summary>
        public bool MultipleItem = false;
        /// <summary>当前要绘制的文本行；为 null 时 PostDrawObjects 不做任何绘制。</summary>
        string[] infos;
        /// <summary>
        /// 替换当前显示的文本行，并把传入集合物化为数组，调用方随后可自由修改原集合。
        /// 由 ShowObjectInfoOnScreen 在对象选择发生变化时调用。
        /// </summary>
        public void Set(IEnumerable<string> infoTexts)
        {
            infos = infoTexts.ToArray();
        }
        /// <summary>
        /// 清空文本并复位 MultipleItem；infos 置 null 后绘制回调不再输出内容。
        /// 注意它不会把 Enabled 置为 false，管道的启停由调用方负责。
        /// </summary>
        public void Clear()
        {
            MultipleItem = false;
            infos = null;
        }
        /// <summary>
        /// DisplayConduit 绘制回调：从 y = 40 起自上而下逐行绘制 infos，每行下移 1.5 * height；
        /// MultipleItem 为 true 时再多画一行 "..."。
        /// </summary>
        protected override void PostDrawObjects(DrawEventArgs e)
        {
            if (infos != null)
            {
                double i = 0;
                foreach (string info in infos)
                {
                    e.Display.Draw2dText(info, color, new Point2d(height, 40 + height * i), false, height);
                    i += 1.5;
                }
                if (MultipleItem) e.Display.Draw2dText("...", color, new Point2d(height, 40 + height * i), false, height);
            }
        }
    }
}
