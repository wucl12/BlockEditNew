# Development guide

**English** | [中文](../zh/DEVELOPMENT.md)

## 1. Prerequisites

| Component | Notes |
| --- | --- |
| OS | Windows (primary); macOS is also supported (there are Mac machine-id and settings-path branches) |
| Rhino | **Rhino 7 (primary for debugging and release)** and Rhino 8 (`net7.0` is Debug-only verification for its .NET Core host); example path `C:\Program Files\Rhino 8\System\Rhino.exe` |
| IDE | Visual Studio (here: Community 2026 / 18.x) with the .NET desktop workload |
| .NET SDK | Standalone `dotnet` SDK (here 10.0.401); runtimes 7.0 and 8.0 |
| NuGet | `RhinoCommon`, `Grasshopper`, `System.Resources.Extensions`, etc. — see `BlockEditNew.csproj` |

## 2. Building

Solution: `BlockEditNew.sln`; project: `BlockEditNew\BlockEditNew.csproj`.

Target-framework roles: **`net48` is the only release target** and the daily debugging target on **Rhino 7**; **`net7.0` exists only for Debug verification on Rhino 8 (.NET Core)**.

### 2.1 Recommended: Visual Studio MSBuild (works for both targets)

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" \
  BlockEditNew\BlockEditNew.csproj /p:Configuration=Debug /p:TargetFramework=net48 /v:m
```

Swap `/p:TargetFramework=net7.0` for the .NET Core build.

### 2.2 dotnet CLI (reliable only for net7.0)

```powershell
dotnet build BlockEditNew\BlockEditNew.csproj -c Debug -f net7.0
```

> The `net48` target fails with `dotnet`: `error MSB3823: Non-string resources require the GenerateResourceUsePreserializedResources property to be set to true`. The project references `System.Resources.Extensions` and the newer SDK's `GenerateResource` task requires that property for .NET Framework targets. **If you are not changing the project file, use VS MSBuild instead.**

### 2.3 Output locations

| Configuration | Output |
| --- | --- |
| Debug / net48 | `BlockEditNew\bin\Debug\net48\BlockEditNew.rhp` |
| Debug / net7.0 | `BlockEditNew\bin\Debug\net7.0\BlockEditNew.rhp` |
| Release / net48 | `BlockEditNew\bin\Release\net48\BlockEditNew.rhp` |

## 3. Pre-build trap

One PreBuild step in `.csproj` affects your workflow:

1. **PreBuild generates `Version.cs` (Release only).** It is guarded by `If $(ConfigurationName) == Release` and uses `powershell` + `Get-Date -Format yyyy.MM.dd.HHmm` (requires Windows PowerShell; a macOS Release build needs separate handling). **Debug builds leave `Version.cs` untouched; Release builds rewrite it** (the release version stamp, by design) — commit the new value with a release.

## 4. Running / debugging in Rhino

**Daily debugging happens on Rhino 7**; the two Rhino 8 profiles verify `net7.0` (netcore) and compatibility (netfx).

`Properties\launchSettings.json` defines three profiles:

- `Rhino 8 - netcore` (`Rhino.exe /netcore`, sets `RHINO_PACKAGE_DIRS`)
- `Rhino 8 - netfx` (`Rhino.exe /netfx`)
- `Rhino 7` (passes `$(TargetPath)`)

Set the project as startup, pick the profile, and press F5 to launch Rhino with the plug-in loaded.

**Manual deployment**: copy the built `.rhp` into Rhino's plug-in folder, or run `PlugInManager` / drag it into the window.

**Debug output**: `RhinoApp.WriteLine` appears in the Rhino command line; the codebase has plenty of `#if DEBUG` output. For in-viewport debug drawing see `UI/DebugPreview.cs`.

## 5. Code conventions

- **Namespaces mirror folders, with exceptions**: `BlockEditNew.Editor.*`, `BlockEditNew.Commands.*`, `BlockEditNew.UI.*`, etc. The implementations under `Helper/Usage/` and `Helper/UpdateCheck/` still use `BlockEditNew.Helper` (to avoid clashing with the `Usage` facade class); `PluginStats/` uses the SDK's own `PluginStats` namespace.
- **Encoding**: UTF-8 with BOM + CRLF. Never convert to BOM-less or LF.
- **Localization**: all user-facing text goes through `Helper/Localize.cs`, in both languages.
- **Command options**: interactive commands use `Helper/CommandSetting.cs` for options and previews.
- **New commands**: fresh GUID; `EnglishName` is frozen once released; if it appears in the button menu, add a `ButtonType` value and `Usage.Mark`.
- **Error containment**: the critical paths (Init/Save/Cancel) already have try/catch plus stack-pop safety; do not break it.
- **Do not add dependencies** without a clear reason.

## 6. Manual test checklist (there are no automated tests)

After a change, cover at least the relevant items:

- [ ] Enter/exit a plain block edit; the definition updates correctly on save.
- [ ] Nested block-in-block entry and step-by-step exit.
- [ ] Group-in-block and group-in-group entry/exit; group rename.
- [ ] Add/remove objects; "add as cut"; remove then save.
- [ ] Change origin; make unique; rename.
- [ ] Undo/Redo while editing (including the custom Undo-triggers-Cancel behaviour).
- [ ] Undo/Redo after saving.
- [ ] Save the file while editing → close → reopen → recover with `BlockEditFromCrash`.
- [ ] Copy/paste objects from outside while editing (including same-id paste cases).
- [ ] Hidden/locked objects and outside-object mode switching.
- [ ] Editing inside layout space (Page / Detail).
- [ ] Test both Rhino 7 and Rhino 8 for the affected target at least once.
- [ ] After deleting `pluginstats.state` and `usage-consent.state`, start Rhino: the consent dialog appears on the first idle (title + short title + scrollable full notice + two equal-width buttons); closing the consent window opens a confirmation — "Cancel" keeps the consent window open, "Agree and Close" counts as agreement; choosing "Decline, Local Use Only" creates no `pluginstats.state`, starts no update check and sends no statistics; later block/group edits and later Rhino launches do not prompt again; deleting `usage-consent.state` and restarting brings the dialog back.
- [ ] Clicking "Agree and Continue" or "Agree and Close" writes the current `PluginStatsAgreement.Version` and `consent=agreed` to `usage-consent.state`, then creates `pluginstats.state` (`install_id`, current-version `notice_version`) and starts statistics and update checks; block/group edits no longer prompt.
- [ ] After triggering some buttons/commands, wait 15 minutes or exit Rhino (max 3 seconds) and confirm the new statistics reach the server over HTTPS (needs access to the server's statistics data).
- [ ] Version check / notices: after consent, an HTTPS GET of `https://wucl12.cn/BlockEditNew/update.json` about one minute after start and then every 30 minutes (no identifier, Cookies or request body); confirm no `update.json` request when unchosen or declined; the version-button dot appears when `latest` is newer than the local version, `notice` dialogs/links work and URLs must be https; confirm the only outbound requests are the usage-statistics POST and the `update.json` GET.

## 7. Common build / run failures

| Symptom | Cause | Action |
| --- | --- | --- |
| `MSB3823` (net48) | Used `dotnet` instead of VS MSBuild | Switch to VS MSBuild, or set `GenerateResourceUsePreserializedResources` (needs review) |
| `Version.cs` shows as modified after a Release build | Release rewrites the version stamp (by design) | Commit the new value as part of the release |
| Plug-in loads but double-click does nothing | The `NeedToHack` branch | Check the Rhino version; older Rhino takes over `BlockEdit` |
