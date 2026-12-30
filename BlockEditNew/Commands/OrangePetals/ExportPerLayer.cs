/*
 * 文件：BlockEditNew/Commands/OrangePetals/ExportPerLayer.cs
 * 职责：把图层面板中每个选中图层上的物体分别导出为桌面 LayerExported 目录下的独立 .3dm 文件。
 * 全局位置：OrangePetals 独立批处理工具，不参与编辑事务；由按钮或命令 ExportPerLayer 触发，用临时选择集配合 doc.Write3dmFile(WriteSelectedObjectsOnly) 完成导出。
 * 关键概念：FileWriteOptions.WriteSelectedObjectsOnly 决定只写选中物体；图层全名中的 “::” 子层分隔符会替换成 “_” 作为文件名。
 * 注意事项：导出会临时改变当前选择集（结束时 UnselectAll），并用 Process.Start 打开输出目录；不同图层替换后可能同名而互相覆盖。
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BlockEditNew.Helper;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace BlockEditNew.Commands.OrangePetals
{

    /// <summary>
    /// ExportPerLayer 命令实现；按图层拆分并批量导出 3dm，供交付或分工处理。
    /// </summary>
    public class ExportPerLayer : Command
    {
        /// <summary>构造时记录命令单例。</summary>
        public ExportPerLayer()
        {
            Instance = this;
        }
        /// <summary>命令 GUID，用户宏与按钮绑定的稳定标识。</summary>
        public override Guid Id => new Guid("9603469b-1889-4f06-b335-64a62e4ace05");
        /// <summary>当前命令实例；由构造函数赋值。</summary>
        public static ExportPerLayer Instance { get; private set; }
        /// <summary>命令行中显示与调用的英文命令名。</summary>
        public override string EnglishName => "ExportPerLayer";
        /// <summary>
        /// 遍历图层面板中选中的图层：逐层选中其全部物体，用只写选中物体的 FileWriteOptions 输出到桌面 LayerExported 目录，最后清空选择并打开该目录。
        /// </summary>
        /// <remarks>
        /// 副作用：临时改写当前选择集（结束会 UnselectAll）、写磁盘文件、用 Process.Start 打开资源管理器。未选中图层时打印提示并返回 Cancel。
        /// </remarks>
        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            Usage.Mark(UI.Elemets.ButtonType.ExportPerLayer);
            var Layers = doc.Layers;
            var Objects = doc.Objects;
            if (Layers.GetSelected(out List<int> layerIndices) && layerIndices.Count > 0)
            {
                string folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Desktop), "LayerExported");
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                foreach (int layerIndex in layerIndices)
                {
                    Layer layer = Layers[layerIndex];
                    RhinoObject[] objs = Objects.FindByLayer(layer);
                    if (objs != null && objs.Length > 0)
                    {
                        Objects.UnselectAll();
                        foreach (RhinoObject obj in objs) Objects.Select(new ObjRef(obj), true, true);
                        string path = Path.Combine(folder, layer.FullPath.Replace("::", "_") + ".3dm");
                        try
                        {
                            Rhino.FileIO.FileWriteOptions fileWriteOptions = new Rhino.FileIO.FileWriteOptions()
                            {
                                WriteSelectedObjectsOnly = true,
                                IncludeHistory = false,
                                IncludePreviewImage = false,
                                IncludeRenderMeshes = false,
                                IncludeBitmapTable = false,
                                UpdateDocumentPath = false,
                            };
                            bool re = doc.Write3dmFile(path, fileWriteOptions);

                            if (re)
                            {
                                RhinoApp.WriteLine($"Exported Layer {layer.FullPath} to {path}");
                                continue;
                            }
                            RhinoApp.WriteLine($"Cannot Exported Layer {layer.FullPath} - 1");
                        }
                        catch
                        {
                            RhinoApp.WriteLine($"Cannot Exported Layer {layer.FullPath} - 2");
                        }
                    }
                }
                Objects.UnselectAll();
                System.Diagnostics.Process.Start(folder);
            }
            else
            {
                RhinoApp.WriteLine("No Layer Selected");
                return Result.Cancel;
            }
            return Result.Success;
        }
    }
}
