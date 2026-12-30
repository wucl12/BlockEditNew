# 架构说明

[English](../en/ARCHITECTURE.md) | **中文**

本文描述 BlockEditNew 的运行流程与核心数据结构。文件路径均相对于 `BlockEditNew/` 项目目录。

## 1. 总体思路

Rhino 原生的图块编辑会「炸开」实例、让用户改定义，再用 `BlockEdit` 收尾；组编辑则依赖 `Group` 属性。BlockEditNew 在两者之上构建了一个**可嵌套的编辑事务**：

1. 用一个**进程栈**（`ProcessStack`）表示当前打开了哪些层（块中块、块中组、组中组）。
2. 用一个**逐物体记账系统**（`InEditInfo` + `ObjInfo`，存在 Rhino UserData 中）记录「这个物体在当前层是新加的/改过的/外部的/要隐藏的……」。
3. 用一个 `DisplayConduit`（`InEditUI`）在视口上画按钮菜单与预览。
4. 保存时把这些记账信息重新合并回图块定义 / 组，取消时回滚；并通过自建 3dm chunk 支持崩溃恢复。

## 2. 运行生命周期

```text
Rhino 启动
  └─ BlockEditNew_Plugin.OnLoad        (CompatibleHelper.NeedToHack 时提前加载)
       ├─ MouseClickWatcher.Enabled = true
       │    ├─ 双击图块/组 → Starter_Block / Starter_Group
       │    │     └─ BlockProcess / GroupProcess  (Process_Base)
       │    │           ├─ Init()              进入编辑事务
       │    │           │    ├─ ProcessStack.Push
       │    │           │    ├─ ProcessObjects.ScanObjects
       │    │           │    ├─ PerformInit()  炸开/隐藏/原点/对齐/统计
       │    │           │    └─ InEditUI.LinkCurrentPreview
       │    │           ├─ Save() / Cancel()   结束事务
       │    │           │    └─ EnsureQuit → ProcessStack.Pop
       │    │           └─ InitFromCrash()     打开文件时的恢复路径
       │    └─ 双击空白 / Esc → BlockSaveCommand / EscapeHelper
       └─ UsageBootstrap.Install()       到 Rhino 空闲时检查同意状态；同意后才启动 PluginStats 与 UpdateChecker
```

`BlockEditNew_Plugin.OnShutdown` 先调用 `UpdateChecker.Stop()` 停止版本检查定时器，再调用 `UsageBootstrap.Shutdown()`：停止统计、最多等 3 秒发出待发批次并释放客户端。

## 3. 模块地图

| 目录 | 职责 |
| --- | --- |
| `BlockEditNew_Plugin.cs` | 插件入口；3dm 读写；崩溃恢复的入口 |
| `Editor/Stacks/` | `ProcessStack`、`Process_Base`：编辑事务与生命周期 |
| `Editor/Block/` | `BlockProcess` 及 `BlockHelper/`（炸开、保存、原点、同名实例、CPlane 对齐） |
| `Editor/Groups/` | `GroupProcess` 及 `GroupHelper/`（解组、改名、Undo 保组） |
| `Editor/EditInfo/` | 物体记账：`InEditInfo`、`ObjInfo`、`BlockEditUserData`、`ObjectWatcher`、`RecoverHelper` |
| `Editor/EditorHelper/` | `ProcessObjectsControl`、`EditInfoControl`、`UndoHelper`、`OutsideObjectsHelper` 等横切工具 |
| `Editor/Types/` | `EditType`、`GetEditInfoResult`、`ObjectState`、`ShowHideMode` 等枚举 |
| `Commands/EditorCommands/` | 编辑态按钮触发的命令（保存/取消/改名/改原点/唯一化…） |
| `Commands/AuxiliaryCommands/` | 图块↔组、图层、批量重命名等辅助命令 |
| `Commands/OrangePetals/` | 与编辑流程独立的杂项工具命令 |
| `UI/` | `InEditUI`（`DisplayConduit`）、`MouseClickWatcher`、`DebugPreview` |
| `UI/Menu/` | `ButtonControl`、`ButtonPainter`、`Preview_Block`、`Preview_Group` |
| `UI/Elemets/` | 按钮模型、`ButtonType` 枚举（同时是追踪编号） |
| `Settings/` | `SettingsManager` 与 `CustomSettings` |
| `Helper/` | `Localize`、`CommandSetting`、`CompatibleHelper`、`AttentionRaiser`、`Usage`（埋点门面）、`Verify`（版本状态）等 |
| `Helper/Usage/` | PluginStats 使用统计的实现（`UsageBootstrap`、`UsageSink`、`NoticeDialog`），可整体删除 |
| `Helper/UpdateCheck/` | 版本检查与公告（`UpdateChecker` 读公开静态 JSON，`NetInfo` 保存地址），可整体删除 |
| `PluginStats/` | PluginStats C# 客户端源码（HTTPS 统计），随插件一起编译 |

## 4. 核心概念

### 4.1 图块（Block）与实例（Instance）

Rhino 中一个图块由「实例对象（`InstanceObject`）」和「定义（`InstanceDefinition`）」组成。BlockEditNew 进入编辑时：

- 把实例炸开成真实物体（`ExplodeHelper_Block`），并在 `ProcessObjectsControl` 中登记；
- 隐藏实例引用（`BlockInstanceReferences`）；
- 插入一个锁定/隐藏的**原点物体**（`BlockOriginPoints`，`OriginHelper_Block`）来承载「块原点」；
- 保存时把这些物体重新写回定义（`SaveBlockHelper`）。

### 4.2 组（Group）

Rhino 组只是物体的属性集合。编辑时 `UngroupHelper_Group` 把组暂时解开，`KeepGroupInUndoHelper` 保证 Undo 过程中组关系不丢，保存时 `RecoverGroup` 重新成组。

### 4.3 进程与编辑栈

- `Process_Base` 是抽象基类，定义 `Init / Save / Cancel / InitFromCrash` 与一组 Hook（`PerformInit / PerformSave / PerformCancel / CleanAtLastOrFail`）。
- `ProcessStack` 是静态栈，栈底到栈顶就是编辑层级；`CurrentProcess`、`ParentProcess` 决定嵌套关系。
- 进入第一层时启用 `ObjectWatcher` 与 `InEditUI`；栈清空时关闭并清理。
- `IsSameNestedEdit` 用于区分「块中块」与「块中组」等追踪口径。

### 4.4 物体记账（EditInfo）

每个被编辑涉及的物体带一份 `BlockEditUserData`，其中包含 `ObjInfo_Stack`：按编辑层压入 `ObjInfo`。每个 `ObjInfo` 记录该层对它的 `InEditInfo` 位标志：

| 标志 | 含义 |
| --- | --- |
| `Exploded` | 本层炸开出来的物体 |
| `NewAdded` / `Modified` | 本层新增 / 修改 |
| `Outside` | 本层的外部物体 |
| `KeepHidden` / `KeepLock` | 需要保持隐藏 / 锁定 |
| `IsBlockInstanceReference` | 图块实例引用 |
| `IsBlockOriginPoint` | 本层的块原点 |
| `IsRemovedInEdit` | 本层移除、待保存时处理 |
| `IsOutsideAsCut` | 外部物体被「剪切进来」 |
| `From_OutsideAdded` | 从外部复制/移动进来的物体 |
| `IsGroupSourceObj` | 组的源物体 |

`EditInfoControl.CheckObjectEditInfo` 返回 `GetEditInfoResult`，用于判断一份 UserData 属于本层、父层、上一个物体，还是来自别的进程（粘贴/恢复场景）。

### 4.5 外部物体

编辑一个块时，文档里其它物体是「外部物体」。`OutsideObjectsHelper` 会按用户当前模式（正常/隐藏/锁定）应用状态，退出时恢复。相关标志见 `InEditInfo.IsOutside_*` 与 `ObjectState`。

### 4.6 Undo

`UndoHelper` 记录「进入编辑时的 Undo 序号」与「保存时的 Undo 序号」，并区分 `RecordUndoGeneral / RecordUndoAtSaving / ActiveUndo / DeleteInEditUndos / IncreaseUndoNumber`。`Process_Base` 还注册了自定义 Undo 事件：在编辑态撤销会触发 `Cancel()`。组另有一层 `KeepGroupInUndoHelper`。

### 4.7 界面与预览

`InEditUI` 继承 `DisplayConduit`，在 `PostDrawObjects / DrawOverlay` 中绘制 `Preview_Block` 或 `Preview_Group`（范围框、名称、按钮菜单）。命中测试由 `MouseClickWatcher` → `InEditUI.CaptureMouseDown/Up` → `ButtonControl` 完成；按钮命令通过 `RunCommandWhileEditing` 在正确的文档上执行。

### 4.8 设置

`SettingsManager` 把 `CustomSettings` 枚举当成**行号**，逐行写入纯文本文件：

- Windows：`%APPDATA%\McNeel\Rhinoceros\BlockEditNew\BlockEditNewSettings.txt`
- macOS：`~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew/BlockEditNewSettings.txt`

行格式为 `NNN_true` / `NNN_false`。因此**枚举数值是持久化契约**，废弃项只能保留占位。

### 4.9 本地化

`Helper/Localize.cs` 用 `Rhino.UI.Localization.CurrentLanguageId` 判断语言，以 `RunningInEnglish ? "EN" : "CN"` 的属性形式提供全部文案。中文语言 ID 列表为 2052/3076/5124/4100/1028。

### 4.10 联网与更新检查

联网代码分为两套，互不经过对方：

- **使用统计（PluginStats，HTTPS）**：每个按钮/命令调用门面 `Usage.Mark(ButtonType)`（64 个文件里共 71 处代码调用点：70 个直接引用 `ButtonType` 成员，另有 1 处经 `invokeType` 变量调用；数值仍是 `ButtonType` 本身）。只有用户明确同意（`usage-consent.state` 中 `version` 匹配当前协议且 `consent=agreed`）后，`UsageBootstrap` 才创建 `PluginStatsClient` 并把 `Usage.Sink` 指向 `UsageSink`，进而调用 `CountFeature(ushort)`；同意前不发送任何统计。每个本地日第一次计数会加入 `active` 并立即尝试上报；此后每 15 分钟合并一批；`OnShutdown` 时最多等 3 秒 `FlushAsync`。请求发往 `https://stats.wucl12.cn/v1/ingest`，gzip JSON；包含功能数值编号与次数、`active`、插件/Rhino 版本、平台、随机 install UUID、可选的设备标识（设备信息经 SHA-256 得到的 64 字符十六进制值；不发送原始信息），不含用户名、时区与语言。仅在 Rhino 启动后的首次空闲检查同意状态：未选择（或协议版本变化）时显示一次同意对话框（标题 + 短标题 + 可滚动完整说明 + 两个等宽按钮；直接关闭时先弹出“关闭即同意”确认，取消则保持对话框打开），文本在 `PluginStats/PluginStatsAgreement.cs`；已同意则启动统计与更新检查，已不同意则保持关闭，进入图块/组编辑时不再检查或弹窗。`notice_version` 与 `install_id` 保存在设置目录的 `pluginstats.state`，同意状态保存在同目录的 `usage-consent.state`。
- **版本检查与公告（公开静态 JSON，HTTPS）**：仅在用户同意统计后由 `UsageBootstrap` 调用 `UpdateChecker.Start()`，启动约 1 分钟后首查、之后每 30 分钟；未同意或不同意时不发起任何 `update.json` 请求。`UpdateChecker` 用 `HttpClient` GET `https://wucl12.cn/BlockEditNew/update.json`（`NetInfo.ManifestUrl`），不带任何标识、Cookie 或请求体。JSON 字段为 `plugin`、`latest`（15 位 `yyyy.MM.dd.HHmm`）与可选的单条 `notice`（`id`、`zh`、`en`、`url`）；`latest` 交给 `Verify`（UI 读取 `HasNewVersion` 等），公告交给 `AttentionRaiser`（按界面语言取 `zh`/`en`，缺则回退；同一 Rhino 会话按正文 MD5 去重；`url` 仅接受 https）。公告是全局单条，没有按人/按次的阅读统计。

`Usage` 门面、`IUsageSink`、`MachineId` 与 `Verify` 是公共层；删除 `Helper/Usage/` 并去掉 `OnLoad` 的 `UsageBootstrap.Install()` 与 `OnShutdown` 的 `UsageBootstrap.Shutdown()` 即可移除统计与同意门控（`Usage.Sink` 随之保持 `null`）；注意 `UpdateChecker` 目前由 `UsageBootstrap` 在同意后启动，移除 `Helper/Usage/` 前若仍需版本检查，须自行在 `OnLoad` 调用 `UpdateChecker.Start()`；删除 `Helper/UpdateCheck/` 时保留 `OnShutdown` 的 `UpdateChecker.Stop()` 或一并删除即可移除版本检查。细节见 [OPEN_SOURCE](OPEN_SOURCE.md)。

### 4.11 文档持久化与崩溃恢复

`BlockEditNew_Plugin` 在 `WriteDocument` 时，如果编辑栈非空，就往 3dm 里写一个自定义 chunk（码 `1034458275u`，主版本 1，次版本 0），内容只有 `ProcessStack.Count`。`ReadDocument` 打开文件时读出该数量，交给 `RecoverHelper.RecoverEditing(count)` 按层重建编辑态。`ShouldCallWriteDocument` 保证只有需要时才写。

## 5. 关键数据流

### 5.1 进入编辑（以图块为例）

1. `BlockEditNewCommand.RunCommand` → `Starter_Block.GetBlockToEdit` 取得实例。
2. `new BlockProcess(doc, instanceObject)` → `Init()`。
3. `ProcessStack.Push` 分配 `StackIndex` 与父进程。
4. `ProcessObjects.ScanObjects` 遍历文档，用 `EditInfoControl` 把每个物体分类进各个 `HashSet`（在编辑中、保持隐藏、保持锁定、外部等）。
5. `PerformInit`：清原点 → 应用外部状态 → 炸开并登记 → 隐藏实例引用 → 加原点 → 找同名实例 → CPlane 对齐 → `Usage.Mark`。
6. `InEditUI.LinkCurrentPreview` 接管绘制；注册 Esc 与文档事件。

### 5.2 保存 / 取消

- `Save`：暂停 `ObjectWatcher` → 清理文档事件 → `PerformSave` → `Usage.Mark(SaveTotal)` → `EnsureQuit`（`CleanAtLastOrFail` → 出栈 → 恢复父级预览 → 恢复 Undo → 重绘）。
- `Cancel` 同构，只是走 `PerformCancel`。
- 两条路径都用 `try/finally` 保证即使出错也出栈，避免卡在编辑态。

### 5.3 崩溃恢复

绘图/保存文件时写入栈深度；下次打开文件 → `ReadDocument` → `RecoverHelper` → 每层 `InitFromCrash`（不修改原物体，只重建记账）。用户可用 `BlockEditFromCrash` 命令继续。

## 6. 扩展点

- **新命令**：派生 `Rhino.Commands.Command`，见 [AGENTS](../../AGENTS.md) 的任务配方与 [COMMANDS](../COMMANDS.md)。
- **新按钮**：`ButtonType` + `UI/Menu`。
- **新设置**：`CustomSettings` 末尾追加。
- **新文案**：`Localize` 成对添加。
- **新编辑类型**：继承 `Process_Base`（目前只有 Block 与 Group 两种 `EditType`）。

## 7. 版本兼容技巧

`CompatibleHelper.NeedToHack` 在 Rhino 版本低于 `8.20.25107` 时返回 `true`，此时：

- 插件在启动时加载（`LoadTime.AtStartup`）；
- 主命令英文名取 `BlockEdit`，从而接管原生命令与双击行为，另有一个隐藏命令 `BlockDblClk_OverrideCommand`。

在新版 Rhino 上则使用 `BlockEditNew`，并在需要时加载。
