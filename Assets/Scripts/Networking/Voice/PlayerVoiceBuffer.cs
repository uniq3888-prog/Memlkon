using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Manages the audio buffer and energy-based voice activity detection (VAD)
    /// for a single player's voice stream. Accumulates PCM samples during speech
    /// and finalizes phrases when silence gaps are detected.
    /// </summary>
    public class PlayerVoiceBuffer
    {
        private readonly List<float> _buffer = new();
        private readonly float _speechThreshold;
        private readonly float _silenceThreshold;
        private readonly float _silenceGapSeconds;
        private readonly float _minPhraseDuration;
        private readonly float _maxPhraseDuration;
        private readonly int _sampleRate;

        private float _silenceTimer;
        private bool _isSpeaking;

        public bool IsSpeaking => _isSpeaking;

        public PlayerVoiceBuffer(
            int sampleRate = 24000,
            float speechThreshold = 0.01f,
            float silenceThreshold = 0.005f,
            float silenceGapSeconds = 0.6f,
            float minPhraseDuration = 0.3f,
            float maxPhraseDuration = 8f)
        {
            _sampleRate = sampleRate;
            _speechThreshold = speechThreshold;
            _silenceThreshold = silenceThreshold;
            _silenceGapSeconds = silenceGapSeconds;
            _minPhraseDuration = minPhraseDuration;
            _maxPhraseDuration = maxPhraseDuration;
        }

        /// <summary>
        /// Pushes an incoming audio frame. Returns true if a phrase boundary
        /// was detected (silence gap after speech), indicating the phrase
        /// should be finalized.
        /// </summary>
        public bool PushFrame(float[] samples)
        {
            float rms = ComputeRms(samples);
            float frameDurationSeconds = samples.Length / (float)_sampleRate;

            if (rms >= _speechThreshold)
            {
                // Speech detected
                _isSpeaking = true;
                _silenceTimer = 0f;
                _buffer.AddRange(samples);
            }
            else if (_isSpeaking)
            {
                // Below speech threshold but we were speaking
                _silenceTimer += frameDurationSeconds;
                _buffer.AddRange(samples); // Keep accumulating during silence gap

                if (rms < _silenceThreshold && _silenceTimer >= _silenceGapSeconds)
                {
                    // Silence gap exceeded — phrase boundary detected
                    return true;
                }
            }

            // Force-finalize if max duration exceeded
            float currentDuration = _buffer.Count / (float)_sampleRate;
            if (_isSpeaking && currentDuration >= _maxPhraseDuration)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Creates a VoicePhrase from the current buffer contents, 
        /// trimming trailing silence.
        /// Returns null if the phrase is too short.
        /// </summary>
        public VoicePhrase FinalizePhrase(
            int phraseId,
            int sourcePlayerId,
            VoicePhraseContext context,
            double recordedAtTime)
        {
            // Trim trailing silence from the buffer
            int trimmedLength = TrimTrailingSilence(_buffer, _silenceThreshold);
            float duration = trimmedLength / (float)_sampleRate;

            VoicePhrase result = null;

            if (duration >= _minPhraseDuration && trimmedLength > 0)
            {
                var pcmData = new float[trimmedLength];
                _buffer.CopyTo(0, pcmData, 0, trimmedLength);

                result = new VoicePhrase(
                    phraseId,
                    sourcePlayerId,
                    pcmData,
                    _sampleRate,
                    channels: 1,
                    context,
                    recordedAtTime);
            }

            Reset();
            return result;
        }

        /// <summary>
        /// Clears the buffer and resets state.
        /// </summary>
        public void Reset()
        {
            _buffer.Clear();
            _silenceTimer = 0f;
            _isSpeaking = false;
        }

        /// <summary>
        /// Computes the root-mean-square energy of an audio frame.
        /// </summary>
        private static float ComputeRms(float[] samples)
        {
            if (samples == null || samples.Length == 0)
                return 0f;

            float sumSquares = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                sumSquares += samples[i] * samples[i];
            }

            return Mathf.Sqrt(sumSquares / samples.Length);
        }

        /// <summary>
        /// Finds how many samples to keep after trimming trailing silence.
        /// Scans backwards from the end to find the last sample above threshold.
        /// </summary>
        private static int TrimTrailingSilence(List<float> buffer, float threshold)
        {
            // Scan backwards in chunks to find last audible sample
            const int chunkSize = 480; // ~20ms at 24kHz
            int lastAudible = 0;

            for (int i = buffer.Count - chunkSize; i >= 0; i -= chunkSize)
            {
                int end = Mathf.Min(i + chunkSize, buffer.Count);
                float sum = 0f;
                for (int j = i; j < end; j++)
                    sum += buffer[j] * buffer[j];

                float rms = Mathf.Sqrt(sum / (end - i));
                if (rms >= threshold)
                {
                    // Add a small tail (~50ms) after last audible chunk for natural sound
                    lastAudible = Mathf.Min(end + 1200, buffer.Count);
                    break;
                }
            }

            return lastAudible;
        }
    }
}
