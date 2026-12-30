/*
 * 文件：BlockEditNew/Editor/EditorHelper/NameChanger_Base.cs
 * 职责：编辑期改名的公共骨架——取得新名称、暂存、生成预览文本，并在保存阶段提交。
 * 全局位置：Process_Base.NameHelper 持有（NameChanger_Block / NameChanger_Group 派生）；BlockChangeNameCommand.RunCommand 调用 PerformChangeName，BlockProcess/GroupProcess 的 PerformSave 调用 SaveName。位于「编辑中操作」与「保存」之间。
 * 关键概念：NewName 是未提交的重命名（null/空表示未改），Name 由派生类提供当前真实名称；CurrentPreviewName 供视口预览框显示；自定义 Undo 事件把 NewName 还原为旧标签。
 * 注意事项：文档已在录制 Undo（UndoRecordingIsActive）时不再嵌套开启记录，否则 Rhino 的 Undo 栈会失衡；NewName 只活在编辑事务内，未保存即退出会丢失。
 */
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 编辑态改名的抽象基类：负责取名、暂存、预览裁剪与保存提交，具体名称读写由派生类实现。
    /// </summary>
    /// <remarks>Block 与 Group 共享此流程；本类不改文档，仅在 SaveName 时调用派生类的 SaveNameChange。</remarks>
    abstract class NameChanger_Base
    {
        /// <summary>所属编辑事务，Undo 名称与保存目标都来自它。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public NameChanger_Base(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>当前真实名称（图块定义名或组名），由派生类提供。</summary>
        public abstract string Name { get; }
        /// <summary>本次编辑中暂存的新名称；null/空表示尚未改名。</summary>
        public string NewName { get; private set; }
        /// <summary>是否存在待提交的新名称。</summary>
        public bool HasNewName => !string.IsNullOrEmpty(NewName);

        /// <summary>
        /// 给视口预览框使用的显示文本：有新名称时优先显示新名称，否则显示原名。
        /// trim 为 true 时超长文本折叠成「前5 ... 后5」，为 false 时每 14 字符换行。
        /// </summary>
        public string CurrentPreviewName(bool trim)
        {
            if (trim)
                return HasNewName ? Trim(NewName) : Trim(Name);
            else
                return HasNewName ? Wrap(NewName) : Wrap(Name);
        }
        /// <summary>长名称按每 14 个字符插入换行，供多行预览框显示；14 字符以内原样返回。</summary>
        static string Wrap(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= 14)
                return text;

            StringBuilder result = new StringBuilder();
            int charCount = 0;

            foreach (char c in text)
            {
                result.Append(c);
                charCount++;

                // 每14个字符后换行（除了最后一批）
                if (charCount % 14 == 0 && charCount < text.Length)
                {
                    result.Append("\n");
                }
            }

            return result.ToString();
        }
        /// <summary>超过 14 字符的名称截成「前5 ... 后5」，用于紧凑显示。</summary>
        static string Trim(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.Length > 14)
            {
                return text.Substring(0, 5) + " ... " + text.Substring(text.Length - 5, 5);
            }
            return text;
        }
        /// <summary>派生类实现：弹窗或按编辑类型取得新名称；返回 false 表示用户取消。</summary>
        protected abstract bool GetNewName(out string newName);
        /// <summary>
        /// 改名命令入口：取得新名称后暂存到 NewName，并在需要时登记自定义 Undo（撤销时还原旧名称）。
        /// </summary>
        /// <returns>取得并接受了非空新名称时为 true。</returns>
        /// <remarks>副作用：可能打开 Undo 记录、注册 Undo 事件；不在此时修改文档，真正改名推迟到 SaveName。</remarks>
        public bool PerformChangeName()
        {
            if (GetNewName(out string newName))
            {
                if (!m_Owner.Doc.UndoRecordingIsActive)
                {
                    using (new UndoHelper.RecordUndoGeneral($"Rename '{m_Owner.DebugName}'", m_Owner.Doc))
                    {
                        m_Owner.Doc.AddCustomUndoEvent($"Rename '{m_Owner.DebugName}'", Undo, NewName);
                    }
                }
                NewName = newName;
                return !string.IsNullOrEmpty(newName);
            }
            return false;
        }
        /// <summary>自定义 Undo 回调：把 NewName 还原为记录中的旧标签，刷新菜单布局并清空 Redo。</summary>
        void Undo(object sender, CustomUndoEventArgs args)
        {
            NewName = args.Tag?.ToString();
            InEditUI.Instance.Buttons.Painter.ExpireLayout();
            m_Owner.Doc.ClearRedoRecords();
        }
        /// <summary>
        /// Change Name if has new Name
        /// </summary>
        /// <summary>
        /// 保存阶段提交改名：仅当存在新名称且与当前名称不同时调用派生类 SaveNameChange，成功后清空暂存。
        /// </summary>
        /// <remarks>由 BlockProcess/GroupProcess 的 PerformSave 调用；失败时保留 NewName 以便下次保存重试。</remarks>
        public void SaveName()
        {
            if (HasNewName && NewName != Name)
            {
                if (SaveNameChange(NewName))
                {
                    NewName = null;
                }
            }
        }
        /// <summary>
        /// Called in save undo
        /// </summary>
        /// <summary>派生类实现的实际写入：把新名称写进图块定义或组，并处理同名冲突等副作用。</summary>
        protected abstract bool SaveNameChange(string newName);
    }
}
