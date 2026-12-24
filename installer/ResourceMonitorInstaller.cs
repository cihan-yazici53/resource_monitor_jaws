using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResourceMonitorInstaller
{
    internal sealed class JawsTarget
    {
        public string Version { get; set; }
        public string Language { get; set; }
        public string ProgramDir { get; set; }
        public string SCompilePath { get; set; }
        public string UserSettingsDir { get; set; }

        public override string ToString()
        {
            return string.Format("JAWS {0} ({1}) — {2}", Version, Language, UserSettingsDir);
        }
    }

    internal sealed class ShortcutEntry
    {
        public string Id { get; set; }
        public string ScriptName { get; set; }
        public string DisplayNameTr { get; set; }
        public string DisplayNameEn { get; set; }
        public string Key { get; set; }
        public string DefaultKey { get; set; }
        public bool IsLayer { get; set; }

        public string GetLabel(bool isTr)
        {
            return isTr ? DisplayNameTr : DisplayNameEn;
        }
    }

    internal static class IniNative
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WritePrivateProfileString(
            string lpAppName,
            string lpKeyName,
            string lpString,
            string lpFileName
        );

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetPrivateProfileString(
            string lpAppName,
            string lpKeyName,
            string lpDefault,
            StringBuilder lpReturnedString,
            uint nSize,
            string lpFileName
        );

        [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileStringW", CharSet = CharSet.Unicode)]
        private static extern uint GetPrivateProfileSectionKeys(
            string lpAppName,
            string lpKeyName,
            string lpDefault,
            [Out] char[] lpReturnedString,
            uint nSize,
            string lpFileName
        );

        internal static string ReadValue(string section, string key, string defVal, string path)
        {
            if (!File.Exists(path)) return defVal;
            StringBuilder sb = new StringBuilder(2048);
            GetPrivateProfileString(section, key, defVal, sb, (uint)sb.Capacity, path);
            return sb.ToString();
        }

        internal static void WriteValue(string section, string key, string value, string path)
        {
            if (File.Exists(path))
            {
                FileAttributes attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }
            }
            WritePrivateProfileString(section, key, value, path);
        }

        internal static void DeleteKey(string section, string key, string path)
        {
            if (File.Exists(path))
            {
                FileAttributes attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }
            }
            WritePrivateProfileString(section, key, null, path);
        }

        internal static string[] ReadSectionKeys(string section, string path)
        {
            if (!File.Exists(path)) return new string[0];
            char[] buffer = new char[32768];
            uint len = GetPrivateProfileSectionKeys(section, null, "", buffer, (uint)buffer.Length, path);
            if (len == 0) return new string[0];
            string raw = new string(buffer, 0, (int)len);
            return raw.Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }
    }

    internal static class KeyHelper
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKeyEx(uint uCode, uint uMapType, IntPtr dwhkl);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetKeyNameText(int lParam, StringBuilder lpString, int cchSize);

        public static string DetectOem3KeyName()
        {
            try
            {
                IntPtr hkl = GetKeyboardLayout(0);
                uint ch = MapVirtualKeyEx(0xC0, 2 /*MAPVK_VK_TO_CHAR*/, hkl);
                if (ch > 0 && ch < 128 && !char.IsControl((char)ch))
                {
                    char c = (char)ch;
                    if (c == '"' || c == '`') return c.ToString();
                }
                uint sc = MapVirtualKeyEx(0xC0, 0, hkl);
                if (sc != 0)
                {
                    StringBuilder sb = new StringBuilder(64);
                    if (GetKeyNameText((int)(sc << 16), sb, sb.Capacity) > 0)
                    {
                        string name = sb.ToString().Trim();
                        if (!string.IsNullOrEmpty(name)) return name;
                    }
                }
            }
            catch
            {
            }
            return "\"";
        }

        public static List<ShortcutEntry> CreateDefaultShortcuts()
        {
            return new List<ShortcutEntry>
            {
                new ShortcutEntry
                {
                    Id = "Dashboard",
                    ScriptName = "RMOpenDashboard",
                    DisplayNameTr = "Kaynak İzleme Kontrol Paneli (Tüm Özellikler Listesi)",
                    DisplayNameEn = "Resource Monitor Dashboard (All Features List)",
                    Key = "Alt+Shift+J",
                    DefaultKey = "Alt+Shift+J",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Settings",
                    ScriptName = "RMOpenSettings",
                    DisplayNameTr = "Kaynak İzleme Ayarlar Menüsü",
                    DisplayNameEn = "Resource Monitor Settings Menu",
                    Key = "Control+Alt+Shift+J",
                    DefaultKey = "Control+Alt+Shift+J",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Summary",
                    ScriptName = "RMAnnounceSummary",
                    DisplayNameTr = "Genel Kaynak Özeti (İsteğe Bağlı Doğrudan Kısayol)",
                    DisplayNameEn = "Overall Resource Summary (Optional Direct Key)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Cpu",
                    ScriptName = "RMAnnounceProcessor",
                    DisplayNameTr = "İşlemci (CPU) Yükü (İsteğe Bağlı)",
                    DisplayNameEn = "Processor (CPU) Load (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Ram",
                    ScriptName = "RMAnnounceMemory",
                    DisplayNameTr = "Bellek (RAM) Kullanımı (İsteğe Bağlı)",
                    DisplayNameEn = "Memory (RAM) Usage (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Drives",
                    ScriptName = "RMAnnounceDrives",
                    DisplayNameTr = "Disk / Sürücü Kullanımı (İsteğe Bağlı)",
                    DisplayNameEn = "Disk / Drive Usage (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Wifi",
                    ScriptName = "RMAnnounceWifi",
                    DisplayNameTr = "Wi-Fi Kablosuz Ağ Durumu (İsteğe Bağlı)",
                    DisplayNameEn = "Wi-Fi Wireless Network Status (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Os",
                    ScriptName = "RMAnnounceOsVersion",
                    DisplayNameTr = "İşletim Sistemi Sürümü (İsteğe Bağlı)",
                    DisplayNameEn = "OS Version (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Uptime",
                    ScriptName = "RMAnnounceUptime",
                    DisplayNameTr = "Sistem Çalışma Süresi (İsteğe Bağlı)",
                    DisplayNameEn = "System Uptime (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Gpu",
                    ScriptName = "RMAnnounceGpu",
                    DisplayNameTr = "GPU Kullanım ve Sıcaklığı (İsteğe Bağlı)",
                    DisplayNameEn = "GPU Usage and Temperature (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "GpuMem",
                    ScriptName = "RMAnnounceGpuMemory",
                    DisplayNameTr = "GPU Belleği VRAM (İsteğe Bağlı)",
                    DisplayNameEn = "GPU Memory VRAM (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Network",
                    ScriptName = "RMAnnounceNetwork",
                    DisplayNameTr = "Kablolu / Aktif Ağ ve Trafik (İsteğe Bağlı)",
                    DisplayNameEn = "Active Network & Traffic (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Power",
                    ScriptName = "RMAnnouncePower",
                    DisplayNameTr = "Güç ve Pil Durumu (İsteğe Bağlı)",
                    DisplayNameEn = "Power and Battery Status (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "TopProcs",
                    ScriptName = "RMAnnounceTopProcesses",
                    DisplayNameTr = "En Çok Kaynak Tüketen 3 Uygulama (İsteğe Bağlı)",
                    DisplayNameEn = "Top 3 Resource-Consuming Apps (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "HwTemps",
                    ScriptName = "RMAnnounceTemps",
                    DisplayNameTr = "Donanım Sıcaklıkları: GPU / Sistem (İsteğe Bağlı)",
                    DisplayNameEn = "Hardware Temperatures: GPU / System (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Fans",
                    ScriptName = "RMAnnounceFans",
                    DisplayNameTr = "Fan Hızları: RPM / % (İsteğe Bağlı)",
                    DisplayNameEn = "Fan Speeds: RPM / % (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = false
                },
                new ShortcutEntry
                {
                    Id = "Layer",
                    ScriptName = "RMLayer",
                    DisplayNameTr = "Komut Katmanı (İsteğe Bağlı)",
                    DisplayNameEn = "Command Layer (Optional)",
                    Key = "",
                    DefaultKey = "",
                    IsLayer = true
                }
            };
        }

        public static string NormalizeKeyString(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string clean = raw.Replace(" ", "");
            string[] parts = clean.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "";
            List<string> normalized = new List<string>(parts.Length);
            foreach (string p in parts)
            {
                string low = p.ToLowerInvariant();
                if (low == "ctrl" || low == "control") normalized.Add("Control");
                else if (low == "alt") normalized.Add("Alt");
                else if (low == "shift") normalized.Add("Shift");
                else if (low == "win" || low == "windows") normalized.Add("Windows");
                else if (low == "jawskey") normalized.Add("JAWSKey");
                else if (low == "insert" || low == "ins") normalized.Add("Insert");
                else if (p.Length == 1 && char.IsLetter(p[0])) normalized.Add(p.ToUpperInvariant());
                else normalized.Add(p);
            }
            return string.Join("+", normalized.ToArray());
        }

        public static string MirrorJawsKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (key.IndexOf("Insert+", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Regex.Replace(key, @"Insert\+", "JAWSKey+", RegexOptions.IgnoreCase);
            }
            if (key.IndexOf("JAWSKey+", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Regex.Replace(key, @"JAWSKey\+", "Insert+", RegexOptions.IgnoreCase);
            }
            return "";
        }

        public static string KeyEventToJawsString(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu
                || e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin
                || e.KeyCode == Keys.Insert)
            {
                return null;
            }
            List<string> mods = new List<string>();
            if (e.Control) mods.Add("Control");
            if (e.Alt) mods.Add("Alt");
            if (e.Shift) mods.Add("Shift");
            if ((Control.ModifierKeys & Keys.None) == 0 && IsInsertDown())
            {
                mods.Insert(0, "Insert");
            }

            string keyName = MapKeyCodeToJaws(e.KeyCode);
            if (string.IsNullOrEmpty(keyName) || mods.Count == 0) return null;
            mods.Add(keyName);
            return string.Join("+", mods.ToArray());
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private static bool IsInsertDown()
        {
            return (GetAsyncKeyState(0x2D /*VK_INSERT*/) & 0x8000) != 0;
        }

        private static string MapKeyCodeToJaws(Keys code)
        {
            if (code >= Keys.D0 && code <= Keys.D9) return ((char)('0' + (code - Keys.D0))).ToString();
            if (code >= Keys.A && code <= Keys.Z) return code.ToString();
            if (code >= Keys.F1 && code <= Keys.F12) return code.ToString();
            if (code == Keys.Oemtilde) return DetectOem3KeyName();
            if (code == Keys.Oem7) return "Apostrophe";
            if (code == Keys.OemMinus) return "dash";
            if (code == Keys.Oemplus) return "Equals";
            if (code == Keys.Oemcomma) return "Comma";
            if (code == Keys.OemPeriod) return "Period";
            if (code == Keys.OemQuestion) return "Slash";
            if (code == Keys.OemPipe) return "Backslash";
            if (code == Keys.OemSemicolon) return "SemiColon";
            if (code == Keys.Space) return "Space";
            if (code == Keys.Return) return "Enter";
            if (code == Keys.Back) return "Backspace";
            if (code == Keys.Tab) return "Tab";
            if (code == Keys.Escape) return "Escape";
            if (code == Keys.Up) return "UpArrow";
            if (code == Keys.Down) return "DownArrow";
            if (code == Keys.Left) return "LeftArrow";
            if (code == Keys.Right) return "RightArrow";
            if (code == Keys.Home) return "Home";
            if (code == Keys.End) return "End";
            if (code == Keys.PageUp) return "PageUp";
            if (code == Keys.PageDown) return "PageDown";
            if (code == Keys.Delete) return "Delete";
            return code.ToString();
        }
    }

    internal static class JawsDetector
    {
        private const int MinSupportedVersion = 2020;
        private const int MaxSupportedVersion = 2027;

        private static readonly HashSet<string> NonLanguageFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "notifications",
            "voiceprofiles",
            "init",
            "roaminguserfiles",
            "symboldescriptions"
        };

        public static List<JawsTarget> DetectTargets()
        {
            Dictionary<string, string> versionProgramDirs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            CollectFromRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, versionProgramDirs);
            CollectFromRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, versionProgramDirs);
            CollectFromProgramFiles(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), versionProgramDirs);
            CollectFromProgramFiles(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), versionProgramDirs);

            string appDataJaws = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Freedom Scientific",
                "JAWS"
            );
            string programDataJaws = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Freedom Scientific",
                "JAWS"
            );

            List<string> versions = new List<string>(versionProgramDirs.Keys);
            versions.Sort(CompareVersionDesc);

            List<JawsTarget> targets = new List<JawsTarget>();
            foreach (string ver in versions)
            {
                int verNum;
                if (int.TryParse(ver, out verNum))
                {
                    if (verNum < MinSupportedVersion || verNum > MaxSupportedVersion) continue;
                }

                string progDir = versionProgramDirs[ver];
                string scompile = Path.Combine(progDir, "scompile.exe");
                if (!File.Exists(scompile)) continue;

                string userSettingsRoot = Path.Combine(appDataJaws, ver, "Settings");
                string sharedScriptsRoot = Path.Combine(programDataJaws, ver, "Scripts");

                HashSet<string> langs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (Directory.Exists(userSettingsRoot))
                {
                    foreach (string dir in Directory.GetDirectories(userSettingsRoot))
                    {
                        string name = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(name) || NonLanguageFolders.Contains(name)) continue;
                        if (IsLikelyLanguageFolder(dir, Path.Combine(sharedScriptsRoot, name), name))
                        {
                            langs.Add(name);
                        }
                    }
                }

                if (Directory.Exists(sharedScriptsRoot))
                {
                    foreach (string dir in Directory.GetDirectories(sharedScriptsRoot))
                    {
                        string name = Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(name) && name.Length == 3 && !NonLanguageFolders.Contains(name))
                        {
                            langs.Add(name);
                        }
                    }
                }

                if (langs.Count == 0)
                {
                    langs.Add("enu");
                }

                List<string> sortedLangs = new List<string>(langs);
                sortedLangs.Sort(StringComparer.OrdinalIgnoreCase);

                foreach (string lang in sortedLangs)
                {
                    targets.Add(new JawsTarget
                    {
                        Version = ver,
                        Language = lang,
                        ProgramDir = progDir,
                        SCompilePath = scompile,
                        UserSettingsDir = Path.Combine(userSettingsRoot, lang)
                    });
                }
            }

            return targets;
        }

        private static bool IsLikelyLanguageFolder(string userLangDir, string sharedLangDir, string folderName)
        {
            if (Directory.Exists(sharedLangDir)) return true;
            if (folderName.Length == 3)
            {
                foreach (char c in folderName)
                {
                    if (!char.IsLetter(c)) return false;
                }
                return true;
            }
            return File.Exists(Path.Combine(userLangDir, "DEFAULT.JSS"))
                || File.Exists(Path.Combine(userLangDir, "DEFAULT.JKM"))
                || File.Exists(Path.Combine(userLangDir, "DEFAULT.JCF"));
        }

        private static void CollectFromRegistry(RegistryHive hive, RegistryView view, Dictionary<string, string> map)
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey jawsKey = baseKey.OpenSubKey(@"SOFTWARE\Freedom Scientific\JAWS"))
                {
                    if (jawsKey == null) return;
                    foreach (string subName in jawsKey.GetSubKeyNames())
                    {
                        using (RegistryKey sub = jawsKey.OpenSubKey(subName))
                        {
                            if (sub == null) continue;
                            string target = sub.GetValue("Target") as string;
                            if (string.IsNullOrWhiteSpace(target)) target = sub.GetValue("Path") as string;
                            AddIfValid(subName, target, map);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static void CollectFromProgramFiles(string programFilesDir, Dictionary<string, string> map)
        {
            if (string.IsNullOrWhiteSpace(programFilesDir)) return;
            string fsJaws = Path.Combine(programFilesDir, "Freedom Scientific", "JAWS");
            if (!Directory.Exists(fsJaws)) return;
            foreach (string dir in Directory.GetDirectories(fsJaws))
            {
                AddIfValid(Path.GetFileName(dir), dir, map);
            }
        }

        private static void AddIfValid(string version, string dir, Dictionary<string, string> map)
        {
            if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(dir)) return;
            string cleanDir = dir.TrimEnd('\\', '/');
            if (!File.Exists(Path.Combine(cleanDir, "scompile.exe"))) return;
            if (!map.ContainsKey(version)) map[version] = cleanDir;
        }

        private static int CompareVersionDesc(string a, string b)
        {
            double da, db;
            if (double.TryParse(a, out da) && double.TryParse(b, out db)) return db.CompareTo(da);
            return string.Compare(b, a, StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class InstallerCore
    {
        private const string BeginMarker = "; === Resource Monitor JAWS Begin ===";
        private const string EndMarker = "; === Resource Monitor JAWS End ===";

        public static readonly string[] PayloadFiles = new[]
        {
            "resource_monitor.jss",
            "resource_monitor.jsh",
            "resource_monitor.jsm",
            "resource_monitor.jsd",
            "resource_monitor_helper.exe",
            "resource_monitor_sensors.exe",
            "lhm_libs.zip",
            "connect.wav",
            "disconnect.wav",
            "README.md"
        };

        private static readonly string[] AllManagedScripts = new[]
        {
            "RMOpenDashboard",
            "RMAnnounceSummary",
            "RMAnnounceProcessor",
            "RMAnnounceMemory",
            "RMAnnounceDrives",
            "RMAnnounceWifi",
            "RMAnnounceOsVersion",
            "RMAnnounceUptime",
            "RMAnnounceGpu",
            "RMAnnounceGpuMemory",
            "RMAnnounceNetwork",
            "RMAnnouncePower",
            "RMAnnounceTopProcesses",
            "RMAnnounceTemps",
            "RMAnnounceFans",
            "RMExitLayer",
            "RMLayerHelp",
            "RMOpenSettings"
        };

        private static void WriteTextClearReadOnly(string path, string content, Encoding enc)
        {
            if (File.Exists(path))
            {
                FileAttributes attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
                }
            }
            File.WriteAllText(path, content, enc);
        }

        private static Encoding GetScriptEncoding(byte[] rawBytes)
        {
            if (rawBytes != null && rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF)
            {
                return new UTF8Encoding(true);
            }
            return Encoding.Default;
        }

        private static string ReadTextPreserveEncoding(string path, out Encoding enc)
        {
            byte[] raw = File.ReadAllBytes(path);
            enc = GetScriptEncoding(raw);
            if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
            {
                return enc.GetString(raw, 3, raw.Length - 3);
            }
            return enc.GetString(raw);
        }

        private static void EnsureBackup(string userDir)
        {
            string backupDir = Path.Combine(userDir, "ResourceMonitor_Backup");
            if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
            foreach (string fname in new[] { "DEFAULT.JSS", "DEFAULT.jsb", "DEFAULT.JKM", "DEFAULT.JSD", "resource_monitor.ini" })
            {
                string src = Path.Combine(userDir, fname);
                string dst = Path.Combine(backupDir, fname);
                if (File.Exists(src) && !File.Exists(dst)) File.Copy(src, dst, false);
            }
        }

        private static Dictionary<string, byte[]> SnapshotFiles(string userDir)
        {
            var snap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string fname in new[] { "DEFAULT.JSS", "DEFAULT.jsb", "DEFAULT.JKM", "DEFAULT.JSD" })
            {
                string p = Path.Combine(userDir, fname);
                snap[fname] = File.Exists(p) ? File.ReadAllBytes(p) : null;
            }
            return snap;
        }

        private static void RestoreSnapshot(string userDir, Dictionary<string, byte[]> snap)
        {
            foreach (var kv in snap)
            {
                string p = Path.Combine(userDir, kv.Key);
                if (kv.Value == null)
                {
                    if (File.Exists(p)) File.Delete(p);
                }
                else
                {
                    File.WriteAllBytes(p, kv.Value);
                }
            }
        }

        public static void StopHelperProcessesForDir(string userDir)
        {
            string normDir = Path.GetFullPath(userDir).TrimEnd('\\') + "\\";
            string exePath = Path.Combine(userDir, "resource_monitor_helper.exe");
            string iniPath = Path.Combine(userDir, "resource_monitor.ini");
            if (File.Exists(exePath))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = exePath,
                        Arguments = "--cmd stop --ini \"" + iniPath + "\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null) p.WaitForExit(1000);
                    }
                }
                catch
                {
                }
            }

            try
            {
                string sensorExe = Path.Combine(userDir, "resource_monitor_sensors.exe");
                if (File.Exists(sensorExe))
                {
                    ProcessStartInfo psiS = new ProcessStartInfo
                    {
                        FileName = sensorExe,
                        Arguments = "--stop",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (Process ps = Process.Start(psiS))
                    {
                        if (ps != null) ps.WaitForExit(1200);
                    }
                }
            }
            catch
            {
            }

            try
            {
                foreach (string procName in new[] { "resource_monitor_helper", "resource_monitor_sensors" })
                {
                    foreach (Process p in Process.GetProcessesByName(procName))
                    {
                        try
                        {
                            string pPath = p.MainModule != null ? Path.GetFullPath(p.MainModule.FileName) : "";
                            if (string.IsNullOrEmpty(pPath) || pPath.StartsWith(normDir, StringComparison.OrdinalIgnoreCase))
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                            }
                        }
                        catch
                        {
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
            }
            catch
            {
            }
        }

        public static void ExtractPayloads(string targetDir)
        {
            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
            Assembly asm = Assembly.GetExecutingAssembly();
            foreach (string fname in PayloadFiles)
            {
                using (Stream s = asm.GetManifestResourceStream(fname))
                {
                    if (s == null) throw new InvalidOperationException("Embedded payload missing: " + fname);
                    if (string.Equals(fname, "lhm_libs.zip", StringComparison.OrdinalIgnoreCase))
                    {
                        string lhmDir = Path.Combine(targetDir, "lhm");
                        if (!Directory.Exists(lhmDir)) Directory.CreateDirectory(lhmDir);
                        using (ZipArchive za = new ZipArchive(s, ZipArchiveMode.Read))
                        {
                            foreach (ZipArchiveEntry entry in za.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;
                                string dstDll = Path.Combine(lhmDir, entry.Name);
                                try
                                {
                                    entry.ExtractToFile(dstDll, true);
                                }
                                catch (IOException)
                                {
                                    // If an identical DLL is locked by another process, skip overwrite gracefully
                                    if (!File.Exists(dstDll)) throw;
                                }
                            }
                        }
                        continue;
                    }
                    string dst = Path.Combine(targetDir, fname);
                    using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        s.CopyTo(fs);
                    }
                }
            }
        }

        private static string CleanDefaultJss(string content)
        {
            string s = content;
            s = Regex.Replace(s, @"(?im)^\s*use\s+""resource_monitor\.jsb""[^\r\n]*\r?\n?", "");
            s = Regex.Replace(s, @"(?im)^\s*import\s+""resource_monitor\.jsd""[^\r\n]*\r?\n?", "");
            s = Regex.Replace(s, @"(?is)\r?\n?" + Regex.Escape(BeginMarker) + @".*?" + Regex.Escape(EndMarker) + @"\r?\n?", "\r\n");
            foreach (string scriptName in AllManagedScripts)
            {
                s = Regex.Replace(
                    s,
                    @"(?ims)\r?\n?^\s*Script\s+" + Regex.Escape(scriptName) + @"\s*\(\s*\).*?^\s*EndScript\s*\r?\n?",
                    "\r\n"
                );
            }
            return s;
        }

        private const string ChainedDefaultJsbName = "rm_chained_default.jsb";

        private static string BuildWrapperScriptBlock()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine(BeginMarker);
            sb.AppendLine("Script RMOpenDashboard ()");
            sb.AppendLine("    RMHandleOpenDashboard ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceSummary ()");
            sb.AppendLine("    RMHandleSummary ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceProcessor ()");
            sb.AppendLine("    RMHandleProcessor ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceMemory ()");
            sb.AppendLine("    RMHandleMemory ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceDrives ()");
            sb.AppendLine("    RMHandleDrives ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceWifi ()");
            sb.AppendLine("    RMHandleWifi ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceOsVersion ()");
            sb.AppendLine("    RMHandleOsVersion ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceUptime ()");
            sb.AppendLine("    RMHandleUptime ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceGpu ()");
            sb.AppendLine("    RMHandleGpu ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceGpuMemory ()");
            sb.AppendLine("    RMHandleGpuMemory ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceNetwork ()");
            sb.AppendLine("    RMHandleNetwork ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnouncePower ()");
            sb.AppendLine("    RMHandlePower ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceTopProcesses ()");
            sb.AppendLine("    RMHandleTopProcesses ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceTemps ()");
            sb.AppendLine("    RMHandleHardwareTemps ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMAnnounceFans ()");
            sb.AppendLine("    RMHandleFanSpeeds ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMExitLayer ()");
            sb.AppendLine("    RMHandleExitLayer ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMLayerHelp ()");
            sb.AppendLine("    RMHandleLayerHelp ()");
            sb.AppendLine("EndScript");
            sb.AppendLine();
            sb.AppendLine("Script RMOpenSettings ()");
            sb.AppendLine("    RMHandleOpenSettings ()");
            sb.AppendLine("EndScript");
            sb.AppendLine(EndMarker);
            return sb.ToString();
        }

        private static void PatchDefaultJss(string userDir)
        {
            string jssPath = Path.Combine(userDir, "DEFAULT.JSS");
            Encoding enc;
            string content;
            if (File.Exists(jssPath))
            {
                content = CleanDefaultJss(ReadTextPreserveEncoding(jssPath, out enc));
            }
            else
            {
                enc = Encoding.Default;
                content = "use \"default.jsb\"\r\n";
            }

            string useInsert = "use \"resource_monitor.jsb\"\r\nimport \"resource_monitor.jsd\"";
            MatchCollection useMatches = Regex.Matches(content, @"(?im)^\s*use\s+""[^""]+""[^\r\n]*");
            if (useMatches.Count > 0)
            {
                Match lastUse = useMatches[useMatches.Count - 1];
                content = content.Insert(lastUse.Index + lastUse.Length, "\r\n" + useInsert);
            }
            else
            {
                content = "use \"default.jsb\"\r\n" + useInsert + "\r\n\r\n" + content;
            }

            content = content.TrimEnd('\r', '\n') + BuildWrapperScriptBlock();
            WriteTextClearReadOnly(jssPath, content, enc);
        }

        private static void WriteChainedWrapperDefaultJss(string userDir)
        {
            string jssPath = Path.Combine(userDir, "DEFAULT.JSS");
            string header =
                "use \"" + ChainedDefaultJsbName + "\"\r\n" +
                "use \"resource_monitor.jsb\"\r\n" +
                "import \"resource_monitor.jsd\"\r\n";
            WriteTextClearReadOnly(jssPath, header + BuildWrapperScriptBlock(), Encoding.Default);
        }

        private static readonly string[] JkmKeySections = new[]
        {
            "Common Keys",
            "Desktop Keys",
            "Laptop Keys",
            "Classic Laptop Keys"
        };

        private static void RemoveManagedKeysFromJkm(string jkmPath)
        {
            if (!File.Exists(jkmPath)) return;
            HashSet<string> managed = new HashSet<string>(AllManagedScripts, StringComparer.OrdinalIgnoreCase);
            foreach (string section in JkmKeySections)
            {
                foreach (string key in IniNative.ReadSectionKeys(section, jkmPath))
                {
                    string val = IniNative.ReadValue(section, key, "", jkmPath);
                    if (managed.Contains(val))
                    {
                        IniNative.DeleteKey(section, key, jkmPath);
                    }
                }
            }
        }

        private static void WriteLayerBindings(string prefix, string jkmPath)
        {
            if (string.IsNullOrWhiteSpace(prefix)) return;
            IniNative.WriteValue("Common Keys", prefix + "&Space*", "RMAnnounceSummary", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&C*", "RMAnnounceProcessor", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&M*", "RMAnnounceMemory", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&D*", "RMAnnounceDrives", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&W*", "RMAnnounceWifi", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&O*", "RMAnnounceOsVersion", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&U*", "RMAnnounceUptime", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&G*", "RMAnnounceGpu", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&Shift+G*", "RMAnnounceGpuMemory", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&Escape", "RMExitLayer", jkmPath);
            IniNative.WriteValue("Common Keys", prefix + "&Shift+Slash*", "RMLayerHelp", jkmPath);
        }

        private static void PatchDefaultJkm(string userDir, List<ShortcutEntry> shortcuts, bool applyShortcuts)
        {
            if (!applyShortcuts) return;
            string jkmPath = Path.Combine(userDir, "DEFAULT.JKM");
            RemoveManagedKeysFromJkm(jkmPath);

            foreach (ShortcutEntry entry in shortcuts)
            {
                string norm = KeyHelper.NormalizeKeyString(entry.Key);
                if (string.IsNullOrEmpty(norm)) continue;
                string mirror = KeyHelper.MirrorJawsKey(norm);

                if (entry.IsLayer)
                {
                    WriteLayerBindings(norm, jkmPath);
                    if (!string.IsNullOrEmpty(mirror)) WriteLayerBindings(mirror, jkmPath);
                }
                else
                {
                    foreach (string sec in JkmKeySections)
                    {
                        IniNative.WriteValue(sec, norm, entry.ScriptName, jkmPath);
                        if (!string.IsNullOrEmpty(mirror))
                        {
                            IniNative.WriteValue(sec, mirror, entry.ScriptName, jkmPath);
                        }
                    }
                }
            }
        }

        private static string CleanDefaultJsd(string content)
        {
            string s = content;
            foreach (string scriptName in AllManagedScripts)
            {
                s = Regex.Replace(s, @"(?ims)^:script\s+" + Regex.Escape(scriptName) + @"\b.*?(?=^:(?:script|function)\s+|\z)", "");
            }
            // Remove any orphaned metadata lines (e.g. :SearchRank/:Synopsis/:Category) before the first :script/:function
            s = Regex.Replace(s, @"(?is)\A(?:(?!^:(?:script|function)\s+).)*", "", RegexOptions.Multiline);
            return s.TrimStart('\r', '\n');
        }

        private static void PatchDefaultJsd(string userDir)
        {
            string jsdPath = Path.Combine(userDir, "DEFAULT.JSD");
            Encoding enc = Encoding.Default;
            string existing = File.Exists(jsdPath)
                ? CleanDefaultJsd(ReadTextPreserveEncoding(jsdPath, out enc))
                : "";

            StringBuilder sb = new StringBuilder();
            AppendJsd(sb, "RMOpenDashboard", "Opens Resource Monitor dashboard dialog. Press Enter on any item to copy.");
            AppendJsd(sb, "RMAnnounceSummary", "Presents used RAM and average CPU load. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceProcessor", "Presents average CPU load and per-core load. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceMemory", "Presents physical and virtual memory usage. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceDrives", "Presents fixed, removable, and network drive usage. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceWifi", "Announces Wi-Fi SSID, signal strength, and security type. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceOsVersion", "Announces Windows version, architecture, and build. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceUptime", "Announces system uptime. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceGpu", "Announces GPU usage and temperature. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceGpuMemory", "Announces GPU memory (VRAM) usage. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceNetwork", "Announces active network adapter, speed, IP, and traffic. Press twice to copy.");
            AppendJsd(sb, "RMAnnouncePower", "Announces power, battery percentage, and power plan. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceTopProcesses", "Announces top 3 RAM and CPU consuming applications. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceTemps", "Announces GPU and available system temperatures. Press twice to copy.");
            AppendJsd(sb, "RMAnnounceFans", "Announces GPU and available system fan speeds (RPM and percentage). Press twice to copy.");
            AppendJsd(sb, "RMExitLayer", "Exits the Resource Monitor command layer.");
            AppendJsd(sb, "RMLayerHelp", "Announces Resource Monitor command layer keys.");
            AppendJsd(sb, "RMOpenSettings", "Opens Resource Monitor settings menu.");

            WriteTextClearReadOnly(jsdPath, sb.ToString() + existing, enc);
        }

        private static void AppendJsd(StringBuilder sb, string name, string synopsis)
        {
            sb.AppendLine(":script " + name);
            sb.AppendLine(":SearchRank 1");
            sb.AppendLine(":Synopsis " + synopsis);
            sb.AppendLine(":Category Resource Monitor");
            sb.AppendLine();
        }

        private static void ApplySettingsIni(string userDir, string languageCode, List<ShortcutEntry> shortcuts, bool forceDefaults)
        {
            string iniPath = Path.Combine(userDir, "resource_monitor.ini");
            if (forceDefaults || !File.Exists(iniPath))
            {
                IniNative.WriteValue("Settings", "GpuTempUnit", "celsius", iniPath);
                IniNative.WriteValue("Settings", "WifiStatusNotification", "both", iniPath);
                IniNative.WriteValue("Settings", "MemorySizeUnit", "alternative", iniPath);
                IniNative.WriteValue("Settings", "CopyFormat", "plain", iniPath);
                IniNative.WriteValue("Settings", "SoundEffects", "1", iniPath);
                IniNative.WriteValue("Settings", "AlertRamThreshold", "0", iniPath);
                IniNative.WriteValue("Settings", "AlertCpuThreshold", "0", iniPath);
                IniNative.WriteValue("Settings", "AlertDiskThreshold", "0", iniPath);
            }
            IniNative.WriteValue("Settings", "Language", string.IsNullOrEmpty(languageCode) ? "auto" : languageCode, iniPath);

            foreach (ShortcutEntry entry in shortcuts)
            {
                IniNative.WriteValue("DefaultShortcuts", entry.Id, entry.DefaultKey, iniPath);
            }
        }

        private static void SyncUiWithHelper(JawsTarget target)
        {
            string exePath = Path.Combine(target.UserSettingsDir, "resource_monitor_helper.exe");
            string iniPath = Path.Combine(target.UserSettingsDir, "resource_monitor.ini");
            string uiIniPath = Path.Combine(target.UserSettingsDir, "resource_monitor_ui.ini");
            if (!File.Exists(exePath)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = string.Format("--cmd sync-ui --ini \"{0}\" --ui-ini \"{1}\" --jaws-lang \"{2}\"", iniPath, uiIniPath, target.Language),
                    WorkingDirectory = target.UserSettingsDir,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(3000);
                }
            }
            catch
            {
            }
        }

        private static bool RunSCompileOnce(string scompilePath, string workingDir, string args, out string output)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = scompilePath,
                Arguments = args,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                output = (stdout + "\r\n" + stderr).Trim();
                return p.ExitCode == 0;
            }
        }

        private static bool RunSCompile(JawsTarget target, string jssFile, out string output)
        {
            if (RunSCompileOnce(target.SCompilePath, target.UserSettingsDir, "\"" + jssFile + "\"", out output))
            {
                return true;
            }

            // Fallback for secondary/non-active JAWS language folders where scompile.exe cannot resolve relative paths via active registry lang
            string stageDir = Path.Combine(Path.GetTempPath(), "RM_Compile_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Directory.CreateDirectory(stageDir);
                string sharedRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Freedom Scientific",
                    "JAWS",
                    target.Version,
                    "Scripts"
                );
                List<string> searchDirs = new List<string>();
                if (Directory.Exists(sharedRoot))
                {
                    searchDirs.Add(sharedRoot);
                    string langShared = Path.Combine(sharedRoot, target.Language);
                    if (Directory.Exists(langShared)) searchDirs.Add(langShared);
                    string enuShared = Path.Combine(sharedRoot, "enu");
                    if (Directory.Exists(enuShared)) searchDirs.Add(enuShared);
                }

                foreach (string sdir in searchDirs)
                {
                    foreach (string ext in new[] { "*.jsh", "*.jsm", "*.jsd", "*.jsb" })
                    {
                        foreach (string f in Directory.GetFiles(sdir, ext))
                        {
                            string dst = Path.Combine(stageDir, Path.GetFileName(f));
                            if (!File.Exists(dst)) File.Copy(f, dst, false);
                        }
                    }
                }

                foreach (string ext in new[] { "*.jss", "*.jsh", "*.jsm", "*.jsd", "*.jsb" })
                {
                    foreach (string f in Directory.GetFiles(target.UserSettingsDir, ext))
                    {
                        string dst = Path.Combine(stageDir, Path.GetFileName(f));
                        File.Copy(f, dst, true);
                    }
                }

                string stageOut;
                if (RunSCompileOnce(target.SCompilePath, stageDir, "--dir=. \"" + jssFile + "\"", out stageOut))
                {
                    string jsbName = Path.ChangeExtension(jssFile, ".jsb");
                    string compiledJsb = Path.Combine(stageDir, jsbName);
                    if (File.Exists(compiledJsb))
                    {
                        string dstJsb = Path.Combine(target.UserSettingsDir, jsbName);
                        if (File.Exists(dstJsb))
                        {
                            FileAttributes attrs = File.GetAttributes(dstJsb);
                            if ((attrs & FileAttributes.ReadOnly) != 0) File.SetAttributes(dstJsb, attrs & ~FileAttributes.ReadOnly);
                        }
                        File.Copy(compiledJsb, dstJsb, true);
                        output = stageOut;
                        return true;
                    }
                }
                output = output + "\r\n[StageFallback] " + stageOut;
                return false;
            }
            catch (Exception ex)
            {
                output = output + "\r\n[StageFallback] " + ex.Message;
                return false;
            }
            finally
            {
                try { if (Directory.Exists(stageDir)) Directory.Delete(stageDir, true); } catch { }
            }
        }

        public static bool InstallTarget(
            JawsTarget target,
            string languageCode,
            List<ShortcutEntry> shortcuts,
            bool applyShortcuts,
            bool forceDefaults,
            out string message)
        {
            if (!Directory.Exists(target.UserSettingsDir))
            {
                Directory.CreateDirectory(target.UserSettingsDir);
            }

            EnsureBackup(target.UserSettingsDir);
            var snap = SnapshotFiles(target.UserSettingsDir);

            try
            {
                StopHelperProcessesForDir(target.UserSettingsDir);
                ExtractPayloads(target.UserSettingsDir);
                PatchDefaultJss(target.UserSettingsDir);
                PatchDefaultJkm(target.UserSettingsDir, shortcuts, applyShortcuts);
                PatchDefaultJsd(target.UserSettingsDir);
                ApplySettingsIni(target.UserSettingsDir, languageCode, shortcuts, forceDefaults);
                SyncUiWithHelper(target);

                string out1;
                if (!RunSCompile(target, "resource_monitor.jss", out out1))
                {
                    RestoreSnapshot(target.UserSettingsDir, snap);
                    message = string.Format("JAWS {0} ({1}): resource_monitor.jss compile failed.\r\n{2}", target.Version, target.Language, out1);
                    return false;
                }

                string out2;
                if (!RunSCompile(target, "DEFAULT.JSS", out out2))
                {
                    // Legacy/localized JAWS packs (e.g. trk) may ship a precompiled DEFAULT.jsb whose 20,000-line DEFAULT.JSS
                    // references constants from an older JAWS version. Preserve the precompiled DEFAULT.jsb via chaining!
                    byte[] origJsbBytes = null;
                    if (snap.ContainsKey("DEFAULT.jsb")) origJsbBytes = snap["DEFAULT.jsb"];
                    string chainedJsbPath = Path.Combine(target.UserSettingsDir, ChainedDefaultJsbName);
                    if (origJsbBytes != null && origJsbBytes.Length > 0)
                    {
                        File.WriteAllBytes(chainedJsbPath, origJsbBytes);
                        WriteChainedWrapperDefaultJss(target.UserSettingsDir);
                        string out3;
                        if (RunSCompile(target, "DEFAULT.JSS", out out3))
                        {
                            message = string.Format("JAWS {0} ({1}): OK (chained precompiled DEFAULT.jsb)", target.Version, target.Language);
                            return true;
                        }
                        if (File.Exists(chainedJsbPath)) File.Delete(chainedJsbPath);
                        out2 = out2 + "\r\n[ChainedFallback] " + out3;
                    }

                    RestoreSnapshot(target.UserSettingsDir, snap);
                    message = string.Format("JAWS {0} ({1}): DEFAULT.JSS compile failed.\r\n{2}", target.Version, target.Language, out2);
                    return false;
                }

                message = string.Format("JAWS {0} ({1}): OK", target.Version, target.Language);
                return true;
            }
            catch (Exception ex)
            {
                RestoreSnapshot(target.UserSettingsDir, snap);
                message = string.Format("JAWS {0} ({1}): Error - {2}", target.Version, target.Language, ex.Message);
                return false;
            }
        }

        public static bool UninstallTarget(JawsTarget target, out string message)
        {
            if (!Directory.Exists(target.UserSettingsDir))
            {
                message = string.Format("JAWS {0} ({1}): Not installed.", target.Version, target.Language);
                return true;
            }

            try
            {
                StopHelperProcessesForDir(target.UserSettingsDir);

                string chainedJsbPath = Path.Combine(target.UserSettingsDir, ChainedDefaultJsbName);
                string jssPath = Path.Combine(target.UserSettingsDir, "DEFAULT.JSS");
                string jsbPath = Path.Combine(target.UserSettingsDir, "DEFAULT.jsb");
                string bakJssPath = Path.Combine(target.UserSettingsDir, "ResourceMonitor_Backup", "DEFAULT.JSS");

                if (File.Exists(chainedJsbPath))
                {
                    File.Copy(chainedJsbPath, jsbPath, true);
                    File.Delete(chainedJsbPath);
                    if (File.Exists(bakJssPath))
                    {
                        File.Copy(bakJssPath, jssPath, true);
                    }
                }
                else if (File.Exists(jssPath))
                {
                    Encoding enc;
                    string cleaned = CleanDefaultJss(ReadTextPreserveEncoding(jssPath, out enc)).Trim() + "\r\n";
                    WriteTextClearReadOnly(jssPath, cleaned, enc);
                    string outDef;
                    RunSCompile(target, "DEFAULT.JSS", out outDef);
                }

                string jkmPath = Path.Combine(target.UserSettingsDir, "DEFAULT.JKM");
                RemoveManagedKeysFromJkm(jkmPath);

                string jsdPath = Path.Combine(target.UserSettingsDir, "DEFAULT.JSD");
                if (File.Exists(jsdPath))
                {
                    Encoding enc;
                    string cleanedJsd = CleanDefaultJsd(ReadTextPreserveEncoding(jsdPath, out enc));
                    WriteTextClearReadOnly(jsdPath, cleanedJsd, enc);
                }

                foreach (string fname in PayloadFiles)
                {
                    string p = Path.Combine(target.UserSettingsDir, fname);
                    if (File.Exists(p)) File.Delete(p);
                }
                foreach (string extra in new[] { "resource_monitor.jsb", "resource_monitor.ini", "resource_monitor_ui.ini", "resource_monitor_result.ini" })
                {
                    string p = Path.Combine(target.UserSettingsDir, extra);
                    if (File.Exists(p)) File.Delete(p);
                }
                string lhmDir = Path.Combine(target.UserSettingsDir, "lhm");
                if (Directory.Exists(lhmDir))
                {
                    try { Directory.Delete(lhmDir, true); } catch { }
                }

                message = string.Format("JAWS {0} ({1}): Uninstalled.", target.Version, target.Language);
                return true;
            }
            catch (Exception ex)
            {
                message = string.Format("JAWS {0} ({1}): Uninstall error - {2}", target.Version, target.Language, ex.Message);
                return false;
            }
        }

        public static bool RunSelfTest(bool isTr, out string report)
        {
            StringBuilder sb = new StringBuilder();
            bool allOk = true;
            string tempDir = Path.Combine(Path.GetTempPath(), "RM_SelfTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            sb.AppendLine(isTr ? "=== Resource Monitor JAWS Sağlama Testi ===" : "=== Resource Monitor JAWS Self-Test ===");
            sb.AppendLine("OS: " + Environment.OSVersion + " | 64-bit OS: " + Environment.Is64BitOperatingSystem + " | Process 64-bit: " + Environment.Is64BitProcess);
            sb.AppendLine("ANSI CodePage: " + Encoding.Default.CodePage + " (" + Encoding.Default.EncodingName + ")");
            sb.AppendLine();

            try
            {
                // 1. WScript.Shell COM & Run() check
                bool wshOk = false;
                object wshObj = null;
                try
                {
                    Type wshType = Type.GetTypeFromProgID("WScript.Shell");
                    if (wshType != null)
                    {
                        wshObj = Activator.CreateInstance(wshType);
                        wshOk = wshObj != null;
                    }
                }
                catch { wshOk = false; }
                sb.AppendLine((wshOk ? "[OK] " : "[FAIL] ") + "COM WScript.Shell");
                if (!wshOk) allOk = false;

                // 2. FreedomSci.JawsApi COM check
                bool jawsComOk = false;
                try
                {
                    Type jType = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                    if (jType != null)
                    {
                        object jObj = Activator.CreateInstance(jType);
                        jawsComOk = jObj != null;
                        if (jObj != null) Marshal.FinalReleaseComObject(jObj);
                    }
                }
                catch { jawsComOk = false; }
                sb.AppendLine((jawsComOk ? "[OK] " : "[WARN] ") + "COM FreedomSci.JawsApi");

                // 3. Extract payloads & test helper --cmd all via WScript.Shell.Run + ANSI INI verification
                ExtractPayloads(tempDir);
                string helperExe = Path.Combine(tempDir, "resource_monitor_helper.exe");
                string ini = Path.Combine(tempDir, "resource_monitor.ini");
                string resIni = Path.Combine(tempDir, "resource_monitor_result.ini");
                string uiIni = Path.Combine(tempDir, "resource_monitor_ui.ini");

                int exitCode = -1;
                string cmdLine = string.Format("\"{0}\" --cmd all --ini \"{1}\" --out \"{2}\" --ui-ini \"{3}\" --jaws-lang enu", helperExe, ini, resIni, uiIni);
                if (wshObj != null)
                {
                    try
                    {
                        object rc = wshObj.GetType().InvokeMember(
                            "Run",
                            BindingFlags.InvokeMethod,
                            null,
                            wshObj,
                            new object[] { cmdLine, 0, true }
                        );
                        exitCode = Convert.ToInt32(rc);
                    }
                    catch (Exception wex)
                    {
                        sb.AppendLine("[FAIL] WScript.Shell.Run threw: " + wex.Message);
                    }
                    finally
                    {
                        Marshal.FinalReleaseComObject(wshObj);
                        wshObj = null;
                    }
                }
                else
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = helperExe,
                        Arguments = string.Format("--cmd all --ini \"{0}\" --out \"{1}\" --ui-ini \"{2}\" --jaws-lang enu", ini, resIni, uiIni),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using (Process p = Process.Start(psi))
                    {
                        if (p != null) { p.WaitForExit(10000); exitCode = p.ExitCode; }
                    }
                }

                string statusVal = IniNative.ReadValue("All", "Status", "", resIni);
                bool helperOk = (exitCode == 0 && statusVal == "OK");
                sb.AppendLine((helperOk ? "[OK] " : "[FAIL] ") + "Helper --cmd all via WScript.Shell (Exit=" + exitCode + ", Status=" + statusVal + ")");
                if (!helperOk) allOk = false;

                if (helperOk)
                {
                    int cnt = 0;
                    int.TryParse(IniNative.ReadValue("All", "Count", "0", resIni), out cnt);
                    for (int i = 1; i <= Math.Min(cnt, 20); i++)
                    {
                        string item = IniNative.ReadValue("All", "Item" + i, "", resIni);
                        sb.AppendLine("   " + i + ". " + item);
                    }
                }

                // 4. Running JAWS processes & Targets detailed verification
                DateTime? jfwStartTime = null;
                sb.AppendLine();
                try
                {
                    Process[] jfwProcs = Process.GetProcessesByName("jfw");
                    sb.AppendLine("Running jfw.exe processes: " + jfwProcs.Length);
                    foreach (Process jp in jfwProcs)
                    {
                        try
                        {
                            string jPath = jp.MainModule != null ? jp.MainModule.FileName : "?";
                            DateTime st = jp.StartTime;
                            if (!jfwStartTime.HasValue || st < jfwStartTime.Value) jfwStartTime = st;
                            sb.AppendLine("   PID=" + jp.Id + " Started=" + st.ToString("HH:mm:ss") + " Path=" + jPath);
                        }
                        catch { }
                        finally { jp.Dispose(); }
                    }
                }
                catch { }

                List<JawsTarget> targets = JawsDetector.DetectTargets();
                sb.AppendLine();
                sb.AppendLine((targets.Count > 0 ? "[OK] " : "[FAIL] ") + "JAWS Targets (2020-2027): " + targets.Count);
                if (targets.Count == 0) allOk = false;
                foreach (JawsTarget t in targets)
                {
                    string rmJsb = Path.Combine(t.UserSettingsDir, "resource_monitor.jsb");
                    string defJsb = Path.Combine(t.UserSettingsDir, "DEFAULT.jsb");
                    string defJss = Path.Combine(t.UserSettingsDir, "DEFAULT.JSS");
                    string defJkm = Path.Combine(t.UserSettingsDir, "DEFAULT.JKM");
                    string tResIni = Path.Combine(t.UserSettingsDir, "resource_monitor_result.ini");

                    bool hasJsb = File.Exists(rmJsb) && File.Exists(defJsb);
                    string dashKey = "";
                    foreach (string sec in JkmKeySections)
                    {
                        foreach (string k in IniNative.ReadSectionKeys(sec, defJkm))
                        {
                            if (string.Equals(IniNative.ReadValue(sec, k, "", defJkm), "RMOpenDashboard", StringComparison.OrdinalIgnoreCase))
                            {
                                dashKey = k + " [" + sec + "]";
                                break;
                            }
                        }
                        if (!string.IsNullOrEmpty(dashKey)) break;
                    }
                    bool hasJssHook = File.Exists(defJss) && File.ReadAllText(defJss).IndexOf("RMOpenDashboard", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool needRestart = hasJsb && jfwStartTime.HasValue && File.GetLastWriteTime(defJsb) > jfwStartTime.Value;
                    string diagStep = IniNative.ReadValue("Diag", "Step", "(never triggered)", tResIni);

                    sb.AppendLine(string.Format(
                        "   - {0}\r\n     Jsb={1} | JssHook={2} | Key={3} | NeedRestart={4} | LastTrace={5}",
                        t,
                        hasJsb,
                        hasJssHook,
                        string.IsNullOrEmpty(dashKey) ? "MISSING" : dashKey,
                        needRestart,
                        diagStep
                    ));
                }
            }
            catch (Exception ex)
            {
                allOk = false;
                sb.AppendLine("[FAIL] Exception: " + ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }

            sb.AppendLine();
            sb.AppendLine(allOk
                ? (isTr ? "SONUÇ: Tüm sistem kontrolleri BAŞARILI." : "RESULT: All system checks PASSED.")
                : (isTr ? "SONUÇ: Bazı kontrollerde HATA tespit edildi." : "RESULT: Some checks FAILED."));
            report = sb.ToString();
            return allOk;
        }
    }

    internal sealed class ShortcutCaptureDialog : Form
    {
        public string CapturedKey { get; private set; }
        private readonly Label _lblHint;
        private readonly bool _isTr;

        public ShortcutCaptureDialog(string cmdName, bool isTr)
        {
            _isTr = isTr;
            Text = isTr ? "Kısayol Tuşu Yakala" : "Capture Shortcut Key";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            ClientSize = new Size(440, 140);
            Font = new Font("Segoe UI", 10f);

            _lblHint = new Label
            {
                Text = isTr
                    ? string.Format("{0} için yeni kısayol tuşuna basın...\r\n(İptal etmek için Esc tuşuna basın)", cmdName)
                    : string.Format("Press the new shortcut key for {0}...\r\n(Press Escape to cancel)", cmdName),
                AccessibleName = isTr ? "Kısayol yakalama yönergesi" : "Shortcut capture prompt",
                Location = new Point(16, 20),
                Size = new Size(408, 60),
                TabIndex = 0
            };

            Button btnCancel = new Button
            {
                Text = isTr ? "&İptal" : "&Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(324, 94),
                Size = new Size(100, 32),
                TabIndex = 1
            };

            Controls.Add(_lblHint);
            Controls.Add(btnCancel);
            CancelButton = btnCancel;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            KeyEventArgs args = new KeyEventArgs(keyData);
            string jawsKey = KeyHelper.KeyEventToJawsString(args);
            if (!string.IsNullOrEmpty(jawsKey))
            {
                CapturedKey = jawsKey;
                DialogResult = DialogResult.OK;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    internal sealed class ShortcutEditorForm : Form
    {
        private readonly List<ShortcutEntry> _entries;
        private readonly bool _isTr;
        private readonly ListBox _lstCommands;
        private readonly TextBox _txtKey;
        private readonly Button _btnCapture;
        private readonly Button _btnApplyKey;
        private readonly Button _btnResetAll;
        private readonly Button _btnOk;

        public ShortcutEditorForm(List<ShortcutEntry> entries, bool isTr)
        {
            _entries = entries;
            _isTr = isTr;

            Text = isTr ? "Kısayol Tuşlarını Özelleştir" : "Customize Shortcuts";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(640, 440);
            Font = new Font("Segoe UI", 10f);

            Label lblList = new Label
            {
                Text = isTr ? "&Komutlar ve atanmış kısayollar:" : "&Commands and assigned shortcuts:",
                Location = new Point(16, 14),
                Size = new Size(608, 22),
                TabIndex = 0
            };

            _lstCommands = new ListBox
            {
                AccessibleName = isTr ? "Komut listesi" : "Command list",
                Location = new Point(16, 40),
                Size = new Size(608, 250),
                TabIndex = 1
            };
            _lstCommands.SelectedIndexChanged += (s, e) => LoadSelectedKey();

            Label lblKey = new Label
            {
                Text = isTr ? "&Seçili komutun kısayolu:" : "&Selected command shortcut:",
                Location = new Point(16, 304),
                Size = new Size(210, 24),
                TabIndex = 2
            };

            _txtKey = new TextBox
            {
                AccessibleName = isTr ? "Kısayol metni" : "Shortcut text",
                Location = new Point(230, 302),
                Size = new Size(250, 26),
                TabIndex = 3
            };

            _btnApplyKey = new Button
            {
                Text = isTr ? "&Uygula" : "&Apply",
                Location = new Point(490, 300),
                Size = new Size(134, 30),
                TabIndex = 4
            };
            _btnApplyKey.Click += OnApplyKeyClick;

            _btnCapture = new Button
            {
                Text = isTr ? "&Tuşa Basarak Yakala..." : "&Capture Key...",
                Location = new Point(16, 344),
                Size = new Size(200, 32),
                TabIndex = 5
            };
            _btnCapture.Click += OnCaptureClick;

            _btnResetAll = new Button
            {
                Text = isTr ? "&Varsayılanlara Sıfırla" : "&Reset All to Defaults",
                Location = new Point(226, 344),
                Size = new Size(200, 32),
                TabIndex = 6
            };
            _btnResetAll.Click += OnResetAllClick;

            _btnOk = new Button
            {
                Text = isTr ? "&Tamam" : "&OK",
                DialogResult = DialogResult.OK,
                Location = new Point(504, 392),
                Size = new Size(120, 34),
                TabIndex = 7
            };

            Controls.Add(lblList);
            Controls.Add(_lstCommands);
            Controls.Add(lblKey);
            Controls.Add(_txtKey);
            Controls.Add(_btnApplyKey);
            Controls.Add(_btnCapture);
            Controls.Add(_btnResetAll);
            Controls.Add(_btnOk);

            AcceptButton = _btnOk;
            CancelButton = _btnOk;

            RefreshList(0);
        }

        private void RefreshList(int selectIdx)
        {
            _lstCommands.Items.Clear();
            string emptyLbl = _isTr ? "(Atanmamış)" : "(Unassigned)";
            foreach (ShortcutEntry e in _entries)
            {
                string keyDisp = string.IsNullOrWhiteSpace(e.Key) ? emptyLbl : e.Key;
                _lstCommands.Items.Add(string.Format("{0}: {1}", e.GetLabel(_isTr), keyDisp));
            }
            if (_lstCommands.Items.Count > 0)
            {
                _lstCommands.SelectedIndex = Math.Max(0, Math.Min(selectIdx, _lstCommands.Items.Count - 1));
            }
        }

        private void LoadSelectedKey()
        {
            int idx = _lstCommands.SelectedIndex;
            if (idx >= 0 && idx < _entries.Count)
            {
                _txtKey.Text = _entries[idx].Key;
            }
        }

        private void OnApplyKeyClick(object sender, EventArgs e)
        {
            int idx = _lstCommands.SelectedIndex;
            if (idx < 0 || idx >= _entries.Count) return;

            if (string.IsNullOrWhiteSpace(_txtKey.Text))
            {
                _entries[idx].Key = "";
                RefreshList(idx);
                return;
            }

            string norm = KeyHelper.NormalizeKeyString(_txtKey.Text);
            if (string.IsNullOrEmpty(norm) || (norm.IndexOf('+') < 0 && norm.IndexOf('&') < 0))
            {
                MessageBox.Show(
                    this,
                    _isTr
                        ? "Geçersiz kısayol biçimi. Örnek: Insert+Shift+1 veya Control+Alt+R"
                        : "Invalid shortcut format. Example: Insert+Shift+1 or Control+Alt+R",
                    _isTr ? "Hata" : "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                if (i != idx && string.Equals(_entries[i].Key, norm, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        this,
                        _isTr
                            ? "Bu kısayol zaten şu komuta atanmış: " + _entries[i].GetLabel(_isTr)
                            : "This shortcut is already assigned to: " + _entries[i].GetLabel(_isTr),
                        _isTr ? "Çakışma" : "Conflict",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    return;
                }
            }

            _entries[idx].Key = norm;
            RefreshList(idx);
        }

        private void OnCaptureClick(object sender, EventArgs e)
        {
            int idx = _lstCommands.SelectedIndex;
            if (idx < 0 || idx >= _entries.Count) return;
            using (var dlg = new ShortcutCaptureDialog(_entries[idx].GetLabel(_isTr), _isTr))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.CapturedKey))
                {
                    _txtKey.Text = dlg.CapturedKey;
                    OnApplyKeyClick(sender, e);
                }
            }
        }

        private void OnResetAllClick(object sender, EventArgs e)
        {
            foreach (ShortcutEntry entry in _entries)
            {
                entry.Key = entry.DefaultKey;
            }
            RefreshList(_lstCommands.SelectedIndex);
        }
    }

    internal sealed class CompletionForm : Form
    {
        public CompletionForm(string summaryText, bool isTr)
        {
            Text = isTr ? "Resource Monitor — Kurulum Tamamlandı" : "Resource Monitor — Installation Complete";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(640, 460);
            Font = new Font("Segoe UI", 10f);

            Label lblHead = new Label
            {
                Text = isTr
                    ? "Kurulum tamamlandı! Kısayol tuşları ve kullanım özeti:"
                    : "Installation complete! Shortcut keys and usage summary:",
                Location = new Point(16, 14),
                Size = new Size(608, 24),
                TabIndex = 0
            };

            TextBox txtSummary = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                Text = summaryText,
                AccessibleName = isTr ? "Kurulum özeti" : "Installation summary",
                Location = new Point(16, 44),
                Size = new Size(608, 360),
                TabIndex = 1
            };

            Button btnOk = new Button
            {
                Text = isTr ? "&Tamam" : "&OK",
                DialogResult = DialogResult.OK,
                Location = new Point(524, 414),
                Size = new Size(100, 34),
                TabIndex = 2
            };

            Controls.Add(lblHead);
            Controls.Add(txtSummary);
            Controls.Add(btnOk);
            AcceptButton = btnOk;
            CancelButton = btnOk;

            Shown += delegate
            {
                txtSummary.Focus();
                txtSummary.SelectionStart = 0;
                txtSummary.SelectionLength = 0;
            };
        }
    }

    internal sealed class MainInstallerForm : Form
    {
        private sealed class LangOption
        {
            public string Code;
            public string Label;
            public override string ToString() { return Label; }
        }

        private readonly bool _isTr;
        private readonly CheckedListBox _chkTargets;
        private readonly ComboBox _cmbLanguage;
        private readonly CheckBox _chkApplyShortcuts;
        private readonly CheckBox _chkForceDefaults;
        private readonly Button _btnCustomizeShortcuts;
        private readonly TextBox _txtStatus;
        private readonly Button _btnInstall;
        private readonly Button _btnUninstall;
        private readonly Button _btnSelfTest;
        private readonly Button _btnClose;
        private readonly List<ShortcutEntry> _shortcuts;

        public MainInstallerForm()
        {
            _isTr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase);
            _shortcuts = KeyHelper.CreateDefaultShortcuts();

            Text = _isTr
                ? "Resource Monitor (Kaynak İzleme) — JAWS Script Kurulumu"
                : "Resource Monitor — JAWS Script Installer";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(680, 520);
            Font = new Font("Segoe UI", 10f);

            Label lblIntro = new Label
            {
                Text = _isTr
                    ? "NVDA Resource Monitor eklentisinin tüm özelliklerini JAWS (2020–2027, tüm diller) için kurun ve kısayolları özelleştirin:"
                    : "Install all Resource Monitor features for JAWS (2020–2027, all languages) and customize shortcuts:",
                Location = new Point(16, 14),
                Size = new Size(648, 38),
                TabIndex = 0
            };

            Label lblList = new Label
            {
                Text = _isTr ? "&Algılanan JAWS sürümleri ve dilleri (2020–2027):" : "&Detected JAWS versions and languages (2020–2027):",
                Location = new Point(16, 56),
                Size = new Size(400, 22),
                TabIndex = 1
            };

            _chkTargets = new CheckedListBox
            {
                CheckOnClick = true,
                AccessibleName = _isTr ? "Algılanan JAWS sürümleri ve dilleri" : "Detected JAWS versions and languages",
                Location = new Point(16, 80),
                Size = new Size(648, 130),
                TabIndex = 2
            };

            Label lblLang = new Label
            {
                Text = _isTr ? "&Script dili:" : "&Script language:",
                Location = new Point(16, 222),
                Size = new Size(140, 24),
                TabIndex = 3
            };

            _cmbLanguage = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = _isTr ? "Script dili" : "Script language",
                Location = new Point(160, 220),
                Size = new Size(504, 28),
                TabIndex = 4
            };
            PopulateLanguages();

            _chkApplyShortcuts = new CheckBox
            {
                Text = _isTr
                    ? "&Kısayolları ata / güncelle (Alt+Shift+J Panel, Ctrl+Alt+Shift+J Ayarlar)"
                    : "&Assign / update shortcuts (Alt+Shift+J Dashboard, Ctrl+Alt+Shift+J Settings)",
                Checked = true,
                Location = new Point(16, 254),
                Size = new Size(442, 36),
                TabIndex = 5
            };

            _btnCustomizeShortcuts = new Button
            {
                Text = _isTr ? "Kısayolları &Özelleştir..." : "&Customize Shortcuts...",
                Location = new Point(464, 256),
                Size = new Size(200, 32),
                TabIndex = 6
            };
            _btnCustomizeShortcuts.Click += OnCustomizeShortcutsClick;

            _chkForceDefaults = new CheckBox
            {
                Text = _isTr
                    ? "&Varsayılan ayarları uygula (Santigrat, Wi-Fi bildirim+ses, Alternatif boyut birimi)"
                    : "&Apply default settings (Celsius, Wi-Fi message and sound, Alternative size notation)",
                Checked = true,
                Location = new Point(16, 294),
                Size = new Size(648, 28),
                TabIndex = 7
            };

            _txtStatus = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                AccessibleName = _isTr ? "Kurulum durumu" : "Installation status",
                Location = new Point(16, 330),
                Size = new Size(648, 124),
                TabIndex = 8
            };

            _btnInstall = new Button
            {
                Text = _isTr ? "&Kur / Güncelle" : "&Install / Update",
                Location = new Point(16, 470),
                Size = new Size(160, 36),
                TabIndex = 9
            };
            _btnInstall.Click += OnInstallClick;

            _btnUninstall = new Button
            {
                Text = _isTr ? "K&aldır" : "&Uninstall",
                Location = new Point(186, 470),
                Size = new Size(120, 36),
                TabIndex = 10
            };
            _btnUninstall.Click += OnUninstallClick;

            _btnSelfTest = new Button
            {
                Text = _isTr ? "&Sağlama Testi" : "&Self-Test",
                Location = new Point(316, 470),
                Size = new Size(140, 36),
                TabIndex = 11
            };
            _btnSelfTest.Click += OnSelfTestClick;

            _btnClose = new Button
            {
                Text = _isTr ? "K&apat" : "&Close",
                DialogResult = DialogResult.Cancel,
                Location = new Point(544, 470),
                Size = new Size(120, 36),
                TabIndex = 12
            };
            _btnClose.Click += delegate { Close(); };

            Controls.Add(lblIntro);
            Controls.Add(lblList);
            Controls.Add(_chkTargets);
            Controls.Add(lblLang);
            Controls.Add(_cmbLanguage);
            Controls.Add(_chkApplyShortcuts);
            Controls.Add(_btnCustomizeShortcuts);
            Controls.Add(_chkForceDefaults);
            Controls.Add(_txtStatus);
            Controls.Add(_btnInstall);
            Controls.Add(_btnUninstall);
            Controls.Add(_btnSelfTest);
            Controls.Add(_btnClose);

            AcceptButton = _btnInstall;
            CancelButton = _btnClose;

            LoadTargets();
        }

        private void PopulateLanguages()
        {
            _cmbLanguage.Items.Add(new LangOption
            {
                Code = "auto",
                Label = _isTr ? "Otomatik (JAWS / Windows diline göre)" : "Auto (Match JAWS / Windows language)"
            });

            string[,] langs = new string[,]
            {
                { "en", "English [en]" },
                { "tr", "Türkçe [tr]" },
                { "an", "Aragonés [an]" },
                { "ar", "العربية [ar]" },
                { "bg", "Български [bg]" },
                { "da", "Dansk [da]" },
                { "de", "Deutsch [de]" },
                { "de_CH", "Deutsch (Schweiz) [de_CH]" },
                { "es", "Español [es]" },
                { "es_CO", "Español (Colombia) [es_CO]" },
                { "fa", "فارسی [fa]" },
                { "fi", "Suomi [fi]" },
                { "fr", "Français [fr]" },
                { "gl", "Galego [gl]" },
                { "he", "עברית [he]" },
                { "hr", "Hrvatski [hr]" },
                { "hu", "Magyar [hu]" },
                { "it", "Italiano [it]" },
                { "ja", "日本語 [ja]" },
                { "kmr", "Kurmancî [kmr]" },
                { "ko", "한국어 [ko]" },
                { "ne", "नेपाली [ne]" },
                { "nl", "Nederlands [nl]" },
                { "pl", "Polski [pl]" },
                { "pt_BR", "Português (Brasil) [pt_BR]" },
                { "pt_PT", "Português (Portugal) [pt_PT]" },
                { "ro", "Română [ro]" },
                { "ru", "Русский [ru]" },
                { "sk", "Slovenčina [sk]" },
                { "sl", "Slovenščina [sl]" },
                { "sr", "Српски [sr]" },
                { "ta", "தமிழ் [ta]" },
                { "uk", "Українська [uk]" },
                { "vi", "Tiếng Việt [vi]" },
                { "zh_CN", "简体中文 [zh_CN]" },
                { "zh_TW", "繁體中文 [zh_TW]" }
            };
            for (int i = 0; i < langs.GetLength(0); i++)
            {
                _cmbLanguage.Items.Add(new LangOption { Code = langs[i, 0], Label = langs[i, 1] });
            }
            _cmbLanguage.SelectedIndex = 0;
        }

        private void LoadTargets()
        {
            List<JawsTarget> targets = JawsDetector.DetectTargets();
            _chkTargets.Items.Clear();
            foreach (JawsTarget t in targets)
            {
                _chkTargets.Items.Add(t, true);
            }
            if (targets.Count == 0)
            {
                _txtStatus.Text = _isTr
                    ? "Sistemde desteklenen (2020–2027) kurulu JAWS sürümü bulunamadı."
                    : "No supported JAWS installations (2020–2027) were detected.";
                _btnInstall.Enabled = false;
                _btnUninstall.Enabled = false;
            }
            else
            {
                _txtStatus.Text = _isTr
                    ? string.Format("{0} adet JAWS hedefi algılandı. İsterseniz kısayolları özelleştirip 'Kur / Güncelle' düğmesine basın.", targets.Count)
                    : string.Format("Detected {0} JAWS target(s). Customize shortcuts if desired and click 'Install / Update'.", targets.Count);
            }
        }

        private void OnCustomizeShortcutsClick(object sender, EventArgs e)
        {
            using (var dlg = new ShortcutEditorForm(_shortcuts, _isTr))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            if (_chkTargets.CheckedItems.Count == 0)
            {
                MessageBox.Show(this, _isTr ? "Lütfen en az bir JAWS hedefi seçin." : "Please select at least one JAWS target.",
                    _isTr ? "Uyarı" : "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            LangOption langOpt = _cmbLanguage.SelectedItem as LangOption;
            string langCode = langOpt != null ? langOpt.Code : "auto";

            _btnInstall.Enabled = false;
            _btnUninstall.Enabled = false;
            StringBuilder log = new StringBuilder();
            int okCount = 0;

            foreach (object item in _chkTargets.CheckedItems)
            {
                JawsTarget target = (JawsTarget)item;
                string msg;
                if (InstallerCore.InstallTarget(target, langCode, _shortcuts, _chkApplyShortcuts.Checked, _chkForceDefaults.Checked, out msg))
                {
                    okCount++;
                }
                log.AppendLine(msg);
            }

            _txtStatus.Text = log.ToString();
            _btnInstall.Enabled = true;
            _btnUninstall.Enabled = true;

            if (okCount > 0)
            {
                StringBuilder sum = new StringBuilder();
                sum.AppendLine(_isTr
                    ? "Resource Monitor (Kaynak İzleme) JAWS script kurulumu tamamlandı."
                    : "Resource Monitor JAWS script installation completed.");
                sum.AppendLine();
                sum.AppendLine(_isTr ? "ATANMIŞ KISAYOL TUŞLARI:" : "ASSIGNED SHORTCUT KEYS:");
                foreach (ShortcutEntry s in _shortcuts)
                {
                    if (!string.IsNullOrWhiteSpace(s.Key))
                    {
                        sum.AppendLine(string.Format("• {0} : {1}", s.Key, s.GetLabel(_isTr)));
                    }
                }
                sum.AppendLine();
                sum.AppendLine(_isTr
                    ? "KULLANIM:\r\n• Ana kısayola (varsayılan Alt+Shift+J) bastığınızda tüm sistem kaynaklarını canlı olarak gösteren iletişim kutusu açılır.\r\n• Yukarı / Aşağı yön tuşlarıyla Genel Özet, CPU, RAM, Diskler, Wi-Fi, Ağ, Güç/Pil, İlk 3 Uygulama, Windows, Çalışma Süresi, GPU, GPU VRAM, Donanım Sıcaklıkları ve Fan Hızları (RPM / %) arasında gezinin.\r\n• Herhangi bir özelliğin üzerindeyken Enter'a basarsanız o özelliğin detayları doğrudan panoya kopyalanır.\r\n• Liste içinden Yenile, Tümünü Panoya Kopyala ve Ayarlar (36 dil, Sıcaklık °C/°F, Wi-Fi bildirimi, boyut birimi, kısayol özelleştirme) seçeneklerine de ulaşabilirsiniz.\r\n• Wi-Fi bağlanma/kesilme bildirimleri arka planda otomatik çalışır."
                    : "USAGE:\r\n• Press the main shortcut (default Alt+Shift+J) to open the Resource Monitor dashboard dialog.\r\n• Use Up / Down arrow keys to browse Summary, CPU, RAM, Drives, Wi-Fi, Network, Power, Top Apps, Windows OS, Uptime, GPU, VRAM, Hardware Temperatures, and Fan Speeds (RPM / %).\r\n• Press Enter on any item to copy its full details directly to the clipboard.\r\n• You can also choose Refresh, Copy All, or Settings (36 languages, Temperature unit, Wi-Fi notify, size unit, shortcuts) right from the list.\r\n• Wi-Fi connect/disconnect notifications run automatically in the background.");
                sum.AppendLine();
                sum.AppendLine(_isTr ? "KURULUM SONUCU:" : "INSTALLATION RESULT:");
                sum.AppendLine(log.ToString().TrimEnd());
                sum.AppendLine();
                sum.AppendLine(_isTr
                    ? "ÖNEMLİ: Değişikliklerin etkinleşmesi için lütfen JAWS'ı yeniden başlatın."
                    : "IMPORTANT: Please restart JAWS for changes to take effect.");

                using (var dlg = new CompletionForm(sum.ToString(), _isTr))
                {
                    dlg.ShowDialog(this);
                }
            }
            else
            {
                MessageBox.Show(this, log.ToString(), _isTr ? "Kurulum Hatası" : "Installation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnUninstallClick(object sender, EventArgs e)
        {
            if (_chkTargets.CheckedItems.Count == 0) return;
            if (MessageBox.Show(
                this,
                _isTr ? "Seçili JAWS hedeflerinden Resource Monitor scripti kaldırılsın mı?" : "Uninstall Resource Monitor scripts from selected JAWS targets?",
                _isTr ? "Onay" : "Confirm",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            StringBuilder log = new StringBuilder();
            foreach (object item in _chkTargets.CheckedItems)
            {
                JawsTarget target = (JawsTarget)item;
                string msg;
                InstallerCore.UninstallTarget(target, out msg);
                log.AppendLine(msg);
            }
            _txtStatus.Text = log.ToString();
            MessageBox.Show(this, log.ToString(), _isTr ? "Kaldırma Tamamlandı" : "Uninstall Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OnSelfTestClick(object sender, EventArgs e)
        {
            _btnSelfTest.Enabled = false;
            try
            {
                string report;
                InstallerCore.RunSelfTest(_isTr, out report);
                _txtStatus.Text = report;
                using (var dlg = new CompletionForm(report, _isTr))
                {
                    dlg.Text = _isTr ? "Resource Monitor — Sağlama Testi Sonucu" : "Resource Monitor — Self-Test Result";
                    dlg.ShowDialog(this);
                }
            }
            finally
            {
                _btnSelfTest.Enabled = true;
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 1 && args[0] == "--self-test")
            {
                bool isTr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase);
                string report;
                bool ok = InstallerCore.RunSelfTest(isTr, out report);
                if (args.Length >= 2)
                {
                    File.WriteAllText(args[1], report, Encoding.UTF8);
                }
                return ok ? 0 : 1;
            }

            if (args.Length >= 2 && args[0] == "--extract")
            {
                InstallerCore.ExtractPayloads(args[1]);
                return 0;
            }

            if (args.Length >= 1 && (args[0] == "--silent" || args[0] == "--uninstall"))
            {
                bool uninstall = args[0] == "--uninstall";
                List<JawsTarget> targets = JawsDetector.DetectTargets();
                List<ShortcutEntry> shortcuts = KeyHelper.CreateDefaultShortcuts();
                int fail = 0;
                foreach (JawsTarget t in targets)
                {
                    string msg;
                    bool ok = uninstall
                        ? InstallerCore.UninstallTarget(t, out msg)
                        : InstallerCore.InstallTarget(t, "auto", shortcuts, true, true, out msg);
                    if (!ok) fail++;
                }
                return fail == 0 ? 0 : 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool uiIsTr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase);
            if (!ShowStartupDialogs(uiIsTr))
            {
                return 0;
            }

            Application.Run(new MainInstallerForm());
            return 0;
        }

        private static bool ShowStartupDialogs(bool isTr)
        {
            string aboutTitle = isTr
                ? "Resource Monitor (Kaynak İzleme) — Script Hakkında"
                : "Resource Monitor — About This Script";
            string aboutBody = isTr
                ? "Bu script, JAWS for Windows (2020 - 2027) kullanırken Alt+Shift+J kısayoluyla bilgisayarınızın işlemci (CPU), bellek (RAM), disk, Wi-Fi/ağ trafiği, güç/pil, en çok kaynak tüketen 3 uygulama, Windows sürümü, çalışma süresi, ekran kartı (GPU/VRAM), donanım sıcaklıkları ve fan hızları (RPM / %) bilgilerini sesli olarak görüntülemenizi ve Enter ile panoya kopyalamanızı sağlar.\r\n\r\n"
                  + "Ayrıca arka planda Wi-Fi bağlanma/kesilme bildirimleri sunar ve Control+Alt+Shift+J ile 36 dil desteği dahil tüm ayarlara erişim verir."
                : "This script lets you view live CPU, RAM, drives, Wi-Fi/network traffic, power/battery, top 3 apps, Windows version, uptime, GPU/VRAM, hardware temperatures, and fan speeds (RPM / %) in JAWS for Windows (2020 - 2027) via Alt+Shift+J, and copy any item to the clipboard with Enter.\r\n\r\n"
                  + "It also provides automatic Wi-Fi connect/disconnect announcements and opens full settings (36 languages, units, alerts, shortcuts) via Control+Alt+Shift+J.";

            if (MessageBox.Show(aboutBody, aboutTitle, MessageBoxButtons.OK, MessageBoxIcon.Information) != DialogResult.OK)
            {
                return false;
            }

            string devTitle = isTr ? "Script Geliştiricisi" : "Script Developer";
            string devBody = isTr
                ? "Script Geliştiricisi: Cihan Yazıcı"
                : "Script Developer: Cihan Yazıcı";

            return MessageBox.Show(devBody, devTitle, MessageBoxButtons.OK, MessageBoxIcon.Information) == DialogResult.OK;
        }
    }
}
