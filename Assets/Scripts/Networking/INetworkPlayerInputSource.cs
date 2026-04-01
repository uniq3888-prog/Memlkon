using Fusion;

namespace MimesisClone.Networking
{
    public interface INetworkPlayerInputSource
    {
        bool TryBuildInput(NetworkRunner runner, NetworkPlayer player, out PlayerInputData input);
    }
}
