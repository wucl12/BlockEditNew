/*
 * 文件：BlockEditNew/UI/Elemets/ButtonType.cs
 * 职责：菜单按钮 / 命令的稳定标识枚举，同时充当上传统计里的命令编号。
 * 全局位置：ButtonControl.PerformClick 用它把点击分发到 EditorCommands；ButtonPainter 用它识别 Extend / Attention 等特殊按钮；命令类与 Usage.Mark 用它累计使用次数，数据由 PluginStats SDK 上报。
 * 关键概念：枚举数值 = 服务器端命令编号（Usage.Mark 直接强转 ushort），因此数值是外部契约。
 * 注意事项：已发布的数值永远不能改、不能重排、不能复用；废弃项保留占位（119 / 122 / 129 / 137）。新增只用未被占用的编号，并保证各命令类的 Usage.Mark 与 docs/COMMANDS.md 同步。
 */
namespace BlockEditNew.UI.Elemets
{
    /// <summary>
    /// 编辑态菜单按钮与命令的统一标识：既是 UI 侧的点击身份（ButtonControl 用它分发命令、
    /// ButtonPainter 用它挑出特殊按钮），也是统计侧的命令编号（<see cref="BlockEditNew.Helper.Usage.Mark"/> 直接强转 ushort）。
    /// </summary>
    /// <remarks>
    /// 数值一经发布即冻结：服务器按数值聚合使用次数，用户的宏与按钮也间接依赖它。
    /// 区段约定：100-140 编辑态按钮与内部状态；141-146 编辑相关命令；150-165 辅助命令；200+ OrangePetals 独立工具。
    /// 废弃项只保留占位、不得复用：PutBackObject = 119、DisableGroupClickCMD = 122、PutBackObjectCMD = 129、SettingsDisableGroupCancel = 137。
    /// None = 100 被 TagButton 与 ButtonText.Empty 当作“没有命令”的占位值。
    /// </remarks>
    enum ButtonType : ushort
    {
        // ---------------- 编辑态按钮与内部状态（100-140） ----------------
        None = 100, // Done
        OpenBlock = 101, // Done
        SaveButton = 102, // Done
        CancelButton = 103, // Done
        OpenSubBlock = 104, // Done
        AddObject = 105, // Done
        Extend = 106, // Done
        ClickVersion = 107, // Done
        ClickName = 108, // Done
        ChangeLockHide = 109, // Done
        ChangeOrigin = 110, // Done
        Unique = 111, // Done
        Donate = 112, // Done
        ChangeLockHideCMD = 113, // Done
        SaveCMD = 114, // Done
        CancelCMD = 115, // Done
        ChangeNameCMD = 116, // Done
        UniqueCMD = 117, // Done
        RemoveObject = 118, // Done
        // 以下 119 / 122 / 129 / 137 已在 20251001 起废弃，仅保留编号占位，禁止复用。
        PutBackObject = 119, // removed since version 20251001
        OpenGroup = 120, // Done
        OpenSubGroup = 121, // Done
        DisableGroupClickCMD = 122, // removed since version 20251001
        DisableMenuButtonsCMD = 123, // Done
        DisabledGroup_DoubleClick = 124, // Done
        MenuDisabledState = 125, // Done
        ChangeOriginCMD = 126, // Done
        AddObjectCMD = 127, // Done
        RemoveObjectCMD = 128, // Done
        PutBackObjectCMD = 129, // removed since version 20251001
        ChangeSettingsCMD = 130,// Done
        DoubleClickSaveDisabledState = 131,// Done
        SaveUseDoubleClick = 132, // Done
        SaveTotal = 133,// Done
        SaveEsc = 134,// Done
        CancelEsc = 135,// Done
        CancelTotal = 136,// Done
        SettingsDisableGroupCancel = 137,// removed since version 20251001
        ChangeSettings = 138,// Done
        InitFromCrash = 139, // Done
        AttentionClick = 140, // Done

        // ---------------- 与编辑流程相关的命令（141-146） ----------------
        GroupEditDisableCommand = 141, // Related command
        BlockFocusCommand = 142, // Related command
        BlockShowParentCommand = 143, // Related command
        SwapShowSameBlockCommand = 144, // Related command
        BlockEditFromCrashCommand = 145, // Related command
        AlignCPlaneCommand = 146, // Related command

        // ---------------- 图块 / 组 / 图层辅助命令（150-165） ----------------
        GroupToBlockCommand = 150, // Auxiliary command
        IsolateLayerCommand = 151, // Auxiliary command
        UnIsolateLayerCommand = 152, // Auxiliary command
        LayerToBlockCommand = 153, // Auxiliary command
        LayerVisibleInvertCommand = 154, // Auxiliary command
        SelSameBlockCommand = 155, // Auxiliary command
        UniqueBlocksCommand = 156, // Auxiliary command
        RenameBlockOpenFormCommand = 157, // Auxiliary command
        RenameBlockPerformCommand = 158, // Auxiliary command
        BlockChangeLayerCommand = 159, // Auxiliary command
        DeleteLayerEnhanceCommand = 160, // Auxiliary command
        BlockInCPlaneCommand = 161, // Auxiliary command
        BlockResetCommand = 162, // Auxiliary command
        BlockSelectedObjects = 163, // Auxiliary command
        BlockToGroupCommand = 164, // Auxiliary command
        GroundObjectsCommand = 165, // Auxiliary command

        // ---------------- OrangePetals 独立小工具（200+） ----------------
        CurveToColumns = 200, // From OrangePetals
        ExportNamedViews = 201, // From OrangePetals
        ExportPerLayer = 202, // From OrangePetals
        ExtendBothSide = 203, // From OrangePetals
        ExtractBlockMember = 204, // From OrangePetals
        GHLoadManager = 205, // From OrangePetals
        IsPlanar = 206, // From OrangePetals
        LayerColorToMaterial = 207, // From OrangePetals
        LayerMaterialToColor = 208, // From OrangePetals
        LoftPolylineToMesh = 209, // From OrangePetals
        MeshPipe = 210, // From OrangePetals
        MoveLayers = 211, // From OrangePetals
        ProjectMesh = 212, // From OrangePetals
        RandomLayerColor = 213, // From OrangePetals
        RandomObjectColor = 214, // From OrangePetals
        RandomRotate = 215, // From OrangePetals
        RandomSelect = 216, // From OrangePetals
        ReplaceObj = 217, // From OrangePetals
        Scatter = 218, // From OrangePetals
        ScatterOnSurface = 219, // From OrangePetals
        SelContain = 220, // From OrangePetals
        SelectEveryNth = 221, // From OrangePetals
        ShowObjectInfoOnScreen = 222, // From OrangePetals 
        AlignGrid = 223, // From OrangePetals
        LockLayerSwap = 224,
    }
}
