using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Claudia
{
    // 反重力版：额度取自 AntigravityContextMeter 插件存在本机的快照（accounts_v1.json），只读，不联网、不碰登录信息。
    // 类名沿用，免得改动调用处。
    static class CodexQuota
    {
        /// <summary>插件上次真正取到额度的时间，用来标「多久前的数据」</summary>
        internal static DateTime FetchedAt = DateTime.MinValue;

        internal static Task<Dictionary<string, object>> ReadAsync(CancellationToken cancel) => Task.FromResult(Read());

        static Dictionary<string, object> Read()
        {
            var file = Environment.GetEnvironmentVariable("GEMINI_PET_QUOTA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AntigravityContextMeter", "accounts_v1.json");
            // 没装插件：返回空文字，名牌下面就不画额度这一块
            if (!File.Exists(file)) return new Dictionary<string, object> { ["source"] = "local", ["bars"] = new object[0], ["text"] = "" };
            string text;
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(f, Encoding.UTF8)) text = r.ReadToEnd();
            var root = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as Dictionary<string, object>;
            var account = Map(Value(root, "accounts"), Value(root, "activeAccountEmail") as string ?? "");
            var quota = Map(account, "quotaSnapshot");
            var pools = (Value(quota, "pools") as object[] ?? new object[0]).OfType<Dictionary<string, object>>();
            var pool = pools.FirstOrDefault(p => Value(p, "poolKey") as string == "shared_gemini_main") ??
                pools.FirstOrDefault(p => (Value(p, "title") as string ?? "").StartsWith("Gemini"));
            var bars = new List<Dictionary<string, object>>();
            foreach (var (key, label) in new[] { ("5h", "5小时"), ("weekly", "本周") })
            {
                var b = (Value(pool, "buckets") as object[] ?? new object[0]).OfType<Dictionary<string, object>>()
                    .FirstOrDefault(x => Value(x, "windowKey") as string == key);
                if (Value(b, "remainingFraction") == null) continue;
                var bar = new Dictionary<string, object> { ["label"] = label, ["left"] = Math.Max(0, Math.Min(1, Convert.ToDouble(Value(b, "remainingFraction")))) };
                if (Value(b, "resetAtMs") != null) bar["reset"] = Convert.ToInt64(Value(b, "resetAtMs")) / 1000;
                bars.Add(bar);
            }
            var at = Value(quota, "fetchedAtMs");
            FetchedAt = at == null ? DateTime.MinValue : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(Convert.ToDouble(at));
            return new Dictionary<string, object> { ["source"] = "local", ["bars"] = bars, ["text"] = "Gemini 暂无额度数据" };
        }

        static object Value(Dictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out var v) ? v : null;
        static Dictionary<string, object> Map(object d, string key) => Value(d as Dictionary<string, object>, key) as Dictionary<string, object>;
    }
}
