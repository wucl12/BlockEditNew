/*
 * 文件：BlockEditNew/Editor/EditorHelper/RemoveHelper_Base.cs
 * 职责：编辑态「Remove」命令的公共骨架——弹出选取框，把本层物体交给派生类踢出到父级或外部。
 * 全局位置：BlockRemoveCommand.RunCommand 调用 PerformRemove；实际移出逻辑在 RemoveHelper_Block / RemoveHelper_Group。与 AddHelper_Base 互为逆操作，位于「编辑中操作」环节。
 * 关键概念：默认过滤器排除 OutsideObjects（外部物体不能被 Remove）；派生类实现 RemoveObjectsToOutside。
 * 注意事项：本基类不写 Undo、不改显示状态、不动记账，这些必须由派生类自行维护（ProcessObjects 集合与 InEditInfo 要同步）。
 */
using System.Collections.Generic;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// Remove 命令的抽象基类：统一取交互与过滤，具体「把物体移出本层」的登记由派生类完成。
    /// </summary>
    /// <remarks>每个 Process 一个派生实例（Process_Base.RemoveHelper）；与 AddHelper_Base 对应。</remarks>
    abstract class RemoveHelper_Base
    {
        /// <summary>所属编辑事务，物体名册与文档都从它取得。</summary>
        readonly Process_Base m_Owner;
        /// <summary>绑定所属编辑事务。</summary>
        public RemoveHelper_Base(Process_Base owner)
        {
            m_Owner = owner;
        }
        /// <summary>可覆盖的几何过滤器；默认排除外部物体。</summary>
        protected virtual GetObjectGeometryFilter GetCanRemoveObjectsFilter => CanRemoveObjectsFilter;

        /// <summary>派生类实现的实际移出登记：把选中物体从本层移到父级/外部，并维护集合与 EditInfo。</summary>
        protected abstract void RemoveObjectsToOutside(RhinoObject[] toRemoveObjs);
        /// <summary>
        /// Remove 命令主流程：提示用户选取本层物体，成功则交派生类移出。
        /// </summary>
        /// <remarks>由 BlockRemoveCommand 调用；内部阻塞式取交互。用户取消或空选时不产生任何文档改动。</remarks>
        public void PerformRemove()
        {
            RhinoApp.WriteLine(Localize.RemoveObjectsToParentLevel);

            Result result = GetObjectsToRemove(out RhinoObject[] toRemoveObjs);
            if (result == Result.Success) RemoveObjectsToOutside(toRemoveObjs);
        }
        /// <summary>默认过滤器：只有不属于 OutsideObjects 的物体才可被 Remove。</summary>
        bool CanRemoveObjectsFilter(RhinoObject obj, GeometryBase geo, ComponentIndex componentIndex)
        {
            return (!m_Owner.ProcessObjects.OutsideObjects.ContainsKey(obj.Id));
        }
        /// <summary>弹出 Rhino 物体选取框并返回选中物体；取消或空选返回 Result.Failure。</summary>
        private Result GetObjectsToRemove(out RhinoObject[] objects)
        {
            string prompt = Localize.SelectObjectsToRemove;
            GetObject getObject = new GetObject();
            getObject.SetCommandPrompt(prompt);
            getObject.SubObjectSelect = false;
            getObject.GroupSelect = true;
            getObject.ReferenceObjectSelect = false;
            GetObjectGeometryFilter filter = GetCanRemoveObjectsFilter;
            if (filter != null) getObject.SetCustomGeometryFilter(filter);
            GetResult result = GetResult.Option;
            while (result == GetResult.Option)
            {
                result = getObject.GetMultiple(1, 0);
            }
            List<RhinoObject> rObjs = new List<RhinoObject>();
            if (result != GetResult.Object || getObject.ObjectCount == 0)
            {
                objects = rObjs.ToArray();
                return Result.Failure;
            }
            for (int i = 0; i < getObject.ObjectCount; i++)
            {
                ObjRef objectRef = getObject.Object(i);
                if (objectRef != null)
                {
                    rObjs.Add(objectRef.Object());
                }
            }
            objects = rObjs.ToArray();
            return Result.Success;
        }
    }
}
