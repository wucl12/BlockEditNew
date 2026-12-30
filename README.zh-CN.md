# BlockEditNew

**让 Rhino 的图块与组编辑更直观、更高效。**

[English](README.md) | **简体中文**

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Rhino 6.25+ | 7 | 8](https://img.shields.io/badge/Rhino-6.25%2B%20%7C%207%20%7C%208-2f9e44.svg)](#环境要求)
[![Windows | macOS](https://img.shields.io/badge/platform-Windows%20%7C%20macOS-lightgrey.svg)](#环境要求)

[官网](https://wucl12.cn/BlockEditNew/) · [Food4Rhino](https://www.food4rhino.com/en/app/block-edit-new) · [问题反馈](https://github.com/wucl12/BlockEditNew/issues) · [文档](docs/README.md)

[![BlockEditNew](docs/images/cover.jpg)](docs/images/cover.jpg)

## 简介

BlockEditNew 是一款免费、开源的 Rhino 插件，为图块和组提供了快速、直观的编辑流程。双击图块或组即可原位编辑，通过视口中的按钮菜单完成常用操作，最后保存或取消；Undo/Redo、嵌套定义，以及保存并重新打开文档后的编辑恢复均可正常工作。

由 [wucl12](https://github.com/wucl12) 开发与维护。

## 特性亮点

- **可视化的原位编辑** —— 双击图块或组进入编辑，视口中会出现紧凑的按钮菜单；双击空白处可保存并退出（可配置）。支持连续打开嵌套图块与嵌套组。
- **掌控编辑环境** —— 可锁定或隐藏当前定义之外的对象，并在两种模式间切换；可添加或移除物体，支持不等比缩放的图块。
- **图块定义工具** —— 重命名图块、修改图块原点（不移动已有实例）、使图块唯一；修改在保存后生效。
- **为真实建模工作而设计** —— 编辑流程全程支持 Undo/Redo；编辑状态通过 Rhino UserData 保存，支持在编辑中保存文档后重新打开并恢复编辑。常用操作同时提供命令，便于设置快捷键和宏。
- **可自定义的界面与行为** —— 运行 `BlockEditSettings` 可配置主菜单按钮、菜单位置、双击行为、Esc 行为、显示选项，也可禁用按钮菜单或组编辑。
- **不止于图块** —— 同时支持组与嵌套组的编辑，并附带一批辅助命令：批量处理图块、图层管理、命名视图导出、Grasshopper 加载管理、散布工具等。

## 操作截图

| 图块编辑 | 展开更多工具 |
| :---: | :---: |
| ![图块编辑按钮菜单](docs/images/block-edit-menu.jpg) | ![展开后的图块编辑工具](docs/images/block-edit-expanded.jpg) |

![组编辑按钮菜单](docs/images/group-edit.jpg)

## 环境要求

- Rhino 6.25+（Windows）。
- Rhino 7 或 Rhino 8（Windows / macOS）。
- Rhino 8.20 及以上版本提供原生兼容支持，并可通过 Package Manager 安装。

## 安装

### Rhino 8.20 及以上

在 Rhino 中运行 `PackageManager`，通过 Rhino 的 Package Manager 安装或更新 BlockEditNew。这是最简单的方式，后续更新与卸载也可由 Rhino 管理。

### 手动安装（Rhino 6.25+、Rhino 7，或未使用 Package Manager 的 Rhino 8）

1. 从 [GitHub Releases](https://github.com/wucl12/BlockEditNew/releases/latest) 下载最新的 `BlockEditNew.rhp`。
2. 将文件放到一个固定文件夹。Windows 上如果文件被系统锁定，请右键文件，打开 **属性**，勾选 **解除锁定**。
3. 打开 Rhino，将 `BlockEditNew.rhp` 拖入视口，或通过 `PlugInManager` 安装。
4. 运行 `BlockEditNew`；在 Rhino 8.20 之前的版本中，命令名为 `BlockEdit`。

## 常用命令

| 类别 | 示例 |
| --- | --- |
| 编辑操作 | `BlockAdd`、`BlockRemove`、`BlockChangeName`、`BlockChangeOrigin`、`BlockUnique`、`BlockSave`、`BlockCancel`、`BlockLockHideOutside`、`ShowSameBlock`、`GroupEdit` |
| 批量与图块工具 | `RenameAllBlock`、`UniqueBlocks`、`ChangeBlockLayer`、`ExtractBlockMember`、`GroupToBlock`、`LayerToBlock` |
| 图层与显示 | `BlockFocus`、`IsolateLayers`、`UnIsolateLayers`、`DeleteLayerEnhance`、`MoveLayers` |
| 实用工具 | `GHLoadManager`、`ExportNamedViews`、`Scatter`、`ScatterOnSurface` |

完整命令表（含开发/调试命令与尚未完成的条目）见[命令参考](docs/COMMANDS.md)。

## 自定义设置

运行 `BlockEditSettings` 打开设置窗口。可以自定义主菜单按钮、将菜单固定在左上角或右上角、设置双击打开或保存行为、选择 Esc 键的操作、调整显示与预览选项，也可以禁用特定双击行为、按钮菜单或组编辑。

## 隐私与联网

BlockEditNew 以本地使用为先。首次启动时会显示授权说明；**在你同意之前，插件不会发起任何网络请求，也不会收集使用数据**。选择不同意只会关闭插件的联网功能——本地编辑仍可正常使用，并且会记住你的选择。

同意后，插件可能会：

- 发送有限的使用统计：功能使用次数、插件与 Rhino 版本、平台、安装编号，以及经过哈希处理的设备标识（如可获得）。不会发送用户名、文件名、模型、几何数据、命令参数或自由文本。
- 通过 HTTPS 获取一个公开的 JSON 文件，用于检查更新和读取公告；该请求不携带标识信息。

如需重新选择，删除插件设置目录中的 `usage-consent.state` 并重启 Rhino。字段、接口地址与移除方式详见[开源与联网行为说明](docs/zh/OPEN_SOURCE.md)。

## 文档

- [文档首页](docs/README.md)
- [架构](docs/zh/ARCHITECTURE.md) —— 运行流程、核心数据结构与模块地图
- [开发](docs/zh/DEVELOPMENT.md) —— 环境搭建、构建、调试与手动测试清单
- [开源与联网行为](docs/zh/OPEN_SOURCE.md) —— 联网数据、授权流程与移除方法
- [已知问题](docs/zh/KNOWN_ISSUES.md) —— 已知缺陷、技术债与工具链说明
- [命令参考](docs/COMMANDS.md) —— 命令名称、状态、GUID 与追踪编号
- [术语表](docs/GLOSSARY.md) —— 领域与代码术语
- [代码索引](docs/CODE_INDEX.md) —— 各文件职责索引
- [更新日志](CHANGELOG.md)

## 参与贡献

欢迎提交 Issue 与 Pull Request。提交 Pull Request 前请阅读[贡献指南](CONTRIBUTING.md)；报告 Bug 时请附上 Rhino 版本、复现步骤、预期结果与实际结果。

## 许可证

[MIT 许可证](LICENSE) © 2026 wucl12

---

[官网](https://wucl12.cn/BlockEditNew/) · [Food4Rhino](https://www.food4rhino.com/en/app/block-edit-new) · [问题反馈](https://github.com/wucl12/BlockEditNew/issues) · [English](README.md)
