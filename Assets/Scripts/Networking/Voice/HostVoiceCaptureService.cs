using System;
using System.Collections.Generic;
using Fusion;
using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Host-only service that intercepts decoded audio frames from all players' Speakers
    /// (remote players) and from the local Recorder (host player),
    /// segments them into phrases using energy-based voice activity detection (VAD),
    /// and emits completed phrases with contextual metadata.
    /// </summary>
    public class HostVoiceCaptureService : MonoBehaviour, IVoiceCapture
    {
        [Header("VAD Settings")]
        [SerializeField]
        [Tooltip("RMS energy threshold to detect speech start")]
        private float _speechThreshold = 0.01f;

        [SerializeField]
        [Tooltip("RMS energy threshold to detect silence")]
        private float _silenceThreshold = 0.005f;

        [SerializeField]
        [Tooltip("Silence gap in seconds to finalize a phrase")]
        private float _silenceGapSeconds = 0.6f;

        [SerializeField]
        [Tooltip("Minimum phrase duration in seconds")]
        private float _minPhraseDuration = 0.3f;

        [SerializeField]
        [Tooltip("Maximum phrase duration in seconds")]
        private float _maxPhraseDuration = 8f;

        public event Action<VoicePhrase> OnPhraseRecorded;

        private readonly Dictionary<PlayerRef, CaptureState> _captures = new();
        private readonly Dictionary<PlayerRef, NetworkObject> _pendingSpeakerDiscovery = new();
        private VoiceContextSampler _contextSampler;
        private IReadOnlyList<NetworkPlayer> _allPlayers;
        private NetworkRunner _runner;
        private int _nextLocalPhraseId = 1;
        private bool _initialized;

        // Host self-capture
        private Recorder _hostRecorder;
        private PlayerRef _hostPlayerRef;
        private CaptureState _hostCaptureState;
        private bool _hostCaptureActive;

        /// <summary>
        /// Initialize the capture service with required dependencies.
        /// </summary>
        public void Initialize(
            NetworkRunner runner,
            VoiceContextSampler contextSampler,
            IReadOnlyList<NetworkPlayer> allPlayers)
        {
            _runner = runner;
            _contextSampler = contextSampler;
            _allPlayers = allPlayers;
            _initialized = true;
            Debug.Log($"[VoiceCapture] Initialized (runner={runner != null}, sampler={contextSampler != null}, players={allPlayers?.Count ?? 0})");
        }

        /// <summary>
        /// Update the player list reference (called when players join/leave).
        /// </summary>
        public void UpdatePlayerList(IReadOnlyList<NetworkPlayer> allPlayers)
        {
            _allPlayers = allPlayers;
        }

        /// <summary>
        /// Begin capturing the host's own voice from the Recorder component.
        /// The host voice doesn't go through Speaker — it goes through Recorder's
        /// voice processing via PhotonVoiceCreated callback.
        /// </summary>
        public void BeginHostSelfCapture(PlayerRef hostPlayer, Recorder recorder)
        {
            if (recorder == null)
            {
                Debug.LogWarning("[VoiceCapture] Cannot begin host self-capture: Recorder is null");
                return;
            }

            if (_hostCaptureActive)
            {
                Debug.LogWarning("[VoiceCapture] Host self-capture already active");
                return;
            }

            _hostRecorder = recorder;
            _hostPlayerRef = hostPlayer;

            int sampleRate = (int)recorder.SamplingRate;
            if (sampleRate <= 0)
                sampleRate = 48000; // Default Photon Voice sample rate

            _hostCaptureState = new CaptureState
            {
                Player = hostPlayer,
                Speaker = null,
                Buffer = new PlayerVoiceBuffer(
                    sampleRate,
                    _speechThreshold,
                    _silenceThreshold,
                    _silenceGapSeconds,
                    _minPhraseDuration,
                    _maxPhraseDuration),
                NetworkPlayer = FindNetworkPlayerForRef(hostPlayer),
                SampleRate = sampleRate,
                IsLinked = false // Will be linked when VoiceCreated fires
            };

            _captures[hostPlayer] = _hostCaptureState;
            _hostCaptureActive = true;

            Debug.Log($"[VoiceCapture] Host self-capture registered (sampleRate={sampleRate}). " +
                      $"Waiting for PhotonVoiceCreated to attach processor...");
        }

        /// <summary>
        /// Called by the host when PhotonVoiceCreated fires on the Recorder.
        /// This attaches our audio processor to intercept the local voice frames.
        /// </summary>
        public void OnHostVoiceCreated(Photon.Voice.LocalVoice localVoice)
        {
            if (!_hostCaptureActive || _hostCaptureState == null)
                return;

            if (localVoice is LocalVoiceAudioFloat floatVoice)
            {
                var processor = new HostAudioProcessor(this, _hostCaptureState);
                floatVoice.AddPostProcessor(processor);
                _hostCaptureState.IsLinked = true;
                Debug.Log("[VoiceCapture] Host self-capture LINKED via IProcessor (float voice)");
            }
            else if (localVoice is LocalVoiceAudioShort shortVoice)
            {
                var processor = new HostAudioProcessorShort(this, _hostCaptureState);
                shortVoice.AddPostProcessor(processor);
                _hostCaptureState.IsLinked = true;
                Debug.Log("[VoiceCapture] Host self-capture LINKED via IProcessor (short voice)");
            }
            else
            {
                Debug.LogWarning($"[VoiceCapture] Host localVoice type not supported: {localVoice.GetType().Name}");
            }
        }

        public void BeginCapture(PlayerRef player, Speaker speaker)
        {
            if (speaker == null)
            {
                Debug.LogWarning($"[VoiceCapture] Cannot begin capture for player {player}: Speaker is null");
                return;
            }

            if (_captures.ContainsKey(player))
            {
                Debug.LogWarning($"[VoiceCapture] Already capturing player {player}, skipping duplicate");
                return;
            }

            // We need to wait for the speaker to be linked to get the sample rate
            // If already linked, subscribe immediately; otherwise, defer
            var state = new CaptureState
            {
                Player = player,
                Speaker = speaker,
                Buffer = null, // Created once we know the sample rate
                NetworkPlayer = null
            };
            _captures[player] = state;

            if (speaker.IsLinked)
            {
                LinkCapture(state);
            }
            else
            {
                // Poll for link in Update
                Debug.Log($"[VoiceCapture] Waiting for speaker link for player {player}");
            }
        }

        public void StopCapture(PlayerRef player)
        {
            _pendingSpeakerDiscovery.Remove(player);

            if (!_captures.TryGetValue(player, out var state))
                return;

            UnlinkCapture(state);
            _captures.Remove(player);
            Debug.Log($"[VoiceCapture] Stopped capture for player {player}");
        }

        /// <summary>
        /// Begin capture from a spawned NetworkObject. The Speaker component
        /// may not be attached yet (Photon Voice creates it asynchronously).
        /// If Speaker is found immediately, capture starts; otherwise it is
        /// queued for discovery in Update.
        /// </summary>
        public void BeginCaptureDeferred(PlayerRef player, NetworkObject playerObject)
        {
            if (playerObject == null)
                return;

            var speaker = playerObject.GetComponentInChildren<Speaker>();
            if (speaker != null)
            {
                BeginCapture(player, speaker);
            }
            else
            {
                _pendingSpeakerDiscovery[player] = playerObject;
                Debug.Log($"[VoiceCapture] Queued deferred speaker discovery for player {player}");
            }
        }

        private void Update()
        {
            // Discover speakers that weren't available at spawn time
            if (_pendingSpeakerDiscovery.Count > 0)
            {
                var resolved = new List<PlayerRef>();
                foreach (var kvp in _pendingSpeakerDiscovery)
                {
                    if (kvp.Value == null)
                    {
                        resolved.Add(kvp.Key);
                        continue;
                    }

                    var speaker = kvp.Value.GetComponentInChildren<Speaker>();
                    if (speaker != null)
                    {
                        BeginCapture(kvp.Key, speaker);
                        resolved.Add(kvp.Key);
                    }
                }
                foreach (var key in resolved)
                    _pendingSpeakerDiscovery.Remove(key);
            }

            // Check for speakers that haven't been linked yet
            foreach (var kvp in _captures)
            {
                var state = kvp.Value;
                if (state.IsLinked || state.Speaker == null)
                    continue;

                if (state.Speaker.IsLinked)
                {
                    LinkCapture(state);
                }
            }

            // Lazily resolve host NetworkPlayer if it wasn't available at init time
            if (_hostCaptureActive && _hostCaptureState != null && _hostCaptureState.NetworkPlayer == null)
            {
                _hostCaptureState.NetworkPlayer = FindNetworkPlayerForRef(_hostPlayerRef);
            }

            // Process pending finalizations on the main thread
            // (encode thread sets PendingFinalize flag, we process safely here)
            foreach (var kvp in _captures)
            {
                if (kvp.Value.PendingFinalize)
                {
                    kvp.Value.PendingFinalize = false;
                    FinalizePhrase(kvp.Value);
                }
            }

            if (_hostCaptureState != null && _hostCaptureState.PendingFinalize)
            {
                _hostCaptureState.PendingFinalize = false;
                FinalizePhrase(_hostCaptureState);
            }
        }

        private void OnDestroy()
        {
            // Clean up all active captures
            foreach (var kvp in _captures)
            {
                UnlinkCapture(kvp.Value);
            }
            _captures.Clear();
            _pendingSpeakerDiscovery.Clear();
        }

        private void LinkCapture(CaptureState state)
        {
            if (state.Speaker.RemoteVoice == null)
                return;

            int sampleRate = state.Speaker.RemoteVoice.VoiceInfo.SamplingRate;
            if (sampleRate <= 0)
                sampleRate = 24000;

            state.SampleRate = sampleRate;
            state.Buffer = new PlayerVoiceBuffer(
                sampleRate,
                _speechThreshold,
                _silenceThreshold,
                _silenceGapSeconds,
                _minPhraseDuration,
                _maxPhraseDuration);

            // Find the NetworkPlayer for this PlayerRef
            state.NetworkPlayer = FindNetworkPlayerForRef(state.Player);

            // Subscribe to decoded audio frames
            state.OnFrameDecoded = CreateFrameHandler(state);
            state.Speaker.RemoteVoice.FloatFrameDecoded += state.OnFrameDecoded;
            state.IsLinked = true;

            Debug.Log($"[VoiceCapture] Linked capture for player {state.Player} (sampleRate={sampleRate})");
        }

        private void UnlinkCapture(CaptureState state)
        {
            if (state.IsLinked && state.Speaker != null && state.Speaker.RemoteVoice != null)
            {
                state.Speaker.RemoteVoice.FloatFrameDecoded -= state.OnFrameDecoded;
            }

            // Drop any pending finalization — we're shutting down
            state.PendingFinalize = false;
            state.IsLinked = false;
        }

        private Action<FrameOut<float>> CreateFrameHandler(CaptureState state)
        {
            return (FrameOut<float> frame) =>
            {
                if (state.Buffer == null || frame.Buf == null || frame.Buf.Length == 0)
                    return;

                bool shouldFinalize = state.Buffer.PushFrame(frame.Buf);
                if (shouldFinalize)
                {
                    // Queue for main thread — don't call FinalizePhrase here (encode thread)
                    state.PendingFinalize = true;
                }
            };
        }

        /// <summary>
        /// Process audio frames from the host's local voice (called by IProcessor).
        /// </summary>
        internal void ProcessHostFrame(CaptureState state, float[] samples)
        {
            if (state?.Buffer == null || samples == null || samples.Length == 0)
                return;

            bool shouldFinalize = state.Buffer.PushFrame(samples);
            if (shouldFinalize)
            {
                // Queue for main thread — don't call FinalizePhrase here (encode thread)
                state.PendingFinalize = true;
            }
        }

        private void FinalizePhrase(CaptureState state)
        {
            if (_contextSampler == null || state.NetworkPlayer == null)
            {
                Debug.Log($"[VoiceCapture] Cannot finalize phrase: sampler={_contextSampler != null}, " +
                          $"networkPlayer={state.NetworkPlayer != null}");
                state.Buffer?.Reset();
                return;
            }

            var context = _contextSampler.Sample(state.NetworkPlayer, _allPlayers);
            var phraseId = _nextLocalPhraseId++;
            double recordedAt = _runner != null ? _runner.SimulationTime : Time.timeAsDouble;

            var phrase = state.Buffer.FinalizePhrase(
                phraseId,
                state.Player.PlayerId,
                context,
                recordedAt);

            if (phrase != null)
            {
                Debug.Log($"[VoiceCapture] Phrase recorded: id={phrase.PhraseId}, " +
                          $"duration={phrase.DurationSeconds:F2}s, player={state.Player}");
                OnPhraseRecorded?.Invoke(phrase);
            }
            else
            {
                Debug.Log($"[VoiceCapture] Phrase too short, discarded (player={state.Player})");
            }
        }


        private NetworkPlayer FindNetworkPlayerForRef(PlayerRef playerRef)
        {
            if (_allPlayers == null)
                return null;

            for (int i = 0; i < _allPlayers.Count; i++)
            {
                var np = _allPlayers[i];
                if (np == null || np.Object == null)
                    continue;

                if (np.Object.InputAuthority == playerRef)
                    return np;
            }

            return null;
        }

        internal class CaptureState
        {
            public PlayerRef Player;
            public Speaker Speaker;
            public PlayerVoiceBuffer Buffer;
            public NetworkPlayer NetworkPlayer;
            public int SampleRate;
            public bool IsLinked;
            public volatile bool PendingFinalize;
            public Action<FrameOut<float>> OnFrameDecoded;
        }

        /// <summary>
        /// IProcessor for float voice data — intercepts local voice frames from host Recorder.
        /// </summary>
        private class HostAudioProcessor : IProcessor<float>
        {
            private readonly HostVoiceCaptureService _service;
            private readonly CaptureState _state;

            public HostAudioProcessor(HostVoiceCaptureService service, CaptureState state)
            {
                _service = service;
                _state = state;
            }

            public float[] Process(float[] buf)
            {
                _service.ProcessHostFrame(_state, buf);
                return buf; // Pass through unchanged
            }

            public void Dispose() { }
        }

        /// <summary>
        /// IProcessor for short voice data — converts to float and processes.
        /// </summary>
        private class HostAudioProcessorShort : IProcessor<short>
        {
            private readonly HostVoiceCaptureService _service;
            private readonly CaptureState _state;

            public HostAudioProcessorShort(HostVoiceCaptureService service, CaptureState state)
            {
                _service = service;
                _state = state;
            }

            public short[] Process(short[] buf)
            {
                // Convert short to float for processing
                var floatBuf = new float[buf.Length];
                for (int i = 0; i < buf.Length; i++)
                    floatBuf[i] = buf[i] / 32768f;

                _service.ProcessHostFrame(_state, floatBuf);
                return buf; // Pass through unchanged
            }

            public void Dispose() { }
        }
    }
}
