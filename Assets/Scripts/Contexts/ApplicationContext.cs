using BehaviourInject;
using MimesisClone.Audio;
using MimesisClone.Networking;
using MimesisClone.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MimesisClone.Contexts
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CoroutineRunner))]
    [RequireComponent(typeof(FusionSession))]
    [RequireComponent(typeof(Injector))]
    [RequireComponent(typeof(MenuMusicController))]
    public class ApplicationContext : MonoBehaviour
    {
        public const string ContextName = "application";

        [SerializeField]
        private string _menuSceneName = "Menu";

        [SerializeField]
        private string _gameSceneName = "Game";

        private Context _context;
        private bool _ownsContext;
        private IGameSettingsService _settingsService;

        private void Awake()
        {
            if (Context.Exists(ContextName))
            {
                Destroy(gameObject);
                return;
            }

            DontDestroyOnLoad(gameObject);

            _context = Context.Create(ContextName);
            _ownsContext = true;

            var runner = GetComponent<CoroutineRunner>();
            var fusionSession = GetComponent<FusionSession>();
            var sceneLoader = new SceneLoader(runner, _menuSceneName, _gameSceneName);
            var roomConnector = new PhotonFusionRoomConnector(fusionSession);
            var settingsService = new GameSettingsService();
            var playerProfileService = new PlayerProfileService();
            _settingsService = settingsService;
            var menuMusicController = GetComponent<MenuMusicController>();
            if (menuMusicController != null)
                menuMusicController.Initialize(settingsService);
            var audioVolumeApplier = GetComponent<AudioChannelVolumeApplier>() ?? gameObject.AddComponent<AudioChannelVolumeApplier>();
            audioVolumeApplier.Initialize(settingsService);

            _context.RegisterDependencyAs<CoroutineRunner, ICoroutineRunner>(runner);
            _context.RegisterDependencyAs<FusionSession, IFusionSession>(fusionSession);
            _context.RegisterDependencyAs<SceneLoader, ISceneLoader>(sceneLoader);
            _context.RegisterDependencyAs<PhotonFusionRoomConnector, IRoomConnector>(roomConnector);
            _context.RegisterDependencyAs<GameSettingsService, IGameSettingsService>(settingsService);
            _context.RegisterDependencyAs<PlayerProfileService, IPlayerProfileService>(playerProfileService);

            SceneManager.sceneLoaded += OnSceneLoaded;
            InitializeAmbientAudioSystemsInLoadedScenes();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_ownsContext && _context != null)
                _context.Destroy();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            InitializeAmbientAudioSystemsInScene(scene);
        }

        private void InitializeAmbientAudioSystemsInLoadedScenes()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                InitializeAmbientAudioSystemsInScene(scene);
            }
        }

        private void InitializeAmbientAudioSystemsInScene(Scene scene)
        {
            if (_settingsService == null || !scene.IsValid() || !scene.isLoaded)
                return;

            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var root = roots[i];
                if (root == null)
                    continue;

                var ambientSystems = root.GetComponentsInChildren<AmbientAudioSystem>(true);
                for (var j = 0; j < ambientSystems.Length; j++)
                {
                    if (ambientSystems[j] != null)
                        ambientSystems[j].Initialize(_settingsService);
                }
            }
        }
    }
}
