using System;
using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Services
{
    public sealed class GameSettingsService : IGameSettingsService
    {
        private const string PrefResolutionWidth = "settings.graphics.resolution.width";
        private const string PrefResolutionHeight = "settings.graphics.resolution.height";
        private const string PrefResolutionRefresh = "settings.graphics.resolution.refresh";
        private const string PrefFullScreenMode = "settings.graphics.fullscreen.mode";
        private const string PrefQualityLevel = "settings.graphics.quality.level";
        private const string PrefVSync = "settings.graphics.vsync";
        private const string PrefTargetFps = "settings.graphics.targetfps";

        private const string PrefAudioMaster = "settings.audio.master";
        private const string PrefAudioMusic = "settings.audio.music";
        private const string PrefAudioEffects = "settings.audio.effects";
        private const string PrefAudioAmbient = "settings.audio.ambient";
        private const string PrefAudioVoice = "settings.audio.voice";
        private const string PrefAudioUi = "settings.audio.ui";
        private const string PrefAudioInputDevice = "settings.audio.input.device";
        private const string PrefAudioNoiseSuppression = "settings.audio.noise_suppression";
        private const string PrefControlsMouseSensitivity = "settings.controls.mouse_sensitivity";
        private const string DefaultInputDeviceName = "Default";
        private const float DefaultMouseSensitivity = 1f;

        private readonly List<Resolution> _resolutionOptions = new(16);
        private readonly Dictionary<GameAudioChannel, float> _audioVolumes = new(6);
        private bool _voiceNoiseSuppressionEnabled;
        private float _mouseSensitivity = DefaultMouseSensitivity;

        public event Action GraphicsChanged;
        public event Action AudioChanged;

        public IReadOnlyList<Resolution> ResolutionOptions => _resolutionOptions;
        public IReadOnlyList<string> QualityNames => QualitySettings.names;

        public GraphicsSettingsSnapshot CurrentGraphics => new()
        {
            ResolutionWidth = Screen.width,
            ResolutionHeight = Screen.height,
            ResolutionRefreshHz = (int)Mathf.Round((float)Screen.currentResolution.refreshRateRatio.value),
            FullScreenMode = Screen.fullScreenMode,
            QualityLevel = QualitySettings.GetQualityLevel(),
            VSyncCount = QualitySettings.vSyncCount,
            TargetFrameRate = Application.targetFrameRate
        };

        public GameSettingsService()
        {
            RefreshResolutionOptions();
            LoadAudioDefaults();
            ApplyStoredGraphicsOnStartup();
            ApplyAudio();
        }

        public void RefreshResolutionOptions()
        {
            _resolutionOptions.Clear();
            var available = Screen.resolutions;
            if (available == null || available.Length == 0)
            {
                _resolutionOptions.Add(Screen.currentResolution);
                return;
            }

            var seen = new HashSet<string>();
            for (int i = 0; i < available.Length; i++)
            {
                var resolution = available[i];
                var key = $"{resolution.width}x{resolution.height}@{Mathf.RoundToInt((float)resolution.refreshRateRatio.value)}";
                if (seen.Contains(key))
                    continue;

                seen.Add(key);
                _resolutionOptions.Add(resolution);
            }
        }

        public int GetCurrentResolutionOptionIndex()
        {
            if (_resolutionOptions.Count == 0)
                return 0;

            var width = Screen.width;
            var height = Screen.height;
            var refresh = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            var bestIndex = 0;

            for (int i = 0; i < _resolutionOptions.Count; i++)
            {
                var option = _resolutionOptions[i];
                if (option.width != width || option.height != height)
                    continue;

                var optionRefresh = Mathf.RoundToInt((float)option.refreshRateRatio.value);
                if (optionRefresh == refresh)
                    return i;

                bestIndex = i;
            }

            return bestIndex;
        }

        public void ApplyGraphics(int resolutionOptionIndex, FullScreenMode fullScreenMode, int qualityLevel, bool vSyncEnabled, int targetFrameRate)
        {
            RefreshResolutionOptions();
            if (_resolutionOptions.Count == 0)
                return;

            var clampedResolution = Mathf.Clamp(resolutionOptionIndex, 0, _resolutionOptions.Count - 1);
            var clampedQuality = Mathf.Clamp(qualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            var chosen = _resolutionOptions[clampedResolution];
            var refreshRate = Mathf.RoundToInt((float)chosen.refreshRateRatio.value);
            var sanitizedTargetFps = SanitizeTargetFps(targetFrameRate);

            Screen.SetResolution(chosen.width, chosen.height, fullScreenMode, refreshRate);
            QualitySettings.SetQualityLevel(clampedQuality, true);
            QualitySettings.vSyncCount = vSyncEnabled ? 1 : 0;
            Application.targetFrameRate = sanitizedTargetFps;

            PlayerPrefs.SetInt(PrefResolutionWidth, chosen.width);
            PlayerPrefs.SetInt(PrefResolutionHeight, chosen.height);
            PlayerPrefs.SetInt(PrefResolutionRefresh, refreshRate);
            PlayerPrefs.SetInt(PrefFullScreenMode, (int)fullScreenMode);
            PlayerPrefs.SetInt(PrefQualityLevel, clampedQuality);
            PlayerPrefs.SetInt(PrefVSync, vSyncEnabled ? 1 : 0);
            PlayerPrefs.SetInt(PrefTargetFps, sanitizedTargetFps);
            PlayerPrefs.Save();

            GraphicsChanged?.Invoke();
        }

        public float GetAudioVolume(GameAudioChannel channel)
        {
            if (_audioVolumes.TryGetValue(channel, out var value))
                return value;

            return 1f;
        }

        public void SetAudioVolume(GameAudioChannel channel, float value)
        {
            var clamped = Mathf.Clamp01(value);
            _audioVolumes[channel] = clamped;

            switch (channel)
            {
                case GameAudioChannel.Master:
                    PlayerPrefs.SetFloat(PrefAudioMaster, clamped);
                    break;
                case GameAudioChannel.Music:
                    PlayerPrefs.SetFloat(PrefAudioMusic, clamped);
                    break;
                case GameAudioChannel.Effects:
                    PlayerPrefs.SetFloat(PrefAudioEffects, clamped);
                    break;
                case GameAudioChannel.Ambient:
                    PlayerPrefs.SetFloat(PrefAudioAmbient, clamped);
                    break;
                case GameAudioChannel.Voice:
                    PlayerPrefs.SetFloat(PrefAudioVoice, clamped);
                    break;
                case GameAudioChannel.UI:
                    PlayerPrefs.SetFloat(PrefAudioUi, clamped);
                    break;
            }

            PlayerPrefs.Save();
            ApplyAudio();
        }

        public void ApplyAudio()
        {
            AudioListener.volume = GetAudioVolume(GameAudioChannel.Master);
            AudioChanged?.Invoke();
        }

        public IReadOnlyList<string> GetMicrophoneDeviceOptions()
        {
            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
                return new[] { DefaultInputDeviceName };

            var result = new List<string>(devices.Length + 1) { DefaultInputDeviceName };
            for (int i = 0; i < devices.Length; i++)
            {
                var name = devices[i];
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                if (result.Contains(name))
                    continue;
                result.Add(name);
            }

            return result;
        }

        public string GetSelectedMicrophoneDevice()
        {
            var name = PlayerPrefs.GetString(PrefAudioInputDevice, DefaultInputDeviceName);
            return string.IsNullOrWhiteSpace(name) ? DefaultInputDeviceName : name;
        }

        public void SetSelectedMicrophoneDevice(string deviceName)
        {
            var sanitized = string.IsNullOrWhiteSpace(deviceName) ? DefaultInputDeviceName : deviceName;
            PlayerPrefs.SetString(PrefAudioInputDevice, sanitized);
            PlayerPrefs.Save();
        }

        public bool GetVoiceNoiseSuppressionEnabled()
        {
            return _voiceNoiseSuppressionEnabled;
        }

        public void SetVoiceNoiseSuppressionEnabled(bool enabled)
        {
            if (_voiceNoiseSuppressionEnabled == enabled)
                return;

            _voiceNoiseSuppressionEnabled = enabled;
            PlayerPrefs.SetInt(PrefAudioNoiseSuppression, enabled ? 1 : 0);
            PlayerPrefs.Save();
            AudioChanged?.Invoke();
        }

        public void ResetAudioToDefaults()
        {
            _audioVolumes[GameAudioChannel.Master] = 1f;
            _audioVolumes[GameAudioChannel.Music] = 1f;
            _audioVolumes[GameAudioChannel.Effects] = 1f;
            _audioVolumes[GameAudioChannel.Ambient] = 1f;
            _audioVolumes[GameAudioChannel.Voice] = 1f;
            _audioVolumes[GameAudioChannel.UI] = 1f;
            _voiceNoiseSuppressionEnabled = true;

            PlayerPrefs.SetFloat(PrefAudioMaster, 1f);
            PlayerPrefs.SetFloat(PrefAudioMusic, 1f);
            PlayerPrefs.SetFloat(PrefAudioEffects, 1f);
            PlayerPrefs.SetFloat(PrefAudioAmbient, 1f);
            PlayerPrefs.SetFloat(PrefAudioVoice, 1f);
            PlayerPrefs.SetFloat(PrefAudioUi, 1f);
            PlayerPrefs.SetString(PrefAudioInputDevice, DefaultInputDeviceName);
            PlayerPrefs.SetInt(PrefAudioNoiseSuppression, 1);
            PlayerPrefs.Save();
            ApplyAudio();
        }

        public float GetMouseSensitivity()
        {
            return _mouseSensitivity;
        }

        public void SetMouseSensitivity(float value)
        {
            var clamped = Mathf.Clamp(value, 0.1f, 3f);
            if (Mathf.Approximately(_mouseSensitivity, clamped))
                return;

            _mouseSensitivity = clamped;
            PlayerPrefs.SetFloat(PrefControlsMouseSensitivity, clamped);
            PlayerPrefs.Save();
        }

        public void ResetControlsToDefaults()
        {
            _mouseSensitivity = DefaultMouseSensitivity;
            PlayerPrefs.SetFloat(PrefControlsMouseSensitivity, DefaultMouseSensitivity);
            PlayerPrefs.Save();
        }

        private void ApplyStoredGraphicsOnStartup()
        {
            RefreshResolutionOptions();
            if (_resolutionOptions.Count == 0)
                return;

            var storedWidth = PlayerPrefs.GetInt(PrefResolutionWidth, Screen.currentResolution.width);
            var storedHeight = PlayerPrefs.GetInt(PrefResolutionHeight, Screen.currentResolution.height);
            var storedRefresh = PlayerPrefs.GetInt(PrefResolutionRefresh, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            var storedMode = (FullScreenMode)PlayerPrefs.GetInt(PrefFullScreenMode, (int)Screen.fullScreenMode);
            var storedQuality = PlayerPrefs.GetInt(PrefQualityLevel, QualitySettings.GetQualityLevel());
            var storedVSync = PlayerPrefs.GetInt(PrefVSync, QualitySettings.vSyncCount > 0 ? 1 : 0) > 0;
            var storedTargetFps = PlayerPrefs.GetInt(PrefTargetFps, Application.targetFrameRate <= 0 ? -1 : Application.targetFrameRate);

            var targetResolutionIndex = FindResolutionIndex(storedWidth, storedHeight, storedRefresh);
            ApplyGraphics(targetResolutionIndex, storedMode, storedQuality, storedVSync, storedTargetFps);
        }

        private int FindResolutionIndex(int width, int height, int refreshRate)
        {
            var fallback = 0;
            for (int i = 0; i < _resolutionOptions.Count; i++)
            {
                var resolution = _resolutionOptions[i];
                if (resolution.width != width || resolution.height != height)
                    continue;

                var optionRefresh = Mathf.RoundToInt((float)resolution.refreshRateRatio.value);
                if (optionRefresh == refreshRate)
                    return i;

                fallback = i;
            }

            return fallback;
        }

        private void LoadAudioDefaults()
        {
            _audioVolumes[GameAudioChannel.Master] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioMaster, 1f));
            _audioVolumes[GameAudioChannel.Music] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioMusic, 1f));
            _audioVolumes[GameAudioChannel.Effects] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioEffects, 1f));
            _audioVolumes[GameAudioChannel.Ambient] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioAmbient, 1f));
            _audioVolumes[GameAudioChannel.Voice] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioVoice, 1f));
            _audioVolumes[GameAudioChannel.UI] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAudioUi, 1f));
            _voiceNoiseSuppressionEnabled = PlayerPrefs.GetInt(PrefAudioNoiseSuppression, 1) > 0;
            _mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefControlsMouseSensitivity, DefaultMouseSensitivity), 0.1f, 3f);
        }

        private static int SanitizeTargetFps(int value)
        {
            if (value <= 0)
                return -1;

            if (value <= 30)
                return 30;
            if (value <= 60)
                return 60;
            if (value <= 120)
                return 120;

            return 144;
        }
    }
}
