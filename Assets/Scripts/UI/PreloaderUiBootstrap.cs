using MimesisClone.UI.Controllers;
using MimesisClone.UI.Views;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public class PreloaderUiBootstrap : MonoBehaviour
    {
        [SerializeField]
        private VisualTreeAsset _preloaderAsset;

        [SerializeField]
        private float _spinnerSpeed = 180f;

        private PreloaderUiController _controller;

        private void Awake()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.flexGrow = 1f;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);

            var preloaderRoot = _preloaderAsset.Instantiate();
            preloaderRoot.style.flexGrow = 1f;
            preloaderRoot.style.width = Length.Percent(100);
            preloaderRoot.style.height = Length.Percent(100);
            root.Add(preloaderRoot);

            var view = new PreloaderView(preloaderRoot);
            _controller = new PreloaderUiController(view, _spinnerSpeed);
        }

        private void Update()
        {
            _controller?.Tick(Time.deltaTime);
        }
    }
}
