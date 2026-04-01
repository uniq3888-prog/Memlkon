using System;
using System.Linq;
using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class SpawnPointRegistry : MonoBehaviour, ISpawnPointProvider
    {
        [SerializeField]
        private PlayerSpawnPoint[] _points;

        private void Awake()
        {
            if (_points == null || _points.Length == 0)
                _points = GetComponentsInChildren<PlayerSpawnPoint>(true);

            _points = _points?.OrderBy(point => point.Index).ToArray();
        }

        public Transform GetSpawnPoint(PlayerRef player)
        {
            if (_points == null || _points.Length == 0)
                return transform;

            var index = player.RawEncoded % _points.Length;
            return _points[index] != null ? _points[index].transform : transform;
        }
    }
}
