/*
 * 文件：BlockEditNew/Editor/Block/BlockHelper/LinkedBlockHelper.cs
 * 职责：处理“链接图块”的编辑请求：校验外部 SourceArchive 是本地 3dm 且可写，然后另起一个 Rhino 进程去编辑该文件。
 * 全局位置：由编辑态菜单或命令触发（编辑链接块），不属于 ProcessStack 编辑事务；LinkedBlock_ShellExecuteForm 负责在新 Rhino 关闭前阻塞当前界面。
 * 关键概念：InstanceDefinition.SourceArchive 指向外部 3dm；update 通过比较编辑前后文件最后写入时间判定当前文档是否需要刷新定义。
 * 注意事项：仅 Windows 可用（Process.Start 与 ShellExecute）；原进程参数会被原样转发，只排除 /nosplash；只读文件直接报错；若新进程在订阅 Exited 之前就退出，等待窗不会自动关闭（此时用户仍可手动关闭）。
 */
using BlockEditNew.Helper;
using Rhino.DocObjects;
using System;
using System.Diagnostics;
using System.IO;

namespace BlockEditNew.Editor.Block.BlockHelper
{
    /// <summary>
    /// 链接图块的外部编辑入口：不修改当前文档，而是启动一个新的 Rhino 实例打开 SourceArchive，
    /// 让用户在独立进程里改外部文件，再由当前进程判断是否需要更新定义。
    /// </summary>
    /// <remarks>
    /// 全部为静态工具方法；错误通过 out error 返回本地化文案，不抛异常。
    /// </remarks>
    class EditLinkedBlockHelper
    {
        // 以下是被注释掉的 RefreshLinkedBlock 草案：函数缺少返回语句，启用前需补全，思路是用 ModifySourceArchive 刷新定义。
        //public static bool RefreshLinkedBlock(InstanceDefinition definition)
        //{
        //    //string sourceArchive = definition.SourceArchive;
        //    //Guid id = definition.Id;
        //    //FileReference reference = FileReference.CreateFromFullPath(sourceArchive);
        //    //doc.InstanceDefinitions.ModifySourceArchive(definition.Index, reference, definition.UpdateType, false);
        //}
        /// <summary>
        /// 尝试用一个新的 Rhino 进程打开该定义的外部 3dm 文件来编辑。返回是否成功启动；
        /// update 表示文件在新进程结束时的最后写入时间是否晚于开始时，用于提示用户更新定义。
        /// </summary>
        /// <param name="definition">拥有 SourceArchive 的图块定义。</param>
        /// <param name="update">输出：外部文件是否被改动过。</param>
        /// <param name="error">输出：失败原因（本地化文案），成功时为空串。</param>
        /// <remarks>
        /// 只接受扩展名为 .3dm 且存在、非只读的文件；本方法会阻塞到 LinkedBlock_ShellExecuteForm 模态窗关闭。
        /// </remarks>
        public static bool EditLinkedInstanceObject(InstanceDefinition definition, out bool update, out string error)
        {
            update = false;
            string sourceArchive = definition?.SourceArchive;
            if (!SourceArchiveIsRhinoFile(sourceArchive))
            {
                error = Localize.OnlyRhino3dmFilesCanBeEdited;
                return false;
            }
            FileInfo info = new FileInfo(sourceArchive);
            if (info.Exists && (!info.IsReadOnly))
            {
                DateTime before = File.GetLastWriteTime(sourceArchive);
                bool re = EditInNewInstanceOfRhinoWindows(sourceArchive, out error);
                DateTime after = File.GetLastWriteTime(sourceArchive);
                update = after.Ticks > before.Ticks;
                return re;
            }
            else
            {
                error = Localize.CannotOpenReadonlyFile;
                return false;
            }
        }
        /// <summary>
        /// 判断 SourceArchive 是否是以 .3dm 结尾的非空路径（大小写不敏感），不检查文件是否存在。
        /// </summary>
        static bool SourceArchiveIsRhinoFile(string sourceArchive)
        {
            if (string.IsNullOrEmpty(sourceArchive)) return false;
            return Path.GetExtension(sourceArchive).Equals(".3dm", StringComparison.OrdinalIgnoreCase);
        }
        /// <summary>
        /// 以当前进程的可执行文件为路径，转发原命令行中以斜杠开头的开关，再拼上目标文件路径，启动新的 Rhino 进程，
        /// 并用模态等待窗阻塞到该进程退出。返回是否成功启动。
        /// </summary>
        /// <param name="fileName">要打开的外部 3dm 完整路径。</param>
        /// <param name="error">输出：失败原因，成功时为空串。</param>
        /// <remarks>
        /// 副作用：启动外部进程并阻塞当前线程（ShowForm 是模态的）；WorkingDirectory 取目标文件所在目录。
        /// </remarks>
        static bool EditInNewInstanceOfRhinoWindows(string fileName, out string error)
        {
            string[] commandLineArgs = System.Environment.GetCommandLineArgs();
            if (commandLineArgs.Length < 1)
            {
                error = Localize.ErrorLaunchingRhino + "(GetCommandLineArgs)";
                return false;
            }
            ProcessStartInfo processStartInfo = new ProcessStartInfo
            {
                FileName = commandLineArgs[0],
                UseShellExecute = true,
                Arguments = "/NoSplash",
                Verb = "open",
                WorkingDirectory = (Path.GetDirectoryName(fileName) ?? Directory.GetCurrentDirectory())
            };
            for (int i = 1; i < commandLineArgs.Length; i++)
            {
                string text = commandLineArgs[i];
                if (text.StartsWith("/", StringComparison.Ordinal) && !text.Equals("/nosplash", StringComparison.OrdinalIgnoreCase))
                {
                    processStartInfo.Arguments = processStartInfo.Arguments + " " + text;
                }
            }
            processStartInfo.Arguments = processStartInfo.Arguments + " \"" + fileName.Trim('"') + "\"";
            System.Diagnostics.Process process = System.Diagnostics.Process.Start(processStartInfo);
            if (process == null || process.HasExited)
            {
                error = Localize.ErrorLaunchingRhino;
                return false;
            }
            error = "";
            LinkedBlock_ShellExecuteForm.ShowForm(process);
            return true;
        }
    }
}
