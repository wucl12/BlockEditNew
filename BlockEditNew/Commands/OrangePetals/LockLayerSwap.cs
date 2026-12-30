/*
 * 文件：BlockEditNew/Commands/OrangePetals/LockLayerSwap.cs
 * 职责：整体翻转“除当前图层外”所有可见且有效图层的锁定状态（锁定↔解锁）。
 * 全局位置：独立小工具，不参与编辑事务；用户在命令行/菜单触发，命令直接改 doc.Layers 并逐层提交。
 * 关键概念：CurrentLayerIndex 作为例外图层不参与翻转；SetPersistentLocking 把 IsLocked 同步为持久锁定；Layers.Modify(layer, layer.Index, true) 静默提交。
 * 注意事项：ActiveCount < 2 或可用图层 < 2 时直接返回 Result.Nothing；“激活图层”按 Rhino 语义指当前/展开状态的可见图层，不是全部图层；已有的逐行中文注释予以保留。
 */
using System;
using System.Linq;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// 命令：把除当前图层外的所有可见有效图层锁定状态取反，常用于“只留当前层可编辑”的工作流。
    /// </summary>
    public class LockLayerSwap : Command
    {
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName => "LockLayerSwap";
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("67c351bd-abd9-4f03-b984-4e8fd5ab6232");
        /// <summary>
        /// 命令入口：先校验激活图层数与可用图层数，再对当前图层之外的每个可见有效图层翻转 IsLocked 并持久化。
        /// 前置条件不满足或无需操作时返回 Result.Nothing，正常翻转完成返回 Result.Success。
        /// </summary>
        /// <remarks>副作用：修改图层表的锁定状态，会影响文档中物体的可选中性。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // 记录用户操作（插件内部的功能追踪）
            Usage.Mark(UI.Elemets.ButtonType.LockLayerSwap);

            // 预检查1：确保有足够多的激活图层
            // 这里的ActiveCount指的是被标记为激活状态的图层数量
            if (doc.Layers.ActiveCount < 2)
            {
                RhinoApp.WriteLine("Active layer count is less than 2 to swap locked states");
                return Result.Nothing; // 不执行任何操作，返回"无操作"结果
            }

            // 获取可进行锁定状态交换的图层
            //    筛选条件：
            //    - 图层可见（IsVisible）
            //    - 图层有效（IsValid）
            //    - 图层未被删除（!IsDeleted）
            //    - 图层不是参考图层（!IsReference）
            Layer[] layersCanSwap = doc.Layers
                .Where(x =>
                    x.IsVisible &&
                    x.IsValid &&
                    !x.IsDeleted &&
                    !x.IsReference)
                .ToArray(); // 转换为数组以便后续操作

            // 预检查2：确保至少有2个符合条件的图层
            if (layersCanSwap.Length < 2)
            {
                RhinoApp.WriteLine("There must be at least 2 visible and valid layer to swap locked states");
                return Result.Nothing;
            }

            // 获取当前激活图层的索引
            //    这个图层将作为"例外"图层，其锁定状态不会被改变
            int currentIndex = doc.Layers.CurrentLayerIndex;

            // 遍历所有符合条件的图层，切换它们的锁定状态
            foreach (Layer layer in layersCanSwap)
            {
                // 排除当前激活的图层
                if (layer.Index != currentIndex)
                {
                    // 切换锁定状态：如果锁定则解锁，如果未锁定则锁定
                    layer.IsLocked = !layer.IsLocked;
                    // 将 Lock 的状态设置为持久化锁定
                    layer.SetPersistentLocking(layer.IsLocked);
                    // 将修改后的图层状态提交到文档
                    // 参数说明：
                    // - layer: 修改后的图层对象
                    // - layer.Index: 图层的索引位置
                    // - true: 启用安静模式，不显示提示信息
                    doc.Layers.Modify(layer, layer.Index, true);
                }
            }

            // 命令执行成功
            return Result.Success;
        }

    }
}
