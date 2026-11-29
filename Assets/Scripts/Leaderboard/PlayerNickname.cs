using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace Leaderboard
{
    // Player-chosen leaderboard nickname: cached in PlayerPrefs, stored on the
    // server through POST /runs/nickname.
    public static class PlayerNickname
    {
        public const int MaxLength = 16;
        public const string Placeholder = "Игрок";
        private const string PrefsKey = "leaderboard.nickname";

        public static string Current => PlayerPrefs.GetString(PrefsKey, "");
        public static bool IsSet => !string.IsNullOrEmpty(Current);

        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw)
                sb.Append(char.IsControl(c) || c == '<' || c == '>' ? ' ' : c);
            string v = string.Join(" ", sb.ToString().Split(new[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries));
            return v.Length > MaxLength ? v.Substring(0, MaxLength).TrimEnd() : v;
        }

        // done(true) once the server accepted the nickname.
        public static IEnumerator SaveAsync(string raw, Action<bool> done)
        {
            string nick = Clean(raw);
            var client = LeaderboardClient.Instance;
            if (nick.Length == 0 || client == null || !client.Configured || !client.IsSignedIn)
            {
                done(false);
                yield break;
            }
            string body = "{\"nickname\":\"" + nick.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}";
            LeaderboardClient.Result result = null;
            yield return client.SignedPost("runs/nickname", body, r => result = r);
            bool ok = result != null && result.ok;
            if (ok)
            {
                PlayerPrefs.SetString(PrefsKey, nick);
                PlayerPrefs.Save();
            }
            done(ok);
        }
    }
}
