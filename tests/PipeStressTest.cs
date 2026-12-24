using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PipeStressTest
{
    internal static class Program
    {
        private static string ComputeScopeHash(string iniPath)
        {
            string norm = Path.GetFullPath(iniPath).ToLowerInvariant();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(norm));
                StringBuilder sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static int Main(string[] args)
        {
            string iniPath = args[0];
            string uiIniPath = args[1];
            string pipeName = "ResourceMonitorJawsPipe_" + ComputeScopeHash(iniPath);

            // Fast pipe commands (excluding external nvidia-smi subprocess & network drive probe) + mixed load
            string[] fastCmds = { "summary", "cpu", "ram", "wifi", "os", "uptime", "sync-ui", "ping" };
            int threadCount = 32;
            int requestsPerThread = 20;
            int totalRequests = threadCount * requestsPerThread;

            double[] latencies = new double[totalRequests];
            int errors = 0;
            int completed = 0;
            ManualResetEventSlim go = new ManualResetEventSlim(false);
            Thread[] threads = new Thread[threadCount];

            for (int t = 0; t < threadCount; t++)
            {
                int tid = t;
                threads[t] = new Thread(() =>
                {
                    go.Wait();
                    for (int r = 0; r < requestsPerThread; r++)
                    {
                        string cmd = fastCmds[(tid + r) % fastCmds.Length];
                        Stopwatch sw = Stopwatch.StartNew();
                        try
                        {
                            using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut))
                            {
                                client.Connect(2000);
                                using (StreamWriter writer = new StreamWriter(client, new UTF8Encoding(false), 1024, true))
                                using (StreamReader reader = new StreamReader(client, Encoding.UTF8, false, 1024, true))
                                {
                                    writer.WriteLine(cmd + "\t" + uiIniPath);
                                    writer.Flush();
                                    string resp = reader.ReadLine();
                                    if (string.IsNullOrEmpty(resp))
                                    {
                                        Interlocked.Increment(ref errors);
                                    }
                                    else if (cmd == "ping" && resp != "PONG")
                                    {
                                        Interlocked.Increment(ref errors);
                                    }
                                    else if (cmd == "sync-ui" && resp != "OK")
                                    {
                                        Interlocked.Increment(ref errors);
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.Error.WriteLine("Thread " + tid + " error: " + ex.Message);
                            Interlocked.Increment(ref errors);
                        }
                        sw.Stop();
                        latencies[tid * requestsPerThread + r] = sw.Elapsed.TotalMilliseconds;
                        Interlocked.Increment(ref completed);
                    }
                });
                threads[t].Start();
            }

            Stopwatch totalSw = Stopwatch.StartNew();
            go.Set();
            foreach (Thread th in threads) th.Join();
            totalSw.Stop();

            Array.Sort(latencies);
            double sum = 0;
            foreach (double l in latencies) sum += l;
            double avg = sum / latencies.Length;
            double p50 = latencies[(int)(latencies.Length * 0.50)];
            double p95 = latencies[(int)(latencies.Length * 0.95)];
            double p99 = latencies[(int)(latencies.Length * 0.99)];
            double max = latencies[latencies.Length - 1];
            double rps = totalRequests / totalSw.Elapsed.TotalSeconds;

            Console.WriteLine(string.Format(
                "  32 threads x 20 reqs = {0} pipe requests in {1:F1} ms ({2:F0} req/s), Errors={3}",
                totalRequests, totalSw.Elapsed.TotalMilliseconds, rps, errors));
            Console.WriteLine(string.Format(
                "  Pipe latency: avg={0:F2} ms, p50={1:F2} ms, p95={2:F2} ms, p99={3:F2} ms, max={4:F2} ms",
                avg, p50, p95, p99, max));

            return errors == 0 ? 0 : 1;
        }
    }
}
