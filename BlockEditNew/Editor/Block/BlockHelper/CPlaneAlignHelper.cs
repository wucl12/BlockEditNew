/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/CPlaneAlignHelper.cs
 * 职责：进入图块编辑时把标准建模视口的 ConstructionPlane 临时对齐到图块实例平面，退出编辑时还原。
 * 全局位置：由 BlockProcess 构造时创建；PerformInit 调用 ApplyToCurrent 接管 CPlane，CleanAtLastOrFail 调用 Recover 还原，与一次 Block 编辑事务同生命周期。
 * 关键概念：m_BlockPlane 是 Plane.WorldXY 经 InstanceXform 变换得到的图块平面；m_OriginCplanes 以 viewport ID 为键保存进入编辑前的 CPlane，是还原的唯一依据。
 * 注意事项：只处理 StandardModelingViewport；受 SettingsManager.Get(CustomSettings.CPlaneAlignWithBlock) 开关控制，开关关闭时 ApplyToCurrent 不记录也不改视图；若编辑期间视口被新建或关闭、或用户手动改过 CPlane，还原结果可能与预期不符。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 管理图块编辑期间的视图 ConstructionPlane 对齐：把当前所有标准建模视口的 CPlane 切到图块实例平面，
    /// 并在退出编辑时按视口还原。它只影响视图显示，不修改任何文档几何或 Undo。
    /// </summary>
    /// <remarks>
    /// 与 BlockProcess 一一对应：ApplyToCurrent 在 PerformInit 中调用，Recover 在 CleanAtLastOrFail 中调用。
    /// 记录与还原都只在开关 CustomSettings.CPlaneAlignWithBlock 打开时才有效。
    /// </remarks>
    class CPlaneAlignHelper
    {
        readonly Plane m_BlockPlane;
        readonly Dictionary<Guid, Plane> m_OriginCplanes = new Dictionary<Guid, Plane>();
        /// <summary>
        /// 依据正在编辑的图块实例变换，预先算出世界坐标下的图块平面。
        /// </summary>
        /// <param name="owner">当前 BlockProcess，仅用于读取 InstanceInfo.InstanceXform。</param>
        public CPlaneAlignHelper(BlockProcess owner)
        {
            m_BlockPlane = Plane.WorldXY;//
            m_BlockPlane.Transform(owner.InstanceInfo.InstanceXform);
        }
        /// <summary>
        /// 若开关打开，则把所有标准建模视口的 ConstructionPlane 切换为图块平面；每个被改动的视口都以 viewport ID 为键备份原 CPlane，供 Recover 使用。
        /// </summary>
        /// <remarks>
        /// 副作用：修改视图的 ConstructionPlane（不进 Undo、不改文档）。平面视图只有在其 ZAxis 与图块平面平行时才切换，非平面视图一律切换。
        /// </remarks>
        public void ApplyToCurrent(RhinoDoc doc)
        {
            if (Settings.SettingsManager.Get(Settings.CustomSettings.CPlaneAlignWithBlock))
            {
                foreach (var view in doc.Views.Where(x => x.ActiveViewport.ViewportType == ViewportType.StandardModelingViewport))
                {
                    Plane plane = view.ActiveViewport.ConstructionPlane();
                    if (view.ActiveViewport.IsPlanView)
                    {
                        // 是平面视图
                        if (plane.ZAxis.IsParallelTo(m_BlockPlane.ZAxis) != 0)
                        {
                            // 平行于当前 Block
                            m_OriginCplanes[view.ActiveViewportID] = plane; 
                            view.ActiveViewport.SetConstructionPlane(m_BlockPlane);
                        }
                    }
                    else
                    {
                        m_OriginCplanes[view.ActiveViewportID] = plane;
                        view.ActiveViewport.SetConstructionPlane(m_BlockPlane);
                    }
                }
            }
        }

        /// <summary>
        /// 还原 ApplyToCurrent 记录过的视口 CPlane；没有记录过的视口保持原样。由 BlockProcess.CleanAtLastOrFail 在退出编辑时调用。
        /// </summary>
        public void Recover(RhinoDoc doc)
        {
            foreach (var view in doc.Views.Where(x => x.ActiveViewport.ViewportType == ViewportType.StandardModelingViewport))
            {
                if(m_OriginCplanes.TryGetValue(view.ActiveViewportID, out Plane plane))
                {
                    view.ActiveViewport.SetConstructionPlane(plane);
                }
            }
        }
    }
}
