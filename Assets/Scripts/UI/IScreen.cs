using UnityEngine.UIElements;

namespace MimesisClone.UI
{
    public interface IScreen
    {
        string Id { get; }
        VisualElement Root { get; }
        void Show();
        void Hide();
    }
}
