using BehaviourInject;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class FusionGameCoordinator : MonoBehaviour
    {
        [SerializeField]
        private SpawnPointRegistry _spawnPoints;

        [Inject]
        public IFusionSession FusionSession;

        private void Awake()
        {
            if (_spawnPoints == null)
                _spawnPoints = GetComponentInChildren<SpawnPointRegistry>(true);

            FusionSession?.SetSpawnProvider(_spawnPoints);
        }
    }
}
