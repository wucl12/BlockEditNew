/*
 * 文件：BlockEditNew/UI/Menu/ProcessPreview_Base.cs
 * 职责：编辑层预览的抽象基类：持有本层 Process 与共享的 PreviewBoundingBox，并定义预览的初始化、刷新与绘制契约。
 * 全局位置：BlockProcess / GroupProcess 在构造时 new 出 Preview_Block / Preview_Group 并暴露为 ProcessPreview；Process_Base.Init 之后由 InEditUI.LinkCurrentPreview 调用 Init()，绘制由 InEditUI.PostDrawObjects 转发 PostDrawObjects，范围框刷新由 InEditUI.UpdatePreivewBox 转发 UpdatePreivewBox，退出时 InEditUI.Clear 调用 Dispose。
 * 关键概念：PreviewBoundingBox（范围框 / 按钮锚点 / 缩放盒）、Tag（菜单左上角的模式标签文案）、IDisposable（释放范围框内申请的显示资源）。
 * 注意事项：文件内的 #warning 说明 PreviewBox 的分类职责尚未理清，是刻意留下的技术债；UpdatePreivewBox 的拼写（Preivew）已是对外契约，不要改名。
 */
using System;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.UI.Elemets;
using Rhino.Display;

namespace BlockEditNew.UI.Menu
{
    /// <summary>
    /// 一层编辑事务的视口预览抽象：把「本层要画什么」与「按钮 / 范围框怎么画」解耦。
    /// 子类只需给出 Tag、刷新范围框数据，并绘制本层特有的内容（如块轴向、子块名称标签）。
    /// </summary>
    /// <remarks>
    /// 生命周期与本层 Process 一致：Process 构造时创建，Init 时初始化，编辑过程中被反复刷新，退出时由 InEditUI.Clear 调用 Dispose。
    /// 所有成员都假定运行在 Rhino UI 主线程；Dispose 之后不应再触发绘制。
    /// </remarks>
    abstract class ProcessPreview_Base : IDisposable
    {
        /// <summary>被预览的那一层编辑事务；预览的所有数据（物体集合、显示模式、改名状态）都从它取。构造后不再更换。</summary>
        readonly Process_Base currentProcess;
        /// <summary>菜单左上角的模式标签（如 “编辑图块 / 嵌套块 / 编辑组”），由 ButtonPainter 取来更新 TagButton。</summary>
        public abstract string Tag { get; }
#warning PreviewBoundingBox 应该分类写。这里不清楚。以后重写
        /// <summary>
        /// 本层预览共用的范围框：既负责在视口里画虚线包围盒与同名实例框，也是按钮菜单的定位锚点。
        /// 由子类在 Init/UpdatePreivewBox 中填充数据，InEditUI 在 CalculateBoundingBox 里取它的 ZoomBoundingBox 参与视口缩放范围。
        /// </summary>
        public PreviewBoundingBox PreviewBox { get; } 
        /// <summary>本预览所属的编辑事务；ButtonControl、ShowHideMode 等通过它取得当前层的状态。</summary>
        public Process_Base CurrentProcess => currentProcess;
        /// <summary>绑定要预览的编辑事务，并立即创建范围框对象（此时还没有任何几何数据，需子类 Init 填充）。</summary>
        /// <param name="process">本层编辑事务；调用方（BlockProcess / GroupProcess 的构造函数）保证非空。</param>
        public ProcessPreview_Base(Process_Base process)
        {
            currentProcess = process;
            PreviewBox = new PreviewBoundingBox(process);
        }
        /// <summary>重新计算范围框与按钮锚点。物体增删、视图切换、解除 UI 暂停后由 InEditUI 触发，实现必须容忍物体已被删除。</summary>
        public abstract void UpdatePreivewBox();
        /// <summary>绘制本层特有的叠加内容（块轴向、同名实例、子块名称标签等）；由 InEditUI.PostDrawObjects 每帧调用，必须只读。</summary>
        public abstract void PostDrawObjects(DrawEventArgs e);
        /// <summary>进入本层编辑后的第一次初始化：读取设置、填充范围框与子块名称标签。由 InEditUI.LinkCurrentPreview 在接管预览时调用一次。</summary>
        public abstract void Init();
        /// <summary>
        /// 释放本层预览占用的资源；基类默认什么都不做，子类应重写并在末尾调用 base.Dispose()，再由 InEditUI.Clear 负责调用。
        /// </summary>
        /// <remarks>注意：默认实现不会释放 PreviewBoundingBox，具体释放由各子类自行处理。</remarks>
        public virtual void Dispose()
        {
        }
    }
}