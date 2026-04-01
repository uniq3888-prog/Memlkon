using System.Collections.Generic;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Thread-safe storage and query system for recorded voice phrases.
    /// Grouped by source player ID with a configurable per-player cap.
    /// Evicts oldest phrases when capacity is reached.
    /// </summary>
    public class VoicePhraseLibrary
    {
        public int MaxPhrasesPerPlayer { get; }
        private readonly Dictionary<int, List<VoicePhrase>> _phrasesByPlayer = new();
        private readonly Dictionary<int, VoicePhrase> _phrasesById = new();
        private readonly object _lock = new();
        private int _totalCount;

        public int TotalPhraseCount
        {
            get { lock (_lock) return _totalCount; }
        }

        public VoicePhraseLibrary(int maxPhrasesPerPlayer = 64)
        {
            MaxPhrasesPerPlayer = maxPhrasesPerPlayer;
        }

        /// <summary>
        /// Adds a phrase to the library. If the player's phrase cap is reached,
        /// the oldest phrase is evicted and disposed.
        /// </summary>
        public void AddPhrase(VoicePhrase phrase)
        {
            lock (_lock)
            {
                if (!_phrasesByPlayer.TryGetValue(phrase.SourcePlayerId, out var list))
                {
                    list = new List<VoicePhrase>();
                    _phrasesByPlayer[phrase.SourcePlayerId] = list;
                }

                // Evict oldest if at capacity
                while (list.Count >= MaxPhrasesPerPlayer)
                {
                    var oldest = list[0];
                    list.RemoveAt(0);
                    _phrasesById.Remove(oldest.PhraseId);
                    oldest.Dispose();
                    _totalCount--;
                }

                list.Add(phrase);
                _phrasesById[phrase.PhraseId] = phrase;
                _totalCount++;
            }
        }

        /// <summary>
        /// Finds the best matching phrase for the given context.
        /// Returns null if no phrase meets the minimum score threshold.
        /// </summary>
        /// <param name="currentContext">NPC's current world state context</param>
        /// <param name="minScore">Minimum similarity score (0–1) required for a match</param>
        /// <param name="recentlyPlayedIds">Set of phrase IDs that were played recently (excluded from results)</param>
        /// <param name="maxPlayCount">Maximum times a phrase can be replayed (0 = unlimited)</param>
        public VoicePhrase FindBestMatch(
            VoicePhraseContext currentContext,
            float minScore,
            HashSet<int> recentlyPlayedIds,
            int maxPlayCount = 5)
        {
            VoicePhrase bestPhrase = null;
            float bestScore = minScore;

            lock (_lock)
            {
                foreach (var kvp in _phrasesByPlayer)
                {
                    foreach (var phrase in kvp.Value)
                    {
                        // Skip recently played
                        if (recentlyPlayedIds != null && recentlyPlayedIds.Contains(phrase.PhraseId))
                            continue;

                        // Skip overplayed phrases
                        if (maxPlayCount > 0 && phrase.PlayCount >= maxPlayCount)
                            continue;

                        float score = phrase.Context.MatchScore(currentContext);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestPhrase = phrase;
                        }
                    }
                }
            }

            return bestPhrase;
        }

        public VoicePhrase FindBestMatchForSourcePlayer(
            int sourcePlayerId,
            VoicePhraseContext currentContext,
            float minScore,
            HashSet<int> recentlyPlayedIds,
            int maxPlayCount = 5)
        {
            if (sourcePlayerId <= 0)
                return null;

            VoicePhrase bestPhrase = null;
            float bestScore = minScore;

            lock (_lock)
            {
                if (!_phrasesByPlayer.TryGetValue(sourcePlayerId, out var list) || list == null)
                    return null;

                for (int i = 0; i < list.Count; i++)
                {
                    var phrase = list[i];
                    if (phrase == null)
                        continue;

                    if (recentlyPlayedIds != null && recentlyPlayedIds.Contains(phrase.PhraseId))
                        continue;

                    if (maxPlayCount > 0 && phrase.PlayCount >= maxPlayCount)
                        continue;

                    var score = phrase.Context.MatchScore(currentContext);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPhrase = phrase;
                    }
                }
            }

            return bestPhrase;
        }

        /// <summary>
        /// Gets a phrase by its unique ID. Returns null if not found.
        /// </summary>
        public VoicePhrase GetById(int phraseId)
        {
            lock (_lock)
            {
                _phrasesById.TryGetValue(phraseId, out var phrase);
                return phrase;
            }
        }

        public int GetLatestPhraseIdForSourcePlayer(int sourcePlayerId)
        {
            if (sourcePlayerId <= 0)
                return -1;

            lock (_lock)
            {
                if (!_phrasesByPlayer.TryGetValue(sourcePlayerId, out var list) || list == null || list.Count == 0)
                    return -1;

                var latest = list[list.Count - 1];
                return latest != null ? latest.PhraseId : -1;
            }
        }

        public VoicePhrase GetLatestPhraseForSourcePlayer(int sourcePlayerId)
        {
            if (sourcePlayerId <= 0)
                return null;

            lock (_lock)
            {
                if (!_phrasesByPlayer.TryGetValue(sourcePlayerId, out var list) || list == null || list.Count == 0)
                    return null;

                return list[list.Count - 1];
            }
        }

        /// <summary>
        /// Returns a snapshot of all stored phrases (for late-join sync).
        /// </summary>
        public List<VoicePhrase> GetAllPhrases()
        {
            lock (_lock)
            {
                var all = new List<VoicePhrase>(_totalCount);
                foreach (var kvp in _phrasesByPlayer)
                    all.AddRange(kvp.Value);
                return all;
            }
        }

        /// <summary>
        /// Removes all phrases and disposes their cached AudioClips.
        /// </summary>
        public void Clear()
        {
            lock (_lock)
            {
                foreach (var kvp in _phrasesByPlayer)
                {
                    foreach (var phrase in kvp.Value)
                        phrase.Dispose();
                }

                _phrasesByPlayer.Clear();
                _phrasesById.Clear();
                _totalCount = 0;
            }
        }
    }
}
