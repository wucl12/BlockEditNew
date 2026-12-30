/*
 * 文件：BlockEditNew/UI/Menu/Preview_Block.cs
 * 职责：图块编辑层的预览实现：画定义包围盒、实例轴向（含“改原点”的新轴向预览）、同定义实例的灰色框，以及可选的子块名称标签。
 * 全局位置：BlockProcess 构造时创建并暴露为 ProcessPreview；InEditUI.LinkCurrentPreview 调 Init 填充数据，编辑中 InEditUI.UpdatePreivewBox 触发 UpdatePreivewBox 刷新范围框，InEditUI.PostDrawObjects 转发 PostDrawObjects 绘制；改原点流程通过 SetNewInstanceAxis 更新「将要生效的新原点」预览。
 * 关键概念：InstanceInfoHelper（DefinitionBoundingBox / InstanceBoundingBox / InstanceXform）、SameInstanceHelper（同定义实例的包围盒）、PreviewAxises（世界坐标轴示意）、PreviewNameTag（子块名称标签）。
 * 注意事项：instanceAxis 在构造时创建、必须在 Dispose 中释放；newInstanceAxis 可能为 null，所有使用点都要判空；名称标签只在 ShowSubBlockNames 打开时才重建。
 */
using System.Collections.Generic;
using System.Linq;
using BlockEditNew.Editor.Block;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.UI.Menu
{
    /// <summary>
    /// 图块编辑的预览：把被编辑实例的定义包围盒、实例轴向、同定义实例位置与子块名称画到视口上，
    /// 并在用户修改块原点时额外预览「新原点」的轴向。
    /// </summary>
    /// <remarks>
    /// 与 BlockProcess 一一对应，随其构造而创建、由 InEditUI.Clear 触发 Dispose。
    /// PreviewBox 的数据分两步填充：构造函数填实例盒，Init 再补同定义实例框与名称标签。
    /// </remarks>
    class Preview_Block : ProcessPreview_Base
    {
        /// <summary>本预览所属的图块编辑事务；Tag、物体集合与同名实例信息都从它取。构造后不再更换。</summary>
        readonly BlockProcess currentProcess;
        /// <summary>菜单标签：父层也是块编辑时为“嵌套块”，否则为“编辑块”，后缀 xN 表示文档中同定义实例的总数（含自己）。</summary>
        public override string Tag => (currentProcess.IsSameNestedEdit ? Localize.NestedBlock : Localize.EditBlock) + $" x{currentProcess.SameBlockHelper.AllDefinitionCount}";
        /// <summary>是否绘制子块（编辑范围内嵌套实例）的名称标签，取自设置 ShowSubBlockNames；Init 时读一次。</summary>
        bool m_DrawSubBlockNameTag = false;

        /// <summary>被编辑实例当前的坐标系指示（按 InstanceXform 摆放），始终存在。</summary>
        readonly PreviewAxises instanceAxis;
        /// <summary>改原点时预览的「新原点」坐标系；没有改动时为 null，因此使用前必须判空。</summary>
        PreviewAxises newInstanceAxis;

        /// <summary>编辑范围内的嵌套实例名称标签；ShowSubBlockNames 关闭时为 null，绘制前必须判空。</summary>
        PreviewNameTag[] m_NameTags;
        /// <summary>
        /// 绑定图块编辑事务，并用实例信息立即初始化范围框与轴向；此时还没有「同定义实例」的数据。
        /// </summary>
        /// <param name="process">本层图块编辑事务，非空。</param>
        /// <remarks>副作用：创建常驻的 PreviewAxises（持有 DisplayMaterial 与 Mesh），必须由 Dispose 释放。</remarks>
        public Preview_Block(BlockProcess process) : base(process)
        {
            currentProcess = process;
            var info = process.InstanceInfo;
            PreviewBox.SetInstanceBox(info.DefinitionBoundingBox, info.InstanceBoundingBox, info.InstanceXform);
            instanceAxis = new PreviewAxises(info.InstanceXform);
        }
        /// <summary>
        /// 进入图块编辑后的初始化：读取“显示子块名称”设置（需要时据当前可保存物体建立名称标签），
        /// 并把同定义实例的包围盒交给范围框，供“同名块显示”模式画灰框。
        /// </summary>
        public override void Init()
        {
            m_DrawSubBlockNameTag = SettingsManager.Get(CustomSettings.ShowSubBlockNames);
            if (m_DrawSubBlockNameTag) SetNameTags(currentProcess.ProcessObjects.AllCanSaveObjects());
            PreviewBox.SetSameInstance(currentProcess.SameBlockHelper.SameDefinitionBoundingBoxes);
        }
        /// <summary>
        /// 用当前可保存物体重算范围框与按钮锚点；若开启了子块名称显示，同时重建名称标签，避免标签停留在已删除的实例上。
        /// </summary>
        /// <remarks>由 InEditUI 在物体增删、视图变化或解除 UI 暂停后调用，可能非常频繁，因此这里不做多余分配。</remarks>
        public override void UpdatePreivewBox()
        {
            RhinoObject[] objs = currentProcess.ProcessObjects.AllCanSaveObjects();
            PreviewBox.UpdateMenuLocationPoints(objs);
            if (m_DrawSubBlockNameTag) SetNameTags(objs);
        }
        /// <summary>
        /// 设置/清除「改原点」预览用的新坐标系：传入合法变换时替换旧的新轴向对象，传入无效变换则只清除。
        /// </summary>
        /// <param name="xForm">新原点对应的实例变换；<c>IsValid</c> 为 false 时表示取消预览。</param>
        /// <remarks>副作用：会 Dispose 上一次的 newInstanceAxis，避免反复改原点时泄漏 DisplayMaterial 与 Mesh。</remarks>
        public void SetNewInstanceAxis(Transform xForm)
        {
            newInstanceAxis?.Dispose();
            newInstanceAxis = xForm.IsValid ? new PreviewAxises(xForm, true) : null;
        }
        /// <summary>从给定的物体集合中筛出嵌套的 InstanceObject，为每个实例建立一个名称标签（标签位置由定义索引决定，同一实例位置稳定）。</summary>
        /// <param name="objs">当前可保存物体；非实例对象会被忽略。</param>
        /// <remarks>每次调用都整体替换 m_NameTags；NameTag 只是显示数据，不需要 Dispose。</remarks>
        void SetNameTags(IEnumerable<RhinoObject> objs)
        {
            List<PreviewNameTag> nameTags = new List<PreviewNameTag>();
            foreach (InstanceObject instance in objs.Where(x => x is InstanceObject).Cast<InstanceObject>())
            {
                nameTags.Add(new PreviewNameTag(instance));
            }
            m_NameTags = nameTags.ToArray();
        }
        /// <summary>绘制本层叠加内容：子块名称标签、当前实例轴向、以及（若有）新原点预览轴向。</summary>
        /// <remarks>每帧调用，只读文档；m_NameTags 与 newInstanceAxis 都可能为 null，故先判空。</remarks>
        public override void PostDrawObjects(DrawEventArgs e)
        {
            if (m_NameTags != null)
            {
                foreach (PreviewNameTag tag in m_NameTags)
                {
                    tag.Draw(e);
                }
            }
            instanceAxis?.Draw(e);
            newInstanceAxis?.Draw(e);
        }
        /// <summary>释放两个轴向预览对象（base.Dispose 目前为空实现，但按契约仍先调用）。</summary>
        /// <remarks>instanceAxis 必然存在；newInstanceAxis 可能为 null，用 ?. 释放。</remarks>
        public override void Dispose()
        {
            base.Dispose();
            instanceAxis.Dispose();
            newInstanceAxis?.Dispose();
        }
    }
}
