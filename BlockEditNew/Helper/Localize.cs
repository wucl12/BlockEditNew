/*
 * 文件：BlockEditNew/Helper/Localize.cs
 * 职责：全插件唯一的界面与命令行文案表，按当前 Rhino 界面语言在英文和中文之间二选一。
 * 全局位置：命令实现、UI/Menu 按钮绘制、设置项、对话框与各类错误提示都从这里取字符串；语言由 Rhino.UI.Localization.CurrentLanguageId 判定。
 * 关键概念：RunningInEnglish（语言开关）、按首字母分区的 region、每个属性统一写成 RunningInEnglish ? "EN" : "CN"、用 {0} 等占位符交给 string.Format。
 * 注意事项：新增文案必须中英成对且属性名唯一；本文件属性数量庞大，按规范不在每个字面量上重复注释，模式以类说明为准。
 */
using System.Linq;
namespace BlockEditNew.Helper
{
    /// <summary>
    /// 插件全部用户可见文案的集中定义：每个公开属性都按界面语言返回对应字符串，
    /// 约定写法为 <c>RunningInEnglish ? "English" : "中文"</c>，新增项必须两种语言都填写。
    /// </summary>
    /// <remarks>
    /// 用 region 按首字母（A、BC、DE、F、GHIJKLM、N、OPQ、R、S、TUVW）归类便于查找；
    /// 含占位符的文案由调用者用 string.Format 填入。
    /// </remarks>
    static class Localize
    {
        /// <summary>标记语言是否尚未初始化；当前 getter 只读取该字段、从不把它置回 false，因此缓存实际不生效。</summary>
        static bool _needInit = true;
        /// <summary>上一次算出的“是否为英文界面”结果，作为 RunningInEnglish 的缓存值。</summary>
        static bool _RunningInEnglish = false;
        /// <summary>
        /// 当前界面是否按英文处理：语言 ID 属于中文集合（2052/3076/5124/4100/1028）之外一律返回 true。
        /// 所有文案属性都据此决定返回英文还是中文。
        /// </summary>
        /// <remarks>
        /// 结果缓存在 _RunningInEnglish，但初始化标志 _needInit 从未被置回 false（见字段注释），
        /// 所以每次访问都会重新查询 CurrentLanguageId；行为正确，只是多一次查询与集合比较。
        /// </remarks>
        public static bool RunningInEnglish
        {
            get
            {
                if (_needInit)
                {
                    int[] chineseIds = new int[]
                        //https://wiki.freepascal.org/Language_Codes
                        {
                            2052,
                            3076,
                            5124,
                            4100,
                            1028
                        };
                    _RunningInEnglish = !chineseIds.Contains(Rhino.UI.Localization.CurrentLanguageId);
                    _needInit = true;
                }
                return _RunningInEnglish;
            }
        }

        #region A
        /// <summary>
        /// "有消息"
        /// </summary>
        public static string Attention =>
            RunningInEnglish ?
            "Attention" :
            "有消息";
        /// <summary>
        /// "通知只会显示 3 次"
        /// </summary>
        public static string AttentionWillOnlyShowThreeTimes =>
            RunningInEnglish ?
            "Attention will only show three times" :
            "通知只会显示 3 次";

        /// <summary>
        /// "添加外部的物体"
        /// </summary>
        public static string AddOutsideObjects =>
            RunningInEnglish ?
            "Add outside objects" :
            "添加外部的物体";

        /// <summary>
        /// "添加"
        /// </summary>
        public static string Add =>
            RunningInEnglish ?
            "Add" :
            "添加";

        /// <summary>
        /// "添加模式"
        /// </summary>
        public static string Adding =>
            RunningInEnglish ?
            "Adding" :
            "添加模式";

        /// <summary>
        /// "所有图层"
        /// </summary>
        public static string AllLayers =>
            RunningInEnglish ?
            "AllLayers" :
            "所有图层";

        /// <summary>
        /// "所有物体"
        /// </summary>
        public static string AllObjects =>
            RunningInEnglish ?
            "AllObjects" :
            "所有物体";

        /// <summary>
        /// "复制"
        /// </summary>
        public static string AsCopy =>
            RunningInEnglish ?
            "AsCopy" :
            "复制";

        /// <summary>
        /// "剪贴"
        /// </summary>
        public static string AsCut =>
            RunningInEnglish ?
            "AsCut" :
            "剪贴";

        /// <summary>
        /// "从当前编辑中移出物体到上一层"
        /// </summary>
        public static string RemoveObjectsToParentLevel =>
            RunningInEnglish ?
            "Remove objects to parent level" :
            "从当前编辑中移出物体到上一层";

        /// <summary>
        /// "添加前缀"
        /// </summary>
        public static string AddPrefix =>
            RunningInEnglish ?
            "Add Prefix" :
            "添加前缀";
        #endregion

        #region BC

        /// <summary>
        /// "被替换的文字"
        /// </summary>
        public static string BeReplacedText =>
            RunningInEnglish ?
            "Be Replaced Text" :
            "被替换的文字";
        /// <summary>
        /// "返回"
        /// </summary>
        public static string Back =>
            RunningInEnglish ?
            "Back" :
            "返回";

        /// <summary>
        /// "图块已取消"
        /// </summary>
        public static string BlockEditCanceled =>
            RunningInEnglish ?
            "Block edit canceled" :
            "图块已取消";

        /// <summary>
        /// "图块已保存"
        /// </summary>
        public static string BlockEditSaved =>
            RunningInEnglish ?
            "Block edit saved" :
            "图块已保存";
        /// <summary>
        /// Cannot save lignt objects to block. Not support in Rhino yet.
        /// </summary>
        public static string CannotSaveLightObjectsToBlock =>
            RunningInEnglish ?
            "Cannot save lignt objects to block. Not support in Rhino yet." :
            "无法向图块中保存灯光物体，Rhino 目前不支持。";
        /// <summary>
        /// "Cannot save nested group in block. Not support in Rhino yet."
        /// </summary>
        public static string CannotSaveGroupInBlock =>
            RunningInEnglish ?
            "Cannot save nested group in block. Not support in Rhino yet." :
            "无法向图块中保存组信息，Rhino 目前不支持。";
        /// <summary>
        /// "随新原点改变"
        /// </summary>
        public static string ChangeWithNewOrigin =>
            RunningInEnglish ?
            "ChangeWithNewOrigin" :
            "随新原点改变";
        public static string CannotOpenAGroupWithSingleObject =>
            RunningInEnglish ?
            "Cannot open a group with single object. Group attributes infomation will be cleaned." :
            "无法打开只有一个物体的组。组信息将会被清理.";
        public static string CannotKeepNestedGroupInBlock =>
            RunningInEnglish ?
            "Cannot support: Cannot keep nested group inside block. The group in block data will not be saved in rhino." :
            "不支持：无法在图块中保存组。Rhino无法保存图块中的组关系。";
        /// <summary>
        /// "不能将图块 {0} 改名为 {1},\n 因为新名字和已有图块名字冲突"
        /// </summary>
        public static string CannotModifyBlockNameConflict =>
            RunningInEnglish ?
            "Cannot modify block name {0} to {1},\n for new name conflict with existed blocks" :
            "不能将图块 {0} 改名为 {1},\n 因为新名字和已有图块名字冲突";
        /// <summary>
        /// "不能同时勾选ESC为取消和保存"
        /// </summary>
        public static string CannotCheckEscCancelAndSaveAtSameTime =>
            RunningInEnglish ?
            "Can not check esc cancel and save at the same time" :
            "不能同时勾选ESC为取消和保存";

        /// <summary>
        /// "不能同时勾选固定菜单到左/右上角"
        /// </summary>
        public static string CannotCheckBothFixMenuCornerAtSameTime =>
            RunningInEnglish ?
            "Can not check both fix menu corner at the same time" :
            "不能同时勾选固定菜单到左/右上角";
        public static string CannotEdittingAnotherModelSpace =>
            RunningInEnglish ?
            "Cannot edit objects in page view space and model space simultaneously" :
            "不能同时编辑模型空间和图纸页面空间的物体。";
        /// <summary>
        /// "取消"
        /// </summary>
        public static string Cancel =>
            RunningInEnglish ?
            "Cancel" :
            "取消";

        /// <summary>
        /// "无法访问设置文件，自定义设置可能会不正常。"
        /// </summary>
        public static string CannotAccessSettingsFile =>
            RunningInEnglish ?
            "Cannot access settings file. Customized Settings can be abnormal." :
            "无法访问设置文件，自定义设置可能会不正常。";

        /// <summary>
        /// "无法在运行其他命令的时候添加物体"
        /// </summary>
        public static string CannotAddObjectWhileRunningOtherCommand =>
            RunningInEnglish ?
            "Cannot add object while running other command" :
            "无法在运行其他命令的时候添加物体";

        /// <summary>
        /// "无法在运行其他命令的时候修改原点"
        /// </summary>
        public static string CannotChanceOriginWhileRunningOtherCommand =>
            RunningInEnglish ?
            "Cannot chance origin while running other command" :
            "无法在运行其他命令的时候修改原点";

        /// <summary>
        /// "无法更改原点"
        /// </summary>
        public static string CannotChangeOriginPoint =>
            RunningInEnglish ?
            "Cannot change origin point" :
            "无法更改原点";

        /// <summary>
        /// "无法从组创建图块：组"
        /// </summary>
        public static string CannotCreateBlockFromGroup =>
            RunningInEnglish ?
            "Cannot Create Block From Group: " :
            "无法从组创建图块：组";

        /// <summary>
        /// "不能重复编辑"
        /// </summary>
        public static string CannotEditBlockInEditProcess =>
            RunningInEnglish ?
            "Cannot edit block in edit process" :
            "不能重复编辑";

        /// <summary>
        /// "不支持在图纸配置页编辑模型空间中的图块"
        /// </summary>
        public static string CannotEditBlockInModelSpaceInsidePageview =>
            RunningInEnglish ?
            "Cannot edit block in model space inside pageview." :
            "不支持在图纸配置页编辑模型空间中的图块";

        /// <summary>
        /// "不能在编辑组的同时编辑图块"
        /// </summary>
        public static string CannotEditBlockWhileEditingGroup =>
            RunningInEnglish ?
            "Cannot edit block while editing group" :
            "不能在编辑组的同时编辑图块";

        /// <summary>
        /// "不能在该页编辑图块"
        /// </summary>
        public static string CannotEditBlockWhileInPageview =>
            RunningInEnglish ?
            "Cannot edit block while in pageview" :
            "不能在该页编辑图块";

        /// <summary>
        /// "不支持在图纸配置页编辑模型空间中的组"
        /// </summary>
        public static string CannotEditGroupInModelSpaceInsidePageview =>
            RunningInEnglish ?
            "Cannot edit group in model space inside pageview." :
            "不支持在图纸配置页编辑模型空间中的组";

        /// <summary>
        /// "不能在编辑图块的同时编辑组"
        /// </summary>
        public static string CannotEditGroupWhileEditingBlock =>
            RunningInEnglish ?
            "Cannot edit group while editing block" :
            "不能在编辑图块的同时编辑组";

        /// <summary>
        /// "不能在图纸配置页编辑组"
        /// </summary>
        public static string CannotEditGroupWhileInPageview =>
            RunningInEnglish ?
            "Cannot edit group while in pageview" :
            "不能在图纸配置页编辑组";

        /// <summary>
        /// "无法编辑外链图块"
        /// </summary>
        public static string CannotEditLinkedBlock =>
            RunningInEnglish ?
            "Cannot edit linked block" :
            "无法编辑外链图块";

        /// <summary>
        /// "不能编辑这个图块（Transform Error）"
        /// </summary>
        public static string CannotEditBlock_TransformError =>
            RunningInEnglish ?
            "Cannot edit this block (Transform Error)" :
            "不能编辑这个图块（Transform Error）";

        /// <summary>
        /// "无法修改图块定义{0}"
        /// </summary>
        public static string CannotModifyBlockDefinition =>
            RunningInEnglish ?
            "Cannot Modify Block Definition {0}" :
            "无法修改图块定义{0}";

        /// <summary>
        /// "无法删除图块定义{0}"
        /// </summary>
        public static string CannotDeleteBlockDefinition =>
            RunningInEnglish ?
            "Cannot Delete Block Definition {0}" :
            "无法删除图块定义{0}";

        /// <summary>
        /// "无法打开重复嵌套的组"
        /// </summary>
        public static string CannotOpenDuplicatedGroupsForSameObjects =>
            RunningInEnglish ?
            "Cannot open duplicated groups for the same objects" :
            "无法打开重复嵌套的组";

        /// <summary>
        /// "无法在其他命令运行中执行命令"
        /// </summary>
        public static string CannotExecuteWhileInCommand =>
            RunningInEnglish ?
            "Cannot execute block command while running other command" :
            "无法在其他命令运行中执行命令";

        /// <summary>
        /// "无法在运行其他命令的时候放回物体"
        /// </summary>
        public static string CannotPutbackRemovedObjectWhileRunningOtherCommand =>
            RunningInEnglish ?
            "Cannot putback removed object while running other command" :
            "无法在运行其他命令的时候放回物体";

        /// <summary>
        /// "无法在运行其他命令的时候移出物体"
        /// </summary>
        public static string CannotRemoveObjectWhileRunningOtherCommand =>
            RunningInEnglish ?
            "Cannot remove object while running other command" :
            "无法在运行其他命令的时候移出物体";

        /// <summary>
        /// "不能使用已有图块的名字"
        /// </summary>
        public static string CannotUseExistedBlockName =>
            RunningInEnglish ?
            "Cannot use existed block name" :
            "不能使用已有图块的名字";

        /// <summary>
        /// "不能使用已有组的名字"
        /// </summary>
        public static string CannotUseExistedGroupName =>
            RunningInEnglish ?
            "Cannot use existed group name" :
            "不能使用已有组的名字";

        /// <summary>
        /// "无法在图纸配置页面使用双击保存。"
        /// </summary>
        public static string CannotUseDoubleClickToSaveWhenInPageview =>
            RunningInEnglish ?
            "Cannot use double click to save when in pageview." :
            "无法在图纸配置页面使用双击保存。";

        /// <summary>
        /// "修改图块名字"
        /// </summary>
        public static string ChangeBlockName =>
            RunningInEnglish ?
            "Change Block Name" :
            "修改图块名字";

        /// <summary>
        /// "改变图块基准"
        /// </summary>
        public static string ChangeBlockOrigin =>
            RunningInEnglish ?
            "Change block origin" :
            "改变图块基准";

        /// <summary>
        /// "修改组名字"
        /// </summary>
        public static string ChangeGroupName =>
            RunningInEnglish ?
            "Change Group Name" :
            "修改组名字";

        /// <summary>
        /// "改变原点（储存后生效）"
        /// </summary>
        public static string ChangeOriginApplyAfterSave =>
            RunningInEnglish ?
            "Change Origin (apply after save)" :
            "改变原点（储存后生效）";

        /// <summary>
        /// "更改图块原点，并保持关联图块位置"
        /// </summary>
        public static string ChangeOriginAndKeepPositionOfReferencedOthers =>
            RunningInEnglish ?
            "Change origin and keep position of referenced others" :
            "更改图块原点，并保持关联图块位置";

        /// <summary>
        /// "改变原点"
        /// </summary>
        public static string ChangeOrigin =>
            RunningInEnglish ?
            "Change Origin" :
            "改变原点";

        /// <summary>
        /// "无法打开只读文件"
        /// </summary>
        public static string CannotOpenReadonlyFile =>
            RunningInEnglish ?
            "Cannot open readonly file" :
            "无法打开只读文件";
        /// <summary>
        /// "点“确认”打开网址："
        /// </summary>
        public static string ClickOKToOpenURL =>
            RunningInEnglish ?
            "Click 'OK' to open url:" :
            "点“确认”打开网址：";
        /// <summary>
        /// "取消编辑然后返回"
        /// </summary>
        public static string ClickToCancelAndBack =>
            RunningInEnglish ?
            "Click to cancel and back" :
            "取消编辑然后返回";

        /// <summary>
        /// "点击以更改名字，储存后生效"
        /// </summary>
        public static string ClickToChangeNameApplyAfterSave =>
            RunningInEnglish ?
            "Click to change name, apply after save" :
            "点击以更改名字，储存后生效";

        /// <summary>
        /// "储存编辑然后返回"
        /// </summary>
        public static string ClickToSaveAndBack =>
            RunningInEnglish ?
            "Click to save and back" :
            "储存编辑然后返回";

        /// <summary>
        /// "当前版本为最新版本"
        /// </summary>
        public static string CurrentReleaseIsLatest =>
            RunningInEnglish ?
            "Current release is latest" :
            "当前版本为最新版本";
        /// <summary>
        /// "无法检测到新版本"
        /// </summary>
        public static string CannotGetLatestVersion =>
            RunningInEnglish ?
            "Cannot get latest version." :
            "无法检测到新版本";
        /// <summary>
        /// "当前版本是{0}\n新版本：{1} 可以从下面的链接下载"
        /// </summary>
        public static string CurrentVersionIsNewVersionCanBeFound =>
            RunningInEnglish ?
            "Current version is {0}.\n A new version of {1} can be found in links below" :
            "当前版本是{0}\n新版本：{1} 可以从下面的链接下载";

        /// <summary>
        /// "当前版本是{0}\n任何错误和修改意见，请联系我\n新版本将在下面的地址发布"
        /// </summary>
        public static string CurrentVersionIsAnyBugOrSuggestion =>
            RunningInEnglish ?
            "Current Version is {0}\nAny bug or suggestion, please contact me: wucl12@foxmail.com\nNew version will be released in links below" :
            "当前版本是{0}\n任何错误和修改意见，请联系我\n新版本将在下面的地址发布";

        /// <summary>
        /// "移出内部物体，并准备放置"
        /// </summary>
        public static string CutObjectsAndReadyToPaste =>
            RunningInEnglish ?
            "Cut objects and ready to paste" :
            "移出内部物体，并准备放置";

        /// <summary>
        /// "移出"
        /// </summary>
        public static string Remove =>
            RunningInEnglish ?
            "Remove" :
            "移出";

        /// <summary>
        /// "更改所有图块名字"
        /// </summary>
        public static string ChangeAllBlockName =>
            RunningInEnglish ?
            "Change All Block Name" :
            "更改所有图块名字";

        /// <summary>
        /// "更改选中的图块名字"
        /// </summary>
        public static string ChangeSelectedBlockName =>
            RunningInEnglish ?
            "Change Selected Block Name" :
            "更改选中的图块名字";

        #endregion

        #region DE

        /// <summary>
        /// "打赏作者"
        /// </summary>
        public static string Donate =>
            RunningInEnglish ?
            "Donate" :
            "打赏作者";
        /// <summary>
        /// "共 {0} 个图块定义有子物体删除, {1} 个图块定义本身被删除"
        /// </summary>
        public static string DefinitionHaveSubObjectDeleted =>
            RunningInEnglish ?
            "{0} definition have subObject deleted, {1} definition is empty and deleted" :
            "共 {0} 个图块定义有子物体删除, {1} 个图块定义本身被删除";

        /// <summary>
        /// "删除了 {0} 个图层中的物体"
        /// </summary>
        public static string DeletedObjects =>
            RunningInEnglish ?
            "Deleted {0} objects" :
            "删除了 {0} 个图层中的物体";

        /// <summary>
        /// "禁用双击编辑群组"
        /// </summary>
        public static string DisabledGroupDoubleClickEdit =>
            RunningInEnglish ?
            "Disabled group double-click edit" :
            "禁用双击编辑群组";

        /// <summary>
        /// "禁用菜单显示"
        /// </summary>
        public static string DisabledMenuButtons =>
            RunningInEnglish ?
            "Disabled menu buttons" :
            "禁用菜单显示";

        /// <summary>
        /// "编辑组过程中删除了锁定的原来组内物体，会影响撤销操作"
        /// </summary>
        public static string DuringGroupEditDeleteHiddenOriginGroupMembers =>
            RunningInEnglish ?
            "During group edit, delete hidden origin group members, will cause undo error" :
            "编辑组过程中删除了锁定的原来组内物体，会影响撤销操作";
        /// <summary>
        /// "双击储存了正在另一个模型空间中编辑的图块/组"
        /// </summary>
        public static string DoubleClickSaveBlockGroupInAnotherSpace =>
            RunningInEnglish ?
            "Double click and saved the block/group editing in another modeling space." :
            "双击储存了正在另一个模型空间中编辑的图块/组";
        /// <summary>
        /// "编辑图块"
        /// </summary>
        public static string EditBlock =>
            RunningInEnglish ?
            "Edit Block" :
            "编辑图块";

        /// <summary>
        /// "编辑组"
        /// </summary>
        public static string EditGroup =>
            RunningInEnglish ?
            "Edit Group" :
            "编辑组";

        /// <summary>
        /// "启用双击编辑群组"
        /// </summary>
        public static string EnabledGroupDoubleClickEdit =>
            RunningInEnglish ?
            "Enabled group double-click edit" :
            "启用双击编辑群组";

        /// <summary>
        /// "启用菜单显示"
        /// </summary>
        public static string EnabledMenuButtons =>
            RunningInEnglish ?
            "Enabled menu buttons" :
            "启用菜单显示";

        /// <summary>
        /// "错误"
        /// </summary>
        public static string Error =>
            RunningInEnglish ?
            "Error" :
            "错误";

        /// <summary>
        /// "无法启动 Rhino"
        /// </summary>
        public static string ErrorLaunchingRhino =>
            RunningInEnglish ?
            "Error launching Rhino" :
            "无法启动 Rhino";

        /// <summary>
        /// "无法读取 BlockEditNew 插件数据。"
        /// </summary>
        public static string ErrorReadBlockEditPluginData =>
            RunningInEnglish ?
            "Error at reading BlockEdit New plug-in data." :
            "无法读取 BlockEditNew 插件数据。";

        /// <summary>
        /// "无法读取 BlockEditNew 插件数据。"
        /// </summary>
        public static string ErrorWriteBlockEditPluginData =>
            RunningInEnglish ?
            "Error at writing BlockEdit New plug-in data." :
            "无法写入 BlockEditNew 插件数据。";

        #endregion

        #region F
        /// <summary>
        /// "发现组内有隐藏/锁定的物体"
        /// </summary>
        public static string FindHiddenLockedObjectsInGroup =>
            RunningInEnglish ?
            "Find hidden / locked objects in group" :
            "发现组内有隐藏/锁定的物体";

        /// <summary>
        /// "发现隐藏/锁定的块内物体，他们不能被储存到块内"
        /// </summary>
        public static string FindHiddenLockInBlockObjects =>
            RunningInEnglish ?
            "Find Hidden/Lock in-block objects, they cannot be saved to block" :
            "发现隐藏/锁定的块内物体，他们不能被储存到块内";

        /// <summary>
        /// "发现块中有无效几何体。\n这可能导致几何体丢失或者其他错误，请修复。"
        /// </summary>
        public static string FindInvalidGeometryInBlock =>
            RunningInEnglish ?
            "Find invalid geometry in the block.\nIt can cause object missing or other errors, please repair it" :
            "发现块中有无效几何体。\n这可能导致几何体丢失或者其他错误，请修复。";

        /// <summary>
        /// "发现内部有无效物体。"
        /// </summary>
        public static string FindInvalidObject =>
            RunningInEnglish ?
            "Find invalid object." :
            "发现内部有无效物体。";

        /// <summary>
        /// "发现锁定的体块内物体"
        /// </summary>
        public static string FindLockedInBlockObjects =>
            RunningInEnglish ?
            "Find locked in-block objects" :
            "发现锁定的体块内物体";

        /// <summary>
        /// "有新版本"
        /// </summary>
        public static string FindNewVersion =>
            RunningInEnglish ?
            "Find New Version" :
            "有新版本";

        /// <summary>
        /// "发现局部重合却不嵌套的组，无法转成图块。"
        /// </summary>
        public static string FindOverlapGroupButNotNested =>
            RunningInEnglish ?
            "Find overlap group but not nested. \nCannot block these group." :
            "发现局部重合却不嵌套的组，无法转成图块。";
        /// <summary>
        /// "查找文字"
        /// </summary>
        public static string FindText =>
            RunningInEnglish ?
            "Find Text" :
            "查找文字";

        #endregion

        #region GHIJKLM


        /// <summary>
        /// "组 {0}"
        /// </summary>
        public static string GroupFormat =>
            RunningInEnglish ?
            "Group {0}" :
            "组 {0}";

        /// <summary>
        /// "组已保存"
        /// </summary>
        public static string GroupEditSaved =>
            RunningInEnglish ?
            "Group edit saved" :
            "组已保存";

        /// <summary>
        /// "输入新的名字"
        /// </summary>
        public static string InputNewName =>
            RunningInEnglish ?
            "Input new name" :
            "输入新的名字";

        /// <summary>
        /// "没有选中有效的地面物体"
        /// </summary>
        public static string InvalidObjectsAsGround =>
            RunningInEnglish ?
            "Invalid objects as ground" :
            "没有选中有效的地面物体";

        /// <summary>
        /// "保留坐标系"
        /// </summary>
        public static string KeepPlane =>
            RunningInEnglish ?
            "KeepPlane" :
            "保留坐标系";
        /// <summary>
        /// "保持其余Block位置"
        /// </summary>
        public static string KeepSameBlocksStayStill =>
            RunningInEnglish ?
            "KeepSameBlocksStayStill" :
            "保持其余Block位置";
        /// <summary>
        /// "从图层建立图块"
        /// </summary>
        public static string LayerToBlock =>
            RunningInEnglish ?
            "Layer To Block" :
            "从图层建立图块";

        /// <summary>
        /// "切换隐藏/锁定"
        /// </summary>
        public static string LockHideSwap =>
            RunningInEnglish ?
            "Lock/Hide swap" :
            "切换隐藏/锁定";
        /// <summary>
        /// "切换隐藏/锁定"
        /// </summary>
        public static string LockHideSwap_Lock =>
            RunningInEnglish ?
            "Lock Outside" :
            "外部锁定";
        /// <summary>
        /// "切换隐藏/锁定"
        /// </summary>
        public static string LockHideSwap_Hide =>
            RunningInEnglish ?
            "Hidden Outside" :
            "外部隐藏";
        /// <summary>
        /// "切换隐藏/锁定"
        /// </summary>
        public static string LockHideSwap_HideWithoutSameBlock =>
            RunningInEnglish ?
            "Same Block Only" :
            "仅相同图块";

        public static string LockHideSwap_SwapSameBlockShow =>
            RunningInEnglish ?
            "Show Same" :
            "显示相同";
        public static string LockHideSwap_SwapSameBlockHide =>
            RunningInEnglish ?
            "Hide Same" :
            "隐藏相同";

        /// <summary>
        /// "移动了 {0} 个图层中的物体到新图层 {1}"
        /// </summary>
        public static string MovedObjectToLayer =>
            RunningInEnglish ?
            "Moved {0} object to layer {1}" :
            "移动了 {0} 个图层中的物体到新图层 {1}";

        /// <summary>
        /// "共 {0} 个图块定义被改变，其中的子物体移动到了图层 {1}"
        /// </summary>
        public static string MovedDefinitionSubObjectToLayer =>
            RunningInEnglish ?
            "Moved {0} definition subObject to layer {1}" :
            "共 {0} 个图块定义被改变，其中的子物体移动到了图层 {1}";
        #endregion

        #region N
        /// <summary>
        /// "没有图块定义被重命名"
        /// </summary>
        public static string NoBlockDefinitionRenamed =>
            RunningInEnglish ?
            "No block definition renamed" :
            "没有图块定义被重命名";

        /// <summary>
        /// "没有图块定义"
        /// </summary>
        public static string NoBlockDefinition =>
            RunningInEnglish ?
            "No block definition" :
            "没有图块定义";
        /// <summary>
        /// "嵌套图块"
        /// </summary>
        public static string NestedBlock =>
            RunningInEnglish ?
            "Nested Block" :
            "嵌套图块";

        /// <summary>
        /// "嵌套组"
        /// </summary>
        public static string NestedGroup =>
            RunningInEnglish ?
            "Nested Group" :
            "嵌套组";

        /// <summary>
        /// "选中的物体不是组"
        /// </summary>
        public static string NoGroupsOfSelectedObjects =>
            RunningInEnglish ?
            "Selected objects is not a single group" :
            "选中的物体不是一个独立的组";

        /// <summary>
        /// "没有选中需要重置比例的图块"
        /// </summary>
        public static string NoNoneRigidBlockSelected =>
            RunningInEnglish ?
            "No None-Rigid Block Selected" :
            "没有选中需要重置比例的图块";

        /// <summary>
        /// "没有选中非等比缩放的图块"
        /// </summary>
        public static string NoNoneUniformedBlockSelected =>
            RunningInEnglish ?
            "No None-Uniformed Block Selected" :
            "没有选中非等比缩放的图块";

        /// <summary>
        /// "没有选择物体"
        /// </summary>
        public static string NoObjectSelected =>
            RunningInEnglish ?
            "No Object Selected" :
            "没有选择物体";

        /// <summary>
        /// "没有物体可以添加"
        /// </summary>
        public static string NoObjetToAdd =>
            RunningInEnglish ?
            "No Objet To Add" :
            "没有物体可以添加";

        /// <summary>
        /// "不包括隐藏锁定图层"
        /// </summary>
        public static string NoLockedHiddenLayer =>
            RunningInEnglish ?
            "NoLockedHiddenLayer" :
            "不包括隐藏锁定图层";

        /// <summary>
        /// "不包括隐藏锁定物体"
        /// </summary>
        public static string NoLockedHiddenObject =>
            RunningInEnglish ?
            "NoLockedHiddenObject" :
            "不包括隐藏锁定物体";

        /// <summary>
        /// "没有物体，无法储存。"
        /// </summary>
        public static string NothingToSave =>
            RunningInEnglish ?
            "Nothing to save" :
            "没有物体，无法储存。";
        /// <summary>
        /// "没有正在编辑的图块/群组"
        /// </summary>
        public static string NoBlockGroupOpened =>
            RunningInEnglish ?
            "No Block / Group Open" :
            "没有正在编辑的图块/群组";
        #endregion

        #region OPQ

        /// <summary>
        /// "确认"
        /// </summary>
        public static string OK =>
            RunningInEnglish ?
            "OK" :
            "确认";

        /// <summary>
        /// "只改选中的"
        /// </summary>
        public static string OnlySelected =>
            RunningInEnglish ?
            "Only Selected" :
            "只改选中的";
        /// <summary>
        /// "打开图块：{0}"
        /// </summary>
        public static string OpenBlockInstance =>
            RunningInEnglish ?
            "Open block instance: {0}" :
            "打开图块：{0}";

        /// <summary>
        /// "选择平面原点"
        /// </summary>
        public static string OriginOfPlane =>
            RunningInEnglish ?
            "Origin of plane" :
            "选择平面原点";

        /// <summary>
        /// "只能编辑 Rhino .3dm 文件"
        /// </summary>
        public static string OnlyRhino3dmFilesCanBeEdited =>
            RunningInEnglish ?
            "Only Rhino 3dm files can be edited." :
            "只能编辑 Rhino .3dm 文件";
        /// <summary>
        /// "在编辑Block/Group过程中，外部物体被改动！"
        /// </summary>
        public static string OutsideObjectsModifiedUnexpectedly =>
            RunningInEnglish ?
            "Outside objects are modified during Block/Group editing process" :
            "在编辑Block/Group过程中，外部物体被改动！";
        /// <summary>
        /// "平行于工作平面"
        /// </summary>
        public static string ParallelGrid =>
            RunningInEnglish ?
            "ParallelGrid" :
            "平行于工作平面";

        /// <summary>
        /// "平行于世界XY平面"
        /// </summary>
        public static string ParallelXY =>
            RunningInEnglish ?
            "ParallelXY" :
            "平行于世界XY平面";

        /// <summary>
        /// "平行于世界YZ平面"
        /// </summary>
        public static string ParallelYZ =>
            RunningInEnglish ?
            "ParallelYZ" :
            "平行于世界YZ平面";

        /// <summary>
        /// "平行于世界ZX平面"
        /// </summary>
        public static string ParallelZX =>
            RunningInEnglish ?
            "ParallelZX" :
            "平行于世界ZX平面";

        /// <summary>
        /// "放置移出的物体"
        /// </summary>
        public static string PasteCutObjects =>
            RunningInEnglish ?
            "Paste cut objects" :
            "放置移出的物体";

        /// <summary>
        /// "放回"
        /// </summary>
        public static string Paste =>
            RunningInEnglish ?
            "Paste" :
            "放回";

        /// <summary>
        /// "平面X轴方向"
        /// </summary>
        public static string PlaneXAxisDirection =>
            RunningInEnglish ?
            "Plane X-Axis direction" :
            "平面X轴方向";

        /// <summary>
        /// "平面Y轴方向"
        /// </summary>
        public static string PlaneYAxisDirection =>
            RunningInEnglish ?
            "Plane Y-Axis direction" :
            "平面Y轴方向";

        /// <summary>
        /// "点或平面"
        /// </summary>
        public static string PointOrPlane =>
            RunningInEnglish ?
            "PointOrPlane" :
            "点或平面";

        /// <summary>
        /// "请不要删除原来的图块，这会引起撤销错误"
        /// </summary>
        public static string PleaseDoNotDeleteHiddenOriginBlock =>
            RunningInEnglish ?
            "Please Do not delete hidden origin block, it will cause undo bugs" :
            "请不要删除原来的图块，这会引起撤销错误";

        /// <summary>
        /// "请选中一个图层"
        /// </summary>
        public static string PleaseSelectOneLayer =>
            RunningInEnglish ?
            "Please select one layer" :
            "请选中一个图层";

        /// <summary>
        /// "放回了{0}个物体"
        /// </summary>
        public static string PutBackObjects =>
            RunningInEnglish ?
            "Put back {0} objects" :
            "放回了{0}个物体";

        /// <summary>
        /// "放回物体{0}失败"
        /// </summary>
        public static string PutBackObjectFailed =>
            RunningInEnglish ?
            "Put back object {0} failed" :
            "放回物体{0}失败";

        #endregion

        #region R
        /// <summary>
        /// "修改了 {0} 个图块定义名字"
        /// </summary>
        public static string RenamedBlockDefinitions =>
            RunningInEnglish ?
            "Renamed {0} block definitions" :
            "修改了 {0} 个图块定义名字";
        /// <summary>
        /// "替换文字"
        /// </summary>
        public static string ReplaceText =>
            RunningInEnglish ?
            "Replace Text" :
            "替换文字";
        /// <summary>
        /// "恢复添加的物体失败"
        /// </summary>
        public static string RecoverAddedObjectFailed =>
            RunningInEnglish ?
            "Recover added object failed" :
            "恢复添加的物体失败";

        /// <summary>
        /// "恢复组内物体失败"
        /// </summary>
        public static string RecoverOriginObjectFailed =>
            RunningInEnglish ?
            "Recover origin object failed" :
            "恢复组内物体失败";

        /// <summary>
        /// "重置所有比例"
        /// </summary>
        public static string RecoverRigid =>
            RunningInEnglish ?
            "RecoverRigid" :
            "重置所有比例";

        /// <summary>
        /// "重置等比缩放"
        /// </summary>
        public static string RecoverUniform =>
            RunningInEnglish ?
            "RecoverUniform" :
            "重置等比缩放";

        /// <summary>
        /// "重置图块坐标系"
        /// </summary>
        public static string ResetBlockPlane =>
            RunningInEnglish ?
            "ResetBlockPlane" :
            "重置图块坐标系";

        /// <summary>
        /// "重置图块设置"
        /// </summary>
        public static string ResetBlockSetting =>
            RunningInEnglish ?
            "ResetBlockSetting" :
            "重置图块设置";

        /// <summary>
        /// "重置坐标系"
        /// </summary>
        public static string ResetPlane =>
            RunningInEnglish ?
            "ResetPlane" :
            "重置坐标系";

        /// <summary>
        /// "重置缩放"
        /// </summary>
        public static string ResetScale =>
            RunningInEnglish ?
            "ResetScale" :
            "重置缩放";
        #endregion

        #region S
        /// <summary>
        /// "保持不变"
        /// </summary>
        public static string StayStill =>
            RunningInEnglish ?
            "StayStill" :
            "保持不变";

        /// <summary>
        /// "选择要删除的图层"
        /// </summary>
        public static string SelectLayersToDelete =>
            RunningInEnglish ?
            "Select Layers To Delete" :
            "选择要删除的图层";

        /// <summary>
        /// "选择物体移动到的图层"
        /// </summary>
        public static string SelectLayersToMoveTo =>
            RunningInEnglish ?
            "Select Layers To Move To" :
            "选择物体移动到的图层";
        /// <summary>
        /// "是: 保留并取消隐藏/锁定\n否: 彻底删除"
        /// </summary>
        public static string SaveTheHiddenLockObjectsToBlock =>
            RunningInEnglish ?
            "Save the Hidden/Lock objects to block? No means delete permanently" :
            "是: 保留并取消隐藏/锁定\n否: 彻底删除";

        /// <summary>
        /// "是: 保留并解锁\n否: 彻底删除"
        /// </summary>
        public static string SaveTheLockedObjectsToBlock =>
            RunningInEnglish ?
            "Save the locked objects to block? No means delete permanently" :
            "是: 保留并解锁\n否: 彻底删除";

        /// <summary>
        /// "储存"
        /// </summary>
        public static string Save =>
            RunningInEnglish ?
            "Save" :
            "储存";

        /// <summary>
        /// "成功"
        /// </summary>
        public static string Success =>
            RunningInEnglish ?
            "Success" :
            "成功";

        /// <summary>
        /// "选择一个组"
        /// </summary>
        public static string SelectAGroup =>
            RunningInEnglish ?
            "Select a group" :
            "选择一个组";

        /// <summary>
        /// "选择需要改变图层的图块"
        /// </summary>
        public static string SelectBlocksToChangeLayer =>
            RunningInEnglish ?
            "Select blocks to change layer" :
            "选择需要改变图层的图块";

        /// <summary>
        /// "选择物体作为地面"
        /// </summary>
        public static string SelectObjectsAsGround =>
            RunningInEnglish ?
            "Select objects as ground" :
            "选择物体作为地面";

        /// <summary>
        /// "选择要添加的物体"
        /// </summary>
        public static string SelectObjectsToAdd =>
            RunningInEnglish ?
            "Select Objects To Add" :
            "选择要添加的物体";

        /// <summary>
        /// "选择要组成图块的物体"
        /// </summary>
        public static string SelectObjectsToBlockInCplane =>
            RunningInEnglish ?
            "Select objects to block in cplane" :
            "选择要组成图块的物体";

        /// <summary>
        /// "选择要变成图块的物体"
        /// </summary>
        public static string SelectObjectsToBlock =>
            RunningInEnglish ?
            "Select objects to block" :
            "选择要变成图块的物体";

        /// <summary>
        /// "选择放置到地面的物体"
        /// </summary>
        public static string SelectObjectsToPutOnGround =>
            RunningInEnglish ?
            "Select objects to put on ground" :
            "选择放置到地面的物体";

        /// <summary>
        /// "选择要移出的物体"
        /// </summary>
        public static string SelectObjectsToRemove =>
            RunningInEnglish ?
            "Select Objects To Remove" :
            "选择要移出的物体";

        /// <summary>
        /// "选择图块的坐标系原点"
        /// </summary>
        public static string SelectOriginOfBlock =>
            RunningInEnglish ?
            "Select origin of block" :
            "选择图块的坐标系原点";

        /// <summary>
        /// "设置新图块基准点"
        /// </summary>
        public static string SetNewBlockOriginPoint =>
            RunningInEnglish ?
            "Set new block origin point" :
            "设置新图块基准点";

        /// <summary>
        /// "设置"
        /// </summary>
        public static string Settings =>
            RunningInEnglish ?
            "Settings" :
            "设置";

        /// <summary>
        /// "展开更多功能"
        /// </summary>
        public static string ShowMoreFunctions =>
            RunningInEnglish ?
            "Show more functions" :
            "展开更多功能";

        /// <summary>
        /// "查看当前版本"
        /// </summary>
        public static string ShowVersions =>
            RunningInEnglish ?
            "Show Versions" :
            "查看当前版本";

        /// <summary>
        /// "支持开发者"
        /// </summary>
        public static string SupportTheDeveloper =>
            RunningInEnglish ?
            "Support the developer" :
            "支持开发者";

        /// <summary>
        /// "切换外部物体显示模式"
        /// </summary>
        public static string SwapOutsideObjectsPreviewMode =>
            RunningInEnglish ?
            "Swap outside objects preview mode" :
            "切换外部物体显示模式";

        #endregion

        #region TUVW
        /// <summary>
        /// "发现不合理的组结构，尝试修复"
        /// </summary>
        public static string TryToRepairGroups =>
            RunningInEnglish ?
            "Found invalid group structure, trying to fix that." :
            "发现不合理的组结构，尝试修复";
        /// <summary>
        /// "转换了{0}个图块"
        /// </summary>
        public static string TransformedBlocks =>
            RunningInEnglish ?
            "Transformed {0} Blocks" :
            "转换了{0}个图块";

        /// <summary>
        /// "撤销超出内部编辑，导致取消"
        /// </summary>
        public static string UndoBeyondInEditProcess =>
            RunningInEnglish ?
            "Undo beyond in edit process, causing edit cancel" :
            "撤销超出内部编辑，导致取消";

        /// <summary>
        /// "唯一图块（储存后生效）"
        /// </summary>
        public static string UniqueApplyAfterSave =>
            RunningInEnglish ?
            "Unique (apply after save)" :
            "唯一图块（储存后生效）";

        /// <summary>
        /// "取消当前图块和其他图块的关联，储存后生效"
        /// </summary>
        public static string UniqueThisBlockApplyAfterSave =>
            RunningInEnglish ?
            "Unique this block, apply after save" :
            "取消当前图块和其他图块的关联，储存后生效";

        /// <summary>
        /// "唯一图块"
        /// </summary>
        public static string Unique =>
            RunningInEnglish ?
            "Unique" :
            "唯一图块";
        /// <summary>
        /// "对齐工作平面"
        /// </summary>
        public static string AlignCplaneOn =>
            RunningInEnglish ?
            "Align CPlane On" :
            "对齐工作平面";
        /// <summary>
        /// "工作平面不变
        /// </summary>
        public static string AlignCplaneOff =>
            RunningInEnglish ?
            "Align CPlane Off" :
            "工作平面不变";
        /// <summary>
        /// "用平面"
        /// </summary>
        public static string UsePlane =>
            RunningInEnglish ?
            "UsePlane" :
            "用平面";

        /// <summary>
        /// "用点"
        /// </summary>
        public static string UsePoint =>
            RunningInEnglish ?
            "UsePoint" :
            "用点";

        /// <summary>
        /// "版本"
        /// </summary>
        public static string Version =>
            RunningInEnglish ?
            "Version" :
            "版本";

        /// <summary>
        /// "警告"
        /// </summary>
        public static string Warning =>
            RunningInEnglish ?
            "Warning" :
            "警告";

        /// <summary>
        /// "世界XY平面"
        /// </summary>
        public static string WorldXY =>
            RunningInEnglish ?
            "WorldXY" :
            "世界XY平面";

        /// <summary>
        /// "世界YZ平面"
        /// </summary>
        public static string WorldYZ =>
            RunningInEnglish ?
            "WorldYZ" :
            "世界YZ平面";

        /// <summary>
        /// "世界ZX平面"
        /// </summary>
        public static string WorldZX =>
            RunningInEnglish ?
            "WorldZX" :
            "世界ZX平面";


        /// <summary>
        /// "BlockEditNew 使用统计说明"
        /// </summary>
        public static string UsageNoticeTitle =>
            RunningInEnglish ?
            "BlockEditNew - Usage Statistics Notice" :
            "BlockEditNew - 使用统计说明";

        /// <summary>
        /// "同意并继续"
        /// </summary>
        public static string UsageNoticeAgree =>
            RunningInEnglish ?
            "Agree and Continue" :
            "同意并继续";

        /// <summary>
        /// "不同意，仅本地使用"
        /// </summary>
        public static string UsageNoticeDecline =>
            RunningInEnglish ?
            "Decline, Local Use Only" :
            "不同意，仅本地使用";

        /// <summary>
        /// "关闭授权窗口即视为同意"
        /// </summary>
        public static string UsageNoticeCloseTitle =>
            RunningInEnglish ?
            "Closing Means Consent" :
            "关闭授权窗口即视为同意";

        /// <summary>
        /// "关闭授权窗口将视为你同意启用使用统计与版本检查。"
        /// </summary>
        public static string UsageNoticeCloseMessage =>
            RunningInEnglish ?
            "Closing the consent window will be treated as your consent to enable usage statistics and version checks.\n\nIf you do not agree, click Cancel to return to the consent window and choose Decline, Local Use Only." :
            "关闭授权窗口将视为你同意启用使用统计与版本检查。\n\n如果你不同意，请点击「取消」返回授权窗口，然后选择「不同意，仅本地使用」。";

        /// <summary>
        /// "同意并关闭"
        /// </summary>
        public static string UsageNoticeCloseAgree =>
            RunningInEnglish ?
            "Agree and Close" :
            "同意并关闭";

        /// <summary>
        /// "取消"
        /// </summary>
        public static string UsageNoticeCloseCancel =>
            RunningInEnglish ?
            "Cancel" :
            "取消";

        #endregion

    }
}
