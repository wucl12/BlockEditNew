/*
 * 文件：BlockEditNew/Commands/OrangePetals/RandomSelect.cs
 * 职责：在当前已选中的物体中，按给定比例随机保留或随机取消一部分选择。
 * 全局位置：OrangePetals 独立选择工具，与编辑事务无关；由按钮或命令 RandomSelect 触发，只改变文档选择状态，不修改几何。
 * 关键概念：percentage 表示最终希望被选中的比例（0..1），通过 Command.Settings 记忆上次值；用 HashSet 抽样保证索引不重复。
 * 注意事项：选项名 ScaleFactor 实际是比例而非缩放因子；物体数为 0，或四舍五入后的目标数量等于物体数/为 0 时直接返回 Nothing。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// RandomSelect 命令实现；按比例随机缩减或补充选择集，常用于抽样检查。
    /// </summary>
    public class RandomSelect : Command
    {
        /// <summary>命令单例的静态后备字段，由构造函数赋值。</summary>
        static RandomSelect _instance;
        /// <summary>构造时记录命令单例。</summary>
        public RandomSelect()
        {
            _instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("07fe35af-9ed5-4d42-a409-8ea58b229080");
        /// <summary>当前命令实例（只读访问器）。</summary>
        public static RandomSelect Instance
        {
            get { return _instance; }
        }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName
        {
            get { return "RandomSelect"; }
        }
        /// <summary>
        /// 从命令级 Settings 读取上次比例，用 GetOption 循环让用户调整 ScaleFactor（实际为 0..1 的比例），确认后对当前选中物体按该比例随机保留/取消选择，并把比例写回 Settings。
        /// </summary>
        /// <remarks>
        /// 副作用：改变文档选择状态（Select(false)）、写入命令 Settings。没有选中物体时打印提示；目标数量等于物体数或为 0 时不改动并返回 Nothing。随机数用无参 Random，结果不可复现。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.RandomSelect);
            double percentage = base.Settings.GetDouble("percentage", 0.5);
            doc.Views.Redraw();
            OptionDouble optionPercentage = new OptionDouble(percentage, 0, 1);
            GetOption gp = new GetOption();
            gp.SetCommandPrompt("Random Select Option");
            gp.AcceptNothing(true);
            for (; ; )
            {
                gp.ClearCommandOptions();
                int percentageFactor = gp.AddOptionDouble("ScaleFactor", ref optionPercentage);
                GetResult res = gp.Get();
                if (res == GetResult.Option)
                {
                    CommandLineOption option = gp.Option();
                    if (option != null)
                    {
                        if (option.Index == percentageFactor)
                        {
                            percentage = optionPercentage.CurrentValue;
                        }
                        doc.Views.Redraw();
                    }
                    continue;
                }
                if (res != GetResult.Nothing)
                    return Result.Cancel;
                break;
            }
            base.Settings.SetDouble("percentage", percentage);
            optionPercentage.Dispose();
            RhinoObject[] selectedObjects = doc.Objects.GetSelectedObjects(true, true).ToArray();
            int count = selectedObjects.Length;
            if (count == 0)
            {
                RhinoApp.WriteLine("No Rhino Object Selected");
                return Result.Nothing;
            }
            int count2 = (int)(count * percentage);
            if (count2 == count || count2 == 0) return Result.Nothing;
            Random random = new Random();
            if (percentage < 0.5)
            {
                //Select
                HashSet<int> indexes = new HashSet<int>();
                while (indexes.Count < count2)
                {
                    int index = random.Next(count);
                    if (!indexes.Contains(index)) indexes.Add(index);
                }
                for (int i = 0; i < selectedObjects.Length; i++)
                {
                    if (!indexes.Contains(i)) selectedObjects[i].Select(false);
                }
            }
            else
            {
                //Deselect
                count2 = count - count2;
                HashSet<int> indexes = new HashSet<int>();
                while (indexes.Count < count2)
                {
                    int index = random.Next(count);
                    if (!indexes.Contains(index)) indexes.Add(index);
                }
                for (int i = 0; i < selectedObjects.Length; i++)
                {
                    if (indexes.Contains(i)) selectedObjects[i].Select(false);
                }
            }
            return Result.Success;
        }
    }
}
