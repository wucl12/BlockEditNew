/*
 * 文件：BlockEditNew/Commands/OrangePetals/ExportNamedViews.cs
 * 职责：把文档里的所有命名视图（Named Views）批量截图导出为 JPG。
 * 全局位置：独立小工具，不参与编辑事务；命令先循环收集导出参数（缩放、是否覆盖、目录），再逐个恢复命名视图并截图，最后恢复活动视图投影。
 * 关键概念：escTag 由 RhinoApp.EscapeKeyPressed 事件置位，用于中途中止；ViewCapture 控制图像尺寸与渲染遍数；参数存于命令自身 Settings（SaveFolder/ScaleFactor/Replace）。
 * 注意事项：截图过程中会切换活动视图投影，结束后才恢复；Thread.Sleep(500) 在主线程阻塞，期间 Rhino 消息泵不转，ESC 事件可能无法及时送达；Process.Start(目录) 在结束时打开导出文件夹。
 */
using System;
using System.Threading;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// 命令：按当前命名视图列表逐个恢复视图并截图保存到指定文件夹，文件名可用覆盖或追加时间戳两种策略。
    /// 参数通过命令行选项交互，并在命令间记忆。
    /// </summary>
    public class ExportNamedViews : Command
    {
        /// <summary>Rhino 构造命令实例时回填静态 Instance 单例。</summary>
        public ExportNamedViews()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，外部契约，不可更改。</summary>
        public override Guid Id => new Guid("bdba8cb8-0577-43a6-ac25-6da433834817");
        /// <summary>命令单例，由构造函数回填。</summary>
        public static ExportNamedViews Instance
        {
            get; private set;
        }
        /// <summary>命令英文名，用户宏与脚本按此调用，不可更改。</summary>
        public override string EnglishName
        {
            get { return "ExportNamedViews"; }
        }
        /// <summary>
        /// 命令入口：无命名视图则直接失败；否则挂上 ESC 事件，循环用 GetOption 收集缩放因子、是否覆盖旧文件、导出目录，
        /// 参数会被写入命令 Settings，最后创建目录并调用 CaptureViewCrop 逐视图截图。
        /// finally 中始终解绑 ESC 事件，避免重复触发。
        /// </summary>
        /// <remarks>副作用：读写命令设置、创建目录、生成图片文件，并在结束时打开导出目录。</remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            escTag = false;
            int count = doc.NamedViews.Count;
            if (count == 0)
            {
                RhinoApp.CommandLineOut.WriteLine("No Named Views");
                return Result.Failure;
            }

            Usage.Mark(UI.Elemets.ButtonType.ExportNamedViews);

            RhinoApp.EscapeKeyPressed -= RhinoApp_EscapeKeyPressed;
            RhinoApp.EscapeKeyPressed += RhinoApp_EscapeKeyPressed;
            try
            {
                string defaultDirectory = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);
                defaultDirectory = System.IO.Path.Combine(defaultDirectory, "ExportNamedViews");
                string currentDirectory = base.Settings.GetString("SaveFolder", defaultDirectory);
                double scaleFactor = base.Settings.GetDouble("ScaleFactor", 2.0);
                bool replace = base.Settings.GetBool("Replace", true);
                // Choose overcut options
                doc.Views.Redraw();
                OptionDouble optionScaleFactor = new OptionDouble(scaleFactor, 0.2, 10);
                OptionToggle optionChangePath = new OptionToggle(false, "ClickToChange", "Change");
                OptionToggle optionReplace = new OptionToggle(replace, "KeepBoth", "DeleteOld");
                GetOption gp = new GetOption();
                gp.SetCommandPrompt("ExportNamedViews Option");
                gp.AcceptNothing(true);
                for (; ; )
                {
                    //RhinoApp.CommandLineOut.WriteLine("OneTimeLoop");
                    gp.ClearCommandOptions();
                    int indexScaleFactor = gp.AddOptionDouble("ScaleFactor", ref optionScaleFactor);
                    int indexReplace = gp.AddOptionToggle("ReplaceOldExport", ref optionReplace);
                    int indexExportPath = gp.AddOptionToggle("ChangeExportFolder", ref optionChangePath);
                    RhinoApp.CommandLineOut.WriteLine("SaveFolder = " + currentDirectory);
                    System.Drawing.Size size = doc.Views.ActiveView.Size;
                    RhinoApp.CommandLineOut.WriteLine("Picture Size = {0} * {1}", (int)(size.Width * scaleFactor), (int)(size.Height * scaleFactor));
                    GetResult res = gp.Get();
                    if (res == GetResult.Option)
                    {
                        CommandLineOption option = gp.Option();
                        if (option != null)
                        {
                            if (option.Index == indexScaleFactor)
                            {
                                scaleFactor = optionScaleFactor.CurrentValue;
                            }
                            else if (option.Index == indexReplace)
                            {
                                replace = optionReplace.CurrentValue;
                            }
                            else if (option.Index == indexExportPath)
                            {
                                if (optionChangePath.CurrentValue)
                                {
                                    Eto.Forms.SelectFolderDialog dlg = new Eto.Forms.SelectFolderDialog()
                                    {
                                        Title = "Choose Export Folder"
                                    };
                                    if (dlg.ShowDialog(Rhino.UI.RhinoEtoApp.MainWindow) == Eto.Forms.DialogResult.Ok)
                                    {
                                        currentDirectory = System.IO.Path.Combine(dlg.Directory, "ExportNamedViews");
                                    }
                                    else
                                    {
                                        RhinoApp.CommandLineOut.WriteLine("No Folder Select");
                                    }
                                    optionChangePath.CurrentValue = false;
                                }
                            }
                            doc.Views.Redraw();
                        }
                        continue;
                    }
                    break;
                }
                base.Settings.SetString("SaveFolder", currentDirectory);
                base.Settings.SetDouble("ScaleFactor", scaleFactor);
                base.Settings.SetBool("Replace", replace);
                optionChangePath.Dispose();
                optionScaleFactor.Dispose();
                optionReplace.Dispose();
                gp.Dispose();
                //这里获取了所有的Option
                //开始执行命令
                if (!System.IO.Directory.Exists(currentDirectory)) System.IO.Directory.CreateDirectory(currentDirectory);
                string timeString = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                CaptureViewCrop(doc, currentDirectory, scaleFactor, replace, timeString);
                if (this.escTag) RhinoApp.CommandLineOut.WriteLine("ESC Pressed");
                else RhinoApp.CommandLineOut.WriteLine("Done!");

                return Result.Success;
            }
            finally
            {

                RhinoApp.EscapeKeyPressed -= RhinoApp_EscapeKeyPressed;
            }
        }

        /// <summary>ESC 按键事件处理器：只把 escTag 置位，截图循环会在下一次迭代时读取并提前返回。</summary>
        private void RhinoApp_EscapeKeyPressed(object sender, EventArgs e)
        {
            escTag = true;
        }

        /// <summary>ESC 中止标志；CaptureViewCrop 每处理一个视图前检查一次。</summary>
        bool escTag = false;
        /// <summary>
        /// 截图核心：先记录当前活动视图投影，配置一个 ViewCapture（按 scaleFactor 放大、关闭网格与坐标轴、500 次实时渲染），
        /// 然后逐个恢复命名视图、截图为 Bitmap 并按 replace 决定覆盖或加时间戳保存；中途检测 escTag 可提前退出。
        /// 结束后恢复活动视图投影并打开导出目录。
        /// </summary>
        /// <remarks>副作用：切换/恢复视图投影、写磁盘图片、启动外部进程打开文件夹；每张图之间 Sleep(500) 毫秒。</remarks>
        private void CaptureViewCrop(RhinoDoc doc, string imagePath, double scaleFactor, bool replace, string timeString)
        {
            ViewportInfo currentInfo = new ViewportInfo(doc.Views.ActiveView.ActiveViewport);
            System.Drawing.Size size = doc.Views.ActiveView.Size;
            Rhino.Display.ViewCapture viewCapture = new Rhino.Display.ViewCapture()
            {
                Width = (int)(size.Width * scaleFactor),
                Height = (int)(size.Height * scaleFactor),
                ScaleScreenItems = false,
                DrawAxes = false,
                DrawGrid = false,
                DrawGridAxes = false,
                TransparentBackground = false,
                RealtimeRenderPasses = 500
            };
            for (int viewID = 0; viewID < doc.NamedViews.Count; viewID++)
            {
                if (escTag)
                {
                    return;//esc Pressed
                }
                ViewportInfo vpInfo = doc.NamedViews[viewID].Viewport;
                doc.NamedViews.Restore(viewID, doc.Views.ActiveView.ActiveViewport);
                System.Drawing.Bitmap bitmap = viewCapture.CaptureToBitmap(doc.Views.ActiveView);
                if (replace)
                {
                    string path = System.IO.Path.Combine(
                            imagePath,
                            doc.NamedViews[viewID].Name + ".jpg"
                            );
                    bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
                    RhinoApp.CommandLineOut.WriteLine("Export Image: " + path);
                }
                else
                {
                    string path2 = System.IO.Path.Combine(
                            imagePath,
                            doc.NamedViews[viewID].Name +
                            "_" + timeString + ".jpg"
                            );
                    bitmap.Save(path2, System.Drawing.Imaging.ImageFormat.Jpeg);
                    RhinoApp.CommandLineOut.WriteLine("Export Image: " + path2);
                }
                doc.Views.Redraw();
                Thread.Sleep(500);
            }
            doc.Views.ActiveView.ActiveViewport.SetViewProjection(currentInfo, true);
            doc.Views.ActiveView.ActiveViewport.PushViewProjection();
            doc.Views.Redraw();
            System.Diagnostics.Process.Start(imagePath);
        }
        //private void CaptureView(RhinoDoc doc, string imagePath, double scaleFactor, bool replace, string timeString)
        //{
        //    System.Drawing.Size size = doc.Views.ActiveView.Size;
        //    Rhino.Display.ViewCapture viewCapture = new Rhino.Display.ViewCapture()
        //    {
        //        Width = (int)(size.Width * scaleFactor),
        //        Height = (int)(size.Height * scaleFactor),
        //        ScaleScreenItems = false,
        //        DrawAxes = false,
        //        DrawGrid = false,
        //        DrawGridAxes = false,
        //        TransparentBackground = false,
        //        RealtimeRenderPasses = 500
        //    };
        //    for (int viewID = 0; viewID < doc.NamedViews.Count; viewID++)
        //    {
        //        if (GetAsyncKeyState(0x1B) < 0)
        //        {
        //            this.escTag = true;
        //            return;//esc Pressed
        //        }
        //        Rhino.DocObjects.ViewportInfo viewPortInfo = doc.NamedViews[viewID].Viewport;
        //        doc.Views.ActiveView.ActiveViewport.GetScreenPort(out int left, out int right, out int bottom, out int top, out int near, out int far);
        //        viewPortInfo.FrustumAspect = 1.00 * right / bottom;
        //        doc.Views.ActiveView.ActiveViewport.SetViewProjection(viewPortInfo, true);
        //        doc.Views.ActiveView.ActiveViewport.PushViewProjection();
        //        System.Drawing.Bitmap bitmap = viewCapture.CaptureToBitmap(doc.Views.ActiveView);
        //        if (replace)
        //        {
        //            string path = System.IO.Path.Combine(
        //                    imagePath,
        //                    doc.NamedViews[viewID].Name + ".jpg"
        //                    );
        //            bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
        //            RhinoApp.CommandLineOut.WriteLine("Export Image: " + path);
        //        }
        //        else
        //        {
        //            string path2 = System.IO.Path.Combine(
        //                    imagePath,
        //                    doc.NamedViews[viewID].Name +
        //                    "_" + timeString + ".jpg"
        //                    );
        //            bitmap.Save(path2, System.Drawing.Imaging.ImageFormat.Jpeg);
        //            RhinoApp.CommandLineOut.WriteLine("Export Image: " + path2);
        //        }
        //        doc.Views.Redraw();
        //    }
        //}
    }
}
