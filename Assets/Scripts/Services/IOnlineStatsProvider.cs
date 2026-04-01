using System;

namespace MimesisClone.Services
{
    public interface IOnlineStatsProvider : IDisposable
    {
        event Action<int> OnlineCountChanged;
        event Action<string> StatusChanged;

        int CurrentOnlineCount { get; }
        string CurrentStatus { get; }

        void Start();
        void Tick();
    }
}
