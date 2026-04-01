using System;
using UnityEngine.UIElements;

namespace MimesisClone.UI.Views
{
    public class PreloaderView
    {
        private readonly Label _statusLabel;
        private readonly VisualElement _spinner;

        public PreloaderView(VisualElement root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            _statusLabel = Root.Q<Label>("status-label");
            _spinner = Root.Q<VisualElement>("spinner");
        }

        public VisualElement Root { get; }

        public void SetStatus(string text)
        {
            if (_statusLabel != null)
                _statusLabel.text = text;
        }

        public void SetSpinnerRotation(float degrees)
        {
            if (_spinner != null)
                _spinner.style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        }
    }
}
