using BehaviourInject;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class MapSpawnPointRegistrar : MonoBehaviour
    {
        [SerializeField]
        private SpawnPointRegistry _registry;

        [Inject]
        public IFusionSession FusionSession;

        private void Awake()
        {
            if (_registry == null)
                _registry = GetComponent<SpawnPointRegistry>();

            if (_registry == null)
                _registry = GetComponentInChildren<SpawnPointRegistry>(true);

            FusionSession?.SetSpawnProvider(_registry);
        }
    }
}
