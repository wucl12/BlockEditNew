/*
 * 文件：BlockEditNew/Helper/CommandSetting.cs
 * 职责：把“一组命令行选项 + 实时预览 + 记住上次取值”封装成可复用的 CommandSetting，命令只需声明选项并调用 LoopSetting。
 * 全局位置：各类命令 RunCommand 的开头（Commands/OrangePetals 的 AlignGrid/MeshPipe/CurveToColumns 等、Commands/AuxiliaryCommands 的 BlockReset/LayerToBlock、以及编辑态的 OriginHelper_Block.GetChangeOriginTransform）都用它收集参数；内部驱动 PreviewSolidWires 这个 DisplayConduit 做预览。
 * 关键概念：OptionOrder（选项定义 + 当前结果 + 本轮索引）、CommandSettingType、CommandChangedEvent（选项一变就重画预览）、retrievePrevious（沿用并回写 command.Settings 记住的上次值）。
 * 注意事项：选项名在 OptionOrder.Name 里会被去掉空格；LoopSetting 每轮都 ClearCommandOptions 重注册，所以 SettingIndex 只在一轮内有效；预览 conduit 由本类 Enable/Clear，Dispose 时释放底层 Option 对象。
 */
using System;
using System.Collections.Generic;
using BlockEditNew.Commands.OrangePetals;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Helper
{
    /// <summary>
    /// 命令行选项面板封装：集中注册 double/int/bool 选项、循环取值，并把结果缓存到 OptionOrder 里供命令后续读取。
    /// 典型用法是 AddXxx(...)* → (可选)订阅 CommandChangedEvent 做预览 → LoopSetting() → GetXxx(name) 取结果。
    /// </summary>
    class CommandSetting : IDisposable
    {
        /// <summary>
        /// 初始化一次命令行交互：创建底层 GetOption、设置提示语与“可否直接回车结束”，并按 retrievePrevious 决定是否沿用上次记住的选项值。
        /// </summary>
        /// <param name="dc">命令所在文档；构造时会先 Redraw。</param>
        /// <param name="commandPrompt">命令行提示语。</param>
        /// <param name="thisCommand">命令实例；非 null 且 retrievePrevious 时用于读写 Rhino 记住的上次选项值，编辑态内部调用可传 null。</param>
        /// <param name="acceptNothing">是否允许直接回车结束（GetOption.AcceptNothing）。</param>
        /// <param name="retrievePrevious">是否沿用并回写 command.Settings 里的上次取值。</param>
        /// <remarks>副作用：立即重绘文档视图。</remarks>
        public CommandSetting(RhinoDoc dc, string commandPrompt, Command thisCommand = null, bool acceptNothing = true, bool retrievePrevious = true)
        {
            doc = dc;
            doc.Views.Redraw();
            command = thisCommand;
            gp = new GetOption();
            gp.SetCommandPrompt(commandPrompt);
            gp.AcceptNothing(acceptNothing);
            this.retrievePrevious = retrievePrevious;
        }
        /// <summary>所属命令实例；用于读写 Rhino 记忆的选项默认值，可为 null。</summary>
        readonly Command command;
        /// <summary>底层 Rhino GetOption，整个交互期间只创建一个。</summary>
        readonly GetOption gp;
        /// <summary>发起交互的文档，仅用于 Redraw 刷新预览。</summary>
        readonly RhinoDoc doc;
        /// <summary>是否从 command.Settings 读取上次值，并在 LoopSetting 结束时写回。</summary>
        readonly bool retrievePrevious;
        /// <summary>已登记的选项定义与结果，按 AddXxx 调用顺序保存；LoopSetting 依此顺序注册到命令行。</summary>
        readonly List<OptionOrder> orders = new List<OptionOrder>();

        /// <summary>
        /// 任一选项被改动时触发，供调用者重建预览几何；参数里的 previewer 是需要先 Clear 再重画的预览 conduit。
        /// </summary>
        public delegate void CommandChangedHandler(RhinoDoc doc, CommandSetting setting, PreviewSolidWires previewer);
        /// <summary>选项变更通知；非 null 时 LoopSetting 会启用预览 conduit，并在每次改动后重画。</summary>
        public event CommandChangedHandler CommandChangedEvent;
        /// <summary>供 CommandChangedEvent 使用的预览绘制通道（DisplayConduit），由本类负责 Enable/Clear/Dispose。</summary>
        readonly PreviewSolidWires previewer = new PreviewSolidWires();

        /// <summary>
        /// 登记一个 double 选项。lowLimit / upperLimit 用 double.NaN 表示“不限制”，据此在 Rhino 的 OptionDouble 各构造重载中选择。
        /// </summary>
        /// <param name="name">选项名；写入 OptionOrder 时会去掉其中的空格。</param>
        /// <param name="initValue">初值；retrievePrevious 时先被 command.Settings 记住的值覆盖。</param>
        /// <param name="lowLimit">下限，NaN 表示不限制。</param>
        /// <param name="upperLimit">上限，NaN 表示不限制。</param>
        /// <remarks>
        /// 上下限都存在时（p==5）会落到 default 分支使用无限制构造，两个边界被静默忽略 —— 后续修订时需留意。
        /// </remarks>
        public void AddDouble(string name, double initValue, double lowLimit = double.NaN, double upperLimit = double.NaN)
        {
            if (command != null && retrievePrevious)
            {
                initValue = command.Settings.GetDouble(name, initValue);
            }
            OptionDouble option;
            int p = 0;
            p += double.IsNaN(lowLimit) ? 0 : 1;
            p += double.IsNaN(upperLimit) ? 0 : 4;
            switch (p)
            {
                case 0:
                    option = new OptionDouble(initValue, lowLimit, upperLimit);
                    break;
                case 1:
                    option = new OptionDouble(initValue, true, lowLimit);
                    break;
                case 4:
                    option = new OptionDouble(initValue, false, upperLimit);
                    break;
                default:
                    option = new OptionDouble(initValue);
                    break;
            }
            orders.Add(new OptionOrder()
            {
                Name = name,
                optionDouble = option,
                Type = CommandSettingType.Double,
                Result = initValue
            });
        }
        /// <summary>登记一个布尔（开关）选项，offValue / onValue 是命令行上显示的两个状态名。</summary>
        /// <param name="name">选项名。</param>
        /// <param name="initValue">初始开关状态，retrievePrevious 时可被记住的上次值覆盖。</param>
        /// <param name="offValue">关闭状态的命令行文字。</param>
        /// <param name="onValue">开启状态的命令行文字。</param>
        public void AddBool(string name, bool initValue, string offValue, string onValue)
        {
            if (command != null && retrievePrevious)
            {
                initValue = command.Settings.GetBool(name, initValue);
            }
            orders.Add(new OptionOrder()
            {
                Name = name,
                optionToggle = new OptionToggle(initValue, offValue, onValue),
                Type = CommandSettingType.Toggle,
                Result = initValue
            });

        }
        /// <summary>登记一个受 [lowLimit, upperLimit] 约束的整数选项；与 AddDouble 不同，这里的边界是必填的。</summary>
        public void AddInteger(string name, int initValue, int lowLimit, int upperLimit)
        {
            if (command != null && retrievePrevious)
            {
                initValue = command.Settings.GetInteger(name, initValue);
            }
            orders.Add(new OptionOrder()
            {
                Name = name,
                optionInteger = new OptionInteger(initValue, lowLimit, upperLimit),
                Type = CommandSettingType.Integer,
                Result = initValue
            });
        }
        /// <summary>
        /// 命令行主循环：先把所有已登记选项注册到 GetOption，再反复 gp.Get()；每次用户改动某个选项就刷新对应的 OptionOrder.Result、清空并重画预览后继续循环，
        /// 直到确认、取消或输入点等其它结果才退出。退出时若 retrievePrevious，把最终值写回 command.Settings 供下次记住。
        /// </summary>
        /// <returns>GetOption.Get 的最终结果；调用者通常用它判断用户是否按了 Cancel。</returns>
        /// <remarks>
        /// 副作用：多次 Redraw，启用/清空 PreviewSolidWires，并把结果写回命令设置；每轮循环都会 ClearCommandOptions 后重新添加，因此 SettingIndex 只在单轮内有效。
        /// </remarks>
        public GetResult LoopSetting()
        {
            if (CommandChangedEvent != null)
            {
                previewer.Enabled = true;
                previewer.Clear();
                CommandChangedEvent.Invoke(doc, this, previewer);
                doc.Views.Redraw();
            }
            GetResult res;
            for (; ; )
            {
                gp.ClearCommandOptions();
                for (int i = 0; i < orders.Count; i++)
                {
                    OptionOrder order = orders[i];
                    switch (order.Type)
                    {
                        case CommandSettingType.Double:
                            {
                                OptionDouble option = order.optionDouble;
                                order.SettingIndex = gp.AddOptionDouble(order.Name, ref option);
                                break;
                            }
                        case CommandSettingType.Integer:
                            {
                                OptionInteger option = order.optionInteger;
                                order.SettingIndex = gp.AddOptionInteger(order.Name, ref option);
                                break;
                            }
                        case CommandSettingType.Toggle:
                            {
                                OptionToggle option = order.optionToggle;
                                order.SettingIndex = gp.AddOptionToggle(order.Name, ref option);
                                break;
                            }
                    }
                }
                res = gp.Get();
                if (res == GetResult.Option)
                {
                    CommandLineOption option = gp.Option();
                    if (option != null)
                    {
                        for (int i = 0; i < orders.Count; i++)
                        {
                            OptionOrder order = orders[i];
                            if (order.SettingIndex == option.Index)
                            {
                                switch (order.Type)
                                {
                                    case CommandSettingType.Double:
                                        {
                                            order.Result = order.optionDouble.CurrentValue;
                                            break;
                                        }
                                    case CommandSettingType.Integer:
                                        {
                                            order.Result = order.optionInteger.CurrentValue;
                                            break;
                                        }
                                    case CommandSettingType.Toggle:
                                        {
                                            order.Result = order.optionToggle.CurrentValue;
                                            break;
                                        }
                                }
                            }
                        }
                        doc.Views.Redraw();
                    }
                    if (CommandChangedEvent != null)
                    {
                        previewer.Clear();
                        CommandChangedEvent.Invoke(doc, this, previewer);
                        doc.Views.Redraw();
                    }
                    continue;
                }
                break;
            }
            if (command != null && retrievePrevious)
            {
                for (int i = 0; i < orders.Count; i++)
                {
                    OptionOrder order = orders[i];
                    switch (order.Type)
                    {
                        case CommandSettingType.Double:
                            {
                                command.Settings.SetDouble(order.Name, (double)order.Result);
                                break;
                            }
                        case CommandSettingType.Integer:
                            {
                                command.Settings.SetInteger(order.Name, (int)order.Result);
                                break;
                            }
                        case CommandSettingType.Toggle:
                            {
                                command.Settings.SetBool(order.Name, (bool)order.Result);
                                break;
                            }
                    }
                }
            }
            if (CommandChangedEvent != null)
            {
                previewer.Clear();
                previewer.Enabled = false;
            }
            return res;
        }
        /// <summary>按名字取回布尔选项的当前结果；名字不存在时返回 false。</summary>
        public bool GetBool(string name)
        {
            foreach (OptionOrder order in orders)
                if (name == order.Name)
                    return (bool)order.Result;
            return false;
        }
        /// <summary>按名字取回 double 结果；名字不存在时返回 -1，而不是抛异常。</summary>
        public double GetDouble(string name)
        {
            foreach (OptionOrder order in orders)
                if (name == order.Name)
                    return (double)order.Result;
            return -1;
        }
        /// <summary>按名字取回 int 结果；名字不存在时返回 -1。</summary>
        public int GetInteger(string name)
        {
            foreach (OptionOrder order in orders)
                if (name == order.Name)
                    return (int)order.Result;
            return -1;
        }
        /// <summary>释放所有底层 OptionDouble/OptionInteger/OptionToggle 与 GetOption，并清空预览 conduit。</summary>
        /// <remarks>命令通常用 GetOption 模式让 GC 处理；MeshPipe 用 using 保证及时释放。</remarks>
        public void Dispose()
        {
            for (int i = 0; i < orders.Count; i++)
            {
                OptionOrder order = orders[i];
                switch (order.Type)
                {
                    case CommandSettingType.Double:
                        {
                            order.optionDouble.Dispose();
                            break;
                        }
                    case CommandSettingType.Integer:
                        {
                            order.optionInteger.Dispose();
                            break;
                        }
                    case CommandSettingType.Toggle:
                        {
                            order.optionToggle.Dispose();
                            break;
                        }
                }
            }
            gp.Dispose();
            previewer.Clear();
        }
    }
    /// <summary>
    /// 一条命令行选项的运行时记录：既持有 Rhino 的 OptionDouble/OptionToggle/OptionInteger，也保存当前结果与它在最近一轮 GetOption 中的索引，
    /// 让 CommandSetting 把“注册 → 取值 → 回读”串起来。
    /// </summary>
    class OptionOrder
    {
        /// <summary>Name 的后备字段，保存去掉空格后的选项名。</summary>
        string _name;
        /// <summary>选项名；写入时会去除所有空格，因此带空格的入参与 command.Settings 记录的键并不一致。</summary>
        public string Name
        {
            get
            {
                return _name;
            }
            set
            {
                _name = value.Replace(" ", "");
            }
        }
        /// <summary>选项种类，决定 Result 按哪种类型读写以及 Dispose 释放哪个 Option 对象。</summary>
        public CommandSettingType Type;
        /// <summary>该选项在当前一轮 GetOption 中的索引，用于把 gp.Option().Index 映射回本记录；每轮重新注册时更新。</summary>
        public int SettingIndex;
        /// <summary>选项的最新取值（double / int / bool 装箱）；LoopSetting 退出后由 GetXxx 读取。</summary>
        public object Result;
        /// <summary>double 选项的 Rhino 对象；Type 非 Double 时为 null。</summary>
        public OptionDouble optionDouble;
        /// <summary>布尔选项的 Rhino 对象；Type 非 Toggle 时为 null。</summary>
        public OptionToggle optionToggle;
        /// <summary>整数选项的 Rhino 对象；Type 非 Integer 时为 null。</summary>
        public OptionInteger optionInteger;
    }
    /// <summary>
    /// CommandSetting 支持的选项类型；决定 AddXxx 存哪类 Option 对象、LoopSetting 走哪条取值分支、Dispose 释放谁。
    /// </summary>
    enum CommandSettingType
    {
        /// <summary>浮点选项，对应 OptionDouble。</summary>
        Double,
        /// <summary>整数选项，对应 OptionInteger，构造时必须给出上下限。</summary>
        Integer,
        /// <summary>布尔开关，对应 OptionToggle。</summary>
        Toggle,
    }
}
