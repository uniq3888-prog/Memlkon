using System;
using Fusion;
using MimesisClone.Networking.Voice;

namespace MimesisClone.Networking
{
    public interface IFusionSession
    {
        NetworkRunner Runner { get; }
        bool IsRunning { get; }
        bool IsHost { get; }
        bool IsLoading { get; }
        bool IsQueueRetrying { get; }
        string CurrentRoomCode { get; }
        string LoadingStatusText { get; }
        VoicePhraseLibrary VoicePhraseLibrary { get; }
        event Action<bool> LoadingStateChanged;
        event Action<string> LoadingStatusChanged;

        void StartHost(string roomCode);
        void StartClient(string roomCode);
        void Shutdown();
        void CancelConnectionRetry();

        void SetSpawnProvider(ISpawnPointProvider spawnProvider);
        void SetInputBlocked(bool blocked);
        void SetLocalVoiceTransmissionEnabled(bool enabled);
        void SetLocalVoiceSpectatorRouting(bool isSpectatorDeadOnly);
        string GetLocalPlayerNickname();
    }
}
