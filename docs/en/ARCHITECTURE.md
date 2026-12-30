# Architecture

**English** | [中文](../zh/ARCHITECTURE.md)

This document describes how BlockEditNew runs and what its core data structures are. Paths are relative to the `BlockEditNew/` project folder.

## 1. The big picture

Rhino's native block editing explodes an instance, lets the user edit the definition, and finishes with `BlockEdit`; group editing rides on the `Group` attribute. BlockEditNew layers a **nestable editing transaction** on top:

1. A **process stack** (`ProcessStack`) represents which levels are open (block-in-block, group-in-block, group-in-group).
2. A **per-object bookkeeping system** (`InEditInfo` + `ObjInfo`, stored as Rhino UserData) records whether an object is new/modified/outside/to-be-hidden, per level.
3. A `DisplayConduit` (`InEditUI`) draws the on-screen button menu and previews.
4. Saving merges the bookkeeping back into the block definition/group and cancelling rolls it back; a custom 3dm chunk enables crash recovery.

## 2. Runtime lifecycle

```text
Rhino starts
  └─ BlockEditNew_Plugin.OnLoad        (loads early when CompatibleHelper.NeedToHack)
       ├─ MouseClickWatcher.Enabled = true
       │    ├─ double-click block/group → Starter_Block / Starter_Group
       │    │     └─ BlockProcess / GroupProcess  (Process_Base)
       │    │           ├─ Init()              enter the editing transaction
       │    │           │    ├─ ProcessStack.Push
       │    │           │    ├─ ProcessObjects.ScanObjects
       │    │           │    ├─ PerformInit()  explode/hide/origin/align/track
       │    │           │    └─ InEditUI.LinkCurrentPreview
       │    │           ├─ Save() / Cancel()   end the transaction
       │    │           │    └─ EnsureQuit → ProcessStack.Pop
       │    │           └─ InitFromCrash()     recovery when a file is opened
       │    └─ double-click empty space / Esc → BlockSaveCommand / EscapeHelper
       └─ UsageBootstrap.Install()       checks consent on the first Rhino idle; starts PluginStats and UpdateChecker only after agreement
```

`BlockEditNew_Plugin.OnShutdown` calls `UpdateChecker.Stop()` to stop the version-check timer, then `UsageBootstrap.Shutdown()`: it stops counting, waits at most 3 seconds for the pending batch, and disposes the client.

## 3. Module map

| Folder | Responsibility |
| --- | --- |
| `BlockEditNew_Plugin.cs` | Plug-in entry; 3dm read/write; crash-recovery entry |
| `Editor/Stacks/` | `ProcessStack`, `Process_Base`: editing transactions and lifecycle |
| `Editor/Block/` | `BlockProcess` plus `BlockHelper/` (explode, save, origin, same-definition instances, CPlane align) |
| `Editor/Groups/` | `GroupProcess` plus `GroupHelper/` (ungroup, rename, keep-group-in-undo) |
| `Editor/EditInfo/` | Bookkeeping: `InEditInfo`, `ObjInfo`, `BlockEditUserData`, `ObjectWatcher`, `RecoverHelper` |
| `Editor/EditorHelper/` | Cross-cutting helpers: `ProcessObjectsControl`, `EditInfoControl`, `UndoHelper`, `OutsideObjectsHelper` |
| `Editor/Types/` | Enums such as `EditType`, `GetEditInfoResult`, `ObjectState`, `ShowHideMode` |
| `Commands/EditorCommands/` | Commands behind the in-edit buttons (save/cancel/rename/origin/unique…) |
| `Commands/AuxiliaryCommands/` | Block↔group, layer and batch-rename helpers |
| `Commands/OrangePetals/` | Standalone utilities unrelated to the editing flow |
| `UI/` | `InEditUI` (`DisplayConduit`), `MouseClickWatcher`, `DebugPreview` |
| `UI/Menu/` | `ButtonControl`, `ButtonPainter`, `Preview_Block`, `Preview_Group` |
| `UI/Elemets/` | Button model, `ButtonType` enum (also the tracking ids) |
| `Settings/` | `SettingsManager` and `CustomSettings` |
| `Helper/` | `Localize`, `CommandSetting`, `CompatibleHelper`, `AttentionRaiser`, `Usage` (tracking facade), `Verify` (version state), etc. |
| `Helper/Usage/` | PluginStats usage-statistics implementation (`UsageBootstrap`, `UsageSink`, `NoticeDialog`); removable as a folder |
| `Helper/UpdateCheck/` | Version check and notices (`UpdateChecker` reads the public static JSON, `NetInfo` holds its URL); removable as a folder |
| `PluginStats/` | PluginStats C# client sources (HTTPS statistics), compiled into the plug-in |

## 4. Core concepts

### 4.1 Blocks and instances

A Rhino block is an instance object (`InstanceObject`) plus a definition (`InstanceDefinition`). On entering edit mode BlockEditNew:

- explodes the instance into real objects (`ExplodeHelper_Block`) and registers them in `ProcessObjectsControl`;
- hides the instance reference (`BlockInstanceReferences`);
- inserts a locked/hidden **origin point** (`BlockOriginPoints`, `OriginHelper_Block`) that carries the block origin;
- writes everything back into the definition on save (`SaveBlockHelper`).

### 4.2 Groups

A Rhino group is just a set of object attributes. While editing, `UngroupHelper_Group` temporarily ungroups, `KeepGroupInUndoHelper` keeps group membership alive across Undo, and `RecoverGroup` regroups on save.

### 4.3 Processes and the editing stack

- `Process_Base` is the abstract base defining `Init / Save / Cancel / InitFromCrash` plus the hooks `PerformInit / PerformSave / PerformCancel / CleanAtLastOrFail`.
- `ProcessStack` is a static stack; bottom-to-top is the nesting depth. `CurrentProcess` and `ParentProcess` encode nesting.
- Entering the first level enables `ObjectWatcher` and `InEditUI`; emptying the stack disables and clears them.
- `IsSameNestedEdit` distinguishes block-in-block from group-in-block for tracking purposes.

### 4.4 Object bookkeeping (EditInfo)

Every object touched by an edit carries a `BlockEditUserData` holding an `ObjInfo_Stack`: one `ObjInfo` pushed per level. Each `ObjInfo` records that level's `InEditInfo` flags:

| Flag | Meaning |
| --- | --- |
| `Exploded` | Exploded from the instance at this level |
| `NewAdded` / `Modified` | Added / modified at this level |
| `Outside` | Outside object at this level |
| `KeepHidden` / `KeepLock` | Must stay hidden / locked |
| `IsBlockInstanceReference` | The block instance reference |
| `IsBlockOriginPoint` | This level's block origin |
| `IsRemovedInEdit` | Removed at this level, handled on save |
| `IsOutsideAsCut` | Outside object cut into the edit |
| `From_OutsideAdded` | Copied/moved in from outside |
| `IsGroupSourceObj` | Source object of a group |

`EditInfoControl.CheckObjectEditInfo` returns a `GetEditInfoResult` telling whether a piece of UserData belongs to this level, a parent, the previous object, or another process (paste/recovery).

### 4.5 Outside objects

While editing a block, the rest of the document is "outside". `OutsideObjectsHelper` applies the user's current mode (normal/hidden/locked) and restores it on exit. See `InEditInfo.IsOutside_*` and `ObjectState`.

### 4.6 Undo

`UndoHelper` records the Undo serial number at open time and at save time and exposes `RecordUndoGeneral / RecordUndoAtSaving / ActiveUndo / DeleteInEditUndos / IncreaseUndoNumber`. `Process_Base` also registers a custom Undo event: undoing while editing triggers `Cancel()`. Groups add `KeepGroupInUndoHelper` on top.

### 4.7 UI and previews

`InEditUI` derives from `DisplayConduit` and draws `Preview_Block` / `Preview_Group` (bounding box, name, button menu) in `PostDrawObjects / DrawOverlay`. Hit-testing goes `MouseClickWatcher` → `InEditUI.CaptureMouseDown/Up` → `ButtonControl`; button commands run through `RunCommandWhileEditing` against the correct document.

### 4.8 Settings

`SettingsManager` treats the `CustomSettings` enum as **line numbers** in a plain-text file:

- Windows: `%APPDATA%\McNeel\Rhinoceros\BlockEditNew\BlockEditNewSettings.txt`
- macOS: `~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew/BlockEditNewSettings.txt`

Each line is `NNN_true` / `NNN_false`. **The numeric enum values are therefore a persistence contract**, and retired entries may only keep their slot.

### 4.9 Localization

`Helper/Localize.cs` inspects `Rhino.UI.Localization.CurrentLanguageId` and exposes every string as `RunningInEnglish ? "EN" : "CN"`. The Chinese language ids are 2052/3076/5124/4100/1028.

### 4.10 Network and update check

There are two independent network paths:

- **Usage statistics (PluginStats, HTTPS)**: each button/command calls the facade `Usage.Mark(ButtonType)` (71 code call sites in 64 files: 70 direct `ButtonType` members plus one call through the `invokeType` variable; the value is still `ButtonType` itself). Only after explicit consent (`usage-consent.state` has a matching `version` and `consent=agreed`) does `UsageBootstrap` create `PluginStatsClient` and point `Usage.Sink` at `UsageSink`, which calls `CountFeature(ushort)`; before consent no statistics are sent. The first count on each local day adds `active` and immediately tries to send; afterwards a batch is sent every 15 minutes; `OnShutdown` waits at most 3 seconds for `FlushAsync`. Requests go to `https://stats.wucl12.cn/v1/ingest` as gzip JSON and contain feature numeric ids and counts, `active`, plug-in/Rhino versions, platform, a random install UUID and an optional device identifier (the SHA-256 hex, 64 chars, of device information; the raw information is never sent) — no user name, time zone or language. Consent is checked once on the first Rhino idle after startup: when no choice exists (or the agreement version changed), a consent dialog (title + short title + scrollable full notice + two equal-width buttons; closing the window opens a "Close means consent" confirmation, and Cancel keeps the dialog open) appears once, with its text in `PluginStats/PluginStatsAgreement.cs`; an agreed version starts statistics and update checks, a declined version stays off, and entering block/group editing no longer checks or shows the dialog. `notice_version` and `install_id` live in `pluginstats.state` in the settings directory; consent lives in `usage-consent.state` beside it.
- **Version check and notices (public static JSON, HTTPS)**: only after the user agrees to statistics does `UsageBootstrap` call `UpdateChecker.Start()`, which checks about one minute after start and then every 30 minutes; while unchosen or declined, no `update.json` request is made. `UpdateChecker` uses `HttpClient` to GET `https://wucl12.cn/BlockEditNew/update.json` (`NetInfo.ManifestUrl`) with no identifiers, Cookies or request body. The JSON fields are `plugin`, `latest` (15-character `yyyy.MM.dd.HHmm`) and an optional single `notice` (`id`, `zh`, `en`, `url`); `latest` feeds `Verify` (the UI reads `HasNewVersion`, etc.) and the notice feeds `AttentionRaiser` (language selected by `zh`/`en` with fallback; de-duplicated per Rhino session by MD5 of the text; `url` must be https). The notice is one global item with no per-user or per-read statistics.

The `Usage` facade, `IUsageSink`, `MachineId` and `Verify` form the shared layer. Delete `Helper/Usage/` and drop `UsageBootstrap.Install()` from `OnLoad` and `UsageBootstrap.Shutdown()` from `OnShutdown` to remove statistics and the consent gate (`Usage.Sink` then stays `null`). Note that `UpdateChecker` is started by `UsageBootstrap` after agreement; before deleting `Helper/Usage/`, keep version checks by calling `UpdateChecker.Start()` yourself in `OnLoad`. Delete `Helper/UpdateCheck/` and remove (or keep harmlessly) `UpdateChecker.Stop()` from `OnShutdown` to remove version checks. See [OPEN_SOURCE](OPEN_SOURCE.md) for details.

### 4.11 Document persistence and crash recovery

In `WriteDocument`, if the edit stack is non-empty, `BlockEditNew_Plugin` writes a custom 3dm chunk (code `1034458275u`, major 1, minor 0) containing only `ProcessStack.Count`. On open, `ReadDocument` reads that count and hands it to `RecoverHelper.RecoverEditing(count)`, which rebuilds the editing state level by level. `ShouldCallWriteDocument` keeps this conditional.

## 5. Key data flows

### 5.1 Entering an edit (block example)

1. `BlockEditNewCommand.RunCommand` → `Starter_Block.GetBlockToEdit` resolves the instance.
2. `new BlockProcess(doc, instanceObject)` → `Init()`.
3. `ProcessStack.Push` assigns `StackIndex` and the parent process.
4. `ProcessObjects.ScanObjects` walks the document and, via `EditInfoControl`, sorts every object into the various `HashSet`s (in-edit, keep-hidden, keep-locked, outside, …).
5. `PerformInit`: clear origins → apply outside state → explode and record → hide instance refs → add origin → find same-definition instances → align CPlane → `Usage.Mark`.
6. `InEditUI.LinkCurrentPreview` takes over drawing; Esc and document events are registered.

### 5.2 Save / cancel

- `Save`: pause `ObjectWatcher` → clear document events → `PerformSave` → `Usage.Mark(SaveTotal)` → `EnsureQuit` (`CleanAtLastOrFail` → pop → restore parent preview → restore Undo → redraw).
- `Cancel` is isomorphic, just running `PerformCancel`.
- Both use `try/finally` so the stack pops even on error, preventing a stuck edit mode.

### 5.3 Crash recovery

The stack depth is written when the document is saved. Opening it runs `ReadDocument` → `RecoverHelper` → per-level `InitFromCrash` (which does not modify original objects, only rebuilds bookkeeping). The user continues with the `BlockEditFromCrash` command.

## 6. Extension points

- **New command**: derive from `Rhino.Commands.Command`; see the recipes in [AGENTS](../../AGENTS.md) and [COMMANDS](../COMMANDS.md).
- **New button**: `ButtonType` + `UI/Menu`.
- **New setting**: append at the end of `CustomSettings`.
- **New string**: add both languages in `Localize`.
- **New edit type**: derive from `Process_Base` (today only Block and Group exist in `EditType`).

## 7. Version compatibility trick

`CompatibleHelper.NeedToHack` returns `true` below Rhino `8.20.25107`. In that case:

- the plug-in loads at startup (`LoadTime.AtStartup`);
- the main command's English name becomes `BlockEdit`, taking over the native command and double-click behaviour, with a hidden companion `BlockDblClk_OverrideCommand`.

On newer Rhino the command is `BlockEditNew` and loads on demand.
