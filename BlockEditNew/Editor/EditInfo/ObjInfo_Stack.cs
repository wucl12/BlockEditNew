/*
 * 文件：BlockEditNew/Editor/EditInfo/ObjInfo_Stack.cs
 * 职责：表示“某物体在某一编辑层上的一格记账”——该层的 InEditInfo 标志，以及该层所属 Process 的短哈希与编辑类型。
 * 全局位置：是 ObjInfo.InfoStack 的元素；由 ObjInfoHelper 从持久化数组解出并写回；RecoverHelper 靠 ProcessType 判断该层是块还是组，从而重建对应进程。
 * 关键概念：readonly struct，值语义；数组下标即 Process.StackIndex。
 * 注意事项：ProcessType 的低 2 位属于持久化格式，EditType 只允许 0/1/2；Unset 只是全零占位，不代表“已初始化”。
 */
using BlockEditNew.Editor.Types;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// 编辑栈中的一格：InEditInfo（本层对该物体做了什么）+ ProcessHash（这一格属于哪次编辑）+ ProcessType（块还是组），后两者用于校验归属并支撑崩溃恢复。
    /// </summary>
    /// <remarks>不可变值类型；要改标志请用 UpdateEditInfo 生成新实例，不要原地修改（属性只读）。</remarks>
    readonly struct ObjInfo_Stack
    {
        /// <summary>本层对该物体置位的 InEditInfo 标志组合。</summary>
        public InEditInfo EditInfo { get; }
        /// <summary>写入这一格时所属 Process 的 ProcessHash；与当前 Process 不一致说明这格来自另一次编辑。</summary>
        public ushort ProcessHash { get; }
        /// <summary>这一格所属的编辑类型（BlockEdit / GroupEdit），恢复逻辑据此重建进程；None 表示空占位。</summary>
        public EditType ProcessType { get; }
        /// <summary>三个字段是否全为默认值（哈希 0、类型 None、标志 None）；全零只应出现在占位格上。</summary>
        public bool IsUnset => ProcessHash is 0 && ProcessType is EditType.None && EditInfo is InEditInfo.None;
        /// <summary>用标志、哈希与编辑类型构造一格记账。</summary>
        public ObjInfo_Stack(InEditInfo editInfo, ushort processHash, EditType processType)
        {
            EditInfo = editInfo;
            ProcessHash = processHash;
            ProcessType = processType;
        }
        /// <summary>全零占位实例，用于填充还没轮到当前层的下标。</summary>
        public static ObjInfo_Stack Unset => new ObjInfo_Stack();
        /// <summary>返回一份只替换 EditInfo、保留 ProcessHash/ProcessType 的新实例（值语义，不修改原值）。</summary>
        public ObjInfo_Stack UpdateEditInfo(InEditInfo newInfo)
        {
            return new ObjInfo_Stack(newInfo, ProcessHash, ProcessType);
        }
    }
}
