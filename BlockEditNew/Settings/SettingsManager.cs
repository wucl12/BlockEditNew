/*
 * 文件：BlockEditNew/Settings/SettingsManager.cs
 * 职责：用户设置的统一读写入口——把 CustomSettings 的枚举值当作行号，持久化为纯文本设置文件，并提供设置对话框。
 * 全局位置：UI/菜单与各命令通过 Get/Set 读取开关；BlockEditSettingsCommand 呼出 ShowSettingsDialog；设置项本身定义在 CustomSettings。
 * 关键概念：设置文件是按枚举值索引的文本行（NNN_true / NNN_false）；DefaultValue 的正负决定该项是否公开；BoolCaches 是进程内缓存，SettingsExpired 控制下次读取时重载。
 * 注意事项：枚举数值即持久化契约，只能追加、不能改序；Windows 路径为 %APPDATA%\McNeel\Rhinoceros\BlockEditNew\，macOS 为 ~/Library/Application Support/McNeel/Rhinoceros/BlockEditNew/。
 */
using BlockEditNew.Helper;
using Rhino;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BlockEditNew.Settings
{
    /// <summary>
    /// 用户设置的统一读写入口。设置以 <see cref="CustomSettings"/> 的枚举值作为行号，写入
    /// %APPDATA%\McNeel\Rhinoceros\BlockEditNew\BlockEditNewSettings.txt（macOS 路径见 <see cref="SettingFile"/>）。
    /// </summary>
    /// <remarks>
    /// 因为按索引落盘，任何枚举值变动都会让老用户的设置整体错位，属于不可逆契约。
    /// 读写在 <see cref="BoolCaches"/> 缓存上进行；SettingsExpired 为 true 时下一次读取会重载磁盘。
    /// </remarks>
    class SettingsManager
    {
        /// <summary>读取某个用户设置的布尔值（走内存缓存）。</summary>
        public static bool Get(CustomSettings setting)
        {
            return GetBool((int)setting);
        }
        /// <summary>
        /// 判断该设置是否应出现在设置对话框中：DefaultValue 为负数表示"内部或已废弃、不展示"；
        /// Rhino 9 起原生支持块内组，EnableGroupInBlockSaveChecker 不再有意义，也一并不展示。
        /// </summary>
        static bool IsPublicSetting(CustomSettings setting)
        {
            if (setting == CustomSettings.EnableGroupInBlockSaveChecker && CompatibleHelper.CanKeepGroupInBlock)
            {
                return false;
            }
            return DefaultValue[setting] > -1;
        }
        /// <summary>写入某个用户设置；<paramref name="writeNow"/> 为 false 时只更新缓存，供对话框批量修改后统一落盘。</summary>
        public static void Set(CustomSettings setting, bool value, bool writeNow = true)
        {
            SetBool((int)setting, value, writeNow);
        }
        /// <summary>弹出勾选式设置对话框，并按语言选择中/英标签；用户确认后批量写回。</summary>
        public static void ShowSettingsDialog(bool isEN)
        {
            string title = isEN ? "Block Edit Customize Settings" : "Block Edit 插件用户设置";
            string message = isEN ? "Check settings below" : "勾选自定义设置";
            List<CustomSettings> values = new List<CustomSettings>();
            List<bool> previousSettings = new List<bool>();
            foreach (CustomSettings setting in Enum.GetValues(typeof(CustomSettings)))
            {
                var t = IsPublicSetting(setting);
                if (t)
                {
                    values.Add(setting);
                    previousSettings.Add(Get(setting));
                }
            }
            bool[] currentSettings = Rhino.UI.Dialogs.ShowCheckListBox(title, message, values.Select(x => isEN ? ToEnglish[x] : ToChinese[x]).ToArray(), previousSettings);
            if (currentSettings != null)
            {
                for (int i = 0; i < currentSettings.Length; i++)
                {
                    if (i == currentSettings.Length - 1)
                        Set(values[i], currentSettings[i]);
                    else
                        Set(values[i], currentSettings[i], false);
                }
            }
        }
        /// <summary>公开设置项的英文标签；与 <see cref="ToChinese"/>、<see cref="DefaultValue"/> 三处需成对维护。</summary>
        static readonly Dictionary<CustomSettings, string> ToEnglish = new Dictionary<CustomSettings, string>()
        {
            {CustomSettings.MenuLevel_ShowSaveCancel,"[Cancel] / [Save] button on first level"},
            {CustomSettings.MenuLevel_ShowLockHide,"[Lock/Hide] button on first level"},
            {CustomSettings.MenuLevel_ShowAddRemove,"[Add] / [Cut] button on first level"},
            {CustomSettings.MenuLevel_ChangeOriginObject,"[Change Block Origin] button on first level"},
            {CustomSettings.MenuLevel_UniqueObject,"[Unique Block] button on first level"},
            {CustomSettings.Disable_GroupEdit_with_DoubleClick,"Disable double click to open group"},
            {CustomSettings.Disable_Save_with_DoubleClick,"Disable double click to save"},
            {CustomSettings.Disable_MenuButtons,"Disable buttons menu"},
            {CustomSettings.ShowSubBlockNames,"Show sub-block names"},
            {CustomSettings.EscCancel,"Use [Esc] button as cancel"},
            {CustomSettings.EscSave,"Use [Esc] button as save"},
            {CustomSettings.MenuFixedOnLeftCorner,"Fix menu preview at top-left corner" },
            {CustomSettings.MenuFixedOnRightCorner,"Fix menu preview at top-right corner" },
            {CustomSettings.DoubleWidthOfBoundaryCurve, "Double width of boundary curves"},
            {CustomSettings.ShowSameBlock_FeatureOn,  "Hide/Lock mode switch, add show same block mode"},
            {CustomSettings.ShowHiddenObjectWhenAddObject,"Show hidden object when adding to Block/Group"},
            {CustomSettings.DonateButtonOnFirstLevel, "I'm glad to see [DONATE] (^-^)"},
            {CustomSettings.PreviewButtonLargerScale, "Scale the buttons to be 1.3 times larger."},
            {CustomSettings.HideBoundingBoxBorderLines,"Hide the BoundingBox preview lines when editing" },
            {CustomSettings.TrimLongName,"Trim long name of block/group when preview"},
            {CustomSettings.CPlaneAlignWithBlock, "Align viewport CPlane with block reference plane when open a block."  },
            {CustomSettings.MenuLevel_CPlaneAlignButton, "[Align CPlane] button on first level" },
            {CustomSettings.EnableGroupInBlockSaveChecker, "Check groups inside block when saving." },
        };

        /// <summary>公开设置项的中文标签。</summary>
        static readonly Dictionary<CustomSettings, string> ToChinese = new Dictionary<CustomSettings, string>()
        {
            {CustomSettings.MenuLevel_ShowSaveCancel,"储存/取消按钮放在一级菜单"},
            {CustomSettings.MenuLevel_ShowLockHide,"切换隐藏/锁定按钮放在一级菜单"},
            {CustomSettings.MenuLevel_ShowAddRemove,"添加/移除物体按钮放在一级菜单"},
            {CustomSettings.MenuLevel_ChangeOriginObject,"修改图块原点按钮放在一级菜单"},
            {CustomSettings.MenuLevel_UniqueObject,"唯一图块按钮放在一级菜单"},
            {CustomSettings.Disable_GroupEdit_with_DoubleClick,"禁用双击打开组"},
            {CustomSettings.Disable_Save_with_DoubleClick,"禁用双击空白处保存"},
            {CustomSettings.Disable_MenuButtons,"不显示按钮菜单（无按钮模式）"},
            {CustomSettings.ShowSubBlockNames,"显示子图块名字"},
            {CustomSettings.EscCancel,"ESC键为取消"},
            {CustomSettings.EscSave,"ESC键为保存"},
            {CustomSettings.MenuFixedOnLeftCorner,"菜单显示固定在左上角" },
            {CustomSettings.MenuFixedOnRightCorner,"菜单显示固定在右上角" },
            {CustomSettings.DoubleWidthOfBoundaryCurve, "边界线加粗更显眼"},
            {CustomSettings.ShowSameBlock_FeatureOn, "Hide/Lock切换显示模式，增加相同图块显示"},
            {CustomSettings.ShowHiddenObjectWhenAddObject,"组/块内添加物体时，显示隐藏物体"},
            {CustomSettings.DonateButtonOnFirstLevel, "我很乐意显示【捐赠】按钮 (^-^)" },
            {CustomSettings.PreviewButtonLargerScale, "菜单按钮显示大1.3倍"},
            {CustomSettings.HideBoundingBoxBorderLines,"隐藏编辑时的范围框线" },
            {CustomSettings.TrimLongName,"图块/组名字过长时简略显示"},
            {CustomSettings.CPlaneAlignWithBlock, "打开图块时，自动将视图工作平面和图块对齐" },
            {CustomSettings.MenuLevel_CPlaneAlignButton, "工作平面对齐图块按钮放在一级菜单" },
            {CustomSettings.EnableGroupInBlockSaveChecker, "保存图块时检查是否有块内组。" },
        };

        /// <summary>
        /// Default true = 1
        /// Default false = 2  
        /// NotShow (true)= -1
        /// NotShow (false) = -2
        /// </summary>
        /// <summary>
        /// 设置项的默认值与是否公开：1/2 表示默认 true/false，-1/-2 表示不展示（内部用或已废弃，但必须保留占位以保证索引不错位）。
        /// </summary>
        static readonly Dictionary<CustomSettings, short> DefaultValue = new Dictionary<CustomSettings, short>()
        {
            {CustomSettings.MenuLevel_ShowSaveCancel,1},
            {CustomSettings.MenuLevel_ShowLockHide,1},
            {CustomSettings.MenuLevel_ShowAddRemove,2},
            {CustomSettings.MenuLevel_ChangeOriginObject,2},
            {CustomSettings.MenuLevel_UniqueObject,2},
            {CustomSettings.Disable_GroupEdit_with_DoubleClick,2},
            {CustomSettings.Disable_Save_with_DoubleClick,2},
            {CustomSettings.Disable_MenuButtons,2},
            {CustomSettings.TrimLongName,1},
            {CustomSettings.ShowSubBlockNames,2},
            {CustomSettings.EscCancel,2},
            {CustomSettings.EscSave,2},
            {CustomSettings.EditState_HiddenOrLock,-2},
            {CustomSettings.EditState_ShowSameBlockWhenHidden,-2},
            {CustomSettings.BlockEdit_AddIsCut,-2},
            {CustomSettings.MenuFixedOnLeftCorner,2 },
            {CustomSettings.MenuFixedOnRightCorner,2 },
            {CustomSettings.EnableGroupCancel,-1 }, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
            {CustomSettings.Disable_BlockAskHiddenLockObject, -1}, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
            {CustomSettings.DoubleWidthOfBoundaryCurve, 2},
            {CustomSettings.ShowHiddenObjectWhenAddObject,2 },
            {CustomSettings.ShowSameBlock_FeatureOn, 1},
            {CustomSettings.EnableGroupSaveWithLockHiddenObject,-1}, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除
            {CustomSettings.EnableSaveNothingAsDelete, -1}, // Disabled from 20251001, 为了保持 本地 settings 一致，不能删除  
            {CustomSettings.PreviewButtonLargerScale, 2},
            {CustomSettings.DonateButtonOnFirstLevel, 1 },
            {CustomSettings.HackNeededNotification_NeedToShowFirstTime,-1 },
            {CustomSettings.HideBoundingBoxBorderLines,2 },
            {CustomSettings.CPlaneAlignWithBlock, 2 },
            {CustomSettings.MenuLevel_CPlaneAlignButton, 2 },
            {CustomSettings.EnableGroupInBlockSaveChecker, 1 },
        };

        #region SettingReader

        /// <summary>缓存是否已过期：为 true 时下一次 GetBool 会从磁盘重载设置。</summary>
        static bool SettingsExpired = true;
        /// <summary>设置文件完整路径（按平台选择目录）；目录或文件不存在时尝试创建，失败返回空串。</summary>
        static string SettingFile
        {
            get
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "McNeel","Rhinoceros","BlockEditNew");
                if (Rhino.Runtime.HostUtils.RunningOnOSX)
                {
                    path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "McNeel", "Rhinoceros", "BlockEditNew");
                }
                if (!Directory.Exists(path))
                {
                    try
                    {
                        _ = Directory.CreateDirectory(path);
                    }
                    catch
                    {
                        return "";
                    }
                }
                string file = Path.Combine(path, "BlockEditNewSettings.txt");
                if (!File.Exists(file))
                {
                    try
                    {
                        File.WriteAllText(file, "", Encoding.UTF8);
                    }
                    catch
                    {
                        return "";
                    }
                }
                return file;
            }
        }
        /// <summary>保证"设置文件无法访问"的提示每个进程只弹一次。</summary>
        static bool alert = true;

        /// <summary>提示一次设置文件访问失败（仅在 <see cref="alert"/> 尚未消费时弹窗）。</summary>
        static void Alert(string file)
        {
            if (alert)
            {
                alert = false;
                _ = Rhino.UI.Dialogs.ShowMessage(Localize.CannotAccessSettingsFile + file, Localize.Error);
            }
        }
        /// <summary>从设置文件按行读取布尔值；行格式为 NNN_true / NNN_false，含下划线才视为有效行。</summary>
        static void ReadBools(bool[] bools)
        {
            string file = SettingFile;
            if (string.IsNullOrEmpty(file))
            {
                Alert(file);
                return;
            }
            try
            {
                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                int count = Math.Min(lines.Length, bools.Length);
                for (int i = 0; i < count; i++)
                {
                    if (lines[i].Contains('_'))
                    {
                        bools[i] = lines[i].EndsWith(true.ToString());
                    }
                }
            }
            catch
            {
                Alert(file);
                return;
            }
        }
        /// <summary>把全部布尔设置按 NNN_true / NNN_false 的格式写回设置文件。</summary>
        static void WriteBools(bool[] bools)
        {
            string file = SettingFile;
            if (string.IsNullOrEmpty(file))
            {
                Alert(file);
                return;
            }
            try
            {
                string[] strings = new string[bools.Length];
                for (int i = 0; i < bools.Length; i++)
                {
                    strings[i] = $"{i:d3}_{bools[i]}";
                }
                File.WriteAllLines(file, strings, Encoding.UTF8);
            }
            catch
            {
                Alert(file);
            }
        }
        /// <summary>进程内设置缓存；由 GetBool/SetBool 读写，SettingsExpired 时从磁盘重载。</summary>
        static readonly bool[] BoolCaches = GetDefaultValue();
        /// <summary>依据 <see cref="DefaultValue"/> 生成初始布尔数组（1/-1 视为 true，2/-2 视为 false）。</summary>
        static bool[] GetDefaultValue()
        {
            bool[] settings = DefaultValue.Select(x => false).ToArray();
            foreach (var kvp in DefaultValue)
            {
                bool defaultBool = Math.Abs(kvp.Value) == 1;
                settings[(int)kvp.Key] = defaultBool;
            }
            return settings;
        }
        /// <summary>读取缓存的底层实现；首次访问或缓存过期时先从磁盘重载。</summary>
        static bool GetBool(int key)
        {
            if (SettingsExpired)
            {
                SettingsExpired = false;
                ReadBools(BoolCaches);
            }
            return BoolCaches[key];
        }
        /// <summary>写缓存的底层实现；writeNow 为 true 时标记缓存过期并立即落盘。</summary>
        static void SetBool(int key, bool value, bool writeNow)
        {
            BoolCaches[key] = value;
            if (writeNow)
            {
                SettingsExpired = true;
                WriteBools(BoolCaches);
            }
        }
        #endregion
    }
}
