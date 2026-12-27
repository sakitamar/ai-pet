using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Claudia
{
    // 反重力（Antigravity）版：只读它写在本机的对话记录
    //   ~/.gemini/antigravity/brain/<对话>/.system_generated/logs/transcript.jsonl
    // 只取每步的类型、状态、工具名和时间，不读正文、不写任何文件。类名沿用，免得改动调用处。
    static class CodexActivity
    {
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        internal static List<object> Read(string codexHome)
        {
            var rows = new List<object>();
            var root = Environment.GetEnvironmentVariable("GEMINI_PET_BRAIN") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity", "brain");
            if (!Directory.Exists(root)) return rows;
            var now = DateTime.UtcNow;
            foreach (var dir in Directory.EnumerateDirectories(root))
            {
                var file = Path.Combine(dir, ".system_generated", "logs", "transcript.jsonl");
                var stamp = File.GetLastWriteTimeUtc(file);
                if ((now - stamp).TotalMinutes > 15) continue;   // 不存在的文件返回 1601 年，也在这里跳过
                try { Add(rows, Path.GetFileName(dir), file, stamp, now); }
                catch (IOException) { }
            }
            return rows;
        }

        static void Add(List<object> rows, string id, string file, DateTime stamp, DateTime now)
        {
            var steps = Tail(file);
            if (steps.Count == 0) return;
            var last = steps[steps.Count - 1];
            var type = Str(last, "type");
            var at = Time(last);
            if (at > stamp) stamp = at;
            var user = steps.LastOrDefault(s => Str(s, "type") == "USER_INPUT");
            var turn = (long)(Time(user ?? steps[0]) - Epoch).TotalMilliseconds;
            var idle = (now - stamp).TotalSeconds;
            var planner = type == "PLANNER_RESPONSE";
            if (planner && Tools(last).Count == 0 || type == "ERROR_MESSAGE")
            {
                // 最后一条是不带工具调用的回复：这一轮干完了
                if (idle < 15) rows.Add(new { id, turn = turn.ToString(), status = planner ? "completed" : "failed", pose = planner ? "happy" : "oops",
                    item = 0L, ended = (long)(stamp - Epoch).TotalSeconds });
                return;
            }
            var busy = planner || Str(last, "status") == "RUNNING";
            if (idle > (busy ? 600 : 180)) return;   // 太久没动静：多半被中断了
            var tool = steps.LastOrDefault(s => Str(s, "type") == "PLANNER_RESPONSE" && Tools(s).Count > 0);
            // 工具常常一闪就完：做完 6 秒内仍演它，再回到思考
            var pose = tool != null && type != "USER_INPUT" && (busy || idle < 6) ? Pose(Tools(tool).Last()) : "thinking";
            rows.Add(new { id, turn = turn.ToString(), status = "active", pose, item = 0L, ended = 0L });
        }

        static string Pose(string tool)
        {
            switch (tool)
            {
                case "read_file": case "list_dir": case "view_file": return "reading";
                case "write_file": case "edit_file": case "update_steps": return "writing";
                case "search_web": case "grep_search": case "search_marketplace": return "searching";
                case "invoke_subagent": case "send_message": return "delegating";
                case "ask_question": case "exit_plan_mode": return "asking";
                case "generate_image": return "drawing";
                default: return "running";
            }
        }

        static List<Dictionary<string, object>> Tail(string file)
        {
            string text; bool cut;
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                const int max = 200_000;
                cut = f.Length > max;
                if (cut) f.Seek(-max, SeekOrigin.End);
                using (var r = new StreamReader(f, Encoding.UTF8)) text = r.ReadToEnd();
            }
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var steps = new List<Dictionary<string, object>>();
            foreach (var line in text.Split('\n').Skip(cut ? 1 : 0))
            {
                if (line.Trim() == "") continue;
                try { if (json.DeserializeObject(line) is Dictionary<string, object> d) steps.Add(d); }
                catch (ArgumentException) { }   // 正写到一半的那行，下次再读
            }
            return steps;
        }

        static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v as string ?? "" : "";
        static DateTime Time(Dictionary<string, object> d) =>
            DateTimeOffset.TryParse(Str(d, "created_at"), out var t) ? t.UtcDateTime : Epoch;
        static List<string> Tools(Dictionary<string, object> d) => d.TryGetValue("tool_calls", out var v) && v is object[] a
            ? a.OfType<Dictionary<string, object>>().Select(t => Str(t, "name")).ToList() : new List<string>();
    }
}
