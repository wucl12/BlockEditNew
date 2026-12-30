# BlockEditNew 代码功能索引

本索引由各源文件顶部的块注释（文件 / 职责 / 全局位置 / 关键概念 / 注意事项）自动汇总而成，用于快速建立全局视野。
逐文件的完整说明请直接打开对应 .cs 文件顶部的注释。代码注释为中文。

## 目录结构概览

| 目录 | 文件数 | 职责 |
| --- | --- | --- |
| BlockEditNew/ | 2 | 插件根：入口类、自动生成的版本号、程序集信息 |
| BlockEditNew/Commands/AuxiliaryCommands/ | 13 | 图块↔组、图层、选择等辅助命令 |
| BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/ | 8 | 批量重命名图块的窗体、模式匹配与执行命令 |
| BlockEditNew/Commands/EditorCommands/ | 21 | 编辑态按钮对应的命令（保存/取消/改名/改原点/唯一化…） |
| BlockEditNew/Commands/OrangePetals/ | 28 | 与编辑流程无关的独立小工具命令 |
| BlockEditNew/Editor/Block/ | 2 | 图块编辑事务的入口与主体 |
| BlockEditNew/Editor/Block/BlockHelper/ | 11 | 图块编辑的各分项助手（炸开/保存/原点/同名实例…） |
| BlockEditNew/Editor/EditInfo/ | 8 | 物体记账数据模型与文档事件监听 |
| BlockEditNew/Editor/EditorHelper/ | 13 | 编辑事务的横切工具（物体集合/Undo/外部物体/恢复…） |
| BlockEditNew/Editor/Groups/ | 2 | 组编辑事务的入口与主体 |
| BlockEditNew/Editor/Groups/GroupHelper/ | 8 | 组编辑的各分项助手（解组/改名/Undo 保组…） |
| BlockEditNew/Editor/Stacks/ | 2 | 编辑栈与进程基类（生命周期核心） |
| BlockEditNew/Editor/Types/ | 4 | 编辑流程使用的枚举与显示模式类型 |
| BlockEditNew/Helper/ | 11 | 通用助手：本地化、命令参数、兼容、提示、统计门面与版本状态等 |
| BlockEditNew/Helper/Usage/ | 3 | PluginStats 使用统计的实现（安装/关闭、接收器、首次通知） |
| BlockEditNew/Helper/UpdateCheck/ | 2 | 版本检查与公告（HTTPS GET 公开静态 JSON） |
| BlockEditNew/PluginStats/ | 6 | PluginStats C# 客户端源码（随插件编译） |
| BlockEditNew/Properties/ | 2 | 程序集信息与资源 |
| BlockEditNew/Settings/ | 2 | 用户设置的定义与读写 |
| BlockEditNew/UI/ | 3 | 视口绘制、鼠标回调与编辑界面入口 |
| BlockEditNew/UI/Elemets/ | 10 | 按钮与预览元素的绘制模型 |
| BlockEditNew/UI/Menu/ | 5 | 按钮菜单的布局、命中测试与预览绘制 |


## BlockEditNew

> 插件根：入口类、自动生成的版本号、程序集信息

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [BlockEditNew_Plugin.cs](../BlockEditNew/BlockEditNew_Plugin.cs) | BlockEditNew_Plugin | 插件入口（PlugIn 派生类）；负责启动鼠标监视器，并读写承载「编辑栈深度」的 3dm 自定义 chunk 以支持崩溃恢复。 |
| [Version.cs](../BlockEditNew/Version.cs) | — | — |

## BlockEditNew/Commands/AuxiliaryCommands

> 图块↔组、图层、选择等辅助命令

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [BlockChangeLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockChangeLayerCommand.cs) | BlockChangeLayerCommand | 把选中的图块实例整层迁移到用户指定的图层——连同实例定义内部的所有子物体一起改写图层。 |
| [BlockInCPlaneCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockInCPlaneCommand.cs) | BlockInCPlaneCommand, GetOneCPlane | 把选中的物体按用户点选的平面打包成一个新图块实例，使新图块的坐标系与该平面重合。 |
| [BlockResetCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockResetCommand.cs) | BlockResetCommand | 把因非均匀/非相似缩放而“变形”的图块实例重置为均匀缩放（或刚体），并可选择同时重置其放置平面。 |
| [BlockSelectedObjects.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockSelectedObjects.cs) | BlockSelectedObjects | 把用户选中的每一个独立物体分别打包成一个独立的图块实例，并选中新生成的实例。 |
| [BlockToGroupCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/BlockToGroupCommand.cs) | BlockToGroupCommand | 把选中的图块实例递归炸开成普通物体，并按“每个实例/每个嵌套实例一层组”的方式重新组织成 Rhino 组（块 → 组）。 |
| [DeleteLayerEnhanceCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/DeleteLayerEnhanceCommand.cs) | DeleteLayerEnhanceCommand | 删除图层前先处理图层上的内容——把图块定义子物体与文档物体各自“迁移到目标层”或“直接删除”，然后再删图层。 |
| [GroundObjectsCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroundObjectsCommand.cs) | GroundObjectsCommand, AdditionalCommandsHelper | 把选中的物体沿世界 Z 轴挪动，使其包围盒底面中心落到用户指定的“地面”物体上； |
| [GroupToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/GroupToBlockCommand.cs) | GroupToBlockCommand, GroupRelation | 把用户选择的若干 Rhino 组（含嵌套组）转换成图块实例（组 → 块），并处理组之间的包含/重叠关系。 |
| [IsolateLayerCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/IsolateLayerCommand.cs) | IsolateLayerCommand, UnIsolateLayerCommand, IsolateLayerInfo | 提供“隔离图层 / 取消隔离图层”两个命令及其静态状态实现：只显示选中的图层，之后可一键还原。 |
| [LayerToBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerToBlockCommand.cs) | LayerToBlockCommand | 把每个图层上的物体整体打包成以图层路径命名的图块，并把这些图块实例统一放到新建的 "BlockLayers" 图层上。 |
| [LayerVisibleInvertCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/LayerVisibleInvertCommand.cs) | LayerVisibleInvertCommand | 一次性反转文档中所有图层的可见性（可见变隐藏、隐藏变可见）。 |
| [SelSameBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/SelSameBlockCommand.cs) | SelSameBlockCommand | 实现“选择同图块”：记住当前所选图块引用的 InstanceDefinition，再让 Rhino 选中文档中引用同一定义的所有实例。 |
| [UniqueBlocksCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/UniqueBlocksCommand.cs) | UniqueBlocksCommand | 把选中的图块实例按原定义分组，为每组复制出一份独立的新图块定义，并用新定义替换这些实例，使它们不再与其它实例共享定义。 |

## BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock

> 批量重命名图块的窗体、模式匹配与执行命令

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [BlockNamePattern.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/BlockNamePattern.cs) | BlockNamePattern | 解析“查找/替换”模式语法，并对图块名做整串匹配与占位符替换。 |
| [BlockRenameResult.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/BlockRenameResult.cs) | — | 描述一条已确认的图块重命名指令（旧名 -> 新名）。 |
| [MatchResult.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/MatchResult.cs) | MatchResult | 承载一次“查找模式”对某个图块名的匹配结果，即各查找符号实际捕获到的子串。 |
| [PatternToken.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PatternToken.cs) | — | 定义模式解析后的最小单元（字面文本 / 特殊符号 / 替换占位符），并承载匹配捕获结果的回填。 |
| [PerformBlockRenameCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/PerformBlockRenameCommand.cs) | PerformBlockRenameCommand | 真正执行批量重命名的隐藏命令，把预览时确认的“旧名 -> 新名”清单逐条写回 InstanceDefinitions。 |
| [RenameAllBlockCommand.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockCommand.cs) | RenameAllBlockCommand | 批量重命名功能的入口命令，负责打开或置前无模态的 RenameAllBlockForm。 |
| [RenameAllBlockForm.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockForm.cs) | RenameAllBlockForm | 批量重命名图块的 Eto 无模态窗口：收集查找/替换串与选项、预览改名结果，并把确认后的清单交给执行命令。 |
| [TokenType.cs](../BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/TokenType.cs) | TokenType | 定义批量重命名模式语法中特殊符号的种类（可位组合）与替换占位符标记。 |

## BlockEditNew/Commands/EditorCommands

> 编辑态按钮对应的命令（保存/取消/改名/改原点/唯一化…）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AlignCPlaneWithBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/AlignCPlaneWithBlockCommand.cs) | AlignCPlaneWithBlockCommand | 编辑态「Align CPlane」按钮对应的 CPlaneAlignWithBlock 命令，切换「打开图块时自动对齐视图工作平面」设置。 |
| [BlockAddCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockAddCommand.cs) | BlockAddCommand | 实现编辑态菜单「Add」按钮对应的 BlockAdd 命令，把编辑层之外选中的物体收编进当前正在编辑的图块/组。 |
| [BlockCancelCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockCancelCommand.cs) | BlockCancelCommand | 实现编辑态菜单「Cancel」按钮对应的 BlockCancel 命令，放弃本次编辑并回滚到进入编辑前的状态。 |
| [BlockChangeNameCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeNameCommand.cs) | BlockChangeNameCommand | 实现编辑态「Change Name」按钮对应的 BlockChangeName 命令，为当前编辑的图块定义或组改名。 |
| [BlockChangeOriginCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockChangeOriginCommand.cs) | BlockChangeOriginCommand | 实现编辑态「Change Block Origin」按钮对应的 BlockChangeOrigin 命令，在编辑中重新指定图块原点。 |
| [BlockDisableMenuButtonsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockDisableMenuButtonsCommand.cs) | BlockDisableMenuButtonsCommand | 翻转「无按钮模式」设置 Disable_MenuButtons，让编辑态的按钮菜单整体隐藏或恢复。 |
| [BlockEditFromCrashCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditFromCrashCommand.cs) | BlockEditFromCrashCommand | 提供手动触发的崩溃恢复命令 BlockEditFromCrash，在打开「编辑中途崩溃/未正常退出」的文件后重建编辑态。 |
| [BlockEditNewCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand.cs) | BlockEditNewCommand | 插件的主入口命令，选中一个图块实例并开启图块编辑事务。 |
| [BlockEditNewCommand_Override.cs](../BlockEditNew/Commands/EditorCommands/BlockEditNewCommand_Override.cs) | BlockEditNewCommand_Override | 隐藏命令 BlockDblClk_OverrideCommand，用于替换/接管 Rhino 原生「双击图块进入编辑」的行为。 |
| [BlockEditSettingsCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockEditSettingsCommand.cs) | BlockEditSettingsCommand | 打开插件的用户设置对话框，并阻塞式地校验互斥选项（Esc 取消/Esc 保存、菜单固定左上/右上），有冲突就重新弹出。 |
| [BlockFocusCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockFocusCommand.cs) | BlockFocusCommand | 编辑态「Focus」按钮，也兼作全局的 Focus/Unfocus（等效 Rhino 的 Isolate/Unisolate）：只显示被关注的物体，隐藏其余物体。 |
| [BlockLockHideOutsideCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockLockHideOutsideCommand.cs) | BlockLockHideOutsideCommand | 实现编辑态「Lock/Hide Outside」按钮对应的 BlockLockHideOutside 命令，循环切换编辑层之外物体的显示状态。 |
| [BlockRemoveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockRemoveCommand.cs) | BlockRemoveCommand | 实现编辑态「Cut / Remove」按钮对应的 BlockRemove 命令，把编辑层内的物体移出到父层（不是删除文档物体）。 |
| [BlockSaveCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockSaveCommand.cs) | BlockSaveCommand | 实现编辑态「Save」对应的 BlockSave 命令，把当前编辑层的改动合并回图块定义 / 组并退出该层。 |
| [BlockShowParentCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockShowParentCommand.cs) | BlockShowParentCommand | 编辑态「Show Parent」按钮对应的 BlockShowParent 命令，把编辑前处于正常状态的外部（父级）物体显示并锁定，方便对照参照。 |
| [BlockUniqueCommand.cs](../BlockEditNew/Commands/EditorCommands/BlockUniqueCommand.cs) | BlockUniqueCommand | 编辑态「Unique Block」按钮对应的 BlockUnique 命令，把当前编辑的图块实例标记为「唯一」，保存时复制出独立定义而不影响其它同名实例。 |
| [Debug_ShowBlockEditUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowBlockEditUserData.cs) | Debug_ShowBlockEditUserData | DEBUG 专用调试命令，开关 DebugPreview 这个 DisplayConduit，在视口上叠加显示每个物体携带的 BlockEditUserData / ObjInfo 记账内容。 |
| [Debug_ShowHiddenObjectsUserData.cs](../BlockEditNew/Commands/EditorCommands/Debug_ShowHiddenObjectsUserData.cs) | Debug_ShowHiddenObjectsUserData | DEBUG 专用调试命令，切换 DebugPreview 是否把隐藏物体也纳入 UserData 叠加显示。 |
| [DisableDoubleClickOpenGroupCommand.cs](../BlockEditNew/Commands/EditorCommands/DisableDoubleClickOpenGroupCommand.cs) | DisableDoubleClickOpenGroupCommand | 翻转设置 Disable_GroupEdit_with_DoubleClick，控制「双击是否打开组编辑」。 |
| [GroupEditCommand.cs](../BlockEditNew/Commands/EditorCommands/GroupEditCommand.cs) | GroupEditCommand | 进入组编辑的命令入口，同时对外提供静态方法 StartGroupEdit 供双击流程复用。 |
| [ShowSameBlockCommand.cs](../BlockEditNew/Commands/EditorCommands/ShowSameBlockCommand.cs) | ShowSameBlockCommand | 编辑态「Show Same Block」按钮对应的 ShowSameBlock 命令，在编辑某个图块时切换同名图块实例的显示/隐藏（Swap 模式）。 |

## BlockEditNew/Commands/OrangePetals

> 与编辑流程无关的独立小工具命令

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AlignGrid.cs](../BlockEditNew/Commands/OrangePetals/AlignGrid.cs) | AlignGrid | 把 Mesh 顶点（可选整个图块实例）吸附到指定步长的网格平面，并可按当前 CPlane 或 WorldXY 对齐。 |
| [CurveToColumns.cs](../BlockEditNew/Commands/OrangePetals/CurveToColumns.cs) | CurveToColumns | 把一组开放曲线沿各自路径扫掠出矩形截面的柱体（柱子），并加盖。 |
| [ExportNamedViews.cs](../BlockEditNew/Commands/OrangePetals/ExportNamedViews.cs) | ExportNamedViews | 把文档里的所有命名视图（Named Views）批量截图导出为 JPG。 |
| [ExportPerLayer.cs](../BlockEditNew/Commands/OrangePetals/ExportPerLayer.cs) | ExportPerLayer | 把图层面板中每个选中图层上的物体分别导出为桌面 LayerExported 目录下的独立 .3dm 文件。 |
| [ExtendBothSide.cs](../BlockEditNew/Commands/OrangePetals/ExtendBothSide.cs) | ExtendBothSide | 把用户选中的多条曲线沿两端各延长指定长度，并原地替换原物体。 |
| [ExtractBlockMember.cs](../BlockEditNew/Commands/OrangePetals/ExtractBlockMember.cs) | ExtractBlockMember | 把图块实例中被拾取的子物体（InstanceDefinitionPart）提取成独立的文档物体。 |
| [GHLoadManager.cs](../BlockEditNew/Commands/OrangePetals/GHLoadManager.cs) | GHLoadManager | 注册 GHLoadManager 命令，打开 Grasshopper 插件（.gha）加载管理窗口。 |
| [GHLoadManagerForm.cs](../BlockEditNew/Commands/OrangePetals/GHLoadManagerForm.cs) | GHLoadManagerForm, PlugginInfo | Eto.Forms 窗口及其 PlugginInfo 模型，列出所有 Grasshopper 的 .gha 插件并让用户勾选启用/禁用。 |
| [IsPlanar.cs](../BlockEditNew/Commands/OrangePetals/IsPlanar.cs) | IsPlanar | 检测曲线是否平面；若非平面，则让用户指定一个平面，把曲线的所有 NURBS 控制点投影到该平面上再替换原物体。 |
| [LayerColorToMaterial.cs](../BlockEditNew/Commands/OrangePetals/LayerColorToMaterial.cs) | LayerColorToMaterial | 把选中图层的颜色写入其绑定材质；若图层尚未绑定材质，则新建同名材质并绑定。 |
| [LayerMaterialToColor.cs](../BlockEditNew/Commands/OrangePetals/LayerMaterialToColor.cs) | LayerMaterialToColor | 把选中图层所绑定渲染材质的 DiffuseColor 写回为图层颜色。 |
| [LockLayerSwap.cs](../BlockEditNew/Commands/OrangePetals/LockLayerSwap.cs) | LockLayerSwap | 整体翻转“除当前图层外”所有可见且有效图层的锁定状态（锁定↔解锁）。 |
| [LoftPolylineToMesh.cs](../BlockEditNew/Commands/OrangePetals/LoftPolylineToMesh.cs) | LoftPolylineToMesh | 把多条“段数相同的多段线”按选择顺序桥接成一张 Mesh（类 loft）。 |
| [MeshPipe.cs](../BlockEditNew/Commands/OrangePetals/MeshPipe.cs) | MeshPipe | 沿一或多条曲线生成圆形截面的 Mesh 管，并在调半径时提供实时线框预览。 |
| [MoveLayers.cs](../BlockEditNew/Commands/OrangePetals/MoveLayers.cs) | MoveLayers | 把源图层上的物体（含图块定义内部的物体与实例）重新指到目标图层，并可选择删除源图层。 |
| [PreivewOnViewPort.cs](../BlockEditNew/Commands/OrangePetals/PreivewOnViewPort.cs) | PreivewOnViewPort | 极简 DisplayConduit，在视口固定位置逐行绘制 2D 文本，充当对象信息浮层。 |
| [PreviewSolidWires.cs](../BlockEditNew/Commands/OrangePetals/PreviewSolidWires.cs) | PreviewSolidWires | 可复用的 DisplayConduit 预览容器，收集 Brep/Mesh/Curve/Point 并以黄色线框绘制，同时维护整体包围盒。 |
| [ProjectMesh.cs](../BlockEditNew/Commands/OrangePetals/ProjectMesh.cs) | ProjectMesh | 把选中的 Mesh 顶点沿世界 Z 轴投影到指定的 Brep/Mesh 目标面上，使网格“贴合”目标几何。 |
| [RandomLayerColor.cs](../BlockEditNew/Commands/OrangePetals/RandomLayerColor.cs) | RandomLayerColor | 给图层面板中当前选中的每个图层随机分配一种颜色。 |
| [RandomObjectColor.cs](../BlockEditNew/Commands/OrangePetals/RandomObjectColor.cs) | RandomObjectColor | 给用户选中的物体随机指定一个“按物体”显示色。 |
| [RandomRotate.cs](../BlockEditNew/Commands/OrangePetals/RandomRotate.cs) | RandomRotate | 让用户选中的每个物体绕自身包围盒中心随机旋转一个 0..2π 的角度。 |
| [RandomSelect.cs](../BlockEditNew/Commands/OrangePetals/RandomSelect.cs) | RandomSelect | 在当前已选中的物体中，按给定比例随机保留或随机取消一部分选择。 |
| [ReplaceObj.cs](../BlockEditNew/Commands/OrangePetals/ReplaceObj.cs) | ReplaceObj | 用新几何替换旧物体，同时保留旧物体的属性（图层、颜色、名称、UserText 等）。 |
| [Scatter.cs](../BlockEditNew/Commands/OrangePetals/Scatter.cs) | Scatter | 按目标 Mesh/Brep 的面积做加权随机撒点，把源几何（或整组、整个图块实例）复制摆放上去，支持随机自转与是否保持 Z 轴。 |
| [ScatterOnSurface.cs](../BlockEditNew/Commands/OrangePetals/ScatterOnSurface.cs) | ScatterOnSurface | 在目标曲面上散布源几何的命令，支持数量、种子、旋转与 Z 轴选项、实时预览与烘焙。 |
| [SelContain.cs](../BlockEditNew/Commands/OrangePetals/SelContain.cs) | SelContain, ContainMent | 实现透明选择命令 SelContain——把包围在其他物体内部（按包围盒中心判定）的对象选出来。 |
| [SelectEveryNth.cs](../BlockEditNew/Commands/OrangePetals/SelectEveryNth.cs) | SelectEveryNth, SelectObject, DrawOverly | 对选中物体按空间顺序每隔 N 个选中一批（如沿曲线等距跳选）。 |
| [ShowObjectInfoOnScreen.cs](../BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs) | ShowObjectInfoOnScreen | 开关一个视口叠加显示——选中物体时在屏幕上用文字列出其类型、尺寸/面积、图层、材质、名称与 UserText。 |

## BlockEditNew/Editor/Block

> 图块编辑事务的入口与主体

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [BlockProcess.cs](../BlockEditNew/Editor/Block/BlockProcess.cs) | BlockProcess | 图块（InstanceObject）编辑事务的具体实现：炸开实例、登记物体、隐藏实例引用、插入块原点，并在保存时把结果写回 InstanceDefinition。 |
| [Starter_Block.cs](../BlockEditNew/Editor/Block/Starter_Block.cs) | Starter_Block | 图块编辑的入口校验器——在创建 BlockProcess 之前取得待编辑的 InstanceObject，并挡掉所有“不能进入编辑”的情况。 |

## BlockEditNew/Editor/Block/BlockHelper

> 图块编辑的各分项助手（炸开/保存/原点/同名实例…）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AddHelper_Block.cs](../BlockEditNew/Editor/Block/BlockHelper/AddHelper_Block.cs) | AddHelper_Block | 实现 Block 编辑中“添加外部物体”的具体行为，含复制添加与 AddAsCut（剪切进块）两条路径，以及配套的自定义 Undo。 |
| [CPlaneAlignHelper.cs](../BlockEditNew/Editor/Block/BlockHelper/CPlaneAlignHelper.cs) | CPlaneAlignHelper | 进入图块编辑时把标准建模视口的 ConstructionPlane 临时对齐到图块实例平面，退出编辑时还原。 |
| [ExplodeHelper_Block.cs](../BlockEditNew/Editor/Block/BlockHelper/ExplodeHelper_Block.cs) | ExplodeHelper_Block | 进入图块编辑时，把图块定义里的子物体按实例变换复制成真正的文档物体（即“炸开”），并逐个登记进 ProcessObjects。 |
| [InstanceInfoHelper.cs](../BlockEditNew/Editor/Block/BlockHelper/InstanceInfoHelper.cs) | InstanceInfoHelper | 在进入编辑的瞬间把被编辑图块实例的不可变信息（变换、定义索引与名称、包围盒、父子定义索引）一次性快照下来，供整个编辑事务查询。 |
| [LinkedBlockHelper.cs](../BlockEditNew/Editor/Block/BlockHelper/LinkedBlockHelper.cs) | EditLinkedBlockHelper | 处理“链接图块”的编辑请求：校验外部 SourceArchive 是本地 3dm 且可写，然后另起一个 Rhino 进程去编辑该文件。 |
| [LinkedBlock_ShellExecuteForm.cs](../BlockEditNew/Editor/Block/BlockHelper/LinkedBlock_ShellExecuteForm.cs) | LinkedBlock_ShellExecuteForm | 一个只显示提示文字的模态 Eto 对话框，在外部 Rhino 进程编辑链接图块期间阻塞主界面，进程退出后自动关闭。 |
| [NameChanger_Block.cs](../BlockEditNew/Editor/Block/BlockHelper/NameChanger_Block.cs) | NameChanger_Block | 为 Block 编辑实现 NameChanger_Base 的三个钩子：取显示名、弹框输入新名并校验重名、保存时把新名写入图块定义。 |
| [OriginHelper_Block.cs](../BlockEditNew/Editor/Block/BlockHelper/OriginHelper_Block.cs) | OriginHelper_Block | Block 编辑中“块原点”的承载与“改原点”功能：插入锁定原点物体作为可视锚点，并支持在不移动实例的前提下重设图块定义原点。 |
| [RemoveHelper_Block.cs](../BlockEditNew/Editor/Block/BlockHelper/RemoveHelper_Block.cs) | RemoveHelper_Block | 实现 Block 编辑中“从块内移除物体到父级”的行为与配套 Undo：移除时隐藏并打 IsRemovedInEdit，保存时把物体交还给父级或文档。 |
| [SameInstanceHelper.cs](../BlockEditNew/Editor/Block/BlockHelper/SameInstanceHelper.cs) | SameInstanceHelper | 找出文档中与被编辑实例“同定义”的其它实例，记录它们（放大 5% 后）的包围盒，供预览绘制时高亮同名块。 |
| [SaveBlockHelper.cs](../BlockEditNew/Editor/Block/BlockHelper/SaveBlockHelper.cs) | SaveBlockHelper | Block 保存的核心算法：挑出可保存物体、把它们逆变换回定义空间、写回或新建 InstanceDefinition，并处理空块引发的定义删除。 |

## BlockEditNew/Editor/EditInfo

> 物体记账数据模型与文档事件监听

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [BlockEditUserData.cs](../BlockEditNew/Editor/EditInfo/BlockEditUserData.cs) | BlockEditUserData | 把单个物体在各编辑层上的记账信息（ObjInfo_Stack）以 Rhino UserData 的形式挂到物体上，并负责其 3dm 序列化。 |
| [EditInfoHelper.cs](../BlockEditNew/Editor/EditInfo/EditInfoHelper.cs) | EditInfoHelper | 对物体上的 BlockEditUserData 提供扩展方法：按层裁剪、整体清除、模糊查询标志、取出 ObjInfo。 |
| [InEditInfo.cs](../BlockEditNew/Editor/EditInfo/InEditInfo.cs) | InEditInfo | 定义“某个物体在某一编辑层上的状态”这一位标志枚举，是 BlockEditUserData.Ints_Info 数组元素含义的定义处。 |
| [ObjInfo.cs](../BlockEditNew/Editor/EditInfo/ObjInfo.cs) | ObjInfo | 把“一个物体在每一编辑层上的状态”组织成内存结构 ObjInfo（ObjId + ObjInfo_Stack[]），并提供针对某一层的增删改查。 |
| [ObjInfoHelper.cs](../BlockEditNew/Editor/EditInfo/ObjInfoHelper.cs) | ObjInfoHelper | 在持久化形态 BlockEditUserData（两个等长数组）与内存形态 ObjInfo（ObjInfo_Stack[]）之间双向转换，并负责 ProcessHash 的生成与打包。 |
| [ObjInfo_Stack.cs](../BlockEditNew/Editor/EditInfo/ObjInfo_Stack.cs) | — | 表示“某物体在某一编辑层上的一格记账”——该层的 InEditInfo 标志，以及该层所属 Process 的短哈希与编辑类型。 |
| [ObjectWatcher.cs](../BlockEditNew/Editor/EditInfo/ObjectWatcher.cs) | ObjectWatcher, PauseHelper | 订阅 Rhino 文档事件，把编辑期间用户对物体的新增/删除/替换/恢复/改属性/灯光变化翻译成 EditInfo 记账，并阻止用户取消 KeepHidden/KeepLock。 |
| [UserDataHelper.cs](../BlockEditNew/Editor/EditInfo/UserDataHelper.cs) | UserDataHelper | BlockEditUserData 的创建、读取与删除：把 UserData 挂到/摘离 ObjectAttributes，并同步维护配对的 UserString。 |

## BlockEditNew/Editor/EditorHelper

> 编辑事务的横切工具（物体集合/Undo/外部物体/恢复…）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AddHelper_Base.cs](../BlockEditNew/Editor/EditorHelper/AddHelper_Base.cs) | AddHelper_Base | 编辑态「Add」命令的公共骨架——整理外部物体的显示状态、弹出选取框，再把选中物体交给派生类收编进当前编辑层。 |
| [EditInfoControl.cs](../BlockEditNew/Editor/EditorHelper/EditInfoControl.cs) | EditInfoControl | 单个编辑层的物体记账读写器——创建 ObjInfo/ObjInfo_Stack，向 RhinoObject 的 BlockEditUserData 追加或移除 InEditInfo 位标志，并判断一份 UserData 与当前 Process 的关系。 |
| [EscapeHelper.cs](../BlockEditNew/Editor/EditorHelper/EscapeHelper.cs) | EscapeHelper | 把 Rhino 的全局 Esc 按键翻译成编辑态的「取消」或「保存」命令，并处理未处于编辑态时按下 Esc 的异常情况。 |
| [FocusHelper.cs](../BlockEditNew/Editor/EditorHelper/FocusHelper.cs) | FocusHelper | 实现编辑态的 Focus/Isolate——只显示选中物体、隐藏其余物体，再次调用可恢复；并让显示状态随自定义 Undo 一起回滚。 |
| [NameChanger_Base.cs](../BlockEditNew/Editor/EditorHelper/NameChanger_Base.cs) | NameChanger_Base | 编辑期改名的公共骨架——取得新名称、暂存、生成预览文本，并在保存阶段提交。 |
| [OutsideObjectsHelper.cs](../BlockEditNew/Editor/EditorHelper/OutsideObjectsHelper.cs) | OutsideObjectsHelper | 按当前 ShowHideMode 统一设置编辑层之外物体（OutsideObjects）的隐藏/锁定状态，并在退出编辑时把它们恢复原状。 |
| [ProcessObjectsControl.cs](../BlockEditNew/Editor/EditorHelper/ProcessObjectsControl.cs) | ProcessObjectsControl | 当前编辑层的物体名册——扫描文档把每个物体分类进 InEdit/KeepHidden/KeepLock/Outside/Removed 等集合，并提供维护集合与查询可保存物体的方法。 |
| [RecoverHelper.cs](../BlockEditNew/Editor/EditorHelper/RecoverHelper.cs) | RecoverHelper, RecoverProcessInfo | 崩溃恢复——从文档中残留的 BlockEditUserData 读出编辑栈的各层，重建 BlockProcess/GroupProcess 并调用 InitFromCrash。 |
| [RemoveHelper_Base.cs](../BlockEditNew/Editor/EditorHelper/RemoveHelper_Base.cs) | RemoveHelper_Base | 编辑态「Remove」命令的公共骨架——弹出选取框，把本层物体交给派生类踢出到父级或外部。 |
| [RhinoDocControl.cs](../BlockEditNew/Editor/EditorHelper/RhinoDocControl.cs) | RhinoDocControl | 监听 RhinoDoc.CloseDocument，在正在编辑的文档被关闭时强制 Cancel 当前编辑事务。 |
| [ShowHideModeControl.cs](../BlockEditNew/Editor/EditorHelper/ShowHideModeControl.cs) | ShowHideModeControl | 维护当前编辑层的「外部物体显示模式」（Lock / Hidden / 同名块保留 / Swapping），并把模式变化持久化到设置、触发外部物体状态重应用。 |
| [UndoHelper.cs](../BlockEditNew/Editor/EditorHelper/UndoHelper.cs) | UndoHelper, RecordUndoAtSaving, RecordUndoGeneral | 集中管理编辑事务的 Undo 记录边界——打开/结束保存用的 Undo、删除编辑期间产生的 Undo，以及 Rhino 未正常结束 Undo 时的兜底。 |
| [UtilsHelper.cs](../BlockEditNew/Editor/EditorHelper/UtilsHelper.cs) | UtilsHelper | 编辑层对 Rhino 文档物体的低层封装——按 Guid/RhinoObject 删除物体、读写 Normal/Locked/Hidden 三态，并提供只解锁或只显示的组合操作。 |

## BlockEditNew/Editor/Groups

> 组编辑事务的入口与主体

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [GroupProcess.cs](../BlockEditNew/Editor/Groups/GroupProcess.cs) | GroupProcess | Rhino 组编辑事务的具体实现：暂时解组、在 Undo 中保住组关系，保存时重新成组并可选改名。 |
| [Starter_Group.cs](../BlockEditNew/Editor/Groups/Starter_Group.cs) | Starter_Group | 组编辑入口辅助——双击/命令的“选择与净化 + 选出要编辑的 GroupIndex”，以及修复损坏组表的 CleanGroups。 |

## BlockEditNew/Editor/Groups/GroupHelper

> 组编辑的各分项助手（解组/改名/Undo 保组…）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AddHelper_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/AddHelper_Group.cs) | AddHelper_Group | 实现「把外部物体加入当前编辑的组」这一步在 Group 编辑下的落地语义（复制加入 / 剪切加入）。 |
| [EditInfoControl_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/EditInfoControl_Group.cs) | EditInfoControl_Group | Group 编辑事务专用的物体记账入口，在 GroupProcess 的每个编辑层上创建/读取 ObjInfo。 |
| [GroupInfoHelper.cs](../BlockEditNew/Editor/Groups/GroupHelper/GroupInfoHelper.cs) | GroupInfoHelper | 固化一次组编辑所针对的组身份——组索引、显示名与初始成员 ID 列表。 |
| [KeepGroupInUndoHelper.cs](../BlockEditNew/Editor/Groups/GroupHelper/KeepGroupInUndoHelper.cs) | KeepGroupInUndoHelper | 在组编辑期间监听 Rhino 的 Undo/Redo，把因撤销而丢失组关系的物体重新挂回所属组，保证 Undo 之后组结构不消失。 |
| [NameChanger_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/NameChanger_Group.cs) | NameChanger_Group | 组编辑的改名实现——弹出输入框、校验新组名，并把改名落到 Rhino 文档的 Group 上。 |
| [ProcessObjectsControl_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/ProcessObjectsControl_Group.cs) | ProcessObjectsControl_Group | 组编辑的物体集合管理器，在基类记账之外补上「嵌套组编辑时新增物体要穿透登记到父层」的规则。 |
| [RemoveHelper_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/RemoveHelper_Group.cs) | RemoveHelper_Group | 实现「把物体移出当前编辑的组」——不删除物体，只摘掉组关系并把它重新归类为 Group 的外部物体。 |
| [UngroupHelper_Group.cs](../BlockEditNew/Editor/Groups/GroupHelper/UngroupHelper_Group.cs) | UngroupHelper_Group | 组编辑的开合动作——进入时把成员从 Rhino Group 中临时摘出，保存时再按当前物体集合重新成组。 |

## BlockEditNew/Editor/Stacks

> 编辑栈与进程基类（生命周期核心）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [ProcessStack.cs](../BlockEditNew/Editor/Stacks/ProcessStack.cs) | ProcessStack | 维护「当前打开了哪些编辑层」的全局静态栈，并在首个编辑层入栈 / 最后一层出栈时开关 ObjectWatcher 与 InEditUI。 |
| [Process_Base.cs](../BlockEditNew/Editor/Stacks/Process_Base.cs) | Process_Base | 所有编辑事务（图块 / 组）的抽象基类，定义 Init / Save / Cancel / InitFromCrash 的公共流程与一组子类 Hook。 |

## BlockEditNew/Editor/Types

> 编辑流程使用的枚举与显示模式类型

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [EditType.cs](../BlockEditNew/Editor/Types/EditType.cs) | EditType | 定义编辑器支持的编辑事务类型（None / 图块 / 组）。 |
| [GetEditInfoResult.cs](../BlockEditNew/Editor/Types/GetEditInfoResult.cs) | GetEditInfoResult | 描述「物体上的 BlockEditUserData / ObjInfo 与当前编辑层是什么关系」的判定结果。 |
| [ObjectState.cs](../BlockEditNew/Editor/Types/ObjectState.cs) | ObjectState | 物体在进入编辑前的显示状态快照（Locked / Normal / Hidden）。 |
| [ShowHideMode.cs](../BlockEditNew/Editor/Types/ShowHideMode.cs) | ShowHideMode | 定义编辑期间「外部物体如何显示」的模式：锁定、隐藏、隐藏但保留同名块、交换显示/隐藏同名块。 |

## BlockEditNew/Helper

> 通用助手：本地化、命令参数、兼容、提示等

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [ApplyUtils.cs](../BlockEditNew/Helper/ApplyUtils.cs) | ApplyUtils | 为任意 IEnumerable<T> 提供一个极简的“遍历并施加副作用”扩展方法 Apply，替代手写 foreach。 |
| [AttentionRaiser.cs](../BlockEditNew/Helper/AttentionRaiser.cs) | AttentionRaiser | 保存版本检查从公开 `update.json` 读到的一条通知（消息 + 可选 https URL），在菜单上点亮“有消息”按钮，并负责按用户点击弹窗、必要时打开网址。 |
| [CommandSetting.cs](../BlockEditNew/Helper/CommandSetting.cs) | CommandSetting, OptionOrder, CommandSettingType | 把“一组命令行选项 + 实时预览 + 记住上次取值”封装成可复用的 CommandSetting，命令只需声明选项并调用 LoopSetting。 |
| [CompatibleHelper.cs](../BlockEditNew/Helper/CompatibleHelper.cs) | CompatibleHelper | 用一次版本判断回答“当前 Rhino 是否需要打兼容补丁”，即是否要把插件伪装成原生命令 BlockEdit。 |
| [EnumString.cs](../BlockEditNew/Helper/EnumString.cs) | EnumString | 定义可标在枚举成员上的 EnumString 特性，并提供按特性文字取名的反射工具。 |
| [IUsageSink.cs](../BlockEditNew/Helper/IUsageSink.cs) | IUsageSink | 统计接收器接口：把埋点门面与具体实现隔开。 |
| [Localize.cs](../BlockEditNew/Helper/Localize.cs) | Localize | 全插件唯一的界面与命令行文案表，按当前 Rhino 界面语言在英文和中文之间二选一。 |
| [MachineId.cs](../BlockEditNew/Helper/MachineId.cs) | MachineId | 机器码生成（旧 UserID 算法原值）与上报用设备标识的 SHA-256 哈希（原始机器码不外发）。 |
| [RhinoGetPlane.cs](../BlockEditNew/Helper/RhinoGetPlane.cs) | GetPlaneUtils, RhinoGetPlane, GetPlaneXAxis, GetPlaneYAxis, GetPlaneOrigin | 提供“分三步取一个平面”的命令行向导，以及平面旋转/绘制相关的几何与显示辅助。 |
| [Usage.cs](../BlockEditNew/Helper/Usage.cs) | Usage | 埋点门面：Usage.Mark(ButtonType) 把所有计数交给 Usage.Sink；Sink 为 null 时不发送任何数据。 |
| [Verify.cs](../BlockEditNew/Helper/Verify.cs) | Verify | 插件版本号与“是否有新版本”的状态；机器码算法在 MachineId.cs。 |

## BlockEditNew/Helper/Usage

> PluginStats 使用统计的实现（可整体删除）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [NoticeDialog.cs](../BlockEditNew/Helper/Usage/NoticeDialog.cs) | NoticeDialog | 首次运行/协议版本升级时的 Eto 同意对话框（短通知 + 可滚动完整说明；关闭窗口时二次确认）。 |
| [UsageBootstrap.cs](../BlockEditNew/Helper/Usage/UsageBootstrap.cs) | UsageBootstrap | PluginStats 客户端生命周期与同意门控：OnLoad 登记，Rhino 空闲时读取一次同意状态，未选择提示、已同意启动统计与更新检查、已不同意保持关闭；退出时最多等 3 秒 FlushAsync 后 Dispose。 |
| [UsageConsent.cs](../BlockEditNew/Helper/Usage/UsageConsent.cs) | UsageConsent | 读写 `usage-consent.state`：按协议版本保存同意/不同意状态，缺失、版本不匹配或损坏视为未选择。 |
| [UsageSink.cs](../BlockEditNew/Helper/Usage/UsageSink.cs) | UsageSink | IUsageSink 的实现，把 ButtonType 数值交给 PluginStatsClient.CountFeature(ushort)。 |

## BlockEditNew/Helper/UpdateCheck

> 版本检查与公告：HTTPS GET 公开静态 JSON（可整体删除）

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [NetInfo.cs](../BlockEditNew/Helper/UpdateCheck/NetInfo.cs) | NetInfo | 公开更新清单地址（https://wucl12.cn/BlockEditNew/update.json）。 |
| [UpdateChecker.cs](../BlockEditNew/Helper/UpdateCheck/UpdateChecker.cs) | UpdateChecker | 通过 HTTPS 读取公开静态 JSON：启动约 1 分钟后首查、之后每 30 分钟；解析 latest 与单条 notice，交给 Verify/AttentionRaiser；不带任何标识。 |

## BlockEditNew/PluginStats

> PluginStats 客户端源码副本（HTTPS 使用统计），随插件一起编译

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [PluginStatsAgreement.cs](../BlockEditNew/PluginStats/PluginStatsAgreement.cs) | PluginStatsAgreement | 内嵌的中英双语通知与完整使用说明（2026-12-30，11 节；含检查更新一节）。 |
| [PluginStatsClient.cs](../BlockEditNew/PluginStats/PluginStatsClient.cs) | PluginStatsClient | 内存计数、批次拆分、gzip HTTP 上报、重试与错误隔离。 |
| [PluginStatsErrorEventArgs.cs](../BlockEditNew/PluginStats/PluginStatsErrorEventArgs.cs) | PluginStatsErrorEventArgs | 统计诊断回调的参数（操作名与异常）。 |
| [PluginStatsOptions.cs](../BlockEditNew/PluginStats/PluginStatsOptions.cs) | PluginStatsOptions | 客户端配置（Endpoint、PluginId、版本、平台、UserId、状态文件、刷新间隔等）。 |
| [ProtocolJson.cs](../BlockEditNew/PluginStats/ProtocolJson.cs) | ProtocolJson | 手工 JSON 编码/转义；数字编号功能输出 i 字段，否则输出 n 字段。 |
| [StateStore.cs](../BlockEditNew/PluginStats/StateStore.cs) | StateStore | 纯文本状态文件（install_id、notice_version）。 |

## BlockEditNew/Properties

> 程序集信息与资源

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [AssemblyInfo.cs](../BlockEditNew/Properties/AssemblyInfo.cs) | — | 程序集级元数据——Rhino 插件描述（作者/网址/图标）与插件 GUID。 |
| [Resources.Designer.cs](../BlockEditNew/Properties/Resources.Designer.cs) | Resources | — |

## BlockEditNew/Settings

> 用户设置的定义与读写

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [CustomSettings.cs](../BlockEditNew/Settings/CustomSettings.cs) | CustomSettings | 定义全部用户设置项及其持久化编号。 |
| [SettingsManager.cs](../BlockEditNew/Settings/SettingsManager.cs) | SettingsManager | 用户设置的统一读写入口——把 CustomSettings 的枚举值当作行号，持久化为纯文本设置文件，并提供设置对话框。 |

## BlockEditNew/UI

> 视口绘制、鼠标回调与编辑界面入口

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [DebugPreview.cs](../BlockEditNew/UI/DebugPreview.cs) | DebugPreview | Debug 专用的视口内调试绘制——把文档中每个物体的记账信息（BlockEditUserData / ObjInfo）以及当前编辑层的十一类物体集合直接画在视口上。 |
| [InEditUI.cs](../BlockEditNew/UI/InEditUI.cs) | InEditUI, PauseHelper | 编辑态的视口界面总控（DisplayConduit）：绘制预览范围框、按钮菜单与捐赠图片，并把鼠标点击分发给 ButtonControl。 |
| [MouseClickWatcher.cs](../BlockEditNew/UI/MouseClickWatcher.cs) | MouseClickWatcher | 全局鼠标回调，把左键单击转成编辑态按钮操作，把双击转成「进入组编辑」或「保存并退出编辑」。 |

## BlockEditNew/UI/Elemets

> 按钮与预览元素的绘制模型

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [Button.cs](../BlockEditNew/UI/Elemets/Button.cs) | Button | 定义编辑态浮层菜单里所有按钮的基类：身份、逻辑尺寸、配色，以及逻辑坐标到 DPI 缩放屏幕矩形的换算。 |
| [ButtonExtend.cs](../BlockEditNew/UI/Elemets/ButtonExtend.cs) | ButtonExtend | 菜单右上角那个圆形箭头按钮，点击后展开/收起第二层按钮。 |
| [ButtonPositionType.cs](../BlockEditNew/UI/Elemets/ButtonPositionType.cs) | ButtonPositionType | 定义菜单按钮在编辑态浮层菜单中的档位（第一层 / 第一层半宽 / 第二层 / 展开箭头 / 禁用）。 |
| [ButtonText.cs](../BlockEditNew/UI/Elemets/ButtonText.cs) | ButtonText | 承载菜单文案的文字按钮：按文字尺寸与档位最小宽度自适应大小、绘制文字，并为 TagButton 额外绘制版本号副标签。 |
| [ButtonType.cs](../BlockEditNew/UI/Elemets/ButtonType.cs) | ButtonType | 菜单按钮 / 命令的稳定标识枚举，同时充当上传统计里的命令编号。 |
| [PaintUnit.cs](../BlockEditNew/UI/Elemets/PaintUnit.cs) | IPaintUnit | 把“按钮”抽象成布局单元（IPaintUnit），让 ButtonPainter 用同一套逻辑排布单个按钮与并排双按钮。 |
| [PreviewAxises.cs](../BlockEditNew/UI/Elemets/PreviewAxises.cs) | PreviewAxises | 在视口里绘制“图块实例的坐标轴”三维预览：实例 XY 平面上的着色方块 + 三根带缩放数值的箭头。 |
| [PreviewBoxes.cs](../BlockEditNew/UI/Elemets/PreviewBoxes.cs) | PreviewBoundingBox | 编辑态范围框预览：把当前被编辑内容的包围盒画成“只保留各边两端 10% 的角标线”，并给出菜单定位点、同定义实例提示线与参与视口缩放的 ZoomBoundingBox。 |
| [PreviewDonate.cs](../BlockEditNew/UI/Elemets/PreviewDonate.cs) | PreviewDonate | 编辑态视口里的赞助图片浮层：懒加载位图、按视口高度缩放，并在任意空白/按钮点击时关闭。 |
| [PreviewNameTag.cs](../BlockEditNew/UI/Elemets/PreviewNameTag.cs) | PreviewNameTag | 在被编辑图块内部为每个子图块实例画一个屏幕空间的小名字标签，方便辨认嵌套图块。 |

## BlockEditNew/UI/Menu

> 按钮菜单的布局、命中测试与预览绘制

| 文件 | 主要类型 | 职责 |
| --- | --- | --- |
| [ButtonControl.cs](../BlockEditNew/UI/Menu/ButtonControl.cs) | ButtonControl | 编辑态菜单的按钮模型与交互总控：声明全部按钮（含二级菜单项），负责布局失效、鼠标按下/抬起命中与点击分派。 |
| [ButtonPainter.cs](../BlockEditNew/UI/Menu/ButtonPainter.cs) | ButtonPainter | 按钮菜单的排版与绘制：按设置决定每个按钮放在一级菜单还是二级菜单，计算菜单整体尺寸与各按钮偏移，并在视口角上或物体上方把菜单画出来。 |
| [Preview_Block.cs](../BlockEditNew/UI/Menu/Preview_Block.cs) | Preview_Block | 图块编辑层的预览实现：画定义包围盒、实例轴向（含“改原点”的新轴向预览）、同定义实例的灰色框，以及可选的子块名称标签。 |
| [Preview_Group.cs](../BlockEditNew/UI/Menu/Preview_Group.cs) | Preview_Group | 组编辑层的预览实现：只维护范围框与按钮锚点，不额外绘制任何内容。 |
| [ProcessPreview_Base.cs](../BlockEditNew/UI/Menu/ProcessPreview_Base.cs) | ProcessPreview_Base | 编辑层预览的抽象基类：持有本层 Process 与共享的 PreviewBoundingBox，并定义预览的初始化、刷新与绘制契约。 |
