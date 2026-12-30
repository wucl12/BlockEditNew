/*
 * 文件：BlockEditNew/Editor/Types/EditType.cs
 * 职责：定义编辑器支持的编辑事务类型（None / 图块 / 组）。
 * 全局位置：Process_Base 构造时接收该值（ProcessType）；ProcessStack、ObjInfo_Stack、RecoverHelper 都靠它区分层级是块还是组，并据此选择 BlockProcess 或 GroupProcess。
 * 关键概念：ProcessType 会随 ObjInfo_Stack 持久化进 3dm，用于崩溃恢复；None 是占位值，恢复逻辑要求它为 0。
 * 注意事项：数值被序列化进模型文件，不要重新编号；None 必须保持 0。
 */

namespace BlockEditNew.Editor.Types
{
    /// <summary>
    /// 编辑栈中一层的类型：决定该层用 BlockProcess 还是 GroupProcess，并区分「块中块 / 组中组」等嵌套口径。
    /// </summary>
    /// <remarks>
    /// 该值会写入 ObjInfo_Stack 并随 3dm 持久化，是崩溃恢复时判断每层是块还是组的唯一依据；
    /// 追踪统计与显示模式都会读取它。
    /// </remarks>
    enum EditType : int
    {
        [EnumString("NO")]
        /// <summary>
        /// 用来占空，RecoverProcess，需为零
        /// </summary>
        None = 0,

        // ---- 图块编辑：由 BlockProcess 打开，对应编辑栈中的 Block 层 ----
        [EnumString("BE")]
        BlockEdit = 1,

        // ---- 组编辑：由 GroupProcess 打开，对应编辑栈中的 Group 层 ----
        [EnumString("GE")]
        GroupEdit = 2,
    }
}
