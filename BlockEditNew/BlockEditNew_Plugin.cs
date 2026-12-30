/*
 * 文件：BlockEditNew/BlockEditNew_Plugin.cs
 * 职责：插件入口（PlugIn 派生类）；负责启动鼠标监视器，并读写承载「编辑栈深度」的 3dm 自定义 chunk 以支持崩溃恢复。
 * 全局位置：Rhino 加载插件时 OnLoad 启用 MouseClickWatcher（双击图块/组进入编辑、双击空白保存）；保存 3dm 时 WriteDocument 写入 ProcessStack.Count，打开 3dm 时 ReadDocument 读出并交给 RecoverHelper.RecoverEditing 逐层重建编辑态。
 * 关键概念：ProcessStack（当前编辑层数）、c_ReadWriteTypeCode=1034458275u 与 c_MajorVersion / c_MinorVersion（崩溃恢复 chunk 格式契约）、CompatibleHelper.NeedToHack（决定加载时机与命令名是 BlockEdit 还是 BlockEditNew）。
 * 注意事项：chunk 码与版本号是持久化契约，改动必须升版本并保留旧版本读取路径；WriteDocument 在复制物体时也会被调用，用 options.WriteSelectedObjectsOnly 排除；Instance 由 Rhino 创建，勿自行 new。
 */

using BlockEditNew.Editor.EditInfo;
using BlockEditNew.Editor.EditorHelper;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.UI;
using Rhino;
using Rhino.FileIO;
using Rhino.PlugIns;

namespace BlockEditNew
{
    ///<summary>
    /// <para>Every RhinoCommon .rhp assembly must have one and only one PlugIn-derived
    /// class. DO NOT create instances of this class yourself. It is the
    /// responsibility of Rhino to create an instance of this class.</para>
    /// <para>To complete plug-in information, please also see all PlugInDescription
    /// attributes in AssemblyInfo.cs (you might need to click "Project" ->
    /// "Show All Files" to see it in the "Solution Explorer" window).</para>
    ///</summary>
    /// <remarks>
    /// 插件实例由 Rhino 创建，Instance 只是对外暴露的引用。本类同时承担 3dm 崩溃恢复 chunk 的读写，
    /// 是「编辑栈深度」这一运行时状态唯一的持久化入口：上游是 Rhino 的插件加载与文档读写回调，
    /// 下游是 MouseClickWatcher 与 RecoverHelper。
    /// </remarks>
    public class BlockEditNew_Plugin : PlugIn
    {
        /// <summary>
        /// Rhino 创建插件实例时调用；把唯一实例登记到静态 Instance，请勿手工 new。
        /// </summary>
        public BlockEditNew_Plugin()
        {
            Instance = this;
        }
        ///<summary>Gets the only instance of the BlockEditNew_Plugin plug-in.</summary>
        public static BlockEditNew_Plugin Instance { get; private set; }
        /// <summary>
        /// 决定插件加载时机：需要接管 Rhino 原生双击行为（CompatibleHelper.NeedToHack）时必须随 Rhino 启动加载，
        /// 否则按需加载即可。
        /// </summary>
        public override PlugInLoadTime LoadTime => CompatibleHelper.NeedToHack ?  PlugInLoadTime.AtStartup : PlugInLoadTime.WhenNeeded;

        /// <summary>
        /// 插件加载回调：启用全局鼠标点击监视器（双击图块/组进入编辑、双击空白保存），并安装统计/更新同意门控；用户同意前不会发起网络请求。
        /// </summary>
        /// <returns>恒定返回 LoadReturnCode.Success，无失败分支。</returns>
        protected override LoadReturnCode OnLoad(ref string errorMessage)
        {
            MouseClickWatcher.Instance.Enabled = true;
            UsageBootstrap.Install();
            return LoadReturnCode.Success;
        }
        /// <summary>
        /// 插件卸载（通常是 Rhino 退出）时尽量发出未上传的统计批次。
        /// </summary>
        protected override void OnShutdown()
        {
            UpdateChecker.Stop();
            UsageBootstrap.Shutdown();
            base.OnShutdown();
        }
        /// <summary>3dm 自定义 chunk 码；与版本号一起构成崩溃恢复的持久化契约，改动需升版本并保留旧读取路径。</summary>
        const uint c_ReadWriteTypeCode = 1034458275u;
        /// <summary>chunk 主版本号；只有等于当前值才解析内容。</summary>
        const int c_MajorVersion = 1;
        /// <summary>chunk 次版本号；当前没有次版本兼容分支。</summary>
        const int c_MinorVersion = 0;
        /// <summary>
        /// 保存 3dm 时写入崩溃恢复数据：编辑栈非空就写一个自定义 chunk（内容仅栈深度）；
        /// 栈为空则顺手清理文档中可能残留的 BlockEdit 记账数据。
        /// </summary>
        /// <remarks>
        /// 复制物体时 Rhino 也会调用本回调，用 options.WriteSelectedObjectsOnly 排除；
        /// 写入失败只报命令行错误，不阻断文件保存。
        /// </remarks>
        protected override void WriteDocument(RhinoDoc doc, BinaryArchiveWriter archive, FileWriteOptions options)
        {
            // 在复制物体时，会调用这个方法，通过判断 WriteSelectedObjectsOnly 排除。
            if (doc != null  && !options.WriteSelectedObjectsOnly)
            {
                if(ProcessStack.IsNotEmpty)
                {
                    bool re = archive.BeginWrite3dmChunk(c_ReadWriteTypeCode, c_MajorVersion, c_MinorVersion);
                    if (re)
                    {
                        archive.WriteInt(ProcessStack.Count);
                        if (!archive.EndWrite3dmChunk()) re = false;
                    }
                    if (!re) RhinoApp.WriteLine(Localize.ErrorWriteBlockEditPluginData);
#if DEBUG
                    RhinoApp.WriteLine("DEBUG: Write BlockEdit PluginData");
#endif
                }
                else
                {
                    EditInfoHelper.CleanAllEditInfo(doc.Objects.GetObjectList(new Rhino.DocObjects.ObjectEnumeratorSettings() 
                    { 
                        HiddenObjects = true,
                        LockedObjects = true,
                        IncludeLights = true,
                        ReferenceObjects = true 
                    }));
                }
            }
        }
        /// <summary>
        /// 打开 3dm 时读取崩溃恢复 chunk：仅 Open 模式处理；版本匹配且栈深度非零时，
        /// 交给 RecoverHelper 按层重建编辑栈。
        /// </summary>
        /// <remarks>读取失败或版本不匹配只报错，不影响文件打开；要改格式应在此保留旧版本兼容分支。</remarks>
        protected override void ReadDocument(RhinoDoc doc, BinaryArchiveReader archive, FileReadOptions options)
        {
            // 不是 Open 已有文件，则不处理
            if (!options.OpenMode || doc == null) return;
            bool re= archive.BeginRead3dmChunk(c_ReadWriteTypeCode, out int majorVersion, out int minorVersion);
            if (!re)
            {
                RhinoApp.WriteLine(Localize.ErrorReadBlockEditPluginData);
                return;
            }
            if (majorVersion == c_MajorVersion && minorVersion == c_MinorVersion)
            {
                int processCount = archive.ReadInt();
                if(processCount != 0)
                {
                    RecoverHelper recover = new RecoverHelper(doc);
                    recover.RecoverEditing(processCount);
                }
            }
            if (!archive.EndRead3dmChunk(true)) re = false;
            if(!re) RhinoApp.WriteLine(Localize.ErrorReadBlockEditPluginData);
        }
        /// <summary>
        /// 只在处于编辑态时才让 Rhino 调用本插件的 WriteDocument，避免把恢复 chunk 写进无关文件。
        /// </summary>
        protected override bool ShouldCallWriteDocument(FileWriteOptions options)
        {
            return ProcessStack.IsNotEmpty;
        }
    }
}
