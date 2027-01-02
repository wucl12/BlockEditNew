# Changelog

本文件记录面向用户的变更，使用日期版本（`yyyy.MM.dd.HHmm`），格式参考 [Keep a Changelog](https://keepachangelog.com/)。
This file records user-visible changes and uses date versions (`yyyy.MM.dd.HHmm`), following [Keep a Changelog](https://keepachangelog.com/).

## [Unreleased]

### Added
- 首个 MIT 开源版本：BlockEditNew 图块/组编辑插件源码、安装与构建文档、Issue/PR 模板。许可证见 [LICENSE](LICENSE)。
- Initial MIT-licensed release: source for the BlockEditNew block/group editing plug-in, installation and build documentation, and issue/PR templates. See [LICENSE](LICENSE).
- 新增使用统计：通过 HTTPS + gzip 上报功能使用次数与每日活跃数据到 `https://stats.wucl12.cn`，每 15 分钟合并一批，退出时尽量发送最后一批。
- Added usage statistics: feature counts and daily activity are sent to `https://stats.wucl12.cn` over HTTPS + gzip, batched every 15 minutes, with a best-effort flush on exit.
- 新增版本检查与公告：通过 HTTPS GET 读取公开的 `https://wucl12.cn/BlockEditNew/update.json`，启动约 1 分钟后首查、之后每 30 分钟一次；支持单条全局公告与版本提示。
- Added version checks and notices: an HTTPS GET of the public `https://wucl12.cn/BlockEditNew/update.json`, first about one minute after start and every 30 minutes; supports a single global notice and version indicator.

### Changed
- 统计与更新检查改为显式同意：首次启动显示同意窗口；只有选择「同意并继续」或关闭窗口后确认「同意并关闭」，并成功保存 `usage-consent.state` 后才联网。选择「不同意，仅本地使用」只会关闭联网功能，本地功能继续可用；之后不会反复询问，除非删除状态文件或协议版本变化。
- Statistics and update checks now require explicit consent: the consent window appears on first launch; networking starts only after "Agree and Continue" or closing the window and confirming "Agree and Close", with `usage-consent.state` saved successfully. "Decline, Local Use Only" turns off networking only — local features remain available — and the prompt is not repeated unless the state file is deleted or the agreement version changes.
- 同意窗口只保留标题、短标题、可滚动完整说明和两个等宽按钮，不设默认按钮；关闭窗口时弹出二次确认，取消后保持窗口打开。
- The consent window contains only a title, short title, scrollable full notice and two equal-width buttons, with no default button; closing it opens a confirmation, and Cancel keeps it open.
- 使用统计仅发送功能编号/次数、每日 `active`、插件与 Rhino 版本、平台、随机安装 UUID 和可选的哈希设备标识；不发送用户名、时区、界面语言、模型、文件名、命令参数、几何数据或自由文本。
- Usage statistics send only feature ids/counts, daily `active`, plug-in and Rhino versions, platform, a random install UUID and an optional hashed device identifier; no user name, time zone, UI language, model, file name, command arguments, geometry or free text.
- 版本检查请求不带任何标识、Cookie 或请求体；公告为全局单条，不统计阅读次数。
- Version-check requests carry no identifier, Cookie or request body; the notice is a single global message with no read counting.

### Fixed
- 双击时尊重其他插件：若其他插件已处理这次双击（`e.Cancel = true`），BlockEditNew 不再打开图块/组，也不再保存退出。
- Double-clicks now respect other plug-ins: when another plug-in has already handled the double-click (`e.Cancel = true`), BlockEditNew no longer opens the block/group or saves and exits.

---

## 如何维护 / How to maintain

1. 每次发布前，把 `Unreleased` 的内容整理到新的日期版本小节下。
   Before each release, move the `Unreleased` items under a new dated section.
2. 只记录**用户可感知**的变更（Added / Changed / Fixed / Removed / Deprecated / Security）。
   Record only **user-visible** changes (Added / Changed / Fixed / Removed / Deprecated / Security).
3. 不要把内部重构逐条罗列；必要时合并成一条。
   Do not list every internal refactor; merge them when appropriate.
