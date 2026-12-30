/*
 * 文件：BlockEditNew/Editor/EditInfo/UserDataHelper.cs
 * 职责：BlockEditUserData 的创建、读取与删除：把 UserData 挂到/摘离 ObjectAttributes，并同步维护配对的 UserString。
 * 全局位置：EditInfoControl / EditInfoHelper 的所有读写都经这里；ObjectWatcher 与插件清理路径最终也落到 DeleteUserData。
 * 关键概念：物体与 UserData 的关联同时存在于 attributes.UserData 集合与值为自身 Id 的 UserString，两者必须同增同删。
 * 注意事项：GetOrNewEditUserData 不验证取出的 Data 是否属于当前物体（复制场景会错配），调用方需用 Obj_ID 自行校验。
 */
using System;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditInfo
{
    /// <summary>面向 RhinoObject / ObjectAttributes 的 UserData 端口层，屏蔽“查找—创建—删除”细节，保证 UserData 与 UserString 成对变化。</summary>
    static class UserDataHelper
    {
        /// <summary>
        /// 取出物体的 BlockEditUserData；没有就新建一份（写入 Obj_ID、UserString 并加入 attributes.UserData）。
        /// </summary>
        /// <remarks>不校验取出的 Data 是否属于该物体——物体被复制时 Rhino 会连带复制 UserData，此时 Obj_ID 仍是旧值，调用方必须用 ObjInfo.BelongToObj / EditInfoControl.CheckObjectEditInfo 判断。obj 为 null 时抛 Exception。</remarks>
        public static BlockEditUserData GetOrNewEditUserData(this RhinoObject obj)
        {
            if (obj is null) throw new Exception("Cannot create or get EditUserData from null");
            if (obj.GetEditUserData(out BlockEditUserData data))
            {
                //if (fromPreviousObject)
                //{
                //    // 这时应该清空哦所有的数据，将UserData还原成新的样子。
                //    ResetUserDataWithNewObject_Private(data, obj.Id);
                //}
                return data;
            }
            BlockEditUserData newData = new BlockEditUserData()
            {
                Obj_ID = obj.Id
            };
            obj.Attributes.SetUserString(BlockEditUserData.UserStringKey, obj.Id.ToString());
            obj.Attributes.UserData.Add(newData);
            return newData;
        }

        /// <summary>无条件新建并挂上一份 BlockEditUserData，同时写入 Obj_ID 与 UserString；不会先查找是否已存在。</summary>
        /// <remarks>obj 为 null 时抛 Exception。重复调用会在同一物体上叠加多份同类 UserData，通常只在确认没有数据时使用。</remarks>
        public static BlockEditUserData NewEditUserData(this RhinoObject obj)
        {
            if (obj is null) throw new Exception("Cannot create or get EditUserData from null obj"); 
            BlockEditUserData newData = new BlockEditUserData()
            {
                Obj_ID = obj.Id
            };
            obj.Attributes.SetUserString(BlockEditUserData.UserStringKey, obj.Id.ToString());
            obj.Attributes.UserData.Add(newData);
            return newData;
        }
        /// <summary>
        /// 在 obj.Attributes.UserData 中按类型查找 BlockEditUserData；找到返回 true，否则 userData 为 null。
        /// </summary>
        /// <remarks>只取第一份匹配项，不做 Obj_ID 归属校验；这是所有记账读取的公共入口。</remarks>

        public static bool GetEditUserData(this RhinoObject obj, out BlockEditUserData userData)
        {
            if (obj.Attributes.UserData.Find(typeof(BlockEditUserData)) is BlockEditUserData data)
            {
                userData = data;
                return true;
            }
            userData = null;
            return false;
        }

        /// <summary>从 attributes 中移除指定 UserData，并删除配对的 UserString、Dispose 该数据对象。</summary>
        /// <remarks>仅在 Remove 成功时清理 UserString；调用后原 data 引用不可再使用。</remarks>
        public static void DeleteUserData(ObjectAttributes attributes, BlockEditUserData data)
        {
            if (attributes.UserData.Remove(data))
            {
                attributes.DeleteUserString(BlockEditUserData.UserStringKey);
                data.Dispose();
            }
        }

    }
}
