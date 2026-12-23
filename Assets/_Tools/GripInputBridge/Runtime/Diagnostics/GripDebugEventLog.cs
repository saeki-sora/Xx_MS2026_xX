using System;
using System.Collections.Generic;
using UnityEngine;

namespace MS2026.GripInputBridge.Diagnostics
{
    /// <summary>
    /// F8 の「起きたこと」用に、ログの中から通信・握力の知らせと、全部の警告・エラーを新しい順に少しだけ覚えておく。
    /// F8 を閉じている間のことも後から見られるように、ゲームの始めから覚える。
    /// </summary>
    public static class GripDebugEventLog
    {
        public const int Capacity = 40;

        public struct Entry
        {
            public DateTime Time;
            public string Text;
            public GripDebugLevel Level;

            /// <summary>同じ知らせが続けて来た回数。</summary>
            public int Count;
        }

        // 普通の知らせ（警告でもエラーでもない物）は、この見出しの物だけ覚える。
        private static readonly string[] Tags = { "[ArduinoSerialReader]", "[GripRelay]", "[GripInputBridge]", "[Lobby]", "[Net]" };

        // 実機の値を 0.3 秒ごとに出しているログ。覚えるとほかの知らせがすぐ流れてしまう。
        private const string PeriodicValuePrefix = "[ArduinoSerialReader]  P";

        private static readonly object Gate = new object();
        private static readonly List<Entry> Entries = new List<Entry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            Clear();
            Application.logMessageReceivedThreaded -= HandleLog;
            Application.logMessageReceivedThreaded += HandleLog;
            Application.quitting -= Uninstall;
            Application.quitting += Uninstall;
        }

        private static void Uninstall()
        {
            Application.logMessageReceivedThreaded -= HandleLog;
        }

        public static void Clear()
        {
            lock (Gate)
            {
                Entries.Clear();
            }
        }

        // どのスレッドからも呼ばれる。
        private static void HandleLog(string message, string stackTrace, LogType type) => Add(message, type, DateTime.Now);

        /// <summary>知らせを1つ渡す（覚えない種類なら何もしない）。</summary>
        public static void Add(string message, LogType type, DateTime time)
        {
            if (!TryDescribe(message, type, out var text, out var level))
            {
                return;
            }

            lock (Gate)
            {
                // 同じ知らせのくり返しは1行にまとめる（毎フレーム出るエラーで、ほかの知らせが流れないように）。
                var last = Entries.Count - 1;
                if (last >= 0 && Entries[last].Text == text)
                {
                    var entry = Entries[last];
                    entry.Count++;
                    entry.Time = time;
                    Entries[last] = entry;
                    return;
                }

                if (Entries.Count >= Capacity)
                {
                    Entries.RemoveAt(0);
                }

                Entries.Add(new Entry { Time = time, Text = text, Level = level, Count = 1 });
            }
        }

        /// <summary>新しい順に、最大 max 個を result に入れる。</summary>
        public static void CopyNewest(List<Entry> result, int max)
        {
            result.Clear();
            lock (Gate)
            {
                for (var i = Entries.Count - 1; i >= 0 && result.Count < max; i--)
                {
                    result.Add(Entries[i]);
                }
            }
        }

        /// <summary>覚える知らせか。覚えるなら、見出しを取った1行の文にする。</summary>
        public static bool TryDescribe(string message, LogType type, out string text, out GripDebugLevel level)
        {
            text = null;
            level = type == LogType.Log ? GripDebugLevel.Ok : type == LogType.Warning ? GripDebugLevel.Warn : GripDebugLevel.Bad;
            if (string.IsNullOrEmpty(message) || message.StartsWith(PeriodicValuePrefix, StringComparison.Ordinal))
            {
                return false;
            }

            string tag = null;
            foreach (var candidate in Tags)
            {
                if (message.StartsWith(candidate, StringComparison.Ordinal))
                {
                    tag = candidate;
                    break;
                }
            }

            if (tag == null && type == LogType.Log)
            {
                return false;
            }

            var body = tag != null ? message.Substring(tag.Length) : message;
            text = body.Replace("\r", string.Empty).Trim().Replace("\n", " ");
            return text.Length > 0;
        }
    }
}
