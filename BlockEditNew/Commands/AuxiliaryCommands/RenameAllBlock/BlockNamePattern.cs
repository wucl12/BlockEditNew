/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/BlockNamePattern.cs
 * 职责：解析“查找/替换”模式语法，并对图块名做整串匹配与占位符替换。
 * 全局位置：RenameAllBlockForm.Preview 在勾选“使用模式匹配”时调用它；CreatePattern 建模式、TryMatch 吃图块名、TryReplace 吐新名，是批量重命名唯一的匹配引擎。
 * 关键概念：模式串被拆成 findTokens（Text 字面段 + 特殊符号位组合）；匹配时特殊符号按顺序把捕获内容写进 MatchResult.Patterns，替换串里的 <N> 以 0 基引用这些捕获项。
 * 注意事项：TryMatch 要求整串消费完（非子串匹配）并拒绝含 < 或 > 的名字；findTokens 含 Text 而 Patterns 只含特殊符号，两个计数口径不同。
 */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 一次批量重命名会话中“查找模式 + 替换模式”的不可变解析结果，对外提供匹配与替换两组能力。
    /// 只能通过 <see cref="CreatePattern"/> 构造：解析失败时以本地化文本写 error 并返回 false，从不抛异常。
    /// </summary>
    /// <remarks>
    /// 实例在 RenameAllBlockForm.Preview 中每次预览都重新创建，不缓存；解析与匹配都在 UI 线程同步完成。
    /// findTokens 与 replaceTokens 的划分是匹配/替换正确性的前提，任何解析顺序变化都会改变 &lt;N&gt; 的指向。
    /// </remarks>
    class BlockNamePattern
    {
        /// <summary>查找模式解析结果：字面文本段与特殊符号按书写顺序交替排列。</summary>
        private readonly PatternToken[] findTokens;
        /// <summary>替换模式解析结果：字面文本段与 &lt;N&gt; 占位符按书写顺序交替排列。</summary>
        private readonly PatternToken[] replaceTokens;
        /// <summary>原始查找串，仅用于 <see cref="ToString"/> 调试，不参与匹配。</summary>
        private readonly string patternString;

        /// <summary>仅由 <see cref="CreatePattern"/> 在解析成功后调用，把 token 序列固化成数组（用 IEnumerable 收参后立即 ToArray 拷贝）。</summary>
        private BlockNamePattern(string pattern, IEnumerable<PatternToken> finds, IEnumerable<PatternToken> replaces)
        {
            patternString = pattern;
            findTokens = finds.ToArray();
            replaceTokens = replaces.ToArray();
        }

        /// <summary>解析查找/替换两个模式串，校验后构造 <see cref="BlockNamePattern"/>；全程不抛异常，失败时把原因写入 error。</summary>
        /// <remarks>
        /// 校验顺序：查找串非空 -> 查找串可解析 -> 替换串可解析 -> 每个替换占位符序号小于查找 token 总数。
        /// 注意第二个空值判断实际仍检查 findPattern，因此 replacePattern 为空不会被这里拦下；
        /// 序号上界用的是含 Text 的 findTokens.Count，而运行时索引的是仅含特殊符号的 MatchResult.Patterns，两个口径不一致。
        /// </remarks>
        public static bool CreatePattern(string findPattern, string replacePattern, bool isEn, out BlockNamePattern blockNamePattern, out string error)
        {
            blockNamePattern = null;
            if (string.IsNullOrEmpty(findPattern))
            {
                error = isEn ? "Find pattern cannot be empty" : "查找模式不能为空";
                return false;
            }
            if (string.IsNullOrEmpty(findPattern))
            {
                error = isEn ? "Replace pattern cannot be empty" : "替换模式不能为空";
                return false;
            }
            if (!TryParsePattern(findPattern, isEn, out List<PatternToken> findTokens, out error))
            {
                return false;
            }
            if (!TryParsePattern(replacePattern, isEn, out List<PatternToken> replaceTokens, out error))
            {
                return false;
            }
            if (replaceTokens.Count > 0)
            {
                foreach (var replaceToken in replaceTokens)
                {
                    if (replaceToken.ReplaceIndex >= findTokens.Count)
                    {
                        error = isEn ? "The replace pattern index doesn't match the count of find patterns" : "替换的符号中标记的序号，和查找的符号数量不匹配";
                        return false;
                    }
                }
            }
            blockNamePattern = new BlockNamePattern(findPattern, findTokens, replaceTokens);
            return true;
        }

        /// <summary>依据 <see cref="MatchResult"/> 的捕获内容，把替换 token 序列拼成新的图块名。</summary>
        /// <remarks>
        /// 只处理 Text 与 ReplaceToken 两种 token；ReplaceToken 下标是 0 基，必须落在 Patterns 范围内，否则写 error 并返回 false。
        /// 结果不做重名或字符合法性检查，那由 RenameAllBlockForm 侧负责。
        /// </remarks>
        public bool TryReplace(MatchResult matchResult, bool isEn, out string result, out string error)
        {
            error = default;
            result = "";
            foreach (PatternToken replace in replaceTokens)
            {
                if (replace.Type == TokenType.Text)
                {
                    result += replace.Value;
                }
                else if (replace.Type == TokenType.ReplaceToken)
                {
                    int index = replace.ReplaceIndex;
                    if (index < matchResult.Patterns.Count)
                    {
                        result += matchResult.Patterns[index].Value;
                    }
                    else
                    {
                        error = isEn ? $"Replace pattern '<{index}>' index is beyond the find pattens。" : $"替换模式 '<{index}>' 指定的序号超出查找中的模式数量。";
                        return false;
                    }
                }
                else
                {
                    error = isEn ? "Unknown replace token type." : "未知的替换Token类型。";
                    return false;
                }
            }
            return true;
        }

        /// <summary>用查找模式对整个图块名做匹配，成功时把各特殊符号捕获到的子串写入 result。</summary>
        /// <remarks>
        /// 输入先 Trim；空串、空模式或含 &lt; / &gt; 的名字直接判失败并写 error。
        /// 返回 false 时 error 只在上述前置检查里被赋值，纯粹的“不匹配”不会产生错误文案。
        /// 匹配是整串匹配：必须同时耗尽 token 与输入字符。
        /// </remarks>
        public bool TryMatch(string input, bool isEn, out string error, out MatchResult result)
        {
            input = input.Trim();
            error = default;
            result = new MatchResult();

            if (string.IsNullOrEmpty(input))
            {
                error = isEn ? "Input string cannot be empty" : "输入字符串不能为空";
                return false;
            }

            if (findTokens.Length == 0)
            {
                error = isEn ? "Pattern cannot be empty" : "模式不能为空";
                return false;
            }

            // 检查输入是否包含非法字符 '<' 或 '>'
            if (input.Contains('<') || input.Contains('>'))
            {
                error = isEn ? "BlockName contains illegal characters '<' or '>'" : "BlockName包含非法字符 '<' 或 '>'";
                return false;
            }

            return MatchPattern(input, findTokens, result);
        }

        /// <summary>把模式串扫描成 token 序列：&lt;...&gt; 交给 TryCreateTokenFromSymbol，其余连续字符作为 Text token。</summary>
        /// <remarks>
        /// 前置校验只比较 &lt; 与 &gt; 的个数是否相等，不检查嵌套或顺序；未闭合的 '&lt;' 在扫描时报错。
        /// 空 Text 段会被丢弃，因此相邻两个特殊符号之间不会产生空 token。
        /// </remarks>
        private static bool TryParsePattern(string pattern, bool isEn, out List<PatternToken> tokens, out string error)
        {
            tokens = new List<PatternToken>();
            error = null;
            int i = 0;

            if (pattern.Count(x => x == '<') != pattern.Count(x => x == '>'))
            {
                error = isEn ? "Mismatched '<' and '>' in pattern" : "模式字符串中 '<' 和 '>' 不匹配";
                return false;
            }

            while (i < pattern.Length)
            {
                if (pattern[i] == '<')
                {
                    // 解析特殊符号
                    int end = pattern.IndexOf('>', i);
                    if (end == -1)
                    {
                        error = isEn ? $"Unclosed '<' at position {i}" : $"模式字符串中未闭合的 '<' 在位置 {i}";
                        return false;
                    }

                    string symbol = pattern.Substring(i + 1, end - i - 1);
                    if (!TryCreateTokenFromSymbol(symbol, isEn, out PatternToken token, out error))
                    {
                        return false;
                    }

                    tokens.Add(token);
                    i = end + 1;
                }
                else
                {
                    // 解析普通文本
                    int start = i;
                    while (i < pattern.Length && pattern[i] != '<')
                    {
                        i++;
                    }
                    string text = pattern.Substring(start, i - start);
                    if (!string.IsNullOrEmpty(text))
                    {
                        tokens.Add(new PatternToken(text));
                    }
                }
            }

            return true;
        }

        /// <summary>把 &lt;...&gt; 内的符号文本翻译成 token：单字符查固定表，多字符逐字符取位或。</summary>
        /// <remarks>
        /// 单字符优先匹配 *、0、空格、/、z/Z；其余单字符尝试解析成正整数，成功即视为替换占位符并减一存储。
        /// 多字符符号本应逐字符展开，但只要整段能解析成正整数就直接当作（大于 9 的）替换占位符。
        /// 因此 &lt;1&gt; 与 &lt;10&gt; 都是占位符，而 &lt;z0&gt; 是位组合；无法识别的字符会写 error 并返回 false。
        /// </remarks>
        private static bool TryCreateTokenFromSymbol(string symbol, bool isEn, out PatternToken token, out string error)
        {
            token = default;
            error = null;

            // 单个符号
            // 或者是替换的符号，数字1-9
            if (symbol.Length == 1)
            {
                switch (symbol)
                {
                    case "*": token = new PatternToken(TokenType.AnyChar); return true;
                    case "0": token = new PatternToken(TokenType.Digit); return true;
                    case " ": token = new PatternToken(TokenType.Space); return true;
                    case "/": token = new PatternToken(TokenType.Symbol); return true;
                    case "z":
                    case "Z": token = new PatternToken(TokenType.LetterOrText); return true;
                    default:
                        if (int.TryParse(symbol, out int result) && result > 0)
                        {
                            // 或者是替换的符号，数字1-9。转成序号需要减一
                            token = new PatternToken(result - 1);
                            return true;
                        }
                        error = isEn ? $"Unknown symbol: '<{symbol}>'" : $"未知的符号: '<{symbol}>'";
                        return false;
                }
            }

            // 组合符号
            // 或者是替换的符号，数字大于9
            TokenType combinedType = 0;
            foreach (char c in symbol)
            {
                TokenType type;
                switch (c)
                {
                    case '0': type = TokenType.Digit; break;
                    case ' ': type = TokenType.Space; break;
                    case '/': type = TokenType.Symbol; break;
                    case '*': type = TokenType.AnyChar; break;
                    case 'z':
                    case 'Z': type = TokenType.LetterOrText; break;
                    default:

                        if (int.TryParse(symbol, out int result) && result > 0)
                        {
                            // 或者是替换的符号，数字大于9。转成序号需要减一
                            token = new PatternToken(result - 1);
                            return true;
                        }
                        error = isEn ? $"Unknown character in combined symbol: '{c}'" : $"组合符号中的未知字符: '{c}'";
                        return false;
                }

                combinedType |= type;
            }
            token = new PatternToken(combinedType);
            return true;
        }

        /// <summary>匹配主循环：按顺序消费 token 与输入字符，Text 走精确比较，特殊符号走 <see cref="MatchSpecialToken"/> 并回填捕获内容。</summary>
        /// <remarks>
        /// 特殊符号捕获到的子串按出现顺序加入 result.Patterns，这是替换占位符 &lt;N&gt; 的编号依据。
        /// 只有 token 与输入同时消费完才算成功，因此模式必须覆盖整个图块名。
        /// </remarks>
        private bool MatchPattern(string input, PatternToken[] tokens, MatchResult result)
        {
            int inputIndex = 0;
            int tokenIndex = 0;

            while (tokenIndex < tokens.Length && inputIndex < input.Length)
            {
                var token = tokens[tokenIndex];
                var nextToken = tokenIndex + 1 < tokens.Length ? tokens[tokenIndex + 1] : default;

                if (token.Type == TokenType.Text)
                {
                    // 精确匹配文本
                    if (!MatchText(input, ref inputIndex, token.Value)) return false;
                    tokenIndex++;
                }
                else
                {
                    int index0 = inputIndex;
                    // 匹配特殊符号
                    if (!MatchSpecialToken(input, ref inputIndex, token, nextToken)) return false;

                    string content = input.Substring(index0, inputIndex - index0);
                    result.Patterns.Add(token.AppendValue(content));
                    tokenIndex++;
                }
            }

            // 检查是否所有token都匹配完成且输入字符串也匹配完成
            return tokenIndex == tokens.Length && inputIndex == input.Length;
        }
        /// <summary>从 inputIndex 起精确比较一段字面文本，匹配则推进 inputIndex 并返回 true。</summary>
        /// <remarks>不匹配或越界时 inputIndex 保持不变；历史调试用的 throw 语句仍以注释形式留在方法体内。</remarks>
        private bool MatchText(string input, ref int inputIndex, string matchText)
        {
            // 精确匹配文本
            if (inputIndex + matchText.Length > input.Length)
                return false;

            string substring = input.Substring(inputIndex, matchText.Length);
            if (substring != matchText)
                return false;

            inputIndex += matchText.Length;
            //throw (new Exception($"input = {input}, matchText = {matchText}, MatchText = true"));
            return true;
        }
        /// <summary>让一个特殊符号在当前位置按策略消费字符，返回是否至少吃掉一个字符（特殊符号不允许匹配空串）。</summary>
        /// <remarks>
        /// 三种策略：1) 下一个 token 未设置，或当前 Type 不含 LetterOrText 及以上位（(int)Type &lt; 1&lt;&lt;4，即只有数字/空格/符号）时直接贪婪消费；
        /// 2) 下一个是 Text 时边消费边探测后续文本，一旦后续文本能匹配就停下，避免贪婪跳过；
        /// 3) 下一个也是宽符号（LetterOrText/AnyChar）时，用“再下一个字符”是否属于下一个符号来决定切分点。
        /// 该阈值常量依赖 TokenType 的数值；宽符号相邻时仍可能切分错误，属于已知设计限制。
        /// </remarks>
        private bool MatchSpecialToken(string input, ref int inputIndex, PatternToken token, PatternToken nextToken)
        {
            bool foundMatch = false;
            if (nextToken.IsUnset || (int)token.Type < 1 << 4)
            {
                while (inputIndex < input.Length && IsCharMatch(input[inputIndex], token.Type))
                {
                    inputIndex++;
                    foundMatch = true;
                }
                //throw (new Exception($"input = {input}, token Type = {token.Type}, foundMatch = {foundMatch}[{inputIndex}]"));
            }
            else if (nextToken.Type == TokenType.Text)
            {
                //throw (new Exception($"input = {input}, token Value = {token.Value}, Found nextToken.Type == TokenType.Text"));
                string matchText = nextToken.Value;
                while (inputIndex < input.Length)
                {
                    if (!IsCharMatch(input[inputIndex], token.Type))
                    {
                        break;
                    }
                    inputIndex++;
                    foundMatch = true;
                    int nextIndex = inputIndex;
                    if (MatchText(input, ref nextIndex, matchText))
                    {
                        // 下一段话已经匹配上了Text
                        // 防止贪婪跳出
                        break;
                    }
                }
            }
            else
            {
                // 第二个Token有效，且第一个Token包含 LetterOrText 或 AnyChar
                while (inputIndex < input.Length)
                {
                    char currentChar = input[inputIndex];
                    char nextChar = inputIndex + 1 < input.Length ? input[inputIndex + 1] : '\0';

                    if (IsCharMatch(nextChar, nextToken.Type) && IsCharMatch(currentChar, token.Type))
                    {
                        // 下一个匹配上。当前也匹配上，则结束当前匹配
                        foundMatch = true;
                        inputIndex++;
                        break;
                    }
                    else if (IsCharMatch(currentChar, token.Type))
                    {
                        // 继续匹配当前
                        inputIndex++;
                        foundMatch = true;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            // 特殊符号必须匹配至少一个字符
            return foundMatch;
        }

        /// <summary>判断单个字符是否满足某个（可位组合的）符号类型；AnyChar 命中一切非 '\0' 字符。</summary>
        /// <remarks>'\0' 一律不匹配，被用作输入末尾哨兵；Digit/Space/Symbol/LetterOrText 依次按位判断。</remarks>
        private bool IsCharMatch(char c, TokenType tokenType)
        {
            if (c == '\0') return false;
            // 如果包含 AnyChar，直接匹配任何字符
            if (tokenType.HasFlag(TokenType.AnyChar))
                return true;

            // 检查其他标志
            if (tokenType.HasFlag(TokenType.Digit) && char.IsDigit(c))
                return true;

            if (tokenType.HasFlag(TokenType.Space) && char.IsWhiteSpace(c))
                return true;

            if (tokenType.HasFlag(TokenType.Symbol) && IsSymbol(c))
                return true;

            if (tokenType.HasFlag(TokenType.LetterOrText) && IsLetterOrText(c))
                return true;

            return false;
        }

        /// <summary>判断是否算“符号”：既不是字母数字、也不是空白、也不属于文字字符。</summary>
        private bool IsSymbol(char c)
        {
            // 符号：非字母、非数字、非空格、非文字字符
            return !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c) && !IsTextCharacter(c);
        }

        /// <summary>判断是否算“字母或文字”：字母（含中文）与 Unicode 文字类字符；数字和符号都不算。</summary>
        private bool IsLetterOrText(char c)
        {
            // 字母或文字：字母（包括中文）但不包括数字和符号
            return char.IsLetter(c) || IsTextCharacter(c);
        }

        /// <summary>用 UnicodeCategory 判断文字类字符（各类字母与 LetterNumber），让 &lt;Z&gt; 能覆盖中文等非 ASCII 文本。</summary>
        private bool IsTextCharacter(char c)
        {
            // 使用Unicode类别判断文字字符
            var category = CharUnicodeInfo.GetUnicodeCategory(c);

            return category == UnicodeCategory.UppercaseLetter ||
                   category == UnicodeCategory.LowercaseLetter ||
                   category == UnicodeCategory.TitlecaseLetter ||
                   category == UnicodeCategory.ModifierLetter ||
                   category == UnicodeCategory.OtherLetter ||
                   category == UnicodeCategory.LetterNumber;
        }

        /// <summary>调试用：输出原始查找串与解析后的查找 token 列表。</summary>
        public override string ToString()
        {
            return $"'{patternString}' [{string.Join(" | ", findTokens)}]";
        }
    }
}