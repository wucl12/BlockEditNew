/*
 * 文件：BlockEditNew/Editor/Types/GetEditInfoResult.cs
 * 职责：描述「物体上的 BlockEditUserData / ObjInfo 与当前编辑层是什么关系」的判定结果。
 * 全局位置：由 EditInfoControl.CheckObjectEditInfo 返回；ProcessObjectsControl.ScanObjects 在 Init / 崩溃恢复扫描文档物体时按结果分派（记为外部物体、沿用父级信息、或视为本层有效信息）。
 * 关键概念：ObjInfo_Stack（按下标 = StackIndex 存放每层记账）、ProcessHash（区分不同编辑事务）、StackIndex（当前层号）。
 * 注意事项：这是纯运行时分类枚举，不写入 3dm，不受持久化契约约束；新增成员只需同步 ProcessObjectsControl.ScanObjects 与其他 switch 分支。
 */

namespace BlockEditNew.Editor.Types
{
    /// <summary>
    /// 一次记账校验的结果：这个物体上的 ObjInfo 能否用于当前编辑层。
    /// </summary>
    /// <remarks>
    /// 判定顺序见 EditInfoControl.CheckObjectEditInfo：UserData 是否存在 -> ObjInfo 是否有效 ->
    /// ObjInfo 是否属于该物体 -> StackIndex 是否越界 -> ProcessHash 是否匹配当前事务。
    /// 恢复模式（inRecoverMode）下会把 FromAnotherProcess 当作 Valid 处理。
    /// </remarks>
    enum GetEditInfoResult
    {
        /// <summary>
        /// RhinoObject 中，不包含 NoUserData
        /// </summary>

        [EnumString("NU")]
        NoUserData,
        /// <summary>
        /// Bug，StackIndex = -1
        /// </summary>
        [EnumString("IS")]
        InvalidStackIndex,
        /// <summary>
        /// RhinoObject 中，不包含 ObjInfo
        /// </summary>
        [EnumString("NO")]
        NoObjInfo,
        /// <summary>
        ///  Obj Info 来自于上一个物体
        /// </summary>
        [EnumString("FP")]
        FromPreviousObject,
        /// <summary>
        /// ObjInfo 不属于当前 Process，属于 Parent
        /// </summary>
        [EnumString("PS")]
        ParentStackInfo,
        /// <summary>
        /// 这个物体包含 UserData，但是这个 Data 来自于其他 Process，比如 Paste 时导致的，或者是 Recover 时
        /// </summary>
        [EnumString("FA")]
        FromAnotherProcess,

        [EnumString("VA")]
        Valid,
    }
}
