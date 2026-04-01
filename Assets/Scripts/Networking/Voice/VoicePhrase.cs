using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Represents a single recorded voice phrase with its audio data and context.
    /// </summary>
    public class VoicePhrase
    {
        public int PhraseId { get; }
        public int SourcePlayerId { get; }
        public float[] PcmData { get; }
        public int SampleRate { get; }
        public int Channels { get; }
        public VoicePhraseContext Context { get; }
        public double RecordedAtTime { get; }
        public int PlayCount { get; private set; }

        public float DurationSeconds => PcmData.Length / (float)(SampleRate * Channels);

        private AudioClip _cachedClip;

        public VoicePhrase(
            int phraseId,
            int sourcePlayerId,
            float[] pcmData,
            int sampleRate,
            int channels,
            VoicePhraseContext context,
            double recordedAtTime)
        {
            PhraseId = phraseId;
            SourcePlayerId = sourcePlayerId;
            PcmData = pcmData;
            SampleRate = sampleRate;
            Channels = channels;
            Context = context;
            RecordedAtTime = recordedAtTime;
        }

        /// <summary>
        /// Creates or returns a cached Unity AudioClip from the PCM data.
        /// </summary>
        public AudioClip ToAudioClip()
        {
            if (_cachedClip != null)
                return _cachedClip;

            _cachedClip = AudioClip.Create(
                $"VoicePhrase_{PhraseId}",
                PcmData.Length / Channels,
                Channels,
                SampleRate,
                false);
            _cachedClip.SetData(PcmData, 0);
            return _cachedClip;
        }

        public void IncrementPlayCount()
        {
            PlayCount++;
        }

        /// <summary>
        /// Destroys the cached AudioClip to free memory.
        /// </summary>
        public void Dispose()
        {
            if (_cachedClip != null)
            {
                Object.Destroy(_cachedClip);
                _cachedClip = null;
            }
        }
    }
}
