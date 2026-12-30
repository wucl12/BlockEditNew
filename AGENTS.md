# AGENTS.md

[中文](#中文) | [English](#english)

> 给 AI Agent 与未来维护者的操作手册。开始改动前请完整读一遍。
> Operating manual for AI agents and future maintainers. Read this before changing anything.

---

## 中文

### 1. 项目概览

| 项 | 值 |
| --- | --- |
| 类型 | RhinoCommon 插件（`.rhp`），纯 C# |
| 解决方案 | `BlockEditNew.sln`（唯一项目 `BlockEditNew`，GUID `{FC479AB0-413C-42EB-83E4-41A262CC7CF8}`） |
| 插件 GUID | `02844255-3BA6-4B94-AF8A-B4E495BAFF71` |
| 目标框架 | `net48` = 发布目标 + Rhino 7 日常调试；`net7.0` = 仅在 Rhino 8（.NET Core）上 Debug 验证 |
| 规模 | 约 167 个 `.cs`，约 2.3 万行 |
| 测试 / CI | **都没有**。所有验证在 Rhino 内手动完成 |
| 源码编码 | **UTF-8 with BOM + CRLF**（必须保持） |
| 构建产物 | `BlockEditNew\bin\{Debug,Release}\{net48,net7.0}\BlockEditNew.rhp`（已 gitignore） |
| 远程仓库 | `git@github.com:wucl12/BlockEditNew.git`（GitHub，主分支 `main`） |

进一步阅读：[架构](docs/zh/ARCHITECTURE.md)、[开发](docs/zh/DEVELOPMENT.md)、[已知问题](docs/zh/KNOWN_ISSUES.md)、[开源方案](docs/zh/OPEN_SOURCE.md)、[命令表](docs/COMMANDS.md)、[术语表](docs/GLOSSARY.md)、[代码索引](docs/CODE_INDEX.md)。

### 2. 不可违反的约定（Hard rules）

这些是**持久化格式或用户可见接口**，破坏了会造成老文件/老用户数据损坏。

1. **`CustomSettings` 的数值不可改、不可重排。** 用户设置以「行号 = 枚举值」写入 `BlockEditNewSettings.txt`。已废弃项要保留占位（代码中已有先例：`EnableGroupCancel = 17` 等），并在 `SettingsManager` 的字典里保留。
2. **`InEditInfo` 的位标志不可重新编号。** 它随 Rhino UserData 存进模型文件。新增只能用新的高位，旧位保持含义。
3. **`BlockEditUserData` / `ObjInfo` / `ObjInfo_Stack` 的序列化顺序与含义不要随意改**；要改必须做读取兼容分支。
4. **`BlockEditNew_Plugin.WriteDocument/ReadDocument` 的 3dm chunk 码 `1034458275u`、`c_MajorVersion = 1`、`c_MinorVersion = 0` 是崩溃恢复格式。** 改动要升版本号并保留旧版本读取路径。
5. **命令的 `Guid` 与 `EnglishName` 不要改。** 它们是用户宏、按钮与 `ButtonType` 追踪的外部契约。新增命令用全新的 GUID。
6. **不要手改 `Version.cs`。** 它由 PreBuild 目标在 **Release** 构建时自动生成（Debug 不会覆盖）。
7. **不要提交 `bin/`、`obj/`**，它们已被 `.gitignore` 忽略。
8. **保持 UTF-8 BOM 与 CRLF。** 新建/改写源文件时不要改成无 BOM 或 LF。
9. **本地化字符串必须中英成对。** 在 `Helper/Localize.cs` 里用 `RunningInEnglish ? "EN" : "CN"` 模式添加。
10. **联网代码（`Helper/Usage/`、`Helper/UpdateCheck/`、`PluginStats/` 与 `Helper/Usage.cs` 等公共文件）不要擅自扩展。** 任何新增外发数据前先读 [OPEN_SOURCE](docs/zh/OPEN_SOURCE.md)，并同步更新 `PluginStatsAgreement.cs` 与本仓库文档。
11. **不要执行 `git commit` / `git push` / `git tag`，也不要改写历史。** 改动只留在工作区，由作者审阅后自行提交。

### 3. 构建与运行（已实测）

**推荐路径：用 Visual Studio 的 MSBuild。**

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" \
  BlockEditNew\BlockEditNew.csproj /p:Configuration=Debug /p:TargetFramework=net48 /v:m
```

**发布只构建 `net48`；`dotnet` CLI 只能可靠地构建 `net7.0`（Debug 用）：**

```powershell
dotnet build BlockEditNew\BlockEditNew.csproj -c Debug -f net7.0
```

已知工具链陷阱（细节见 [DEVELOPMENT](docs/zh/DEVELOPMENT.md) / [KNOWN_ISSUES](docs/zh/KNOWN_ISSUES.md)）：

- 用 `dotnet` 构建 `net48` 会报 `MSB3823`（非字符串资源需要 `GenerateResourceUsePreserializedResources`）。用 VS MSBuild 规避。
- `Version.cs` 只在 **Release** 构建时由 `Get-Date` 自动生成，Debug 不再改写它；Release 后请把新的版本戳提交。
- 运行/调试：`Properties/launchSettings.json` 提供 Rhino 8 netcore / netfx 与 Rhino 7 三个 profile。

### 4. 架构速查

- **入口**：`BlockEditNew_Plugin : PlugIn`；鼠标回调 `UI/MouseClickWatcher`（双击进入图块/组编辑、双击空白保存）。
- **编辑栈**：`Editor/Stacks/ProcessStack` + `Process_Base`，派生出 `Editor/Block/BlockProcess` 与 `Editor/Groups/GroupProcess`。所有进入/保存/取消/清理都走 `Init/Save/Cancel/EnsureQuit`。
- **物体记账**：`Editor/EditInfo`（`InEditInfo` 标志、`ObjInfo`、`BlockEditUserData`、`ObjectWatcher`）与 `Editor/EditorHelper`（`ProcessObjectsControl`、`EditInfoControl`、`UndoHelper`、`OutsideObjectsHelper`）。
- **界面**：`UI/InEditUI`（`DisplayConduit`，画按钮与预览）、`UI/Menu`（`ButtonControl`、`ButtonPainter`、`Preview_Block`、`Preview_Group`）、`UI/Elemets`（按钮与 `ButtonType`）。
- **命令**：`Commands/EditorCommands`（编辑态按钮对应命令）、`Commands/AuxiliaryCommands`（图块/组/图层辅助）、`Commands/OrangePetals`（独立小工具）。
- **设置**：`Settings/SettingsManager` + `CustomSettings`。
- **本地化**：`Helper/Localize`。
- **联网/更新与同意门控**：`Helper/Usage/` + `PluginStats/`（使用统计：`Usage.Mark` → `UsageSink` → `PluginStatsClient`，HTTPS gzip，每 15 分钟或退出时刷新）；`UsageBootstrap` 只在 Rhino 启动后的首次空闲检查一次同意状态：当前协议版本已同意才启动统计客户端与更新检查，未选择（或协议版本变化）时弹出一次同意窗口，已不同意时保持联网关闭且后续启动不再询问；不同意不阻止本地编辑，也不会在进入图块/组编辑时重复弹窗。`Helper/UpdateCheck/`（版本检查与公告：HTTPS GET 公开的 `https://wucl12.cn/BlockEditNew/update.json`，仅在同意后启动，启动约 1 分钟后首查、之后每 30 分钟，无标识）；公共层 `Usage`、`IUsageSink`、`MachineId`（含设备标识 SHA-256）、`Verify`、`AttentionRaiser`。
- **兼容**：`Helper/CompatibleHelper.NeedToHack` 决定命令名是 `BlockEdit` 还是 `BlockEditNew`。

### 5. 常见任务配方

- **加一个命令**：在 `Commands/...` 新建 `Command` 子类 → 新 GUID → `EnglishName` → 若是菜单按钮，在 `ButtonType` 追加编号并 `Usage.Mark(...)` → 更新 `docs/COMMANDS.md`。
- **加一个菜单按钮**：`ButtonType` 新编号 → `UI/Menu` 的绘制与命中测试 → `Localize` 文案 → 需要开关则加 `CustomSettings`。
- **加一个设置项**：在 `CustomSettings` 末尾追加新数字（不要动旧值）→ 在 `SettingsManager` 的 `DefaultValue`、`ToEnglish`、`ToChinese` 三处补齐。
- **加一条本地化文案**：在 `Localize.cs` 加属性，返回 `RunningInEnglish ? "English" : "中文"`。
- **调查运行时问题**：优先用 `#if DEBUG` + `RhinoApp.WriteLine` 输出到 Rhino 命令行；`UI/DebugPreview` 可做视口内调试绘制。

### 6. 陷阱与注意事项

- **Process 栈必须成对**：任何 `Init` 失败路径都要保证 `EnsureQuit`/`ProcessStack.Pop` 被执行，否则插件会卡在编辑态。
- **Undo 记录必须配平**：`UndoHelper` 的打开/保存序列号是刻意设计的，改保存逻辑时务必回归 Undo/Redo。
- **组的「取消」当前实现就是保存**（`GroupProcess.PerformCancel` 调用 `PerformSave`），这是有意为之，不是 bug。
- **`#warning` 是刻意留下的技术债标记**，共 5 处（分布在 4 个文件）；改动相关文件时优先评估能否一并还债。
- **`net7.0` 关闭了警告**（`WarningLevel 0`），所以 `net48` 的警告才有参考价值。
- **不要引入重量级依赖或测试框架**，除非明确要求；本插件必须在 Rhino 的托管环境里加载。

### 7. 汇报要求

- 你没有自动化测试可依赖：**任何代码改动都要在回答里写清「在哪个 Rhino 版本、哪些操作、观察到什么」**，以及哪些没验证。
- 无法在 Rhino 中验证时，明确说「未验证」，不要用「应该没问题」代替。
- 提交信息沿用仓库习惯（中英文均可），但不要伪造发布记录或版本号。

---

## English

### 1. Project overview

| Item | Value |
| --- | --- |
| Type | RhinoCommon plug-in (`.rhp`), pure C# |
| Solution | `BlockEditNew.sln` (single project `BlockEditNew`, GUID `{FC479AB0-413C-42EB-83E4-41A262CC7CF8}`) |
| Plug-in GUID | `02844255-3BA6-4B94-AF8A-B4E495BAFF71` |
| Target frameworks | `net48` = release target + daily Rhino 7 debugging; `net7.0` = Debug-only verification on Rhino 8 (.NET Core) |
| Size | ~167 `.cs` files, ~23k lines |
| Tests / CI | **None.** All verification is manual, inside Rhino |
| Source encoding | **UTF-8 with BOM + CRLF** (must be preserved) |
| Build output | `BlockEditNew\bin\{Debug,Release}\{net48,net7.0}\BlockEditNew.rhp` (gitignored) |
| Remote | `git@github.com:wucl12/BlockEditNew.git` (GitHub, default branch `main`) |

Read next: [Architecture](docs/en/ARCHITECTURE.md), [Development](docs/en/DEVELOPMENT.md), [Known issues](docs/en/KNOWN_ISSUES.md), [Open source](docs/en/OPEN_SOURCE.md), [Commands](docs/COMMANDS.md), [Glossary](docs/GLOSSARY.md), [Code index](docs/CODE_INDEX.md).

### 2. Hard rules (never violate)

These are **persisted formats or user-visible contracts**. Breaking them corrupts existing files or user data.

1. **`CustomSettings` numeric values may never be changed or reordered.** User settings are persisted line-by-line, indexed by enum value, in `BlockEditNewSettings.txt`. Retired entries keep their slot (see existing precedents such as `EnableGroupCancel = 17`) and stay in the `SettingsManager` dictionaries.
2. **`InEditInfo` flag bits may never be renumbered.** They are serialized into model files as Rhino UserData. New flags must use new high bits; existing bits keep their meaning.
3. **Do not casually change the serialization order or semantics of `BlockEditUserData` / `ObjInfo` / `ObjInfo_Stack`.** Any change needs a backward-compatible read path.
4. **The 3dm chunk code `1034458275u`, `c_MajorVersion = 1`, `c_MinorVersion = 0` used by `WriteDocument/ReadDocument` are the crash-recovery format.** Bump the version and keep the old read path when changing it.
5. **Never change a command's `Guid` or `EnglishName`.** They are external contracts for user macros, buttons and `ButtonType` tracking. New commands get brand-new GUIDs.
6. **Never hand-edit `Version.cs`.** It is generated by the PreBuild target on **Release** builds (Debug does not overwrite it).
7. **Never commit `bin/` or `obj/`** (already gitignored).
8. **Preserve UTF-8 BOM and CRLF.** Do not rewrite source files as BOM-less or LF-only.
9. **Localized strings must exist in both languages**, added in `Helper/Localize.cs` with the `RunningInEnglish ? "EN" : "CN"` pattern.
10. **Do not extend the network code (`Helper/Usage/`, `Helper/UpdateCheck/`, `PluginStats/`, and shared files such as `Helper/Usage.cs`) on your own.** Read [OPEN_SOURCE](docs/en/OPEN_SOURCE.md) before sending any new data off the machine, and update `PluginStatsAgreement.cs` and this repository's docs together.
11. **Never run `git commit` / `git push` / `git tag`, and never rewrite history.** Leave changes in the working tree; the author reviews and commits them.

### 3. Build & run (verified)

**Recommended: Visual Studio MSBuild.**

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" \
  BlockEditNew\BlockEditNew.csproj /p:Configuration=Debug /p:TargetFramework=net48 /v:m
```

**Only `net48` is released; the `dotnet` CLI reliably builds only `net7.0` (Debug):**

```powershell
dotnet build BlockEditNew\BlockEditNew.csproj -c Debug -f net7.0
```

Known toolchain traps (details in [DEVELOPMENT](docs/en/DEVELOPMENT.md) / [KNOWN_ISSUES](docs/en/KNOWN_ISSUES.md)):

- Building `net48` with `dotnet` fails with `MSB3823`. Use VS MSBuild.
- `Version.cs` is generated only on **Release** builds (via `Get-Date`); Debug leaves it alone. Commit the new stamp with a release.
- To run/debug, `Properties/launchSettings.json` provides Rhino 8 netcore / netfx and Rhino 7 profiles.

### 4. Architecture cheat sheet

- **Entry points**: `BlockEditNew_Plugin : PlugIn`; mouse hooks in `UI/MouseClickWatcher` (double-click to open a block/group, double-click empty space to save).
- **Editing stack**: `Editor/Stacks/ProcessStack` + `Process_Base`, with `Editor/Block/BlockProcess` and `Editor/Groups/GroupProcess`. All entry/save/cancel/cleanup flows through `Init/Save/Cancel/EnsureQuit`.
- **Object bookkeeping**: `Editor/EditInfo` (`InEditInfo` flags, `ObjInfo`, `BlockEditUserData`, `ObjectWatcher`) and `Editor/EditorHelper` (`ProcessObjectsControl`, `EditInfoControl`, `UndoHelper`, `OutsideObjectsHelper`).
- **UI**: `UI/InEditUI` (`DisplayConduit` drawing buttons and previews), `UI/Menu` (`ButtonControl`, `ButtonPainter`, `Preview_Block`, `Preview_Group`), `UI/Elemets` (buttons and `ButtonType`).
- **Commands**: `Commands/EditorCommands` (buttons used while editing), `Commands/AuxiliaryCommands` (block/group/layer helpers), `Commands/OrangePetals` (standalone utilities).
- **Settings**: `Settings/SettingsManager` + `CustomSettings`.
- **Localization**: `Helper/Localize`.
- **Network / update check and consent gate**: `Helper/Usage/` + `PluginStats/` (usage statistics: `Usage.Mark` → `UsageSink` → `PluginStatsClient`, HTTPS gzip, flush every 15 minutes or on exit); `UsageBootstrap` checks consent once on the first Rhino idle after startup: it starts the statistics client and update checks only when the current agreement version is agreed, shows the consent dialog once when no choice exists (or the agreement version changed), and keeps networking off without asking again on later launches when declined; declining does not block local editing, and entering block/group editing does not prompt again. `Helper/UpdateCheck/` (version check and notices: HTTPS GET of the public `https://wucl12.cn/BlockEditNew/update.json`, started only after agreement, first after ~1 minute and then every 30 minutes, no identifiers); shared `Usage`, `IUsageSink`, `MachineId` (with SHA-256 device id), `Verify` and `AttentionRaiser`.
- **Compatibility**: `Helper/CompatibleHelper.NeedToHack` decides whether the command is `BlockEdit` or `BlockEditNew`.

### 5. Task recipes

- **Add a command**: create a `Command` subclass under `Commands/...`, assign a fresh GUID, set `EnglishName`. If it is a menu button, append a `ButtonType` value and call `Usage.Mark(...)`, then update `docs/COMMANDS.md`.
- **Add a menu button**: new `ButtonType` value, drawing and hit-testing in `UI/Menu`, strings in `Localize`, and a `CustomSettings` toggle if it should be optional.
- **Add a setting**: append a new number at the end of `CustomSettings` (never touch old values), then fill in `DefaultValue`, `ToEnglish` and `ToChinese` in `SettingsManager`.
- **Add a localized string**: add a property in `Localize.cs` returning `RunningInEnglish ? "English" : "中文"`.
- **Investigate a runtime problem**: prefer `#if DEBUG` + `RhinoApp.WriteLine` to the Rhino command line; `UI/DebugPreview` supports in-viewport debug drawing.

### 6. Pitfalls

- **The process stack must stay balanced.** Every `Init` failure path must still run `EnsureQuit`/`ProcessStack.Pop`, or the plug-in gets stuck in edit mode.
- **Undo records must balance.** The open/save serial numbers in `UndoHelper` are deliberate; re-test Undo/Redo whenever you touch save logic.
- **Group "cancel" is implemented as save** (`GroupProcess.PerformCancel` calls `PerformSave`). This is intentional, not a bug.
- **`#warning` markers are deliberate tech-debt notes** (5 of them, in 4 files). When touching those files, consider paying the debt down.
- **`net7.0` has warnings disabled** (`WarningLevel 0`), so `net48` warnings are the meaningful ones.
- **Do not introduce heavyweight dependencies or test frameworks** unless asked; the plug-in must load inside Rhino's managed host.

### 7. Reporting requirements

- You have no automated tests to lean on: **every code change must state which Rhino version, which actions, and what was observed**, plus what was *not* verified.
- If you cannot verify in Rhino, say "unverified" — never substitute "should be fine".
- Follow the repository's commit-message habit (Chinese or English is fine), but never fabricate release notes or version numbers.
