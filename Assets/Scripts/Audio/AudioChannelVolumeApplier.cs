using System.Collections.Generic;
using MimesisClone.Networking.Voice;
using MimesisClone.Services;
using MimesisClone.UI;
using UnityEngine;

namespace MimesisClone.Audio
{
    [DisallowMultipleComponent]
    public sealed class AudioChannelVolumeApplier : MonoBehaviour
    {
        private sealed class SourceState
        {
            public bool IsInitialized;
            public float BaseVolume = 1f;
            public float LastAppliedMultiplier = 1f;
        }

        [SerializeField]
        [Min(0.1f)]
        private float _refreshInterval = 1f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _effectsGlobalMultiplier = 0.5f;

        private readonly Dictionary<int, SourceState> _states = new(256);
        private IGameSettingsService _settings;
        private float _nextRefreshAt;

        public void Initialize(IGameSettingsService settings)
        {
            if (_settings != null)
                _settings.AudioChanged -= HandleAudioChanged;

            _settings = settings;
            if (_settings != null)
                _settings.AudioChanged += HandleAudioChanged;

            ForceApply();
        }

        private void OnDisable()
        {
            if (_settings != null)
                _settings.AudioChanged -= HandleAudioChanged;
        }

        private void Update()
        {
            if (_settings == null || Time.unscaledTime < _nextRefreshAt)
                return;

            ForceApply();
        }

        private void HandleAudioChanged()
        {
            ForceApply();
        }

        private void ForceApply()
        {
            if (_settings == null)
                return;

            _nextRefreshAt = Time.unscaledTime + Mathf.Max(0.1f, _refreshInterval);
            var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (sources == null || sources.Length == 0)
                return;

            for (int i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null)
                    continue;

                if (source.GetComponentInParent<AmbientAudioSystem>() != null || source.name.Contains("AmbientOneShot"))
                    continue;

                var id = source.GetInstanceID();
                if (!_states.TryGetValue(id, out var state))
                {
                    state = new SourceState();
                    _states[id] = state;
                }

                var channel = ResolveChannel(source);
                var multiplier = Mathf.Clamp01(_settings.GetAudioVolume(channel) * GetGlobalMultiplier(channel));
                ApplyMultiplier(source, state, multiplier);
            }

            CleanupDeadSources(sources);
        }

        private static void ApplyMultiplier(AudioSource source, SourceState state, float multiplier)
        {
            if (!state.IsInitialized)
            {
                state.BaseVolume = Mathf.Clamp01(source.volume);
                state.LastAppliedMultiplier = 1f;
                state.IsInitialized = true;
            }

            var previousMultiplier = Mathf.Clamp01(state.LastAppliedMultiplier);
            var expectedVolume = state.BaseVolume * previousMultiplier;

            if (previousMultiplier > 0.0001f)
            {
                if (!Mathf.Approximately(source.volume, expectedVolume))
                    state.BaseVolume = Mathf.Clamp01(source.volume / previousMultiplier);
            }
            else if (source.volume > 0.0001f)
            {
                state.BaseVolume = Mathf.Clamp01(source.volume);
            }

            source.volume = Mathf.Clamp01(state.BaseVolume * multiplier);
            state.LastAppliedMultiplier = Mathf.Clamp01(multiplier);
        }

        private void CleanupDeadSources(AudioSource[] aliveSources)
        {
            if (_states.Count == 0)
                return;

            var alive = new HashSet<int>();
            for (int i = 0; i < aliveSources.Length; i++)
            {
                if (aliveSources[i] != null)
                    alive.Add(aliveSources[i].GetInstanceID());
            }

            var toRemove = new List<int>();
            foreach (var pair in _states)
            {
                if (!alive.Contains(pair.Key))
                    toRemove.Add(pair.Key);
            }

            for (int i = 0; i < toRemove.Count; i++)
                _states.Remove(toRemove[i]);
        }

        private static GameAudioChannel ResolveChannel(AudioSource source)
        {
            if (source == null)
                return GameAudioChannel.Effects;

            if (source.name == "WorldSfxSource" || source.name == "FlashlightHumSource")
                return GameAudioChannel.Effects;

            if (source.name == "UiSfxSource")
                return GameAudioChannel.UI;

            if (source.GetComponentInParent<MenuMusicController>() != null)
                return GameAudioChannel.Music;

            if (source.GetComponentInParent<UiAudioSystem>() != null)
                return GameAudioChannel.UI;

            if (source.GetComponentInParent<AmbientAudioSystem>() != null || source.name.Contains("Ambient"))
                return GameAudioChannel.Ambient;

            if (source.GetComponentInParent<NpcVoicePlayer>() != null ||
                source.GetComponentInParent<Photon.Voice.Unity.Speaker>() != null ||
                source.name.Contains("Voice"))
                return GameAudioChannel.Voice;

            return GameAudioChannel.Effects;
        }

        private float GetGlobalMultiplier(GameAudioChannel channel)
        {
            return channel == GameAudioChannel.Effects ? Mathf.Clamp01(_effectsGlobalMultiplier) : 1f;
        }
    }
}
