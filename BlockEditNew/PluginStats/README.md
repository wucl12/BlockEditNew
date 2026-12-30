# PluginStats SDK（随插件源码分发）

本目录包含 BlockEditNew 使用的 PluginStats C# 客户端源码，直接以源码方式编译进插件程序集，不需要额外的运行时 DLL。

- 使用位置：`Helper/Usage/UsageBootstrap.cs`、`Helper/Usage/UsageSink.cs`、`Helper/Usage/NoticeDialog.cs`
- 同意门控：`Helper/Usage/UsageConsent.cs`（`usage-consent.state`，同意前不得联网）
- 用户通知与协议文本：`PluginStatsAgreement.cs`（中英成对）
- 许可：MIT，见同目录 `LICENSE`
- 联网行为与移除方法见仓库的 `docs/zh/OPEN_SOURCE.md` / `docs/en/OPEN_SOURCE.md`
