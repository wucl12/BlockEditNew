# 已知问题与技术债

[English](../en/KNOWN_ISSUES.md) | **中文**

> 本文件记录当前已知的问题、刻意保留的技术债与工程缺口。解决后请更新对应条目，并写清验证方式（Rhino 版本 / 操作 / 结果）。

严重度：**高** = 会损坏数据或阻断构建；**中** = 影响功能或维护效率；**低** = 体验/整洁度。

## A. 构建与工具链

### A1. 中 — `dotnet` 无法构建 `net48`（MSB3823）

- 位置：[BlockEditNew.csproj](../../BlockEditNew/BlockEditNew.csproj) 的 `System.Resources.Extensions` 引用。
- 现象：`error MSB3823: 非字符串资源要求将属性 GenerateResourceUsePreserializedResources 设置为 true`。
- 影响：命令行与 CI 需使用 VS MSBuild；不利于将来接入自动化。
- 建议：加 `<GenerateResourceUsePreserializedResources>true</...>` 并回归验证，或明确只支持 VS 构建。

### A2. 低 — 程序集版本元数据不一致

- `<Version>1.0` 与 `AssemblyVersion` / `FileVersion` 的 `2.0.0.0` 不一致（见 [BlockEditNew.csproj](../../BlockEditNew/BlockEditNew.csproj)）。
- 更新检查使用 `Version.cs` 中的 `yyyy.MM.dd.HHmm` 日期版本；可统一或明确其他版本的用途。

## B. 刻意保留的技术债（`#warning`）

代码中有 5 处警告标记（分布在 4 个文件），是作者刻意留下的技术债；改动相关文件时应评估是否一并处理：

| 位置 | 内容 |
| --- | --- |
| [ProcessPreview_Base.cs:29](../../BlockEditNew/UI/Menu/ProcessPreview_Base.cs#L29) | `PreviewBoundingBox 应该分类写。这里不清楚。以后重写` |
| [SaveBlockHelper.cs:54](../../BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs#L54) | `WIP Check Invalid Objects` |
| [SaveBlockHelper.cs:77](../../BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs#L77) | `需要考虑，是否清除所有层，还是只是这一层` |
| [AddHelper_Group.cs:165](../../BlockEditNew/Editor/Groups/GroupHelper/AddHelper_Group.cs#L165) | `WIP 已知BUG，需要处理一下多层的Group的移除GroupIndex` |
| [KeepGroupInUndoHelper.cs:45](../../BlockEditNew/Editor/Groups/GroupHelper/KeepGroupInUndoHelper.cs#L45) | 所有 Group 中的 Undo 操作都会触发该 Event，注意影响面 |

> `net7.0` 目标把 `WarningLevel` 设为 `0`，只有 `net48` 构建会显示这些警告。

## C. 未完成的命令

以下命令带有 `// TODO: complete command`，属于已实现但不完整/待复核的状态：

| 命令 | 位置 |
| --- | --- |
| `BlockInCPlane` | [BlockInCPlaneCommand.cs:77](../../BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs#L77) |
| `BlockReset` | [BlockResetCommand.cs:68](../../BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs#L68) |
| `BlockToGroup` | [BlockToGroupCommand.cs:53](../../BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs#L53) |
| `BlockSelectedObjects` | [BlockSelectedObjects.cs:96](../../BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs#L96) |
| `GroundObjects` | [GroundObjectsCommand.cs:65](../../BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs#L65) |
| `ShowObjectInfoOnScreen` | [ShowObjectInfoOnScreen.cs:222](../../BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs#L222) |

> 这些命令在 [COMMANDS](../COMMANDS.md) 中也标注为 `unfinished`。

## D. 待复核的潜在风险

### D1. 待复核 — `MachineId.GetMachineWin` 可能抛 NullReferenceException

- 位置：[MachineId.cs:52](../../BlockEditNew/Helper/MachineId.cs#L52)：`key0.GetValue("MachineGuid").ToString()`。若注册表键存在但值缺失，会抛异常。
- 影响：`UsageBootstrap.GetUserId()` 会捕获它并让统计的 `UserId` 为空（统计仍可上报）；版本检查使用公开静态 JSON，不受影响。

### D2. 低 — `Localize` 的初始化标志疑似写反

- 位置：[Localize.cs:49](../../BlockEditNew/Helper/Localize.cs#L49)：getter 内 `_needInit = true;`，看起来应为 `false`。
- 影响：每次访问都会重新判断语言，功能上无害但属逻辑瑕疵。

## E. 隐私与安全

见 [OPEN_SOURCE](OPEN_SOURCE.md)。要点：

- 使用统计通过 HTTPS + gzip 发送功能编号/次数、每日 `active`、插件与 Rhino 版本、平台、随机安装 UUID 和可选的哈希设备标识；首次加载或协议版本变化时显示同意窗口，同意前不发送统计也不请求 `update.json`；选择不同意即关闭联网，本地功能仍可用，之后不再重复询问（除非删除 `usage-consent.state` 或协议版本变化）。同意后可按 MIT 许可修改或移除 `Helper/Usage/`，步骤见 OPEN_SOURCE 2.4。
- 版本检查/公告通过 HTTPS GET 公开的 `https://wucl12.cn/BlockEditNew/update.json`，不带任何标识、Cookie 或请求体；单条全局公告，不按人/按次统计。
- 公告里的 URL 只允许 https 绝对地址；`AttentionRaiser` 在 `Process.Start` 前再次校验 https；目前没有域名白名单。
- 仓库内没有密钥或凭据。

## F. 工程流程缺口

| 缺口 | 影响 | 建议 |
| --- | --- | --- |
| 没有单元测试 | 回归全靠人工 | 至少把纯逻辑（版本比较、清单解析、命名模式）抽出来做小测试 |
| 没有 CI | 构建/兼容性靠自觉 | 先加一个「VS MSBuild 构建 net48 + net7.0」的流水线 |
| 源码编码/换行无自动化约束 | 易被编辑器改坏 | 可考虑 `.editorconfig`（需先确认不引入额外风格变更） |

## G. 明确「不是 bug」的行为

- **组的「取消」等于保存**：[GroupProcess.PerformCancel](../../BlockEditNew/Editor/Groups/GroupProcess.cs#L77) 直接调用 `PerformSave()`。这是有意设计，请不要「修复」。
- **旧版 Rhino 上命令名为 `BlockEdit`**：由 [CompatibleHelper.NeedToHack](../../BlockEditNew/Helper/CompatibleHelper.cs#L12) 决定，是兼容策略而非笔误。
