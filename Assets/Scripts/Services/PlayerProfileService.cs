using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MimesisClone.Services
{
    public sealed class PlayerProfileService : IPlayerProfileService
    {
        private const string PrefNickname = "player.nickname";
        private const string PrefNicknameCustom = "player.nickname.custom";
        private const int MaxNicknameLength = 24;
        private const int SuffixDigits = 4;
        private const string NicknameListResourcePath = "Nicknames/DefaultNicknames";

        private static readonly string[] FallbackNicknames =
        {
            "Shadow", "Raven", "Hex", "Drift", "Echo", "Viper", "Nova", "Specter", "Cipher", "Blaze"
        };

        private static string[] _cachedNicknames;

        public string Nickname { get; private set; }

        public PlayerProfileService()
        {
            var hasStoredNickname = PlayerPrefs.HasKey(PrefNickname);
            var stored = PlayerPrefs.GetString(PrefNickname, string.Empty);

            if (!hasStoredNickname)
            {
                Nickname = GenerateRandomNickname();
                PlayerPrefs.SetInt(PrefNicknameCustom, 0);
            }
            else
            {
                Nickname = SanitizeNickname(stored);
            }

            PlayerPrefs.SetString(PrefNickname, Nickname);
            PlayerPrefs.Save();
        }

        public string SetNickname(string nickname)
        {
            Nickname = SanitizeNickname(nickname);
            PlayerPrefs.SetString(PrefNickname, Nickname);
            PlayerPrefs.SetInt(PrefNicknameCustom, 1);
            PlayerPrefs.Save();
            return Nickname;
        }

        public static string SanitizeNickname(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
                source = GenerateRandomNickname();

            var trimmed = source.Trim();
            if (trimmed.Length == 0)
                trimmed = GenerateRandomNickname();

            var builder = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                var c = trimmed[i];
                if (char.IsControl(c) || c == '|')
                    continue;
                builder.Append(c);
            }

            var cleaned = builder.ToString();
            if (cleaned.Length == 0)
                cleaned = GenerateRandomNickname();

            if (cleaned.Length > MaxNicknameLength)
                cleaned = cleaned.Substring(0, MaxNicknameLength);

            return cleaned;
        }

        private static string GenerateRandomNickname()
        {
            var list = GetNicknamePool();
            var baseName = list[UnityEngine.Random.Range(0, list.Length)];
            if (string.IsNullOrWhiteSpace(baseName))
                baseName = "Player";

            var suffix = UnityEngine.Random.Range(0, 10000).ToString("D4");
            var maxBaseLength = Math.Max(1, MaxNicknameLength - SuffixDigits);
            baseName = baseName.Trim();
            if (baseName.Length > maxBaseLength)
                baseName = baseName.Substring(0, maxBaseLength);

            return baseName + suffix;
        }

        private static string[] GetNicknamePool()
        {
            if (_cachedNicknames != null && _cachedNicknames.Length > 0)
                return _cachedNicknames;

            var textAsset = Resources.Load<TextAsset>(NicknameListResourcePath);
            if (textAsset == null || string.IsNullOrWhiteSpace(textAsset.text))
            {
                _cachedNicknames = FallbackNicknames;
                return _cachedNicknames;
            }

            var parsed = ParseNicknames(textAsset.text);
            _cachedNicknames = parsed.Count > 0 ? parsed.ToArray() : FallbackNicknames;
            return _cachedNicknames;
        }

        private static List<string> ParseNicknames(string source)
        {
            var result = new List<string>(128);
            var lines = source.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;

                result.Add(line);
            }

            return result;
        }
    }
}
