/*
 * 文件：BlockEditNew/Commands/EditorCommands/GroupEditCommand.cs
 * 职责：进入组编辑的命令入口，同时对外提供静态方法 StartGroupEdit 供双击流程复用。
 * 全局位置：Starter_Group.StartGourpEdit_OnDoubleClick 在 RhinoApp.Idle 回调里调用 StartGroupEdit -> RhinoApp.ExecuteCommand(EnglishName)，命令再经 Starter_Group.GetGroupIndex 确定要编辑的组、new GroupProcess(doc, index, members, space).Init() 入栈，是「进入编辑」的组分支起点。
 * 关键概念：m_SelectedObjects（挂在命令单例上的临时选中集，双击流程借它传参）、Command.InCommand() 防重入、GroupProcess、ActiveSpace（取组内第一个物体的 Attributes.Space）。
 * 注意事项：选中物体通过单例字段隐式传递，是脆弱设计——命令被其它途径调用时该字段为 null，会退化为交互式选择；GetGroupIndex 返回 -1 时命令返回 Cancel（不报错）；groupObjects[0] 假定组内至少有一个成员。
 */
using System;
using BlockEditNew.Editor.Groups;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.EditorCommands
{
    /// <summary>
    /// 组编辑命令，既可作为普通命令由用户运行，也可由双击流程通过 StartGroupEdit 传入已选物体后触发。
    /// </summary>
    /// <remarks>
    /// 与 BlockEditNewCommand 对应：一个负责图块编辑，一个负责组编辑，二者都通过 ProcessStack 维护可嵌套的编辑事务。
    /// </remarks>
    [CommandStyle(Style.NotUndoable)]
    public class GroupEditCommand : Command
    {
        /// <summary>
        /// 构造时登记为单例；StartGroupEdit 依赖该单例暂存选中物体。
        /// </summary>
        public GroupEditCommand()
        {
            Instance = this;
        }
        /// <summary>
        /// 双击流程与命令之间传递选中物体的临时字段：StartGroupEdit 赋值，RunCommand 读完立即置 null（不长期持有文档物体）。
        /// </summary>
        RhinoObject[] m_SelectedObjects;
        /// <summary>
        /// 供双击流程调用的静态入口：把选中物体暂存到单例上，再按命令名执行 GroupEdit 命令。
        /// </summary>
        /// <remarks>
        /// 副作用：写静态单例的 m_SelectedObjects；已在其它命令中运行时直接返回，避免嵌套执行。
        /// </remarks>
        public static void StartGroupEdit(RhinoDoc doc, RhinoObject[] selectedObjects)
        {
            if (InCommand()) return;
            Instance.m_SelectedObjects = selectedObjects;
            RhinoApp.ExecuteCommand(doc, Instance.EnglishName);
        }

        /// <summary>
        /// 命令入口：解析出待编辑的组索引，取组成员并创建 GroupProcess 进入编辑。
        /// </summary>
        /// <remarks>
        /// 副作用：会清理重复组（GetGroupIndex 的 cleanGroup）、解组并登记物体记账、挂接 InEditUI 预览并写入 Undo 记录（均由 GroupProcess.Init 完成）。
        /// 组索引为 -1（无选中/多义/用户取消）时返回 Result.Cancel，不进入编辑。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            int groupIndex = Starter_Group.GetGroupIndex(doc, m_SelectedObjects, cleanGroup: true);
            m_SelectedObjects = null;

            if (groupIndex == -1) return Result.Cancel;
            var groupObjects = doc.Groups.GroupMembers(groupIndex);

            GroupProcess groupProcess = new GroupProcess(doc, groupIndex, groupObjects, groupObjects[0].Attributes.Space);
            // Init 失败时它已经自行回滚并出栈；命令返回 Failure，避免命令行显示“完成”而实际没进入编辑。
            return groupProcess.Init() ? Result.Success : Result.Failure;
        }

        /// <summary>
        /// 命令的外部名称，StartGroupEdit 与用户宏都按它调用，属外部契约，不得修改。
        /// </summary>
        public override string EnglishName => "GroupEdit";
        /// <summary>
        /// 命令单例，Rhino 加载命令时构造并赋值，也是 m_SelectedObjects 的载体。
        /// </summary>
        public static GroupEditCommand Instance { get; private set; }
        /// <summary>
        /// 命令 GUID，Rhino 识别命令的持久化契约，任何情况下都不得改动。
        /// </summary>
        public override Guid Id => new Guid("08a01a76-cfe3-4efc-83f1-8af18f5ff2d8");
    }
}
