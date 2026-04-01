using System;
using MimesisClone.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class MenuScreenView : IScreen
    {
        public const string ScreenId = "menu";

        private readonly Button _startButton;
        private readonly Button _joinButton;
        private readonly Button _settingsButton;
        private readonly Button _exitButton;
        private readonly VisualElement _background;
        private readonly Label _onlineLabel;
        private readonly Label _nicknameLabel;
        private readonly Button _nicknameEditButton;
        private readonly VisualElement _nicknameEditPanel;
        private readonly TextField _nicknameInput;
        private readonly Button _nicknameSaveButton;
        private readonly Button _nicknameCancelButton;
        private readonly UiAudioSystem _audio;

        public MenuScreenView(VisualElement root, UiAudioSystem audio = null)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _audio = audio;
            _startButton = Root.Q<Button>("start-button");
            _joinButton = Root.Q<Button>("join-button");
            _settingsButton = Root.Q<Button>("settings-button");
            _exitButton = Root.Q<Button>("exit-button");
            _background = Root.Q<VisualElement>("menu-background");
            _onlineLabel = Root.Q<Label>("online-label");
            _nicknameLabel = Root.Q<Label>("nickname-label");
            _nicknameEditButton = Root.Q<Button>("nickname-edit-button");
            _nicknameEditPanel = Root.Q<VisualElement>("nickname-edit-panel");
            _nicknameInput = Root.Q<TextField>("nickname-input");
            _nicknameSaveButton = Root.Q<Button>("nickname-save-button");
            _nicknameCancelButton = Root.Q<Button>("nickname-cancel-button");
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

        public void SetBackground(Texture2D texture)
        {
            if (_background != null && texture != null)
                _background.style.backgroundImage = new StyleBackground(texture);
        }

        public void BindStart(Action callback)
        {
            BindButton(_startButton, callback);
        }

        public void BindJoin(Action callback)
        {
            BindButton(_joinButton, callback);
        }

        public void BindExit(Action callback)
        {
            BindButton(_exitButton, callback);
        }

        public void BindSettings(Action callback)
        {
            BindButton(_settingsButton, callback);
        }

        public void SetOnlineText(string text)
        {
            if (_onlineLabel != null)
                _onlineLabel.text = string.IsNullOrWhiteSpace(text) ? "Online: --" : text;
        }

        public void SetNicknameText(string nickname)
        {
            if (_nicknameLabel != null)
                _nicknameLabel.text = $"Nickname: {nickname}";
        }

        public void SetNicknameEditorVisible(bool visible, string value = null)
        {
            if (_nicknameEditPanel != null)
                _nicknameEditPanel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (visible && _nicknameInput != null && value != null)
                _nicknameInput.value = value;
        }

        public void BindNicknameEdit(Action callback)
        {
            BindButton(_nicknameEditButton, callback);
        }

        public void BindNicknameSave(Action<string> callback)
        {
            if (_nicknameSaveButton == null)
                return;

            _nicknameSaveButton.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            _nicknameSaveButton.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayClick();
                callback?.Invoke(_nicknameInput?.value);
            });
        }

        public void BindNicknameCancel(Action callback)
        {
            BindButton(_nicknameCancelButton, callback);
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
    }
}
