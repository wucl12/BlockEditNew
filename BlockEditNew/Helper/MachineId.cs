/*
 * 文件：BlockEditNew/Helper/MachineId.cs
 * 职责：机器码生成（旧 UserID 算法的原值），以及上报用的设备标识哈希。
 * 全局位置：UsageBootstrap 先调用 GetMachineID() 得到原值，再用 HashForReport() 转成 SHA-256 十六进制并填入 PluginStatsOptions.UserId；原始值不外发。
 * 关键概念：Windows 读注册表 MachineGuid（失败回退到 MachineId + 系统 UUID 的 MD5）；macOS 取序列号 + 硬件 UUID 后 MD5 成 GUID。发出去的只是原值的 SHA-256 十六进制（64 字符，不可还原）。
 * 注意事项：Windows 分支直接对注册表取值调用 ToString()，值缺失时会抛异常；调用方（UsageBootstrap）负责捕获并允许 UserId 为空。MD5/SHA-256 仅用于生成标识，不用于加密或安全。
 */
using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Management;

namespace BlockEditNew.Helper
{
    /// <summary>机器标识工具：生成稳定的伪匿名机器码。</summary>
    static class MachineId
    {
        /// <summary>按平台取得机器码：Windows 走注册表，macOS 走硬件序列号。</summary>
        public static string GetMachineID()
        {
            if (Rhino.Runtime.HostUtils.RunningOnWindows)
            {
                return GetMachineWin();
            }
            else
            {
                return GetMachineIDMac();
            }
        }

        /// <summary>把机器码转成上报用的设备标识：SHA-256 的十六进制小写（64 字符），不发送原值。</summary>
        public static string HashForReport(string machineId)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(machineId));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>Windows 机器码：优先读注册表 MachineGuid；失败则合并 MachineId 与系统 UUID 后 MD5 成 GUID。</summary>
        static string GetMachineWin()
        {
            // 这是一个弱化的版本，以兼容旧版
            Microsoft.Win32.RegistryKey key0 = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", false);
            if (key0 != null)
            {
                string ss = key0.GetValue("MachineGuid").ToString();
                key0.Dispose();
                return ss;
            }

            string machineGuid = GetRegistryValue(@"SOFTWARE\Microsoft\Cryptography", "MachineGuid");
            if (!string.IsNullOrEmpty(machineGuid)) return machineGuid;
            // 获取 MachineId
            string machineId = GetRegistryValue(@"SOFTWARE\Microsoft\SQMClient", "MachineId");

            string uuid = GetSystemUUID();

            // 合并所有信息
            StringBuilder combinedData = new StringBuilder();

            if (!string.IsNullOrEmpty(machineGuid))
            {
                combinedData.Append(machineGuid);
            }
            if (!string.IsNullOrEmpty(machineId))
            {
                combinedData.Append(machineId);
            }
            if (!string.IsNullOrEmpty(uuid))
            {
                combinedData.Append(uuid);
            }
            // 通过 MD5 哈希生成唯一的机器码
            return GenerateGuidFromString(combinedData.ToString());
        }

        /// <summary>通过 WMI 读取 Win32_ComputerSystemProduct 的 UUID。</summary>
        static string GetSystemUUID()
        {
            string uuid = string.Empty;
            using (ManagementClass mc = new ManagementClass("Win32_ComputerSystemProduct"))
            {
                using (ManagementObjectCollection moc = mc.GetInstances())
                {
                    foreach (ManagementObject mo in moc.Cast<ManagementObject>())
                    {
                        foreach (var val in mo.Properties)
                        {
                            if (val.Name == "UUID")
                            {
                                uuid = val.Value.ToString();
                                return uuid;
                            }
                        }
                    }
                }
            }
            return uuid;
        }

        /// <summary>读取 HKLM 下指定子键的字符串值；不存在返回 null。</summary>
        static string GetRegistryValue(string subKey, string valueName)
        {
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(subKey, false))
            {
                if (key != null)
                {
                    object value = key.GetValue(valueName);
                    if (value != null)
                    {
                        return value.ToString();
                    }
                }
            }
            return null;
        }

        /// <summary>macOS 机器码：序列号 + 硬件 UUID，合并后 MD5 成 GUID。</summary>
        static string GetMachineIDMac()
        {
            string combinedData = ExecuteTerminalCommandInMac("system_profiler SPHardwareDataType | awk '/Serial Number/ {print $4}'");
            combinedData += ExecuteTerminalCommandInMac("system_profiler SPHardwareDataType | grep 'Hardware UUID' | awk '{print $3}'");
            return GenerateGuidFromString(combinedData.ToString());
        }
        /// <summary>在 macOS 上执行 shell 命令并返回标准输出（用于读取硬件信息）。</summary>
        static string ExecuteTerminalCommandInMac(string command)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = "-c \"" + command + "\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8
                }
            };

            process.Start();
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();

            return string.IsNullOrEmpty(output) ? string.Empty : output;
        }
        /// <summary>把任意字符串 MD5 后转成确定性 GUID（仅用于生成标识，非安全用途）。</summary>
        public static string GenerateGuidFromString(string data)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hashBytes = md5.ComputeHash(Encoding.UTF8.GetBytes(data));
                Guid newGuid = new Guid(hashBytes);
                return newGuid.ToString();
            }
        }
    }
}
