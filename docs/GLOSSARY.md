# 术语表 / Glossary

本表统一中英文术语与代码标识，供维护者、协作者与 AI Agent 使用。
This table maps domain terms to their code identifiers, for maintainers, contributors and AI agents.

| 中文 | English | 说明 / Notes | 代码位置 / Code |
| --- | --- | --- | --- |
| 图块 | Block | Rhino 的可复用几何集合 | Rhino `InstanceDefinition` |
| 实例 | Instance | 图块在模型中的一次引用 | `InstanceObject` |
| 定义 | Definition | 图块的实际几何内容 | `InstanceDefinition` |
| 图块原点 | Block origin | 图块的对齐基准点 | `OriginHelper_Block`、`BlockOriginPoints` |
| 唯一化 | Make unique | 复制定义使实例独立 | `BlockUniqueCommand`、`MakeUnique` |
| 组 | Group | Rhino 的物体分组（仅属性） | `GroupProcess` |
| 炸开 | Explode | 把实例展开为真实物体 | `ExplodeHelper_Block` |
| 编辑进程 | Process | 一次进入编辑的事务 | `Process_Base` |
| 编辑栈 | Process stack | 嵌套编辑层级 | `ProcessStack` |
| 物体记账 | Edit info / bookkeeping | 记录每个物体在本层的状态 | `EditInfoControl`、`ObjInfo` |
| 编辑信息标志 | Edit-info flags | 按位标记物体的编辑状态 | `InEditInfo` |
| 物体信息 | Object info | 单个物体在某一层的记账 | `ObjInfo`、`ObjInfo_Stack` |
| 用户数据 | User data | Rhino 附着在物体/文档上的自定义数据 | `BlockEditUserData` |
| 外部物体 | Outside object | 编辑时不属于当前图块/组的物体 | `OutsideObjectsHelper`、`ObjectState` |
| 添加为剪切 | Add as cut | 从外部剪切进编辑内容 | `InEditInfo.IsOutsideAsCut` |
| 保持隐藏/锁定 | Keep hidden / locked | 退出编辑后应维持的状态 | `InEditInfo.KeepHidden` / `KeepLock` |
| 崩溃恢复 | Crash recovery | 打开含未完成编辑的文件时重建编辑态 | `RecoverHelper`、`InitFromCrash` |
| 3dm 块码 | 3dm chunk code | 自建文档块的标识 | `1034458275u` |
| 撤销序列号 | Undo serial number | 用于配对打开/保存的 Undo | `UndoHelper` |
| 菜单按钮 | Menu button | 视口内的编辑按钮 | `ButtonControl`、`ButtonPainter` |
| 按钮类型 | Button type | 按钮标识兼统计编号 | `ButtonType` |
| 预览 | Preview | 编辑时的范围框/名称绘制 | `Preview_Block`、`Preview_Group` |
| 显示管道 | Display conduit | Rhino 的视口绘制扩展点 | `InEditUI` |
| 工作平面 | CPlane | 构造平面；打开图块时可自动对齐 | `CPlaneAlignHelper` |
| 模型空间 | Model space | 常规建模空间 | `ActiveSpace.ModelSpace` |
| 布局空间 | Page space | 图纸/布局与细节视图 | `ActiveSpace.PageSpace` |
| 兼容 hack | Compatibility hack | 旧版 Rhino 接管原生命令 | `CompatibleHelper.NeedToHack` |
| 使用统计 | Usage | 功能使用计数（PluginStats，HTTPS 上报）；门面为 `Usage.Mark` | `Helper/Usage.cs`、`Helper/Usage/`、`PluginStats/` |
| 更新检查 | Update check | 通过 HTTPS 读取公开静态 JSON（`update.json`）检查新版本与全局公告；不带标识 | `Helper/UpdateCheck/` |
| 提示消息 | Attention message | 公开 `update.json` 下发、弹给用户的消息 | `AttentionRaiser` |
| 独立工具集 | OrangePetals | 与编辑流程无关的杂项命令命名空间 | `Commands/OrangePetals/` |
| 范围框 | Bounding box | 编辑预览的包围盒 | `PreviewBoundingBox` |
