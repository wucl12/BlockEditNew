/*
 * 文件：BlockEditNew/Commands/OrangePetals/GHLoadManagerForm.cs
 * 职责：Eto.Forms 窗口及其 PlugginInfo 模型，列出所有 Grasshopper 的 .gha 插件并让用户勾选启用/禁用。
 * 全局位置：只由 GHLoadManager 命令 new 出来并 Show()；与 BlockEditNew 的编辑事务完全无关，但会读 Grasshopper 程序集与文件系统。
 * 关键概念：禁用某个 .gha 不是删文件，而是在其旁边写同名 .no6 / .no8 标记文件；LoadGHA 表示不存在标记；勾选状态以文件路径（Location）为 Key，跨名称稳定。
 * 注意事项：磁盘副作用（创建/删除 .no6/.no8）；改完后若 Grasshopper 已在运行会询问是否卸载重载；扫描目录来自 Grasshopper.Folders.AssemblyFolders 与 Folders.CustomAssemblyFolders，并跳过 C:\Program Files\Rhino 下的内置插件。
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;
using Grasshopper;
using Grasshopper.Kernel;
using Rhino;


namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// Grasshopper 插件管理窗口：以 CheckBoxList 列出扫描到的 .gha，勾选表示允许加载。
    /// 保存时对每个条目调用 PlugginInfo.SetBakState 落地文件改动，并在 GH 运行时询问是否卸载重载。
    /// </summary>
    /// <remarks>窗口无边框可拖动：通过 MouseDown/Move/Up 自行实现窗口移动，所以点击控件也可能拖动窗口。</remarks>
    class GHLoadManagerForm : Form
    {
        /// <summary>显示 .gha 列表的勾选控件，Key 存文件路径、Tag 存对应 PlugginInfo。</summary>
        private CheckBoxList checkedListBox;
        /// <summary>构造时一次性扫描得到的 .gha 条目快照，窗口生命周期内不再刷新。</summary>
        readonly PlugginInfo[] plugginInfos;
        /// <summary>
        /// 构造窗口：先扫描全部 .gha 得到 plugginInfos，再搭建 Eto 界面，最后挂上用于拖动窗口的鼠标事件。
        /// </summary>
        public GHLoadManagerForm()
        {
            plugginInfos = PlugginInfo.GetPlugginInfos();
            InitializeComponent();

            MouseDown += OnMouseDown;
            MouseUp += OnMouseUp;
            MouseMove += OnMouseMove;
        }

        /// <summary>拖动起点的鼠标位置，X 为 -1 表示当前没有正在进行的拖动。</summary>
        PointF clickLocation = new PointF(-1, -1);

        /// <summary>鼠标按下：记录起点位置，进入可拖动状态。</summary>
        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            clickLocation = e.Location;
        }
        /// <summary>鼠标抬起：若正处于拖动状态则先同步一次窗口位置，再清空拖动状态。</summary>
        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (clickLocation.X > -1)
            {
                MoveWindowKeepLocation(e.Location);
                clickLocation = new Point(-1, -1);
            }
        }
        /// <summary>鼠标移动：处于拖动状态时按位移实时移动窗口，实现无边框拖动。</summary>
        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (clickLocation.X > -1)
            {
                MoveWindowKeepLocation(e.Location);
            }
        }
        /// <summary>
        /// 依据当前鼠标位置与拖动起点的差值平移窗口；位移为 0 时不做任何操作，避免无谓的重排。
        /// </summary>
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
        /// <summary>
        /// 保存按钮：把勾选集合转成路径集合，对每个 PlugginInfo 调用 SetBakState（写/删 .no6、.no8 标记），
        /// 统计实际发生改动的条目数并提示；若 Grasshopper 已打开，再询问是否卸载插件以便重载。最后关闭窗口。
        /// </summary>
        /// <remarks>副作用：文件系统写/删标记文件；可能触发 Grasshopper 卸载。</remarks>
        private void SaveButton_Click(object sender, EventArgs e)
        {
            int changed = 0;
            HashSet<string> selectedKeys = checkedListBox.SelectedKeys.ToHashSet();
            foreach (var info in plugginInfos)
            {
                bool shouldLoad = selectedKeys.Contains(info.Location);
                if (info.SetBakState(shouldLoad)) changed++;
            }

            if (changed > 0)
            {
                string ff = changed > 1 ? "files" : "file";
                if (!(Instances.ActiveCanvas is null))
                {
                    if (MessageBox.Show($"{changed} gha {ff} modified." + "\r\nGrasshopper is open, do you want to close it and reload all plugin? Opened file will not be saved.", "Warning", MessageBoxButtons.OKCancel) == DialogResult.Ok)
                        Grasshopper.Plugin.Commands.Run_GrasshopperUnloadPlugin();
                }
                else MessageBox.Show($"{changed} gha {ff} modified.");
            }
            Close();
        }
        /// <summary>
        /// 纯代码方式搭建界面：标题、尺寸、勾选列表、滚动容器与保存/取消按钮，并把窗口初始定位到 Rhino 主窗口附近。
        /// 由构造函数在扫描完 plugginInfos 之后调用。
        /// </summary>
        private void InitializeComponent()
        {
            Title = "Grasshopper Plugin Manager";
            Size = new Size(400, 800);


            checkedListBox = new CheckBoxList
            {
                Orientation = Orientation.Vertical,
                ItemToolTipBinding = new DelegateBinding<ListItem, string>(
                    delegate (ListItem item)
                    {
                        return item.Key;
                    })
            };

            foreach (PlugginInfo info in plugginInfos)
            {
                checkedListBox.Items.Add(new ListItem()
                {
                    Text = info.Name,
                    Key = info.Location,
                    Tag = info,
                });
            }
            checkedListBox.SelectedKeys = plugginInfos.Where(x => x.LoadGHA).Select(x => x.Location);

            Scrollable scrollable = new Scrollable
            {
                Content = checkedListBox,
            };
            Button saveButton = new Button
            {
                Text = "Save",
            };
            saveButton.Click += SaveButton_Click;
            Button cancelButton = new Button
            {
                Text = "Cancel",
            };
            cancelButton.Click += (s, e) => Close();

            StackLayout buttonWrap = new StackLayout(new StackLayoutItem(saveButton, true), new StackLayoutItem(cancelButton, true))
            {
                Orientation = Orientation.Horizontal,
                Spacing = 50,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };

            var main = new StackLayout(new StackLayoutItem(scrollable, true), buttonWrap)
            {
                Spacing = 20,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            Content = main;
            var mainWindow = Rhino.UI.RhinoEtoApp.MainWindow;
            Location = mainWindow.Location + new Point(200, 200);
            Topmost = true;
        }


    }
    /// <summary>
    /// 描述一个 Grasshopper .gha 插件的模型：名称、完整路径以及是否允许加载。
    /// 启用/禁用通过在同目录创建同名 .no6 / .no8 标记文件实现，本类负责读写这些标记。
    /// </summary>
    class PlugginInfo
    {
        /// <summary>显示用名称（文件名去扩展名；被禁用时带 " (Disabled)" 后缀）。</summary>
        public string Name { get; private set; }
        /// <summary>.gha 的完整路径，同时作为勾选控件的唯一 Key。</summary>
        public string Location { get; private set; }
        /// <summary>是否允许加载；构造时由是否存在 .no6/.no8 标记推导。</summary>
        public bool LoadGHA { get; private set; }
        /// <summary>写入 .no6 标记文件的说明文本，提示它用于在 Rhino 6/7 上阻止同名 GHA 加载。</summary>
        string no6text => $"This file prevents the GHA file of the same name \"{Name}\" from being loaded into Grasshopper 1.0 on Rhino 6 & Rhino 7";
        /// <summary>写入 .no8 标记文件的说明文本，提示它用于在 Rhino 8+ 上阻止同名 GHA 加载。</summary>
        string no8text => $"This file prevents the GHA file of the same name \"{Name}\" from being loaded into Grasshopper on Rhino 8+";
        /// <summary>.no6 标记扩展名（Rhino 6/7 侧禁用约定）。</summary>
        const string no6extension = ".no6";
        /// <summary>.no8 标记扩展名（Rhino 8+ 侧禁用约定）。</summary>
        const string no8extension = ".no8";
        /// <summary>
        /// 把该插件的加载状态落到磁盘：loadGHA 为 true 时删除 .no6/.no8 标记；为 false 时创建两个标记文件。
        /// 返回是否真的发生了改动，供窗口统计。文件不存在或 IO 异常时返回 false 并输出错误。
        /// </summary>
        /// <remarks>副作用：文件系统写/删；异常被吞掉，不向上抛出。</remarks>
        public bool SetBakState(bool loadGHA)
        {
            try
            {
                if (!File.Exists(Location)) return false;
                string no6path = Path.ChangeExtension(Location, no6extension);
                string no8path = Path.ChangeExtension(Location, no8extension);
                bool changed = false;
                if (loadGHA)
                {
                    if (File.Exists(no6path))
                    {
                        File.Delete(no6path);
                        changed = true;
                    }
                    if (File.Exists(no8path))
                    {
                        File.Delete(no8path);
                        changed = true;
                    }
                }
                else
                {
                    if (!File.Exists(no6path))
                    {
                        File.WriteAllText(no6path, no6text);
                        changed = true;
                    }
                    if (!File.Exists(no8path))
                    {
                        File.WriteAllText(no8path, no8text);
                        changed = true;
                    }
                }
                return changed;
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"Cannot set gha {Name} state \"{(loadGHA ? "Load" : "Unload")}\"\n  {ex}");
                return false;
            }
        }
        /// <summary>线性查找指定路径是否已在结果集中，用于扫描时去重。</summary>
        static bool Contains(IEnumerable<PlugginInfo> infos, string location)
        {
            foreach (PlugginInfo info in infos) if (info.Location == location) return true;
            return false;
        }
        /// <summary>
        /// 扫描 Grasshopper 的程序集目录以及自定义程序集目录，收集所有 .gha（排除 Path.GetExtension 不为 ".gha" 的项）并构造 PlugginInfo。
        /// Grasshopper 自身目录下以 C:\Program Files\Rhino 开头的内置插件被跳过；同名/同路径只保留一个；存在禁用标记的条目名称追加 " (Disabled)"。
        /// </summary>
        /// <remarks>只读文件系统判断标记是否存在，不修改任何文件。</remarks>
        public static PlugginInfo[] GetPlugginInfos()
        {
            List<PlugginInfo> infos = new List<PlugginInfo>();
            List<string> folderPaths = Folders.CustomAssemblyFolders.ToList();
            foreach (GH_AssemblyFolderInfo info in Grasshopper.Folders.AssemblyFolders)
            {
                folderPaths.Remove(info.Folder);
                if (info.Folder.StartsWith(@"C:\Program Files\Rhino")) continue;
                foreach (string filePath in Directory.GetFiles(info.Folder, "*.gha", info.SearchOption).Where(x => Path.GetExtension(x) == ".gha"))
                {
                    if (Contains(infos, filePath)) continue;
                    string no6path = Path.ChangeExtension(filePath, no6extension);
                    string no8path = Path.ChangeExtension(filePath, no8extension);
                    bool hasNo6_8 = File.Exists(no6path) || File.Exists(no8path);
                    string suffix = "";
                    if (hasNo6_8) suffix = " (Disabled)";
                    infos.Add(new PlugginInfo()
                    {
                        Name = Path.GetFileNameWithoutExtension(filePath) + suffix,
                        Location = filePath,
                        LoadGHA = !hasNo6_8,
                    });
                }
            }
            foreach (string folderPath in folderPaths)
            {
                if (!Directory.Exists(folderPath)) continue;
                foreach (string filePath in Directory.GetFiles(folderPath, "*.gha", SearchOption.AllDirectories).Where(x => Path.GetExtension(x) == ".gha"))
                {
                    if (Contains(infos, filePath)) continue;
                    string no6path = Path.ChangeExtension(filePath, no6extension);
                    bool hasNo6 = File.Exists(no6path);
                    string suffix = "";
                    if (hasNo6) suffix = " (Disabled)";
                    infos.Add(new PlugginInfo()
                    {
                        Name = Path.GetFileNameWithoutExtension(filePath) + suffix,
                        Location = filePath,
                        LoadGHA = !hasNo6,
                    });
                }
            }
            return infos.ToArray();
        }
    }

}
