using System;
using Photon.Realtime;
using UnityEngine;
using FusionRealtime = Fusion.Photon.Realtime;

namespace MimesisClone.Services
{
    public sealed class PhotonOnlineStatsProvider : IOnlineStatsProvider, IConnectionCallbacks, ILobbyCallbacks
    {
        private readonly LoadBalancingClient _client;
        private readonly float _reconnectDelaySeconds;
        private bool _started;
        private float _nextReconnectAt;
        private int _currentOnlineCount = -1;
        private string _currentStatus = "Online: --";

        public PhotonOnlineStatsProvider(float reconnectDelaySeconds = 5f)
        {
            _reconnectDelaySeconds = Mathf.Max(1f, reconnectDelaySeconds);
            _client = new LoadBalancingClient();
            _client.AddCallbackTarget(this);
        }

        public event Action<int> OnlineCountChanged;
        public event Action<string> StatusChanged;

        public int CurrentOnlineCount => _currentOnlineCount;
        public string CurrentStatus => _currentStatus;

        public void Start()
        {
            if (_started)
                return;

            _started = true;
            TryConnect();
        }

        public void Tick()
        {
            if (!_started)
                return;

            _client.Service();
            RefreshStatsFromClient();

            if (_client.State == ClientState.Disconnected && Time.unscaledTime >= _nextReconnectAt)
                TryConnect();
        }

        public void Dispose()
        {
            _client.RemoveCallbackTarget(this);
            if (_client.IsConnected)
                _client.Disconnect();
        }

        public void OnConnected()
        {
            SetStatus("Online: updating...");
        }

        public void OnConnectedToMaster()
        {
            SetStatus("Online: updating...");
            RefreshStatsFromClient();
        }

        public void OnDisconnected(DisconnectCause cause)
        {
            SetStatus("Online: unavailable");
            _nextReconnectAt = Time.unscaledTime + _reconnectDelaySeconds;
        }

        public void OnRegionListReceived(RegionHandler regionHandler)
        {
        }

        public void OnCustomAuthenticationResponse(System.Collections.Generic.Dictionary<string, object> data)
        {
        }

        public void OnCustomAuthenticationFailed(string debugMessage)
        {
            SetStatus("Online: unavailable");
            _nextReconnectAt = Time.unscaledTime + _reconnectDelaySeconds;
        }

        public void OnJoinedLobby()
        {
        }

        public void OnLeftLobby()
        {
        }

        public void OnRoomListUpdate(System.Collections.Generic.List<RoomInfo> roomList)
        {
        }

        public void OnLobbyStatisticsUpdate(System.Collections.Generic.List<TypedLobbyInfo> lobbyStatistics)
        {
            RefreshStatsFromClient();
        }

        private void TryConnect()
        {
            if (!TryBuildAppSettings(out var appSettings))
            {
                SetStatus("Online: unavailable");
                _nextReconnectAt = Time.unscaledTime + _reconnectDelaySeconds;
                return;
            }
            appSettings.EnableLobbyStatistics = true;

            _client.EnableLobbyStatistics = true;
            bool started = _client.ConnectUsingSettings(appSettings);
            if (!started)
            {
                SetStatus("Online: unavailable");
                _nextReconnectAt = Time.unscaledTime + _reconnectDelaySeconds;
                return;
            }

            SetStatus("Online: connecting...");
        }

        private static bool TryBuildAppSettings(out AppSettings appSettings)
        {
            appSettings = null;

            if (!FusionRealtime.PhotonAppSettings.TryGetGlobal(out var fusionGlobalSettings) ||
                fusionGlobalSettings == null ||
                fusionGlobalSettings.AppSettings == null)
            {
                return false;
            }

            var fusionAppSettings = fusionGlobalSettings.AppSettings;
            appSettings = new AppSettings
            {
                AppIdRealtime = string.IsNullOrWhiteSpace(fusionAppSettings.AppIdRealtime)
                    ? fusionAppSettings.AppIdFusion
                    : fusionAppSettings.AppIdRealtime,
                AppVersion = fusionAppSettings.AppVersion,
                FixedRegion = fusionAppSettings.FixedRegion,
                UseNameServer = fusionAppSettings.UseNameServer
            };

            return !string.IsNullOrWhiteSpace(appSettings.AppIdRealtime);
        }

        private void RefreshStatsFromClient()
        {
            if (_client.State != ClientState.ConnectedToMasterServer && _client.State != ClientState.JoinedLobby)
                return;

            int totalOnline = _client.PlayersInRoomsCount + _client.PlayersOnMasterCount;
            if (totalOnline < 0)
                return;

            if (_currentOnlineCount != totalOnline)
            {
                _currentOnlineCount = totalOnline;
                OnlineCountChanged?.Invoke(_currentOnlineCount);
            }

            SetStatus($"Online: {_currentOnlineCount}");
        }

        private void SetStatus(string text)
        {
            if (string.Equals(_currentStatus, text, StringComparison.Ordinal))
                return;

            _currentStatus = text;
            StatusChanged?.Invoke(_currentStatus);
        }
    }
}
