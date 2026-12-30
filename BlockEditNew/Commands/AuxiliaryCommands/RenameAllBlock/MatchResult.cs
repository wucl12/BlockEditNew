/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/MatchResult.cs
 * 职责：承载一次“查找模式”对某个图块名的匹配结果，即各查找符号实际捕获到的子串。
 * 全局位置：由 BlockNamePattern.TryMatch 填充，被 RenameAllBlockForm.Preview / TryReplaceWithPattern 持有，再交给 BlockNamePattern.TryReplace 作为替换占位符的数据源。
 * 关键概念：Patterns 的顺序 = 查找模式中特殊符号（Text 以外）的出现顺序，与替换模式 <N> 的序号（0 基）一一对应。
 * 注意事项：该顺序是隐式契约，任何改变 findTokens 解析顺序的修改都会让用户已有的 <1>、<2> 指向偏移。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 一次模式匹配的捕获结果：按查找符号出现顺序记录每个特殊符号实际吃掉的子串（如 &lt;0&gt; 捕获 “15”、&lt;Z&gt; 捕获 “Big_New”）。
    /// 由 <see cref="BlockNamePattern.TryMatch"/> 产出，是 <see cref="BlockNamePattern.TryReplace"/> 中 &lt;序号&gt; 占位符的唯一数据来源。
    /// </summary>
    /// <remarks>
    /// 只记录特殊符号，普通文本 token 不进入 <see cref="Patterns"/>；因此列表下标是“第 N 个特殊符号”（0 基），
    /// 与 <see cref="PatternToken.ReplaceIndex"/> 采用同一口径，两者必须同步演进。
    /// 它是可变引用类型，每次匹配都会 new 一个，不跨调用复用。
    /// </remarks>
    class MatchResult
    {
        /// <summary>
        /// 各查找特殊符号按出现顺序捕获到的内容；下标即替换模式 &lt;1&gt;、&lt;2&gt;… 引用的 0 基序号。
        /// </summary>
        public List<PatternToken> Patterns { get; } = new List<PatternToken>();

    }
}
