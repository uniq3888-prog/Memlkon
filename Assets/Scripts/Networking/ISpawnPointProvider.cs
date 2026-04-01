using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    public interface ISpawnPointProvider
    {
        Transform GetSpawnPoint(PlayerRef player);
    }
}
