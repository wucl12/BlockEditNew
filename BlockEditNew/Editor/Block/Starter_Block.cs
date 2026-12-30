/*
 * 文件：BlockEditNew/Editor/Block/Starter_Block.cs
 * 职责：图块编辑的入口校验器——在创建 BlockProcess 之前取得待编辑的 InstanceObject，并挡掉所有“不能进入编辑”的情况。
 * 全局位置：由 BlockEditNewCommand / BlockEditNewCommand_Override 的 RunCommand（用户执行 BlockEditNew/BlockEdit 命令，或双击图块）调用；返回 Success 后调用方才 new BlockProcess(doc, instanceObject) 并 Init()，返回 Failure/Cancel 时不会创建任何编辑事务。
 * 关键概念：InstanceObject 实例 / InstanceDefinition 定义、InstanceXform、ProcessStack.CurrentProcess.CurrentEditSpace（ModelSpace/PageSpace）、InstanceDefinitionUpdateType（只有 Static 才就地编辑）、ProcessStack.GetInEditingDefinitionIndexes（防止编辑父层正在编辑的定义）。
 * 注意事项：只负责“选谁 + 能不能编辑”，本身不修改本文档；但链接块分支会启动外部 Rhino、用 explorer.exe 定位源文件，并在 SourceArchive 为空时因 new FileInfo("") 抛异常；方法末尾的 instanceObject 判空是历史遗留死代码。
 */

using System.Collections.Generic;
using BlockEditNew.Editor.Block.BlockHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace BlockEditNew.Editor.Block
{
    /// <summary>
    /// 图块编辑入口的静态辅助类：唯一职责是从用户选择/交互拾取中确定要编辑的 <see cref="InstanceObject"/>，
    /// 并在进入编辑事务前完成前置校验（空间一致、变换可逆、链接块、是否已在编辑同一定义）。
    /// </summary>
    /// <remarks>
    /// 无状态、纯静态；它不创建 <see cref="BlockProcess"/>，编辑事务由调用方启动。
    /// 所有拒绝路径只写命令行/弹窗并返回失败，不抛异常。术语：Instance = 实例对象，Definition = 图块定义。
    /// </remarks>
    static class Starter_Block
    {
        /// <summary>
        /// 取得待编辑的图块实例。先弹出 “Select block to edit” 提示并只允许选择 InstanceReference（同时启用预选），
        /// 随后依次校验：是否选中、是否为图块实例、与当前编辑层是否处于同一空间、实例变换是否可逆、
        /// 定义是否为可就地编辑的 Static 类型、以及该定义是否已在当前编辑栈中（防止“编辑自己”）。
        /// </summary>
        /// <returns>
        /// <c>Result.Success</c>：instanceObject 有效，调用方可以进入编辑；
        /// <c>Result.Failure</c>：用户取消、选错对象或实例变换不可逆；
        /// <c>Result.Cancel</c>：链接块需要到外部文件编辑，或该定义已处于编辑栈中（属于“正常拒绝”，不是错误）。
        /// </returns>
        /// <remarks>
        /// 副作用：会弹出拾取界面、可能写命令行与模态对话框；链接块处理失败时会用 explorer.exe 定位源 .3dm 并弹出可编辑的错误框。
        /// 进入编辑前不对文档做任何修改；嵌套编辑时要求 Space 一致，但栈为空（首次进入）时不做此限制。
        /// </remarks>
        public static Result GetBlockToEdit(RhinoDoc doc, out InstanceObject instanceObject)
        {
            instanceObject = null;
            GetObject getObject = new GetObject();
            getObject.SetCommandPrompt(Localization.LocalizeString("Select block to edit", 23));
            getObject.GeometryFilter = ObjectType.InstanceReference;
            getObject.ReferenceObjectSelect = false;
            getObject.EnablePreSelect(true, true);

            GetResult result = getObject.Get();

            if (result != GetResult.Object)
            {
                RhinoApp.WriteLine(Localization.LocalizeString("Selected object is not a block instance", 25));
                return Result.Failure;
            }
            ObjRef objectRef = getObject.Object(0);
            if (objectRef == null)
            {
                RhinoApp.WriteLine(Localization.LocalizeString("Nothing selected", 24));
                return Result.Failure;
            }
            instanceObject = (objectRef.Object() as InstanceObject);

            // 嵌套编辑时，新的一层必须与当前编辑层处于同一空间（模型空间 / 图纸空间），
            // 否则文档与视图上下文会错乱；栈为空（首次进入）时不做限制。
            if(ProcessStack.IsNotEmpty && ProcessStack.CurrentProcess.CurrentEditSpace != instanceObject.Attributes.Space)
            {
                RhinoApp.WriteLine(Localize.CannotEdittingAnotherModelSpace);
                Dialogs.ShowMessage(Localize.CannotEdittingAnotherModelSpace, Localize.Error);
                return Result.Failure;
            }
            if (!instanceObject.InstanceXform.TryGetInverse(out _))
            {
                RhinoApp.WriteLine(Localize.CannotEditBlock_TransformError);
                return Result.Failure;
            }
            // 非 Static 的定义（链接块）不能在当前文档内就地编辑：
            // 转交 EditLinkedBlockHelper 用外部 Rhino 打开源 .3dm，本命令随即结束。
            if (instanceObject.InstanceDefinition.UpdateType != InstanceDefinitionUpdateType.Static)
            {
                if (!EditLinkedBlockHelper.EditLinkedInstanceObject(instanceObject.InstanceDefinition, out bool update, out string error))
                {
                    string source = instanceObject.InstanceDefinition.SourceArchive;
                    System.IO.FileInfo info = new System.IO.FileInfo(source);
                    if (info.Exists)
                    {
                        System.Diagnostics.Process.Start(@"explorer.exe", "/select,\"" + info.FullName + "\"");
                    }
                    Dialogs.ShowEditBox(Localize.Warning, Localize.CannotEditLinkedBlock + "\r\n" + error, source, true, out _);
                }
                else
                {
                    if (update)
                    {
                        doc.InstanceDefinitions.RefreshLinkedBlock(instanceObject.InstanceDefinition);
                    }
                }
                return Result.Cancel;
            }
            //不能编辑自己的问题。
            // 若该实例的定义已出现在编辑栈的任意一层（父层正在编辑它），再进入会形成自引用嵌套，
            // 保存时会把定义写回自己，因此直接拒绝（返回 Cancel 而非 Failure）。
            HashSet<int> inEditingDefinitionIndex = ProcessStack.GetInEditingDefinitionIndexes();
            if (inEditingDefinitionIndex.Contains(instanceObject.InstanceDefinition.Index))
            {
                RhinoApp.WriteLine(Localize.CannotEditBlockInEditProcess);
                return Result.Cancel;
            }
            // 注意：走到这里 instanceObject 必然非空（此前已无条件解引用 instanceObject.InstanceXform），
            // 所以下面的兜底提示实际不可达，属于历史遗留代码。
            if (instanceObject != null)
            {
                return Result.Success;
            }
            RhinoApp.WriteLine(Localization.LocalizeString("Selected object is not a block instance", 25));
            return Result.Failure;
        }
    }
}
