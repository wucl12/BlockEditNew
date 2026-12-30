/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/TokenType.cs
 * 职责：定义批量重命名模式语法中特殊符号的种类（可位组合）与替换占位符标记。
 * 全局位置：BlockNamePattern.TryCreateTokenFromSymbol 依据 <*>/<0>/< >/</>/<Z> 产生这些值，PatternToken 携带它们，最终决定 MatchSpecialToken 与 IsCharMatch 的匹配行为。
 * 关键概念：[Flags] 位掩码，组合符号如 <0 /> 会或出多个位；MatchSpecialToken 中 (int)token.Type < 1 << 4 的判定隐式依赖这里的数值。
 * 注意事项：枚举数值属于内部匹配契约，不得重排或改值；Text=1 不参与 Flags 组合，只用于查找模式中的字面文本。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 特殊符号的种类位掩码，也是 <see cref="PatternToken.Type"/> 的取值域。
    /// 单一符号如 &lt;0&gt; 取一个位，组合符号如 &lt;0 /&gt; 则把多个位或起来，由 <see cref="BlockNamePattern.IsCharMatch"/> 逐位判断。
    /// </summary>
    /// <remarks>
    /// 数值是 BlockNamePattern 内部逻辑的一部分：MatchSpecialToken 用 (int)Type &lt; 1 &lt;&lt; 4（即不含 LetterOrText 及以上位）
    /// 判定该符号是否可以直接贪婪消费，因此调整任何枚举值都会改变匹配语义。
    /// ReplaceToken 只在替换模式中出现，NewLine 等其他常量一律不进枚举（遵守 CustomSettings 之外的枚举也不得乱动的约定）。
    /// </remarks>
    [Flags]
    enum TokenType
    {
        /// <summary>未设置（default 值），用于表示“没有 token”。</summary>
        None = 0,
        /// <summary>
        /// 普通文本 (不使用Flags)
        /// </summary>
        Text = 1,
        /// <summary>
        /// <0> 任意数字
        /// </summary>
        Digit = 1 << 1,
        /// <summary>
        /// < > 任意空格
        /// </summary>
        Space = 1 << 2,
        /// <summary>
        /// </> 任意符号（非字母、非数字、非空格、非文字字符）
        /// </summary>
        Symbol = 1 << 3,
        /// <summary>
        /// <Z> 任意文字（不仅中文）/字母 (不包含数字和符号空格)
        /// </summary>
        LetterOrText = 1 << 4,
        /// <summary>
        /// <*> 任意字符
        /// </summary>
        AnyChar = 1 << 5,

        /// <summary>
        /// 这个不用于查找，用于替换时代指查找的符号
        /// </summary>
        ReplaceToken = 1 << 6,
    }
}
