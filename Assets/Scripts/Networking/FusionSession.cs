using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BehaviourInject;
using Fusion;
using Fusion.Addons.Physics;
using Fusion.Sockets;
using MimesisClone.Services;
using MimesisClone.Networking.Voice;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#if FUSION_WEAVER
using Photon.Voice.Fusion;
using Photon.Voice.Unity;
using PhotonRealtime = Photon.Realtime;
#endif

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class FusionSession : MonoBehaviour, IFusionSession, INetworkRunnerCallbacks
    {
        [SerializeField]
        private string _gameSceneName = "Game";

        [SerializeField]
        private string _defaultMapName = "Map1";

        private NetworkRunner _runner;
        private NetworkSceneManagerDefault _sceneManager;
        private ISpawnPointProvider _spawnProvider;
        private readonly List<PlayerRef> _pendingSpawns = new();
        private bool _mapLoaded;
        private string _currentMapName;
        private bool _isLoading;
        private bool _isQueueRetrying;
        private bool _cancelConnectionRetryRequested;
        private int _connectionRequestId;
        private bool _connectionFlowActive;
        private string _loadingStatusText = string.Empty;
        private Vector2 _cachedMove;
        private Vector2 _cachedLookDelta;
        private NetworkButtons _cachedButtons;
        private bool _cachedIsRunning;
        private int _cachedSelectedSlot = -1;
        private int _cachedSlotDelta;
        private bool _inputBlocked;
#if FUSION_WEAVER
        private Recorder _voiceRecorder;
        private FusionVoiceClient _fusionVoiceClient;
        private WebRtcAudioDsp _voiceWebRtcDsp;
        private bool _voiceRecordingActivated;
        private bool _voiceDeadOnlyRouting;
        private bool _voiceInterestRoutingDirty;
        private bool _lastAppliedNoiseSuppressionEnabled;
        private HostVoiceCaptureService _voiceCaptureService;
        private VoicePhraseSync _voicePhraseSync;
        private VoicePhraseLibrary _voicePhraseLibrary;
        private VoiceContextSampler _voiceContextSampler;

        private const byte VoiceGroupAlive = 0;
        private const byte VoiceGroupDead = 1;
#endif

        [Inject]
        public ISceneLoader SceneLoader;

        [Inject]
        public IGameSettingsService GameSettingsService;

        [Inject]
        public IPlayerProfileService PlayerProfileService;

        public NetworkRunner Runner => _runner;
        public bool IsRunning => _runner != null && _runner.IsRunning;
        public bool IsHost => _runner != null && (_runner.IsServer || _runner.IsSharedModeMasterClient);
        public bool IsLoading => _isLoading;
        public bool IsQueueRetrying => _isQueueRetrying;
        public string CurrentRoomCode { get; private set; }
        public string LoadingStatusText => _loadingStatusText;
        public event Action<bool> LoadingStateChanged;
        public event Action<string> LoadingStatusChanged;

#if FUSION_WEAVER
        public VoicePhraseLibrary VoicePhraseLibrary => _voicePhraseLibrary;
#else
        public VoicePhraseLibrary VoicePhraseLibrary => null;
#endif

        public void StartHost(string roomCode)
        {
            CurrentRoomCode = roomCode;
            _cancelConnectionRetryRequested = false;
            _connectionRequestId++;
            _connectionFlowActive = true;
            SetQueueRetrying(false);
            SetLoadingStatus("Connecting...");
            SetLoading(true);
            _ = StartSession(GameMode.Host, roomCode, true, _connectionRequestId);
        }

        public void StartClient(string roomCode)
        {
            CurrentRoomCode = roomCode;
            _cancelConnectionRetryRequested = false;
            _connectionRequestId++;
            _connectionFlowActive = true;
            SetQueueRetrying(false);
            SetLoadingStatus("Connecting...");
            SetLoading(true);
            _ = StartSession(GameMode.Client, roomCode, true, _connectionRequestId);
        }

        public void Shutdown()
        {
            if (_runner == null)
                return;

            _runner.Shutdown();
            _connectionFlowActive = false;
            SetQueueRetrying(false);
            SetLoadingStatus(string.Empty);
            SetLoading(false);
        }

        public void CancelConnectionRetry()
        {
            _cancelConnectionRetryRequested = true;
            _connectionFlowActive = false;
            SetQueueRetrying(false);
            SetLoadingStatus("Connection canceled.");

            if (_runner != null)
            {
                _runner.Shutdown();
            }
            else
            {
                SetLoading(false);
                SceneLoader?.LoadMenu();
            }
        }

        public void SetSpawnProvider(ISpawnPointProvider spawnProvider)
        {
            _spawnProvider = spawnProvider;
            FlushPendingSpawns();
        }

        public void SetInputBlocked(bool blocked)
        {
            _inputBlocked = blocked;
            if (!blocked)
                return;

            _cachedMove = Vector2.zero;
            _cachedLookDelta = Vector2.zero;
            _cachedButtons = default;
            _cachedIsRunning = false;
            _cachedSelectedSlot = -1;
            _cachedSlotDelta = 0;
        }

        public void SetLocalVoiceTransmissionEnabled(bool enabled)
        {
#if FUSION_WEAVER
            if (_voiceRecorder == null)
                return;

            _voiceRecorder.TransmitEnabled = enabled;
#endif
        }

        public void SetLocalVoiceSpectatorRouting(bool isSpectatorDeadOnly)
        {
#if FUSION_WEAVER
            if (_voiceDeadOnlyRouting == isSpectatorDeadOnly)
                return;

            _voiceDeadOnlyRouting = isSpectatorDeadOnly;
            _voiceInterestRoutingDirty = true;
            ApplyVoiceInterestRouting();
#endif
        }

        public string GetLocalPlayerNickname()
        {
            return PlayerProfileService?.Nickname ?? "Player";
        }

        private async Task StartSession(GameMode mode, string roomCode, bool loadMap, int requestId)
        {
            _mapLoaded = false;
            SetLoading(true);
            if (loadMap)
                _currentMapName = _defaultMapName;

            var sceneIndex = GetBuildIndexByName(_gameSceneName);
            if (sceneIndex < 0)
            {
                Debug.LogError($"[FusionSession] Scene '{_gameSceneName}' not found in build settings.");
                SetLoading(false);
                return;
            }

            int mapIndex = -1;
            if (loadMap)
            {
                mapIndex = GetBuildIndexByName(_defaultMapName);
                if (mapIndex < 0)
                {
                    Debug.LogError($"[FusionSession] Map '{_defaultMapName}' not found in build settings.");
                    SetLoading(false);
                    return;
                }
                _currentMapName = _defaultMapName;
            }

            var attempt = 0;
            while (IsRequestActive(requestId) && !_cancelConnectionRetryRequested)
            {
                attempt++;
                if (attempt > 1)
                    ResetRunner();
                EnsureRunner();
                SetQueueRetrying(false);
                SetLoadingStatus(attempt == 1
                    ? "Connecting..."
                    : $"Retrying connection (attempt {attempt})...");

                var args = new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = roomCode,
                    Scene = CreateSceneInfo(sceneIndex, mapIndex),
                    SceneManager = _sceneManager
                };

                var result = await _runner.StartGame(args);
                if (!IsRequestActive(requestId))
                    return;

                if (result.Ok)
                {
                    SetQueueRetrying(false);
                    SetLoadingStatus("Loading world...");
                    return;
                }

                if (result.ShutdownReason == ShutdownReason.MaxCcuReached)
                {
                    SetQueueRetrying(true);
                    const int retryDelaySeconds = 5;
                    for (var secondsLeft = retryDelaySeconds; secondsLeft > 0; secondsLeft--)
                    {
                        if (_cancelConnectionRetryRequested || !IsRequestActive(requestId))
                            break;

                        SetLoadingStatus($"Server is full. Waiting for a slot... Retry in {secondsLeft}s");
                        await Task.Delay(1000);
                    }

                    continue;
                }

                Debug.LogError($"[FusionSession] StartGame failed: {result.ShutdownReason}");
                _connectionFlowActive = false;
                SetQueueRetrying(false);
                SetLoadingStatus("Connection failed.");
                SetLoading(false);
                return;
            }
            _connectionFlowActive = false;
            SetQueueRetrying(false);
            SetLoading(false);
        }

        private async Task LoadMapAsync(string mapName)
        {
            var mapIndex = GetBuildIndexByName(mapName);
            if (mapIndex < 0)
            {
                Debug.LogError($"[FusionSession] Map '{mapName}' not found in build settings.");
                return;
            }

            _currentMapName = mapName;
            var existing = SceneManager.GetSceneByBuildIndex(mapIndex);
            if (!existing.isLoaded)
                await _runner.LoadScene(SceneRef.FromIndex(mapIndex), LoadSceneMode.Additive, LocalPhysicsMode.None, false);

            var mapScene = SceneManager.GetSceneByBuildIndex(mapIndex);
            if (mapScene.IsValid() && mapScene.isLoaded)
                SceneManager.SetActiveScene(mapScene);
        }

        private static NetworkSceneInfo CreateSceneInfo(int gameSceneIndex, int mapSceneIndex)
        {
            var info = new NetworkSceneInfo();
            info.AddSceneRef(SceneRef.FromIndex(gameSceneIndex), LoadSceneMode.Single);
            if (mapSceneIndex >= 0)
                info.AddSceneRef(SceneRef.FromIndex(mapSceneIndex), LoadSceneMode.Additive);
            return info;
        }

        private void EnsureRunner()
        {
            if (_runner != null)
                return;

            var runnerObject = new GameObject("NetworkRunner");
            _runner = runnerObject.AddComponent<NetworkRunner>();
            _sceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>();
            var runnerPhysics = runnerObject.AddComponent<RunnerSimulatePhysics3D>();
            runnerPhysics.ClientPhysicsSimulation = ClientPhysicsSimulation.SimulateAlways;

            // Register this session on the runner's GO so any NetworkBehaviour can
            // locate us via Runner.GetComponent<FusionSessionBridge>().Session
            var bridge = runnerObject.AddComponent<FusionSessionBridge>();
            bridge.Session = this;
#if FUSION_WEAVER
            ConfigureVoice(runnerObject);
#endif
            _runner.ProvideInput = true;
            _runner.AddCallbacks(this);
#if FUSION_WEAVER
            var voiceClient = runnerObject.GetComponent<FusionVoiceClient>();
            if (voiceClient != null)
                _runner.AddCallbacks(voiceClient);
#endif
        }

        private void ResetRunner()
        {
            if (_runner == null)
                return;

            var runnerObject = _runner.gameObject;
            _runner = null;
            _sceneManager = null;
#if FUSION_WEAVER
            _voiceRecorder = null;
            _fusionVoiceClient = null;
            _voiceWebRtcDsp = null;
            _voiceCaptureService = null;
            _voicePhraseSync = null;
            _voicePhraseLibrary = null;
            _voiceContextSampler = null;
            _voiceRecordingActivated = false;
            _voiceDeadOnlyRouting = false;
            _lastAppliedNoiseSuppressionEnabled = false;
#endif
            if (runnerObject != null)
                Destroy(runnerObject);
        }

#if FUSION_WEAVER
        private void ConfigureVoice(GameObject runnerObject)
        {
            if (runnerObject == null)
                return;

            var voiceClient = runnerObject.GetComponent<FusionVoiceClient>() ?? runnerObject.AddComponent<FusionVoiceClient>();
            voiceClient.AutoConnectAndJoin = true;
            voiceClient.UseFusionAppSettings = true;
            voiceClient.UseFusionAuthValues = true;
            _fusionVoiceClient = voiceClient;

            var recorderObject = runnerObject.transform.Find("VoiceRecorder");
            if (recorderObject == null)
            {
                var go = new GameObject("VoiceRecorder");
                go.transform.SetParent(runnerObject.transform, false);
                recorderObject = go.transform;
            }

            var recorder = recorderObject.GetComponent<Recorder>() ?? recorderObject.gameObject.AddComponent<Recorder>();
            recorder.TransmitEnabled = true;
            recorder.RecordWhenJoined = false;
            recorder.RecordingEnabled = false;
            recorder.StopRecordingWhenPaused = false;
            recorder.SourceType = Recorder.InputSourceType.Microphone;
            recorder.MicrophoneType = Recorder.MicType.Unity;
            recorder.SamplingRate = POpusCodec.Enums.SamplingRate.Sampling48000;
            ApplyConfiguredMicrophoneDevice(recorder);

            voiceClient.PrimaryRecorder = recorder;
            _voiceRecorder = recorder;
            _voiceWebRtcDsp = recorderObject.GetComponent<WebRtcAudioDsp>() ?? recorderObject.gameObject.AddComponent<WebRtcAudioDsp>();
            ApplyConfiguredVoiceProcessing(_voiceWebRtcDsp, true);
            _voiceRecordingActivated = false;
            _voiceDeadOnlyRouting = false;
            LogVoiceDevice(recorder);

            // Initialize voice mimicry services
            _voicePhraseLibrary = new VoicePhraseLibrary();
            _voiceContextSampler = new VoiceContextSampler();

            _voiceCaptureService = runnerObject.GetComponent<HostVoiceCaptureService>()
                                  ?? runnerObject.AddComponent<HostVoiceCaptureService>();

            _voicePhraseSync = runnerObject.GetComponent<VoicePhraseSync>()
                              ?? runnerObject.AddComponent<VoicePhraseSync>();

            // Attach the PhotonVoiceCreated bridge on the Recorder's GameObject
            // so we can intercept the host's local voice for self-capture
            if (recorderObject != null)
            {
                var bridge = recorderObject.GetComponent<HostVoiceCreatedBridge>()
                             ?? recorderObject.gameObject.AddComponent<HostVoiceCreatedBridge>();
                bridge.Configure(_voiceCaptureService);
            }

            Debug.Log("[VoiceCapture] Voice mimicry services created");
        }

        private void TryActivateVoiceRecording()
        {
            if (_voiceRecordingActivated || _voiceRecorder == null || _runner == null || !_runner.IsRunning)
                return;

            var localPlayer = _runner.LocalPlayer;
            if (localPlayer == PlayerRef.None)
                return;

            var localObject = _runner.GetPlayerObject(localPlayer);
            if (localObject == null)
                return;

            _voiceRecorder.RecordingEnabled = true;
            _voiceRecordingActivated = true;
            Debug.Log($"[VoiceCapture] Voice recording activated for local player {localPlayer}");
            _voiceInterestRoutingDirty = true;
            ApplyVoiceInterestRouting();

            if (_voiceCaptureService != null)
            {
                var allPlayers = FindActiveNetworkPlayers();
                _voiceCaptureService.Initialize(_runner, _voiceContextSampler, allPlayers);

                _voiceCaptureService.BeginHostSelfCapture(localPlayer, _voiceRecorder);
                Debug.Log($"[VoiceCapture] Local self-capture started for player {localPlayer}");
            }

            // Every peer captures its own local recorder and syncs phrases through the host.
            IVoiceCapture captureForSync = _voiceCaptureService;
            _voicePhraseSync?.Configure(_voicePhraseLibrary, _runner, captureForSync);
        }

        private static void LogVoiceDevice(Recorder recorder)
        {
            if (recorder == null)
                return;

            var selected = recorder.MicrophoneDevice;
            var selectedName = selected.Name;
            var available = Microphone.devices;
            var availableNames = available != null && available.Length > 0 ? string.Join(", ", available) : "<none>";

            Debug.Log($"[Voice] Recorder configured. SourceType={recorder.SourceType}, MicType={recorder.MicrophoneType}, SelectedDevice='{selectedName}', UnityDevices=[{availableNames}]");
        }

        private void ApplyConfiguredMicrophoneDevice(Recorder recorder)
        {
            if (recorder == null)
                return;

            var selectedName = GameSettingsService?.GetSelectedMicrophoneDevice();
            if (string.IsNullOrWhiteSpace(selectedName) || string.Equals(selectedName, "Default", StringComparison.Ordinal))
            {
                recorder.MicrophoneDevice = Photon.Voice.DeviceInfo.Default;
                return;
            }

            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                recorder.MicrophoneDevice = Photon.Voice.DeviceInfo.Default;
                return;
            }

            for (int i = 0; i < devices.Length; i++)
            {
                if (!string.Equals(devices[i], selectedName, StringComparison.Ordinal))
                    continue;

                recorder.MicrophoneDevice = new Photon.Voice.DeviceInfo(selectedName);
                return;
            }

            recorder.MicrophoneDevice = Photon.Voice.DeviceInfo.Default;
        }

        private void ApplyConfiguredVoiceProcessing(WebRtcAudioDsp dsp, bool force)
        {
            if (dsp == null)
                return;

            var noiseSuppressionEnabled = GameSettingsService?.GetVoiceNoiseSuppressionEnabled() ?? true;
            if (!force && _lastAppliedNoiseSuppressionEnabled == noiseSuppressionEnabled)
                return;

            dsp.enabled = true;
            dsp.AEC = false;
            dsp.AecHighPass = false;
            dsp.AGC = true;
            dsp.AgcCompressionGain = 8;
            dsp.AgcTargetLevel = 8;
            dsp.VAD = false;
            dsp.HighPass = true;
            dsp.Bypass = false;
            dsp.NoiseSuppression = noiseSuppressionEnabled;
            _lastAppliedNoiseSuppressionEnabled = noiseSuppressionEnabled;
        }

        private void ApplyVoiceInterestRouting()
        {
            if (_voiceRecorder == null)
                return;

            var speakGroup = _voiceDeadOnlyRouting ? VoiceGroupDead : VoiceGroupAlive;
            _voiceRecorder.InterestGroup = speakGroup;

            var client = _fusionVoiceClient != null ? _fusionVoiceClient.Client : null;
            if (client == null)
                return;

            if (!client.InRoom ||
                client.State != PhotonRealtime.ClientState.Joined ||
                client.Server != PhotonRealtime.ServerConnection.GameServer)
            {
                _voiceInterestRoutingDirty = true;
                return;
            }

            var listenGroups = _voiceDeadOnlyRouting
                ? new byte[] { VoiceGroupAlive, VoiceGroupDead }
                : new byte[] { VoiceGroupAlive };

            client.OpChangeGroups(new byte[0], listenGroups);
            _voiceInterestRoutingDirty = false;
        }
#endif

        private static int GetBuildIndexByName(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                var path = SceneUtility.GetScenePathByBuildIndex(i);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (string.Equals(name, sceneName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private void FlushPendingSpawns()
        {
            if (_spawnProvider == null || !_runner || !_runner.IsServer || !_mapLoaded)
                return;

            for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
            {
                var player = _pendingSpawns[i];
                SpawnPlayer(player);
#if FUSION_WEAVER
                // Late-join: send all recorded phrases to this player
                _voicePhraseSync?.SendExistingPhrasesToPlayer(player);
#endif
                _pendingSpawns.RemoveAt(i);
            }
        }

        private void SpawnPlayer(PlayerRef player)
        {
            if (_runner == null || !_runner.IsServer)
                return;

            var spawnTransform = _spawnProvider != null ? _spawnProvider.GetSpawnPoint(player) : transform;
            var position = spawnTransform != null ? spawnTransform.position : Vector3.zero;
            var rotation = spawnTransform != null ? spawnTransform.rotation : Quaternion.identity;

            var prefab = Resources.Load<NetworkObject>("Network/Player");
            if (prefab == null)
            {
                Debug.LogError("[FusionSession] Player prefab not found at Resources/Network/Player.");
                return;
            }

            var spawned = _runner.Spawn(prefab, position, rotation, player);
            if (spawned != null)
            {
                _runner.SetPlayerObject(player, spawned);
                if (!spawned.gameObject.activeSelf)
                    spawned.gameObject.SetActive(true);
            }
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return;

            if (_spawnProvider == null || !_mapLoaded)
            {
                _pendingSpawns.Add(player);
#if FUSION_WEAVER
                TryActivateVoiceRecording();
#endif
                return;
            }

            SpawnPlayer(player);
#if FUSION_WEAVER
            TryActivateVoiceRecording();
            // Late-join: send all recorded phrases to the new player
            _voicePhraseSync?.SendExistingPhrasesToPlayer(player);
#endif
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer)
                return;

#if FUSION_WEAVER
            _voiceCaptureService?.StopCapture(player);
#endif

            var playerObj = runner.GetPlayerObject(player);
            if (playerObj != null)
                runner.Despawn(playerObj);
        }

#if FUSION_WEAVER
        private void TryStartVoiceCapture(NetworkRunner runner, PlayerRef player)
        {
            if (_voiceCaptureService == null || !runner.IsServer)
                return;

            // Skip the local player (host) — host self-capture uses Recorder path
            if (player == runner.LocalPlayer)
                return;

            // Update player list for the capture service
            var allPlayers = FindActiveNetworkPlayers();
            _voiceCaptureService.UpdatePlayerList(allPlayers);

            var playerObject = runner.GetPlayerObject(player);
            if (playerObject != null)
            {
                _voiceCaptureService.BeginCaptureDeferred(player, playerObject);
            }
            else
            {
                Debug.LogWarning($"[FusionSession] Cannot start voice capture: player object not found for {player}");
            }
        }

        private List<NetworkPlayer> FindActiveNetworkPlayers()
        {
            var result = new List<NetworkPlayer>();
            if (_runner == null)
                return result;

            foreach (var playerRef in _runner.ActivePlayers)
            {
                var obj = _runner.GetPlayerObject(playerRef);
                if (obj == null) continue;
                var np = obj.GetComponent<NetworkPlayer>();
                if (np != null)
                    result.Add(np);
            }
            return result;
        }
#endif

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            var data = new PlayerInputData
            {
                Move = _cachedMove,
                Look = _cachedLookDelta,
                Buttons = _cachedButtons,
                IsRunning = _cachedIsRunning,
                SelectedSlot = _cachedSelectedSlot,
                SlotDelta = _cachedSlotDelta
            };

            _cachedLookDelta = Vector2.zero;
            _cachedButtons = default;
            _cachedIsRunning = false;
            _cachedSelectedSlot = -1;
            _cachedSlotDelta = 0;

            input.Set(data);
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input)
        {
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            _mapLoaded = false;
            _currentMapName = null;
#if FUSION_WEAVER
            if (_voiceRecorder != null)
                _voiceRecorder.RecordingEnabled = false;
            _voiceRecordingActivated = false;
#endif

            if (_connectionFlowActive)
                return;

            SetQueueRetrying(false);
            SetLoadingStatus(string.Empty);
            SetLoading(false);
            SceneLoader?.LoadMenu();
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
        }

        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
        }

        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message)
        {
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
        }

        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data)
        {
        }

        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
        {
        }

        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ArraySegment<byte> data)
        {
        }

        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data)
        {
#if FUSION_WEAVER
            _voicePhraseSync?.HandleReliableDataReceived(player, key, data);
#endif
        }

        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress)
        {
        }

        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }

        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player)
        {
        }

        public void OnSceneLoadStart(NetworkRunner runner)
        {
            _mapLoaded = false;
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
            if (string.IsNullOrEmpty(_currentMapName))
                return;

            var mapIndex = GetBuildIndexByName(_currentMapName);
            if (mapIndex < 0)
                return;

            var mapScene = SceneManager.GetSceneByBuildIndex(mapIndex);
            if (mapScene.IsValid() && mapScene.isLoaded)
                SceneManager.SetActiveScene(mapScene);

            if (mapScene.IsValid() && mapScene.isLoaded)
            {
                _mapLoaded = true;
                if (runner.IsServer)
                    FlushPendingSpawns();
            }
        }

        private void Update()
        {
            CaptureLocalInput();
#if FUSION_WEAVER
            TryActivateVoiceRecording();
            if (_voiceInterestRoutingDirty)
                ApplyVoiceInterestRouting();
            ApplyConfiguredVoiceProcessing(_voiceWebRtcDsp, false);
#endif

            if (!_isLoading || _runner == null || !_runner.IsRunning)
                return;

            if (_runner.LocalPlayer != PlayerRef.None && _mapLoaded)
            {
                var playerObj = _runner.GetPlayerObject(_runner.LocalPlayer);
                if (playerObj != null)
                {
                    _connectionFlowActive = false;
                    SetQueueRetrying(false);
                    SetLoadingStatus(string.Empty);
                    SetLoading(false);
                }
            }
        }

        private void SetLoading(bool isLoading)
        {
            if (_isLoading == isLoading)
                return;

            _isLoading = isLoading;
            LoadingStateChanged?.Invoke(isLoading);
        }

        private void SetQueueRetrying(bool isRetrying)
        {
            _isQueueRetrying = isRetrying;
        }

        private void SetLoadingStatus(string text)
        {
            text ??= string.Empty;
            if (string.Equals(_loadingStatusText, text, StringComparison.Ordinal))
                return;

            _loadingStatusText = text;
            LoadingStatusChanged?.Invoke(_loadingStatusText);
        }

        private bool IsRequestActive(int requestId)
        {
            return _connectionRequestId == requestId;
        }

        private void CaptureLocalInput()
        {
            if (_runner == null || !_runner.IsRunning || !_runner.ProvideInput)
                return;

            if (_inputBlocked)
            {
                _cachedMove = Vector2.zero;
                _cachedLookDelta = Vector2.zero;
                _cachedButtons = default;
                _cachedIsRunning = false;
                _cachedSelectedSlot = -1;
                _cachedSlotDelta = 0;
                return;
            }

            var move = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) move.y += 1f;
                if (Keyboard.current.sKey.isPressed) move.y -= 1f;
                if (Keyboard.current.dKey.isPressed) move.x += 1f;
                if (Keyboard.current.aKey.isPressed) move.x -= 1f;
            }

            if (move.sqrMagnitude > 1f)
                move.Normalize();

            _cachedMove = move;
            var wantsRun = false;
            if (Keyboard.current != null)
            {
                var runModifierPressed = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
                wantsRun = runModifierPressed && Keyboard.current.wKey.isPressed && !Keyboard.current.sKey.isPressed;
            }
            _cachedIsRunning = wantsRun;

            if (Mouse.current != null)
            {
                    var sensitivity = GameSettingsService?.GetMouseSensitivity() ?? 1f;
                    _cachedLookDelta += Mouse.current.delta.ReadValue() * Mathf.Clamp(sensitivity, 0.1f, 3f);
                var scroll = Mouse.current.scroll.ReadValue().y;
                if (scroll > 0.01f)
                    _cachedSlotDelta -= 1;
                else if (scroll < -0.01f)
                    _cachedSlotDelta += 1;

                if (Mouse.current.leftButton.wasPressedThisFrame)
                    _cachedButtons.Set((int)PlayerActionButtons.UseItemAction, true);
            }

            if (Keyboard.current == null)
                return;

            if (Keyboard.current.eKey.wasPressedThisFrame)
                _cachedButtons.Set((int)PlayerActionButtons.Pickup, true);

            if (Keyboard.current.gKey.wasPressedThisFrame)
                _cachedButtons.Set((int)PlayerActionButtons.Drop, true);

            if (Keyboard.current.qKey.wasPressedThisFrame)
                _cachedButtons.Set((int)PlayerActionButtons.SpectatePrevious, true);

            if (Keyboard.current.tabKey.wasPressedThisFrame)
                _cachedButtons.Set((int)PlayerActionButtons.SpectateNext, true);

            if (Keyboard.current.digit1Key.wasPressedThisFrame) _cachedSelectedSlot = 0;
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) _cachedSelectedSlot = 1;
            else if (Keyboard.current.digit3Key.wasPressedThisFrame) _cachedSelectedSlot = 2;
            else if (Keyboard.current.digit4Key.wasPressedThisFrame) _cachedSelectedSlot = 3;
        }

    }
}
