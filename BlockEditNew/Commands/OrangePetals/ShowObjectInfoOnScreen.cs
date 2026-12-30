/*
 * 文件：BlockEditNew/Commands/OrangePetals/ShowObjectInfoOnScreen.cs
 * 职责：开关一个视口叠加显示——选中物体时在屏幕上用文字列出其类型、尺寸/面积、图层、材质、名称与 UserText。
 * 全局位置：OrangePetals 独立查看工具，与图块/组编辑事务无关；由按钮或命令 ShowObjectInfoOnScreen 切换，内部用 PreivewOnViewPort（DisplayConduit）绘制，并订阅 RhinoDoc 的选择事件驱动刷新。
 * 关键概念：infos 以物体 Guid 为键缓存格式化文本；maxPriview 限制同时展示的物体数；showObject/showLayer/showMaterial/showName/showUserText 控制各信息段取舍。
 * 注意事项：命令用 Enabled 取反切换，但 conduit 构造时 Enabled 为 false；静态 RhinoDoc 事件会把命令单例挂在文档上，关闭时必须走 TurnOffShow 反注册，否则残留订阅与叠加文字。
 */
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace BlockEditNew.Commands.OrangePetals
{
    /// <summary>
    /// ShowObjectInfoOnScreen 命令实现；以 DisplayConduit 在视口叠加显示选中物体的摘要信息，可反复开关。
    /// </summary>
    /// <remarks>命令实例同时持有绘制 conduit 与文档选择事件处理器，开关必须成对，否则会残留事件订阅与叠加文字。</remarks>
    public class ShowObjectInfoOnScreen : Command
    {
        /// <summary>构造时记录命令单例并创建绘制 conduit（此时 Enabled 仍为 false，未接管绘制）。</summary>
        public ShowObjectInfoOnScreen()
        {
            Instance = this;
            this.preivewOnViewPort = new PreivewOnViewPort();
        }
        /// <summary>同时展示信息的物体数上限，由 MaxDisplayCount 选项覆盖。</summary>
        int maxPriview = 3;
        /// <summary>已选物体 Id 到格式化信息文本的缓存；选择/取消选择事件与 DeselectAll 都维护它。</summary>
        readonly Dictionary<Guid, string> infos = new Dictionary<Guid, string>();
        /// <summary>取消选择事件回调：从缓存移除对应物体并刷新叠加显示。</summary>
        private void OffSelect(object sender, Rhino.DocObjects.RhinoObjectSelectionEventArgs e)
        {
            foreach (RhinoObject obj in e.RhinoObjects)
            {
                infos.Remove(obj.Id);
            }
            UpdatePreview();
        }
        /// <summary>
        /// 选中事件回调：把新选物体的信息加入缓存，直到达到 maxPriview 上限；随后刷新叠加显示。
        /// </summary>
        /// <remarks>
        /// 可疑点：达到上限时把 MultipleItem 置 true 后直接 break，而 MultipleItem 只在 Clear() 里复位；超限后新选物体既不再补充也不替换既有条目。此处只记录，未改动。
        /// </remarks>
        private void OnSelect(object sender, Rhino.DocObjects.RhinoObjectSelectionEventArgs e)
        {
            foreach (RhinoObject obj in e.RhinoObjects)
            {
                if (infos.Count >= maxPriview)
                {
                    this.preivewOnViewPort.MultipleItem = true;
                    break;
                }
                infos[obj.Id] = GetPreivewInfo(e.Document, obj);
            }
            UpdatePreview();
        }
        /// <summary>根据缓存条目数刷新 conduit：0 条清空；1 条按换行拆分逐行显示；多条则把每个物体的多行文本压成一行后并列显示。</summary>
        void UpdatePreview()
        {
            if (infos.Count == 0)
            {
                this.preivewOnViewPort.Clear();
            }
            else if (infos.Count == 1)
            {
                this.preivewOnViewPort.Set(infos.Values.First().Split('\n').Select(x => x.Trim()));
            }
            else
            {
                this.preivewOnViewPort.Set(infos.Values.Select(x => x.Replace("\n", ", ")));
            }
        }
        /// <summary>
        /// 生成单个物体的信息文本：按 ObjectType 输出类型与几何量（圆/圆弧/多段线/曲线/点/曲面/Brep/Mesh/挤出体/图块实例），再按开关追加名称、图层、材质与 UserText。
        /// </summary>
        /// <remarks>可疑点：多处直接使用 AreaMassProperties.Compute(...).Area，退化几何时 Compute 可能返回 null 而抛异常。此处只记录，未改动。</remarks>
        string GetPreivewInfo(RhinoDoc doc, RhinoObject obj)
        {
            string info = "";
            if (showObject)
            {
                switch (obj.ObjectType)
                {
                    case ObjectType.InstanceReference:
                        InstanceReferenceGeometry geo = obj.Geometry as InstanceReferenceGeometry;
                        info += String.Format("Block\n Definition: {0}\n", doc.InstanceDefinitions.FindId(geo.ParentIdefId).Name);
                        break;
                    case ObjectType.Curve:
                        Curve crv = obj.Geometry as Curve;
                        if (crv.TryGetCircle(out Circle c))
                        {
                            info += String.Format("Circle\n Radius: {0}\n", Math.Round(c.Radius, 3));
                            info += $"Area: {Math.Round(AreaMassProperties.Compute(crv, 0.00001).Area, 3)}\n";
                            break;
                        }
                        if (crv.TryGetArc(out Arc arc))
                        {
                            info += String.Format("Arc\n Radius: {0}\n Length: {1:f4}\n", arc.Radius, arc.Length);
                            break;
                        }
                        bool planar = crv.IsPlanar();
                        if (crv.TryGetPolyline(out Polyline pl))
                        {
                            if (pl.SegmentCount == 1)
                                info += String.Format("Line\n Length: {0}\n", Math.Round(pl.Length, 3));
                            else
                            {
                                if (planar) info += "Planar ";
                                if (crv.IsClosed) info += "Closed ";
                                info += String.Format("Polyline\n Segment: {0}\n Length: {1}\n", pl.SegmentCount, Math.Round(pl.Length, 3));
                                if (crv.IsClosed && planar) info += $"Area: {Math.Round(AreaMassProperties.Compute(crv, 0.00001).Area, 3)}\n";
                            }
                            break;
                        }
                        if (planar) info += "Planar ";
                        if (crv.IsClosed) info += "Closed ";
                        info += String.Format("Curve\n Length: {0}\n", Math.Round(crv.GetLength(0.0001), 3));
                        if (crv.IsClosed && planar) info += $"Area: {Math.Round(AreaMassProperties.Compute(crv, 0.00001).Area, 3)}\n";
                        break;
                    case ObjectType.Point:
                        info += "Point\n";
                        if (obj.Geometry is Rhino.Geometry.Point pt)
                        {
                            info += $"[{pt.Location.X}, {pt.Location.Y}, {pt.Location.Z}]\n";
                        }
                        break;
                    case ObjectType.Surface:
                        Surface srf = obj.Geometry as Surface;
                        if (srf.IsPlanar()) info += "Planar ";
                        if (srf.IsSolid) info += "Solid ";
                        info += "Surface\n";
                        info += $"Area: {Math.Round(AreaMassProperties.Compute(srf, true, false, false, false).Area, 3)}\n";
                        break;
                    case ObjectType.Brep:
                        Brep brep = obj.Geometry as Brep;
                        if (brep.IsSolid) info += "Solid ";
                        if (brep.IsSurface) info += "Surface\n";
                        else if (brep.Surfaces.Count == 1) info += "Trimmed Surface\n";
                        else info += "Brep\n";
                        info += $"Area: {Math.Round(AreaMassProperties.Compute(brep, true, false, false, false).Area, 3)}\n";
                        break;
                    case ObjectType.Mesh:
                        Mesh mesh = obj.Geometry as Mesh;
                        if (mesh.IsClosed) info += "Closed ";
                        info += String.Format("Mesh\n Faces: {0}\n Vertices: {1}\n", mesh.Faces.Count, mesh.Vertices.Count);
                        info += $"Area: {Math.Round(AreaMassProperties.Compute(mesh, true, false, false, false).Area, 3)}\n";
                        break;
                    case ObjectType.Extrusion:
                        Extrusion extrusion = obj.Geometry as Extrusion;
                        if (extrusion.IsSolid) info += "Solid ";
                        if (extrusion.CapCount == 2) info += "Caped ";
                        info += String.Format("Extrusion\n Extrude: {0}\n", Math.Round(extrusion.PathLineCurve().GetLength(0.0001), 3));
                        break;
                    default:
                        info += String.Format("{0}\n", obj.ObjectType);
                        break;
                }
            }
            if (showName)
            {
                if (!string.IsNullOrEmpty(obj.Attributes.Name))
                    info += string.Format("Name: {0}\n", obj.Attributes.Name);
            }
            if (showLayer)
            {
                info += string.Format("Layer: {0}\n",
            doc.Layers[obj.Attributes.LayerIndex].FullPath.Replace("::", "/"));
            }
            if (showMaterial)
            {
                Material material = obj.GetMaterial(true);
                string name = material.Name;
                if (name is null) name = "Default";
                info += String.Format("Material: {0} ({1})\n", name, obj.Attributes.MaterialSource.ToString().Replace("Material", ""));
            }
            if (showUserText)
            {
                System.Collections.Specialized.NameValueCollection userString = obj.Attributes.GetUserStrings();
                if (userString.Count > 0)
                {
                    info += "UserText\n";
                    foreach (string ss in userString.AllKeys.Select(key => string.Format("key: {0} - {1}\n", key, string.Join("/", userString.GetValues(key))))) info += ss;
                }
            }
            return info;
        }
        /// <summary>负责在视口绘制文字叠加的 DisplayConduit；其 Enabled 即“显示开关”。</summary>
        readonly PreivewOnViewPort preivewOnViewPort;
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("ce116b44-e493-4c67-8b99-786879db2718");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static ShowObjectInfoOnScreen Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "ShowObjectInfoOnScreen";
        /// <summary>信息段开关组：分别为几何摘要、图层、材质、名称、UserText；由 Show Object Info Settings 对话框选项在每次运行时覆盖。</summary>
        bool showObject = true;
        bool showLayer = true;
        bool showMaterial = true;
        bool showName = true;
        bool showUserText = true;
        /// <summary>
        /// 切换开关：从开启切到关闭时调用 TurnOffShow 并退出；从关闭切到开启时读取文字高度、最大条数、颜色与各信息段开关，应用到 conduit 后调用 TurnOnShow。
        /// </summary>
        /// <remarks>副作用：写 RhinoApp 命令行、增删静态 RhinoDoc 事件订阅、改变 conduit 的 Enabled/样式。注意方法内保留了原有的 TODO 注释。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ShowObjectInfoOnScreen);
            preivewOnViewPort.Enabled = !preivewOnViewPort.Enabled;
            if (!preivewOnViewPort.Enabled)
            {
                RhinoApp.WriteLine("Show = Off");
                TurnOffShow();
                return Result.Success;
            }
            // TODO: complete command
            RhinoApp.WriteLine("Color : White=1, Black=2, Grey=3, Red=4");
            CommandSetting setting = new CommandSetting(doc, "Show Object Info Settings", this);
            setting.AddInteger("TextHeight", 20, 1, 1000);
            setting.AddInteger("MaxDisplayCount", 1, 1, 50);
            setting.AddInteger("Color", 1, 1, 4);
            setting.AddBool("Layer", true, "Off", "On");
            setting.AddBool("Material", true, "Off", "On");
            setting.AddBool("Object", true, "Off", "On");
            setting.AddBool("ShowName", true, "Off", "On");
            setting.AddBool("ShowUserText", true, "Off", "On");
            setting.LoopSetting();
            this.preivewOnViewPort.height = setting.GetInteger("TextHeight");
            this.maxPriview = setting.GetInteger("MaxDisplayCount");
            int colorIndex = setting.GetInteger("Color");
            this.showObject = setting.GetBool("Object");
            this.showLayer = setting.GetBool("Layer");
            this.showMaterial = setting.GetBool("Material");
            this.showName = setting.GetBool("ShowName");
            this.showUserText = setting.GetBool("ShowUserText");
            switch (colorIndex)
            {
                case 1: preivewOnViewPort.color = Color.White; break;
                case 2: preivewOnViewPort.color = Color.Black; break;
                case 3: preivewOnViewPort.color = Color.Gray; break;
                case 4: preivewOnViewPort.color = Color.Red; break;
            }
            RhinoApp.WriteLine("Show = On");
            TurnOnShow();
            return Result.Success;
        }
        /// <summary>关闭显示：停用 conduit、反注册三个文档选择事件，并清空缓存与叠加文字，避免残留订阅。</summary>
        void TurnOffShow()
        {
            preivewOnViewPort.Enabled = false;
            RhinoDoc.SelectObjects -= OnSelect;
            RhinoDoc.DeselectObjects -= OffSelect;
            RhinoDoc.DeselectAllObjects -= DeselectAllObjects;
            preivewOnViewPort.Clear();
            infos.Clear();
        }
        /// <summary>开启显示：启用 conduit、注册选中/取消选择/全部取消三个文档事件，并清空缓存以便从空状态开始。</summary>
        void TurnOnShow()
        {
            preivewOnViewPort.Enabled = true;
            RhinoDoc.SelectObjects += OnSelect;
            RhinoDoc.DeselectObjects += OffSelect;
            RhinoDoc.DeselectAllObjects += DeselectAllObjects;
            preivewOnViewPort.Clear();
            infos.Clear();
        }
        /// <summary>“取消全部选择”事件回调：清空信息缓存与叠加文字。</summary>
        private void DeselectAllObjects(object sender, RhinoDeselectAllObjectsEventArgs e)
        {
            this.infos.Clear();
            this.preivewOnViewPort.Clear();
        }
    }
}
