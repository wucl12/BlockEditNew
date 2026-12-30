/*
 * 文件：BlockEditNew/Editor/EditInfo/ObjInfo.cs
 * 职责：把“一个物体在每一编辑层上的状态”组织成内存结构 ObjInfo（ObjId + ObjInfo_Stack[]），并提供针对某一层的增删改查。
 * 全局位置：由 ObjInfoHelper.ReadObjInfo 从 BlockEditUserData 解析出来，EditInfoControl 读写后再经 WriteToData 写回；RecoverHelper 也读它来重建编辑栈。
 * 关键概念：InfoStack 的下标 == Process.StackIndex，这是唯一的对齐依据；每一格 ObjInfo_Stack 同时记录 InEditInfo、ProcessHash 与 EditType。
 * 注意事项：结构体按值传递但 InfoStack 是数组引用，RemoveBeyondIndex/RemoveFromIndex 会替换成新数组而不清空原数组；BelongToProcess 的 out 参数语义与命名相反，详见其注释。
 */
using System;
using System.Linq;
using BlockEditNew.Editor.Stacks;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// 单个物体在编辑栈上的完整记账快照。IsValid 要求既知道宿主 Id 又持有层数组；所有按层操作都按下标直接访问。
    /// </summary>
    /// <remarks>值类型，却持有可变的 ObjInfo_Stack[] 引用；写回 UserData 前务必确认 ObjId 仍等于当前物体 Id。</remarks>
    struct ObjInfo
    {
        /// <summary>记账对应的物体 Id；与宿主 RhinoObject.Id 不一致说明这是复制残留的数据。</summary>
        public Guid ObjId { get; }
        /// <summary>按 Process.StackIndex 排列的层记录；长度等于登记当时的编辑栈深度，深于当前层的部分需要靠裁剪移除。</summary>
        public ObjInfo_Stack[] InfoStack { get; set; }
        /// <summary>是否是一份可用的记账：必须有非空 ObjId 且 InfoStack 不为 null（空数组仍算有效）。</summary>
        public bool IsValid => ObjId != Guid.Empty && !(InfoStack is null);
        /// <summary>最深一层（数组末尾）的标志，用于判断该物体最近一次被哪个层处理；无层时返回 None。</summary>
        public InEditInfo LastEditInfo => InfoStack is null || InfoStack.Length == 0 ? InEditInfo.None : InfoStack[InfoStack.Length - 1].EditInfo;
        /// <summary>是否已无任何信息可留（无层，或所有层的 EditInfo 都是 None）；为 true 时应把整份 UserData 删除。</summary>
        public bool NeedPurge => InfoStack is null || InfoStack.Length == 0 || InfoStack.All(x => x.EditInfo == InEditInfo.None);
        /// <summary>用给定的物体 Id 与层数组构造快照；不校验两者是否匹配，由调用方保证 ObjId 正确。</summary>
        public ObjInfo(Guid objId, ObjInfo_Stack[] infoStack)
        {
            ObjId = objId;
            InfoStack = infoStack;
        }
        /// <summary>ObjId 是否等于给定物体的 Id；obj 为 null 时返回 false，用于识别“UserData 被复制到了别的物体”。</summary>
        public bool BelongToObj(RhinoObject obj)
        {
            return !(obj is null) && obj.Id == ObjId;
        }
        /// <summary>
        /// 判断本快照的第 process.StackIndex 层是否属于该 Process：下标在范围内且该格 ProcessHash 与 process.ProcessHash 相同才算 true。
        /// </summary>
        /// <remarks>out 参数 fromAnotherProcess 实际保存的是“同一 Process”，只在返回 true 时有意义；返回 false 时它必然为 false（无论下标越界还是哈希不符），调用方不要用它区分“父层”与“其它进程”。</remarks>
        public bool BelongToProcess(Process_Base process, out bool fromAnotherProcess)
        {
            fromAnotherProcess = false;
            if (process is null || InfoStack is null) return false;
            int processIndex = process.StackIndex;
            ushort processHash = process.ProcessHash;
            if(processIndex > -1 && processIndex < InfoStack.Length)
            {
                // 当前 Process 包含 EditInfo
                fromAnotherProcess = InfoStack[processIndex].ProcessHash == processHash;
                return fromAnotherProcess;
            }
            // 当前 Process 不包含 EditInfo
            return false;
        }
        /// <summary>
        /// 保留 0..processIndex 的层、删掉更深的部分；返回 true 表示确实发生裁剪，调用方需要 WriteToData 回写。
        /// </summary>
        /// <remarks>需要 InfoStack.Length &gt;= processIndex + 2 才动手（至少有一层多余数据）；processIndex&lt;0 或数组为 null 时返回 false 且不修改。</remarks>
        public bool RemoveBeyondIndex(int processIndex)
        {
            if (InfoStack is null || InfoStack.Length < processIndex + 2 || processIndex < 0)
            {
                // InfoStack.Length (2) < processIndex(1) + 2 = 3
                return false;
            }
            ObjInfo_Stack[] newStack = new ObjInfo_Stack[processIndex + 1];
            for (int i = 0; i < newStack.Length; i++)
            {
                newStack[i] = InfoStack[i];
            }
            InfoStack = newStack;
            return true;
        }
        /// <summary>
        /// 删除 processIndex 及其之后的所有层（与 RemoveBeyondIndex 相反：连第 processIndex 层一起去掉），用于清理当前 Process 自己的记账。
        /// </summary>
        /// <remarks>需要 InfoStack.Length &gt;= processIndex + 1 且 processIndex &gt;= 0，长度不足时返回 false；processIndex=0 会得到空数组。</remarks>
        public bool RemoveFromIndex(int processIndex)
        {
            if(InfoStack is null || InfoStack.Length < processIndex + 1 || processIndex < 0)
            {
                // InfoStack.Length (1) < processIndex(1) + 1 = 2
                return false;
            }
            ObjInfo_Stack[] newStack = new ObjInfo_Stack[processIndex];
            for (int i = 0; i < newStack.Length; i++)
            {
                newStack[i] = InfoStack[i];
            }
            InfoStack = newStack;
            return true;
        }
        /// <summary>覆盖式设置第 stackIndex 层的标志（直接替换，不与原值合并）；下标越界返回 false。</summary>
        /// <remarks>不校验 ProcessHash，也不做 null 检查——InfoStack 为 null 时会抛 NullReferenceException。</remarks>
        public bool SetEditInfo(int stackIndex, InEditInfo toSet)
        {
            if (stackIndex > -1 && stackIndex < InfoStack.Length)
            {
                InfoStack[stackIndex] = InfoStack[stackIndex].UpdateEditInfo(toSet);
                return true;
            }
            return false;
        }
        /// <summary>
        /// 把 toAppend 按位或进第 stackIndex 层的现有标志，并通过 out 返回合并后的值；下标越界时 appended=None 并返回 false。
        /// </summary>
        /// <remarks>不校验 ProcessHash，也不检查 InfoStack 是否为 null。</remarks>
        public bool AppendEditInfoToStack(int stackIndex, InEditInfo toAppend, out InEditInfo appended)
        {
            if (stackIndex > -1 && stackIndex < InfoStack.Length)
            {
                InEditInfo previous = InfoStack[stackIndex].EditInfo;
                InfoStack[stackIndex] = InfoStack[stackIndex].UpdateEditInfo(toAppend | previous);
                appended = InfoStack[stackIndex].EditInfo;
                return true;
            }
            appended = InEditInfo.None;
            return false;
        }

        /// <summary>按位清除第 stackIndex 层的 toRemove 标志；下标越界返回 false。</summary>
        /// <remarks>同样不做 null 与哈希校验；调用方 EditInfoControl.RemoveEditInfo 会先验证归属。</remarks>
        public bool RemoveEditInfo(int stackIndex, InEditInfo toRemove)
        {
            if (stackIndex > -1 && stackIndex < InfoStack.Length)
            {
                InEditInfo previous = InfoStack[stackIndex].EditInfo;
                InfoStack[stackIndex] = InfoStack[stackIndex].UpdateEditInfo(previous & ~toRemove);
                return true;
            }
            return false;
        }
        /// <summary>生成便于调试的多行文本：每层用递增的 ● 表示嵌套深度，并列出 ProcessType 与展开后的标志；无效时返回 "Invalid Info"。</summary>
        public override string ToString()
        {
            if (IsValid)
            {
                string ss = "";
                for (int i = 0; i < InfoStack.Length; i++)
                {
                    string info = InfoStack[i].EditInfo.ToString();
                    string tag = string.Join("", Enumerable.Repeat('●', i + 1));
                    ss += $"\n{tag} {InfoStack[i].ProcessType}\n  {info.Replace(", ", "\n  ")}";
                }
                return ss;
            }
            else
            {
                return "\nInvalid Info";
            }
        }

    }
}
