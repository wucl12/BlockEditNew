/*
 * 文件：BlockEditNew/Properties/AssemblyInfo.cs
 * 职责：程序集级元数据——Rhino 插件描述（作者/网址）与插件 GUID。
 * 全局位置：Rhino 在 PlugInManager 中读取并展示这些信息；其中 Guid 是本插件在 Rhino 中的唯一身份。
 * 关键概念：PlugInDescription 特性由 Rhino 读取；Guid 必须与 .rhp 身份一致且永不更改。
 * 注意事项：改动 Guid 等同于换了一个插件，老用户的加载状态与设置会失联。
 */
using Rhino.PlugIns;
using System.Runtime.InteropServices;

// Plug-in Description Attributes - all of these are optional.
// These will show in Rhino's option dialog, in the tab Plug-ins.
[assembly: PlugInDescription(DescriptionType.Address, "")]
[assembly: PlugInDescription(DescriptionType.Country, "")]
[assembly: PlugInDescription(DescriptionType.Email, "wucl12@foxmail.com")]
[assembly: PlugInDescription(DescriptionType.Phone, "wucl12@foxmail.com")]
[assembly: PlugInDescription(DescriptionType.Fax, "")]
[assembly: PlugInDescription(DescriptionType.Organization, "wucl12@foxmail.com")]
[assembly: PlugInDescription(DescriptionType.UpdateUrl, "https://wucl12.cn/BlockEditNew/")]
[assembly: PlugInDescription(DescriptionType.WebSite, "https://wucl12.cn/BlockEditNew/")]

// The following GUID is for the ID of the typelib if this project is exposed to COM
// This will also be the Guid of the Rhino plug-in
[assembly: Guid("02844255-3BA6-4B94-AF8A-B4E495BAFF71")]
