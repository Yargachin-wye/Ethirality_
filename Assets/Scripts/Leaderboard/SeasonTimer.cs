using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

namespace Leaderboard
{
    // Season countdown shared by the mode-select screen and the leaderboard
    // panel: "until start" before opens_at, "until end" after it.
    public static class SeasonTimer
    {
        public static DateTime? Opens { get; private set; }
        public static DateTime? Closes { get; private set; }
        public static bool Loaded { get; private set; }

        [Serializable] private sealed class Board
        {
            public string status;
            public string opens_at;
            public string closes_at;
        }

        [Serializable] private sealed class Response
        {
            public Board leaderboard;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Opens = Closes = null;
            Loaded = false;
        }

        public static DateTime? ParseUtc(string s) =>
            !string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal, out var d) ? d : (DateTime?)null;

        public static void Set(DateTime? opens, DateTime? closes)
        {
            Opens = opens;
            Closes = closes;
            Loaded = true;
        }

        public static bool NotStarted => Opens.HasValue && DateTime.UtcNow < Opens.Value;

        public static IEnumerator Fetch(LeaderboardClient client)
        {
            LeaderboardClient.Result result = null;
            yield return client.StartCoroutine(client.SignedGet("leaderboards/current?limit=1", r => result = r));
            if (result == null || !result.ok) yield break;
            var board = JsonUtility.FromJson<Response>(result.body)?.leaderboard;
            if (board == null) yield break;
            Set(ParseUtc(board.opens_at), board.status == "open" ? ParseUtc(board.closes_at) : null);
        }

        public static string Describe(DateTime? opens, DateTime? closes)
        {
            var now = DateTime.UtcNow;
            if (opens.HasValue && now < opens.Value)
                return $"До начала сезона: {FormatSpan(opens.Value - now)}";
            if (!closes.HasValue) return null;
            return now < closes.Value
                ? $"До конца сезона: {FormatSpan(closes.Value - now)}"
                : "Сезон завершён";
        }

        public static string Describe() => Loaded ? Describe(Opens, Closes) : null;

        public static string FormatSpan(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalDays >= 1
                ? $"{(int)t.TotalDays}д {t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }
    }
}
