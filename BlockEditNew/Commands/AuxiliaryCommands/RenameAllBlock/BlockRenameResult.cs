/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/BlockRenameResult.cs
 * 职责：描述一条已确认的图块重命名指令（旧名 -> 新名）。
 * 全局位置：由 RenameAllBlockForm.Preview 产出并显示预览，用户点“替换”后经 PerformBlockRenameCommand.Instance.Results 传给隐藏命令 PerformBlockRenameCommand 真正执行。
 * 关键概念：From 是当前 InstanceDefinitions 中存在的定义名，To 是目标名；两者都不含 < 或 >（Rhino 图块名不允许）。
 * 注意事项：它只是数据载体，不做校验、不保证 To 不与现有定义重名，去重由 RenameAllBlockForm.Preview 负责。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 一条重命名记录：把名为 <see cref="From"/> 的图块定义改名为 <see cref="To"/>。
    /// 是预览界面与执行命令之间唯一的数据契约。
    /// </summary>
    readonly struct BlockRenameResult
    {
        /// <summary>重命名前的 InstanceDefinition 名称，执行端用它来定位定义。</summary>
        public string From { get; }
        /// <summary>重命名后的目标名称。</summary>
        public string To { get; }
        /// <summary>构造一条 From -> To 的重命名记录；名字非空由预览阶段保证。</summary>
        public BlockRenameResult(string from, string to)
        {
            From = from;
            To = to;
        }
        /// <summary>以 “'旧'  =>  '新'” 形式输出，供预览与排查问题使用。</summary>
        public override string ToString()
        {
            return $"'{From}'  =>  '{To}'";
        }
    }
}
