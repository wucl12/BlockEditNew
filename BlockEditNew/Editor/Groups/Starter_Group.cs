/*
 * 文件：BlockEditNew/Editor/Groups/Starter_Group.cs
 * 职责：组编辑入口辅助——双击/命令的“选择与净化 + 选出要编辑的 GroupIndex”，以及修复损坏组表的 CleanGroups。
 * 全局位置：MouseClickWatcher.OnMouseDoubleClick 调用 StartGourpEdit_OnDoubleClick；后者挂到 RhinoApp.Idle 上延迟触发 GroupEditCommand.StartGroupEdit，再由 GroupEditCommand.RunCommand 调用 GetGroupIndex，成功后才 new GroupProcess(...).Init()。GroupToBlockCommand 也直接调用 CleanGroups。
 * 关键概念：Rhino 的组只是物体属性上的索引集合（ObjectAttributes.GroupList）；一个可编辑的组要求多个物体共享“唯一一个共同组”，因此这里对选中物体的组列表求交集，并清理单成员组与成员重复的组。
 * 注意事项：IfSelectedObjectsHasGroup 名为判断、实则会修改文档（把单物体组的物体移出所有组）；GetGroupIndex 用递归 + cleanGroup 消除多组歧义，递归时必须传 cleanGroup=false 否则可能死循环。
 */

using System;
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Commands.EditorCommands;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.UI;

namespace BlockEditNew.Editor.Groups
{
    /// <summary>
    /// 组编辑入口的静态辅助类：负责“双击进入组编辑”的事件调度、从选择集推导出要编辑的 <c>GroupIndex</c>，
    /// 以及修复组表（删除只有单个成员的组和成员集合重复的组）。
    /// </summary>
    /// <remarks>
    /// 无状态、纯静态；真正的编辑事务由 <c>GroupProcess</c> 承担，本类只产出 groupIndex 与组内物体。
    /// 这些方法会在鼠标回调、命令上下文和 Idle 事件三种时机下被调用；其中对组属性的修改通常落在命令的 Undo 记录范围之外。
    /// </remarks>
    static class Starter_Group
    {
        /// <summary>
        /// 处理“双击进入组编辑”的请求：设置项禁用时只打点统计并放弃；否则检查当前选择是否命中组，
        /// 命中则挂到 <c>RhinoApp.Idle</c> 上延迟一层再启动 <c>GroupEdit</c> 命令，并把 <paramref name="cancel"/> 置为 true
        /// 让调用方（MouseClickWatcher）吃掉这次双击。
        /// </summary>
        /// <param name="doc">目标文档，作为双击发生视图的 Document 传入。</param>
        /// <param name="cancel">true 表示调用方应设置 <c>e.Cancel</c>，阻止这次双击被 Rhino 继续处理。</param>
        /// <remarks>
        /// 为什么要延迟到 Idle：鼠标双击回调里不能直接 ExecuteCommand，必须等 Rhino 回到空闲状态；
        /// 事件处理器注册后第一件事就是把自己摘掉（一次性）。禁用设置的分支返回时 cancel 仍为 false。
        /// </remarks>
        public static void StartGourpEdit_OnDoubleClick(RhinoDoc doc, out bool cancel)
        {
            cancel = false;
            if (SettingsManager.Get(CustomSettings.Disable_GroupEdit_with_DoubleClick)) 
            {
                // 禁用双击打开组，可以使用Command打开
                Usage.Mark(UI.Elemets.ButtonType.DisabledGroup_DoubleClick);
                return; 
            }
            if (Command.InCommand()) return;

            bool clickedOnGroup = IfSelectedObjectsHasGroup(doc, out RhinoObject[] objs);
            if (clickedOnGroup)
            {
                void StartGroup(object obj,EventArgs args)
                {
                    RhinoApp.Idle -= StartGroup;
                    GroupEditCommand.StartGroupEdit(doc, objs);
                }
                cancel = true;
                RhinoApp.Idle += StartGroup;
                return;
            }
        }

        /// <summary>
        /// 判断当前选择集里是否至少有一个物体属于某个组，并通过 <paramref name="selectedObjs"/> 把选择集交给调用方复用。
        /// 特例：若只选中了“一个”带组物体，则不返回 true，而是提示用户无法打开单物体组。
        /// </summary>
        /// <returns>选择集中存在带组物体（且不是单物体特例）时为 true。</returns>
        /// <remarks>
        /// 重要副作用：单物体特例里会直接执行 RemoveFromAllGroups + CommitChanges，
        /// 也就是“双击查看”会静默改写该物体的组属性（此处不在命令上下文，可能没有 Undo 记录）。
        /// 方法名看起来像纯查询，实际会修改文档，调用前请留意。
        /// </remarks>
        public static bool IfSelectedObjectsHasGroup(RhinoDoc doc, out RhinoObject[] selectedObjs)
        {
            bool clickedGroup = false;
            selectedObjs = doc.Objects.GetSelectedObjects(true, false).ToArray();
            foreach (RhinoObject obj in selectedObjs)
            {
                if (obj.Attributes.GroupCount > 0)
                {
                    clickedGroup = true;
                    break;
                }
            }
            if(selectedObjs.Length==1 && clickedGroup)
            {
                var robj = selectedObjs[0];
                // 只有「该物体所在的每个组都只有它自己」才是真正的单成员组；
                // 原来用「只选中了一个物体」来判断，会把正常多成员组里的成员错误地移出组（2026-12-06 实测）。
                if(IsSingleMemberGroup(doc, robj))
                {
                    robj.Attributes.RemoveFromAllGroups();
                    robj.CommitChanges();
                    Dialogs.ShowMessage(Localize.CannotOpenAGroupWithSingleObject, Localize.Warning);
                    return false;
                }
            }
            return clickedGroup;
        }
        /// <summary>
        /// 判断物体所在的每个组是否都只有它自己（真正的单成员组）。只要有一个组还有别的成员，就返回 false。
        /// </summary>
        /// <remarks>只读：不修改文档。组索引失效或组表异常时按「不是单成员组」处理，宁可多给一次进入组的机会，也不静默拆组。</remarks>
        static bool IsSingleMemberGroup(RhinoDoc doc, RhinoObject obj)
        {
            int[] groups = obj.GetGroupList();
            if (groups == null || groups.Length == 0) return false;
            foreach (int groupIndex in groups)
            {
                RhinoObject[] members = doc.Groups.GroupMembers(groupIndex);
                if (members != null && members.Length > 1) return false;
            }
            return true;
        }

        /// <summary>
        /// 从选择集推导出“当前要编辑的组索引”。<paramref name="selectedObjects"/> 为 null 时依次尝试：
        /// 使用文档当前选择 → 否则弹窗让用户以 GroupSelect 方式拾取一整组物体。
        /// 然后对所有选中物体的组列表求交集：恰好一个组时返回它；交集为空表示没有共同的组；
        /// 多于一个组时若允许清理，则先 CleanGroups 再递归重算，否则弹窗拒绝。
        /// </summary>
        /// <param name="selectedObjects">调用方已知的选择集；传 null 表示让本方法自行获取。</param>
        /// <param name="cleanGroup">出现多个歧义组时是否允许先清理重复组；递归调用必须传 false，否则可能无限递归。</param>
        /// <returns>要编辑的组索引；无法确定时返回 -1（调用方 GroupEditCommand 据此返回 Result.Cancel）。</returns>
        /// <remarks>
        /// 副作用：可能弹出 GetObject 拾取界面、写命令行提示；cleanGroup 分支还会修改文档（CleanGroups 删组）。
        /// 函数内部把 selectedObjects 置空后再递归，是为了强制递归层重新从文档选择推导。
        /// </remarks>
        public static int GetGroupIndex(RhinoDoc doc, RhinoObject[] selectedObjects, bool cleanGroup)
        {
            if (selectedObjects == null)
            {
                if (IfSelectedObjectsHasGroup(doc, out RhinoObject[] objs))
                {
                    selectedObjects = objs;
                    goto Tag;
                }
                // 修复 直接运行 GroupEdit 命令，选择 Group 的一个物体时，会无法进入 Group 的 BUG
                Rhino.Input.Custom.GetObject getter = new Rhino.Input.Custom.GetObject();
                getter.GroupSelect = true;
                getter.SetCommandPrompt(Localize.SelectAGroup);
                getter.AcceptNothing(true);
                getter.GeometryFilter = ObjectType.AnyObject;
                getter.GetMultiple(1, -1);
                if (getter.CommandResult() != Result.Success || getter.ObjectCount < 1)
                {
                    RhinoApp.WriteLine(Localize.NoObjectSelected);
                    return -1;
                }
                selectedObjects = getter.Objects().Select(x => x.Object()).ToArray();
                getter.Dispose();
                
                goto Tag;
            }
        Tag:
            if (selectedObjects.Length == 0)
            {
                RhinoApp.WriteLine(Localize.NoObjectSelected);
                return -1;
            }
            HashSet<int> groups = new HashSet<int>();
            int count = 0;
            foreach (RhinoObject obj in selectedObjects)
            {
                int[] groupList = obj.GetGroupList();
                // 过滤掉不属于任何组的物体。注意：RhinoCommon 的 GetGroupList 对无组物体一般返回空数组（而非 null），
                // 空数组会参与下面的 IntersectWith，从而清空交集（即“有物体不在共同组里”）。
                if (groupList == null) continue;//物体不属于Group
                if (count++ == 0) groups.UnionWith(groupList);
                else
                {
                    groups.IntersectWith(groupList);
                }
            }
            // 置空是为了让 cleanGroup 分支递归时重新从文档选择推导，避免继续用这份可能已过时的数组。
            selectedObjects = null;
            if (groups.Count == 0)
            {
                //No Group Selected
                RhinoApp.WriteLine(Localize.NoGroupsOfSelectedObjects);
                return -1;
            }
            else if (groups.Count > 1)
            {
                if (cleanGroup)
                {
                    CleanGroups(doc);
                    return GetGroupIndex(doc, selectedObjects, false);// 不能为true，否则可能会无限循环
                }

                string message = Localize.CannotOpenDuplicatedGroupsForSameObjects;
                string title = Localize.Cancel;
                Dialogs.ShowMessage(message, title);
                return -1;
            }
            else
            {
                return groups.First();
            }
        }

        /// <summary>
        /// 修复损坏/冗余的组表：删除成员数只有 1 的组，以及“成员集合完全相同”的重复组，
        /// 使后续 <see cref="GetGroupIndex"/> 能靠“唯一共同组”可靠判断要编辑哪个组。
        /// </summary>
        /// <remarks>
        /// 副作用：直接修改文档的 GroupTable（删除组），本身不写 Undo；由 GroupToBlockCommand 在进入命令时先调用，
        /// 也由 GetGroupIndex 的 cleanGroup 分支调用。去重依据是成员 Guid 哈希的和，存在理论碰撞风险。
        /// </remarks>
        public static void CleanGroups(RhinoDoc doc)
        {
            RhinoApp.WriteLine(Localize.TryToRepairGroups);
            var groups = doc.Groups;
            HashSet<int> dups = new HashSet<int>();
            foreach (int index in groups.Select(x => x.Index).ToArray())
            {
                RhinoObject[] objs = groups.GroupMembers(index);
                if (objs == null || objs.Length <= 1)
                {
                    // 空/单成员组无法再编辑：删掉即可。objs 可能为 null，不能继续算哈希（否则 NRE）。
                    groups.Delete(index);
                    continue;
                }
                int hash = GuidsToHash(objs.Select(x => x.Id));
                if (dups.Contains(hash))
                {
                    groups.Delete(index);
                }
                else dups.Add(hash);
            }
        }

        /// <summary>
        /// 把一组物体 Guid 折算成与顺序无关的哈希值（各 Guid 哈希求和），供 <see cref="CleanGroups"/> 识别成员相同的重复组。
        /// </summary>
        /// <remarks>
        /// 求和方案对顺序不敏感（正是需要），但不同成员集合可能得到相同结果，属于低概率误判；
        /// 它只是重复检测的粗筛，不保证唯一性。
        /// </remarks>
        static int GuidsToHash(IEnumerable<Guid> ids)
        {
            int hash = 0;
            foreach (Guid id in ids)
            {
                hash += id.GetHashCode();
            }
            return hash;
        }
    }
}
