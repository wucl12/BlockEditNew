/*
 * 文件：BlockEditNew/Editor/EditInfo/EditInfoHelper.cs
 * 职责：对物体上的 BlockEditUserData 提供扩展方法：按层裁剪、整体清除、模糊查询标志、取出 ObjInfo。
 * 全局位置：被 AddHelper_Block/AddHelper_Group（粘贴/剪切时裁剪嵌套记账）、RemoveHelper_Group、KeepGroupInUndoHelper 以及插件写档清理调用，是 EditInfoControl 之外直接操作 UserData 的旁路。
 * 关键概念：这里的查询（ContainsInfo / GetAllEditInfo）都不校验 Process 归属，只按位或扫描整个数组，结果可能来自父层或其它进程，调用方必须自行再判断。
 * 注意事项：CleanAllEditInfo / TrimNestedEditInfo(processIndex<0) 会 Dispose 数据，调用后不能复用旧引用。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>
    /// BlockEditUserData 的静态扩展集合，按“整体清除 / 按层裁剪 / 只读查询”三类职责组织。
    /// 与 EditInfoControl 的区别是这里不依赖当前 Process，可在任意时机对单个物体或一组物体做清理。
    /// </summary>
    static class EditInfoHelper
    {
        /// <summary>
        /// 把物体记账中“深于 processIndex 的层”裁掉，只保留 0..processIndex；processIndex&lt;0 表示整份删除。
        /// 调用时机：物体从嵌套层被剪切/移动回上层时，由 Add/Remove/Undo 相关 Helper 调用。
        /// </summary>
        /// <remarks>找不到 UserData，或裁剪后长度没有变化，则什么都不做；成功时会覆写 BlockEditUserData 的两个数组。processIndex&lt;0 表示整份删除，删除后直接返回。</remarks>
        public static void TrimNestedEditInfo(this RhinoObject obj, int processIndex)
        {
            if (!(obj is null) && obj.GetEditUserData(out BlockEditUserData data))
            {
                if (processIndex < 0)
                {
                    UserDataHelper.DeleteUserData(obj.Attributes, data);
                    // data 已被 Dispose，不能再 ReadObjInfo/写回。
                    return;
                }
                ObjInfo info = data.ReadObjInfo();
                if (info.RemoveBeyondIndex(processIndex))
                {
                    info.WriteToData(data);
                }
            }
        }
        /// <summary>删除该物体上的整份 BlockEditUserData，并清掉配对的 UserString，用于彻底退出记账。</summary>
        public static void CleanAllEditInfo(this RhinoObject obj)
        {
            if (!(obj is null) && obj.GetEditUserData(out BlockEditUserData data))
            {
                UserDataHelper.DeleteUserData(obj.Attributes, data);
            }
        }
        /// <summary>
        /// 对一组物体逐个执行 CleanAllEditInfo(RhinoObject)；插件在不需保留编辑态时用它扫全文档清理残留（含隐藏/锁定/参考物体）。
        /// </summary>
        public static void CleanAllEditInfo(IEnumerable<RhinoObject> objs)
        {
            foreach (RhinoObject obj in objs)
            {
                if (obj.GetEditUserData(out BlockEditUserData data))
                {
                    UserDataHelper.DeleteUserData(obj.Attributes, data);
                }
            }
        }
        /// <summary>
        /// 判断物体任意一层是否含有 info 指定的位。
        /// 只做位测试，不校验 ProcessHash / StackIndex，也不验证 UserData 是否属于该物体，因此可能命中父层或过期数据。
        /// </summary>
        public static bool ContainsInfo(this RhinoObject obj, InEditInfo info)
        {
            if (obj is null || info == InEditInfo.None || !obj.GetEditUserData(out BlockEditUserData data))
            {
                return false;
            }
            foreach (uint value in data.Ints_Info)
            {
                if (((InEditInfo)value).HasFlag(info))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 读取物体上的 ObjInfo（不做归属校验）；只有存在 UserData 且解析结果有效（有 ObjId、InfoStack 非空）时返回 true。
        /// </summary>
        /// <remarks>失败时 out 参数为 default(ObjInfo)，即 IsValid=false。</remarks>
        public static bool GetAllEditInfo(this RhinoObject obj, out ObjInfo info)
        {
            if (!obj.GetEditUserData(out BlockEditUserData data))
            {
                info = default;
                return false;
            }
            info = data.ReadObjInfo();
            return info.IsValid;
        }


        /// <summary>
        /// 直接从 ObjectAttributes 的 UserData 集合中移除 BlockEditUserData。
        /// 在把物体写回图块定义/组之前调用（如 SaveBlockHelper），确保记账数据不会随定义进入新实例。
        /// </summary>
        /// <remarks>不校验 Obj_ID，同类型 UserData 都会被删；底层仍走 UserDataHelper.DeleteUserData，以成对删除 UserString 并 Dispose。</remarks>
        public static void CleanUserDataInAttributes(this ObjectAttributes attributes)
        {
            if (attributes.UserData.Find(typeof(BlockEditUserData)) is BlockEditUserData data)
            {
                UserDataHelper.DeleteUserData(attributes, data);
            }
        }
    }
}
