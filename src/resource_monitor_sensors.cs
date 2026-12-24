using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using LibreHardwareMonitor.Hardware;

namespace ResourceMonitorJawsSensors
{
    internal sealed class SensorSampler : IDisposable
    {
        private readonly object _lock = new object();
        private Computer _computer;
        private bool _opened;
        private DateTime _lastUpdateUtc = DateTime.MinValue;
        private string _cachedPayload = "";

        public void Open()
        {
            lock (_lock)
            {
                if (_opened) return;
                _computer = new Computer
                {
                    IsGpuEnabled = true
                };
                _computer.Open();
                _opened = true;
            }
        }

        private static string CleanToken(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace('\r', ' ').Replace('\n', ' ').Replace('\x1E', ' ').Replace('\x1F', ' ').Replace('|', '/').Trim();
        }

        private static bool IsValidTemp(float val)
        {
            if (float.IsNaN(val) || float.IsInfinity(val)) return false;
            return val > 1.0f && val <= 135.0f;
        }

        private void UpdateRecursive(IHardware hw)
        {
            try { hw.Update(); } catch { }
            foreach (IHardware sub in hw.SubHardware)
            {
                UpdateRecursive(sub);
            }
        }

        private void CollectHardware(IHardware hw, List<string> records)
        {
            Dictionary<string, float> controlsByName = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType == SensorType.Control && s.Value.HasValue && !float.IsNaN(s.Value.Value))
                {
                    controlsByName[s.Name ?? ""] = s.Value.Value;
                }
            }

            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType == SensorType.Temperature && s.Value.HasValue && IsValidTemp(s.Value.Value))
                {
                    records.Add("TEMP\x1F" + "GPU\x1F" + CleanToken(hw.Name) + "\x1F" + CleanToken(s.Name) + "\x1F" + s.Value.Value.ToString("0.0", CultureInfo.InvariantCulture));
                }
                else if (s.SensorType == SensorType.Fan && s.Value.HasValue && !float.IsNaN(s.Value.Value) && s.Value.Value >= 0.0f)
                {
                    float ctrl;
                    string pctStr = controlsByName.TryGetValue(s.Name ?? "", out ctrl)
                        ? Math.Round(ctrl).ToString("0", CultureInfo.InvariantCulture)
                        : "";
                    records.Add("FAN\x1F" + "GPU\x1F" + CleanToken(hw.Name) + "\x1F" + CleanToken(s.Name) + "\x1F"
                        + Math.Round(s.Value.Value).ToString("0", CultureInfo.InvariantCulture) + "\x1F" + pctStr);
                }
            }

            foreach (IHardware sub in hw.SubHardware)
            {
                CollectHardware(sub, records);
            }
        }

        public string GetSerializedSnapshot()
        {
            lock (_lock)
            {
                if (!_opened) Open();
                if (!string.IsNullOrEmpty(_cachedPayload) && (DateTime.UtcNow - _lastUpdateUtc).TotalMilliseconds < 1000)
                {
                    return _cachedPayload;
                }

                List<string> records = new List<string>();
                foreach (IHardware hw in _computer.Hardware)
                {
                    UpdateRecursive(hw);
                    CollectHardware(hw, records);
                }

                _cachedPayload = "OK\x1E" + string.Join("\x1E", records.ToArray());
                _lastUpdateUtc = DateTime.UtcNow;
                return _cachedPayload;
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_opened && _computer != null)
                {
                    try { _computer.Close(); } catch { }
                    _computer = null;
                    _opened = false;
                }
            }
        }
    }

    internal static class Program
    {
        private const string PipeName = "ResourceMonitorJawsSensors";
        private const string MutexName = @"Local\ResourceMonitorJawsSensors_V1";
        private static readonly ManualResetEventSlim StopEvent = new ManualResetEventSlim(false);
        private static SensorSampler _sampler;

        [STAThread]
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveLocalLhmAssembly;
            return RunMain(args);
        }

        private static Assembly ResolveLocalLhmAssembly(object sender, ResolveEventArgs args)
        {
            try
            {
                string shortName = new AssemblyName(args.Name).Name + ".dll";
                string exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? AppDomain.CurrentDomain.BaseDirectory;
                string p1 = Path.Combine(Path.Combine(exeDir, "lhm"), shortName);
                if (File.Exists(p1)) return Assembly.LoadFrom(p1);
                string p2 = Path.Combine(exeDir, shortName);
                if (File.Exists(p2)) return Assembly.LoadFrom(p2);
            }
            catch
            {
            }
            return null;
        }

        private static void TrySendStopPipe()
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut))
                {
                    client.Connect(800);
                    byte[] req = Encoding.UTF8.GetBytes("STOP\n");
                    client.Write(req, 0, req.Length);
                    client.Flush();
                    byte[] buf = new byte[256];
                    client.Read(buf, 0, buf.Length);
                }
            }
            catch
            {
            }
        }

        private static int RunMain(string[] args)
        {
            string mode = "--daemon";
            string outPath = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = (args[i] ?? "").Trim();
                    string al = a.ToLowerInvariant();
                    if (al == "--daemon" || al == "--once" || al == "--stop")
                    {
                        mode = al;
                    }
                    else if (al.StartsWith("--out="))
                    {
                        outPath = a.Substring(6).Trim('"');
                    }
                    else if (!al.StartsWith("-") && string.IsNullOrEmpty(outPath))
                    {
                        outPath = a.Trim('"');
                    }
                }
            }

            if (mode == "--stop")
            {
                TrySendStopPipe();
                return 0;
            }

            if (mode == "--once")
            {
                using (SensorSampler sampler = new SensorSampler())
                {
                    sampler.Open();
                    string payload = sampler.GetSerializedSnapshot();
                    if (!string.IsNullOrEmpty(outPath))
                    {
                        File.WriteAllText(outPath, payload, Encoding.UTF8);
                    }
                    return 0;
                }
            }

            bool createdNew;
            using (Mutex single = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                try
                {
                    using (_sampler = new SensorSampler())
                    {
                        _sampler.Open();
                        _sampler.GetSerializedSnapshot();

                        for (int i = 0; i < 4; i++)
                        {
                            Thread t = new Thread(PipeListenerLoop)
                            {
                                IsBackground = true,
                                Name = "RM_SensorPipe_" + i.ToString(CultureInfo.InvariantCulture)
                            };
                            t.Start();
                        }

                        StopEvent.Wait();
                    }
                }
                finally
                {
                    try { single.ReleaseMutex(); } catch { }
                }
            }
            return 0;
        }

        private static PipeSecurity BuildPipeSecurity()
        {
            PipeSecurity ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
                PipeAccessRights.ReadWrite,
                AccessControlType.Allow));
            return ps;
        }

        private static void PipeListenerLoop()
        {
            PipeSecurity pipeSec = BuildPipeSecurity();
            while (!StopEvent.IsSet)
            {
                NamedPipeServerStream server = null;
                try
                {
                    server = new NamedPipeServerStream(
                        PipeName,
                        PipeDirection.InOut,
                        8,
                        PipeTransmissionMode.Message,
                        PipeOptions.Asynchronous,
                        4096,
                        32768,
                        pipeSec);

                    IAsyncResult iar = server.BeginWaitForConnection(null, null);
                    WaitHandle[] waits = new WaitHandle[] { iar.AsyncWaitHandle, StopEvent.WaitHandle };
                    int idx = WaitHandle.WaitAny(waits);
                    if (idx == 1)
                    {
                        break;
                    }
                    server.EndWaitForConnection(iar);

                    byte[] reqBuf = new byte[4096];
                    int n = server.Read(reqBuf, 0, reqBuf.Length);
                    string req = Encoding.UTF8.GetString(reqBuf, 0, n).Trim();

                    string resp;
                    if (string.Equals(req, "PING", StringComparison.OrdinalIgnoreCase))
                    {
                        resp = "OK";
                    }
                    else if (string.Equals(req, "STOP", StringComparison.OrdinalIgnoreCase))
                    {
                        resp = "OK|STOPPING";
                        byte[] stopBytes = Encoding.UTF8.GetBytes(resp);
                        server.Write(stopBytes, 0, stopBytes.Length);
                        server.Flush();
                        StopEvent.Set();
                        break;
                    }
                    else
                    {
                        resp = _sampler.GetSerializedSnapshot();
                    }

                    byte[] respBytes = Encoding.UTF8.GetBytes(resp);
                    server.Write(respBytes, 0, respBytes.Length);
                    server.Flush();
                }
                catch
                {
                    Thread.Sleep(50);
                }
                finally
                {
                    if (server != null)
                    {
                        try { server.Dispose(); } catch { }
                    }
                }
            }
        }
    }
}
