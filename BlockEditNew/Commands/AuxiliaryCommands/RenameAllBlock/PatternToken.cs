/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PatternToken.cs
 * 职责：定义模式解析后的最小单元（字面文本 / 特殊符号 / 替换占位符），并承载匹配捕获结果的回填。
 * 全局位置：BlockNamePattern.TryParsePattern 与 TryCreateTokenFromSymbol 生成查找 token；MatchPattern / MatchSpecialToken 用它逐字符匹配并回填 Value；TryReplace 再消费替换 token 生成新名。
 * 关键概念：不可变 readonly struct；Type 取 TokenType 位组合（Text 独占），ReplaceIndex 是 <N> 的 0 基序号，default(PatternToken) 被当作“没有下一个 token”的哨兵。
 * 注意事项：IsUnset 依赖 Type 与 Value 的默认值，改动默认构造语义会破坏匹配主循环；Value 同时承载“字面文本”和“匹配捕获内容”两种含义。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 模式的最小单元，三种角色由 <see cref="Type"/> 区分：
    /// Text（<see cref="Value"/> 是字面文本）、特殊符号（Type 为 Digit/Space/Symbol/LetterOrText/AnyChar 的位组合）、
    /// ReplaceToken（<see cref="ReplaceIndex"/> 指回某个查找特殊符号）。
    /// </summary>
    /// <remarks>
    /// 结构体不可变，任何“修改”都通过 <see cref="AppendValue"/> 产生新实例，因此可以安全地存放在数组与列表里反复引用。
    /// 匹配特殊符号成功后会把捕获到的子串写进新实例的 Value，这也是 MatchResult.Patterns 里元素的形态。
    /// </remarks>
    readonly struct PatternToken
    {
        /// <summary>token 角色；查找模式下为特殊符号的位组合，替换模式下为 TokenType.ReplaceToken。</summary>
        public TokenType Type { get; }
        /// <summary>Text 类型下是字面文本；特殊符号匹配成功后则被回填为捕获到的内容。</summary>
        public string Value { get; }  // 仅用于Text类型
        /// <summary>仅 ReplaceToken 有效：要引用的查找特殊符号序号，0 基（模式里的 &lt;1&gt; 对应 0）。</summary>
        public int ReplaceIndex { get; } // 仅用于Replace类型
        /// <summary>是否为 default(PatternToken)；匹配循环用它判断“后面已经没有 token”。</summary>
        public bool IsUnset => Type == default && Value == default; 

        /// <summary>保留当前 Type、附上匹配捕获内容，生成用于 MatchResult.Patterns 的新实例。</summary>
        public PatternToken AppendValue(string value)
        {
            return new PatternToken(Type, value);
        }
        /// <summary>构造替换占位符 &lt;n&gt;；index 已是 0 基序号（解析时由数字减一得到）。</summary>
        public PatternToken(int index)
        {
            Type = TokenType.ReplaceToken;
            Value = default;
            ReplaceIndex = index;
        }
        /// <summary>构造字面文本 token，用于查找模式中两个特殊符号之间的普通字符段。</summary>
        public PatternToken(string value)
        {
            Type = TokenType.Text;
            Value = value;
            ReplaceIndex = 0;
        }
        /// <summary>内部复制构造：保留 Type 并填入捕获内容，仅 <see cref="AppendValue"/> 使用（私有）。</summary>
        PatternToken(TokenType type, string value)
        {
            Type = type;
            Value = value;
            ReplaceIndex = 0;
        }
        /// <summary>构造特殊符号 token（&lt;*&gt;/&lt;0&gt;/&lt; &gt;/&lt;/&gt;/&lt;Z&gt; 及其位组合）。</summary>
        public PatternToken(TokenType type)
        {
            Type = type;
            Value = default;
            ReplaceIndex = 0;
        }
        /// <summary>调试输出：Text 类型附上引号内内容，其余仅输出 Type。</summary>
        public override string ToString()
        {
            if(Type == TokenType.Text)
            {
                return $"Token: {Type}('{Value}')";
            }
            return $"Token: {Type}";
        }
    }
}
