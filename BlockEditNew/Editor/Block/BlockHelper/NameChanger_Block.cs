/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/NameChanger_Block.cs
 * 职责：为 Block 编辑实现 NameChanger_Base 的三个钩子：取显示名、弹框输入新名并校验重名、保存时把新名写入图块定义。
 * 全局位置：BlockProcess 构造时创建并挂到 NameHelper；改名按钮走 NameChanger_Base.PerformChangeName 调用 GetNewName，保存时 BlockProcess.PerformSave 调用 SaveName 进而调用 SaveNameChange；预览框用 CurrentPreviewName 显示暂存的新名。
 * 关键概念：显示名取 InstanceInfo.DefinitionName（进入编辑时的定义名快照）；新名先暂存在基类 NewName，直到保存才真正改动定义。
 * 注意事项：GetNewName 中判断“名字没变”的分支比较的是刚被置空的 newName 而不是 inputName，实际永远不会进入，导致“输入原名”会被当成重名报错；改名只在保存时提交，取消编辑即丢弃，所以不要在这里直接修改定义。
 */
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Helper;
using Rhino;
using Rhino.UI;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// Block 编辑的改名策略：名字属于 InstanceDefinition，改的是定义名而不是实例名。
    /// </summary>
    /// <remarks>
    /// 与 NameChanger_Base 分工：本类只负责取老名、问新名、落盘；暂存、预览显示与 Undo 都在基类。
    /// </remarks>
    class NameChanger_Block : NameChanger_Base
    {
        readonly BlockProcess m_Owner;
        /// <summary>当前显示名：进入编辑时快照的定义名，编辑期间不随定义变化。</summary>
        public override string Name => m_Owner.InstanceInfo.DefinitionName;
        /// <summary>
        /// 绑定 BlockProcess，用于取定义名、查重与落盘。
        /// </summary>
        public NameChanger_Block(BlockProcess owner) : base(owner)
        {
            m_Owner = owner;
        }
        /// <summary>
        /// 弹出输入框询问新的图块定义名；若该名字已被其它定义占用则提示错误并返回 false。
        /// 返回 true 且 newName 为 null 表示用户没有产生有效新名（基类据此判定不改名）。
        /// </summary>
        /// <param name="newName">输出新名；不合法或未改名时为 null。</param>
        /// <remarks>
        /// 只做校验，不改定义；真正的改名发生在 SaveNameChange。注意“新名等于原名”的比较写错了变量，实际会落到重名校验分支。
        /// </remarks>
        protected override bool GetNewName(out string newName)
        {
            newName = null;
            bool re = Dialogs.ShowEditBox(Localize.InputNewName, Localize.ChangeBlockName, Name, false, out string inputName);
            if (!re) return false;
            if(newName == Name)
            {
                newName = null;
                return true;
            }
            if (m_Owner.Doc.InstanceDefinitions.Find(inputName) != null)
            {
                Dialogs.ShowMessage(Localize.CannotUseExistedBlockName, Localize.Error);
                return false;
            }
            newName = inputName;
            RhinoApp.WriteLine(Localize.ChangeBlockName);
            return true;
        }
        /// <summary>
        /// 在保存阶段把新名字写入图块定义（保留原描述），成功返回 true。
        /// </summary>
        /// <param name="newName">已通过重名校验的新名字。</param>
        protected override bool SaveNameChange(string newName)
        {
            int definitionIndex = m_Owner.InstanceInfo.DefinitionIndex;
            return m_Owner.Doc.InstanceDefinitions.Modify(definitionIndex, newName, m_Owner.Doc.InstanceDefinitions[definitionIndex].Description, true);
        }
    }
}
