/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/NameChanger_Group.cs
 * 职责：组编辑的改名实现——弹出输入框、校验新组名，并把改名落到 Rhino 文档的 Group 上。
 * 全局位置：GroupProcess 构造时挂在 Process_Base.NameHelper；BlockChangeNameCommand 调用 NameChanger_Base.PerformChangeName 触发本文件的 GetNewName，保存时 GroupProcess.PerformSave 再调用 SaveNameChange。
 * 关键概念：改名先记在 NameChanger_Base.NewName（预览与按钮立即显示新名），真正写入文档推迟到 Save；SaveNameChange 依赖 GroupInfo.GroupIndex 定位组。
 * 注意事项：改名只在保存阶段生效，取消/撤销要回到旧名；GetNewName 中变量用法可疑（见方法 remarks），修改前请先确认行为。
 */
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Helper;
using Rhino;
using Rhino.UI;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// 组改名策略：负责与用户交互取新名、做重名校验，并在保存时调用 Rhino 的 ChangeGroupName。
    /// </summary>
    /// <remarks>真正的写文档动作在 SaveNameChange 中，保证「保存才生效」的编辑事务语义。</remarks>
    class NameChanger_Group : NameChanger_Base
    {
        /// <summary>所属的组编辑事务，用于取当前组名、组索引与文档对象。</summary>
        readonly GroupProcess m_Owner;
        /// <summary>当前组的显示名，供改名对话框预填以及 NameChanger_Base 的预览逻辑使用。</summary>
        public override string Name => m_Owner.GroupInfo.GroupName;
        /// <summary>绑定所属的 GroupProcess；构造函数体只保存引用。</summary>
        public NameChanger_Group(GroupProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 弹出 EditBox 让用户输入新组名，做空输入与重名检查；返回 false 表示放弃本次改名。
        /// </summary>
        /// <remarks>
        /// 这里只把结果交给基类缓存在 NewName，不写文档。
        /// 可疑点：与 Name 的比较以及 FindName 的查重使用的是 out 参数 newName（进入方法后一直为 null），而对话框输出在局部变量 newname 中，疑似笔误，导致「未改名」判断与重名拦截可能不生效。
        /// </remarks>
        protected override bool GetNewName(out string newName)
        {
            newName = null;
            bool re = Dialogs.ShowEditBox(Localize.InputNewName, Localize.ChangeGroupName, Name, false, out string newname);
            if (!re) return false;
            if (newName == Name)
            {
                newName = null;
                return true;
            }
            if (m_Owner.Doc.Groups.FindName(newName) != null)
            {
                Dialogs.ShowMessage(Localize.CannotUseExistedGroupName, Localize.Error);
                return false;
            }
            newName = newname;
            RhinoApp.WriteLine(Localize.ChangeGroupName);
            return true;
        }
        /// <summary>把缓存的新名字写进 Rhino 文档中该 Group 的索引位置，是本次改名唯一的持久化副作用。</summary>
        protected override bool SaveNameChange(string newName)
        {
            return m_Owner.Doc.Groups.ChangeGroupName(m_Owner.GroupInfo.GroupIndex, newName);
        }
    }
}
