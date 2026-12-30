/*
 * 文件：BlockEditNew/Editor/EditInfo/InEditInfo.cs
 * 职责：定义“某个物体在某一编辑层上的状态”这一位标志枚举，是 BlockEditUserData.Ints_Info 数组元素含义的定义处。
 * 全局位置：Process/EditInfoControl 在物体进入编辑、新增、修改、隐藏、锁定、移出时置位；保存/取消时据此合并回定义或回滚，并随 UserData 持久化进 3dm 供崩溃恢复解析。
 * 关键概念：一个 uint 同时承载“物体来源”“外部物体模式”“退出时必须恢复的状态”三类信息；每一位的含义与位号都是持久化契约。
 * 注意事项：只能新增高位，绝不能重新编号或复用旧位，否则会误读老模型文件；IsOutside_* 三位互斥地记录进入编辑时外部物体的显示模式。
 */
using System;
namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// 物体在单层编辑事务中的记账标志。数值会随 UserData 写进模型文件，位号不可变更。
    /// </summary>
    /// <remarks>
    /// 命名约定：Exploded/NewAdded/Modified/Outside 描述“本层对它做了什么”；KeepHidden/KeepLock 描述“退出时必须恢复的状态”；IsOutside_* 描述“进入编辑时外部物体的显示模式”。
    /// </remarks>
    [Flags]
    enum InEditInfo : uint
    {
        /// <summary>无标志：该层未对该物体做任何处理，也用于尚未分配的层。</summary>
        None = 0,
        /// <summary>
        /// 在当前 Process 中，最开始 Exploded 出来的物体
        /// </summary>
        Exploded = 1 << 0,
        /// <summary>
        /// 在当前 Process 中，新建的物体
        /// </summary>
        NewAdded = 1 << 1,
        /// <summary>
        /// 在当前 Process 中，修改了的物体
        /// </summary>
        Modified = 1 << 2,
        /// <summary>
        /// 在当前 Process 中，属于外部物体，但是在其他 Process 中不是 Outside
        /// Outside 物体本不应该拥有 UserData 标记
        /// </summary>
        Outside = 1 << 3,
        /// <summary>
        /// 需要被KeepHidden
        /// </summary>
        KeepHidden = 1 << 4,
        /// <summary>
        /// 需要被KeepLock，如果不是KeepHidden
        /// </summary>
        KeepLock = 1 << 5,
        /// <summary>
        /// 在当前 Process 中，隐藏并不能被编辑 (Block 的 Instance)
        /// </summary>
        IsBlockInstanceReference = 1 << 6,
        /// <summary>
        /// 仅本级的OriginPoint。不包括父级
        /// </summary>
        IsBlockOriginPoint = 1 << 7,
        /// <summary>
        /// 在当前编辑中，移除到外部的物体，会暂时隐藏。等待保存时处理
        /// </summary>
        IsRemovedInEdit = 1 << 8,
        /// <summary>
        /// 在当前 Process 中，属于外部物体，但是被标记为AddAsCut
        /// </summary>
        IsOutsideAsCut = 1 << 9,
        /// <summary>
        /// Outside Mode saved with editInfo : Normal
        /// </summary>
        IsOutside_Normal = 1 << 10,
        /// <summary>
        /// Outside Mode saved with editInfo : Hide
        /// </summary>
        IsOutside_Hidden = 1 << 11,
        /// <summary>
        /// Outside Mode saved with editInfo : Lock
        /// </summary>
        IsOutside_Locked = 1 << 12,
        /// <summary>
        /// Copied object from outside in added(Block)
        /// Moved object from outside in added(Group)
        /// </summary>
        From_OutsideAdded = 1<<13,
        /// <summary>
        /// 是Group的源物体
        /// </summary>
        IsGroupSourceObj = 1 << 14,
    }
}
