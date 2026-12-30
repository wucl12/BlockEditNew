/*
 * 文件：BlockEditNew/Editor/EditInfo/BlockEditUserData.cs
 * 职责：把单个物体在各编辑层上的记账信息（ObjInfo_Stack）以 Rhino UserData 的形式挂到物体上，并负责其 3dm 序列化。
 * 全局位置：由 UserDataHelper 在物体首次被登记时创建；EditInfoControl 通过 ObjInfoHelper.ReadObjInfo/WriteToData 读写；保存回图块定义前由 CleanUserDataInAttributes 清除，并随模型文件读写，供崩溃恢复使用。
 * 关键概念：Ints_Info 与 Ints_Hash 是两个等长数组，下标即 Process.StackIndex；Ints_Info 存放 InEditInfo 位标志，Ints_Hash 存放 (ProcessHash << 2 | EditType)。Obj_ID 是挂载时宿主的 RhinoObject.Id，用来识别 UserData 被复制到了别的物体上。
 * 注意事项：数组含义与 chunk 主/次版本是持久化契约，改动必须保留旧版本读取分支；同一类型码也被 BlockEditNew_Plugin 的文档级 chunk 使用，改动前先确认作用域。
 */
using System;
using System.Linq;
using System.Runtime.InteropServices;
using Rhino.DocObjects.Custom;
using Rhino.FileIO;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// 挂在 RhinoObject 上的编辑记账载体：以“编辑层下标”为索引，保存每层对该物体的 InEditInfo 标志，以及该层所属 Process 的短哈希与编辑类型。
    /// 由 UserDataHelper 创建，经 ObjInfoHelper 与内存中的 ObjInfo 互转，是跨命令、跨会话乃至崩溃恢复时判断物体归属的唯一依据。
    /// </summary>
    /// <remarks>
    /// 只在编辑事务期间存在：写回图块定义/组之前由 EditInfoHelper.CleanUserDataInAttributes 清除。Rhino 复制物体会连带复制 UserData，Obj_ID 可能与被挂载物体不一致，读取方必须自行校验。
    /// </remarks>
    [Guid("64850B94-6304-4D10-AEA0-1EB64C550921")]
    [ClassId("9ECF7ED9-F5AA-4DE4-B4FB-9DBA2770127A")]
    public class BlockEditUserData : UserData
    {
        /// <summary>
        /// 与 UserData 配对写入 ObjectAttributes 的 UserString 键，值为该物体自身的 Id 文本；DeleteUserData 会成对删除。
        /// </summary>
        public static string UserStringKey = "$TempBlockEditUserData$";
        /// <summary>显示在 Rhino 物体属性 UserData 面板中的说明文字。</summary>
        public override string Description => "Block Edit User Data";
        /// <summary>
        /// EditInfos
        /// 用来记录第几层属于什么状态
        /// </summary>
        public uint[] Ints_Info { get; set; } = Array.Empty<uint>();
        /// <summary>
        /// EditTypes
        /// 用来记录第几层属于什么Process
        /// 0 为空
        /// 1 为 BlockEdit
        /// 2 为 GroupEdit
        /// 比如 [0,0,2(GroupEdit)]，第三层是 GroupEdit
        /// 之后使用 ushort hash 进行组合。
        /// </summary>
        public int[] Ints_Hash { get; set; } = Array.Empty<int>();
        /// <summary>
        /// 创建这份 UserData 时宿主的 RhinoObject.Id。
        /// 物体被复制时 Rhino 会带走整份 UserData，于是 Obj_ID 会与实际宿主不符，这是识别“上一物体残留数据”的关键信号。
        /// </summary>
        public Guid Obj_ID { get; set; }
        /// <summary>构造空的记账数据；Obj_ID 与两个数组随后由 UserDataHelper 或 WriteToData 填充。</summary>
        public BlockEditUserData()
        {
        }
        /// <summary>
        /// Rhino 复制 UserData 时的回调（Duplicate 流程）：把源数据的字段深拷贝过来，避免两个物体共享同一数组实例。
        /// </summary>
        protected override void OnDuplicate(UserData source)
        {
            CopyFrom(source as BlockEditUserData);
        }
        /// <summary>恒为 true：只要能读到这份 UserData，就要求 Rhino 把它写进 3dm，否则记账信息会在保存/重开模型时丢失。</summary>
        public override bool ShouldWrite => true;
        /// <summary>把源数据的三个字段逐个复制/深拷贝到当前实例；source 为 null 时静默跳过，保持默认值。</summary>
        void CopyFrom(BlockEditUserData source)
        {
            if (source != null)
            {
                Obj_ID = source.Obj_ID;
                Ints_Info = source.Ints_Info.ToArray();
                Ints_Hash = source.Ints_Hash.ToArray();
            }
        }
        /// <summary>
        /// 持久化自描述头：chunk 类型码固定，主版本恒为 1，次版本随后续字段变化递增（当前为 1）。
        /// 注意：与 BlockEditNew_Plugin 的文档级 chunk 复用同一类型码，仅靠外层 chunk 作用域（物体 UserData 段 vs 文档段）区分。
        /// </summary>
        const uint c_ReadWriteTypeCode = 1034458275u;
        const int c_MajorVersion = 1;
        const int c_MinorVersion = 1;
        /// <summary>
        /// 把 Obj_ID、Ints_Info（先写长度再逐项）与 Ints_Hash 写入 3dm；写入顺序即持久化格式，改动必须同步修改 Read 并升次版本。
        /// </summary>
        protected override bool Write(BinaryArchiveWriter archive)
        {
            bool re = archive.BeginWrite3dmChunk(c_ReadWriteTypeCode, c_MajorVersion, c_MinorVersion); 
            if (re)
            {
                archive.WriteGuid(Obj_ID);
                archive.WriteInt(Ints_Info.Length);
                foreach (uint i in Ints_Info) archive.WriteUInt(i);
                archive.WriteIntArray(Ints_Hash);
                if (!archive.EndWrite3dmChunk()) re = false;
            }
            return re;
        }
        /// <summary>
        /// 从 3dm 读回记账数据；只有 major/minor 与 c_MajorVersion/c_MinorVersion 完全一致时才解析字段。
        /// </summary>
        /// <remarks>版本不匹配时不会读取任何字段（数组保持初始空值），并通过 EndRead3dmChunk(true) 抑制报错，也就是当前没有旧版本兼容读取分支。</remarks>
        protected override bool Read(BinaryArchiveReader archive)
        {
            bool re = archive.BeginRead3dmChunk(c_ReadWriteTypeCode, out int majorVersion, out int minorVersion);
            if (!re) return false;
            if (majorVersion == c_MajorVersion && minorVersion == c_MinorVersion)
            {
                // read  Object Id
                Obj_ID = archive.ReadGuid();
                int length = archive.ReadInt();
                Ints_Info = new uint[length];
                for(int i=0;i<length; i++)
                {
                    Ints_Info[i] = archive.ReadUInt();
                }
                Ints_Hash = archive.ReadIntArray();
            }
            if (!archive.EndRead3dmChunk(true)) re = false;
            return re;
        }

    }
}
