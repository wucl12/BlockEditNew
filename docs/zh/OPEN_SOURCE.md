# 开源与联网行为说明

[English](../en/OPEN_SOURCE.md) | **中文**

本插件以 [MIT 许可证](../../LICENSE) 开源，联网行为在源码与文档中明示。下面说明当前实现。

## 1. 联网模块与启动流程

| 位置 | 作用 | 协议 |
| --- | --- | --- |
| `Helper/Usage/` + `PluginStats/` | 使用统计：按钮/命令使用次数与每日活跃 | HTTPS + gzip JSON，`https://stats.wucl12.cn/v1/ingest` |
| `Helper/UpdateCheck/` | 版本检查与公告 | HTTPS GET `https://wucl12.cn/BlockEditNew/update.json`，不带标识、Cookie 或请求体 |
| `Helper/Usage.cs`、`IUsageSink.cs`、`MachineId.cs`、`Verify.cs`、`AttentionRaiser.cs` | 公共层：统计门面、接收器接口、设备标识、版本状态、公告 | 不发起网络请求；`MachineId` 仅在本地读取系统信息 |

- `BlockEditNew_Plugin.OnLoad`：只启用 `MouseClickWatcher` 并调用 `UsageBootstrap.Install()`，登记首次空闲检查；不直接联网。
- `UsageBootstrap` 在 Rhino 启动后的第一次 `Idle` 读取 `usage-consent.state`：
  - 当前协议版本已同意：启动统计客户端与 `UpdateChecker`；
  - 未选择、文件损坏或协议版本变化：显示同意窗口，只有选择「同意并继续」或确认「同意并关闭」并成功写入 `consent=agreed` 才启动服务；
  - 已不同意：保持关闭，不再主动询问。
- 不同意不会阻止本地编辑；之后启动也不会重复询问。只有删除 `usage-consent.state` 或协议版本变化后，才会在下次启动重新询问。
- `OnShutdown`：`UpdateChecker.Stop()`、`UsageBootstrap.Shutdown()`；停止定时器，最多等 3 秒尝试发送最后一批统计，然后释放客户端。

## 2. 使用统计

### 2.1 何时发送

- 按钮/命令调用 `Usage.Mark(ButtonType)`（64 个文件共 71 处：70 处直接引用 `ButtonType` 成员，1 处经 `invokeType`）；`Usage.Sink` 指向 `UsageSink` 时进入 `PluginStatsClient.CountFeature(ushort)`，只在进程内计数。
- 每个本地自然日第一次计数时加入一次 `active` 并立即尝试发送；之后每 15 分钟把累计增量封成一批发送；退出时最多等 3 秒 `FlushAsync`。进程崩溃或被强制结束会丢失未发出的内存批次。
- 每批带随机 `batch` UUID；失败时下一轮重试同一批（队列最多 100 批），服务端按 `batch` 去重。

### 2.2 发送与不发送的内容

**发送**：插件标识 `blockeditnew`、随机安装 UUID（`install_id`）、可选设备标识（`user_id`，由设备信息经 SHA-256 得到的 64 位十六进制值，不发送原始信息；取不到时省略）、插件版本（`Version.version`）、Rhino 主/次版本、平台（`win-x64` / `win-arm64` / `osx-x64` / `osx-arm64` 等）、本地日期 `day`、`batch` UUID，以及 `items`（`{"n":"active","c":1}` 和各功能 `{"i":<ButtonType 数值>,"c":<次数>}`）。`tags` 字段目前未使用。

**不发送**：用户名、时区、界面语言、模型、文件名、命令参数、几何数据或任何自由文本。功能编号到名称的映射由服务端维护；服务端解压后将请求体限制为 32 KiB。

### 2.3 状态文件与协议文本

- `usage-consent.state`：`version=<PluginStatsAgreement.Version>` 与 `consent=agreed|declined`；位于 BlockEditNew 设置目录（Windows：`%APPDATA%\McNeel\Rhinoceros\BlockEditNew\`；macOS：`~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew/`）。文件缺失、版本不匹配或损坏均视为未选择。
- `pluginstats.state`：同一目录，仅保存 `install_id=<uuid>` 与 `notice_version=<n>`；同意后由统计客户端创建或更新，不保存计数。
- 同意窗口标题、短标题、完整说明与按钮文案固定在 `PluginStats/PluginStatsAgreement.cs` 与 `Helper/Localize.cs`；当前说明为 11 节，生效日期 2026-12-30。完整说明可滚动，不设置默认按钮；关闭窗口会先弹出“关闭即同意”的二次确认。
- 修改外发字段、协议内容或重大文案时，必须同步更新协议文本、本文件与 `Version`。

### 2.4 如何关闭或移除

- 界面暂无“撤回同意”入口：删除 `usage-consent.state` 后重启 Rhino 会重新询问；或按 MIT 许可修改/删除联网代码。
- **彻底移除统计与同意机制**：删除 `Helper/Usage/` 文件夹，并在 `BlockEditNew_Plugin.OnLoad` 去掉 `UsageBootstrap.Install();`、在 `OnShutdown` 去掉 `UsageBootstrap.Shutdown();`。由于 `UpdateChecker.Start()` 目前由 `UsageBootstrap` 在同意后调用，若仍要版本检查，需要在 `OnLoad` 自行启动 `UpdateChecker.Start()`。`Usage.Sink` 将保持 `null`；`PluginStats/` 与 `Helper/Usage.cs` 等公共层可按需保留或一并移除（移除门面/接口需同步处理 71 处调用点）。
- **仅移除版本检查**：删除 `Helper/UpdateCheck/`，并去掉 `OnShutdown` 中的 `UpdateChecker.Stop();`（`Verify` 的版本状态仍被 UI 使用，需保留）。

## 3. 版本检查与公告

- 代码：`Helper/UpdateCheck/UpdateChecker.cs`、`NetInfo.cs`。地址：`https://wucl12.cn/BlockEditNew/update.json`；该公开静态文件由插件作者维护。
- 仅在用户同意后启动：启动约 1 分钟后首查，之后每 30 分钟一次；`HttpClient.GetAsync` 10 秒超时；不带安装编号、设备标识、Cookie、Authorization、请求体或用户标识请求头；响应上限 64 KiB；非 2xx、坏 JSON 与非法字段静默忽略。
- 清单字段（`DataContractJsonSerializer`）：
  - `plugin`：字符串，应为 `blockeditnew`；不匹配则忽略（缺省不校验）；
  - `latest`：15 位 `yyyy.MM.dd.HHmm`；有效时设置 `CheckedNewVersion`，且比当前 `Version.version` 新时设置 `HasNewVersion`；
  - `notice`：可选的单条全局公告 `{id, zh, en, url}`；按界面语言取 `zh`/`en`（缺失时回退另一种）；`url` 只接受 https 绝对地址，否则丢弃。
- 公告在同一 Rhino 会话内按正文 MD5 去重；是全局单条，不按人推送，也不统计阅读次数。

## 4. 安全边界

- 仓库内没有密钥或凭据，只包含服务器地址与协议常量。
- 统计与更新请求都走 HTTPS；都不发送用户名、时区或界面语言。
- 公告内容来自作者维护的公开文件；`notice.url` 在解析和 `AttentionRaiser.RaiseWithURL` 调用 `Process.Start` 前均校验 https；目前没有域名白名单。
- 统计服务端是无应用层鉴权的匿名接口，当前没有限流；统计数据库不保存 IP 地址，服务器可能为安全、故障排查与运营保留常规访问日志，并与统计数据库分开处理。

## 5. 相关文件

- `PluginStats/PluginStatsClient.cs`（客户端与协议常量）、`PluginStats/PluginStatsAgreement.cs`（同意说明文本）、`PluginStats/README.md`。
- 相关文档：[ARCHITECTURE](ARCHITECTURE.md) 4.10、[CHANGELOG](../../CHANGELOG.md)。
