using System;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class JoinRoomView : IScreen
    {
        public const string ScreenId = "join";

        private readonly TextField _codeField;
        private readonly Button _confirmButton;
        private readonly Button _backButton;
        private readonly UiAudioSystem _audio;

        public JoinRoomView(VisualElement root, UiAudioSystem audio = null)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _audio = audio;
            _codeField = Root.Q<TextField>("room-code-field");
            _confirmButton = Root.Q<Button>("join-confirm-button");
            _backButton = Root.Q<Button>("join-back-button");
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

        public void BindJoin(Action<string> callback)
        {
            if (_confirmButton == null)
                return;

            _confirmButton.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            _confirmButton.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayConfirm();
                callback?.Invoke(_codeField != null ? _codeField.value : string.Empty);
            });
        }

        public void BindBack(Action callback)
        {
            if (_backButton == null)
                return;

            _backButton.RegisterCallback<PointerEnterEvent>(_ => _audio?.PlayHover());
            _backButton.RegisterCallback<ClickEvent>(_ =>
            {
                _audio?.PlayClick();
                callback?.Invoke();
            });
        }
    }
}
