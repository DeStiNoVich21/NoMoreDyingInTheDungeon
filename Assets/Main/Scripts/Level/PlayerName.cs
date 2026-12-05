using System.Text;
using UnityEngine;

namespace Game.Level
{
    public static class PlayerName
    {
        public const int MaxLength = 20;
        public const int MinLength = 2;
        private const string Key = "Player.Name";

        public static bool Has => IsValid(Get());

        public static string Get() => PlayerPrefs.GetString(Key, string.Empty);

        public static bool TrySet(string name)
        {
            string clean = Clean(name);
            if (!IsValid(clean)) return false;
            PlayerPrefs.SetString(Key, clean);
            PlayerPrefs.Save();
            return true;
        }

        public static bool IsValid(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.Trim().Length >= MinLength && name.Trim().Length <= MaxLength;

        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            var builder = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
                if (!char.IsControl(c) && c != '|') builder.Append(c);
            string clean = builder.ToString().Trim();
            return clean.Length > MaxLength ? clean.Substring(0, MaxLength) : clean;
        }
    }
}
