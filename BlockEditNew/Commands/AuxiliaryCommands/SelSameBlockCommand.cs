/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/SelSameBlockCommand.cs
 * 职责：实现“选择同图块”：记住当前所选图块引用的 InstanceDefinition，再让 Rhino 选中文档中引用同一定义的所有实例。
 * 全局位置：独立辅助命令 SelSameBlocks，由命令行或菜单按钮触发；继承 SelCommand，
 *           由 Rhino 在选择流程中先 RunCommand 收集条件、再对每个候选物体调用 SelFilter。
 * 关键概念：indexes 保存本轮选中的定义索引集合；SelFilter 只对 InstanceObject 生效。
 * 注意事项：indexes 是实例字段且每次 RunCommand 开头清空，非线程安全；
 *           若执行时没有选中任何图块，indexes 为空，SelFilter 一律返回 false（即不选中任何物体）。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.AuxiliaryCommands
{

    /// <summary>
    /// Rhino 命令 "SelSameBlocks"：把当前所选图块实例所引用的定义记录下来，
    /// 由基类 SelCommand 在随后的遍历中选中所有引用同一定义的实例。
    /// </summary>
    public class SelSameBlockCommand : SelCommand
    {
        /// <summary>命令单例，由构造函数写入。</summary>
        static SelSameBlockCommand _instance;
        /// <summary>
        /// 保存当前命令对象到静态字段 _instance。
        /// </summary>
        public SelSameBlockCommand()
        {
            _instance = this;
        }
        public override Guid Id => new Guid("ebdd28e7-1080-44b3-a80b-d01504791298");
        /// <summary>命令单例，需在命令执行前由 Rhino 实例化。</summary>
        public static SelSameBlockCommand Instance
        {
            get { return _instance; }
        }

        /// <summary>
        /// 命令英文名 "SelSameBlocks"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName
        {
            get { return "SelSameBlocks"; }
        }

        /// <summary>
        /// 本轮需要匹配的 InstanceDefinition.Index 集合，由 RunCommand 填充、SelFilter 读取。
        /// </summary>
        readonly HashSet<int> indexes = new HashSet<int>();
        /// <summary>
        /// 命令入口：清空上次结果，遍历当前选中物体，收集其中图块实例的定义索引；
        /// 真正的选择由基类随后调用的 SelFilter 完成。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.SelSameBlockCommand);
            indexes.Clear();
            foreach (RhinoObject obj in doc.Objects.GetSelectedObjects(false, false))
            {
                if (obj is InstanceObject instance)
                {
                    indexes.Add(instance.InstanceDefinition.Index);
                }
            }
            return Result.Success;
        }
        /// <summary>
        /// SelCommand 的选择过滤器：仅让引用了 RunCommand 阶段记录过的定义的图块实例通过。
        /// </summary>
        protected override bool SelFilter(RhinoObject rhObj)
        {
            return rhObj is InstanceObject instance && indexes.Contains(instance.InstanceDefinition.Index);
        }


    }
}
