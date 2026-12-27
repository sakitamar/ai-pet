using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Claudia
{
    static class CodexQuota
    {
        internal static string FindExecutable()
        {
            var desktopBin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAI", "Codex", "bin");
            var candidates = Directory.Exists(desktopBin)
                ? Directory.EnumerateDirectories(desktopBin).Select(dir => Path.Combine(dir, "codex.exe"))
                    .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc)
                : Enumerable.Empty<string>();
            return candidates.FirstOrDefault() ?? (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
                .Where(Path.IsPathRooted).Select(dir => Path.Combine(dir, "codex.exe")).FirstOrDefault(File.Exists);
        }

        internal static async Task<Dictionary<string, object>> ReadAsync(CancellationToken cancel)
        {
            var exe = FindExecutable();
            if (exe == null) throw new FileNotFoundException("找不到 Codex 程序");
            using (var process = Process.Start(new ProcessStartInfo(exe, "app-server --listen stdio://")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }))
            {
                try
                {
                    process.BeginErrorReadLine();
                    var reply = ExchangeAsync(process);
                    if (await Task.WhenAny(reply, Task.Delay(TimeSpan.FromSeconds(20), cancel)).ConfigureAwait(false) != reply)
                    {
                        // Observe a possible pipe failure when the timed-out child is closed below.
                        _ = reply.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                        cancel.ThrowIfCancellationRequested();
                        throw new TimeoutException();
                    }
                    return await reply.ConfigureAwait(false);
                }
                finally
                {
                    try { if (!process.HasExited) process.Kill(); }
                    catch (InvalidOperationException) { }
                }
            }
        }

        static async Task<Dictionary<string, object>> ExchangeAsync(Process process)
        {
            const string init = "{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"claudia_pet\",\"title\":\"Claudia Pet\",\"version\":\"0.4.2\"}}}";
            await process.StandardInput.WriteLineAsync(init).ConfigureAwait(false);
            var json = new JavaScriptSerializer();
            string line;
            while ((line = await process.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
            {
                var message = json.DeserializeObject(line) as Dictionary<string, object>;
                var id = Value(message, "id");
                if (!Equals(id, 1) && !Equals(id, 2)) continue;
                if (Value(message, "error") != null) throw new InvalidOperationException("Codex 拒绝了额度查询");
                if (Equals(id, 2)) return ToDisplay(Value(message, "result") as Dictionary<string, object>);
                await process.StandardInput.WriteLineAsync("{\"method\":\"initialized\"}").ConfigureAwait(false);
                await process.StandardInput.WriteLineAsync("{\"id\":2,\"method\":\"account/rateLimits/read\"}").ConfigureAwait(false);
            }
            throw new IOException("Codex 在返回额度前退出");
        }

        static object Value(Dictionary<string, object> data, string key) =>
            data != null && data.TryGetValue(key, out var value) ? value : null;

        internal static Dictionary<string, object> ToDisplay(Dictionary<string, object> result)
        {
            var byId = Value(result, "rateLimitsByLimitId") as Dictionary<string, object>;
            var limits = (Value(byId, "codex") ?? Value(result, "rateLimits")) as Dictionary<string, object>;
            var bars = new List<Dictionary<string, object>>();
            if (limits != null && (Value(limits, "limitId") == null || Equals(Value(limits, "limitId"), "codex")))
            {
                AddWindow(bars, Value(limits, "primary") as Dictionary<string, object>);
                AddWindow(bars, Value(limits, "secondary") as Dictionary<string, object>);
            }
            return new Dictionary<string, object>
            {
                ["source"] = "local", ["bars"] = bars, ["text"] = "Codex 暂无额度数据"
            };
        }

        static void AddWindow(List<Dictionary<string, object>> bars, Dictionary<string, object> window)
        {
            if (!(Value(window, "usedPercent") is int used) || used < 0 || used > 100) return;
            var minutes = Value(window, "windowDurationMins") as int? ?? 0;
            var label = minutes == 10080 ? "本周" : minutes == 1440 ? "每日" :
                minutes > 0 && minutes % 60 == 0 ? $"{minutes / 60}小时" : minutes > 0 ? $"{minutes}分钟" : "额度";
            bars.Add(new Dictionary<string, object>
            {
                ["label"] = label, ["left"] = (100 - used) / 100.0, ["reset"] = Value(window, "resetsAt")
            });
        }
    }
}
