using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Claudia
{
    // Use only the status projection shared by the desktop app and its local Codex process.
    static class CodexActivity
    {
        const string Query = @"
WITH live AS (
    SELECT thread_id, MAX(since_ms) AS since_ms FROM (
        SELECT thread_id, observed_at_ms AS since_ms FROM active_chat_turns
        UNION ALL
        -- codex exec 等命令行任务不进 active_chat_turns：最后一轮还在进行、20 分钟内有动静的也算
        SELECT t.thread_id, t.started_at * 1000 FROM history.thread_turns t
         WHERE t.status = 'inProgress'
           AND t.rollout_ordinal = (SELECT MAX(rollout_ordinal) FROM history.thread_turns WHERE thread_id = t.thread_id)
           AND MAX(t.started_at * 1000, COALESCE((SELECT i.created_at_ms FROM history.thread_items i
               WHERE i.thread_id = t.thread_id AND i.turn_id = t.turn_id ORDER BY i.rollout_ordinal DESC LIMIT 1), 0)) > unixepoch() * 1000 - 1200000
    ) GROUP BY thread_id
), tracked AS (
    SELECT a.*, t.turn_id, t.status, t.completed_at
      FROM live a
      LEFT JOIN history.thread_turns t ON t.thread_id = a.thread_id
       AND t.rollout_ordinal = (SELECT MAX(rollout_ordinal) FROM history.thread_turns WHERE thread_id = a.thread_id)
), live_items AS (
    SELECT a.thread_id, a.since_ms, a.turn_id, i.item_type, i.rollout_ordinal,
           CASE
               WHEN i.item_type = 'commandExecution' AND json_valid(i.item_json) THEN json_extract(i.item_json, '$.commandActions[0].type')
               WHEN i.item_type = 'agentMessage' AND json_valid(i.item_json) THEN CASE WHEN json_array_length(i.item_json, '$.questions') > 0 THEN 'question' END
           END AS action,
           i.created_at_ms
      FROM tracked a
      LEFT JOIN history.thread_items i ON a.status = 'inProgress' AND i.thread_id = a.thread_id AND i.turn_id = a.turn_id
       AND i.rollout_ordinal = (SELECT MAX(rollout_ordinal) FROM history.thread_items
          WHERE thread_id = a.thread_id AND turn_id = a.turn_id
            AND item_type IN ('commandExecution', 'fileChange', 'webSearch', 'mcpToolCall', 'subAgentActivity', 'collabAgentToolCall', 'contextCompaction', 'agentMessage')
            AND (item_type != 'agentMessage' OR CASE WHEN json_valid(item_json) THEN json_array_length(item_json, '$.questions') > 0 END))
     WHERE a.status IS NULL OR a.status = 'inProgress' OR COALESCE(a.completed_at,0) * 1000 < a.since_ms - 1000
)
SELECT thread_id, CAST(since_ms AS TEXT), 'active',
       CASE
         WHEN action = 'question' THEN 'asking'
         WHEN created_at_ms < unixepoch() * 1000 - 9000 OR item_type IS NULL THEN 'thinking'
         WHEN item_type = 'commandExecution' AND action = 'read' THEN 'reading'
         WHEN item_type = 'commandExecution' AND action = 'search' THEN 'searching'
         WHEN item_type = 'fileChange' THEN 'writing'
         WHEN item_type = 'webSearch' THEN 'searching'
         WHEN item_type IN ('subAgentActivity', 'collabAgentToolCall') THEN 'delegating'
         WHEN item_type = 'contextCompaction' THEN 'compact'
         ELSE 'running'
       END,
       COALESCE(rollout_ordinal, 0), 0
  FROM live_items
UNION ALL
SELECT thread_id, COALESCE(CAST(started_at * 1000 AS TEXT), turn_id), status,
       CASE status WHEN 'completed' THEN 'happy' WHEN 'failed' THEN 'oops' ELSE 'idle' END,
       0, completed_at
  FROM history.thread_turns
 WHERE status IN ('completed','failed','interrupted') AND completed_at BETWEEN unixepoch() - 15 AND unixepoch()
ORDER BY 6 DESC, 2 DESC";

        internal static List<object> Read(string codexHome)
        {
            var desktop = Path.Combine(codexHome, "sqlite", "codex.db");
            var history = Path.Combine(codexHome, "thread_history_1.sqlite");
            if (!File.Exists(desktop) || !File.Exists(history)) return new List<object>();
            // SQLITE_OPEN_READONLY | SQLITE_OPEN_URI. history is explicitly attached in read-only mode as well.
            var result = sqlite3_open_v2(Utf8(desktop), out var db, 0x41, IntPtr.Zero);
            try
            {
                Check(result);
                using (var attach = new Statement(db, "ATTACH DATABASE '" + new Uri(history).AbsoluteUri.Replace("'", "''") + "?mode=ro' AS history"))
                    Check(sqlite3_step(attach.Handle), 101);
                using (var stmt = new Statement(db, Query))
                {
                    var rows = new List<object>();
                    while ((result = sqlite3_step(stmt.Handle)) == 100)
                    {
                        rows.Add(new
                        {
                            id = Text(stmt.Handle, 0), turn = Text(stmt.Handle, 1), status = Text(stmt.Handle, 2), pose = Text(stmt.Handle, 3),
                            item = sqlite3_column_int64(stmt.Handle, 4), ended = sqlite3_column_int64(stmt.Handle, 5)
                        });
                    }
                    Check(result, 101);
                    return rows;
                }
            }
            finally { if (db != IntPtr.Zero) sqlite3_close(db); }
        }

        static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value + "\0");
        static string Text(IntPtr stmt, int column)
        {
            var ptr = sqlite3_column_text(stmt, column);
            if (ptr == IntPtr.Zero) return "";
            int length = sqlite3_column_bytes(stmt, column);
            var bytes = new byte[length];
            Marshal.Copy(ptr, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }
        static void Check(int actual, int expected = 0)
        {
            if (actual != expected) throw new IOException("SQLite 状态码 " + actual);
        }
        sealed class Statement : IDisposable
        {
            public IntPtr Handle { get; }
            public Statement(IntPtr db, string sql)
            {
                var status = sqlite3_prepare_v2(db, Utf8(sql), -1, out var stmt, IntPtr.Zero);
                if (status != 0 && stmt != IntPtr.Zero) sqlite3_finalize(stmt);
                Check(status);
                Handle = stmt;
            }
            public void Dispose() => sqlite3_finalize(Handle);
        }

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr stmt, IntPtr tail);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt, int column);
    }
}
