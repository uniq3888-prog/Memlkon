using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Component attached to NPC GameObjects for 3D spatial voice playback.
    /// Plays recorded voice phrases through an AudioSource configured for spatial audio.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class NpcVoicePlayer : MonoBehaviour
    {
        [Header("Playback Settings")]
        [SerializeField]
        [Tooltip("Minimum seconds between phrase plays")]
        private float _cooldownAfterPlay = 5f;

        [SerializeField]
        [Tooltip("Maximum distance at which the voice can be heard")]
        private float _maxAudibleDistance = 30f;

        [SerializeField]
        [Tooltip("Audio volume for voice playback")]
        [Range(0f, 1f)]
        private float _volume = 1.0f;

        private AudioSource _audioSource;
        private float _lastPlayTime = -100f;
        private AudioClip _lastPlayedClip;

        public bool IsPlaying => _audioSource != null && _audioSource.isPlaying;

        public float CooldownAfterPlay
        {
            get => _cooldownAfterPlay;
            set => _cooldownAfterPlay = value;
        }

        public bool IsCooldownElapsed => Time.time - _lastPlayTime >= _cooldownAfterPlay;

        private void Awake()
        {
            ConfigureAudioSource();
        }

        /// <summary>
        /// Plays a voice phrase through the spatial AudioSource.
        /// </summary>
        /// <returns>True if playback started, false if on cooldown or already playing.</returns>
        public bool PlayPhrase(VoicePhrase phrase)
        {
            if (phrase == null)
                return false;

            if (IsPlaying || !IsCooldownElapsed)
                return false;

            ConfigureAudioSource();

            var clip = phrase.ToAudioClip();
            if (clip == null)
                return false;

            _audioSource.PlayOneShot(clip);
            _lastPlayTime = Time.time;
            _lastPlayedClip = clip;
            phrase.IncrementPlayCount();

            Debug.Log($"[NpcVoice] Playing phrase {phrase.PhraseId} " +
                      $"(duration={phrase.DurationSeconds:F2}s, plays={phrase.PlayCount})");
            return true;
        }

        public void StopPlayback()
        {
            if (_audioSource == null)
                return;

            _audioSource.Stop();
        }

        /// <summary>
        /// Forces playback of a random phrase from the given library (for testing).
        /// </summary>
        [ContextMenu("Force Play Random Phrase")]
        public void ForcePlayRandomPhrase()
        {
            Debug.Log("[NpcVoice] Force play requested — requires VoicePlaybackScheduler integration");
        }

        private void ConfigureAudioSource()
        {
            if (_audioSource != null)
                return;

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();

            _audioSource.spatialBlend = 1f; // Full 3D
            _audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _audioSource.maxDistance = _maxAudibleDistance;
            _audioSource.minDistance = 1f;
            _audioSource.dopplerLevel = 0f; // No doppler for voice
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.volume = _volume;
        }
    }
}
