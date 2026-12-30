/*
 * 文件：BlockEditNew/Commands/OrangePetals/GHLoadManager.cs
 * 职责：注册 GHLoadManager 命令，打开 Grasshopper 插件（.gha）加载管理窗口。
 * 全局位置：独立小工具，不参与「进入编辑 → 操作 → 保存/取消 → 退出」流程；用户在命令行/菜单触发后，命令只做 Usage.Mark 计次并弹出 GHLoadManagerForm，具体扫描与磁盘改动由窗口负责。
 * 关键概念：ButtonType.GHLoadManager（=205，同时是上传统计编号）；静态 Instance 在命令构造时回填，供其它代码取单例。
 * 注意事项：form.Show() 为非模态，命令立即返回；窗口对 .gha 的启用/禁用靠写 .no6/.no8 标记文件落地，必须重载 Grasshopper 才生效。
 */
using System;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// Grasshopper 插件加载管理器命令：只负责打开 <see cref="GHLoadManagerForm"/>，
    /// 扫描 .gha、写启用/禁用标记的逻辑都在窗口与 PlugginInfo 中。
    /// </summary>
    public class GHLoadManager : Command
    {
        /// <summary>
        /// Rhino 在插件启动时构造命令实例，并回填静态 <see cref="Instance"/> 单例。
        /// </summary>
        public GHLoadManager()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，属于外部契约（宏/按钮），不可更改。</summary>
        public override Guid Id => new Guid("beec5be6-81c4-4bee-b915-4fd453152547");
        /// <summary>命令单例，由构造函数回填，供窗口或其它命令取用。</summary>
        public static GHLoadManager Instance { get; private set; }
        /// <summary>命令英文名，用户宏与脚本按此名调用，不可更改。</summary>
        public override string EnglishName => "GHLoadManager";
        /// <summary>
        /// 命令入口：记录一次使用统计后创建并显示 GH 插件管理窗口。
        /// 命令本身不修改文档，窗口关闭即结束。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.GHLoadManager);
            GHLoadManagerForm form = new GHLoadManagerForm();
            form.Show();
            return Result.Success;
        }
    }
}
