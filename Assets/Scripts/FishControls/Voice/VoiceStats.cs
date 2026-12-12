using System.Collections.Generic;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// How long each player talked in a round, so a playtest can say how much the voice was used. Host only:
    /// <see cref="ProximityVoice"/>'s relay calls <see cref="Talked"/> for every voice packet; the totals go into
    /// the match log as one "voice" line per player when the round ends.
    /// </summary>
    public static class VoiceStats
    {
        // A packet counts for the time since the last one from the same player, up to this long (so a pause
        // isn't counted as talking).
        const float MaxGap = 0.15f;

        class Entry { public float last = -100f, total; }
        static readonly Dictionary<string, Entry> s_by = new Dictionary<string, Entry>();

        public static void Reset() => s_by.Clear();

        public static void Talked(string who)
        {
            if (string.IsNullOrEmpty(who)) return;
            if (!s_by.TryGetValue(who, out var e)) s_by[who] = e = new Entry();
            float now = Time.unscaledTime;
            e.total += Mathf.Min(now - e.last, MaxGap);
            e.last = now;
        }

        /// <summary>Write each player's talking time to the match log and start over.</summary>
        public static void Flush()
        {
            foreach (var kv in s_by) MatchLog.Write("voice", kv.Key, kv.Value.total, "");
            s_by.Clear();
        }
    }
}
