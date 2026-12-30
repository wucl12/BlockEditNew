/*
 * 文件：BlockEditNew/Editor/EditInfo/ObjInfoHelper.cs
 * 职责：在持久化形态 BlockEditUserData（两个等长数组）与内存形态 ObjInfo（ObjInfo_Stack[]）之间双向转换，并负责 ProcessHash 的生成与打包。
 * 全局位置：ReadObjInfo 是 EditInfoControl 每次读取记账的入口；WriteToData 是所有修改的落盘出口；GetShortGuid 由 Process_Base 构造时调用，用于标识一次编辑。
 * 关键概念：Ints_Hash = (ProcessHash << 2) | EditType，低 2 位编码编辑类型，其余位是 16 位哈希。
 * 注意事项：ProcessHash 由 Guid.GetHashCode 生成，只在本进程内有意义、跨会话不稳定；打包依赖 EditType 仅取 0/1/2 且哈希为 16 位，改动任一方都会破坏既有文件。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>ObjInfo 与 BlockEditUserData 的编解码辅助；全部是纯静态转换，不做归属校验。</summary>
    static class ObjInfoHelper
    {
        /// <summary>
        /// 从 UserData 的 Ints_Info / Ints_Hash 还原 ObjInfo；任一阵列为 null，或两者长度不等时返回 default（IsValid=false）。
        /// </summary>
        public static ObjInfo ReadObjInfo(this BlockEditUserData userData)
        {
            if (userData is null ||
                userData.Ints_Info is null ||
                userData.Ints_Hash is null ||
                userData.Ints_Info.Length != userData.Ints_Hash.Length
                )
            {
                return new ObjInfo();
            }
            ObjInfo_Stack[] stacks = new ObjInfo_Stack[userData.Ints_Info.Length];
            for (int i = 0; i < stacks.Length; i++)
            {
                InEditInfo editInfo = (InEditInfo)userData.Ints_Info[i];
                ExtractProcessHash_State(userData.Ints_Hash[i], out EditType editType, out ushort hash);
                stacks[i] = new ObjInfo_Stack(editInfo, hash, editType);
            }
            return new ObjInfo(userData.Obj_ID, stacks);
        }
        /// <summary>把 ObjInfo 的层数组拆成 Ints_Info / Ints_Hash 并写回 UserData；data 无效或数组为空时返回 false 且不修改。</summary>
        /// <remarks>会同时覆盖 userData.Obj_ID，使其与 ObjInfo.ObjId 对齐；attributes 的持久化时机由调用方负责。</remarks>
        public static bool WriteToData(this ObjInfo data, BlockEditUserData userData)
        {
            if (userData is null || (!data.IsValid))
            {
                return false;
            }
            ObjInfo_Stack[] stacks = data.InfoStack;
            if(stacks.Length == 0 ) return false;
            uint[] ints_info = new uint[stacks.Length];
            int[] ints_hash = new int[stacks.Length];
            for (int i = 0; i < stacks.Length; i++)
            {
                ints_info[i] = (uint)stacks[i].EditInfo;
                ints_hash[i] = CombineHash_State(stacks[i].ProcessType, stacks[i].ProcessHash);
            }
            userData.Obj_ID = data.ObjId;
            userData.Ints_Info = ints_info;
            userData.Ints_Hash = ints_hash;
            return true;
        }

        /// <summary>把 16 位 ProcessHash 左移 2 位，低 2 位塞入 EditType，合成写入 Ints_Hash 的 int。</summary>
        static int CombineHash_State(EditType editType, ushort hash)
        {
            return (hash << 2) | (int)editType; // 直接组合
        }
        /// <summary>CombineHash_State 的逆操作：低 2 位还原 EditType，高位右移还原 ushort 哈希。</summary>
        static void ExtractProcessHash_State(int combined, out EditType editType, out ushort hash)
        {
            editType = (EditType)(combined & 0x03); // 提取最后2位状态
            hash = (ushort)(combined >> 2); // 直接右移获取哈希值
        }

        /// <summary>取一个新 Guid 的哈希低 16 位，作为 Process_Base.ProcessHash。</summary>
        /// <remarks>仅用于会话内区分“哪些记账属于当前这次编辑”；约 1/65536 的概率碰撞，跨进程/跨会话不可比。</remarks>
        public static ushort GetShortGuid()
        {
            return (ushort)(Guid.NewGuid().GetHashCode() & 0xFFFF);
        }
    }
}
