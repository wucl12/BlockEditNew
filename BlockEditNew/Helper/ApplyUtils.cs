/*
 * 文件：BlockEditNew/Helper/ApplyUtils.cs
 * 职责：为任意 IEnumerable<T> 提供一个极简的“遍历并施加副作用”扩展方法 Apply，替代手写 foreach。
 * 全局位置：纯工具，不参与编辑事务本身；被 UI/Menu/ButtonPainter 的按钮布局刷新、BlockHelper 的新增/移除撤销遍历、GroupHelper 的解组遍历等直接调用。
 * 关键概念：C# 扩展方法；即时（非延迟）枚举；只读遍历，返回 void，调用者用闭包捕获副作用。
 * 注意事项：与 LINQ 的惰性求值不同，Apply 在调用点同步跑完整段序列；Action 抛异常会中断遍历并向上传播；本方法不校验 sources 是否为 null。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 提供 <see cref="Apply{T}"/> 扩展方法，把“对集合里每个元素执行同一动作”写成一行链式调用；
    /// 它不构造新序列、不返回结果，纯粹是副作用工具，被 UI 与 Editor 的多个辅助类借用。
    /// </summary>
    static class ApplyUtils
    {
        /// <summary>
        /// 依次对 sources 中每个元素调用 ac，等价于 foreach (var x in sources) ac(x)，但可直接挂在任何 IEnumerable 上。
        /// </summary>
        /// <typeparam name="T">序列元素类型。</typeparam>
        /// <param name="sources">被遍历的序列；为 null 时会在 foreach 内部抛 NullReferenceException。</param>
        /// <param name="ac">对每个元素执行的回调；它对文档/UI 的副作用由调用者负责。</param>
        public static void Apply<T>(this IEnumerable<T> sources, Action<T> ac)
        {
            foreach (var source in sources) ac(source);
        }
    }
}
