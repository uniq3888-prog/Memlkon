using MimesisClone.UI.Controllers;
using MimesisClone.UI.Views;
using BehaviourInject;
using MimesisClone.Networking;
using MimesisClone.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    [RequireComponent(typeof(UiAudioSystem))]
    public class GameUiBootstrap : MonoBehaviour
    {
        [SerializeField]
        private VisualTreeAsset _pauseMenuAsset;

        [SerializeField]
        private StyleSheet _pauseMenuStyle;

        [SerializeField]
        private VisualTreeAsset _settingsScreenAsset;

        [SerializeField]
        private VisualTreeAsset _loadingAsset;

        [SerializeField]
        private StyleSheet _loadingStyle;

        [SerializeField]
        private VisualTreeAsset _inventoryHudAsset;

        [SerializeField]
        private StyleSheet _inventoryHudStyle;

        [Inject]
        public IRoomConnector RoomConnector;

        [Inject]
        public IFusionSession FusionSession;

        [Inject]
        public IGameSettingsService GameSettingsService;

        [SerializeField]
        private float _spinnerSpeed = 180f;

        private PauseMenuController _pauseMenuController;
        private InventoryHudController _inventoryHudController;
        private GameLoadingView _loadingView;
        private GameLoadingController _loadingController;
        private PauseMenuView _pauseMenuView;
        private InventoryHudView _inventoryHudView;
        private SettingsScreenView _settingsView;
        private UiAudioSystem _uiAudio;
        private ScreenManager _screenManager;
        private VisualElement _pauseRoot;
        private VisualElement _settingsRoot;

        private void Awake()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _uiAudio = GetComponent<UiAudioSystem>();
            root.Clear();
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.flexGrow = 1f;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);

            _pauseRoot = _pauseMenuAsset.Instantiate();
            _pauseRoot.style.flexGrow = 1f;
            _pauseRoot.style.width = Length.Percent(100);
            _pauseRoot.style.height = Length.Percent(100);
            if (_pauseMenuStyle != null && !_pauseRoot.styleSheets.Contains(_pauseMenuStyle))
                _pauseRoot.styleSheets.Add(_pauseMenuStyle);
            root.Add(_pauseRoot);

            _pauseMenuView = new PauseMenuView(_pauseRoot, _uiAudio);

            if (_settingsScreenAsset == null)
                _settingsScreenAsset = Resources.Load<VisualTreeAsset>("UI/UXML/SettingsScreen");

            if (_settingsScreenAsset != null)
            {
                _settingsRoot = _settingsScreenAsset.Instantiate();
                _settingsRoot.style.position = Position.Absolute;
                _settingsRoot.style.left = 0;
                _settingsRoot.style.right = 0;
                _settingsRoot.style.top = 0;
                _settingsRoot.style.bottom = 0;
                _settingsRoot.style.flexGrow = 1f;
                _settingsRoot.style.width = Length.Percent(100);
                _settingsRoot.style.height = Length.Percent(100);
                root.Add(_settingsRoot);
                _settingsView = new SettingsScreenView(_settingsRoot, _uiAudio);
            }

            if (_inventoryHudAsset != null)
            {
                var hudRoot = _inventoryHudAsset.Instantiate();
                hudRoot.style.position = Position.Absolute;
                hudRoot.style.left = 0;
                hudRoot.style.right = 0;
                hudRoot.style.top = 0;
                hudRoot.style.bottom = 0;
                hudRoot.style.flexGrow = 1f;
                hudRoot.style.width = Length.Percent(100);
                hudRoot.style.height = Length.Percent(100);
                if (_inventoryHudStyle != null && !hudRoot.styleSheets.Contains(_inventoryHudStyle))
                    hudRoot.styleSheets.Add(_inventoryHudStyle);
                root.Add(hudRoot);

                _inventoryHudView = new InventoryHudView(hudRoot, _uiAudio);
            }

            if (_loadingAsset == null)
                return;

            var loadingRoot = _loadingAsset.Instantiate();
            loadingRoot.style.position = Position.Absolute;
            loadingRoot.style.left = 0;
            loadingRoot.style.right = 0;
            loadingRoot.style.top = 0;
            loadingRoot.style.bottom = 0;
            loadingRoot.style.flexGrow = 1f;
            loadingRoot.style.width = Length.Percent(100);
            loadingRoot.style.height = Length.Percent(100);
            if (_loadingStyle != null && !loadingRoot.styleSheets.Contains(_loadingStyle))
                loadingRoot.styleSheets.Add(_loadingStyle);
            root.Add(loadingRoot);

            _pauseRoot.BringToFront();

            _loadingView = new GameLoadingView(loadingRoot);
        }

        private void Start()
        {
            _screenManager = new ScreenManager();
            _screenManager.AddScreen(_pauseMenuView);

            SettingsScreenController settingsController = null;
            if (_settingsView != null)
            {
                _screenManager.AddScreen(_settingsView);
                settingsController = new SettingsScreenController(_screenManager, _settingsView, PauseMenuView.ScreenId)
                {
                    SettingsService = GameSettingsService
                };
                settingsController.Bind();
            }

            _pauseMenuController = new PauseMenuController(
                RoomConnector,
                FusionSession,
                _screenManager,
                _pauseMenuView,
                _uiAudio,
                openSettingsAction: () =>
                {
                    settingsController?.Refresh();
                    _settingsView?.Root.BringToFront();
                    _screenManager.Show(SettingsScreenView.ScreenId);
                });

            if (_inventoryHudView != null)
                _inventoryHudController = new InventoryHudController(FusionSession, _inventoryHudView);

            if (_loadingView != null)
                _loadingController = new GameLoadingController(FusionSession, _loadingView, _spinnerSpeed);
        }

        private void Update()
        {
            _pauseMenuController?.Tick();
            _loadingController?.Tick(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (_inventoryHudView != null)
                _inventoryHudView.SetRootVisible(_pauseMenuController == null || !_pauseMenuController.IsVisible);

            _inventoryHudController?.LateTick();
        }

        private void OnDestroy()
        {
            _loadingController?.Dispose();
        }
    }
}
