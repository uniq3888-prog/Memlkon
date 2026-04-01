using System;
using System.Collections.Generic;
using MimesisClone.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public sealed class SettingsScreenView : IScreen
    {
        public const string ScreenId = "settings";

        private readonly Button _graphicsTabButton;
        private readonly Button _audioTabButton;
        private readonly Button _controlsTabButton;
        private readonly VisualElement _background;
        private readonly VisualElement _graphicsTabContent;
        private readonly VisualElement _audioTabContent;
        private readonly VisualElement _controlsTabContent;
        private readonly Button _backButton;

        private readonly DropdownField _resolutionDropdown;
        private readonly DropdownField _qualityDropdown;
        private readonly DropdownField _fullScreenDropdown;
        private readonly Toggle _vSyncToggle;
        private readonly DropdownField _fpsDropdown;
        private readonly Button _applyGraphicsButton;

        private readonly Slider _masterSlider;
        private readonly Slider _musicSlider;
        private readonly Slider _effectsSlider;
        private readonly Slider _ambientSlider;
        private readonly Slider _voiceSlider;
        private readonly Slider _uiSlider;
        private readonly DropdownField _inputDeviceDropdown;
        private readonly Toggle _noiseSuppressionToggle;
        private readonly Button _audioResetButton;
        private readonly Slider _mouseSensitivitySlider;
        private readonly Button _controlsResetButton;

        private readonly UiAudioSystem _audio;

        public SettingsScreenView(VisualElement root, UiAudioSystem audio = null)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _audio = audio;

            _graphicsTabButton = Root.Q<Button>("settings-tab-graphics");
            _audioTabButton = Root.Q<Button>("settings-tab-audio");
            _controlsTabButton = Root.Q<Button>("settings-tab-controls");
            _background = Root.Q<VisualElement>("settings-background");
            _graphicsTabContent = Root.Q<VisualElement>("graphics-tab-content");
            _audioTabContent = Root.Q<VisualElement>("audio-tab-content");
            _controlsTabContent = Root.Q<VisualElement>("controls-tab-content");
            _backButton = Root.Q<Button>("settings-back-button");

            _resolutionDropdown = Root.Q<DropdownField>("graphics-resolution-dropdown");
            _qualityDropdown = Root.Q<DropdownField>("graphics-quality-dropdown");
            _fullScreenDropdown = Root.Q<DropdownField>("graphics-fullscreen-dropdown");
            _vSyncToggle = Root.Q<Toggle>("graphics-vsync-toggle");
            _fpsDropdown = Root.Q<DropdownField>("graphics-fps-dropdown");
            _applyGraphicsButton = Root.Q<Button>("graphics-apply-button");

            _masterSlider = Root.Q<Slider>("audio-master-slider");
            _musicSlider = Root.Q<Slider>("audio-music-slider");
            _effectsSlider = Root.Q<Slider>("audio-effects-slider");
            _ambientSlider = Root.Q<Slider>("audio-ambient-slider");
            _voiceSlider = Root.Q<Slider>("audio-voice-slider");
            _uiSlider = Root.Q<Slider>("audio-ui-slider");
            _inputDeviceDropdown = Root.Q<DropdownField>("audio-input-device-dropdown");
            _noiseSuppressionToggle = Root.Q<Toggle>("audio-noise-suppression-toggle");
            _audioResetButton = Root.Q<Button>("audio-reset-button");
            _mouseSensitivitySlider = Root.Q<Slider>("controls-mouse-sensitivity-slider");
            _controlsResetButton = Root.Q<Button>("controls-reset-button");
        }

        public string Id => ScreenId;
        public VisualElement Root { get; }

        public void Show()
        {
            Root.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            Root.style.display = DisplayStyle.None;
        }

        public void BindTabButtons(Action onGraphicsTab, Action onAudioTab, Action onControlsTab)
        {
            BindButton(_graphicsTabButton, onGraphicsTab);
            BindButton(_audioTabButton, onAudioTab);
            BindButton(_controlsTabButton, onControlsTab);
        }

        public void BindBack(Action onBack)
        {
            BindButton(_backButton, onBack);
        }

        public void BindApplyGraphics(Action onApply)
        {
            BindButton(_applyGraphicsButton, onApply);
        }

        public void SetBackground(Texture2D texture)
        {
            if (_background != null && texture != null)
                _background.style.backgroundImage = new StyleBackground(texture);
        }

        public void ShowTab(SettingsTab tab)
        {
            var graphicsVisible = tab == SettingsTab.Graphics;
            var audioVisible = tab == SettingsTab.Audio;
            var controlsVisible = tab == SettingsTab.Controls;

            _graphicsTabContent.style.display = graphicsVisible ? DisplayStyle.Flex : DisplayStyle.None;
            _audioTabContent.style.display = audioVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_controlsTabContent != null)
                _controlsTabContent.style.display = controlsVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_applyGraphicsButton != null)
                _applyGraphicsButton.style.display = graphicsVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_audioResetButton != null)
                _audioResetButton.style.display = audioVisible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_controlsResetButton != null)
                _controlsResetButton.style.display = controlsVisible ? DisplayStyle.Flex : DisplayStyle.None;

            SetTabActive(_graphicsTabButton, graphicsVisible);
            SetTabActive(_audioTabButton, audioVisible);
            SetTabActive(_controlsTabButton, controlsVisible);
        }

        public void SetResolutionOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            SetDropdownOptions(_resolutionDropdown, options, selectedIndex);
        }

        public void SetQualityOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            SetDropdownOptions(_qualityDropdown, options, selectedIndex);
        }

        public void SetFullscreenOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            SetDropdownOptions(_fullScreenDropdown, options, selectedIndex);
        }

        public void SetFpsOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            SetDropdownOptions(_fpsDropdown, options, selectedIndex);
        }

        public int GetSelectedResolutionIndex() => Mathf.Max(0, _resolutionDropdown?.index ?? 0);
        public int GetSelectedQualityIndex() => Mathf.Max(0, _qualityDropdown?.index ?? 0);
        public int GetSelectedFullscreenIndex() => Mathf.Max(0, _fullScreenDropdown?.index ?? 0);
        public bool GetVSyncEnabled() => _vSyncToggle?.value ?? false;
        public int GetSelectedFpsIndex() => Mathf.Max(0, _fpsDropdown?.index ?? 0);

        public void SetVSync(bool enabled)
        {
            if (_vSyncToggle != null)
                _vSyncToggle.SetValueWithoutNotify(enabled);
        }

        public void SetAudioValues(float master, float music, float effects, float ambient, float voice, float ui)
        {
            SetSliderValue(_masterSlider, master);
            SetSliderValue(_musicSlider, music);
            SetSliderValue(_effectsSlider, effects);
            SetSliderValue(_ambientSlider, ambient);
            SetSliderValue(_voiceSlider, voice);
            SetSliderValue(_uiSlider, ui);
        }

        public void BindAudioValueChanged(
            Action<float> onMaster,
            Action<float> onMusic,
            Action<float> onEffects,
            Action<float> onAmbient,
            Action<float> onVoice,
            Action<float> onUi)
        {
            BindSlider(_masterSlider, onMaster);
            BindSlider(_musicSlider, onMusic);
            BindSlider(_effectsSlider, onEffects);
            BindSlider(_ambientSlider, onAmbient);
            BindSlider(_voiceSlider, onVoice);
            BindSlider(_uiSlider, onUi);
        }

        public void SetMicrophoneDeviceOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            SetDropdownOptions(_inputDeviceDropdown, options, selectedIndex);
        }

        public void BindMicrophoneDeviceValueChanged(Action<string> onInputDevice)
        {
            BindDropdown(_inputDeviceDropdown, onInputDevice);
        }

        public void SetNoiseSuppression(bool enabled)
        {
            if (_noiseSuppressionToggle == null)
                return;

            _noiseSuppressionToggle.SetValueWithoutNotify(enabled);
        }

        public void BindNoiseSuppressionValueChanged(Action<bool> onChanged)
        {
            if (_noiseSuppressionToggle == null)
                return;

            _noiseSuppressionToggle.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
        }

        public void BindAudioReset(Action onReset)
        {
            BindButton(_audioResetButton, onReset);
        }

        public void SetMouseSensitivity(float value)
        {
            if (_mouseSensitivitySlider == null)
                return;

            _mouseSensitivitySlider.SetValueWithoutNotify(Mathf.Clamp(value, 0.1f, 3f));
        }

        public void BindMouseSensitivityValueChanged(Action<float> onChanged)
        {
            BindSlider(_mouseSensitivitySlider, onChanged);
        }

        public void BindControlsReset(Action onReset)
        {
            BindButton(_controlsResetButton, onReset);
        }

        private static void SetSliderValue(Slider slider, float value)
        {
            if (slider == null)
                return;

            slider.SetValueWithoutNotify(Mathf.Clamp01(value));
        }

        private static void SetDropdownOptions(DropdownField dropdown, IReadOnlyList<string> options, int selectedIndex)
        {
            if (dropdown == null)
                return;

            var choices = options != null ? new List<string>(options) : new List<string>();
            if (choices.Count == 0)
                choices.Add("--");

            dropdown.choices = choices;
            dropdown.index = Mathf.Clamp(selectedIndex, 0, choices.Count - 1);
        }

        private static void SetTabActive(Button button, bool active)
        {
            if (button == null)
                return;

            const string activeClass = "settings-tab-button--active";
            if (active)
                button.AddToClassList(activeClass);
            else
                button.RemoveFromClassList(activeClass);
        }

        private void BindButton(Button button, Action callback)
        {
            if (button == null)
                return;

            button.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            button.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayClick();
                callback?.Invoke();
            });
        }

        private static void BindSlider(Slider slider, Action<float> callback)
        {
            if (slider == null)
                return;

            slider.RegisterValueChangedCallback(evt => callback?.Invoke(evt.newValue));
        }

        private static void BindDropdown(DropdownField dropdown, Action<string> callback)
        {
            if (dropdown == null)
                return;

            dropdown.RegisterValueChangedCallback(evt => callback?.Invoke(evt.newValue));
        }

        public enum SettingsTab
        {
            Graphics,
            Audio,
            Controls
        }
    }
}
