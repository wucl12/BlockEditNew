/*
 * 文件：BlockEditNew/Editor/EditorHelper/EscapeHelper.cs
 * 职责：把 Rhino 的全局 Esc 按键翻译成编辑态的「取消」或「保存」命令，并处理未处于编辑态时按下 Esc 的异常情况。
 * 全局位置：Process_Base.Init / InitFromCrash 每进入一层编辑事务就调用 RegisterEvent；ProcessStack.AfterStackCleared 在最后一层出栈时调用 CleanEvent。按键触发后先 Usage.Mark 统计，再以命令名执行 BlockCancelCommand / BlockSaveCommand，从而汇入常规的保存/取消流程。
 * 关键概念：ProcessStack.IsNotEmpty 表示是否处于编辑态；CustomSettings.EscCancel / EscSave 决定 Esc 的语义；Command.InCommand() 用于避免在其它命令执行期间重复触发。
 * 注意事项：这是 Rhino 进程级的全局事件，必须与 CleanEvent 成对，否则退出编辑后 Esc 仍会误触发；回调只转发命令，不直接改动文档。
 */
using System;
using BlockEditNew.Commands.EditorCommands;
using BlockEditNew.Editor.Stacks;
using BlockEditNew.Helper;
using BlockEditNew.Settings;
using BlockEditNew.UI.Elemets;
using Rhino;
using Rhino.Commands;

namespace BlockEditNew.Editor.EditorHelper
{
    /// <summary>
    /// Esc 键的全局转发器：处于编辑态时按设置把 Esc 解释为取消或保存，未处于编辑态时自行注销并打印警告。
    /// </summary>
    /// <remarks>
    /// 纯静态工具类，无实例状态；所有判断都基于 ProcessStack 与 SettingsManager 的当前值。
    /// </remarks>
    static class EscapeHelper
    {
        /// <summary>
        /// 订阅 RhinoApp.EscapeKeyPressed（先 -= 再 +=，确保多层编辑反复调用时只挂一次）。
        /// </summary>
        public static void RegisterEvent()
        {
            RhinoApp.EscapeKeyPressed -= EscapeKeyPressed;
            RhinoApp.EscapeKeyPressed += EscapeKeyPressed;
        }
        /// <summary>
        /// 注销 Esc 事件；由 ProcessStack.AfterStackCleared 在编辑栈清空时调用，防止退出编辑后 Esc 仍触发保存/取消。
        /// </summary>
        public static void CleanEvent()
        {
            RhinoApp.EscapeKeyPressed -= EscapeKeyPressed;
        }
        /// <summary>
        /// Esc 回调：处于编辑态且当前没有其它命令在执行时，按设置把 Esc 解释为取消（EscCancel）或保存（EscSave）并执行对应命令；
        /// 不在编辑态却收到回调时打印警告并自行注销，说明事件生命周期异常。
        /// </summary>
        static void EscapeKeyPressed(object sender, EventArgs e)
        {
            if (ProcessStack.IsNotEmpty)
            {
                if (!Command.InCommand())
                {
                    Process_Base process = ProcessStack.CurrentProcess;
                    if (SettingsManager.Get(CustomSettings.EscCancel))
                    {
                        Usage.Mark(ButtonType.CancelEsc);
                        RhinoApp.ExecuteCommand(process.Doc, BlockCancelCommand.Instance.EnglishName);
                        return;
                    }
                    if (SettingsManager.Get(CustomSettings.EscSave))
                    {
                        Usage.Mark(ButtonType.SaveEsc);
                        RhinoApp.ExecuteCommand(process.Doc, BlockSaveCommand.Instance.EnglishName);
                        return;
                    }
                }
            }
            else
            {
                RhinoApp.WriteLine("Block Edit Debug Warning: Escape didn't quit normally");
                RhinoApp.EscapeKeyPressed -= EscapeKeyPressed;
            }
        }
    }
}
