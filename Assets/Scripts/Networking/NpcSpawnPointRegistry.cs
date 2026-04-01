using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class NpcSpawnPointRegistry : MonoBehaviour
    {
        [SerializeField]
        private NpcSpawnPoint[] _points;

        public IReadOnlyList<NpcSpawnPoint> Points
        {
            get
            {
                if (_points == null || _points.Length == 0)
                    _points = GetComponentsInChildren<NpcSpawnPoint>(true);

                return _points;
            }
        }
    }
}
