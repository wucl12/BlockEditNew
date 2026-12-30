/*
 * 文件：BlockEditNew/Editor/EditorHelper/EditInfoControl.cs
 * 职责：单个编辑层的物体记账读写器——创建 ObjInfo/ObjInfo_Stack，向 RhinoObject 的 BlockEditUserData 追加或移除 InEditInfo 位标志，并判断一份 UserData 与当前 Process 的关系。
 * 全局位置：Process_Base.EditInfo 持有（Block 用本类，Group 用派生 EditInfoControl_Group）；上游是 ProcessObjectsControl.ScanObjects/RecObject 与 ObjectWatcher 的增删改事件，下游把数据写进随模型持久化的 BlockEditUserData。贯穿「进入编辑 -> 编辑中操作 -> 保存/取消」全程。
 * 关键概念：ObjInfo 内含按编辑层排列的 ObjInfo_Stack[]，每层由 (InEditInfo, ProcessHash, EditType) 组成；ProcessHash 区分不同的编辑事务，StackIndex 是当前层在栈中的位置；GetEditInfoResult 描述数据归属。
 * 注意事项：位标志与序列化顺序是持久化契约，不可改；AllHelpers 会把父进程的 EditInfoControl 也纳入，因此 ObjInfo_Stack 长度等于嵌套深度；CreateInfo 默认只写当前层，penetrateStack 为 true 时全层写同一 info（Group 新增用）。
 */
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Editor.Types;
using Rhino;
using Rhino.DocObjects;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// 某一编辑层的记账入口：把 InEditInfo 位标志写进或读出物体的 BlockEditUserData，并解释跨层、跨进程、跨物体的归属关系。
    /// </summary>
    /// <remarks>每个 Process_Base 实例对应一个（嵌套时父子各一个），通过 ParentProcess.EditInfo 递归构成 AllHelpers，从而生成与嵌套深度一致的 ObjInfo_Stack。</remarks>
    class EditInfoControl
    {
        /// <summary>所属编辑事务；StackIndex/ProcessHash/ProcessType 都取自它。</summary>
        readonly Process_Base process;
        /// <summary>AllHelpers 的缓存；嵌套结构在一个 Process 生命周期内不变。</summary>
        EditInfoControl[] _allHelper;
        /// <summary>自栈底到当前层的 EditInfoControl 数组，下标与 ObjInfo_Stack 的 StackIndex 对齐；首次访问时递归父进程构建并缓存。</summary>
        EditInfoControl[] AllHelpers
        {
            get
            {
                if (_allHelper is null)
                {
                    _allHelper = GetAllHelper().ToArray();
                }
                return _allHelper;
            }
        }
        /// <summary>递归产出「父进程在前、自己最后」的序列，供 CreateInfo 生成完整 InfoStack。</summary>
        IEnumerable<EditInfoControl> GetAllHelper()
        {
            if (!(process.ParentProcess is null))
            {
                foreach (EditInfoControl parent in process.ParentProcess.EditInfo.GetAllHelper())
                    yield return parent;
            }
            yield return this;

        }
        /// <summary>绑定所属编辑事务。</summary>
        public EditInfoControl(Process_Base owner)
        {
            process = owner;
        }
        /// <summary>
        /// 给每一个 过程中的 New 物体，
        /// </summary>
        /// <remarks>基类只把 NewAdded 记在当前层；Group 的派生类会覆盖并把同一位标志穿透到父层。</remarks>
        public virtual ObjInfo CreateNestedNewAdded(Guid id)
        {
            return CreateInfo(id, InEditInfo.NewAdded);
        }
        /// <summary>
        /// 按当前嵌套深度创建一份新的 ObjInfo：为每一层生成 ObjInfo_Stack。
        /// penetrateStack 为 false 时只有当前 StackIndex 层带 info、其余为 None；为 true 时所有层都写同一 info。
        /// </summary>
        /// <remarks>用于物体首次获得记账数据的场景；写入文档需调用方自行 WriteToData。</remarks>
        public ObjInfo CreateInfo(Guid id, InEditInfo info, bool penetrateStack = false)
        {
            EditInfoControl[] allHelper = AllHelpers;
            ObjInfo_Stack[] stacks = new ObjInfo_Stack[allHelper.Length];
            for (int i = 0; i < allHelper.Length; i++)
            {
                InEditInfo Info_stack = penetrateStack ? info : (i == process.StackIndex ? info : InEditInfo.None);
                stacks[i] = allHelper[i].CreateInfoStack(Info_stack);
            }
            return new ObjInfo(id, stacks);
        }
        /// <summary>
        /// 当Append Info 时，分情况。如果 Parent 已经有 Info，则从 Parent 复制 Info Stack。
        /// </summary>
        ObjInfo CreateInfoFromParent(Guid id, InEditInfo info, ObjInfo parent)
        {
            EditInfoControl[] allHelper = AllHelpers;
            ObjInfo_Stack[] stacks = new ObjInfo_Stack[allHelper.Length];
            for (int i = 0; i < allHelper.Length; i++)
            {
                InEditInfo info_stack;
                if (i == process.StackIndex) info_stack = info;
                else if(i < parent.InfoStack.Length)
                {
                    info_stack = parent.InfoStack[i].EditInfo;
                }
                else info_stack = InEditInfo.None;

                stacks[i] = allHelper[i].CreateInfoStack(info_stack);
                }
            return new ObjInfo(id, stacks);
        }
        /// <summary>把 InEditInfo 与当前进程的 ProcessHash/ProcessType 打包成一层记录；Hash 是后续判断归属的关键。</summary>
        ObjInfo_Stack CreateInfoStack(InEditInfo info) => new ObjInfo_Stack(info, process.ProcessHash, process.ProcessType);


        /// <summary>
        /// 从 AddObject事件中调用这个函数。判断是否Add的物体，是否对于当前Process 
        /// 属于 New Object，如果属于New Object，需要添加 InEditInfo.NewAdded
        /// 如果不是 New Object，则可能是 Move/Replace/CopyPaste等等。
        /// </summary>
        public bool AddObjectIsNew(RhinoObject obj)
        {
            if (process.CurrentEditSpace != obj.Attributes.Space) return false;

            if (obj.GetEditUserData(out BlockEditUserData userData))
            {
                // Add 事件时，这个物体原来有 Info
                ObjInfo info = userData.ReadObjInfo();


                if (!info.BelongToObj(obj))
                {
                    // 有Info，但是ID不匹配，可能发生在物体被复制，UserData跟随复制，但是其实ID已经变化了。
                    // 这时应该建立全新的 info

                    ObjInfo newInfo = process.EditInfo.CreateNestedNewAdded(obj.Id);
                    return newInfo.WriteToData(userData);
                }


                // Add 事件时，这个物体原来有 Info，且 Info 属于这个物体，比如 Cut / Move / Replace
                if (info.BelongToProcess(process, out _))
                {
                    // Data 已经包含了当前 Process 的 Data，无法添加 NewAdded
                    //   比如是 Move 命令，会 delete 后 add， 触发这个条件


                    // 移除超过当前 Process 的 Info
                    if (info.RemoveBeyondIndex(process.StackIndex))
                    {
                        // True 说明来自 Nested Cut

                        // 当从 Nested Group 中 Cut 回到 Parent Group 中 Paste
                        //      由于 Group 的编辑都是穿透的
                        //      所以 会保留 Parent Group 的EditInfo
                        // 此时 info.LastEditInfo != InEditInfo.None


                        // 当从 Nested Block 中 Cut 回到 Parent Block/Group 中 Paste
                        // 由于 Block 中 Exploded Added 的物体 在 Parent Level 都是 None
                        // 所以 if (info.LastEditInfo == InEditInfo.None) 时，LastEditInfo 改为 NewAdded

                        if (info.LastEditInfo == InEditInfo.None)
                        {
                            info.SetEditInfo(process.StackIndex, InEditInfo.NewAdded);
                        }

                        // 其他意外情况
                        // 当 Cut Outside 物体，如果 Outside 是 Block。添加回时不变。

                        info.WriteToData(userData);
                        return true;
                    }
                    return false;
                }
                else
                {
                    // 当从 Parent 中 Cut 在 Nested 中 Paste
                    // 虽然有 Info，且 Info 属于这个

                    ObjInfo newInfo = process.EditInfo.CreateNestedNewAdded(obj.Id);
                    return newInfo.WriteToData(userData);

                    //// 当从 parent 中的物体 cut paste时
                    //// 已经有 Info ，但是不包含当前层的信息，需要在当前层添加 new
                    //return AppendEditInfo_Private(userData, process.ProcessType, process.StackIndex, ref editType);

                }
            }
            else
            {
                // 物体没有数据，是全新物体。
                BlockEditUserData userDataNew = obj.NewEditUserData();
                ObjInfo newIinfo = process.EditInfo.CreateNestedNewAdded(obj.Id);
                return newIinfo.WriteToData(userDataNew);
            }
        }

        /// <summary>
        /// 检查一个物体的 EditInfo，和当前 Process 的关系
        /// GetEditInfoResult ：
        /// 
        /// GetEditInfoResult.ParentStackInfo 时，意味着这个物体包含的 Info 来自 ParentStack
        /// </summary>
        public GetEditInfoResult CheckObjectEditInfo(RhinoObject obj, out InEditInfo currentProcessEditInfo, out ObjInfo info)
        {
            currentProcessEditInfo = InEditInfo.None;

            if (obj is null || (!obj.GetEditUserData(out BlockEditUserData data)))
            {
                info = default;
                return GetEditInfoResult.NoUserData;
            }
            if (process.StackIndex < 0)
            {
                info = default;
                return GetEditInfoResult.InvalidStackIndex;
            }

            info = data.ReadObjInfo();
            if (!info.IsValid)
            {
                return GetEditInfoResult.NoObjInfo;
            }
            if (!info.BelongToObj(obj))
            {
                // 当从 Block 内复制，退出后粘贴（此时ID一致），并将粘贴的块再复制一次（复制的ID不一致）。
                // 可以通过 ProcessHash 判断是否来自于另一个Process
                // 在同一个 Process 内可能吗？
                // 同一个 Process 复制粘贴，会被 ObjectWatcher 中的 AddIsNew 修复 ID
                // 之后统一当成 Outside Object 进行处理
                //if(process.StackIndex < info.InfoStack.Length)
                //{
                //    if(process.ProcessHash != info.InfoStack[process.StackIndex].ProcessHash)
                //    {
                //        return GetEditInfoResult.FromAnotherProcess;
                //    }
                //}
                //else // From ParentStack

                return GetEditInfoResult.FromPreviousObject;
            }
            if (process.StackIndex >= info.InfoStack.Length)
            {
                return GetEditInfoResult.ParentStackInfo;
            }
            ObjInfo_Stack currentStack = info.InfoStack[process.StackIndex];
            currentProcessEditInfo = currentStack.EditInfo;

            if (process.ProcessHash != currentStack.ProcessHash)
            {
                return GetEditInfoResult.FromAnotherProcess;
            }
            // 上面 手动验算了 Info 是否 属于当前 Process
            //if (!info.BelongToProcess(process))

            return GetEditInfoResult.Valid;
        }
        /// <summary>
        /// 向 物体中 已有的 EditInfo 追加信息
        /// 如果 物体中 没有 EditInfo，则创建 Info
        /// </summary>
        public InEditInfo AppendEditInfo(RhinoObject obj, InEditInfo toAppend)
        {
            if (obj is null || process.CurrentEditSpace != obj.Attributes.Space)
            {
                return InEditInfo.None;
            }

            BlockEditUserData data = obj.GetOrNewEditUserData();

            ObjInfo info = data.ReadObjInfo();
            if (!info.BelongToObj(obj))
            {
                // Info 不属于当前 Process
                // 创建一个新的 空Info，并将 toAppend 赋予这个 Info
                info = CreateInfo(obj.Id, toAppend);
                info.WriteToData(data);
                return toAppend;
            }
            if (!info.BelongToProcess(process, out bool fromAnotherProcess))
            {
                // Info 不属于当前 Process
                if (fromAnotherProcess)
                {
                    // Info 中包含了这个Process的信息，但是 Hash不正确

                    // 创建一个新的 空Info，并将 toAppend 赋予这个 Info
                    ObjInfo newInfo = CreateInfo(obj.Id, toAppend);
                    newInfo.WriteToData(data);
                    return toAppend;
                }
                else
                {
                    // Info 只包含了 Parent的信息，需要 append 当前的 stack

                    ObjInfo newInfo = CreateInfoFromParent(obj.Id, toAppend, info);
                    newInfo.WriteToData(data);
                    return toAppend;
                }
            }

            bool re = info.AppendEditInfoToStack(process.StackIndex, toAppend, out InEditInfo appended);
            if (!re)
            {
                RhinoApp.WriteLine($"Debug '{process.DebugName}': Cannot append edit info to stack.");
            }
            info.WriteToData(data);
            return appended;
        }

        /// <summary>从物体当前层的 InEditInfo 中清掉 toRemove 位；归属不匹配时只写调试日志并放弃。</summary>
        public void RemoveEditInfo(RhinoObject obj, InEditInfo toRemove)
        {
            if (obj is null || !obj.GetEditUserData(out BlockEditUserData data)) return;
            ObjInfo info = data.ReadObjInfo();
            if (!(info.BelongToObj(obj) && info.BelongToProcess(process, out _)))
            {
                Debug.WriteLine($"BE_Debug '{process.DebugName}': RemoveEditInfo failed, info not belong to object {obj.Id}.\n{info}");
                return;
            }
            info.RemoveEditInfo(process.StackIndex, toRemove);
            info.WriteToData(data);
        }

        /// <summary>
        /// 删除所有当前Process的EditInfo，如果已经clean，则彻底删除
        /// </summary>
        /// <summary>
        /// 清除物体中属于当前层的记账：当前层是栈底（StackIndex 为 0）或移除后已无任何信息时，直接删掉整个 UserData，否则只裁掉本层及以上。
        /// </summary>
        public void CleanProcessEditInfo(RhinoObject obj)
        {
            if (!(obj is null) && obj.GetEditUserData(out BlockEditUserData data))
            {
                if (process.StackIndex == 0)
                {
                    UserDataHelper.DeleteUserData(obj.Attributes, data);
                    return;
                }
                ObjInfo info = data.ReadObjInfo();
                info.RemoveFromIndex(process.StackIndex);
                if (info.NeedPurge)
                {
                    UserDataHelper.DeleteUserData(obj.Attributes, data);
                    return;
                }
                info.WriteToData(data);
            }
        }
        /// <summary>对一组物体逐个执行 CleanProcessEditInfo。</summary>
        public void CleanProcessEditInfo(IEnumerable<RhinoObject> objs)
        {
            foreach (RhinoObject obj in objs)
            {
                CleanProcessEditInfo(obj);
            }
        }
        /// <summary>把物体的 InfoStack 裁剪到当前层为止，丢弃嵌套子层遗留的数据（例如从嵌套编辑中 Cut 回来时）。</summary>
        public void TrimNestedEditInfo(RhinoObject obj)
        {
            if (!(obj is null) && obj.GetEditUserData(out BlockEditUserData data))
            {
                ObjInfo info = data.ReadObjInfo();
                if (info.RemoveBeyondIndex(process.StackIndex))
                {
                    info.WriteToData(data);
                }
            }
        }

    }
}
