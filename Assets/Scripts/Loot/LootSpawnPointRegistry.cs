using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    public class LootSpawnPointRegistry : MonoBehaviour
    {
        [SerializeField]
        private LootSpawnPoint[] _points;

        public IReadOnlyList<LootSpawnPoint> Points
        {
            get
            {
                if (_points == null || _points.Length == 0)
                    _points = GetComponentsInChildren<LootSpawnPoint>(true);

                return _points;
            }
        }
    }
}
