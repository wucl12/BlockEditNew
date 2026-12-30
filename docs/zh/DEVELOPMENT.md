# 开发指南

[English](../en/DEVELOPMENT.md) | **中文**

## 1. 环境要求

| 组件 | 说明 |
| --- | --- |
| 操作系统 | Windows（主力）；macOS 也在支持范围内（含 Mac 机器码与设置目录分支） |
| Rhino | **Rhino 7（日常调试与发布主用）** 与 Rhino 8（`net7.0` 仅用于其 .NET Core 的 Debug 验证）；示例路径 `C:\Program Files\Rhino 8\System\Rhino.exe` |
| IDE | Visual Studio（本机为 Visual Studio Community 2026 / 18.x），需 .NET 桌面开发工作负载 |
| .NET SDK | 独立 `dotnet` SDK（本机 10.0.401）；运行时需 7.0 与 8.0 |
| NuGet | `RhinoCommon`、`Grasshopper`、`System.Resources.Extensions` 等，见 `BlockEditNew.csproj` |

## 2. 构建

解决方案：`BlockEditNew.sln`；项目：`BlockEditNew\BlockEditNew.csproj`。

目标框架的定位：**`net48` 是唯一发布目标**，也是日常在 **Rhino 7** 上调试的主用目标；**`net7.0` 仅用于在 Rhino 8（.NET Core）上做 Debug 验证**。

### 2.1 推荐：Visual Studio MSBuild（两个目标都可用）

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" \
  BlockEditNew\BlockEditNew.csproj /p:Configuration=Debug /p:TargetFramework=net48 /v:m
```

把 `/p:TargetFramework=net7.0` 换成另一个目标即可构建 .NET Core 版本。

### 2.2 dotnet CLI（仅 net7.0 可靠）

```powershell
dotnet build BlockEditNew\BlockEditNew.csproj -c Debug -f net7.0
```

> `net48` 目标用 `dotnet` 构建会失败：`error MSB3823: 非字符串资源要求将属性 GenerateResourceUsePreserializedResources 设置为 true`。原因是项目引用了 `System.Resources.Extensions`，而新 SDK 的 `GenerateResource` 对 .NET Framework 目标要求该属性。**不改代码时请改用 VS MSBuild。**

### 2.3 输出位置

| 配置 | 输出 |
| --- | --- |
| Debug / net48 | `BlockEditNew\bin\Debug\net48\BlockEditNew.rhp` |
| Debug / net7.0 | `BlockEditNew\bin\Debug\net7.0\BlockEditNew.rhp` |
| Release / net48 | `BlockEditNew\bin\Release\net48\BlockEditNew.rhp` |

## 3. 预构建的坑

`.csproj` 里的 PreBuild 步骤会显著影响你的工作流：

1. **PreBuild 生成 `Version.cs`（仅 Release）**：该步骤带 `If $(ConfigurationName) == Release` 判断，使用 `powershell` + `Get-Date -Format yyyy.MM.dd.HHmm`（依赖 Windows PowerShell；macOS 的 Release 构建需另行处理）。因此 **Debug 构建不会改动 `Version.cs`**；**Release 构建会重写它**（发布版本戳，属预期），发布后请把新值一并提交。

## 4. 在 Rhino 中运行 / 调试

**日常调试以 Rhino 7 为主**；Rhino 8 的两个 profile 用于验证 `net7.0`（netcore）与兼容性（netfx）。

`Properties\launchSettings.json` 提供了三个 profile：

- `Rhino 8 - netcore`（`Rhino.exe /netcore`，设置 `RHINO_PACKAGE_DIRS`）
- `Rhino 8 - netfx`（`Rhino.exe /netfx`）
- `Rhino 7`（把 `$(TargetPath)` 作为参数传入）

在 Visual Studio 中把项目设为启动项目并选择对应 profile，F5 即可启动 Rhino 并加载插件。

**手动部署**：把生成的 `.rhp` 放到 Rhino 的插件目录，或直接在 Rhino 中运行 `PlugInManager` 安装 / 拖入窗口。

**看调试输出**：`RhinoApp.WriteLine` 会出现在 Rhino 命令行；插件内大量 `#if DEBUG` 输出可用于定位。视口内调试绘制见 `UI/DebugPreview.cs`。

## 5. 代码约定

- **命名空间与目录大体一致**：`BlockEditNew.Editor.*`、`BlockEditNew.Commands.*`、`BlockEditNew.UI.*` 等。例外：`Helper/Usage/` 与 `Helper/UpdateCheck/` 内的实现仍用 `BlockEditNew.Helper`（避免与 `Usage` 门面类同名）；`PluginStats/` 用 SDK 自己的 `PluginStats` 命名空间。
- **编码**：UTF-8 with BOM + CRLF。请勿改成无 BOM / LF。
- **本地化**：所有面向用户的文案走 `Helper/Localize.cs`，中英成对。
- **命令参数**：交互式命令用 `Helper/CommandSetting.cs` 统一处理选项与预览。
- **新增命令**：新 GUID；`EnglishName` 一旦发布不可更改；若出现在按钮菜单，需在 `ButtonType` 追加编号并 `Usage.Mark`。
- **异常兜底**：编辑流程中的关键路径（Init/Save/Cancel）已有 try/catch + 出栈兜底，改动时不要破坏它。
- **不要新增依赖**，除非确有必要并说明理由。

## 6. 手动测试清单（因为没有自动化测试）

改动后至少覆盖与改动相关的条目：

- [ ] 进入 / 退出普通图块编辑，保存后定义正确更新。
- [ ] 块中块（嵌套）进入与逐层退出。
- [ ] 块中组、组中组的进入与退出；组改名。
- [ ] 增 / 删物体；「添加为剪切」；移除后保存。
- [ ] 改原点；唯一化；改名。
- [ ] 编辑中 Undo / Redo（包括编辑态撤销会触发 Cancel 的行为）。
- [ ] 保存后再 Undo / Redo。
- [ ] 编辑中保存文件 → 关闭 → 重新打开 → `BlockEditFromCrash` 恢复。
- [ ] 编辑中从外部复制 / 粘贴物体（含 ID 相同的粘贴场景）。
- [ ] 隐藏 / 锁定物体与外部物体模式切换。
- [ ] 布局空间（Page / Detail）中的编辑。
- [ ] Rhino 7 与 Rhino 8 至少各测一次目标版本。
- [ ] 删除 `pluginstats.state` 与 `usage-consent.state` 后启动：首次空闲出现同意弹窗（标题 + 短标题 + 可滚动完整说明 + 两个等宽按钮）；关闭授权窗口会弹出确认框，点「取消」保持授权窗口，点「同意并关闭」按同意处理；点「不同意，仅本地使用」后不生成 `pluginstats.state`、不启动更新检查、不发送统计；之后进入图块/组编辑不再弹窗、重启 Rhino 也不再弹窗；再次删除 `usage-consent.state` 后重启，才会重新出现同意弹窗。
- [ ] 点「同意并继续」或「同意并关闭」后写入 `usage-consent.state` 的当前 `PluginStatsAgreement.Version`、`consent=agreed`，随后生成 `pluginstats.state`（`install_id`、当前版本号的 `notice_version`）并启动统计与更新检查；进入图块/组编辑不再弹窗。
- [ ] 触发若干按钮/命令后等待 15 分钟，或退出 Rhino（最多 3 秒），确认新统计能通过 HTTPS 送达服务器（需要能查看服务端统计数据）。
- [ ] 版本检查/公告：同意后启动约 1 分钟与之后每 30 分钟通过 HTTPS GET `https://wucl12.cn/BlockEditNew/update.json`（无标识、无 Cookie、无请求体）；未同意或不同意时确认没有 `update.json` 请求；`latest` 新于当前版本时版本按钮红点出现，`notice` 弹窗/链接正常且 URL 只允许 https；确认外联只有使用统计的 POST 与 `update.json` 的 GET。

## 7. 常见构建 / 运行故障

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `MSB3823`（net48） | 用 `dotnet` 而非 VS MSBuild | 改用 VS MSBuild，或加 `GenerateResourceUsePreserializedResources`（需评估） |
| Release 后 `Version.cs` 显示为已修改 | Release 构建会更新版本戳（属预期） | 作为发布的一部分提交新值 |
| 插件加载了但双击无效 | 版本兼容分支 `NeedToHack` | 确认 Rhino 版本；旧版会用 `BlockEdit` 接管 |
