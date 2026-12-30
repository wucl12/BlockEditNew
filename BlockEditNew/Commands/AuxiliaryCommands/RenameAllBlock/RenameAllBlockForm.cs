/*
 * 文件：BlockEditNew/Commands/AuxiliaryCommands/RenameAllBlock/RenameAllBlockForm.cs
 * 职责：批量重命名图块的 Eto 无模态窗口：收集查找/替换串与选项、预览改名结果，并把确认后的清单交给执行命令。
 * 全局位置：由 RenameAllBlockCommand 打开；点“预览”只计算并刷新三列文本框，点“替换”先 Preview 再把结果交给隐藏命令 PerformBlockRenameCommand。
 * 关键概念：窗口持有打开时的 RhinoDoc；查找/替换既可做普通字符串替换，也可启用 BlockNamePattern 模式匹配；isEn 决定全部文案。
 * 注意事项：事件都在 UI 线程；doc 在窗口存续期内可能已被关闭；isEn 在构造时固化，切换语言需重开窗口。
 */
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using BlockEditNew.Helper;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace BlockEditNew.Commands.AuxiliaryCommands.RenameAllBlock
{
    /// <summary>
    /// “批量重命名图块”的主界面，负责输入、预览与把重命名清单转交给命令，本身不直接修改文档。
    /// 所有控件都在 <see cref="InitializeComponents"/> 里用代码搭建（Eto.Forms，没有 .xaml）。
    /// </summary>
    /// <remarks>
    /// 窗口以 Show() 无模态显示；关闭时只置 <see cref="IsClosed"/>，不反注册事件、不做 Dispose 清理。
    /// 预览与替换共用 <see cref="Preview"/> 计算，因此“替换”不会执行用户没看到的结果。
    /// </remarks>
    class RenameAllBlockForm : Form
    {
        /// <summary>是否英文界面；构造时固化，用于全部按钮与提示文案。</summary>
        readonly bool isEn = Localize.RunningInEnglish;
        /// <summary>统一换行符；预览三列与多行提示都靠它拼接并在视觉上对齐。</summary>
        readonly static string NewLine = Environment.NewLine;
        /// <summary>窗口打开时捕获的文档引用；取候选定义名与触发命令都基于它，文档关闭后即失效。</summary>
        readonly RhinoDoc doc;
        /// <summary>记录目标文档、搭建界面，并把鼠标事件接到窗口自身以实现整窗拖动。</summary>
        public RenameAllBlockForm(RhinoDoc doc)
        {
            this.doc = doc;
            InitializeComponents();
            MouseDown += OnMouseDown;
            MouseUp += OnMouseUp;
            MouseMove += OnMouseMove;
        }
        /// <summary>标记窗口已关闭，让 RenameAllBlockCommand 下次执行时重建窗口；此处不做其它清理。</summary>
        protected override void OnClosing(CancelEventArgs e)
        {
            IsClosed = true;
            base.OnClosing(e);
        }
        /// <summary>窗口是否已关闭；RenameAllBlockCommand 用它决定复用还是新建。</summary>
        public bool IsClosed { get; private set; } = false;
        /// <summary>“替换”按钮：点击即直接执行替换、不做二次确认；先用 <see cref="Preview"/> 重新计算清单，确认非空且 Rhino 当前不在其它命令中，再把清单交给隐藏命令执行。</summary>
        /// <remarks>
        /// 副作用：写入 <c>PerformBlockRenameCommand.Instance.Results</c> 并触发 RhinoApp.ExecuteCommand，真正改文档的是该命令。
        /// 在命令运行中直接改名会让 Rhino 报错，因此用 Command.InCommand() 先行拦截并提示。
        /// 任何异常都兜住并弹出带作者邮箱的错误框，不向调用者抛出。
        /// </remarks>
        void OnReplaceButtonClicked(object sender, EventArgs e)
        {
            try
            {
                Preview(out BlockRenameResult[] res); 
                if (res.Length == 0) return;
                if (Rhino.Commands.Command.InCommand())
                {
                    MessageBox.Show(isEn ? "Cannot rename blocks while in a command" : "当前Rhino正在运行其他命令，无法重命名图块");
                    return;
                }
                PerformBlockRenameCommand.Instance.Results = res;
                RhinoApp.ExecuteCommand(doc, PerformBlockRenameCommand.Instance.EnglishName);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Rename All Block has encountered an error.{NewLine}{ex}{NewLine}Please contact author: wucl12@foxmail.com");
                return;
            }
            
        }
        /// <summary>“预览”按钮：只“先寻找”并刷新三列结果，不修改文档；异常同样用错误框兜住。</summary>
        void OnPreviewButtonClicked(object sender, EventArgs e)
        {
            try
            {
                Preview(out _);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Rename All Block has encountered an error.{NewLine}{ex}{NewLine}Please contact author: wucl12@foxmail.com");
            }
        }
        /// <summary>
        /// 核心计算：取候选图块名（全部未删除定义或仅选中实例引用的定义），按“普通字符串替换”或“BlockNamePattern 模式匹配”逐个生成新名，
        /// 对比出新旧差异，写入左（旧名）/中（箭头）/右（新名）三列文本框，并通过 out 返回重命名清单。
        /// </summary>
        /// <remarks>
        /// 副作用：读取 UI 控件状态、可能弹出错误/提示框、覆盖 contentTextBox_Left/Right/Spliter 的内容。
        /// 任一名生成失败会弹框并中断后续处理（保留已生成的部分结果）；没有可改动项时写提示并清空右列。
        /// 左/右/箭头三列的换行数被刻意对齐（信息行后会补一个空行），改动字符串拼接会破坏列对齐。
        /// </remarks>
        void Preview(out BlockRenameResult[] replaces)
        {
            replaces = Array.Empty<BlockRenameResult>();
            if (!CheckValid()) return;

            string find = findTextBox.Text;
            string replace = replaceTextBox.Text;
            bool usePattern = usePatternsCheckBox.Checked ?? false;

            BlockNamePattern pattern = null;
            if (usePattern && (!BlockNamePattern.CreatePattern(find, replace, isEn, out pattern, out string error)))
            {
                MessageBox.Show(error);
                return;
            }
            bool selectedOnly = selectOnlyCheckBox.Checked ?? false;
            string[] allBlockNames = GetAllBlockName(selectedOnly);
            string[] newBlockNames = allBlockNames.ToArray();
            if (allBlockNames.Length == 0)
            {
                if(selectedOnly)
                    MessageBox.Show(isEn ? "No Blocks selected" : "没有Block被选中");
                else 
                    MessageBox.Show(isEn ? "No Blocks in RhinoDoc" : "Rhino文件中没有Block");
                return;
            }

            for (int i = 0; i < newBlockNames.Length; i++)
            {
                if (usePattern)
                {
                    if (!TryReplaceWithPattern(pattern, newBlockNames, i, out string error1))
                    {
                        MessageBox.Show(isEn ? $"Cannot rename block '{newBlockNames[i]}'{Environment.NewLine}{error1}" : $"无法重命名图块 '{newBlockNames[i]}'{Environment.NewLine}{error1}");
                        break;
                    }
                }
                else
                {
                    string name = newBlockNames[i];
                    string newName = name.Replace(find, replace);
                    newBlockNames[i] = newName;
                }
            }
            List<BlockRenameResult> res = new List<BlockRenameResult>();
            for (int i = 0; i < allBlockNames.Length; i++)
            {
                if (allBlockNames[i] != newBlockNames[i])
                    res.Add(new BlockRenameResult(allBlockNames[i], newBlockNames[i]));
            }
            replaces = res.ToArray();


            if (replaces.Length == 0)
            {
                if(selectedOnly) contentTextBox_Left.Text = isEn ? $"No block to rename.{NewLine}Selected Blocks = {allBlockNames.Length}" : $"没有需要重命名的图块。{NewLine}选中图块数：{allBlockNames.Length}";
                else contentTextBox_Left.Text = isEn ? $"No block to rename.{NewLine}All Blocks = {allBlockNames.Length}" : $"没有需要重命名的图块。{NewLine}总图块数：{allBlockNames.Length}";

                contentTextBox_Right.Text = "";
                contentTextBox_Spliter.Text = "";

                return;
            }

            List<string> fromBlocks = res.Select(x => x.From).ToList();
            if (selectedOnly) fromBlocks.Insert(0, isEn ? $"Selected Blocks Count: {allBlockNames.Length}{NewLine}" : $"选中图块数：{allBlockNames.Length}{NewLine}");
            else fromBlocks.Insert(0, isEn ? $"All Blocks Count: {allBlockNames.Length}{NewLine}" : $"总图块数：{allBlockNames.Length}{NewLine}");
            contentTextBox_Left.Text = string.Join(NewLine, fromBlocks);
            List<string> toBlocks = res.Select(x=>x.To).ToList();
            toBlocks.Insert(0, isEn ? $"Rename {res.Count} blocks:{NewLine}" : $"重命名 {res.Count} 个图块:{NewLine}");
            contentTextBox_Right.Text = string.Join(NewLine, toBlocks);
            contentTextBox_Spliter.Text = NewLine + NewLine + string.Join(NewLine, res.Select(x => "→"));
        }

        /// <summary>对 allNames[index] 做一次模式匹配并替换，成功时原地写回 allNames[index]。</summary>
        /// <remarks>
        /// 匹配失败视为“跳过”，返回 true 而不报错；只有替换失败或重名才返回 false 并写 error。
        /// 重名检查只在传入的 allNames（候选集合）内进行，selectedOnly 时不会与未选中的图块名比对。
        /// </remarks>
        bool TryReplaceWithPattern(BlockNamePattern pattern, string[] allNames, int index, out string error)
        {
            if (!pattern.TryMatch(allNames[index], isEn, out error, out MatchResult result))
            {
                return true;
            }

            bool re = pattern.TryReplace(result, isEn, out string replaceText, out error);
            if (!re) return false;

            if (allNames.Contains(replaceText))
            {
                error = isEn ? $"New block name '{replaceText}' is duplicated with existed or replaced" : $"待替换的新名字 '{replaceText}' 和已经替换/旧的图块名字重复";
                return false;
            }
            allNames[index] = replaceText;
            return true;
        }

        /// <summary>取得候选图块定义名：selectedOnly 时取选中实例所引用定义的去重名字，否则取文档全部未删除的实例定义。</summary>
        string[] GetAllBlockName(bool selectedOnly)
        {
            
            if(selectedOnly)
            {
                HashSet<string> res = new HashSet<string>();
                foreach (var obj in doc.Objects.GetSelectedObjects(false,false))
                {
                    if (obj is Rhino.DocObjects.InstanceObject instance)
                    {
                        res.Add(instance.InstanceDefinition.Name);
                    }
                }
                return res.ToArray();
            }
            return doc.InstanceDefinitions.GetList(true).Select(x => x.Name).ToArray();
        }


        /// <summary>最小输入校验：查找框不能为空白；不通过时弹框提示并返回 false。</summary>
        /// <remarks>只校验查找串，替换串允许为空（普通替换下等价于删除匹配到的文本）。</remarks>
        bool CheckValid()
        {
            if (string.IsNullOrWhiteSpace(findTextBox.Text))
            {
                MessageBox.Show(isEn ? "Find text box must not be empty" : "查找输入框不能为空");
                return false;
            }
            return true;
        }


        /// <summary>按下鼠标时的窗口坐标（X 为 -1 表示当前没有拖动）；配合 MouseMove/MouseUp 实现整窗拖动。</summary>
        PointF clickLocation = new PointF(-1, -1);

        /// <summary>记录拖动起点；起点 X 大于 -1 才视为正在拖动。</summary>
        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            clickLocation = e.Location;
        }
        /// <summary>结束拖动：再跟一次位置并清空起点，避免松手瞬间窗口跳动。</summary>
        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (clickLocation.X > -1)
            {
                MoveWindowKeepLocation(e.Location);
                clickLocation = new Point(-1, -1);
            }
        }
        /// <summary>拖动过程中持续把窗口平移到新位置。</summary>
        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (clickLocation.X > -1)
            {
                MoveWindowKeepLocation(e.Location);
            }
        }
        /// <summary>按鼠标位移量平移窗口；用现有 Location 累加偏移，而不是把窗口吸附到鼠标下方。</summary>
        void MoveWindowKeepLocation(PointF newLocation)
        {
            int xOffset = (int)(newLocation.X - clickLocation.X);
            int yOffset = (int)(newLocation.Y - clickLocation.Y);
            if (Math.Abs(xOffset) > 0 || Math.Abs(yOffset) > 0)
            {
                Point location = Location;
                location.X += xOffset;
                location.Y += yOffset;
                Location = location;
            }
        }

        // 预览区三列：左=旧名，中=纯箭头列（仅用于视觉对齐），右=新名；均为只读 TextBox。
        TextBox contentTextBox_Spliter;
        TextBox contentTextBox_Left;
        TextBox contentTextBox_Right;
        // 输入与选项：仅处理选中图块、启用模式匹配、查找串、替换串。
        CheckBox selectOnlyCheckBox;
        CheckBox usePatternsCheckBox;
        TextBox findTextBox;
        TextBox replaceTextBox;


        /// <summary>
        /// 以代码方式搭建整个窗口：深色配色与字体、说明文字（普通替换 / 模式匹配两套）、三列预览区、输入控件与预览/替换按钮。
        /// </summary>
        /// <remarks>
        /// 会注册预览/替换按钮的 Click 与“使用模式匹配”的 CheckedChanged，并把窗口定位到 Rhino 主窗口附近、置顶、最小 500x500。
        /// 勾选模式匹配时若高度不足 600 会直接抬高窗口，避免长说明文字被裁切。
        /// 说明文字里内嵌了模式语法示例，修改时必须同步维护中英文两套字符串。
        /// </remarks>
        void InitializeComponents()
        {
            Color backgroundColor = new Color(50f / 255, 50f / 255, 50f / 255);
            Color textColor = new Color(210f / 255, 210f / 255, 210f / 255);
            Color titleColor = new Color(250f / 255, 250f / 255, 250f / 255);
            Color controlColor = new Color(30f / 255, 30f / 255, 30f / 255);

            BackgroundColor = backgroundColor;

            string enFont = "Courier New";
            string cnFont = "SimSun";// "Microsoft YaHei";
            Font font = isEn ? new Font(enFont, 10) : new Font(cnFont, 10);
            Font fontTitle = isEn ? new Font(enFont, 12, FontStyle.Bold) : new Font(cnFont, 12, FontStyle.Bold);
            Font fontSmall = isEn ? new Font(enFont, 8) : new Font(cnFont, 8);
            // 内容行
            Label infoLabel = new Label()
            {
                Text = isEn ? "Rename Blocks" : "批量重命名图块",
                Font = fontTitle,
                BackgroundColor = backgroundColor,
                TextColor = titleColor,
            };



            string instTextPattern = isEn ?
                $"Find Symbols:{NewLine}" +
                $"  '<*>' any character    '<0>' any digit{NewLine}" +
                $"  '< >' any space        '</>' any symbol{NewLine}" +
                $"  '<Z>' any letter or text (excluding digits/symbols/spaces){NewLine}" +
                $"  Combine symbols freely,{NewLine}" +
                $"  e.g. '<0 />' matches space+digit+symbol{NewLine}{NewLine}" +
                $"Replacement Symbols:{NewLine}" +
                $"  Use '<match index>' to keep content from find pattern{NewLine}" +
                $"  e.g. '<2>' keeps the content matched by the 2nd symbol{NewLine}{NewLine}" +
                $"Example:{NewLine}" +
                $"  [ Find  ] 'A<0> T:<Z/> <*>'{NewLine}" +
                $"            (matches: A+digit+space+T:+letter/symbol+space+any){NewLine}" +
                $"  [Replace] 'No <1>, Version <3>, Type <2>'{NewLine}" +
                $"  [Result]{NewLine}" +
                $"            'A15 T:Big_New 001' => 'No 15, Version 001, Type Big_New'{NewLine}" +
                $"            'A08 T:Core test'   => 'No 08, Version test, Type Core'{NewLine}{NewLine}" +
                $"*** Note: Block names cannot contain < or > characters" :

                $"查找符号:{NewLine}" +
                $"    '<*>' 任意字符    '<0>' 任意数字{NewLine}" +
                $"    '< >' 任意空格    '</>' 任意符号{NewLine}" +
                $"    '<Z>' 任意文字(排除数字、符号、空格){NewLine}" +
                $"    以上符号可自由组合，如 '<0 />' 匹配空格+数字+符号{NewLine}{NewLine}" +
                $"替换符号:{NewLine}" +
                $"    使用 '<查找序号>' 保留查找模式中匹配的内容{NewLine}" +
                $"    如 '<2>' 表示保留第2个查找符号匹配的内容{NewLine}{NewLine}" +
                $"示例:{NewLine}" +
                $"    [查找] 'A<0> T:<Z/> <*>'{NewLine}" +
                $"          (匹配：A + 数字 + 空格 + T: + 文字/符号 + 空格 + 任意){NewLine}" +
                $"    [替换] 'No <1>, Version <3>, Type <2>'{NewLine}" +
                $"    [结果]{NewLine}" +
                $"          'A15 T:Big_New 001'  => 'No 15, Version 001, Type Big_New'{NewLine}" +
                $"          'A08 T:核心 测试'    => 'No 08, Version 测试, Type 核心'{NewLine}{NewLine}" +
                $"*** 注意：图块名中不能包含 < > 字符";

            string instTextNormal = isEn ?
                $"Normal Replacement without Pattern Match:{NewLine}" +
                $"  Example:{NewLine}" +
                $"  [ Find  ] 'block_'{NewLine}" +
                $"  [Replace] 'Block_00'{NewLine}{NewLine}" +
                $"  [Results]{NewLine}" +
                $"            'block_2'     => 'Block_002'{NewLine}" +
                $"            'new block_2' => 'new Block_002'{NewLine}" +
                $"            'block_8_2'   => 'Block_008_2'{NewLine}" +
                $"            'block_15'    => 'Block_0015'" :

                $"不使用模式匹配的替换:{NewLine}" +
                $"  示例:{NewLine}" +
                $"  [查找]  'block_'{NewLine}" +
                $"  [替换]  '图块_00'{NewLine}{NewLine}" +
                $"  [结果]{NewLine}" +
                $"         'block_2'     => '图块_002'{NewLine}" +
                $"         'new block_2' => 'new 图块_002'{NewLine}" +
                $"         'block_8_2'   => '图块_008_2'{NewLine}" +
                $"         'block_15'    => '图块_0015'";

            Label instructionLabel = new Label()
            {
                Font = fontSmall,
                Text = instTextNormal,
                TextColor = textColor,
                Wrap = WrapMode.None,
            };

            contentTextBox_Left = new TextBox()
            {
                ReadOnly = true,
                Font = font,
                Text = isEn ?
                    "Click [Preview] to test." :
                    "先点击 [预览] 按钮预览替换结果。",

                BackgroundColor = controlColor,
                TextColor = titleColor,
                ShowBorder = false,
            };
            contentTextBox_Right = new TextBox()
            {
                ReadOnly = true,
                Font = font,
                BackgroundColor = controlColor,
                TextColor = titleColor,
                ShowBorder = false,
            };
            contentTextBox_Spliter = new TextBox()
            {
                ReadOnly = true,
                Font = font,
                BackgroundColor = controlColor,
                TextColor = titleColor,
                ShowBorder = false,
                Width = 30,
            };
            Scrollable contentScroll = new Scrollable()
            {
                BackgroundColor = controlColor,
                Content = new StackLayout(new StackLayoutItem(contentTextBox_Left, true),new StackLayoutItem(contentTextBox_Spliter,false), new StackLayoutItem(contentTextBox_Right, true))
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 0,
                },
            };
            StackLayout content = new StackLayout(infoLabel, new StackLayoutItem(instructionLabel, false), new StackLayoutItem(contentScroll, true))
            {
                Orientation = Orientation.Vertical,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Spacing = 10,
            };
            usePatternsCheckBox = new CheckBox()
            {
                Checked = false,
                Text = isEn ? "Use Pattern Match" : "使用模式匹配",
                Font = fontTitle,
                TextColor = textColor,
            };
            usePatternsCheckBox.CheckedChanged += (o, e) => {
                bool usePattern = (usePatternsCheckBox.Checked ?? false);
                instructionLabel.Text = usePattern ? instTextPattern : instTextNormal;
                if (usePattern && Height < 600) Height = 600;
            };

            selectOnlyCheckBox = new CheckBox()
            {
                Font = fontTitle,
                TextColor = textColor,
                Text = isEn ? "Selected Blocks Only" : "仅选中的图块",
            };

            findTextBox = new TextBox()
            {
                PlaceholderText = isEn ? "Find ..." : "查找 ...",
                Font = font,
                TextColor = titleColor,
                BackgroundColor = controlColor,
            };

            replaceTextBox = new TextBox()
            {
                PlaceholderText = isEn ? "Replace ..." : "替换 ...",
                Font = font,
                TextColor = titleColor,
                BackgroundColor = controlColor,
            };
            StackLayout optionLine = new StackLayout(usePatternsCheckBox, new StackLayoutItem(selectOnlyCheckBox, true) { HorizontalAlignment = HorizontalAlignment.Right })
            {
                Orientation = Orientation.Horizontal,
                VerticalContentAlignment = VerticalAlignment.Center,
                //Padding = new Padding(10),
                Spacing = 50,
                //HorizontalContentAlignment = HorizontalAlignment.Left
            };


            // 按钮行

            Button previewButton = new Button()
            {
                Text = isEn ? "Preview" : "预览",
                Size = new Size(100, 40),
                Font = fontTitle,
                TextColor = textColor,
                BackgroundColor = controlColor,
            };
            previewButton.Click += OnPreviewButtonClicked;

            Button saveButton = new Button()
            {
                Text = isEn ? "Replace" : "替换",
                Size = new Size(100, 40),
                Font = fontTitle,
                TextColor = textColor,
                BackgroundColor = controlColor,
            };
            saveButton.Click += OnReplaceButtonClicked;
            var buttonRow = new TableLayout
            {
                Spacing = new Size(10, 0),
                Rows = { new TableRow() }

            };
            buttonRow.Rows[0].Cells.Add(new TableCell(previewButton));
            buttonRow.Rows[0].Cells.Add(new TableCell(null, true));
            buttonRow.Rows[0].Cells.Add(new TableCell(saveButton));

            // 主布局
            var main = new DynamicLayout()
            {
                Padding = new Padding(10),
                Spacing = new Size(5, 10)
            };
            main.Add(content, true, true);
            main.Add(findTextBox);
            main.Add(replaceTextBox);
            main.Add(optionLine);
            main.Add(buttonRow);

            Content = main;
            MinimumSize = new Size(500, 500);
            WindowStyle = WindowStyle.Default;
            var mainWindow = Rhino.UI.RhinoEtoApp.MainWindow;
            Location = mainWindow.Location + new Point(mainWindow.Width / 2 - 200, mainWindow.Height / 2 - 200);
            Topmost = true;
        }
    }
}
