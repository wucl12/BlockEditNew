/*
 * 文件：BlockEditNew/Editor/Groups/GroupHelper/EditInfoControl_Group.cs
 * 职责：Group 编辑事务专用的物体记账入口，在 GroupProcess 的每个编辑层上创建/读取 ObjInfo。
 * 全局位置：由 GroupProcess 构造函数 new 出来并挂在 Process_Base.EditInfo 上；上游是 ProcessObjectsControl.ScanObjects/RecObject 与 ObjectWatcher 的增删事件，下游是 ObjInfo/BlockEditUserData 的序列化。
 * 关键概念：与基类 EditInfoControl 的唯一差别是 CreateNestedNewAdded —— Group 内新增物体在本层记为 NewAdded，并向父层穿透（penetrateStack: true）。
 * 注意事项：ObjInfo 位标志会随模型文件的 UserData 持久化，含义不可改；本类只做记账，不直接改动文档对象。
 */
using System;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;

namespace BlockEditNew.Editor.Groups.GroupHelper
{
    /// <summary>
    /// Group 编辑事务的记账入口：大部分逻辑继承自 EditInfoControl，只覆写「嵌套新增」的标记方式。
    /// </summary>
    /// <remarks>与 Block 版的差别在于 Group 的 EditInfo 是穿透父子层的，故新增物体要一并写进父层。</remarks>
    class EditInfoControl_Group : EditInfoControl
    {
        /// <summary>把记账入口绑定到所属的 GroupProcess，基类会据此推导 StackIndex、ProcessHash 与父层链。</summary>
        public EditInfoControl_Group(GroupProcess owner) : base(owner)
        {
        }
        /// <summary>
        /// 为组内新出现的物体创建 ObjInfo：本层标 NewAdded，并借助 penetrateStack 把该标记写进所有祖先层。
        /// </summary>
        /// <remarks>调用时机：ObjectWatcher 捕获 Add 事件或剪贴板粘贴时；返回的 ObjInfo 由调用方写回 BlockEditUserData。</remarks>
        public override ObjInfo CreateNestedNewAdded(Guid id)
        {
            return CreateInfo(id, InEditInfo.NewAdded, true);
        }
    }
}
