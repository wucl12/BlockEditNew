# BlockEditNew

**A clearer, faster way to edit blocks and groups in Rhino.**

**English** | [简体中文](README.zh-CN.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Rhino 6.25+ | 7 | 8](https://img.shields.io/badge/Rhino-6.25%2B%20%7C%207%20%7C%208-2f9e44.svg)](#requirements)
[![Windows | macOS](https://img.shields.io/badge/platform-Windows%20%7C%20macOS-lightgrey.svg)](#requirements)

[Official website](https://wucl12.cn/BlockEditNew/) · [Food4Rhino](https://www.food4rhino.com/en/app/block-edit-new) · [Issues](https://github.com/wucl12/BlockEditNew/issues) · [Documentation](docs/README.md)

[![BlockEditNew](docs/images/cover.jpg)](docs/images/cover.jpg)

## Overview

BlockEditNew is a free, open-source Rhino plug-in that turns block and group editing into a fast, visual workflow. Double-click a block or group to edit it in place, use the on-screen button menu for common operations, and save or cancel when you are done — while Undo/Redo, nested definitions, and save/reopen recovery keep working.

Developed and maintained by [wucl12](https://github.com/wucl12).

## Highlights

- **Visual, in-place editing** — Double-click a block or group to enter editing and get a compact button menu in the viewport. Double-click empty space to save and close (configurable). Nested blocks and groups can be opened one after another.
- **Control over the editing context** — Lock or hide objects outside the current definition, and switch between the two modes. Add or remove objects, and work with non-uniformly scaled blocks.
- **Definition tools** — Rename a block, change its origin without moving existing instances, or make it unique. Changes take effect when you save.
- **Built for real modeling work** — Undo/Redo is supported throughout the editing flow. Editing state is stored in Rhino UserData, allowing an edit to be recovered when a document is saved and reopened. Key actions are also available as commands for shortcuts and macros.
- **Customizable UI and behavior** — Run `BlockEditSettings` to choose top-level buttons, position the menu, configure double-click and Esc behavior, adjust display options, or disable the button menu and group editing entirely.
- **More than blocks** — Group and nested-group editing is supported, along with a toolbox of helper commands for batch block operations, layer management, view export, Grasshopper loading, scatter tools, and more.

## Screenshots

| Block editing | More block tools |
| :---: | :---: |
| ![Block-editing button menu](docs/images/block-edit-menu.jpg) | ![Expanded block-editing tools](docs/images/block-edit-expanded.jpg) |

![Group-editing button menu](docs/images/group-edit.jpg)

## Requirements

- Rhino 6.25+ on Windows.
- Rhino 7 or Rhino 8 on Windows or macOS.
- Rhino 8.20 and later adds native compatibility and Package Manager installation.

## Installation

### Rhino 8.20 and later

Install or update BlockEditNew through Rhino's Package Manager (`PackageManager`). This is the simplest way to get updates and avoid manual file management.

### Manual installation (Rhino 6.25+, Rhino 7, or Rhino 8 without Package Manager)

1. Download the latest `BlockEditNew.rhp` from [GitHub Releases](https://github.com/wucl12/BlockEditNew/releases/latest).
2. Place it in a permanent folder. On Windows, if the file is blocked, open its **Properties** and select **Unblock**.
3. Open Rhino and drag `BlockEditNew.rhp` into a viewport, or install it from `PlugInManager`.
4. Run `BlockEditNew`. On Rhino versions before 8.20, the command is named `BlockEdit`.

## Command highlights

| Area | Examples |
| --- | --- |
| Editing | `BlockAdd`, `BlockRemove`, `BlockChangeName`, `BlockChangeOrigin`, `BlockUnique`, `BlockSave`, `BlockCancel`, `BlockLockHideOutside`, `ShowSameBlock`, `GroupEdit` |
| Batch and block tools | `RenameAllBlock`, `UniqueBlocks`, `ChangeBlockLayer`, `ExtractBlockMember`, `GroupToBlock`, `LayerToBlock` |
| Layers and display | `BlockFocus`, `IsolateLayers`, `UnIsolateLayers`, `DeleteLayerEnhance`, `MoveLayers` |
| Utilities | `GHLoadManager`, `ExportNamedViews`, `Scatter`, `ScatterOnSurface` |

See the [full command reference](docs/COMMANDS.md) for every command, its status, and its GUID.

## Customization

Run `BlockEditSettings` to open the settings dialog. You can customize the main menu buttons, fix the menu in the top-left or top-right, toggle double-click editing or saving, change what Esc does, adjust display and preview options, and disable specific double-click behaviors, the button menu, or group editing.

## Privacy and network access

BlockEditNew is local-first. On first launch it shows a consent notice; **no network request is made and no usage data is collected until you agree**. Declining disables only the plug-in's network features — local editing continues to work normally, and the choice is remembered.

After you agree, the plug-in may:

- Send limited usage statistics — feature counts, plug-in and Rhino versions, platform, an installation ID, and a hashed device identifier when available. No user names, file names, models, geometry, command arguments, or free text are sent.
- Check for updates and notices by requesting a public JSON file over HTTPS, without sending identifiers.

To change your decision later, delete `usage-consent.state` from the plug-in settings folder and restart Rhino. See [Open source and network behaviour](docs/en/OPEN_SOURCE.md) for the exact fields, endpoints, and removal instructions.

## Documentation

- [Documentation hub](docs/README.md)
- [Architecture](docs/en/ARCHITECTURE.md) — runtime flow, core data structures, and module map
- [Development](docs/en/DEVELOPMENT.md) — setup, build, debugging, and manual test checklist
- [Open source and network behaviour](docs/en/OPEN_SOURCE.md) — network data, consent flow, and removal
- [Known issues](docs/en/KNOWN_ISSUES.md) — known defects, technical debt, and toolchain notes
- [Command reference](docs/COMMANDS.md) — command names, status, GUIDs, and tracking ids
- [Glossary](docs/GLOSSARY.md) — domain and code terms
- [Code index](docs/CODE_INDEX.md) — file-by-file responsibilities
- [Changelog](CHANGELOG.md)

## Contributing

Bug reports and pull requests are welcome. Please read [CONTRIBUTING](CONTRIBUTING.md) before opening a pull request; for bug reports, include your Rhino version, steps to reproduce, and expected versus actual behavior.

## License

[MIT License](LICENSE) © 2026 wucl12

---

[Official website](https://wucl12.cn/BlockEditNew/) · [Food4Rhino](https://www.food4rhino.com/en/app/block-edit-new) · [Issues](https://github.com/wucl12/BlockEditNew/issues) · [简体中文](README.zh-CN.md)
