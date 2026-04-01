using BehaviourInject;
using MimesisClone.Networking;
using MimesisClone.Services;
using MimesisClone.UI.Controllers;
using MimesisClone.UI.Views;
using UnityEngine;
using UnityEngine.UIElements;

namespace MimesisClone.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    [RequireComponent(typeof(UiAudioSystem))]
    public class MenuUiBootstrap : MonoBehaviour
    {
        [SerializeField]
        private VisualTreeAsset _menuScreenAsset;

        [SerializeField]
        private VisualTreeAsset _joinScreenAsset;

        [SerializeField]
        private VisualTreeAsset _loadingAsset;

        [SerializeField]
        private VisualTreeAsset _settingsScreenAsset;

        [SerializeField]
        private StyleSheet _loadingStyle;

        [Inject]
        public IRoomConnector RoomConnector;

        [Inject]
        public IFusionSession FusionSession;

        [Inject]
        public IGameSettingsService GameSettingsService;

        [Inject]
        public IPlayerProfileService PlayerProfileService;

        [SerializeField]
        private float _spinnerSpeed = 180f;

        private GameLoadingView _loadingView;
        private GameLoadingController _loadingController;
        private UiAudioSystem _uiAudio;
        private MenuScreenView _menuView;
        private IOnlineStatsProvider _onlineStatsProvider;

#if UNITY_EDITOR
        [SerializeField]
        private bool _autoStartHostInEditor;
#endif

        private void Awake()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _uiAudio = GetComponent<UiAudioSystem>();
            root.Clear();
            root.style.flexGrow = 1f;
            root.style.width = Length.Percent(100);
            root.style.height = Length.Percent(100);

            var menuRoot = _menuScreenAsset.Instantiate();
            menuRoot.style.flexGrow = 1f;
            menuRoot.style.width = Length.Percent(100);
            menuRoot.style.height = Length.Percent(100);

            var joinRoot = _joinScreenAsset.Instantiate();
            joinRoot.style.flexGrow = 1f;
            joinRoot.style.width = Length.Percent(100);
            joinRoot.style.height = Length.Percent(100);

            if (_settingsScreenAsset == null)
                _settingsScreenAsset = Resources.Load<VisualTreeAsset>("UI/UXML/SettingsScreen");

            var settingsRoot = _settingsScreenAsset != null
                ? _settingsScreenAsset.Instantiate()
                : new VisualElement();
            settingsRoot.style.flexGrow = 1f;
            settingsRoot.style.width = Length.Percent(100);
            settingsRoot.style.height = Length.Percent(100);
            root.Add(menuRoot);
            root.Add(joinRoot);
            root.Add(settingsRoot);

            var screenManager = new ScreenManager();
            _menuView = new MenuScreenView(menuRoot, _uiAudio);
            var joinView = new JoinRoomView(joinRoot, _uiAudio);
            var settingsView = new SettingsScreenView(settingsRoot, _uiAudio);

            screenManager.AddScreen(_menuView);
            screenManager.AddScreen(joinView);
            screenManager.AddScreen(settingsView);

            var menuController = new MenuScreenController(screenManager, _menuView)
            {
                RoomConnector = RoomConnector,
                PlayerProfileService = PlayerProfileService
            };
            menuController.Bind();

            var joinController = new JoinRoomController(screenManager, joinView, _uiAudio)
            {
                RoomConnector = RoomConnector
            };
            joinController.Bind();

            var settingsController = new SettingsScreenController(screenManager, settingsView)
            {
                SettingsService = GameSettingsService
            };
            settingsController.Bind();

            // Background is now driven by UXML & USS, no runtime generation needed

            screenManager.Show(MenuScreenView.ScreenId);
            InitializeOnlineStats();

#if UNITY_EDITOR
            if (_autoStartHostInEditor)
                RoomConnector?.HostRoom();
#endif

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

            _loadingView = new GameLoadingView(loadingRoot);
        }

        private void Start()
        {
            if (_loadingView != null)
                _loadingController = new GameLoadingController(FusionSession, _loadingView, _spinnerSpeed);
        }

        private void Update()
        {
            _loadingController?.Tick(Time.deltaTime);
            _onlineStatsProvider?.Tick();
        }

        private void OnDestroy()
        {
            _loadingController?.Dispose();

            if (_onlineStatsProvider != null)
            {
                _onlineStatsProvider.StatusChanged -= OnOnlineStatusChanged;
                _onlineStatsProvider.Dispose();
                _onlineStatsProvider = null;
            }
        }

        private void InitializeOnlineStats()
        {
            _onlineStatsProvider = new PhotonOnlineStatsProvider();
            _onlineStatsProvider.StatusChanged += OnOnlineStatusChanged;
            _menuView?.SetOnlineText(_onlineStatsProvider.CurrentStatus);
            _onlineStatsProvider.Start();
        }

        private void OnOnlineStatusChanged(string status)
        {
            _menuView?.SetOnlineText(status);
        }

        private static class MenuBackgroundGenerator
        {
            public static Texture2D Generate()
            {
                const int width = 512;
                const int height = 512;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);

                var colorA = new Color(0.06f, 0.08f, 0.11f);
                var colorB = new Color(0.12f, 0.03f, 0.02f);

                for (int y = 0; y < height; y++)
                {
                    float t = y / (float)(height - 1);
                    for (int x = 0; x < width; x++)
                    {
                        float noise = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.08f;
                        var baseColor = Color.Lerp(colorA, colorB, t);
                        var finalColor = baseColor + new Color(noise, noise * 0.5f, noise * 0.25f, 0f);
                        texture.SetPixel(x, y, finalColor);
                    }
                }

                texture.Apply();
                return texture;
            }
        }
    }
}
