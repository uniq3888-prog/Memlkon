using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Audio
{
    internal static class GameSfxClipLibrary
    {
        private const string BasePath = "Audio/Generated/";
        private static readonly Dictionary<string, AudioClip> Cache = new();

        public static AudioClip Get(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName))
                return null;

            if (Cache.TryGetValue(clipName, out var cached))
                return cached;

            var clip = Resources.Load<AudioClip>(BasePath + clipName);
            Cache[clipName] = clip;
            return clip;
        }
    }
}
