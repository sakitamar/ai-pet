using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Claudia
{
    sealed partial class Pet
    {
        static string CodexQuotaFile => Path.Combine(Store.State, "codex-quota.json");
        static string CodexActivityFile => Path.Combine(Store.State, "codex-activity.json");

        void StartCodexActivity()
        {
            if (!Store.CodexMode) return;
            Every(TimeSpan.FromSeconds(2), () =>
            {
                if (!ready) return;
                var input = new LASTINPUTINFO { Size = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (GetLastInputInfo(ref input)) Js($"setDesktopIdle({unchecked((uint)Environment.TickCount - input.Tick)})");
            });
            if (!Store.IsMain) return;
            var home = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (string.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            bool pending = false, closed = false, reported = false;
            string last = null;
            var written = DateTime.MinValue;
            Window.Closed += (_, __) => closed = true;

            async void Refresh()
            {
                if (pending || closed) return;
                pending = true;
                try
                {
                    var rows = await Task.Run(() => CodexActivity.Read(home));
                    if (closed) return;
                    var json = Store.Json.Serialize(rows);
                    var now = DateTime.UtcNow;
                    if (json != last || now - written >= TimeSpan.FromSeconds(15))
                    {
                        Store.WriteJson(CodexActivityFile, new { entries = rows });
                        last = json; written = now;
                    }
                    reported = false;
                }
                catch (Exception e)
                {
                    if (!reported) { Store.Log("Codex 工作状态读取失败: " + e.Message); reported = true; }
                }
                finally { pending = false; }
            }

            Every(TimeSpan.FromMilliseconds(1250), Refresh);
            Refresh();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        void StartCodexQuota()
        {
            if (!Store.CodexMode || !Store.IsMain) return;
            var cancel = new CancellationTokenSource();
            Window.Closed += (_, __) => cancel.Cancel();
            var pending = false;

            async void Refresh()
            {
                if (pending || cancel.IsCancellationRequested) return;
                pending = true;
                try
                {
                    Dictionary<string, object> display;
                    try { display = await Task.Run(() => CodexQuota.ReadAsync(cancel.Token)); }
                    catch (OperationCanceledException) when (cancel.IsCancellationRequested) { return; }
                    catch (Exception e)
                    {
                        Store.Log("Codex 额度刷新失败: " + e.GetType().Name);
                        display = new Dictionary<string, object> { ["source"] = "local", ["text"] = "Gemini 额度暂不可用" };
                    }
                    if (!cancel.IsCancellationRequested) {
                        Store.WriteJson(CodexQuotaFile, display);
                        if (CodexQuota.FetchedAt > DateTime.MinValue) File.SetLastWriteTimeUtc(CodexQuotaFile, CodexQuota.FetchedAt);
                    }
                }
                catch (IOException e) { Store.Log("Codex 额度缓存写入失败: " + e.GetType().Name); }
                catch (UnauthorizedAccessException e) { Store.Log("Codex 额度缓存写入失败: " + e.GetType().Name); }
                finally { pending = false; }
            }

            Every(TimeSpan.FromMinutes(1), Refresh);
            Refresh();
        }
    }
}
