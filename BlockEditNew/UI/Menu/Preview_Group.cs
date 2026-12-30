/*
 * 文件：BlockEditNew/UI/Menu/Preview_Group.cs
 * 职责：组编辑层的预览实现：只维护范围框与按钮锚点，不额外绘制任何内容。
 * 全局位置：GroupProcess 构造时创建并暴露为 ProcessPreview；Process_Base.Init 之后由 InEditUI.LinkCurrentPreview 调 Init（内部即刷新一次范围框），编辑中由 InEditUI.UpdatePreivewBox 反复刷新；PostDrawObjects 故意留空，叠加绘制交给 InEditUI 的范围框与按钮。
 * 关键概念：ProcessObjects.AllCanSaveObjects()（组内可保存物体，决定范围框）、按视图 CPlane 生效的包围盒（UpdatePreviewBoxFromObjectsInCPlane）、Tag（“编辑组 / 嵌套组”标签）。
 * 注意事项：活动视图可能为 null（编辑中直接关闭文档），UpdatePreivewBox 必须先判空返回，否则取 ActiveViewport 会抛异常。
 */
using BlockEditNew.Editor.Groups;
using BlockEditNew.Helper;
using Rhino.Display;
using Rhino.DocObjects;

namespace BlockEditNew.UI.Menu
{
    /// <summary>
    /// 组编辑的预览：组本身没有定义几何，所以这里不画任何东西，只把「当前组内可保存物体」的包围盒换算成范围框与按钮锚点。
    /// </summary>
    /// <remarks>
    /// 与 GroupProcess 一一对应，随其构造而创建；范围框按活动视口的 CPlane 计算，因此旋转视图后包围盒更贴合用户看到的方向。
    /// </remarks>
    class Preview_Group : ProcessPreview_Base
    {
        /// <summary>本预览所属的组编辑事务；Tag 与范围框数据都从它取。构造后不再更换。</summary>
        readonly GroupProcess currentProcess;
        /// <summary>绑定组编辑事务；范围框要等到 Init / UpdatePreivewBox 时才有数据。</summary>
        /// <param name="process">本层组编辑事务，非空。</param>
        public Preview_Group(GroupProcess process) : base(process)
        {
            currentProcess = process;
        }
        /// <summary>菜单左上角标签：父层也是组编辑时为“嵌套组”，否则为“编辑组”。</summary>
        public override string Tag => currentProcess.IsSameNestedEdit ? Localize.NestedGroup : Localize.EditGroup;
        /// <summary>
        /// 用组内全部可保存物体重算范围框与按钮锚点：先刷新菜单定位点，再按活动视口的 CPlane 计算包围盒。
        /// </summary>
        /// <remarks>若文档的活动视图已不存在（编辑过程中关闭视图/文档），直接返回并保留上一次的范围框数据。</remarks>
        public override void UpdatePreivewBox()
        {
            RhinoObject[] objs = currentProcess.ProcessObjects.AllCanSaveObjects();
            PreviewBox.UpdateMenuLocationPoints(objs);
            if (currentProcess.Doc.Views.ActiveView is null)
            {
                return;// 当编辑中直接退出Doc，会导致view为null
            }
            PreviewBox.UpdatePreviewBoxFromObjectsInCPlane(currentProcess.Doc.Views.ActiveView.ActiveViewport, objs);
        }
        /// <summary>进入组编辑时的初始化：组没有额外内容要准备，刷新一次范围框即可。</summary>
        public override void Init()
        {
            UpdatePreivewBox();
        }
        /// <summary>组编辑不叠加任何自定义绘制（范围框由 InEditUI 统一画），保持空实现。</summary>
        public override void PostDrawObjects(DrawEventArgs e)
        {
            // nothing to draw in group edit
        }
    }
}