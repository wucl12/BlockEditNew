/*
 * 文件：BlockEditNew/Editor/Types/ObjectState.cs
 * 职责：物体在进入编辑前的显示状态快照（Locked / Normal / Hidden）。
 * 全局位置：ProcessObjectsControl 扫描外部物体时用 UtilsHelper.GetObjectState 记录到 OutsideObjects 字典；OutsideObjectsHelper 在切换显示模式或退出编辑时用它还原；FocusHelper 也用它备份/恢复 Focus 前状态。
 * 关键概念：与持久化的 InEditInfo.IsOutside_Locked / IsOutside_Normal / IsOutside_Hidden 一一对应，SetOutside 会把标志反推回本枚举。
 * 注意事项：本枚举不直接写入 3dm，但取值顺序被 switch 依赖，勿改变含义；进入编辑时记录的状态必须在 Save/Cancel 后原样还原。
 */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockEditNew.Editor.Types
{
    /// <summary>
    /// 外部物体在编辑开始前的显示状态，用于在编辑结束或切换显示模式时精确还原。
    /// </summary>
    /// <remarks>ProcessObjectsControl.SetOutside 从 InEditInfo.IsOutside_* 标志反推本枚举值。</remarks>
    enum ObjectState
    {
        // ---- 锁定：可见但不可选择/编辑 ----
        Locked = 0,
        // ---- 正常：可见且可编辑 ----
        Normal = 1,
        // ---- 隐藏 ----
        Hidden = 2,
    }
}