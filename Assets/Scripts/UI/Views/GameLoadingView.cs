using System;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class GameLoadingView
    {
        private readonly Label _titleLabel;
        private readonly Label _statusLabel;
        private readonly Button _cancelButton;
        private readonly VisualElement _spinner;
        private readonly VisualElement _container;

        public GameLoadingView(VisualElement root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));

            _container = root;
            Root = root.Q<VisualElement>(className: "game-loading-root") ?? root;
            _titleLabel = Root.Q<Label>(className: "game-loading-title");
            _statusLabel = Root.Q<Label>(className: "game-loading-status");
            _spinner = Root.Q<VisualElement>(className: "game-loading-spinner");
            _cancelButton = Root.Q<Button>(className: "game-loading-cancel");

            Root.style.display = DisplayStyle.None;
            Root.pickingMode = PickingMode.Ignore;
            _container.pickingMode = PickingMode.Ignore;
            SetCancelVisible(false);
        }

        public VisualElement Root { get; }
        public bool IsVisible => Root.style.display == DisplayStyle.Flex;

        public void Show()
        {
            Root.style.display = DisplayStyle.Flex;
            Root.pickingMode = PickingMode.Position;
            _container.pickingMode = PickingMode.Position;
        }

        public void Hide()
        {
            Root.style.display = DisplayStyle.None;
            Root.pickingMode = PickingMode.Ignore;
            _container.pickingMode = PickingMode.Ignore;
        }

        public void SetTitle(string text)
        {
            if (_titleLabel != null)
                _titleLabel.text = text;
        }

        public void SetSpinnerRotation(float degrees)
        {
            if (_spinner != null)
                _spinner.style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        }

        public void SetStatus(string text)
        {
            if (_statusLabel != null)
                _statusLabel.text = text ?? string.Empty;
        }

        public void BindCancel(Action onCancel)
        {
            if (_cancelButton == null)
                return;

            _cancelButton.clicked -= onCancel;
            _cancelButton.clicked += onCancel;
        }

        public void SetCancelVisible(bool visible)
        {
            if (_cancelButton == null)
                return;

            _cancelButton.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
