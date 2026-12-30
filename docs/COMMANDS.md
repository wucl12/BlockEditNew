# 命令与追踪编号对照表 / Command & tracking reference

[中文](#中文) | [English](#english)

---

## 中文

本项目的 Rhino 命令由多个 `Rhino.Commands.Command` 子类提供。**命令的 `Guid` 与 `EnglishName` 是不可更改的对外契约**（用户宏、按钮、追踪编号都依赖它们）；新增命令请使用全新 GUID。

- **Editor**：编辑态按钮对应的命令，仅在编辑流程中有意义。
- **Auxiliary**：图块/组/图层辅助命令，可随时使用。
- **OrangePetals**：与编辑流程独立的杂项工具。
- **Status** 中的 `unfinished` 表示源码里带有 `// TODO: complete command`，使用前请先复核（见 [KNOWN_ISSUES](zh/KNOWN_ISSUES.md) 第 C 节）。

> 主命令 `BlockEditNewCommand` 的英文名是动态的：Rhino 版本低于 `8.20.25107` 时为 `BlockEdit`（接管原生命令），否则为 `BlockEditNew`。

### 命令总表（共 60 条）

| Command | Class | GUID | Category | Status | File |
| --- | --- | --- | --- | --- | --- |
| BlockEdit / BlockEditNew | BlockEditNewCommand | ca63a3f4-579d-4dcf-98bc-c3236d95c622 | Editor | stable | [BlockEditNewCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand.cs) |
| BlockDblClk_OverrideCommand | BlockEditNewCommand_Override | 7FA6C73D-437A-4290-9754-CD7D81F84C6D | Editor | stable (hidden) | [BlockEditNewCommand_Override.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand_Override.cs) |
| BlockAdd | BlockAddCommand | de55c080-9a23-4090-b010-d89d3cb5b3f1 | Editor | stable | [BlockAddCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockAddCommand.cs) |
| BlockCancel | BlockCancelCommand | a2385bea-1ab7-4495-96c8-8719d7540e08 | Editor | stable | [BlockCancelCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockCancelCommand.cs) |
| BlockChangeName | BlockChangeNameCommand | 0456f30e-761b-443f-8982-55d7177d415c | Editor | stable | [BlockChangeNameCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeNameCommand.cs) |
| BlockChangeOrigin | BlockChangeOriginCommand | 7c5771d3-738a-459e-8384-382306299052 | Editor | stable | [BlockChangeOriginCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeOriginCommand.cs) |
| BlockDisableMenuButtons | BlockDisableMenuButtonsCommand | 357da532-f92c-410c-ae84-ca438a7e9663 | Editor | stable | [BlockDisableMenuButtonsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockDisableMenuButtonsCommand.cs) |
| BlockEditFromCrash | BlockEditFromCrashCommand | 629d7404-89db-4b57-ae92-3faaf697b52d | Editor | stable | [BlockEditFromCrashCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditFromCrashCommand.cs) |
| BlockEditSettings | BlockEditSettingsCommand | a8db922e-48ae-4862-b22f-daed2fb776fe | Editor | stable | [BlockEditSettingsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditSettingsCommand.cs) |
| BlockFocus | BlockFocusCommand | c1c0f4f1-d941-4932-b5e6-4d2bb62f582b | Editor | stable | [BlockFocusCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockFocusCommand.cs) |
| BlockLockHideOutside | BlockLockHideOutsideCommand | 7f1b921f-0413-4b3f-9002-763727f33d18 | Editor | stable | [BlockLockHideOutsideCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockLockHideOutsideCommand.cs) |
| BlockRemove | BlockRemoveCommand | 328aa9be-55f2-4718-88c2-a48cd2968255 | Editor | stable | [BlockRemoveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockRemoveCommand.cs) |
| BlockSave | BlockSaveCommand | d3c59a49-73bd-44dc-b2fb-65a6b8aca19b | Editor | stable | [BlockSaveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockSaveCommand.cs) |
| BlockShowParent | BlockShowParentCommand | 0e0751d1-3ca9-4788-bf2d-db5660364102 | Editor | stable | [BlockShowParentCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockShowParentCommand.cs) |
| BlockUnique | BlockUniqueCommand | 172d3137-55ba-4690-8fa8-88a514be2441 | Editor | stable | [BlockUniqueCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockUniqueCommand.cs) |
| CPlaneAlignWithBlock | AlignCPlaneWithBlockCommand | a9ce54b2-f30d-478e-a6da-a87128a7f3ac | Editor | stable | [AlignCPlaneWithBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/AlignCPlaneWithBlockCommand.cs) |
| Debug_ShowBlockEditUserData | Debug_ShowBlockEditUserData | 1dc54767-048e-4f79-aed1-03b82ab3d625 | Editor | debug | [Debug_ShowBlockEditUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowBlockEditUserData.cs) |
| Debug_ShowHiddenObjectsUserData | Debug_ShowHiddenObjectsUserData | 17fb5496-4c6a-4d0b-a4ca-0f64387d6c89 | Editor | debug | [Debug_ShowHiddenObjectsUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowHiddenObjectsUserData.cs) |
| DisableDoubleClickOpenGroup | DisableDoubleClickOpenGroupCommand | b299b659-e008-4822-b951-be9420f566ba | Editor | stable | [DisableDoubleClickOpenGroupCommand.cs](../BlockEditNew/Commands/EditorCommands/DisableDoubleClickOpenGroupCommand.cs) |
| GroupEdit | GroupEditCommand | 08a01a76-cfe3-4efc-83f1-8af18f5ff2d8 | Editor | stable | [GroupEditCommand.cs](../BlockEditNew/Commands/EditorCommands/GroupEditCommand.cs) |
| ShowSameBlock | ShowSameBlockCommand | d82d0dbb-26f1-4cb0-9140-a68030b476b9 | Editor | stable | [ShowSameBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/ShowSameBlockCommand.cs) |
| BlockInCPlane | BlockInCPlaneCommand | ebd0c643-100e-4d75-bdc9-4002d3d74946 | Auxiliary | **unfinished** | [BlockInCPlaneCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs) |
| BlockReset | BlockResetCommand | 8b35994f-4875-46f9-963c-a0627d78bab5 | Auxiliary | **unfinished** | [BlockResetCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs) |
| BlockSelectedObjects | BlockSelectedObjects | f42268d7-4072-45dd-84a2-30b846983712 | Auxiliary | **unfinished** | [BlockSelectedObjects.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs) |
| BlockToGroup | BlockToGroupCommand | 673ca022-8c51-4a3c-bf69-ba9b86fac39d | Auxiliary | **unfinished** | [BlockToGroupCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs) |
| ChangeBlockLayer | BlockChangeLayerCommand | 5f0f68da-a695-457e-af92-baf8f16e9bd5 | Auxiliary | stable | [BlockChangeLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockChangeLayerCommand.cs) |
| DeleteLayerEnhance | DeleteLayerEnhanceCommand | 66aef240-0be7-41f0-8ad0-5edc0d00a972 | Auxiliary | stable | [DeleteLayerEnhanceCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/DeleteLayerEnhanceCommand.cs) |
| GroundObjects | GroundObjectsCommand | 4144967e-f0ef-4a4f-988a-caaa903c4086 | Auxiliary | **unfinished** | [GroundObjectsCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs) |
| GroupToBlock | GroupToBlockCommand | 7249190c-ef39-47c3-93f4-6790016495f2 | Auxiliary | stable | [GroupToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroupToBlockCommand.cs) |
| IsolateLayers | IsolateLayerCommand | dd55ad72-c761-47a1-8dd3-84f03d9b6386 | Auxiliary | stable | [IsolateLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs) |
| UnIsolateLayers | UnIsolateLayerCommand | 66ba8650-4b84-4881-bd15-568bc6e78753 | Auxiliary | stable | [IsolateLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs) |
| LayerToBlock | LayerToBlockCommand | c55b3866-33e3-4851-99d0-df4a1073a276 | Auxiliary | stable | [LayerToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerToBlockCommand.cs) |
| LayerVisibleInvert | LayerVisibleInvertCommand | 7368eefa-2efb-44f1-a0ee-88caa679adf2 | Auxiliary | stable | [LayerVisibleInvertCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerVisibleInvertCommand.cs) |
| PerformBlockRename | PerformBlockRenameCommand | 68155d2f-7181-40de-b8cf-705f3f92c86f | Auxiliary | stable | [PerformBlockRenameCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PerformBlockRenameCommand.cs) |
| RenameAllBlock | RenameAllBlockCommand | 0907970b-f833-496f-8ddf-0271f3e72c9f | Auxiliary | stable | [RenameAllBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockCommand.cs) |
| UniqueBlocks | UniqueBlocksCommand | 197484a7-834c-4fff-8aa0-c31e9e44683a | Auxiliary | stable | [UniqueBlocksCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/UniqueBlocksCommand.cs) |
| AlignGrid | AlignGrid | 732b47a4-d191-47c7-b3ef-0b8a7d52cc14 | OrangePetals | stable | [AlignGrid.cs](../BlockEditNew/Commands/OrangePetals/AlignGrid.cs) |
| CurveToColumns | CurveToColumns | b316a3c4-30df-4745-99ae-8650d6c47d1b | OrangePetals | stable | [CurveToColumns.cs](../BlockEditNew/Commands/OrangePetals/CurveToColumns.cs) |
| ExportNamedViews | ExportNamedViews | bdba8cb8-0577-43a6-ac25-6da433834817 | OrangePetals | stable | [ExportNamedViews.cs](../BlockEditNew/Commands/OrangePetals/ExportNamedViews.cs) |
| ExportPerLayer | ExportPerLayer | 9603469b-1889-4f06-b335-64a62e4ace05 | OrangePetals | stable | [ExportPerLayer.cs](../BlockEditNew/Commands/OrangePetals/ExportPerLayer.cs) |
| ExtendBothSide | ExtendBothSide | 9397b160-9dc4-427b-8ebf-c206aab1812b | OrangePetals | stable | [ExtendBothSide.cs](../BlockEditNew/Commands/OrangePetals/ExtendBothSide.cs) |
| ExtractBlockMember | ExtractBlockMember | 63734c18-50ae-4517-900e-5c8f0b2dc7fb | OrangePetals | stable | [ExtractBlockMember.cs](../BlockEditNew/Commands/OrangePetals/ExtractBlockMember.cs) |
| GHLoadManager | GHLoadManager | beec5be6-81c4-4bee-b915-4fd453152547 | OrangePetals | stable | [GHLoadManager.cs](../BlockEditNew/Commands/OrangePetals/GHLoadManager.cs) |
| IsPlanarCurve | IsPlanar | 74b18fa1-7578-4cf9-af89-9e7e51f45759 | OrangePetals | stable | [IsPlanar.cs](../BlockEditNew/Commands/OrangePetals/IsPlanar.cs) |
| LayerColorToMaterial | LayerColorToMaterial | 6aef558e-2c64-4404-bd7b-5a8efa78f7d2 | OrangePetals | stable | [LayerColorToMaterial.cs](../BlockEditNew/Commands/OrangePetals/LayerColorToMaterial.cs) |
| LayerMaterialToColor | LayerMaterialToColor | 89d66f7e-72e6-472e-a267-7f5c858feed6 | OrangePetals | stable | [LayerMaterialToColor.cs](../BlockEditNew/Commands/OrangePetals/LayerMaterialToColor.cs) |
| LockLayerSwap | LockLayerSwap | 67c351bd-abd9-4f03-b984-4e8fd5ab6232 | OrangePetals | stable | [LockLayerSwap.cs](../BlockEditNew/Commands/OrangePetals/LockLayerSwap.cs) |
| LoftPolylineToMesh | LoftPolylineToMesh | b7126aa7-7103-4309-91c4-422e3f6a94cc | OrangePetals | stable | [LoftPolylineToMesh.cs](../BlockEditNew/Commands/OrangePetals/LoftPolylineToMesh.cs) |
| MeshPipe | MeshPipe | f92291cf-3732-48a4-9429-7e2ca300c053 | OrangePetals | stable | [MeshPipe.cs](../BlockEditNew/Commands/OrangePetals/MeshPipe.cs) |
| MoveLayers | MoveLayers | 2f3a782a-41a3-4502-86ba-8b9f75af5abf | OrangePetals | stable | [MoveLayers.cs](../BlockEditNew/Commands/OrangePetals/MoveLayers.cs) |
| ProjectMesh | ProjectMesh | ae3bfddc-1337-461e-9f84-8d641efa789f | OrangePetals | stable | [ProjectMesh.cs](../BlockEditNew/Commands/OrangePetals/ProjectMesh.cs) |
| RandomLayerColor | RandomLayerColor | 9c2a570f-8a40-4143-9161-a05333bb70c7 | OrangePetals | stable | [RandomLayerColor.cs](../BlockEditNew/Commands/OrangePetals/RandomLayerColor.cs) |
| RandomObjectColor | RandomObjectColor | d3bae9b6-a83f-411b-a603-fd3c6bc2082b | OrangePetals | stable | [RandomObjectColor.cs](../BlockEditNew/Commands/OrangePetals/RandomObjectColor.cs) |
| RandomRotate | RandomRotate | 3549aa1e-37c1-43b9-a95e-beedf45db98d | OrangePetals | stable | [RandomRotate.cs](../BlockEditNew/Commands/OrangePetals/RandomRotate.cs) |
| RandomSelect | RandomSelect | 07fe35af-9ed5-4d42-a409-8ea58b229080 | OrangePetals | stable | [RandomSelect.cs](../BlockEditNew/Commands/OrangePetals/RandomSelect.cs) |
| ReplaceObj | ReplaceObj | 62f7a16b-dcf5-48ee-bbb6-44e771c1fadf | OrangePetals | stable | [ReplaceObj.cs](../BlockEditNew/Commands/OrangePetals/ReplaceObj.cs) |
| Scatter | Scatter | 6734634a-50c4-427f-8385-f31c4f76891b | OrangePetals | stable | [Scatter.cs](../BlockEditNew/Commands/OrangePetals/Scatter.cs) |
| ScatterOnSurface | ScatterOnSurface | 006ff86f-7345-4212-9ab2-49ab7a61f3cb | OrangePetals | stable | [ScatterOnSurface.cs](../BlockEditNew/Commands/OrangePetals/ScatterOnSurface.cs) |
| SelectEveryNth | SelectEveryNth | 5dfb8341-a683-411f-9027-ad73f4b656f6 | OrangePetals | stable | [SelectEveryNth.cs](../BlockEditNew/Commands/OrangePetals/SelectEveryNth.cs) |
| ShowObjectInfoOnScreen | ShowObjectInfoOnScreen | ce116b44-e493-4c67-8b99-786879db2718 | OrangePetals | **unfinished** | [ShowObjectInfoOnScreen.cs](../BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs) |

### 追踪编号（`ButtonType`）

`UI/Elemets/ButtonType.cs` 同时承担两个角色：按钮标识与上传给服务器的统计编号。**已废弃的编号不可复用**（如 119/122/129/137 标注为 removed）。当前区段：

| 区段 | 含义 |
| --- | --- |
| 100–140 | 编辑态按钮与状态标记 |
| 141–146 | 与编辑相关的命令 |
| 150–165 | 辅助命令 |
| 200–224 | OrangePetals 工具 |

### 新增命令的步骤

1. 在 `Commands/...` 新建 `Command` 子类，声明一个全新的 `Guid` 与 `EnglishName`。
2. 若它出现在按钮菜单中，在 `ButtonType` 追加一个未使用的编号，并在命令里 `Usage.Mark(...)`。
3. 需要本地化文案则在 `Localize` 成对添加。
4. 更新本文件（按分类追加一行）。

---

## English

Rhino commands in this project are provided by several `Rhino.Commands.Command` subclasses. **A command's `Guid` and `EnglishName` are frozen contracts** (user macros, buttons and tracking ids depend on them); new commands must use brand-new GUIDs.

- **Editor**: commands behind the in-edit buttons; meaningful only during an editing session.
- **Auxiliary**: block/group/layer helpers, usable at any time.
- **OrangePetals**: standalone utilities unrelated to the editing flow.
- A **Status** of `unfinished` means the source carries `// TODO: complete command` — verify before relying on it (see section C of [KNOWN_ISSUES](en/KNOWN_ISSUES.md)).

> The main command `BlockEditNewCommand` has a dynamic English name: `BlockEdit` below Rhino `8.20.25107` (taking over the native command), otherwise `BlockEditNew`.

### Full command table (60 entries)

| Command | Class | GUID | Category | Status | File |
| --- | --- | --- | --- | --- | --- |
| BlockEdit / BlockEditNew | BlockEditNewCommand | ca63a3f4-579d-4dcf-98bc-c3236d95c622 | Editor | stable | [BlockEditNewCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand.cs) |
| BlockDblClk_OverrideCommand | BlockEditNewCommand_Override | 7FA6C73D-437A-4290-9754-CD7D81F84C6D | Editor | stable (hidden) | [BlockEditNewCommand_Override.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand_Override.cs) |
| BlockAdd | BlockAddCommand | de55c080-9a23-4090-b010-d89d3cb5b3f1 | Editor | stable | [BlockAddCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockAddCommand.cs) |
| BlockCancel | BlockCancelCommand | a2385bea-1ab7-4495-96c8-8719d7540e08 | Editor | stable | [BlockCancelCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockCancelCommand.cs) |
| BlockChangeName | BlockChangeNameCommand | 0456f30e-761b-443f-8982-55d7177d415c | Editor | stable | [BlockChangeNameCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeNameCommand.cs) |
| BlockChangeOrigin | BlockChangeOriginCommand | 7c5771d3-738a-459e-8384-382306299052 | Editor | stable | [BlockChangeOriginCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeOriginCommand.cs) |
| BlockDisableMenuButtons | BlockDisableMenuButtonsCommand | 357da532-f92c-410c-ae84-ca438a7e9663 | Editor | stable | [BlockDisableMenuButtonsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockDisableMenuButtonsCommand.cs) |
| BlockEditFromCrash | BlockEditFromCrashCommand | 629d7404-89db-4b57-ae92-3faaf697b52d | Editor | stable | [BlockEditFromCrashCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditFromCrashCommand.cs) |
| BlockEditSettings | BlockEditSettingsCommand | a8db922e-48ae-4862-b22f-daed2fb776fe | Editor | stable | [BlockEditSettingsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditSettingsCommand.cs) |
| BlockFocus | BlockFocusCommand | c1c0f4f1-d941-4932-b5e6-4d2bb62f582b | Editor | stable | [BlockFocusCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockFocusCommand.cs) |
| BlockLockHideOutside | BlockLockHideOutsideCommand | 7f1b921f-0413-4b3f-9002-763727f33d18 | Editor | stable | [BlockLockHideOutsideCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockLockHideOutsideCommand.cs) |
| BlockRemove | BlockRemoveCommand | 328aa9be-55f2-4718-88c2-a48cd2968255 | Editor | stable | [BlockRemoveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockRemoveCommand.cs) |
| BlockSave | BlockSaveCommand | d3c59a49-73bd-44dc-b2fb-65a6b8aca19b | Editor | stable | [BlockSaveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockSaveCommand.cs) |
| BlockShowParent | BlockShowParentCommand | 0e0751d1-3ca9-4788-bf2d-db5660364102 | Editor | stable | [BlockShowParentCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockShowParentCommand.cs) |
| BlockUnique | BlockUniqueCommand | 172d3137-55ba-4690-8fa8-88a514be2441 | Editor | stable | [BlockUniqueCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockUniqueCommand.cs) |
| CPlaneAlignWithBlock | AlignCPlaneWithBlockCommand | a9ce54b2-f30d-478e-a6da-a87128a7f3ac | Editor | stable | [AlignCPlaneWithBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/AlignCPlaneWithBlockCommand.cs) |
| Debug_ShowBlockEditUserData | Debug_ShowBlockEditUserData | 1dc54767-048e-4f79-aed1-03b82ab3d625 | Editor | debug | [Debug_ShowBlockEditUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowBlockEditUserData.cs) |
| Debug_ShowHiddenObjectsUserData | Debug_ShowHiddenObjectsUserData | 17fb5496-4c6a-4d0b-a4ca-0f64387d6c89 | Editor | debug | [Debug_ShowHiddenObjectsUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowHiddenObjectsUserData.cs) |
| DisableDoubleClickOpenGroup | DisableDoubleClickOpenGroupCommand | b299b659-e008-4822-b951-be9420f566ba | Editor | stable | [DisableDoubleClickOpenGroupCommand.cs](../BlockEditNew/Commands/EditorCommands/DisableDoubleClickOpenGroupCommand.cs) |
| GroupEdit | GroupEditCommand | 08a01a76-cfe3-4efc-83f1-8af18f5ff2d8 | Editor | stable | [GroupEditCommand.cs](../BlockEditNew/Commands/EditorCommands/GroupEditCommand.cs) |
| ShowSameBlock | ShowSameBlockCommand | d82d0dbb-26f1-4cb0-9140-a68030b476b9 | Editor | stable | [ShowSameBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/ShowSameBlockCommand.cs) |
| BlockInCPlane | BlockInCPlaneCommand | ebd0c643-100e-4d75-bdc9-4002d3d74946 | Auxiliary | **unfinished** | [BlockInCPlaneCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs) |
| BlockReset | BlockResetCommand | 8b35994f-4875-46f9-963c-a0627d78bab5 | Auxiliary | **unfinished** | [BlockResetCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs) |
| BlockSelectedObjects | BlockSelectedObjects | f42268d7-4072-45dd-84a2-30b846983712 | Auxiliary | **unfinished** | [BlockSelectedObjects.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs) |
| BlockToGroup | BlockToGroupCommand | 673ca022-8c51-4a3c-bf69-ba9b86fac39d | Auxiliary | **unfinished** | [BlockToGroupCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs) |
| ChangeBlockLayer | BlockChangeLayerCommand | 5f0f68da-a695-457e-af92-baf8f16e9bd5 | Auxiliary | stable | [BlockChangeLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockChangeLayerCommand.cs) |
| DeleteLayerEnhance | DeleteLayerEnhanceCommand | 66aef240-0be7-41f0-8ad0-5edc0d00a972 | Auxiliary | stable | [DeleteLayerEnhanceCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/DeleteLayerEnhanceCommand.cs) |
| GroundObjects | GroundObjectsCommand | 4144967e-f0ef-4a4f-988a-caaa903c4086 | Auxiliary | **unfinished** | [GroundObjectsCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs) |
| GroupToBlock | GroupToBlockCommand | 7249190c-ef39-47c3-93f4-6790016495f2 | Auxiliary | stable | [GroupToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroupToBlockCommand.cs) |
| IsolateLayers | IsolateLayerCommand | dd55ad72-c761-47a1-8dd3-84f03d9b6386 | Auxiliary | stable | [IsolateLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs) |
| UnIsolateLayers | UnIsolateLayerCommand | 66ba8650-4b84-4881-bd15-568bc6e78753 | Auxiliary | stable | [IsolateLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs) |
| LayerToBlock | LayerToBlockCommand | c55b3866-33e3-4851-99d0-df4a1073a276 | Auxiliary | stable | [LayerToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerToBlockCommand.cs) |
| LayerVisibleInvert | LayerVisibleInvertCommand | 7368eefa-2efb-44f1-a0ee-88caa679adf2 | Auxiliary | stable | [LayerVisibleInvertCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerVisibleInvertCommand.cs) |
| PerformBlockRename | PerformBlockRenameCommand | 68155d2f-7181-40de-b8cf-705f3f92c86f | Auxiliary | stable | [PerformBlockRenameCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PerformBlockRenameCommand.cs) |
| RenameAllBlock | RenameAllBlockCommand | 0907970b-f833-496f-8ddf-0271f3e72c9f | Auxiliary | stable | [RenameAllBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockCommand.cs) |
| UniqueBlocks | UniqueBlocksCommand | 197484a7-834c-4fff-8aa0-c31e9e44683a | Auxiliary | stable | [UniqueBlocksCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/UniqueBlocksCommand.cs) |
| AlignGrid | AlignGrid | 732b47a4-d191-47c7-b3ef-0b8a7d52cc14 | OrangePetals | stable | [AlignGrid.cs](../BlockEditNew/Commands/OrangePetals/AlignGrid.cs) |
| CurveToColumns | CurveToColumns | b316a3c4-30df-4745-99ae-8650d6c47d1b | OrangePetals | stable | [CurveToColumns.cs](../BlockEditNew/Commands/OrangePetals/CurveToColumns.cs) |
| ExportNamedViews | ExportNamedViews | bdba8cb8-0577-43a6-ac25-6da433834817 | OrangePetals | stable | [ExportNamedViews.cs](../BlockEditNew/Commands/OrangePetals/ExportNamedViews.cs) |
| ExportPerLayer | ExportPerLayer | 9603469b-1889-4f06-b335-64a62e4ace05 | OrangePetals | stable | [ExportPerLayer.cs](../BlockEditNew/Commands/OrangePetals/ExportPerLayer.cs) |
| ExtendBothSide | ExtendBothSide | 9397b160-9dc4-427b-8ebf-c206aab1812b | OrangePetals | stable | [ExtendBothSide.cs](../BlockEditNew/Commands/OrangePetals/ExtendBothSide.cs) |
| ExtractBlockMember | ExtractBlockMember | 63734c18-50ae-4517-900e-5c8f0b2dc7fb | OrangePetals | stable | [ExtractBlockMember.cs](../BlockEditNew/Commands/OrangePetals/ExtractBlockMember.cs) |
| GHLoadManager | GHLoadManager | beec5be6-81c4-4bee-b915-4fd453152547 | OrangePetals | stable | [GHLoadManager.cs](../BlockEditNew/Commands/OrangePetals/GHLoadManager.cs) |
| IsPlanarCurve | IsPlanar | 74b18fa1-7578-4cf9-af89-9e7e51f45759 | OrangePetals | stable | [IsPlanar.cs](../BlockEditNew/Commands/OrangePetals/IsPlanar.cs) |
| LayerColorToMaterial | LayerColorToMaterial | 6aef558e-2c64-4404-bd7b-5a8efa78f7d2 | OrangePetals | stable | [LayerColorToMaterial.cs](../BlockEditNew/Commands/OrangePetals/LayerColorToMaterial.cs) |
| LayerMaterialToColor | LayerMaterialToColor | 89d66f7e-72e6-472e-a267-7f5c858feed6 | OrangePetals | stable | [LayerMaterialToColor.cs](../BlockEditNew/Commands/OrangePetals/LayerMaterialToColor.cs) |
| LockLayerSwap | LockLayerSwap | 67c351bd-abd9-4f03-b984-4e8fd5ab6232 | OrangePetals | stable | [LockLayerSwap.cs](../BlockEditNew/Commands/OrangePetals/LockLayerSwap.cs) |
| LoftPolylineToMesh | LoftPolylineToMesh | b7126aa7-7103-4309-91c4-422e3f6a94cc | OrangePetals | stable | [LoftPolylineToMesh.cs](../BlockEditNew/Commands/OrangePetals/LoftPolylineToMesh.cs) |
| MeshPipe | MeshPipe | f92291cf-3732-48a4-9429-7e2ca300c053 | OrangePetals | stable | [MeshPipe.cs](../BlockEditNew/Commands/OrangePetals/MeshPipe.cs) |
| MoveLayers | MoveLayers | 2f3a782a-41a3-4502-86ba-8b9f75af5abf | OrangePetals | stable | [MoveLayers.cs](../BlockEditNew/Commands/OrangePetals/MoveLayers.cs) |
| ProjectMesh | ProjectMesh | ae3bfddc-1337-461e-9f84-8d641efa789f | OrangePetals | stable | [ProjectMesh.cs](../BlockEditNew/Commands/OrangePetals/ProjectMesh.cs) |
| RandomLayerColor | RandomLayerColor | 9c2a570f-8a40-4143-9161-a05333bb70c7 | OrangePetals | stable | [RandomLayerColor.cs](../BlockEditNew/Commands/OrangePetals/RandomLayerColor.cs) |
| RandomObjectColor | RandomObjectColor | d3bae9b6-a83f-411b-a603-fd3c6bc2082b | OrangePetals | stable | [RandomObjectColor.cs](../BlockEditNew/Commands/OrangePetals/RandomObjectColor.cs) |
| RandomRotate | RandomRotate | 3549aa1e-37c1-43b9-a95e-beedf45db98d | OrangePetals | stable | [RandomRotate.cs](../BlockEditNew/Commands/OrangePetals/RandomRotate.cs) |
| RandomSelect | RandomSelect | 07fe35af-9ed5-4d42-a409-8ea58b229080 | OrangePetals | stable | [RandomSelect.cs](../BlockEditNew/Commands/OrangePetals/RandomSelect.cs) |
| ReplaceObj | ReplaceObj | 62f7a16b-dcf5-48ee-bbb6-44e771c1fadf | OrangePetals | stable | [ReplaceObj.cs](../BlockEditNew/Commands/OrangePetals/ReplaceObj.cs) |
| Scatter | Scatter | 6734634a-50c4-427f-8385-f31c4f76891b | OrangePetals | stable | [Scatter.cs](../BlockEditNew/Commands/OrangePetals/Scatter.cs) |
| ScatterOnSurface | ScatterOnSurface | 006ff86f-7345-4212-9ab2-49ab7a61f3cb | OrangePetals | stable | [ScatterOnSurface.cs](../BlockEditNew/Commands/OrangePetals/ScatterOnSurface.cs) |
| SelectEveryNth | SelectEveryNth | 5dfb8341-a683-411f-9027-ad73f4b656f6 | OrangePetals | stable | [SelectEveryNth.cs](../BlockEditNew/Commands/OrangePetals/SelectEveryNth.cs) |
| ShowObjectInfoOnScreen | ShowObjectInfoOnScreen | ce116b44-e493-4c67-8b99-786879db2718 | OrangePetals | **unfinished** | [ShowObjectInfoOnScreen.cs](../BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs) |

### Tracking ids (`ButtonType`)

`UI/Elemets/ButtonType.cs` plays two roles: button identity and the numeric feature id sent with usage statistics (the server maps ids to names). **Retired ids must never be reused** (119/122/129/137 are marked removed). Current ranges:

| Range | Meaning |
| --- | --- |
| 100–140 | In-edit buttons and state markers |
| 141–146 | Edit-related commands |
| 150–165 | Auxiliary commands |
| 200–224 | OrangePetals utilities |

### Adding a command

1. Create a `Command` subclass under `Commands/...` with a fresh `Guid` and `EnglishName`.
2. If it appears in the button menu, append an unused `ButtonType` value and call `Usage.Mark(...)`.
3. Add both languages in `Localize` when user-facing text is needed.
4. Update this file (append a row in the right category).
