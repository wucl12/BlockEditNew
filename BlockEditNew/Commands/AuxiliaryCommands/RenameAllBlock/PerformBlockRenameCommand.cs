/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PerformBlockRenameCommand.cs
 * 职责：真正执行批量重命名的隐藏命令，把预览时确认的“旧名 -> 新名”清单逐条写回 InstanceDefinitions。
 * 全局位置：上游 RenameAllBlockCommand -> RenameAllBlockForm.Preview 产清单，RenameAllBlockForm.OnReplaceButtonClicked 把清单塞进 Instance.Results 后触发本命令，是本功能的执行末端。
 * 关键概念：Results 是“表单 -> 命令”的跨命令数据通道（静态单例 + 实例属性）；From/To 必须来自预览时的同一文档快照。
 * 注意事项：EnglishName “PerformBlockRename” 与 GUID 是外部契约，不得修改；命令标为 Hidden，用户不应直接运行；Results 执行后不清空。
 */
using System;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// 批量重命名的执行端：读取 <see cref="Results"/>，在文档的 InstanceDefinitionTable 中按旧名查找并改名。
    /// 之所以独立成一个 Hidden 命令，是因为修改实例定义表需要在 Rhino 命令上下文中进行（便于 Undo 归组），
    /// 而 RenameAllBlockForm 是 Eto 无模态窗口，不能直接执行。
    /// </summary>
    /// <remarks>
    /// 单例由 Rhino 在插件加载时通过反射构造，构造函数把 <see cref="Instance"/> 指向自己；
    /// 表单依赖这个静态引用注入数据，再以 EnglishName 触发命令，因此调用顺序不能颠倒。
    /// 执行完不会清空 <see cref="Results"/>，旧清单会一直留到下次覆盖。
    /// </remarks>
    [CommandStyle(Style.Hidden | Style.DoNotRepeat)]
    public class PerformBlockRenameCommand : Command
    {
        /// <summary>Rhino 构造的命令单例引用；RenameAllBlockForm 借此在 ExecuteCommand 之前注入 <see cref="Results"/>。</summary>
        public static PerformBlockRenameCommand Instance { get; private set; }
        /// <summary>由 Rhino 在插件加载时调用，登记 <see cref="Instance"/>；不要把它当普通类型自由 new，重复构造会覆盖静态引用。</summary>
        public PerformBlockRenameCommand() 
        {
            Instance = this;
        }
        /// <summary>待执行的重命名清单，由表单在运行命令前赋值；空数组表示无事可做（命令直接返回 Nothing）。</summary>
        internal BlockRenameResult[] Results { get; set; } = Array.Empty<BlockRenameResult>();
        /// <summary>Rhino 命令 GUID；属于用户宏与按钮追踪的外部契约，任何情况下都不得变更。</summary>
        public override Guid Id => new Guid("68155d2f-7181-40de-b8cf-705f3f92c86f");
        /// <summary>命令英文名，表单用字符串 “PerformBlockRename” 触发；改名会同时破坏既有宏与调用方。</summary>
        public override string EnglishName => "PerformBlockRename";
        /// <summary>
        /// 遍历 <see cref="Results"/>，用旧名定位实例定义并改名为新名，最后向命令行报告成功条数。
        /// </summary>
        /// <remarks>
        /// 副作用：直接修改文档的 InstanceDefinitionTable；Modify 传 quiet=true 会压掉 Rhino 自身的重名/失败提示。
        /// 定义找不到或改名失败时静默跳过，因此实际改名数可能小于 Results.Length，但返回值恒为 Success。
        /// 只有真正有清单时才 Usage.Mark(RenameBlockPerformCommand)，空结果不计数。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            if(Results.Length == 0)
            {
                RhinoApp.WriteLine("No block to rename.");
                return Result.Nothing;
            }

            Usage.Mark(UI.Elemets.ButtonType.RenameBlockPerformCommand);
            int count = 0;
            foreach (var result in Results)
            {
                var def = doc.InstanceDefinitions.Find(result.From);
                if (def != null && doc.InstanceDefinitions.Modify(def.Index, result.To, def.Description, true)) count++;
                    
            }
            RhinoApp.WriteLine($"Renamed {count} blocks");
            return Result.Success;
        }
    }
}
