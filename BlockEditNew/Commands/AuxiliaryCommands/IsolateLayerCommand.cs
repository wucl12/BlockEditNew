/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs
 * 职责：提供“隔离图层 / 取消隔离图层”两个命令及其静态状态实现：只显示选中的图层，之后可一键还原。
 * 全局位置：独立辅助命令 IsolateLayers 与 UnIsolateLayers，由命令行或菜单按钮触发；不进入 ProcessStack 编辑流程。
 * 关键概念：IsolateLayerInfo 在首次隔离时把所有图层的 IsVisible 与当前层索引快照到静态字典，
 *           取消隔离时按快照回写；快照只记录“隔离前”一次状态。
 * 注意事项：快照是进程级静态字段，不写入 3dm、不随文档切换复位；
 *           连续隔离多次不会刷新快照，取消隔离会把可见性还原到第一次隔离前；
 *           输出信息为硬编码英文，未接入 Localize。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.AuxiliaryCommands
{
    /// <summary>
    /// Rhino 命令 "IsolateLayers"：隐藏所有未选中的图层，并把隔离前的状态交给 IsolateLayerInfo 保存。
    /// </summary>
    public class IsolateLayerCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public IsolateLayerCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("dd55ad72-c761-47a1-8dd3-84f03d9b6386");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static IsolateLayerCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "IsolateLayers"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "IsolateLayers";

        /// <summary>
        /// 命令入口：委托 IsolateLayerInfo.IsolateLayer 执行隔离；无论是否真正隔离都返回 Success。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.IsolateLayerCommand);
            IsolateLayerInfo.IsolateLayer(doc);
            return Result.Success;
        }
    }
    /// <summary>
    /// Rhino 命令 "UnIsolateLayers"：按 IsolateLayerInfo 中的快照恢复图层可见性与当前层索引，并清空快照。
    /// </summary>
    public class UnIsolateLayerCommand : Command
    {
        /// <summary>
        /// 保存当前命令对象到静态 Instance。
        /// </summary>
        public UnIsolateLayerCommand()
        {
            Instance = this;
        }
        public override Guid Id => new Guid("66ba8650-4b84-4881-bd15-568bc6e78753");
        /// <summary>命令单例，由构造函数写入。</summary>
        public static UnIsolateLayerCommand Instance { get; private set; }

        /// <summary>
        /// 命令英文名 "UnIsolateLayers"，外部契约，不可更改。
        /// </summary>
        public override string EnglishName => "UnIsolateLayers";

        /// <summary>
        /// 命令入口：委托 IsolateLayerInfo.UnIsolateLayer 还原隔离前状态。
        /// </summary>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.UnIsolateLayerCommand);
            IsolateLayerInfo.UnIsolateLayer(doc);
            return Result.Success;
        }
    }
    /// <summary>
    /// 隔离功能的静态状态与实现。用 StoredIsolateLayerInfo 保存“图层索引 → 隔离前可见性”，
    /// 用 CurrentLayerIndex 保存隔离前的当前层；仅在快照为空（首次隔离）时写入，取消隔离后清空。
    /// 这些状态存活于进程内存，不随文档序列化。
    /// </summary>
    static class IsolateLayerInfo
    {
        /// <summary>隔离前的当前层索引；-1 表示尚未记录。</summary>
        public static int CurrentLayerIndex = -1;
        /// <summary>隔离前各图层（按 Index）的可见性快照；Count 为 0 表示当前没有生效的隔离。</summary>
        public static Dictionary<int, bool> StoredIsolateLayerInfo = new Dictionary<int, bool>();
        /// <summary>
        /// 隔离实现：若当前没有快照，先记录所有图层可见性与当前层索引；随后只把选中的图层设为可见。
        /// 没有选中任何图层时只打印提示，不改变文档。
        /// </summary>
        /// <remarks>副作用：改写全部图层的 IsVisible；临时关闭重绘。</remarks>
        public static void IsolateLayer(RhinoDoc doc)
        {
            if (StoredIsolateLayerInfo.Count == 0)
            {
                foreach (Layer layer in doc.Layers)
                {
                    StoredIsolateLayerInfo[layer.Index] = layer.IsVisible;
                }
                CurrentLayerIndex = doc.Layers.CurrentLayerIndex;
            }
            if (doc.Layers.GetSelected(out List<int> layerIndices) && layerIndices.Count > 0)
            {
                doc.Views.RedrawEnabled = false;
                foreach (Layer layer in doc.Layers)
                {
                    layer.IsVisible = layerIndices.Contains(layer.Index);
                }
                doc.Views.RedrawEnabled = true;
                doc.Views.Redraw();
                RhinoApp.WriteLine($"Isolated {layerIndices.Count} layers");
            }
            else
            {
                RhinoApp.WriteLine("Please select layers to isolate");
            }
        }

        /// <summary>
        /// 取消隔离实现：按快照把每个图层的可见性恢复原值，并恢复当前层索引，最后清空快照。
        /// 快照为空时打印提示，不改变文档。
        /// </summary>
        /// <remarks>打印的 count 只统计可见性实际发生变化的图层，而非全部图层。</remarks>
        public static void UnIsolateLayer(RhinoDoc doc)
        {

            if (StoredIsolateLayerInfo.Count != 0)
            {
                int count = 0;
                doc.Views.RedrawEnabled = false;
                foreach (var kvp in StoredIsolateLayerInfo)
                {
                    Layer layer = doc.Layers.FindIndex(kvp.Key);
                    if (layer != null && layer.IsVisible != kvp.Value)
                    {
                        layer.IsVisible = kvp.Value;
                        count++;
                    }
                }
                if (CurrentLayerIndex > -1) doc.Layers.SetCurrentLayerIndex(CurrentLayerIndex, true);
                doc.Views.RedrawEnabled = true;
                doc.Views.Redraw();
                StoredIsolateLayerInfo.Clear();
                RhinoApp.WriteLine($"Unisolated {count} layers");
            }
            else
            {
                RhinoApp.WriteLine("No isolated layer info set before, please run IsolateLayers command first");
            }


        }
    }
}
