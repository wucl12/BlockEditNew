# Known issues and technical debt

**English** | [中文](../zh/KNOWN_ISSUES.md)

> This file records current known issues, intentional technical debt and process gaps. When an item is resolved, update its entry and record how it was verified (Rhino version / steps / result).

Severity: **High** = corrupts data or blocks the build; **Medium** = affects functionality or maintenance; **Low** = polish.

## A. Build and toolchain

### A1. Medium — `dotnet` cannot build `net48` (MSB3823)

- Location: the `System.Resources.Extensions` reference in [BlockEditNew.csproj](../../BlockEditNew/BlockEditNew.csproj).
- Symptom: `error MSB3823: Non-string resources require the GenerateResourceUsePreserializedResources property to be set to true`.
- Impact: command-line and CI builds must use VS MSBuild, which makes future automation harder.
- Suggested action: set `<GenerateResourceUsePreserializedResources>true</...>` and re-test, or document that only VS builds are supported.

### A2. Low — assembly version metadata disagrees

- `<Version>1.0` disagrees with `AssemblyVersion` / `FileVersion` `2.0.0.0` (see [BlockEditNew.csproj](../../BlockEditNew/BlockEditNew.csproj)).
- Update checks use the `yyyy.MM.dd.HHmm` date version in `Version.cs`; unify or document the purpose of the other versions.

## B. Deliberate technical debt (`#warning`)

The code contains 5 warning markers (in 4 files), intentionally left by the author as technical debt; when touching those files, consider paying the debt down:

| Location | Content |
| --- | --- |
| [ProcessPreview_Base.cs:29](../../BlockEditNew/UI/Menu/ProcessPreview_Base.cs#L29) | `PreviewBoundingBox should be split up. Unclear here. Rewrite later` |
| [SaveBlockHelper.cs:54](../../BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs#L54) | `WIP Check Invalid Objects` |
| [SaveBlockHelper.cs:77](../../BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs#L77) | `whether to clear all layers or only this layer` |
| [AddHelper_Group.cs:165](../../BlockEditNew/Editor/Groups/GroupHelper/AddHelper_Group.cs#L165) | `WIP known bug: nested group removal of GroupIndex` |
| [KeepGroupInUndoHelper.cs:45](../../BlockEditNew/Editor/Groups/GroupHelper/KeepGroupInUndoHelper.cs#L45) | every Undo inside a group fires this event — mind the blast radius |

> The `net7.0` target sets `WarningLevel` to `0`, so only `net48` builds show these warnings.

## C. Unfinished commands

The following commands carry `// TODO: complete command` and are implemented but incomplete / needing review:

| Command | Location |
| --- | --- |
| `BlockInCPlane` | [BlockInCPlaneCommand.cs:77](../../BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs#L77) |
| `BlockReset` | [BlockResetCommand.cs:68](../../BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs#L68) |
| `BlockToGroup` | [BlockToGroupCommand.cs:53](../../BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs#L53) |
| `BlockSelectedObjects` | [BlockSelectedObjects.cs:96](../../BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs#L96) |
| `GroundObjects` | [GroundObjectsCommand.cs:65](../../BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs#L65) |
| `ShowObjectInfoOnScreen` | [ShowObjectInfoOnScreen.cs:222](../../BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs#L222) |

> These commands are also marked `unfinished` in [COMMANDS](../COMMANDS.md).

## D. Potential risks to review

### D1. Needs review — `MachineId.GetMachineWin` may throw NullReferenceException

- Location: [MachineId.cs:52](../../BlockEditNew/Helper/MachineId.cs#L52): `key0.GetValue("MachineGuid").ToString()`. If the registry key exists but the value is missing, this throws.
- Impact: `UsageBootstrap.GetUserId()` catches it and leaves the statistics `UserId` empty (statistics still upload); version checks use the public static JSON and are unaffected.

### D2. Low — the `Localize` init flag looks inverted

- Location: [Localize.cs:49](../../BlockEditNew/Helper/Localize.cs#L49): `_needInit = true;` inside the getter; it looks like it should be `false`.
- Impact: the language is re-evaluated on every access. Harmless behaviourally, but a logic smell.

## E. Privacy and security

See [OPEN_SOURCE](OPEN_SOURCE.md). In short:

- Usage statistics use HTTPS + gzip and send feature ids/counts, daily `active`, plug-in/Rhino versions, platform, a random install UUID and an optional hashed device identifier. The consent window appears on first load or an agreement version change; no statistics are sent and no `update.json` request is made before agreement. Declining turns off networking while local features remain available, and the prompt is not repeated unless `usage-consent.state` is deleted or the agreement version changes. After agreeing, `Helper/Usage/` can be edited or removed under the MIT licence; see OPEN_SOURCE 2.4.
- Version checks/notices use an HTTPS GET of the public `https://wucl12.cn/BlockEditNew/update.json`, with no identifier, Cookies or request body; a single global notice with no per-user or per-read statistics.
- Notice URLs must be absolute https URLs; `AttentionRaiser` checks https again before `Process.Start`; there is currently no domain allow-list.
- The repository contains no secrets or credentials.

## F. Process gaps

| Gap | Impact | Suggested action |
| --- | --- | --- |
| No unit tests | All regression testing is manual | Extract at least the pure logic (version comparison, manifest parsing, rename patterns) and test it |
| No CI | Builds and compatibility depend on discipline | Start with a "build net48 + net7.0 via VS MSBuild" pipeline |
| No automated encoding/EOL guard | Editors can corrupt files | Consider `.editorconfig` (after confirming it adds no unwanted style changes) |

## G. Behaviours that are *not* bugs

- **Group "cancel" is a save**: [GroupProcess.PerformCancel](../../BlockEditNew/Editor/Groups/GroupProcess.cs#L77) calls `PerformSave()`. Intentional — do not "fix" it.
- **The command is named `BlockEdit` on older Rhino**, decided by [CompatibleHelper.NeedToHack](../../BlockEditNew/Helper/CompatibleHelper.cs#L12). A compatibility strategy, not a typo.
