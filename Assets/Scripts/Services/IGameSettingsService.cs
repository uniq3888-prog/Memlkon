using System;
using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Services
{
    public enum GameAudioChannel
    {
        Master = 0,
        Music = 1,
        Effects = 2,
        Ambient = 3,
        Voice = 4,
        UI = 5
    }

    public struct GraphicsSettingsSnapshot
    {
        public int ResolutionWidth;
        public int ResolutionHeight;
        public int ResolutionRefreshHz;
        public FullScreenMode FullScreenMode;
        public int QualityLevel;
        public int VSyncCount;
        public int TargetFrameRate;
    }

    public interface IGameSettingsService
    {
        event Action GraphicsChanged;
        event Action AudioChanged;

        IReadOnlyList<Resolution> ResolutionOptions { get; }
        IReadOnlyList<string> QualityNames { get; }

        GraphicsSettingsSnapshot CurrentGraphics { get; }

        void RefreshResolutionOptions();
        int GetCurrentResolutionOptionIndex();
        void ApplyGraphics(int resolutionOptionIndex, FullScreenMode fullScreenMode, int qualityLevel, bool vSyncEnabled, int targetFrameRate);

        float GetAudioVolume(GameAudioChannel channel);
        void SetAudioVolume(GameAudioChannel channel, float value);
        void ApplyAudio();

        IReadOnlyList<string> GetMicrophoneDeviceOptions();
        string GetSelectedMicrophoneDevice();
        void SetSelectedMicrophoneDevice(string deviceName);
        bool GetVoiceNoiseSuppressionEnabled();
        void SetVoiceNoiseSuppressionEnabled(bool enabled);
        void ResetAudioToDefaults();
        float GetMouseSensitivity();
        void SetMouseSensitivity(float value);
        void ResetControlsToDefaults();
    }
}
