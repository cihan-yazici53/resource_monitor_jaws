using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Management;
using System.Media;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ResourceMonitorHelper
{
    internal static class IniNative
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool WritePrivateProfileString(
            string lpAppName,
            string lpKeyName,
            string lpString,
            string lpFileName
        );

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        internal static extern uint GetPrivateProfileString(
            string lpAppName,
            string lpKeyName,
            string lpDefault,
            StringBuilder lpReturnedString,
            uint nSize,
            string lpFileName
        );

        internal static void EnsureAnsiFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            if (File.Exists(path))
            {
                byte[] head = new byte[2];
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int read = fs.Read(head, 0, 2);
                    if (read == 2 && head[0] == 0xFF && head[1] == 0xFE)
                    {
                        fs.Close();
                        string existing = File.ReadAllText(path, Encoding.Unicode);
                        File.WriteAllText(path, existing, Encoding.Default);
                    }
                }
            }
        }

        internal static string ReadValue(string section, string key, string defVal, string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return defVal;
            StringBuilder sb = new StringBuilder(8192);
            GetPrivateProfileString(section, key, defVal, sb, (uint)sb.Capacity, path);
            return sb.ToString();
        }

        internal static void WriteValue(string section, string key, string value, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            EnsureAnsiFile(path);
            WritePrivateProfileString(section, key, value ?? "", path);
        }
    }

    internal static class Win32Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
            public ulong ToUInt64()
            {
                return ((ulong)dwHighDateTime << 32) | dwLowDateTime;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION
        {
            public long IdleTime;
            public long KernelTime;
            public long UserTime;
            public long DpcTime;
            public long InterruptTime;
            public uint InterruptCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEM_INFO
        {
            public ushort wProcessorArchitecture;
            public ushort wReserved;
            public uint dwPageSize;
            public IntPtr lpMinimumApplicationAddress;
            public IntPtr lpMaximumApplicationAddress;
            public IntPtr dwActiveProcessorMask;
            public uint dwNumberOfProcessors;
            public uint dwProcessorType;
            public uint dwAllocationGranularity;
            public ushort wProcessorLevel;
            public ushort wProcessorRevision;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct OSVERSIONINFOEXW
        {
            public int dwOSVersionInfoSize;
            public int dwMajorVersion;
            public int dwMinorVersion;
            public int dwBuildNumber;
            public int dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
            public ushort wServicePackMajor;
            public ushort wServicePackMinor;
            public ushort wSuiteMask;
            public byte wProductType;
            public byte wReserved;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll")]
        internal static extern ulong GetTickCount64();

        [DllImport("kernel32.dll")]
        internal static extern void GetNativeSystemInfo(out SYSTEM_INFO lpSystemInfo);

        [DllImport("ntdll.dll")]
        internal static extern int NtQuerySystemInformation(
            int SystemInformationClass,
            IntPtr SystemInformation,
            int SystemInformationLength,
            out int ReturnLength
        );

        [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
        internal static extern int RtlGetVersion(ref OSVERSIONINFOEXW versionInfo);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr OpenInputDesktop(uint dwFlags, bool fInherit, uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetUserObjectInformation(
            IntPtr hObj,
            int nIndex,
            StringBuilder pvInfo,
            int nLength,
            out int lpnLengthNeeded
        );

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlaySoundBytes(byte[] pszSound, IntPtr hmod, uint fdwSound);

        [StructLayout(LayoutKind.Sequential)]
        internal struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PROCESSOR_POWER_INFORMATION
        {
            public uint Number;
            public uint MaxMhz;
            public uint CurrentMhz;
            public uint MhzLimit;
            public uint MaxIdleState;
            public uint CurrentIdleState;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [DllImport("kernel32.dll")]
        internal static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("powrprof.dll")]
        internal static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
        internal static extern uint PowerReadFriendlyName(
            IntPtr RootPowerKey,
            ref Guid SchemeGuid,
            IntPtr SubGroupOfPowerSettingsGuid,
            IntPtr PowerSettingGuid,
            StringBuilder Buffer,
            ref uint BufferSize
        );

        [DllImport("powrprof.dll")]
        internal static extern uint CallNtPowerInformation(
            int InformationLevel,
            IntPtr InputBuffer,
            int InputBufferLength,
            IntPtr OutputBuffer,
            int OutputBufferLength
        );

        internal const uint SND_ASYNC = 0x0001;
        internal const uint SND_NODEFAULT = 0x0002;
        internal const uint SND_MEMORY = 0x0004;
        internal const uint SND_FILENAME = 0x00020000;
        internal const int UOI_NAME = 2;
        internal const uint DESKTOP_READOBJECTS = 0x0001;

        internal static bool IsSecureDesktop()
        {
            IntPtr hDesk = IntPtr.Zero;
            try
            {
                hDesk = OpenInputDesktop(0, false, DESKTOP_READOBJECTS);
                if (hDesk == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    return err == 5; // ERROR_ACCESS_DENIED on Winlogon/UAC secure desktop
                }
                StringBuilder sb = new StringBuilder(128);
                int needed;
                if (GetUserObjectInformation(hDesk, UOI_NAME, sb, sb.Capacity * 2, out needed))
                {
                    string name = sb.ToString();
                    if (string.Equals(name, "Winlogon", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(name, "Screen-saver", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hDesk != IntPtr.Zero)
                {
                    CloseDesktop(hDesk);
                }
            }
        }
    }

    internal static class WlanNative
    {
        internal const uint WLAN_NOTIFICATION_SOURCE_NONE = 0;
        internal const uint WLAN_NOTIFICATION_SOURCE_ACM = 0x00000008;
        internal const uint WLAN_NOTIFICATION_ACM_CONNECTION_COMPLETE = 0x0000000a;
        internal const uint WLAN_NOTIFICATION_ACM_INTERFACE_ARRIVAL = 0x0000000d;
        internal const uint WLAN_NOTIFICATION_ACM_INTERFACE_REMOVAL = 0x0000000e;
        internal const uint WLAN_NOTIFICATION_ACM_DISCONNECTED = 0x00000015;
        internal const uint WLAN_AVAILABLE_NETWORK_CONNECTED = 1;
        internal const uint WLAN_INTERFACE_STATE_CONNECTED = 1;
        internal const uint CLIENT_VERSION_WINDOWS_VISTA_OR_LATER = 2;
        internal const uint ERROR_SUCCESS = 0;

        [StructLayout(LayoutKind.Sequential)]
        internal struct DOT11_SSID
        {
            public uint SSIDLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] SSID;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public uint isState;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WLAN_AVAILABLE_NETWORK
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 512)]
            public byte[] ProfileNameBytes;
            public DOT11_SSID dot11Ssid;
            public uint dot11BssType;
            public uint NumberOfBssids;
            public int NetworkConnectable;
            public uint wlanNotConnectableReason;
            public uint NumberOfPhyTypes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public uint[] dot11PhyTypes;
            public int MorePhyTypes;
            public uint wlanSignalQuality;
            public int SecurityEnabled;
            public uint dot11DefaultAuthAlgorithm;
            public uint dot11DefaultCipherAlgorithm;
            public uint Flags;
            public uint Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WLAN_NOTIFICATION_DATA
        {
            public uint NotificationSource;
            public uint NotificationCode;
            public Guid InterfaceGuid;
            public uint dwDataSize;
            public IntPtr pData;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct WLAN_CONNECTION_NOTIFICATION_DATA
        {
            public uint wlanConnectionMode;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public DOT11_SSID dot11Ssid;
            public uint dot11BssType;
            public int bSecurityEnabled;
            public uint wlanReasonCode;
            public uint dwFlags;
            public char strProfileXml;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void WLAN_NOTIFICATION_CALLBACK(IntPtr pData, IntPtr pCtx);

        [DllImport("wlanapi.dll")]
        internal static extern uint WlanOpenHandle(
            uint dwClientVersion,
            IntPtr pReserved,
            out uint pdwNegotiatedVersion,
            out IntPtr phClientHandle
        );

        [DllImport("wlanapi.dll")]
        internal static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        internal static extern uint WlanEnumInterfaces(
            IntPtr hClientHandle,
            IntPtr pReserved,
            out IntPtr ppInterfaceList
        );

        [DllImport("wlanapi.dll")]
        internal static extern uint WlanGetAvailableNetworkList(
            IntPtr hClientHandle,
            ref Guid pInterfaceGuid,
            uint dwFlags,
            IntPtr pReserved,
            out IntPtr ppAvailableNetworkList
        );

        [DllImport("wlanapi.dll")]
        internal static extern void WlanFreeMemory(IntPtr pMemory);

        [DllImport("wlanapi.dll")]
        internal static extern uint WlanRegisterNotification(
            IntPtr hClientHandle,
            uint dwNotifSource,
            [MarshalAs(UnmanagedType.Bool)] bool bIgnoreDuplicate,
            WLAN_NOTIFICATION_CALLBACK funcCallback,
            IntPtr pCallbackContext,
            IntPtr pReserved,
            out uint pdwPrevNotifSource
        );

        internal static string DecodeSsid(DOT11_SSID ssid)
        {
            if (ssid.SSID == null || ssid.SSIDLength == 0) return "";
            int len = (int)Math.Min(ssid.SSIDLength, 32u);
            return Encoding.UTF8.GetString(ssid.SSID, 0, len);
        }
    }

    internal sealed class LocalizationManager
    {
        private readonly Dictionary<string, LocaleData.LocalePack> _packs;

        public LocalizationManager()
        {
            _packs = LocaleData.BuildLocales();
        }

        public string ResolveLocaleCode(string configuredLang, string jawsLangFolder)
        {
            if (!string.IsNullOrEmpty(configuredLang)
                && !string.Equals(configuredLang, "auto", StringComparison.OrdinalIgnoreCase))
            {
                if (_packs.ContainsKey(configuredLang)) return configuredLang;
                string mapped;
                if (LocaleData.JawsToLocale.TryGetValue(configuredLang, out mapped) && _packs.ContainsKey(mapped))
                {
                    return mapped;
                }
            }

            if (!string.IsNullOrEmpty(jawsLangFolder))
            {
                string mapped;
                if (LocaleData.JawsToLocale.TryGetValue(jawsLangFolder, out mapped) && _packs.ContainsKey(mapped))
                {
                    // If JAWS is running in enu/eng while Windows UI is localized (common for international users),
                    // let Windows UI culture take precedence only when JAWS is English.
                    if (!string.Equals(mapped, "en", StringComparison.OrdinalIgnoreCase))
                    {
                        return mapped;
                    }
                }
            }

            string uiName = CultureInfo.CurrentUICulture.Name; // e.g. tr-TR, pt-BR, zh-CN
            string normUi = uiName.Replace('-', '_');
            if (_packs.ContainsKey(normUi)) return normUi;

            string two = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            if (_packs.ContainsKey(two)) return two;

            string win3 = CultureInfo.CurrentUICulture.ThreeLetterWindowsLanguageName;
            string mappedWin;
            if (!string.IsNullOrEmpty(win3)
                && LocaleData.JawsToLocale.TryGetValue(win3, out mappedWin)
                && _packs.ContainsKey(mappedWin))
            {
                return mappedWin;
            }

            return "en";
        }

        public string Get(string localeCode, string key)
        {
            LocaleData.LocalePack pack;
            if (_packs.TryGetValue(localeCode, out pack))
            {
                string val;
                if (pack.Singles.TryGetValue(key, out val) && !string.IsNullOrEmpty(val))
                {
                    return val;
                }
            }
            LocaleData.LocalePack enPack = _packs["en"];
            string enVal;
            if (enPack.Singles.TryGetValue(key, out enVal)) return enVal;
            return key;
        }

        public string GetExtra(string localeCode, string key)
        {
            LocaleData.LocalePack pack;
            if (_packs.TryGetValue(localeCode, out pack))
            {
                string val;
                if (pack.Extra.TryGetValue(key, out val) && !string.IsNullOrEmpty(val))
                {
                    return val;
                }
            }
            LocaleData.LocalePack enPack = _packs["en"];
            string enVal;
            if (enPack.Extra.TryGetValue(key, out enVal)) return enVal;
            return key;
        }

        public string GetPlural(string localeCode, string singularKey, long n)
        {
            LocaleData.LocalePack pack;
            if (_packs.TryGetValue(localeCode, out pack))
            {
                string[] forms;
                if (pack.Plurals.TryGetValue(singularKey, out forms) && forms != null && forms.Length > 0)
                {
                    int idx = LocaleData.SelectPluralIndex(pack.PluralRule, n);
                    if (idx < 0 || idx >= forms.Length) idx = 0;
                    if (!string.IsNullOrEmpty(forms[idx])) return forms[idx];
                }
            }
            string[] enForms;
            if (_packs["en"].Plurals.TryGetValue(singularKey, out enForms) && enForms != null && enForms.Length > 0)
            {
                int idx = (n != 1 && enForms.Length > 1) ? 1 : 0;
                return enForms[idx];
            }
            return singularKey;
        }

        public string FormatPositional(string template, params object[] args)
        {
            if (string.IsNullOrEmpty(template)) return "";
            int idx = 0;
            return Regex.Replace(template, @"\{\}", m =>
            {
                if (idx < args.Length)
                {
                    object v = args[idx++];
                    return v != null ? v.ToString() : "";
                }
                return "";
            });
        }

        public string FormatNamed(string template, params KeyValuePair<string, object>[] pairs)
        {
            if (string.IsNullOrEmpty(template)) return "";
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in pairs)
            {
                map[kv.Key] = kv.Value != null ? kv.Value.ToString() : "";
            }
            return Regex.Replace(template, @"\{([A-Za-z0-9_]+)(?::[^}]*)?\}", m =>
            {
                string name = m.Groups[1].Value;
                string rep;
                return map.TryGetValue(name, out rep) ? rep : m.Value;
            });
        }

        public string GetLanguageDisplayName(string code)
        {
            LocaleData.LocalePack pack;
            if (_packs.TryGetValue(code, out pack)) return pack.DisplayName;
            return code;
        }
    }

    internal sealed class CpuSampler
    {
        private sealed class CpuSnapshot
        {
            public double AverageLoad;
            public double[] CoreLoads;
        }

        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private Win32Native.SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION[] _prevCores;
        private readonly object _sampleLock = new object();
        private volatile CpuSnapshot _latest;

        public CpuSampler()
        {
            SampleInternal();
        }

        public void Sample()
        {
            lock (_sampleLock)
            {
                SampleInternal();
            }
        }

        public void GetLoads(out double averageLoad, out double[] coreLoads)
        {
            CpuSnapshot snap = _latest;
            if (snap == null)
            {
                Thread.Sleep(120);
                Sample();
                snap = _latest;
            }
            if (snap == null)
            {
                averageLoad = 0.0;
                coreLoads = new double[Math.Max(1, Environment.ProcessorCount)];
                return;
            }
            averageLoad = snap.AverageLoad;
            coreLoads = (double[])snap.CoreLoads.Clone();
        }

        private void SampleInternal()
        {
            Win32Native.FILETIME ftIdle, ftKernel, ftUser;
            double avg = 0.0;
            bool hasPrevSys = _prevKernel != 0 || _prevUser != 0;
            if (Win32Native.GetSystemTimes(out ftIdle, out ftKernel, out ftUser))
            {
                ulong idle = ftIdle.ToUInt64();
                ulong kernel = ftKernel.ToUInt64();
                ulong user = ftUser.ToUInt64();
                if (hasPrevSys)
                {
                    ulong dIdle = idle - _prevIdle;
                    ulong dKernel = kernel - _prevKernel;
                    ulong dUser = user - _prevUser;
                    ulong total = dKernel + dUser;
                    if (total > 0)
                    {
                        ulong busy = total >= dIdle ? (total - dIdle) : 0;
                        avg = Math.Max(0.0, Math.Min(100.0, (double)busy / (double)total * 100.0));
                    }
                }
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
            }

            int cpuCount = Math.Max(1, Environment.ProcessorCount);
            int structSize = Marshal.SizeOf(typeof(Win32Native.SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION));
            int bufSize = cpuCount * structSize;
            IntPtr buf = Marshal.AllocHGlobal(bufSize);
            double[] cores = new double[cpuCount];
            try
            {
                int retLen;
                int status = Win32Native.NtQuerySystemInformation(8, buf, bufSize, out retLen);
                if (status == 0 && retLen >= structSize)
                {
                    int actualCount = Math.Min(cpuCount, retLen / structSize);
                    var curCores = new Win32Native.SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION[actualCount];
                    for (int i = 0; i < actualCount; i++)
                    {
                        IntPtr ptr = new IntPtr(buf.ToInt64() + (long)i * structSize);
                        curCores[i] = (Win32Native.SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION)
                            Marshal.PtrToStructure(ptr, typeof(Win32Native.SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION));
                    }

                    if (_prevCores != null && _prevCores.Length == actualCount)
                    {
                        for (int i = 0; i < actualCount; i++)
                        {
                            long dIdle = curCores[i].IdleTime - _prevCores[i].IdleTime;
                            long dKernel = curCores[i].KernelTime - _prevCores[i].KernelTime;
                            long dUser = curCores[i].UserTime - _prevCores[i].UserTime;
                            long total = dKernel + dUser;
                            if (total > 0)
                            {
                                long busy = total >= dIdle ? (total - dIdle) : 0;
                                cores[i] = Math.Max(0.0, Math.Min(100.0, (double)busy / (double)total * 100.0));
                            }
                        }
                    }
                    _prevCores = curCores;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }

            if (hasPrevSys)
            {
                _latest = new CpuSnapshot
                {
                    AverageLoad = avg,
                    CoreLoads = cores
                };
            }
        }
    }

    internal sealed class GpuSample
    {
        public string Utilization;
        public string Temperature;
        public string FanSpeed;
        public string MemoryUsed;
        public string MemoryTotal;
    }

    internal sealed class NvidiaGpuCollector
    {
        private readonly object _lock = new object();
        private bool _resolved;
        private string _nvidiaSmiPath;

        private string FindNvidiaSmiPath()
        {
            List<string> candidates = new List<string>();
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = dir.Trim().Trim('"');
                if (string.IsNullOrEmpty(trimmed)) continue;
                candidates.Add(Path.Combine(trimmed, "nvidia-smi.exe"));
                candidates.Add(Path.Combine(trimmed, "nvidia-smi"));
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "where.exe",
                    Arguments = "nvidia-smi",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    if (p.WaitForExit(2000))
                    {
                        foreach (string line in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string clean = line.Trim().Trim('"');
                            if (!string.IsNullOrEmpty(clean)) candidates.Add(clean);
                        }
                    }
                }
            }
            catch
            {
            }

            string winDir = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";
            candidates.Add(Path.Combine(winDir, "System32", "nvidia-smi.exe"));
            candidates.Add(Path.Combine(winDir, "Sysnative", "nvidia-smi.exe"));
            foreach (string env in new[] { "ProgramW6432", "ProgramFiles", "ProgramFiles(x86)" })
            {
                string baseDir = Environment.GetEnvironmentVariable(env);
                if (!string.IsNullOrEmpty(baseDir))
                {
                    candidates.Add(Path.Combine(baseDir, "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe"));
                }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string c in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(c);
                    if (!seen.Add(full)) continue;
                    if (File.Exists(full)) return full;
                }
                catch
                {
                }
            }
            return null;
        }

        public List<GpuSample> Collect(out bool hasProvider, out bool hasFailure)
        {
            lock (_lock)
            {
                if (!_resolved)
                {
                    _nvidiaSmiPath = FindNvidiaSmiPath();
                    _resolved = true;
                }
            }

            if (string.IsNullOrEmpty(_nvidiaSmiPath))
            {
                hasProvider = false;
                hasFailure = false;
                return null;
            }

            hasProvider = true;
            hasFailure = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = _nvidiaSmiPath,
                    Arguments = "--query-gpu=utilization.gpu,temperature.gpu,fan.speed,memory.used,memory.total --format=csv,noheader,nounits",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(5000) || p.ExitCode != 0)
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                        hasFailure = true;
                        return new List<GpuSample>();
                    }
                    List<GpuSample> list = new List<GpuSample>();
                    foreach (string rawLine in stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string line = rawLine.Trim();
                        if (string.IsNullOrEmpty(line)) continue;
                        string[] parts = line.Split(',');
                        if (parts.Length < 5) continue;
                        list.Add(new GpuSample
                        {
                            Utilization = parts[0].Trim(),
                            Temperature = parts[1].Trim(),
                            FanSpeed = parts[2].Trim(),
                            MemoryUsed = parts[3].Trim(),
                            MemoryTotal = parts[4].Trim()
                        });
                    }
                    if (list.Count == 0) hasFailure = true;
                    return list;
                }
            }
            catch
            {
                hasFailure = true;
                return new List<GpuSample>();
            }
        }
    }

    internal sealed class WindowsGpuCollector
    {
        private sealed class AdapterStaticInfo
        {
            public string Name;
            public double TotalMib;
        }

        private List<AdapterStaticInfo> _cachedAdapters;
        private readonly object _lock = new object();

        private List<AdapterStaticInfo> GetAdaptersFromRegistry()
        {
            lock (_lock)
            {
                if (_cachedAdapters != null) return _cachedAdapters;
                List<AdapterStaticInfo> list = new List<AdapterStaticInfo>();
                try
                {
                    using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    {
                        if (cls != null)
                        {
                            foreach (string subName in cls.GetSubKeyNames())
                            {
                                if (subName.Length != 4) continue;
                                int num;
                                if (!int.TryParse(subName, out num)) continue;
                                using (RegistryKey sub = cls.OpenSubKey(subName))
                                {
                                    if (sub == null) continue;
                                    string desc = (sub.GetValue("DriverDesc") as string) ?? "";
                                    if (string.IsNullOrEmpty(desc)) continue;
                                    if (desc.IndexOf("Microsoft Basic", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                                    ulong vramBytes = 0;
                                    object qw = sub.GetValue("HardwareInformation.qwMemorySize");
                                    if (qw is long) vramBytes = (ulong)(long)qw;
                                    else if (qw is int) vramBytes = (ulong)(uint)(int)qw;
                                    else
                                    {
                                        object dw = sub.GetValue("HardwareInformation.MemorySize");
                                        if (dw is int) vramBytes = (ulong)(uint)(int)dw;
                                        else if (dw is byte[] && ((byte[])dw).Length >= 4)
                                        {
                                            vramBytes = BitConverter.ToUInt32((byte[])dw, 0);
                                        }
                                    }

                                    list.Add(new AdapterStaticInfo
                                    {
                                        Name = desc.Trim(),
                                        TotalMib = vramBytes > 0 ? (vramBytes / (1024.0 * 1024.0)) : 0.0
                                    });
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
                _cachedAdapters = list;
                return _cachedAdapters;
            }
        }

        public List<GpuSample> Collect(out bool hasProvider, out List<string> adapterNames)
        {
            List<AdapterStaticInfo> adapters = GetAdaptersFromRegistry();
            adapterNames = new List<string>();
            if (adapters.Count == 0)
            {
                hasProvider = false;
                return null;
            }
            hasProvider = true;

            double totalUtil = 0.0;
            double dedicatedUsedMib = 0.0;
            bool gotUtil = false;
            bool gotMem = false;

            try
            {
                if (PerformanceCounterCategory.Exists("GPU Engine"))
                {
                    var cat = new PerformanceCounterCategory("GPU Engine");
                    string[] instances = cat.GetInstanceNames();
                    List<PerformanceCounter> counters = new List<PerformanceCounter>();
                    foreach (string inst in instances)
                    {
                        if (inst.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0
                            || inst.IndexOf("engtype_Compute", StringComparison.OrdinalIgnoreCase) >= 0
                            || inst.IndexOf("engtype_VideoDecode", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            counters.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true));
                        }
                    }
                    if (counters.Count > 0)
                    {
                        foreach (var c in counters)
                        {
                            try { c.NextValue(); } catch { }
                        }
                        Thread.Sleep(60);
                        foreach (var c in counters)
                        {
                            try { totalUtil += c.NextValue(); gotUtil = true; } catch { }
                            c.Dispose();
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                if (PerformanceCounterCategory.Exists("GPU Adapter Memory"))
                {
                    var catMem = new PerformanceCounterCategory("GPU Adapter Memory");
                    foreach (string inst in catMem.GetInstanceNames())
                    {
                        using (var pc = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", inst, true))
                        {
                            double bytes = pc.NextValue();
                            if (bytes > dedicatedUsedMib * 1024.0 * 1024.0)
                            {
                                dedicatedUsedMib = bytes / (1024.0 * 1024.0);
                                gotMem = true;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            totalUtil = Math.Max(0.0, Math.Min(100.0, totalUtil));
            List<GpuSample> samples = new List<GpuSample>(adapters.Count);
            for (int i = 0; i < adapters.Count; i++)
            {
                adapterNames.Add(adapters[i].Name);
                samples.Add(new GpuSample
                {
                    Utilization = gotUtil ? Math.Round(totalUtil, 1).ToString("0.#", CultureInfo.InvariantCulture) : "0",
                    Temperature = "",
                    MemoryUsed = (i == 0 && gotMem) ? Math.Round(dedicatedUsedMib, 1).ToString("0.#", CultureInfo.InvariantCulture) : "0",
                    MemoryTotal = adapters[i].TotalMib > 0 ? Math.Round(adapters[i].TotalMib, 1).ToString("0.#", CultureInfo.InvariantCulture) : "0"
                });
            }
            return samples;
        }
    }

    internal sealed class NetSampler
    {
        public sealed class NetSnapshot
        {
            public bool HasActive;
            public string AdapterName;
            public long SpeedBps;
            public string IpAddress;
            public double RxBytesPerSec;
            public double TxBytesPerSec;
            public bool HasRates;
        }

        private readonly object _lock = new object();
        private long _prevRx;
        private long _prevTx;
        private long _prevTick;
        private string _prevId;
        private volatile NetSnapshot _latest;

        public NetSampler()
        {
            Sample();
        }

        public void Sample()
        {
            lock (_lock)
            {
                try
                {
                    NetworkInterface chosen = null;
                    string chosenIp = "";
                    NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                    foreach (NetworkInterface nic in nics)
                    {
                        if (nic.OperationalStatus != OperationalStatus.Up) continue;
                        if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback
                            || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        {
                            continue;
                        }
                        IPInterfaceProperties props = nic.GetIPProperties();
                        string ipv4 = "";
                        foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            {
                                ipv4 = ua.Address.ToString();
                                break;
                            }
                        }
                        if (string.IsNullOrEmpty(ipv4)) continue;

                        bool hasGateway = props.GatewayAddresses != null && props.GatewayAddresses.Count > 0;
                        if (chosen == null || (hasGateway && nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet))
                        {
                            chosen = nic;
                            chosenIp = ipv4;
                            if (hasGateway && nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet) break;
                        }
                    }

                    if (chosen == null)
                    {
                        _latest = new NetSnapshot { HasActive = false };
                        _prevId = null;
                        return;
                    }

                    IPv4InterfaceStatistics stats = chosen.GetIPv4Statistics();
                    long rx = stats.BytesReceived;
                    long tx = stats.BytesSent;
                    long now = Stopwatch.GetTimestamp();
                    double rxRate = 0.0;
                    double txRate = 0.0;
                    bool hasRates = false;

                    if (_prevId == chosen.Id && _prevTick > 0)
                    {
                        double sec = (double)(now - _prevTick) / Stopwatch.Frequency;
                        if (sec >= 0.2 && sec <= 10.0 && rx >= _prevRx && tx >= _prevTx)
                        {
                            rxRate = (rx - _prevRx) / sec;
                            txRate = (tx - _prevTx) / sec;
                            hasRates = true;
                        }
                    }
                    _prevId = chosen.Id;
                    _prevRx = rx;
                    _prevTx = tx;
                    _prevTick = now;

                    _latest = new NetSnapshot
                    {
                        HasActive = true,
                        AdapterName = chosen.Name,
                        SpeedBps = chosen.Speed,
                        IpAddress = chosenIp,
                        RxBytesPerSec = rxRate,
                        TxBytesPerSec = txRate,
                        HasRates = hasRates
                    };
                }
                catch
                {
                }
            }
        }

        public NetSnapshot GetSnapshot()
        {
            NetSnapshot snap = _latest;
            if (snap == null)
            {
                Sample();
                snap = _latest;
            }
            return snap ?? new NetSnapshot { HasActive = false };
        }
    }

    internal sealed class TopProcessSampler
    {
        public sealed class ProcEntry
        {
            public string Name;
            public long WorkingSet;
            public double CpuPercent;
        }

        public sealed class Snapshot
        {
            public List<ProcEntry> TopRam = new List<ProcEntry>();
            public List<ProcEntry> TopCpu = new List<ProcEntry>();
        }

        private readonly object _lock = new object();
        private Dictionary<int, TimeSpan> _prevCpu = new Dictionary<int, TimeSpan>();
        private long _prevTick;
        private volatile Snapshot _latest;

        public void Sample()
        {
            lock (_lock)
            {
                try
                {
                    long now = Stopwatch.GetTimestamp();
                    double elapsedMs = _prevTick > 0 ? (double)(now - _prevTick) / Stopwatch.Frequency * 1000.0 : 0.0;
                    int cpuCount = Math.Max(1, Environment.ProcessorCount);

                    var nextCpu = new Dictionary<int, TimeSpan>();
                    var list = new List<ProcEntry>();
                    Process[] procs = Process.GetProcesses();
                    foreach (Process p in procs)
                    {
                        try
                        {
                            int pid = p.Id;
                            if (pid == 0 || pid == 4) continue;
                            long ws = p.WorkingSet64;
                            TimeSpan totalProc = p.TotalProcessorTime;
                            nextCpu[pid] = totalProc;

                            double cpuPct = 0.0;
                            TimeSpan prevTs;
                            if (elapsedMs >= 200.0 && _prevCpu.TryGetValue(pid, out prevTs))
                            {
                                double deltaMs = (totalProc - prevTs).TotalMilliseconds;
                                if (deltaMs >= 0)
                                {
                                    cpuPct = Math.Min(100.0, deltaMs / (elapsedMs * cpuCount) * 100.0);
                                }
                            }
                            list.Add(new ProcEntry
                            {
                                Name = p.ProcessName + ".exe",
                                WorkingSet = ws,
                                CpuPercent = cpuPct
                            });
                        }
                        catch
                        {
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }

                    _prevCpu = nextCpu;
                    _prevTick = now;

                    // Aggregate same-name processes (e.g. chrome.exe tabs) for cleaner user view
                    var byName = new Dictionary<string, ProcEntry>(StringComparer.OrdinalIgnoreCase);
                    foreach (ProcEntry e in list)
                    {
                        ProcEntry agg;
                        if (!byName.TryGetValue(e.Name, out agg))
                        {
                            agg = new ProcEntry { Name = e.Name };
                            byName[e.Name] = agg;
                        }
                        agg.WorkingSet += e.WorkingSet;
                        agg.CpuPercent += e.CpuPercent;
                    }

                    List<ProcEntry> merged = new List<ProcEntry>(byName.Values);
                    Snapshot snap = new Snapshot();
                    merged.Sort((a, b) => b.WorkingSet.CompareTo(a.WorkingSet));
                    for (int i = 0; i < Math.Min(3, merged.Count); i++) snap.TopRam.Add(merged[i]);

                    merged.Sort((a, b) => b.CpuPercent.CompareTo(a.CpuPercent));
                    for (int i = 0; i < Math.Min(3, merged.Count); i++) snap.TopCpu.Add(merged[i]);

                    _latest = snap;
                }
                catch
                {
                }
            }
        }

        public Snapshot GetSnapshot()
        {
            Snapshot snap = _latest;
            if (snap == null)
            {
                Sample();
                Thread.Sleep(250);
                Sample();
                snap = _latest;
            }
            return snap ?? new Snapshot();
        }
    }

    internal static class SoundCuePlayer
    {
        private static readonly byte[] OpenWav = BuildToneWav(740.0, 35, 0.14);
        private static readonly byte[] CopyWav = BuildToneWav(988.0, 42, 0.14);

        private static byte[] BuildToneWav(double freqHz, int durationMs, double amplitude)
        {
            const int sampleRate = 22050;
            int numSamples = sampleRate * durationMs / 1000;
            int dataLen = numSamples * 2;
            byte[] buf = new byte[44 + dataLen];
            using (MemoryStream ms = new MemoryStream(buf))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataLen);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataLen);

                for (int i = 0; i < numSamples; i++)
                {
                    double env = 1.0;
                    int fade = Math.Max(1, numSamples / 5);
                    if (i < fade) env = (double)i / fade;
                    else if (i > numSamples - fade) env = (double)(numSamples - i) / fade;
                    double s = Math.Sin(2.0 * Math.PI * freqHz * i / sampleRate) * amplitude * env;
                    bw.Write((short)(s * 32767.0));
                }
            }
            return buf;
        }

        public static void PlayOpen()
        {
            Win32Native.PlaySoundBytes(OpenWav, IntPtr.Zero, Win32Native.SND_MEMORY | Win32Native.SND_ASYNC | Win32Native.SND_NODEFAULT);
        }

        public static void PlayCopy()
        {
            Win32Native.PlaySoundBytes(CopyWav, IntPtr.Zero, Win32Native.SND_MEMORY | Win32Native.SND_ASYNC | Win32Native.SND_NODEFAULT);
        }
    }

    internal sealed class HardwareSensorClient
    {
        public sealed class TempReading
        {
            public string Category; // CPU, RAM, DISK, GPU, MB
            public string HardwareName;
            public string SensorName;
            public double Celsius;
        }

        public sealed class FanReading
        {
            public string Category; // SYS, GPU
            public string HardwareName;
            public string SensorName;
            public double Rpm;
            public string ControlPct;
        }

        public sealed class SensorSnapshot
        {
            public bool Available;
            public List<TempReading> Temps = new List<TempReading>();
            public List<FanReading> Fans = new List<FanReading>();
        }

        private const string SensorPipeName = "ResourceMonitorJawsSensors";
        private int _basicStartAttempted;

        public static string GetSensorExePath()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(baseDir, "resource_monitor_sensors.exe");
        }

        public void TryStartBasicDaemon()
        {
            if (Interlocked.Exchange(ref _basicStartAttempted, 1) != 0) return;
            try
            {
                if (PingPipe(120)) return;
                string exe = GetSensorExePath();
                if (!File.Exists(exe)) return;
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--daemon",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? AppDomain.CurrentDomain.BaseDirectory
                };
                Process.Start(psi);
            }
            catch
            {
            }
        }

        public bool PingPipe(int timeoutMs)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", SensorPipeName, PipeDirection.InOut))
                {
                    client.Connect(timeoutMs);
                    byte[] req = Encoding.UTF8.GetBytes("PING\n");
                    client.Write(req, 0, req.Length);
                    client.Flush();
                    byte[] buf = new byte[256];
                    int n = client.Read(buf, 0, buf.Length);
                    string resp = Encoding.UTF8.GetString(buf, 0, n).Trim();
                    return resp.StartsWith("OK", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
            }
            return false;
        }

        public SensorSnapshot Collect()
        {
            SensorSnapshot snap = new SensorSnapshot();
            if (TryCollectFromPipe(snap))
            {
                TryCollectFromWmi(snap, true);
                return snap;
            }
            TryCollectFromWmi(snap, false);
            return snap;
        }

        private bool TryCollectFromPipe(SensorSnapshot snap)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", SensorPipeName, PipeDirection.InOut))
                {
                    client.Connect(350);
                    byte[] req = Encoding.UTF8.GetBytes("GET\n");
                    client.Write(req, 0, req.Length);
                    client.Flush();

                    byte[] buf = new byte[65536];
                    int n = client.Read(buf, 0, buf.Length);
                    if (n <= 0) return false;
                    string payload = Encoding.UTF8.GetString(buf, 0, n).Trim();
                    string[] records = payload.Split('\x1E');
                    if (records.Length == 0 || records[0] != "OK") return false;

                    snap.Available = true;
                    for (int i = 1; i < records.Length; i++)
                    {
                        string[] f = records[i].Split('\x1F');
                        if (f.Length < 4) continue;
                        if (f[0] == "TEMP" && f.Length >= 5)
                        {
                            double c;
                            if (double.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out c))
                            {
                                snap.Temps.Add(new TempReading
                                {
                                    Category = f[1],
                                    HardwareName = f[2],
                                    SensorName = f[3],
                                    Celsius = c
                                });
                            }
                        }
                        else if (f[0] == "FAN" && f.Length >= 5)
                        {
                            double rpm;
                            if (double.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out rpm))
                            {
                                snap.Fans.Add(new FanReading
                                {
                                    Category = f[1],
                                    HardwareName = f[2],
                                    SensorName = f[3],
                                    Rpm = rpm,
                                    ControlPct = f.Length >= 6 ? f[5] : ""
                                });
                            }
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private void TryCollectFromWmi(SensorSnapshot snap, bool mergeNonGpuOnly)
        {
            foreach (string ns in new[] { @"root\LibreHardwareMonitor", @"root\OpenHardwareMonitor" })
            {
                try
                {
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                        ns,
                        "SELECT Hardware, Name, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Fan'"))
                    using (ManagementObjectCollection results = searcher.Get())
                    {
                        foreach (ManagementObject obj in results)
                        {
                            string hwPath = (obj["Hardware"] as string) ?? "";
                            string sName = (obj["Name"] as string) ?? "";
                            string sType = (obj["SensorType"] as string) ?? "";
                            object valObj = obj["Value"];
                            if (valObj == null) continue;
                            double val;
                            if (!double.TryParse(Convert.ToString(valObj, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out val)) continue;

                            string cat = "MB";
                            string hwLow = hwPath.ToLowerInvariant();
                            if (hwLow.Contains("cpu")) cat = "CPU";
                            else if (hwLow.Contains("ram") || hwLow.Contains("memory")) cat = "RAM";
                            else if (hwLow.Contains("hdd") || hwLow.Contains("nvme") || hwLow.Contains("ssd") || hwLow.Contains("storage")) cat = "DISK";
                            else if (hwLow.Contains("gpu")) cat = "GPU";

                            if (mergeNonGpuOnly && cat == "GPU") continue;

                            if (sType == "Temperature" && val > 1.0 && val < 135.0)
                            {
                                if (cat == "CPU" && sName.IndexOf("Tctl", StringComparison.OrdinalIgnoreCase) < 0 && sName.IndexOf("Package", StringComparison.OrdinalIgnoreCase) < 0)
                                    continue;
                                snap.Available = true;
                                snap.Temps.Add(new TempReading
                                {
                                    Category = cat,
                                    HardwareName = hwPath,
                                    SensorName = sName,
                                    Celsius = val
                                });
                            }
                            else if (sType == "Fan" && val > 0.0)
                            {
                                snap.Available = true;
                                snap.Fans.Add(new FanReading
                                {
                                    Category = (cat == "GPU") ? "GPU" : "SYS",
                                    HardwareName = hwPath,
                                    SensorName = sName,
                                    Rpm = val,
                                    ControlPct = ""
                                });
                            }
                        }
                    }
                    if (snap.Available) return;
                }
                catch
                {
                }
            }
        }
    }

    internal sealed class ResourceEngine
    {
        private readonly LocalizationManager _loc;
        private readonly CpuSampler _cpu;
        private readonly NvidiaGpuCollector _gpu;
        private readonly WindowsGpuCollector _winGpu;
        private readonly NetSampler _net;
        private readonly TopProcessSampler _topProcs;
        private readonly HardwareSensorClient _sensors;
        private readonly string _iniPath;
        private readonly string _jawsLang;
        private readonly object _uiSyncLock = new object();
        private string _cachedWinVerBase;
        private string _cachedCpuName;

        private sealed class SizeUnitDef
        {
            public double Factor;
            public string Singular;
            public string Plural;
            public SizeUnitDef(double factor, string singular, string plural)
            {
                Factor = factor;
                Singular = singular;
                Plural = plural;
            }
        }

        private static readonly SizeUnitDef[] TraditionalUnits = CreateBinaryUnits(
            new[] { "Q", "R", "Y", "Z", "E", "P", "T", "G", "M", "K", "B" },
            new[] { "Q", "R", "Y", "Z", "E", "P", "T", "G", "M", "K", "B" }
        );

        private static readonly SizeUnitDef[] AlternativeUnits = CreateBinaryUnits(
            new[] { " QB", " RB", " YB", " ZB", " EB", " PB", " TB", " GB", " MB", " KB", " byte" },
            new[] { " QB", " RB", " YB", " ZB", " EB", " PB", " TB", " GB", " MB", " KB", " bytes" }
        );

        private static readonly SizeUnitDef[] VerboseUnits = CreateBinaryUnits(
            new[] { " quettabytes", " ronnabytes", " yottabytes", " zettabytes", " exabytes", " petabyte", " terabyte", " gigabyte", " megabyte", " kilobyte", " byte" },
            new[] { " quettabytes", " ronnabytes", " yottabytes", " zettabytes", " exabytes", " petabytes", " terabytes", " gigabytes", " megabytes", " kilobytes", " bytes" }
        );

        private static readonly SizeUnitDef[] IecUnits = CreateBinaryUnits(
            new[] { "Qi", "Ri", "Yi", "Zi", "Ei", "Pi", "Ti", "Gi", "Mi", "Ki", "" },
            new[] { "Qi", "Ri", "Yi", "Zi", "Ei", "Pi", "Ti", "Gi", "Mi", "Ki", "" }
        );

        private static readonly SizeUnitDef[] SiUnits = CreateDecimalUnits(
            new[] { "Q", "R", "Y", "Z", "E", "P", "T", "G", "M", "K", "B" }
        );

        private static SizeUnitDef[] CreateBinaryUnits(string[] singular, string[] plural)
        {
            SizeUnitDef[] arr = new SizeUnitDef[11];
            for (int i = 0; i <= 10; i++)
            {
                int power = 10 - i;
                arr[i] = new SizeUnitDef(Math.Pow(1024.0, power), singular[i], plural[i]);
            }
            return arr;
        }

        private static SizeUnitDef[] CreateDecimalUnits(string[] labels)
        {
            SizeUnitDef[] arr = new SizeUnitDef[11];
            for (int i = 0; i <= 10; i++)
            {
                int power = 10 - i;
                arr[i] = new SizeUnitDef(Math.Pow(1000.0, power), labels[i], labels[i]);
            }
            return arr;
        }

        public ResourceEngine(
            LocalizationManager loc,
            CpuSampler cpu,
            NvidiaGpuCollector gpu,
            WindowsGpuCollector winGpu,
            NetSampler net,
            TopProcessSampler topProcs,
            HardwareSensorClient sensors,
            string iniPath,
            string jawsLang)
        {
            _loc = loc;
            _cpu = cpu;
            _gpu = gpu;
            _winGpu = winGpu;
            _net = net;
            _topProcs = topProcs;
            _sensors = sensors;
            _iniPath = iniPath;
            _jawsLang = jawsLang;
        }

        public bool IsSoundEffectsEnabled()
        {
            return IniNative.ReadValue("Settings", "SoundEffects", "1", _iniPath).Trim() != "0";
        }

        public string GetCopyFormatSetting()
        {
            string val = IniNative.ReadValue("Settings", "CopyFormat", "plain", _iniPath).Trim().ToLowerInvariant();
            return val == "markdown" ? "markdown" : "plain";
        }

        public bool IsItemVisible(string itemId)
        {
            return IniNative.ReadValue("Settings", "Show_" + itemId, "1", _iniPath).Trim() != "0";
        }

        public int GetAlertThreshold(string key)
        {
            int v;
            if (int.TryParse(IniNative.ReadValue("Settings", key, "0", _iniPath).Trim(), out v) && v > 0 && v <= 100)
            {
                return v;
            }
            return 0;
        }

        public string ActiveLocale()
        {
            string cfgLang = IniNative.ReadValue("Settings", "Language", "auto", _iniPath);
            return _loc.ResolveLocaleCode(cfgLang, _jawsLang);
        }

        private string GetSizeUnitSetting()
        {
            return IniNative.ReadValue("Settings", "MemorySizeUnit", "alternative", _iniPath).Trim().ToLowerInvariant();
        }

        private string GetGpuTempUnitSetting()
        {
            return IniNative.ReadValue("Settings", "GpuTempUnit", "celsius", _iniPath).Trim().ToLowerInvariant();
        }

        public string GetWifiNotifySetting()
        {
            return IniNative.ReadValue("Settings", "WifiStatusNotification", "both", _iniPath).Trim().ToLowerInvariant();
        }

        private static string TryTrunk(double n)
        {
            double r = Math.Round(n, 1, MidpointRounding.AwayFromZero);
            if (Math.Abs(r - Math.Truncate(r)) < 1e-9)
            {
                return ((long)Math.Truncate(r)).ToString(CultureInfo.InvariantCulture);
            }
            return r.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private string FormatSize(double bytes, string systemName)
        {
            SizeUnitDef[] system = AlternativeUnits;
            switch (systemName)
            {
                case "traditional": system = TraditionalUnits; break;
                case "alternative": system = AlternativeUnits; break;
                case "verbose": system = VerboseUnits; break;
                case "iec": system = IecUnits; break;
                case "si": system = SiUnits; break;
            }
            SizeUnitDef chosen = system[system.Length - 1];
            foreach (SizeUnitDef def in system)
            {
                if (bytes >= def.Factor)
                {
                    chosen = def;
                    break;
                }
            }
            double amount = bytes / chosen.Factor;
            string suffix = Math.Abs(amount - 1.0) < 1e-9 ? chosen.Singular : chosen.Plural;
            return amount.ToString("0.00", CultureInfo.InvariantCulture) + suffix;
        }

        public string GetSummary(string locale)
        {
            double avg;
            double[] cores;
            _cpu.GetLoads(out avg, out cores);

            Win32Native.MEMORYSTATUSEX mem = new Win32Native.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(Win32Native.MEMORYSTATUSEX));
            Win32Native.GlobalMemoryStatusEx(ref mem);
            double ramPct = mem.dwMemoryLoad;
            if (mem.ullTotalPhys > 0)
            {
                ramPct = (double)(mem.ullTotalPhys - mem.ullAvailPhys) / (double)mem.ullTotalPhys * 100.0;
            }

            string tpl = _loc.Get(locale, "{ramPercent}% RAM used, CPU at {cpuPercent}%.");
            return _loc.FormatNamed(
                tpl,
                new KeyValuePair<string, object>("ramPercent", TryTrunk(ramPct)),
                new KeyValuePair<string, object>("cpuPercent", TryTrunk(avg))
            );
        }

        private string GetCpuModelAndClock()
        {
            if (_cachedCpuName == null)
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    {
                        if (k != null)
                        {
                            string name = (k.GetValue("ProcessorNameString") as string) ?? "";
                            _cachedCpuName = Regex.Replace(name.Trim(), @"\s+", " ");
                        }
                    }
                }
                catch { }
                if (_cachedCpuName == null) _cachedCpuName = "";
            }

            double ghz = 0.0;
            try
            {
                int count = Math.Max(1, Environment.ProcessorCount);
                int sz = Marshal.SizeOf(typeof(Win32Native.PROCESSOR_POWER_INFORMATION));
                IntPtr buf = Marshal.AllocHGlobal(count * sz);
                try
                {
                    if (Win32Native.CallNtPowerInformation(11, IntPtr.Zero, 0, buf, count * sz) == 0)
                    {
                        var info = (Win32Native.PROCESSOR_POWER_INFORMATION)Marshal.PtrToStructure(buf, typeof(Win32Native.PROCESSOR_POWER_INFORMATION));
                        if (info.CurrentMhz > 0) ghz = info.CurrentMhz / 1000.0;
                        else if (info.MaxMhz > 0) ghz = info.MaxMhz / 1000.0;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            catch { }

            if (string.IsNullOrEmpty(_cachedCpuName) && ghz <= 0.0) return "";
            if (!string.IsNullOrEmpty(_cachedCpuName) && ghz > 0.0)
            {
                return _cachedCpuName + " (" + ghz.ToString("0.00", CultureInfo.InvariantCulture) + " GHz)";
            }
            return !string.IsNullOrEmpty(_cachedCpuName) ? _cachedCpuName : (ghz.ToString("0.00", CultureInfo.InvariantCulture) + " GHz");
        }

        public string GetProcessorInfo(string locale)
        {
            double avg;
            double[] cores;
            _cpu.GetLoads(out avg, out cores);
            if (cores.Length <= 1)
            {
                string tpl1 = _loc.Get(locale, "{avgLoad}% CPU load.");
                return _loc.FormatNamed(tpl1, new KeyValuePair<string, object>("avgLoad", TryTrunk(avg)));
            }
            string coreTpl = _loc.Get(locale, "Core {coreNumber}: {corePercent}%");
            List<string> parts = new List<string>(cores.Length);
            for (int i = 0; i < cores.Length; i++)
            {
                parts.Add(_loc.FormatNamed(
                    coreTpl,
                    new KeyValuePair<string, object>("coreNumber", i + 1),
                    new KeyValuePair<string, object>("corePercent", TryTrunk(cores[i]))
                ));
            }
            string tpl = _loc.Get(locale, "{avgLoad}% average CPU load, {cores}.");
            return _loc.FormatNamed(
                tpl,
                new KeyValuePair<string, object>("avgLoad", TryTrunk(avg)),
                new KeyValuePair<string, object>("cores", string.Join(", ", parts.ToArray()))
            );
        }

        public string GetProcessorDashboardInfo(string locale)
        {
            string baseStr = GetProcessorInfo(locale);
            string hw = GetCpuModelAndClock();
            if (!string.IsNullOrEmpty(hw))
            {
                return hw + " — " + baseStr;
            }
            return baseStr;
        }

        public string GetNetworkInfo(string locale)
        {
            NetSampler.NetSnapshot snap = _net.GetSnapshot();
            if (!snap.HasActive)
            {
                return _loc.GetExtra(locale, "Net no active");
            }
            string speedStr = "";
            if (snap.SpeedBps >= 1000000000L)
            {
                speedStr = (snap.SpeedBps / 1000000000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Gbps";
            }
            else if (snap.SpeedBps >= 1000000L)
            {
                speedStr = (snap.SpeedBps / 1000000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Mbps";
            }
            else if (snap.SpeedBps > 0)
            {
                speedStr = (snap.SpeedBps / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " Kbps";
            }
            else
            {
                speedStr = "-";
            }

            if (snap.HasRates)
            {
                string unit = GetSizeUnitSetting();
                string tpl = _loc.GetExtra(locale, "Net format");
                return _loc.FormatNamed(
                    tpl,
                    new KeyValuePair<string, object>("name", snap.AdapterName),
                    new KeyValuePair<string, object>("speed", speedStr),
                    new KeyValuePair<string, object>("ip", snap.IpAddress),
                    new KeyValuePair<string, object>("down", FormatSize(snap.RxBytesPerSec, unit)),
                    new KeyValuePair<string, object>("up", FormatSize(snap.TxBytesPerSec, unit))
                );
            }
            string tplNo = _loc.GetExtra(locale, "Net format nospeed");
            return _loc.FormatNamed(
                tplNo,
                new KeyValuePair<string, object>("name", snap.AdapterName),
                new KeyValuePair<string, object>("speed", speedStr),
                new KeyValuePair<string, object>("ip", snap.IpAddress)
            );
        }

        private string GetActivePowerPlanName()
        {
            IntPtr pGuid = IntPtr.Zero;
            try
            {
                if (Win32Native.PowerGetActiveScheme(IntPtr.Zero, out pGuid) == 0 && pGuid != IntPtr.Zero)
                {
                    Guid g = (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid));
                    uint bufSize = 512;
                    StringBuilder sb = new StringBuilder(256);
                    if (Win32Native.PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, sb, ref bufSize) == 0 && sb.Length > 0)
                    {
                        return sb.ToString();
                    }
                    return g.ToString();
                }
            }
            catch { }
            finally
            {
                if (pGuid != IntPtr.Zero) Win32Native.LocalFree(pGuid);
            }
            return "-";
        }

        public string GetPowerInfo(string locale)
        {
            Win32Native.SYSTEM_POWER_STATUS st;
            string plan = GetActivePowerPlanName();
            if (!Win32Native.GetSystemPowerStatus(out st) || (st.BatteryFlag & 128) != 0 || st.BatteryLifePercent == 255)
            {
                return _loc.FormatNamed(_loc.GetExtra(locale, "Power desktop"), new KeyValuePair<string, object>("plan", plan));
            }
            string stateStr;
            if ((st.BatteryFlag & 8) != 0) stateStr = _loc.GetExtra(locale, "Power charging");
            else if (st.ACLineStatus == 1) stateStr = _loc.GetExtra(locale, "Power plugged");
            else stateStr = _loc.GetExtra(locale, "Power onbattery");

            string remStr = "";
            if (st.BatteryLifeTime > 0 && st.ACLineStatus != 1)
            {
                int hrs = st.BatteryLifeTime / 3600;
                int mins = (st.BatteryLifeTime % 3600) / 60;
                remStr = _loc.FormatNamed(
                    _loc.GetExtra(locale, "Power remaining"),
                    new KeyValuePair<string, object>("hours", hrs),
                    new KeyValuePair<string, object>("minutes", mins)
                );
            }

            return _loc.FormatNamed(
                _loc.GetExtra(locale, "Power battery"),
                new KeyValuePair<string, object>("percent", st.BatteryLifePercent),
                new KeyValuePair<string, object>("state", stateStr),
                new KeyValuePair<string, object>("remaining", remStr),
                new KeyValuePair<string, object>("plan", plan)
            );
        }

        public string GetTopProcessesInfo(string locale)
        {
            TopProcessSampler.Snapshot snap = _topProcs.GetSnapshot();
            if (snap == null || (snap.TopRam.Count == 0 && snap.TopCpu.Count == 0))
            {
                return _loc.GetExtra(locale, "Top procs none");
            }
            string unit = GetSizeUnitSetting();
            List<string> ramParts = new List<string>(snap.TopRam.Count);
            foreach (var p in snap.TopRam)
            {
                ramParts.Add(p.Name + " (" + FormatSize(p.WorkingSet, unit) + ")");
            }
            List<string> cpuParts = new List<string>(snap.TopCpu.Count);
            foreach (var p in snap.TopCpu)
            {
                cpuParts.Add(p.Name + " (" + TryTrunk(p.CpuPercent) + "%)");
            }
            return _loc.FormatNamed(
                _loc.GetExtra(locale, "Top procs fmt"),
                new KeyValuePair<string, object>("ram", string.Join(", ", ramParts.ToArray())),
                new KeyValuePair<string, object>("cpu", string.Join(", ", cpuParts.ToArray()))
            );
        }

        public string GetRamInfo(string locale)
        {
            Win32Native.MEMORYSTATUSEX mem = new Win32Native.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(Win32Native.MEMORYSTATUSEX));
            Win32Native.GlobalMemoryStatusEx(ref mem);
            string unit = GetSizeUnitSetting();

            ulong physTotal = mem.ullTotalPhys;
            ulong physUsed = physTotal >= mem.ullAvailPhys ? (physTotal - mem.ullAvailPhys) : 0;
            double physPct = physTotal > 0 ? (double)physUsed / (double)physTotal * 100.0 : 0.0;

            string physTpl = _loc.Get(locale, "Physical: {physicalUsed} of {physicalTotal} used ({physicalPercent}%). ");
            string physStr = _loc.FormatNamed(
                physTpl,
                new KeyValuePair<string, object>("physicalUsed", FormatSize(physUsed, unit)),
                new KeyValuePair<string, object>("physicalTotal", FormatSize(physTotal, unit)),
                new KeyValuePair<string, object>("physicalPercent", TryTrunk(physPct))
            );

            ulong virtTotal = mem.ullTotalPageFile;
            ulong virtUsed = virtTotal >= mem.ullAvailPageFile ? (virtTotal - mem.ullAvailPageFile) : 0;
            double virtPct = virtTotal > 0 ? (double)virtUsed / (double)virtTotal * 100.0 : 0.0;

            string virtTpl = _loc.Get(locale, "Virtual: {virtualUsed} of {virtualTotal} used ({virtualPercent}%).");
            string virtStr = _loc.FormatNamed(
                virtTpl,
                new KeyValuePair<string, object>("virtualUsed", FormatSize(virtUsed, unit)),
                new KeyValuePair<string, object>("virtualTotal", FormatSize(virtTotal, unit)),
                new KeyValuePair<string, object>("virtualPercent", TryTrunk(virtPct))
            );

            return physStr + virtStr;
        }

        public string GetDriveInfo(string locale)
        {
            string unit = GetSizeUnitSetting();
            DriveInfo[] drives = DriveInfo.GetDrives();
            List<string> results = new List<string>();
            string netWord = _loc.Get(locale, "network");
            string unavailTpl = _loc.Get(locale, "{driveName} (network drive): not available.");
            string driveTpl = _loc.Get(locale, "{driveName} ({driveType} drive): {usedSpace} of {totalSpace} used ({percent}%).");

            foreach (DriveInfo d in drives)
            {
                bool isNet = d.DriveType == DriveType.Network;
                if (isNet)
                {
                    try
                    {
                        bool ready = false;
                        long total = 0;
                        long free = 0;
                        string fsType = "";
                        Task t = Task.Factory.StartNew(() =>
                        {
                            ready = d.IsReady;
                            if (ready)
                            {
                                total = d.TotalSize;
                                free = d.TotalFreeSpace;
                                fsType = d.DriveFormat;
                            }
                        });
                        if (!t.Wait(1500) || !ready || total <= 0)
                        {
                            results.Add(_loc.FormatNamed(unavailTpl, new KeyValuePair<string, object>("driveName", d.Name)));
                            continue;
                        }
                        long used = total >= free ? (total - free) : 0;
                        double pct = (double)used / (double)total * 100.0;
                        results.Add(_loc.FormatNamed(
                            driveTpl,
                            new KeyValuePair<string, object>("driveName", d.Name),
                            new KeyValuePair<string, object>("driveType", netWord),
                            new KeyValuePair<string, object>("usedSpace", FormatSize(used, unit)),
                            new KeyValuePair<string, object>("totalSpace", FormatSize(total, unit)),
                            new KeyValuePair<string, object>("percent", TryTrunk(pct))
                        ));
                    }
                    catch
                    {
                        results.Add(_loc.FormatNamed(unavailTpl, new KeyValuePair<string, object>("driveName", d.Name)));
                    }
                }
                else
                {
                    try
                    {
                        if (!d.IsReady) continue;
                        string fs = d.DriveFormat;
                        if (string.IsNullOrEmpty(fs)) continue;
                        long total = d.TotalSize;
                        if (total <= 0) continue;
                        long free = d.TotalFreeSpace;
                        long used = total >= free ? (total - free) : 0;
                        double pct = (double)used / (double)total * 100.0;
                        results.Add(_loc.FormatNamed(
                            driveTpl,
                            new KeyValuePair<string, object>("driveName", d.Name),
                            new KeyValuePair<string, object>("driveType", fs),
                            new KeyValuePair<string, object>("usedSpace", FormatSize(used, unit)),
                            new KeyValuePair<string, object>("totalSpace", FormatSize(total, unit)),
                            new KeyValuePair<string, object>("percent", TryTrunk(pct))
                        ));
                    }
                    catch
                    {
                    }
                }
            }

            return string.Join(" ", results.ToArray());
        }

        private string GetSecurityName(string locale, uint authAlgo)
        {
            switch (authAlgo)
            {
                case 1: return _loc.Get(locale, "No authentication (Open)");
                case 2: return "WEP";
                case 3: return "WPA-Enterprise";
                case 4: return "WPA-PSK";
                case 6: return "WPA2-Enterprise";
                case 7: return "WPA2-PSK";
                case 8: return "WPA3-Enterprise-192bit";
                case 9: return "WPA3-SAE";
                case 10: return "OWE";
                case 11: return "WPA3-Enterprise";
                default: return "None";
            }
        }

        public string GetWifiInfo(string locale)
        {
            IntPtr clientHandle = IntPtr.Zero;
            IntPtr ifaceListPtr = IntPtr.Zero;
            try
            {
                uint negotiated;
                uint rc = WlanNative.WlanOpenHandle(WlanNative.CLIENT_VERSION_WINDOWS_VISTA_OR_LATER, IntPtr.Zero, out negotiated, out clientHandle);
                if (rc != WlanNative.ERROR_SUCCESS || clientHandle == IntPtr.Zero)
                {
                    return _loc.Get(locale, "No wireless devices");
                }

                rc = WlanNative.WlanEnumInterfaces(clientHandle, IntPtr.Zero, out ifaceListPtr);
                if (rc != WlanNative.ERROR_SUCCESS || ifaceListPtr == IntPtr.Zero)
                {
                    return _loc.Get(locale, "Unable to get wireless information");
                }

                int numIfaces = Marshal.ReadInt32(ifaceListPtr, 0);
                if (numIfaces == 0)
                {
                    return _loc.Get(locale, "No wireless devices");
                }

                string info = _loc.Get(locale, "No wireless connections");
                int ifaceSize = Marshal.SizeOf(typeof(WlanNative.WLAN_INTERFACE_INFO));
                long baseOffset = 8; // DWORD NumberOfItems + DWORD Index
                for (int i = 0; i < numIfaces; i++)
                {
                    IntPtr itemPtr = new IntPtr(ifaceListPtr.ToInt64() + baseOffset + (long)i * ifaceSize);
                    var iface = (WlanNative.WLAN_INTERFACE_INFO)Marshal.PtrToStructure(itemPtr, typeof(WlanNative.WLAN_INTERFACE_INFO));
                    if (iface.isState != WlanNative.WLAN_INTERFACE_STATE_CONNECTED) continue;

                    IntPtr netListPtr = IntPtr.Zero;
                    try
                    {
                        Guid g = iface.InterfaceGuid;
                        rc = WlanNative.WlanGetAvailableNetworkList(clientHandle, ref g, 0, IntPtr.Zero, out netListPtr);
                        if (rc != WlanNative.ERROR_SUCCESS || netListPtr == IntPtr.Zero)
                        {
                            return _loc.Get(locale, "Unable to get wireless information");
                        }

                        int numNets = Marshal.ReadInt32(netListPtr, 0);
                        int netSize = Marshal.SizeOf(typeof(WlanNative.WLAN_AVAILABLE_NETWORK));
                        for (int n = 0; n < numNets; n++)
                        {
                            IntPtr nPtr = new IntPtr(netListPtr.ToInt64() + baseOffset + (long)n * netSize);
                            var net = (WlanNative.WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(nPtr, typeof(WlanNative.WLAN_AVAILABLE_NETWORK));
                            if ((net.Flags & WlanNative.WLAN_AVAILABLE_NETWORK_CONNECTED) != 0)
                            {
                                string ssid = WlanNative.DecodeSsid(net.dot11Ssid);
                                string sec = GetSecurityName(locale, net.dot11DefaultAuthAlgorithm);
                                string tpl = _loc.Get(locale, "Connected to {}, signal strength: {}%, security type: {}");
                                info = _loc.FormatPositional(tpl, ssid, net.wlanSignalQuality, sec);
                                break;
                            }
                        }
                    }
                    finally
                    {
                        if (netListPtr != IntPtr.Zero) WlanNative.WlanFreeMemory(netListPtr);
                    }
                }
                return info;
            }
            catch
            {
                return _loc.Get(locale, "No wireless devices");
            }
            finally
            {
                if (ifaceListPtr != IntPtr.Zero) WlanNative.WlanFreeMemory(ifaceListPtr);
                if (clientHandle != IntPtr.Zero) WlanNative.WlanCloseHandle(clientHandle, IntPtr.Zero);
            }
        }

        public string GetOsVersion(string locale)
        {
            if (_cachedWinVerBase == null)
            {
                Win32Native.OSVERSIONINFOEXW os = new Win32Native.OSVERSIONINFOEXW();
                os.dwOSVersionInfoSize = Marshal.SizeOf(typeof(Win32Native.OSVERSIONINFOEXW));
                Win32Native.RtlGetVersion(ref os);

                Win32Native.SYSTEM_INFO sys = new Win32Native.SYSTEM_INFO();
                Win32Native.GetNativeSystemInfo(out sys);
                string arch = "x86";
                if (sys.wProcessorArchitecture == 9) arch = "AMD64";
                else if (sys.wProcessorArchitecture == 12) arch = "ARM64";
                else if (sys.wProcessorArchitecture == 6) arch = "IA64";

                string displayVer = "";
                string releaseId = "";
                string ubr = "0";
                string prodName = "";
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (key != null)
                        {
                            displayVer = (key.GetValue("DisplayVersion") as string) ?? "";
                            releaseId = (key.GetValue("ReleaseId") as string) ?? "";
                            object ubrObj = key.GetValue("UBR");
                            if (ubrObj != null) ubr = ubrObj.ToString();
                            prodName = (key.GetValue("ProductName") as string) ?? "";
                        }
                    }
                }
                catch
                {
                }

                string verTag = !string.IsNullOrEmpty(displayVer) ? displayVer : releaseId;
                bool isWorkstation = os.wProductType == 1;
                string winverName;
                if (isWorkstation)
                {
                    if (os.dwBuildNumber >= 22000)
                    {
                        winverName = string.IsNullOrEmpty(verTag) ? "Windows 11" : ("Windows 11 " + verTag);
                    }
                    else if (os.dwMajorVersion >= 10)
                    {
                        winverName = string.IsNullOrEmpty(verTag) ? "Windows 10" : ("Windows 10 " + verTag);
                    }
                    else if (os.dwMajorVersion == 6 && os.dwMinorVersion == 3)
                    {
                        winverName = "Windows 8.1";
                    }
                    else if (os.dwMajorVersion == 6 && os.dwMinorVersion == 2)
                    {
                        winverName = "Windows 8";
                    }
                    else
                    {
                        winverName = !string.IsNullOrEmpty(prodName) ? prodName : ("Windows " + os.dwMajorVersion + "." + os.dwMinorVersion);
                    }
                }
                else
                {
                    string srvPart = "Server";
                    if (!string.IsNullOrEmpty(prodName))
                    {
                        string[] toks = prodName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string t in toks)
                        {
                            if (t == "2016" || t == "2019" || t == "2022" || t == "2025")
                            {
                                srvPart = t;
                                break;
                            }
                        }
                    }
                    winverName = "Windows Server " + srvPart;
                }

                string buildRev = os.dwBuildNumber.ToString(CultureInfo.InvariantCulture) + "." + ubr;
                _cachedWinVerBase = winverName + "|" + arch + "|" + buildRev;
            }

            string[] parts = _cachedWinVerBase.Split('|');
            string tpl = _loc.Get(locale, "{winVersion} ({cpuBit}) build {build}");
            return _loc.FormatNamed(
                tpl,
                new KeyValuePair<string, object>("winVersion", parts[0]),
                new KeyValuePair<string, object>("cpuBit", parts[1]),
                new KeyValuePair<string, object>("build", parts[2])
            );
        }

        public string GetUptime(string locale)
        {
            ulong ms = Win32Native.GetTickCount64();
            if (ms == 0)
            {
                return _loc.Get(locale, "Failed to get the system's uptime.");
            }
            TimeSpan ts = TimeSpan.FromMilliseconds(ms);
            long days = (long)ts.TotalDays;
            long hours = ts.Hours;
            long minutes = ts.Minutes;
            long seconds = ts.Seconds;

            string dStr = _loc.FormatNamed(_loc.GetPlural(locale, "{days:d} day", days), new KeyValuePair<string, object>("days", days));
            string hStr = _loc.FormatNamed(_loc.GetPlural(locale, "{hours:d} hour", hours), new KeyValuePair<string, object>("hours", hours));
            string mStr = _loc.FormatNamed(_loc.GetPlural(locale, "{minutes:d} minute", minutes), new KeyValuePair<string, object>("minutes", minutes));
            string sStr = _loc.FormatNamed(_loc.GetPlural(locale, "{seconds:d} second", seconds), new KeyValuePair<string, object>("seconds", seconds));

            return string.Join(", ", new[] { dStr, hStr, mStr, sStr });
        }

        private string FormatGpuTemperature(string locale, string celsiusText)
        {
            double celsius;
            if (!double.TryParse(celsiusText, NumberStyles.Float, CultureInfo.InvariantCulture, out celsius))
            {
                return celsiusText;
            }
            string unit = GetGpuTempUnitSetting();
            double value;
            string symbol;
            if (unit == "fahrenheit")
            {
                value = celsius * 9.0 / 5.0 + 32.0;
                symbol = _loc.Get(locale, "degrees Fahrenheit");
            }
            else
            {
                value = celsius;
                symbol = _loc.Get(locale, "degrees Celsius");
            }
            return TryTrunk(value) + " " + symbol;
        }

        private string FormatGpuMemory(string locale, string usedMibText, string totalMibText)
        {
            double usedMib, totalMib;
            if (!double.TryParse(usedMibText, NumberStyles.Float, CultureInfo.InvariantCulture, out usedMib)
                || !double.TryParse(totalMibText, NumberStyles.Float, CultureInfo.InvariantCulture, out totalMib)
                || totalMib <= 0)
            {
                return null;
            }
            double usedBytes = usedMib * 1024.0 * 1024.0;
            double totalBytes = totalMib * 1024.0 * 1024.0;
            string unit = GetSizeUnitSetting();
            string tpl = _loc.Get(locale, "{used} of {total} used ({percent}%)");
            return _loc.FormatNamed(
                tpl,
                new KeyValuePair<string, object>("used", FormatSize(usedBytes, unit)),
                new KeyValuePair<string, object>("total", FormatSize(totalBytes, unit)),
                new KeyValuePair<string, object>("percent", TryTrunk(usedBytes / totalBytes * 100.0))
            );
        }

        public string GetGpuInfo(string locale, bool forceWindowsFallback = false)
        {
            if (Win32Native.IsSecureDesktop())
            {
                return _loc.GetExtra(locale, "Secure mode blocked");
            }
            try
            {
                bool hasProvider = false, hasFailure = false;
                List<GpuSample> samples = null;
                List<string> adapterNames = null;
                if (!forceWindowsFallback)
                {
                    samples = _gpu.Collect(out hasProvider, out hasFailure);
                }
                if (!hasProvider)
                {
                    samples = _winGpu.Collect(out hasProvider, out adapterNames);
                    if (!hasProvider) return _loc.Get(locale, "No GPU information available.");
                    if (samples == null || samples.Count == 0) return _loc.Get(locale, "No GPU data available.");

                    List<string> wParts = new List<string>(samples.Count);
                    for (int i = 0; i < samples.Count; i++)
                    {
                        string nameTag = (adapterNames != null && i < adapterNames.Count) ? (" (" + adapterNames[i] + ")") : "";
                        wParts.Add(string.Format("GPU {0}{1}: {2}%", i + 1, nameTag, samples[i].Utilization));
                    }
                    return string.Join(" ", wParts.ToArray());
                }

                if (samples == null || samples.Count == 0)
                {
                    return hasFailure ? _loc.Get(locale, "Unable to get GPU information.") : _loc.Get(locale, "No GPU data available.");
                }
                string tpl = _loc.Get(locale, "GPU {gpuNumber}: usage {usage}%, temp {temperature}.");
                string fanPartTpl = _loc.GetExtra(locale, "Gpu fan part");
                List<string> parts = new List<string>(samples.Count);
                for (int i = 0; i < samples.Count; i++)
                {
                    string entry = _loc.FormatNamed(
                        tpl,
                        new KeyValuePair<string, object>("gpuNumber", i + 1),
                        new KeyValuePair<string, object>("usage", samples[i].Utilization),
                        new KeyValuePair<string, object>("temperature", FormatGpuTemperature(locale, samples[i].Temperature))
                    );
                    double fanPct;
                    if (!string.IsNullOrEmpty(samples[i].FanSpeed)
                        && double.TryParse(samples[i].FanSpeed, NumberStyles.Float, CultureInfo.InvariantCulture, out fanPct)
                        && fanPct >= 0 && fanPct <= 100)
                    {
                        string fanSuffix = _loc.FormatNamed(fanPartTpl, new KeyValuePair<string, object>("fan", TryTrunk(fanPct)));
                        if (entry.EndsWith(".")) entry = entry.Substring(0, entry.Length - 1) + fanSuffix + ".";
                        else entry += fanSuffix;
                    }
                    parts.Add(entry);
                }
                return string.Join(" ", parts.ToArray());
            }
            catch
            {
                return _loc.Get(locale, "Failed to get GPU information.");
            }
        }

        private string FormatCelsiusSetting(string locale, double celsius)
        {
            return FormatGpuTemperature(locale, celsius.ToString("0.0", CultureInfo.InvariantCulture));
        }

        public string GetHardwareTempsInfo(string locale)
        {
            if (Win32Native.IsSecureDesktop())
            {
                return _loc.GetExtra(locale, "Secure mode blocked");
            }
            HardwareSensorClient.SensorSnapshot snap = _sensors.Collect();

            List<string> cpuParts = new List<string>();
            List<string> ramParts = new List<string>();
            List<string> diskParts = new List<string>();
            List<string> gpuParts = new List<string>();
            List<string> mbParts = new List<string>();

            foreach (HardwareSensorClient.TempReading t in snap.Temps)
            {
                string fmtVal = FormatCelsiusSetting(locale, t.Celsius);
                if (t.Category == "CPU")
                {
                    cpuParts.Add(t.HardwareName + ": " + fmtVal);
                }
                else if (t.Category == "RAM")
                {
                    ramParts.Add(t.SensorName + " (" + t.HardwareName + "): " + fmtVal);
                }
                else if (t.Category == "DISK")
                {
                    diskParts.Add(t.HardwareName + ": " + fmtVal);
                }
                else if (t.Category == "GPU")
                {
                    gpuParts.Add(t.HardwareName + " " + t.SensorName + ": " + fmtVal);
                }
                else if (t.Category == "MB")
                {
                    mbParts.Add(t.SensorName + ": " + fmtVal);
                }
            }

            if (gpuParts.Count == 0)
            {
                bool hasProv, hasFail;
                List<GpuSample> nv = _gpu.Collect(out hasProv, out hasFail);
                if (hasProv && nv != null)
                {
                    for (int i = 0; i < nv.Count; i++)
                    {
                        gpuParts.Add("GPU " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": " + FormatGpuTemperature(locale, nv[i].Temperature));
                    }
                }
            }

            List<string> sections = new List<string>();
            if (cpuParts.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor cpu label") + " (" + string.Join(", ", cpuParts.ToArray()) + ")");
            if (ramParts.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor ram label") + " (" + string.Join(", ", ramParts.ToArray()) + ")");
            if (diskParts.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor disk label") + " (" + string.Join(", ", diskParts.ToArray()) + ")");
            if (gpuParts.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor gpu label") + " (" + string.Join(", ", gpuParts.ToArray()) + ")");
            if (mbParts.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor mb label") + " (" + string.Join(", ", mbParts.ToArray()) + ")");

            if (sections.Count == 0)
            {
                return _loc.GetExtra(locale, "Sensor none temp");
            }
            return string.Join(". ", sections.ToArray()) + ".";
        }

        public string GetFanSpeedsInfo(string locale)
        {
            if (Win32Native.IsSecureDesktop())
            {
                return _loc.GetExtra(locale, "Secure mode blocked");
            }
            HardwareSensorClient.SensorSnapshot snap = _sensors.Collect();

            List<string> sysFans = new List<string>();
            List<string> gpuFans = new List<string>();
            foreach (HardwareSensorClient.FanReading f in snap.Fans)
            {
                string entry = f.SensorName + ": " + Math.Round(f.Rpm).ToString("0", CultureInfo.InvariantCulture) + " RPM";
                if (!string.IsNullOrEmpty(f.ControlPct))
                {
                    entry += " (%" + f.ControlPct + ")";
                }
                if (f.Category == "GPU")
                {
                    gpuFans.Add(entry);
                }
                else
                {
                    sysFans.Add(entry);
                }
            }

            if (gpuFans.Count == 0)
            {
                bool hasProv, hasFail;
                List<GpuSample> nv = _gpu.Collect(out hasProv, out hasFail);
                if (hasProv && nv != null)
                {
                    for (int i = 0; i < nv.Count; i++)
                    {
                        double fanPct;
                        if (!string.IsNullOrEmpty(nv[i].FanSpeed)
                            && double.TryParse(nv[i].FanSpeed, NumberStyles.Float, CultureInfo.InvariantCulture, out fanPct)
                            && fanPct >= 0 && fanPct <= 100)
                        {
                            gpuFans.Add("GPU " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": %" + TryTrunk(fanPct));
                        }
                    }
                }
            }

            List<string> sections = new List<string>();
            if (sysFans.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor sys fans") + ": " + string.Join(", ", sysFans.ToArray()));
            if (gpuFans.Count > 0) sections.Add(_loc.GetExtra(locale, "Sensor gpu fans") + ": " + string.Join(", ", gpuFans.ToArray()));

            if (sections.Count == 0)
            {
                return _loc.GetExtra(locale, "Sensor none fan");
            }
            return string.Join(". ", sections.ToArray()) + ".";
        }

        public string GetGpuMemoryInfo(string locale, bool forceWindowsFallback = false)
        {
            if (Win32Native.IsSecureDesktop())
            {
                return _loc.GetExtra(locale, "Secure mode blocked");
            }
            try
            {
                bool hasProvider = false, hasFailure = false;
                List<GpuSample> samples = null;
                List<string> adapterNames = null;
                if (!forceWindowsFallback)
                {
                    samples = _gpu.Collect(out hasProvider, out hasFailure);
                }
                if (!hasProvider)
                {
                    samples = _winGpu.Collect(out hasProvider, out adapterNames);
                    if (!hasProvider) return _loc.Get(locale, "No GPU information available.");
                }
                if (samples == null || samples.Count == 0)
                {
                    return hasFailure ? _loc.Get(locale, "Unable to get GPU memory information.") : _loc.Get(locale, "No GPU data available.");
                }
                string tpl = _loc.Get(locale, "GPU {gpuNumber}: {memoryInfo}.");
                List<string> parts = new List<string>(samples.Count);
                for (int i = 0; i < samples.Count; i++)
                {
                    string memInfo = FormatGpuMemory(locale, samples[i].MemoryUsed, samples[i].MemoryTotal);
                    if (string.IsNullOrEmpty(memInfo)) continue;
                    parts.Add(_loc.FormatNamed(
                        tpl,
                        new KeyValuePair<string, object>("gpuNumber", i + 1),
                        new KeyValuePair<string, object>("memoryInfo", memInfo)
                    ));
                }
                if (parts.Count > 0) return string.Join(" ", parts.ToArray());
                return _loc.Get(locale, "Unable to get GPU memory information.");
            }
            catch
            {
                return _loc.Get(locale, "Failed to get GPU memory information.");
            }
        }

        public void SyncUiStrings(string uiIniPath)
        {
            if (string.IsNullOrEmpty(uiIniPath)) return;
            string locale = ActiveLocale();

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[UI]");
            sb.AppendLine("LocaleCode=" + locale);
            sb.AppendLine("AppTitle=" + _loc.Get(locale, "Resource Monitor"));
            sb.AppendLine("CopiedToClipboard=" + _loc.GetExtra(locale, "Copied to clipboard"));
            sb.AppendLine("ClipboardCopyFailed=" + _loc.GetExtra(locale, "Clipboard copy failed"));
            sb.AppendLine("HelperError=" + _loc.GetExtra(locale, "Helper error"));
            sb.AppendLine("SettingsMenuTitle=" + _loc.GetExtra(locale, "Settings menu title"));
            sb.AppendLine("MenuRefresh=" + _loc.GetExtra(locale, "Menu refresh"));
            sb.AppendLine("MenuLanguageFmt=" + _loc.GetExtra(locale, "Menu language"));
            sb.AppendLine("MenuGpuTempFmt=" + _loc.GetExtra(locale, "Menu gpu temp"));
            sb.AppendLine("MenuWifiNotifyFmt=" + _loc.GetExtra(locale, "Menu wifi notify"));
            sb.AppendLine("MenuSizeUnitFmt=" + _loc.GetExtra(locale, "Menu size unit"));
            sb.AppendLine("MenuShortcuts=" + _loc.GetExtra(locale, "Menu shortcuts"));
            sb.AppendLine("MenuLayerInfo=" + _loc.GetExtra(locale, "Menu layer mode"));
            sb.AppendLine("GpuTempTitle=" + _loc.Get(locale, "GPU &temperature unit:"));
            sb.AppendLine("GpuCelsius=" + _loc.Get(locale, "Celsius"));
            sb.AppendLine("GpuFahrenheit=" + _loc.Get(locale, "Fahrenheit"));
            sb.AppendLine("WifiNotifyTitle=" + _loc.Get(locale, "&Wi-fi connect/disconnect status notification:"));
            sb.AppendLine("WifiOff=" + _loc.Get(locale, "off"));
            sb.AppendLine("WifiMessage=" + _loc.Get(locale, "message"));
            sb.AppendLine("WifiSound=" + _loc.Get(locale, "sound"));
            sb.AppendLine("WifiBoth=" + _loc.Get(locale, "message and sound"));
            sb.AppendLine("SizeUnitTitle=" + _loc.Get(locale, "Memory and disk size &notation:"));
            sb.AppendLine("SizeTraditional=" + _loc.Get(locale, "Traditional (K, M, G)"));
            sb.AppendLine("SizeAlternative=" + _loc.Get(locale, "Alternative (KB, MB, GB)"));
            sb.AppendLine("SizeVerbose=" + _loc.Get(locale, "Verbose (kilobytes, megabytes)"));
            sb.AppendLine("SizeIec=" + _loc.Get(locale, "IEC (Ki, Mi, Gi)"));
            sb.AppendLine("SizeSi=" + _loc.Get(locale, "SI decimal (K, M, G)"));
            sb.AppendLine("LanguageTitle=" + _loc.GetExtra(locale, "Language title"));
            sb.AppendLine("LanguageAuto=" + _loc.GetExtra(locale, "Language auto"));
            sb.AppendLine("CurrentLanguageName=" + _loc.GetLanguageDisplayName(locale));
            sb.AppendLine("ShortcutsTitle=" + _loc.GetExtra(locale, "Shortcuts title"));
            sb.AppendLine("ShortcutUnassigned=" + _loc.GetExtra(locale, "Shortcut unassigned"));
            sb.AppendLine("ShortcutReset=" + _loc.GetExtra(locale, "Shortcut reset"));
            sb.AppendLine("ShortcutResetDone=" + _loc.GetExtra(locale, "Shortcut reset done"));
            sb.AppendLine("ShortcutInputTitle=" + _loc.GetExtra(locale, "Shortcut input title"));
            sb.AppendLine("ShortcutInputPromptFmt=" + _loc.GetExtra(locale, "Shortcut input prompt"));
            sb.AppendLine("ShortcutInvalid=" + _loc.GetExtra(locale, "Shortcut invalid"));
            sb.AppendLine("ShortcutConflictFmt=" + _loc.GetExtra(locale, "Shortcut conflict"));
            sb.AppendLine("ShortcutSavedFmt=" + _loc.GetExtra(locale, "Shortcut saved"));
            sb.AppendLine("LayerActive=" + _loc.GetExtra(locale, "Layer active"));
            sb.AppendLine("LayerExit=" + _loc.GetExtra(locale, "Layer exit"));

            sb.AppendLine("CmdSummary=" + _loc.GetExtra(locale, "Cmd summary"));
            sb.AppendLine("CmdCpu=" + _loc.GetExtra(locale, "Cmd cpu"));
            sb.AppendLine("CmdRam=" + _loc.GetExtra(locale, "Cmd ram"));
            sb.AppendLine("CmdDrives=" + _loc.GetExtra(locale, "Cmd drives"));
            sb.AppendLine("CmdWifi=" + _loc.GetExtra(locale, "Cmd wifi"));
            sb.AppendLine("CmdOs=" + _loc.GetExtra(locale, "Cmd os"));
            sb.AppendLine("CmdUptime=" + _loc.GetExtra(locale, "Cmd uptime"));
            sb.AppendLine("CmdGpu=" + _loc.GetExtra(locale, "Cmd gpu"));
            sb.AppendLine("CmdGpuMem=" + _loc.GetExtra(locale, "Cmd gpumem"));
            sb.AppendLine("CmdTemps=" + _loc.GetExtra(locale, "Cmd temps"));
            sb.AppendLine("CmdFans=" + _loc.GetExtra(locale, "Cmd fans"));
            sb.AppendLine("CmdLayer=" + _loc.GetExtra(locale, "Cmd layer"));
            sb.AppendLine("CmdSettings=" + _loc.GetExtra(locale, "Cmd settings"));
            sb.AppendLine("CmdDashboard=" + _loc.GetExtra(locale, "Cmd dashboard"));
            sb.AppendLine("CmdNetwork=" + _loc.GetExtra(locale, "Cmd network"));
            sb.AppendLine("CmdPower=" + _loc.GetExtra(locale, "Cmd power"));
            sb.AppendLine("CmdTopProcs=" + _loc.GetExtra(locale, "Cmd topprocs"));
            sb.AppendLine("DashRefresh=" + _loc.GetExtra(locale, "Dash refresh"));
            sb.AppendLine("DashCopyAll=" + _loc.GetExtra(locale, "Dash copy all"));
            sb.AppendLine("DashSettings=" + _loc.GetExtra(locale, "Dash settings"));
            sb.AppendLine("DashCopiedItemFmt=" + _loc.GetExtra(locale, "Dash copied item"));
            sb.AppendLine("MenuVisibleItems=" + _loc.GetExtra(locale, "Menu visible items"));
            sb.AppendLine("MenuAlerts=" + _loc.GetExtra(locale, "Menu alerts"));
            sb.AppendLine("MenuCopyFormatFmt=" + _loc.GetExtra(locale, "Menu copy format"));
            sb.AppendLine("MenuSoundEffectsFmt=" + _loc.GetExtra(locale, "Menu sound effects"));
            sb.AppendLine("VisibleTitle=" + _loc.GetExtra(locale, "Visible title"));
            sb.AppendLine("AlertsTitle=" + _loc.GetExtra(locale, "Alerts title"));
            sb.AppendLine("AlertRamFmt=" + _loc.GetExtra(locale, "Alert ram fmt"));
            sb.AppendLine("AlertCpuFmt=" + _loc.GetExtra(locale, "Alert cpu fmt"));
            sb.AppendLine("AlertDiskFmt=" + _loc.GetExtra(locale, "Alert disk fmt"));
            sb.AppendLine("AlertOff=" + _loc.GetExtra(locale, "Alert off"));
            sb.AppendLine("CopyFormatTitle=" + _loc.GetExtra(locale, "Copy format title"));
            sb.AppendLine("CopyFormatPlain=" + _loc.GetExtra(locale, "Copy format plain"));
            sb.AppendLine("CopyFormatMarkdown=" + _loc.GetExtra(locale, "Copy format markdown"));
            sb.AppendLine("SoundOn=" + _loc.GetExtra(locale, "Sound on"));
            sb.AppendLine("SoundOff=" + _loc.GetExtra(locale, "Sound off"));
            sb.AppendLine("StateOn=" + _loc.GetExtra(locale, "State on"));
            sb.AppendLine("StateOff=" + _loc.GetExtra(locale, "State off"));

            sb.AppendLine("[Languages]");
            sb.AppendLine("Count=" + LocaleData.OrderedCodes.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < LocaleData.OrderedCodes.Count; i++)
            {
                string c = LocaleData.OrderedCodes[i];
                sb.AppendLine("Code" + (i + 1).ToString(CultureInfo.InvariantCulture) + "=" + c);
                sb.AppendLine("Name" + (i + 1).ToString(CultureInfo.InvariantCulture) + "=" + _loc.GetLanguageDisplayName(c));
            }

            string dir = Path.GetDirectoryName(uiIniPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            lock (_uiSyncLock)
            {
                string tmpPath = uiIniPath + ".tmp";
                File.WriteAllText(tmpPath, sb.ToString(), Encoding.Default);
                File.Copy(tmpPath, uiIniPath, true);
                try { File.Delete(tmpPath); } catch { }
            }
        }

        public string GetAllPacked(string locale)
        {
            if (IsSoundEffectsEnabled())
            {
                SoundCuePlayer.PlayOpen();
            }

            string[] ids = new[] { "Summary", "Cpu", "Ram", "Drives", "Wifi", "Network", "Power", "TopProcs", "Os", "Uptime", "Gpu", "GpuMem", "HwTemps", "Fans" };
            string[] labels = new[]
            {
                _loc.GetExtra(locale, "Cmd summary"),
                _loc.GetExtra(locale, "Cmd cpu"),
                _loc.GetExtra(locale, "Cmd ram"),
                _loc.GetExtra(locale, "Cmd drives"),
                _loc.GetExtra(locale, "Cmd wifi"),
                _loc.GetExtra(locale, "Cmd network"),
                _loc.GetExtra(locale, "Cmd power"),
                _loc.GetExtra(locale, "Cmd topprocs"),
                _loc.GetExtra(locale, "Cmd os"),
                _loc.GetExtra(locale, "Cmd uptime"),
                _loc.GetExtra(locale, "Cmd gpu"),
                _loc.GetExtra(locale, "Cmd gpumem"),
                _loc.GetExtra(locale, "Cmd temps"),
                _loc.GetExtra(locale, "Cmd fans")
            };

            bool[] enabled = new bool[ids.Length];
            int any = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                enabled[i] = IsItemVisible(ids[i]);
                if (enabled[i]) any++;
            }
            if (any == 0) enabled[0] = true;

            string[] results = new string[ids.Length];
            List<Task> tasks = new List<Task>(ids.Length);
            for (int i = 0; i < ids.Length; i++)
            {
                if (!enabled[i]) continue;
                int idx = i;
                tasks.Add(Task.Factory.StartNew(() =>
                {
                    switch (idx)
                    {
                        case 0: results[idx] = GetSummary(locale); break;
                        case 1: results[idx] = GetProcessorDashboardInfo(locale); break;
                        case 2: results[idx] = GetRamInfo(locale); break;
                        case 3: results[idx] = GetDriveInfo(locale); break;
                        case 4: results[idx] = GetWifiInfo(locale); break;
                        case 5: results[idx] = GetNetworkInfo(locale); break;
                        case 6: results[idx] = GetPowerInfo(locale); break;
                        case 7: results[idx] = GetTopProcessesInfo(locale); break;
                        case 8: results[idx] = GetOsVersion(locale); break;
                        case 9: results[idx] = GetUptime(locale); break;
                        case 10: results[idx] = GetGpuInfo(locale); break;
                        case 11: results[idx] = GetGpuMemoryInfo(locale); break;
                        case 12: results[idx] = GetHardwareTempsInfo(locale); break;
                        case 13: results[idx] = GetFanSpeedsInfo(locale); break;
                    }
                }));
            }
            Task.WaitAll(tasks.ToArray());

            List<string> fields = new List<string>(25);
            fields.Add(GetCopyFormatSetting());
            for (int i = 0; i < ids.Length; i++)
            {
                if (!enabled[i]) continue;
                string raw = (results[i] ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\u001F", " ").Trim();
                string lbl = (labels[i] ?? "").Replace("\u001F", " ").Trim();
                fields.Add(lbl);
                fields.Add(raw);
            }
            return string.Join("\u001F", fields.ToArray());
        }

        public static void WriteAllIniFromPacked(string outIniPath, string packed)
        {
            string[] parts = (packed ?? "").Split('\u001F');
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[All]");
            if (parts.Length < 3 || (parts.Length - 1) % 2 != 0)
            {
                sb.AppendLine("Status=ERR");
            }
            else
            {
                string copyFmt = parts[0];
                int count = (parts.Length - 1) / 2;
                sb.AppendLine("Status=OK");
                sb.AppendLine("Count=" + count.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CopyFormat=" + copyFmt);
                for (int i = 0; i < count; i++)
                {
                    string lbl = parts[1 + i * 2];
                    string raw = parts[1 + i * 2 + 1];
                    string item = (lbl + ": " + raw).Replace("\x07", " ");
                    string idxStr = (i + 1).ToString(CultureInfo.InvariantCulture);
                    sb.AppendLine("Item" + idxStr + "=" + item);
                    sb.AppendLine("Label" + idxStr + "=" + lbl);
                    sb.AppendLine("Raw" + idxStr + "=" + raw);
                }
            }
            string dir = Path.GetDirectoryName(outIniPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(outIniPath, sb.ToString(), Encoding.Default);
        }

        public string ExecuteCommand(string cmd, string uiIniPath)
        {
            string locale = ActiveLocale();
            switch ((cmd ?? "").Trim().ToLowerInvariant())
            {
                case "all": return GetAllPacked(locale);
                case "summary": return GetSummary(locale);
                case "cpu": return GetProcessorInfo(locale);
                case "ram": return GetRamInfo(locale);
                case "drives": return GetDriveInfo(locale);
                case "wifi": return GetWifiInfo(locale);
                case "network": return GetNetworkInfo(locale);
                case "power": return GetPowerInfo(locale);
                case "topprocs": return GetTopProcessesInfo(locale);
                case "os": return GetOsVersion(locale);
                case "uptime": return GetUptime(locale);
                case "gpu": return GetGpuInfo(locale);
                case "gpumem": return GetGpuMemoryInfo(locale);
                case "temps": return GetHardwareTempsInfo(locale);
                case "fans": return GetFanSpeedsInfo(locale);
                case "test-wgpu": return GetGpuInfo(locale, true) + " | " + GetGpuMemoryInfo(locale, true);
                case "cue-open":
                    if (IsSoundEffectsEnabled()) SoundCuePlayer.PlayOpen();
                    return "OK";
                case "cue-copy":
                    if (IsSoundEffectsEnabled()) SoundCuePlayer.PlayCopy();
                    return "OK";
                case "sync-ui":
                    SyncUiStrings(uiIniPath);
                    return "OK";
                case "ping":
                    return "PONG";
                default:
                    return _loc.GetExtra(locale, "Helper error");
            }
        }
    }

    internal sealed class WifiEventWatcher : IDisposable
    {
        private sealed class WifiEventItem
        {
            public uint Code;
            public string Ssid;
        }

        private readonly LocalizationManager _loc;
        private readonly ResourceEngine _engine;
        private readonly string _moduleDir;
        private readonly ConcurrentQueue<WifiEventItem> _queue = new ConcurrentQueue<WifiEventItem>();
        private readonly AutoResetEvent _signal = new AutoResetEvent(false);
        private volatile bool _stopping;
        private Thread _workerThread;
        private IntPtr _clientHandle = IntPtr.Zero;
        private WlanNative.WLAN_NOTIFICATION_CALLBACK _callbackDelegate;

        public WifiEventWatcher(LocalizationManager loc, ResourceEngine engine, string moduleDir)
        {
            _loc = loc;
            _engine = engine;
            _moduleDir = moduleDir;
        }

        public void Start()
        {
            _workerThread = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = "RM_WifiNotificationWorker"
            };
            _workerThread.SetApartmentState(ApartmentState.STA);
            _workerThread.Start();

            try
            {
                uint negotiated;
                uint rc = WlanNative.WlanOpenHandle(
                    WlanNative.CLIENT_VERSION_WINDOWS_VISTA_OR_LATER,
                    IntPtr.Zero,
                    out negotiated,
                    out _clientHandle
                );
                if (rc == WlanNative.ERROR_SUCCESS && _clientHandle != IntPtr.Zero)
                {
                    _callbackDelegate = new WlanNative.WLAN_NOTIFICATION_CALLBACK(OnWlanNotification);
                    uint prev;
                    WlanNative.WlanRegisterNotification(
                        _clientHandle,
                        WlanNative.WLAN_NOTIFICATION_SOURCE_ACM,
                        true,
                        _callbackDelegate,
                        IntPtr.Zero,
                        IntPtr.Zero,
                        out prev
                    );
                }
            }
            catch
            {
            }
        }

        private void OnWlanNotification(IntPtr pData, IntPtr pCtx)
        {
            if (_stopping || pData == IntPtr.Zero) return;
            try
            {
                var data = (WlanNative.WLAN_NOTIFICATION_DATA)Marshal.PtrToStructure(pData, typeof(WlanNative.WLAN_NOTIFICATION_DATA));
                if (data.NotificationSource != WlanNative.WLAN_NOTIFICATION_SOURCE_ACM) return;

                if (data.NotificationCode == WlanNative.WLAN_NOTIFICATION_ACM_CONNECTION_COMPLETE)
                {
                    if (data.pData == IntPtr.Zero) return;
                    var conn = (WlanNative.WLAN_CONNECTION_NOTIFICATION_DATA)Marshal.PtrToStructure(data.pData, typeof(WlanNative.WLAN_CONNECTION_NOTIFICATION_DATA));
                    if (conn.wlanReasonCode != WlanNative.ERROR_SUCCESS) return;
                    _queue.Enqueue(new WifiEventItem { Code = data.NotificationCode, Ssid = WlanNative.DecodeSsid(conn.dot11Ssid) });
                    _signal.Set();
                }
                else if (data.NotificationCode == WlanNative.WLAN_NOTIFICATION_ACM_DISCONNECTED)
                {
                    if (data.pData == IntPtr.Zero) return;
                    var conn = (WlanNative.WLAN_CONNECTION_NOTIFICATION_DATA)Marshal.PtrToStructure(data.pData, typeof(WlanNative.WLAN_CONNECTION_NOTIFICATION_DATA));
                    _queue.Enqueue(new WifiEventItem { Code = data.NotificationCode, Ssid = WlanNative.DecodeSsid(conn.dot11Ssid) });
                    _signal.Set();
                }
                else if (data.NotificationCode == WlanNative.WLAN_NOTIFICATION_ACM_INTERFACE_ARRIVAL
                    || data.NotificationCode == WlanNative.WLAN_NOTIFICATION_ACM_INTERFACE_REMOVAL)
                {
                    _queue.Enqueue(new WifiEventItem { Code = data.NotificationCode, Ssid = "" });
                    _signal.Set();
                }
            }
            catch
            {
            }
        }

        private void WorkerLoop()
        {
            object jawsApi = null;
            while (!_stopping)
            {
                _signal.WaitOne(1000);
                if (_stopping) break;

                WifiEventItem item;
                while (!_stopping && _queue.TryDequeue(out item))
                {
                    string mode = _engine.GetWifiNotifySetting();
                    if (mode == "off") continue;

                    string locale = _engine.ActiveLocale();
                    string text = "";
                    string wavName = "";
                    if (item.Code == WlanNative.WLAN_NOTIFICATION_ACM_CONNECTION_COMPLETE)
                    {
                        text = _loc.FormatPositional(_loc.Get(locale, "Connected to {}"), item.Ssid);
                        wavName = "connect.wav";
                    }
                    else if (item.Code == WlanNative.WLAN_NOTIFICATION_ACM_DISCONNECTED)
                    {
                        text = _loc.FormatPositional(_loc.Get(locale, "Disconnected from {}"), item.Ssid);
                        wavName = "disconnect.wav";
                    }
                    else if (item.Code == WlanNative.WLAN_NOTIFICATION_ACM_INTERFACE_ARRIVAL)
                    {
                        text = _loc.Get(locale, "A wireless device has been enabled");
                        wavName = "connect.wav";
                    }
                    else if (item.Code == WlanNative.WLAN_NOTIFICATION_ACM_INTERFACE_REMOVAL)
                    {
                        text = _loc.Get(locale, "A wireless device has been disabled");
                        wavName = "disconnect.wav";
                    }

                    if ((mode == "sound" || mode == "both") && !string.IsNullOrEmpty(wavName))
                    {
                        string wavPath = Path.Combine(_moduleDir, wavName);
                        if (File.Exists(wavPath))
                        {
                            Win32Native.PlaySound(wavPath, IntPtr.Zero, Win32Native.SND_ASYNC | Win32Native.SND_NODEFAULT | Win32Native.SND_FILENAME);
                        }
                    }

                    if ((mode == "message" || mode == "both") && !string.IsNullOrEmpty(text))
                    {
                        SpeakViaJaws(ref jawsApi, text);
                    }
                }
            }

            if (jawsApi != null)
            {
                try { Marshal.FinalReleaseComObject(jawsApi); } catch { }
            }
        }

        private static void SpeakViaJaws(ref object jawsApi, string text)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (jawsApi == null)
                    {
                        Type t = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                        if (t == null) return;
                        jawsApi = Activator.CreateInstance(t);
                    }
                    jawsApi.GetType().InvokeMember(
                        "SayString",
                        System.Reflection.BindingFlags.InvokeMethod,
                        null,
                        jawsApi,
                        new object[] { text, false }
                    );
                    return;
                }
                catch
                {
                    if (jawsApi != null)
                    {
                        try { Marshal.FinalReleaseComObject(jawsApi); } catch { }
                        jawsApi = null;
                    }
                }
            }
        }

        public void Dispose()
        {
            _stopping = true;
            _signal.Set();
            if (_clientHandle != IntPtr.Zero)
            {
                try
                {
                    uint prev;
                    WlanNative.WlanRegisterNotification(
                        _clientHandle,
                        WlanNative.WLAN_NOTIFICATION_SOURCE_NONE,
                        true,
                        _callbackDelegate,
                        IntPtr.Zero,
                        IntPtr.Zero,
                        out prev
                    );
                    WlanNative.WlanCloseHandle(_clientHandle, IntPtr.Zero);
                }
                catch
                {
                }
                _clientHandle = IntPtr.Zero;
            }
            if (_workerThread != null && _workerThread.IsAlive)
            {
                _workerThread.Join(1000);
            }
            _signal.Dispose();
        }
    }

    internal static class Program
    {
        private static string ComputeScopeHash(string iniPath)
        {
            string norm = string.IsNullOrEmpty(iniPath) ? "default" : Path.GetFullPath(iniPath).ToLowerInvariant();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(norm));
                StringBuilder sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static int RunDaemon(string iniPath, string uiIniPath, string jawsLang)
        {
            string scope = ComputeScopeHash(iniPath);
            string mutexName = @"Local\ResourceMonitorJawsDaemon_" + scope;
            string pipeName = "ResourceMonitorJawsPipe_" + scope;

            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                LocalizationManager loc = new LocalizationManager();
                CpuSampler cpu = new CpuSampler();
                NvidiaGpuCollector gpu = new NvidiaGpuCollector();
                WindowsGpuCollector winGpu = new WindowsGpuCollector();
                NetSampler net = new NetSampler();
                TopProcessSampler topProcs = new TopProcessSampler();
                HardwareSensorClient sensors = new HardwareSensorClient();
                ResourceEngine engine = new ResourceEngine(loc, cpu, gpu, winGpu, net, topProcs, sensors, iniPath, jawsLang);
                engine.SyncUiStrings(uiIniPath);
                ThreadPool.QueueUserWorkItem(_ => sensors.TryStartBasicDaemon());

                using (ManualResetEventSlim stopEvent = new ManualResetEventSlim(false))
                using (WifiEventWatcher wifiWatcher = new WifiEventWatcher(loc, engine, AppDomain.CurrentDomain.BaseDirectory))
                {
                    bool ramAlerted = false;
                    bool cpuAlerted = false;
                    int cpuHighStreak = 0;
                    HashSet<string> diskAlerted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    object alertJawsApi = null;
                    int tickLoop = 0;

                    Thread cpuThread = new Thread(() =>
                    {
                        while (!stopEvent.IsSet)
                        {
                            if (stopEvent.Wait(1000)) break;
                            cpu.Sample();
                            net.Sample();
                            tickLoop++;
                            if (tickLoop % 2 == 0)
                            {
                                topProcs.Sample();
                            }

                            // Optional background threshold alerts (all default Off = 0)
                            int ramThresh = engine.GetAlertThreshold("AlertRamThreshold");
                            int cpuThresh = engine.GetAlertThreshold("AlertCpuThreshold");
                            int diskThresh = engine.GetAlertThreshold("AlertDiskThreshold");
                            if (ramThresh > 0)
                            {
                                Win32Native.MEMORYSTATUSEX mem = new Win32Native.MEMORYSTATUSEX();
                                mem.dwLength = (uint)Marshal.SizeOf(typeof(Win32Native.MEMORYSTATUSEX));
                                if (Win32Native.GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
                                {
                                    int pct = (int)Math.Round((double)(mem.ullTotalPhys - mem.ullAvailPhys) / mem.ullTotalPhys * 100.0);
                                    if (!ramAlerted && pct >= ramThresh)
                                    {
                                        ramAlerted = true;
                                        string msg = loc.FormatNamed(loc.GetExtra(engine.ActiveLocale(), "Alert ram msg"), new KeyValuePair<string, object>("pct", pct));
                                        SpeakAlertViaJaws(ref alertJawsApi, msg);
                                    }
                                    else if (ramAlerted && pct <= ramThresh - 5)
                                    {
                                        ramAlerted = false;
                                    }
                                }
                            }
                            if (cpuThresh > 0)
                            {
                                double avg;
                                double[] cores;
                                cpu.GetLoads(out avg, out cores);
                                if (avg >= cpuThresh) cpuHighStreak++;
                                else cpuHighStreak = 0;

                                if (!cpuAlerted && cpuHighStreak >= 10)
                                {
                                    cpuAlerted = true;
                                    string msg = loc.FormatNamed(loc.GetExtra(engine.ActiveLocale(), "Alert cpu msg"), new KeyValuePair<string, object>("pct", cpuThresh));
                                    SpeakAlertViaJaws(ref alertJawsApi, msg);
                                }
                                else if (cpuAlerted && avg <= cpuThresh - 5)
                                {
                                    cpuAlerted = false;
                                }
                            }
                            if (diskThresh > 0 && tickLoop % 30 == 0)
                            {
                                try
                                {
                                    foreach (DriveInfo d in DriveInfo.GetDrives())
                                    {
                                        if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize <= 0) continue;
                                        int pct = (int)Math.Round((double)(d.TotalSize - d.TotalFreeSpace) / d.TotalSize * 100.0);
                                        if (!diskAlerted.Contains(d.Name) && pct >= diskThresh)
                                        {
                                            diskAlerted.Add(d.Name);
                                            string msg = loc.FormatNamed(
                                                loc.GetExtra(engine.ActiveLocale(), "Alert disk msg"),
                                                new KeyValuePair<string, object>("drive", d.Name),
                                                new KeyValuePair<string, object>("pct", pct)
                                            );
                                            SpeakAlertViaJaws(ref alertJawsApi, msg);
                                        }
                                        else if (diskAlerted.Contains(d.Name) && pct <= diskThresh - 5)
                                        {
                                            diskAlerted.Remove(d.Name);
                                        }
                                    }
                                }
                                catch { }
                            }
                        }
                        if (alertJawsApi != null)
                        {
                            try { Marshal.FinalReleaseComObject(alertJawsApi); } catch { }
                        }
                    })
                    {
                        IsBackground = true,
                        Name = "RM_CpuNetProcSampler"
                    };
                    cpuThread.SetApartmentState(ApartmentState.STA);
                    cpuThread.Start();
                    wifiWatcher.Start();

                    // Pre-post multiple concurrent async pipe listeners to eliminate connection drops under burst load
                    int listenerCount = 8;
                    Thread[] acceptThreads = new Thread[listenerCount];
                    for (int i = 0; i < listenerCount; i++)
                    {
                        acceptThreads[i] = new Thread(() =>
                        {
                            while (!stopEvent.IsSet)
                            {
                                NamedPipeServerStream server = null;
                                try
                                {
                                    server = new NamedPipeServerStream(
                                        pipeName,
                                        PipeDirection.InOut,
                                        NamedPipeServerStream.MaxAllowedServerInstances,
                                        PipeTransmissionMode.Byte,
                                        PipeOptions.Asynchronous
                                    );
                                    IAsyncResult ar = server.BeginWaitForConnection(null, null);
                                    WaitHandle.WaitAny(new[] { ar.AsyncWaitHandle, stopEvent.WaitHandle });
                                    if (stopEvent.IsSet)
                                    {
                                        server.Dispose();
                                        break;
                                    }
                                    server.EndWaitForConnection(ar);

                                    using (server)
                                    {
                                        HandlePipeClient(server, engine, uiIniPath, stopEvent);
                                    }
                                }
                                catch
                                {
                                    if (server != null) server.Dispose();
                                    if (!stopEvent.IsSet) Thread.Sleep(10);
                                }
                            }
                        })
                        {
                            IsBackground = true,
                            Name = "RM_PipeListener_" + i
                        };
                        acceptThreads[i].Start();
                    }

                    stopEvent.Wait();
                    foreach (Thread t in acceptThreads) t.Join(1000);
                    cpuThread.Join(1000);
                }
            }
            return 0;
        }

        private static void SpeakAlertViaJaws(ref object jawsApi, string text)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (jawsApi == null)
                    {
                        Type t = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                        if (t == null) return;
                        jawsApi = Activator.CreateInstance(t);
                    }
                    jawsApi.GetType().InvokeMember(
                        "SayString",
                        System.Reflection.BindingFlags.InvokeMethod,
                        null,
                        jawsApi,
                        new object[] { text, false }
                    );
                    return;
                }
                catch
                {
                    if (jawsApi != null)
                    {
                        try { Marshal.FinalReleaseComObject(jawsApi); } catch { }
                        jawsApi = null;
                    }
                }
            }
        }

        private static void HandlePipeClient(NamedPipeServerStream pipe, ResourceEngine engine, string defaultUiIni, ManualResetEventSlim stopEvent)
        {
            try
            {
                using (StreamReader reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, true))
                using (StreamWriter writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, true))
                {
                    string req = reader.ReadLine();
                    if (string.IsNullOrEmpty(req)) return;
                    string[] parts = req.Split(new[] { '\t' }, 2);
                    string cmd = parts[0].Trim();
                    string uiPath = (parts.Length > 1 && !string.IsNullOrEmpty(parts[1])) ? parts[1] : defaultUiIni;
                    if (string.Equals(cmd, "stop", StringComparison.OrdinalIgnoreCase))
                    {
                        writer.WriteLine("STOPPING");
                        writer.Flush();
                        try { pipe.WaitForPipeDrain(); } catch { }
                        stopEvent.Set();
                        return;
                    }
                    string result = engine.ExecuteCommand(cmd, uiPath);
                    writer.WriteLine(result.Replace("\r", " ").Replace("\n", " "));
                    writer.Flush();
                    try { pipe.WaitForPipeDrain(); } catch { }
                }
            }
            catch
            {
            }
        }

        private static bool TryQueryPipe(string pipeName, string cmd, string uiIniPath, int timeoutMs, out string response)
        {
            response = null;
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut))
                {
                    client.Connect(timeoutMs);
                    using (StreamWriter writer = new StreamWriter(client, new UTF8Encoding(false), 1024, true))
                    using (StreamReader reader = new StreamReader(client, Encoding.UTF8, false, 1024, true))
                    {
                        writer.WriteLine(cmd + "\t" + (uiIniPath ?? ""));
                        writer.Flush();
                        response = reader.ReadLine();
                        return response != null;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            bool isDaemon = false;
            string cmd = "";
            string iniPath = "";
            string outIniPath = "";
            string uiIniPath = "";
            string jawsLang = "";
            bool printStdout = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--daemon") isDaemon = true;
                else if (a == "--stdout") printStdout = true;
                else if (a == "--cmd" && i + 1 < args.Length) cmd = args[++i];
                else if (a == "--ini" && i + 1 < args.Length) iniPath = args[++i];
                else if (a == "--out" && i + 1 < args.Length) outIniPath = args[++i];
                else if (a == "--ui-ini" && i + 1 < args.Length) uiIniPath = args[++i];
                else if (a == "--jaws-lang" && i + 1 < args.Length) jawsLang = args[++i];
            }

            if (string.IsNullOrEmpty(iniPath))
            {
                iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resource_monitor.ini");
            }
            if (string.IsNullOrEmpty(uiIniPath))
            {
                uiIniPath = Path.Combine(Path.GetDirectoryName(iniPath) ?? AppDomain.CurrentDomain.BaseDirectory, "resource_monitor_ui.ini");
            }
            if (string.IsNullOrEmpty(outIniPath))
            {
                outIniPath = iniPath;
            }

            if (isDaemon)
            {
                return RunDaemon(iniPath, uiIniPath, jawsLang);
            }

            if (string.IsNullOrEmpty(cmd))
            {
                return 1;
            }

            string scope = ComputeScopeHash(iniPath);
            string pipeName = "ResourceMonitorJawsPipe_" + scope;
            string resultText;
            if (!TryQueryPipe(pipeName, cmd, uiIniPath, 80, out resultText))
            {
                if (string.Equals(cmd, "stop", StringComparison.OrdinalIgnoreCase))
                {
                    return 0;
                }
                LocalizationManager loc = new LocalizationManager();
                CpuSampler cpu = new CpuSampler();
                NvidiaGpuCollector gpu = new NvidiaGpuCollector();
                WindowsGpuCollector winGpu = new WindowsGpuCollector();
                NetSampler net = new NetSampler();
                TopProcessSampler topProcs = new TopProcessSampler();
                HardwareSensorClient sensors = new HardwareSensorClient();
                ResourceEngine engine = new ResourceEngine(loc, cpu, gpu, winGpu, net, topProcs, sensors, iniPath, jawsLang);
                if (string.Equals(cmd, "summary", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cmd, "cpu", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cmd, "all", StringComparison.OrdinalIgnoreCase))
                {
                    Thread.Sleep(150);
                    cpu.Sample();
                }
                resultText = engine.ExecuteCommand(cmd, uiIniPath);
            }

            if (printStdout)
            {
                byte[] utf8 = Encoding.UTF8.GetBytes(resultText + Environment.NewLine);
                using (Stream stdout = Console.OpenStandardOutput())
                {
                    stdout.Write(utf8, 0, utf8.Length);
                    stdout.Flush();
                }
            }
            else if (string.Equals(cmd, "all", StringComparison.OrdinalIgnoreCase))
            {
                ResourceEngine.WriteAllIniFromPacked(outIniPath, resultText);
            }
            else if (!string.Equals(cmd, "sync-ui", StringComparison.OrdinalIgnoreCase))
            {
                IniNative.WriteValue("Result", "Status", "OK", outIniPath);
                IniNative.WriteValue("Result", "Text", resultText, outIniPath);
            }
            return 0;
        }
    }
}
