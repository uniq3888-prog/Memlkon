using System.Collections.Generic;
using MimesisClone.Services;
using MimesisClone.UI.Views;
using UnityEngine;

namespace MimesisClone.UI.Controllers
{
    public sealed class SettingsScreenController
    {
        private static readonly string[] FullScreenModeLabels =
        {
            "Exclusive Fullscreen",
            "Fullscreen Window",
            "Maximized Window",
            "Windowed"
        };

        private static readonly FullScreenMode[] FullScreenModes =
        {
            FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow,
            FullScreenMode.MaximizedWindow,
            FullScreenMode.Windowed
        };

        private static readonly string[] TargetFpsLabels = { "Unlimited", "30", "60", "120", "144" };
        private static readonly int[] TargetFpsValues = { -1, 30, 60, 120, 144 };

        public IGameSettingsService SettingsService;

        private readonly ScreenManager _screenManager;
        private readonly SettingsScreenView _view;
        private readonly List<string> _resolutionLabels = new(16);
        private readonly string _backScreenId;

        public SettingsScreenController(ScreenManager screenManager, SettingsScreenView view, string backScreenId = MenuScreenView.ScreenId)
        {
            _screenManager = screenManager;
            _view = view;
            _backScreenId = backScreenId;
        }

        public void Bind()
        {
            _view.BindTabButtons(
                onGraphicsTab: () => _view.ShowTab(SettingsScreenView.SettingsTab.Graphics),
                onAudioTab: () => _view.ShowTab(SettingsScreenView.SettingsTab.Audio),
                onControlsTab: () => _view.ShowTab(SettingsScreenView.SettingsTab.Controls));
            _view.BindBack(() => _screenManager.Show(_backScreenId));
            _view.BindApplyGraphics(ApplyGraphics);
            _view.BindAudioValueChanged(
                onMaster: value => SettingsService?.SetAudioVolume(GameAudioChannel.Master, value),
                onMusic: value => SettingsService?.SetAudioVolume(GameAudioChannel.Music, value),
                onEffects: value => SettingsService?.SetAudioVolume(GameAudioChannel.Effects, value),
                onAmbient: value => SettingsService?.SetAudioVolume(GameAudioChannel.Ambient, value),
                onVoice: value => SettingsService?.SetAudioVolume(GameAudioChannel.Voice, value),
                onUi: value => SettingsService?.SetAudioVolume(GameAudioChannel.UI, value));
            _view.BindMicrophoneDeviceValueChanged(
                onInputDevice: device => SettingsService?.SetSelectedMicrophoneDevice(device));
            _view.BindNoiseSuppressionValueChanged(
                enabled => SettingsService?.SetVoiceNoiseSuppressionEnabled(enabled));
            _view.BindAudioReset(() =>
            {
                SettingsService?.ResetAudioToDefaults();
                RefreshAudioUi();
            });
            _view.BindMouseSensitivityValueChanged(
                value => SettingsService?.SetMouseSensitivity(value));
            _view.BindControlsReset(() =>
            {
                SettingsService?.ResetControlsToDefaults();
                RefreshControlsUi();
            });

            RefreshGraphicsUi();
            RefreshAudioUi();
            RefreshControlsUi();
            _view.ShowTab(SettingsScreenView.SettingsTab.Graphics);
        }

        public void Refresh()
        {
            RefreshGraphicsUi();
            RefreshAudioUi();
            RefreshControlsUi();
        }

        private void ApplyGraphics()
        {
            if (SettingsService == null)
                return;

            var resolutionIndex = _view.GetSelectedResolutionIndex();
            var qualityLevel = _view.GetSelectedQualityIndex();
            var fullScreenMode = FullScreenModes[Mathf.Clamp(_view.GetSelectedFullscreenIndex(), 0, FullScreenModes.Length - 1)];
            var vSyncEnabled = _view.GetVSyncEnabled();
            var fps = TargetFpsValues[Mathf.Clamp(_view.GetSelectedFpsIndex(), 0, TargetFpsValues.Length - 1)];

            SettingsService.ApplyGraphics(resolutionIndex, fullScreenMode, qualityLevel, vSyncEnabled, fps);
            RefreshGraphicsUi();
        }

        private void RefreshGraphicsUi()
        {
            if (SettingsService == null)
                return;

            SettingsService.RefreshResolutionOptions();
            _resolutionLabels.Clear();

            var resolutions = SettingsService.ResolutionOptions;
            for (int i = 0; i < resolutions.Count; i++)
            {
                var resolution = resolutions[i];
                var hz = Mathf.RoundToInt((float)resolution.refreshRateRatio.value);
                _resolutionLabels.Add($"{resolution.width} x {resolution.height} @ {hz}Hz");
            }

            _view.SetResolutionOptions(_resolutionLabels, SettingsService.GetCurrentResolutionOptionIndex());

            var qualityNames = SettingsService.QualityNames;
            _view.SetQualityOptions(qualityNames, Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, qualityNames.Count - 1)));

            _view.SetFullscreenOptions(FullScreenModeLabels, FindFullscreenModeIndex(Screen.fullScreenMode));
            _view.SetVSync(QualitySettings.vSyncCount > 0);
            _view.SetFpsOptions(TargetFpsLabels, FindFpsIndex(Application.targetFrameRate));
        }

        private void RefreshAudioUi()
        {
            if (SettingsService == null)
                return;

            _view.SetAudioValues(
                SettingsService.GetAudioVolume(GameAudioChannel.Master),
                SettingsService.GetAudioVolume(GameAudioChannel.Music),
                SettingsService.GetAudioVolume(GameAudioChannel.Effects),
                SettingsService.GetAudioVolume(GameAudioChannel.Ambient),
                SettingsService.GetAudioVolume(GameAudioChannel.Voice),
                SettingsService.GetAudioVolume(GameAudioChannel.UI));

            var inputOptions = SettingsService.GetMicrophoneDeviceOptions();
            var selectedInput = SettingsService.GetSelectedMicrophoneDevice();
            _view.SetMicrophoneDeviceOptions(inputOptions, FindOptionIndex(inputOptions, selectedInput));
            _view.SetNoiseSuppression(SettingsService.GetVoiceNoiseSuppressionEnabled());
        }

        private void RefreshControlsUi()
        {
            if (SettingsService == null)
                return;

            _view.SetMouseSensitivity(SettingsService.GetMouseSensitivity());
        }

        private static int FindOptionIndex(IReadOnlyList<string> options, string selected)
        {
            if (options == null || options.Count == 0)
                return 0;

            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(options[i], selected, System.StringComparison.Ordinal))
                    return i;
            }

            return 0;
        }

        private static int FindFullscreenModeIndex(FullScreenMode mode)
        {
            for (int i = 0; i < FullScreenModes.Length; i++)
            {
                if (FullScreenModes[i] == mode)
                    return i;
            }

            return 1;
        }

        private static int FindFpsIndex(int targetFrameRate)
        {
            for (int i = 0; i < TargetFpsValues.Length; i++)
            {
                if (TargetFpsValues[i] == targetFrameRate)
                    return i;
            }

            return 0;
        }
    }
}
