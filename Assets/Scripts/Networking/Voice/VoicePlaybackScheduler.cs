using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Decides when and which phrase an NPC should play by periodically
    /// sampling the NPC's context, querying the phrase library for matches,
    /// and triggering playback with natural delays and cooldowns.
    /// </summary>
    public class VoicePlaybackScheduler : MonoBehaviour
    {
        [Header("Scheduling")]
        [SerializeField]
        [Tooltip("Seconds between context-match checks")]
        private float _tickInterval = 1.5f;

        [SerializeField]
        [Tooltip("Minimum context similarity score (0–1) required for playback")]
        [Range(0f, 1f)]
        private float _minMatchScore = 0.4f;

        [SerializeField]
        [Tooltip("Global cooldown between any NPC voice plays (seconds)")]
        private float _globalCooldown = 8f;

        [Header("Naturalness")]
        [SerializeField]
        [Tooltip("Minimum random delay before playback (seconds)")]
        private float _jitterMin = 0.2f;

        [SerializeField]
        [Tooltip("Maximum random delay before playback (seconds)")]
        private float _jitterMax = 1.5f;

        [SerializeField]
        [Tooltip("Time in seconds before a played phrase can be played again")]
        private float _recentlyPlayedCooldown = 60f;

        [SerializeField]
        [Tooltip("Maximum times any single phrase can be played")]
        private int _maxPlayCountPerPhrase = 5;

        [Header("Addressed Reply")]
        [SerializeField]
        [Tooltip("If a nearby player looks at mimic and speaks, mimic can answer quickly")]
        private bool _enableAddressedReplies = true;

        [SerializeField]
        [Min(0.5f)]
        [Tooltip("Max distance for detecting direct address to the mimic")]
        private float _addressedDistance = 8f;

        [SerializeField]
        [Range(-1f, 1f)]
        [Tooltip("Minimum dot(view->mimic) to count as looking at mimic")]
        private float _addressedLookDot = 0.6f;

        [SerializeField]
        [Min(0.2f)]
        [Tooltip("Phrase is considered fresh after being recorded")]
        private float _addressedFreshPhraseWindow = 4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Min delay before quick addressed reply")]
        private float _addressedReplyDelayMin = 0.08f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("Max delay before quick addressed reply")]
        private float _addressedReplyDelayMax = 0.35f;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("Minimum interval between addressed replies")]
        private float _addressedReplyCooldown = 2.5f;

        private VoicePhraseLibrary _library;
        private NpcVoicePlayer _voicePlayer;
        private VoiceContextSampler _contextSampler;
        private NetworkPlayer _npcPlayer;
        private IReadOnlyList<NetworkPlayer> _allPlayers;
        private int _sourcePlayerId;
        private Action<VoicePhrase> _playbackCallback;
        private bool _authoritativeScheduling;

        private float _lastTickTime;
        private float _pendingPlayDelay = -1f;
        private float _pendingPlayStartTime;
        private VoicePhrase _pendingPhrase;

        // Track recently played phrase IDs with their expiry time
        private readonly Dictionary<int, float> _recentlyPlayedWithExpiry = new();
        private readonly HashSet<int> _recentlyPlayedIds = new();
        private readonly Dictionary<int, int> _lastObservedPhraseBySpeaker = new();
        private readonly Dictionary<int, double> _lastAddressedReplyRecordedAtBySpeaker = new();
        private float _nextAddressedReplyAt;

        public void Configure(
            VoicePhraseLibrary library,
            NpcVoicePlayer voicePlayer,
            VoiceContextSampler contextSampler,
            NetworkPlayer npcPlayer,
            IReadOnlyList<NetworkPlayer> allPlayers,
            int sourcePlayerId,
            Action<VoicePhrase> playbackCallback,
            bool authoritativeScheduling)
        {
            _library = library;
            _voicePlayer = voicePlayer;
            _contextSampler = contextSampler;
            _npcPlayer = npcPlayer;
            _allPlayers = allPlayers;
            _sourcePlayerId = sourcePlayerId;
            _playbackCallback = playbackCallback;
            _authoritativeScheduling = authoritativeScheduling;
        }

        public void UpdatePlayerList(IReadOnlyList<NetworkPlayer> allPlayers)
        {
            _allPlayers = allPlayers;
        }

        public void SetSourcePlayerId(int sourcePlayerId)
        {
            _sourcePlayerId = sourcePlayerId;
        }

        private void Update()
        {
            if (_library == null || _voicePlayer == null || _contextSampler == null || _npcPlayer == null)
                return;

            if (!_authoritativeScheduling)
                return;

            if (_npcPlayer.IsDead)
            {
                _pendingPhrase = null;
                _pendingPlayDelay = -1f;
                _voicePlayer.StopPlayback();
                return;
            }

            if (TryScheduleAddressedReply())
                return;

            // Handle pending playback with jitter delay
            if (_pendingPhrase != null)
            {
                if (Time.time >= _pendingPlayStartTime + _pendingPlayDelay)
                {
                    if (_playbackCallback != null)
                        _playbackCallback.Invoke(_pendingPhrase);
                    else
                        _voicePlayer.PlayPhrase(_pendingPhrase);
                    MarkAsRecentlyPlayed(_pendingPhrase.PhraseId);
                    _pendingPhrase = null;
                }
                return; // Don't tick while waiting for pending play
            }

            // Periodic tick for context matching
            if (Time.time - _lastTickTime < _tickInterval)
                return;

            _lastTickTime = Time.time;
            UpdateRecentlyPlayed();
            TrySchedulePhrase();
        }

        private void TrySchedulePhrase()
        {
            // Don't schedule if player is currently playing or on cooldown
            if (_voicePlayer.IsPlaying || !_voicePlayer.IsCooldownElapsed)
                return;

            // Check global cooldown
            if (_library.TotalPhraseCount == 0)
                return;

            // Sample current NPC context
            var context = _contextSampler.Sample(_npcPlayer, _allPlayers);

            // Find best matching phrase
            VoicePhrase phrase;
            if (_sourcePlayerId > 0)
            {
                phrase = _library.FindBestMatchForSourcePlayer(
                    _sourcePlayerId,
                    context,
                    _minMatchScore,
                    _recentlyPlayedIds,
                    _maxPlayCountPerPhrase);
            }
            else
            {
                phrase = _library.FindBestMatch(
                    context,
                    _minMatchScore,
                    _recentlyPlayedIds,
                    _maxPlayCountPerPhrase);
            }

            if (phrase == null)
                return;

            // Schedule with random jitter for naturalness
            _pendingPhrase = phrase;
            _pendingPlayDelay = UnityEngine.Random.Range(_jitterMin, _jitterMax);
            _pendingPlayStartTime = Time.time;

            Debug.Log($"[VoiceScheduler] Scheduled phrase {phrase.PhraseId} " +
                      $"in {_pendingPlayDelay:F2}s for NPC {_npcPlayer.name}");
        }

        private bool TryScheduleAddressedReply()
        {
            if (!_enableAddressedReplies || _sourcePlayerId <= 0)
                return false;

            if (Time.time < _nextAddressedReplyAt)
                return false;

            if (_voicePlayer.IsPlaying || !_voicePlayer.IsCooldownElapsed)
                return false;

            if (_allPlayers == null || _allPlayers.Count == 0)
                return false;

            var npcPosition = _npcPlayer.transform.position;
            var maxDistSqr = _addressedDistance * _addressedDistance;
            NetworkPlayer addressedSpeaker = null;
            VoicePhrase addressedLatestPhrase = null;

            for (int i = 0; i < _allPlayers.Count; i++)
            {
                var speaker = _allPlayers[i];
                if (speaker == null || speaker.IsNpc || speaker.IsDead || speaker.CurrentHealth <= 0)
                    continue;

                if (speaker.Object == null || !speaker.Object.IsValid || speaker.Object.InputAuthority == PlayerRef.None)
                    continue;

                var speakerId = speaker.Object.InputAuthority.PlayerId;
                if (speakerId <= 0)
                    continue;

                var latestPhraseId = _library.GetLatestPhraseIdForSourcePlayer(speakerId);
                if (latestPhraseId <= 0)
                    continue;

                if (_lastObservedPhraseBySpeaker.TryGetValue(speakerId, out var lastSeenPhraseId) && lastSeenPhraseId == latestPhraseId)
                    continue;

                var latestPhrase = _library.GetById(latestPhraseId);
                if (latestPhrase == null)
                    continue;

                if (Time.time - (float)latestPhrase.RecordedAtTime > _addressedFreshPhraseWindow)
                    continue;

                var toNpc = npcPosition - speaker.transform.position;
                toNpc.y = 0f;
                if (toNpc.sqrMagnitude > maxDistSqr)
                    continue;

                var view = speaker.GetViewTransform();
                var look = view != null ? view.forward : speaker.transform.forward;
                look.y = 0f;
                if (look.sqrMagnitude < 0.0001f || toNpc.sqrMagnitude < 0.0001f)
                    continue;

                var lookDot = Vector3.Dot(look.normalized, toNpc.normalized);
                if (lookDot < _addressedLookDot)
                    continue;

                if (_lastAddressedReplyRecordedAtBySpeaker.TryGetValue(speakerId, out var lastReplyRecordedAt) &&
                    latestPhrase.RecordedAtTime > 0.0 &&
                    latestPhrase.RecordedAtTime - lastReplyRecordedAt < 4.0)
                {
                    _lastObservedPhraseBySpeaker[speakerId] = latestPhraseId;
                    continue;
                }

                addressedSpeaker = speaker;
                addressedLatestPhrase = latestPhrase;
                break;
            }

            if (addressedSpeaker == null || addressedLatestPhrase == null)
                return false;

            var context = _contextSampler.Sample(_npcPlayer, _allPlayers);
            var replyPhrase = _library.FindBestMatchForSourcePlayer(
                _sourcePlayerId,
                context,
                0.25f,
                _recentlyPlayedIds,
                _maxPlayCountPerPhrase);

            if (replyPhrase == null)
                replyPhrase = _library.GetLatestPhraseForSourcePlayer(_sourcePlayerId);

            if (replyPhrase == null)
                return false;

            _pendingPhrase = replyPhrase;
            _pendingPlayDelay = UnityEngine.Random.Range(
                Mathf.Max(0f, _addressedReplyDelayMin),
                Mathf.Max(_addressedReplyDelayMin, _addressedReplyDelayMax));
            _pendingPlayStartTime = Time.time;
            _nextAddressedReplyAt = Time.time + _addressedReplyCooldown;
            _lastObservedPhraseBySpeaker[addressedSpeaker.Object.InputAuthority.PlayerId] = _library.GetLatestPhraseIdForSourcePlayer(addressedSpeaker.Object.InputAuthority.PlayerId);
            if (addressedLatestPhrase.RecordedAtTime > 0.0)
                _lastAddressedReplyRecordedAtBySpeaker[addressedSpeaker.Object.InputAuthority.PlayerId] = addressedLatestPhrase.RecordedAtTime;

            Debug.Log($"[VoiceScheduler] Addressed reply scheduled phrase {replyPhrase.PhraseId} " +
                      $"for NPC {_npcPlayer.name} by speaker {addressedSpeaker.name} in {_pendingPlayDelay:F2}s");
            return true;
        }

        private void MarkAsRecentlyPlayed(int phraseId)
        {
            _recentlyPlayedWithExpiry[phraseId] = Time.time + _recentlyPlayedCooldown;
            _recentlyPlayedIds.Add(phraseId);
        }

        private void UpdateRecentlyPlayed()
        {
            // Remove expired entries
            var expired = new List<int>();
            foreach (var kvp in _recentlyPlayedWithExpiry)
            {
                if (Time.time >= kvp.Value)
                    expired.Add(kvp.Key);
            }

            foreach (var id in expired)
            {
                _recentlyPlayedWithExpiry.Remove(id);
                _recentlyPlayedIds.Remove(id);
            }
        }
    }
}
