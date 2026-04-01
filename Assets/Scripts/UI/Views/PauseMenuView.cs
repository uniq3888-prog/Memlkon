using System;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class PauseMenuView : IScreen
    {
        public const string ScreenId = "pause";

        private readonly Label _roomCodeLabel;
        private readonly Button _resumeButton;
        private readonly Button _settingsButton;
        private readonly Button _exitToMenuButton;
        private readonly Button _copyCodeButton;
        private readonly UiAudioSystem _audio;

        public PauseMenuView(VisualElement root, UiAudioSystem audio = null)
        {
            Root = root;
            _audio = audio;
            _roomCodeLabel = Root.Q<Label>("room-code-label");
            _resumeButton = Root.Q<Button>("resume-button");
            _settingsButton = Root.Q<Button>("settings-button");
            _exitToMenuButton = Root.Q<Button>("exit-to-menu-button");
            _copyCodeButton = Root.Q<Button>("copy-room-code-button");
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

        public void SetRoomCode(string code)
        {
            if (_roomCodeLabel == null)
                return;

            _roomCodeLabel.text = string.IsNullOrWhiteSpace(code) ? string.Empty : $"Room Code: {code}";
        }

        public void BindResume(Action callback)
        {
            BindButton(_resumeButton, callback);
        }

        public void BindCopyCode(Action callback)
        {
            BindButton(_copyCodeButton, callback);
        }

        public void BindSettings(Action callback)
        {
            BindButton(_settingsButton, callback);
        }

        public void BindExitToMenu(Action callback)
        {
            BindButton(_exitToMenuButton, callback);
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
