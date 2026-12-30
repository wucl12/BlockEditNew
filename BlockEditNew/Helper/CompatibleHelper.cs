/*
 * 文件：BlockEditNew/Helper/CompatibleHelper.cs
 * 职责：用一次版本判断回答“当前 Rhino 是否需要打兼容补丁”，即是否要把插件伪装成原生命令 BlockEdit。
 * 全局位置：BlockEditNew_Plugin.LoadTime 与 BlockEditNewCommand.EnglishName 都读 NeedToHack；为 true 时插件随 Rhino 启动加载，并把主命令 EnglishName 改成 BlockEdit，从而接管原生双击与命令行为。
 * 关键概念：NeedToHack = 当前 Rhino 版本低于 8.20.25107（该版本起原生块编辑行为已与插件兼容）；命令的 GUID 始终不变，只是对用户可见的名字不同。
 * 注意事项：阈值必须整体比较（System.Version.CompareTo），按 Major/Minor/Build 分量比较会把 Rhino 9 误判成需要接管；每次访问都重新读取 RhinoApp.Version（不缓存）。
 */
using Rhino;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 版本兼容判定的唯一入口：集中回答“是否需要接管 Rhino 原生命令”，避免版本号散落在各处。
    /// </summary>
    static class CompatibleHelper
    {
        /// <summary>
        /// 原生 BlockEdit 行为已与插件兼容的最低 Rhino 版本：8.20.25107。
        /// </summary>
        /// <remarks>类型必须写全 System.Version：本程序集里还有一个内部的 BlockEditNew.Version 类会遮蔽它。</remarks>
        static readonly System.Version RequiredNativeBlockEditVersion = new System.Version(8, 20, 25107);
        /// <summary>
        /// true 表示当前 Rhino 的原生块编辑支持保留「块定义内的组」（Rhino 9 起）。
        /// 9 之前的版本保存块定义会丢组，因此保存前需要提示；9 起提示会误导用户，不再弹出。
        /// </summary>
        /// <remarks>只按 Major 判断，不探测运行时能力：Rhino 8 的这个修复不会回移到 V8，V9 起才有效。</remarks>
        public static bool CanKeepGroupInBlock => RhinoApp.Version.Major >= 9;
        /// <summary>
        /// true 表示当前 Rhino 早于 8.20.25107，必须接管原生 BlockEdit 行为：插件改为随 Rhino 启动加载，主命令 EnglishName 取 "BlockEdit"。
        /// </summary>
        /// <remarks>
        /// 判定为“RhinoApp.Version 整体小于 8.20.25107”（System.Version.CompareTo 返回负值）：
        /// Rhino 7 及更早、以及 Rhino 8.20.25107 之前的版本需要接管；Rhino 9 及以后一律不接管。
        /// 旧实现写成 !(Major &gt;= 8 &amp;&amp; Minor &gt;= 20 &amp;&amp; Build &gt;= 25107)，按分量比较，
        /// 会把 Major 大于 8 的版本（例如 Rhino 9.0）误判为“需要接管”，从而覆盖原生 BlockEdit。
        /// 每次访问都会重新读取 RhinoApp.Version。
        /// </remarks>
        public static bool NeedToHack
        {
            get
            {
                var version = RhinoApp.Version;
                return version.CompareTo(RequiredNativeBlockEditVersion) < 0;
            }
        }
    }
}
