using System.Collections.Generic;
using BehaviourInject;
using Fusion;
using MimesisClone.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    public sealed class LootDeliverySystem : MonoBehaviour
    {
        private struct TrackedLoot
        {
            public int Value;
            public int OwnerPlayerId;
        }

        [Inject]
        public IFusionSession FusionSession;

        [Inject]
        public MimesisNpcDirector NpcDirector;

        [Header("Target")]
        [SerializeField]
        [Min(1)]
        private int _baseTargetValue = 3000;

        [SerializeField]
        [Range(0.1f, 1f)]
        private float _targetMinFraction = 0.5f;

        [SerializeField]
        [Range(0.1f, 1f)]
        private float _targetMaxFraction = 0.9f;

        [Header("Runtime")]
        [SerializeField]
        [Min(0.05f)]
        private float _pollInterval = 0.2f;

        [SerializeField]
        [Min(1f)]
        private float _postWinExitDelay = 60f;

        [SerializeField]
        [Min(0.2f)]
        private float _zoneResolveInterval = 1f;

        private readonly Dictionary<int, TrackedLoot> _trackedInside = new();

        private Collider _deliveryZoneCollider;
        private float _nextPollAt;
        private float _nextZoneResolveAt;
        private float _targetInitDeadlineAt;
        private bool _targetInitialized;
        private int _targetValue;
        private bool _victoryTriggered;
        private float _victoryExitAt = -1f;

        private void OnEnable()
        {
            ResetMatchState();
            _targetInitDeadlineAt = Time.time + 2f;
        }

        private void Update()
        {
            var runner = FusionSession?.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsServer)
            {
                if (_targetInitialized || _victoryTriggered || _trackedInside.Count > 0)
                    ResetMatchState();
                return;
            }

            if (Time.time >= _nextZoneResolveAt)
            {
                _nextZoneResolveAt = Time.time + Mathf.Max(0.2f, _zoneResolveInterval);
                ResolveDeliveryZone();
            }

            if (!_targetInitialized && Time.time >= _targetInitDeadlineAt)
                TryInitializeTarget(runner);

            if (Time.time < _nextPollAt)
                return;

            _nextPollAt = Time.time + Mathf.Max(0.05f, _pollInterval);
            var deliveredValue = TickTrackedLoot(runner);

            if (_targetInitialized && !_victoryTriggered && _targetValue > 0 && deliveredValue >= _targetValue)
            {
                _victoryTriggered = true;
                _victoryExitAt = runner.SimulationTime + Mathf.Max(1f, _postWinExitDelay);
                NpcDirector?.SetSpawningEnabled(false);
                NpcDirector?.DespawnAllNpcs();
            }

            ApplyGlobalProgress(runner, deliveredValue);

            if (_victoryTriggered && _victoryExitAt > 0f && runner.SimulationTime >= _victoryExitAt)
                FusionSession?.Shutdown();
        }

        private void ResetMatchState()
        {
            _trackedInside.Clear();
            _deliveryZoneCollider = null;
            _nextPollAt = 0f;
            _nextZoneResolveAt = 0f;
            _targetInitialized = false;
            _targetValue = 0;
            _victoryTriggered = false;
            _victoryExitAt = -1f;
        }

        private void ResolveDeliveryZone()
        {
            if (_deliveryZoneCollider != null)
                return;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                var roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    var zone = roots[r].GetComponentInChildren<LootDeliveryZone>(true);
                    if (zone == null || zone.ZoneCollider == null)
                        continue;

                    _deliveryZoneCollider = zone.ZoneCollider;
                    return;
                }
            }
        }

        private void TryInitializeTarget(NetworkRunner runner)
        {
            var totalValue = ComputeTotalWorldLootValue();
            if (totalValue <= 0)
                return;

            var minFraction = Mathf.Clamp01(Mathf.Min(_targetMinFraction, _targetMaxFraction));
            var maxFraction = Mathf.Clamp01(Mathf.Max(_targetMinFraction, _targetMaxFraction));
            var minTarget = Mathf.Max(1, Mathf.CeilToInt(totalValue * minFraction));
            var maxTarget = Mathf.Max(minTarget, Mathf.FloorToInt(totalValue * maxFraction));

            _targetValue = Mathf.Clamp(Mathf.Max(1, _baseTargetValue), minTarget, maxTarget);
            _targetInitialized = true;

            ApplyGlobalProgress(runner, TickTrackedLoot(runner));
        }

        private int ComputeTotalWorldLootValue()
        {
            var loots = Object.FindObjectsByType<NetworkLootItem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (loots == null || loots.Length == 0)
                return 0;

            var total = 0;
            for (int i = 0; i < loots.Length; i++)
            {
                var loot = loots[i];
                if (loot == null || loot.ItemId <= 0 || loot.IsFakeLoot)
                    continue;

                if (!LootItemCatalog.TryGet(loot.ItemId, out var itemData) || itemData == null)
                    continue;

                total += Mathf.Max(0, itemData.Value);
            }

            return total;
        }

        private int TickTrackedLoot(NetworkRunner runner)
        {
            if (_deliveryZoneCollider == null)
            {
                ClearTrackedLootContributions(runner);
                return 0;
            }

            var zoneBounds = _deliveryZoneCollider.bounds;
            var loots = Object.FindObjectsByType<NetworkLootItem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var aliveIds = new HashSet<int>();

            if (loots != null)
            {
                for (int i = 0; i < loots.Length; i++)
                {
                    var loot = loots[i];
                    if (loot == null || loot.ItemId <= 0 || loot.IsFakeLoot)
                        continue;

                    if (loot.Object == null || !loot.Object.IsValid)
                        continue;

                    var lootIdRaw = loot.Object.Id.Raw;
                    if (lootIdRaw == 0 || lootIdRaw > int.MaxValue)
                        continue;
                    var lootId = (int)lootIdRaw;
                    aliveIds.Add(lootId);

                    var isInside = zoneBounds.Contains(loot.transform.position);
                    var isTracked = _trackedInside.TryGetValue(lootId, out var tracked);

                    if (isInside && !isTracked)
                    {
                        if (!LootItemCatalog.TryGet(loot.ItemId, out var itemData) || itemData == null)
                            continue;

                        tracked = new TrackedLoot
                        {
                            Value = Mathf.Max(0, itemData.Value),
                            OwnerPlayerId = loot.LastCarrierPlayerId
                        };
                        _trackedInside[lootId] = tracked;
                        ApplyContributionDelta(runner, tracked.OwnerPlayerId, tracked.Value, 1);
                    }
                    else if (!isInside && isTracked)
                    {
                        _trackedInside.Remove(lootId);
                        ApplyContributionDelta(runner, tracked.OwnerPlayerId, -tracked.Value, -1);
                    }
                }
            }

            if (_trackedInside.Count > 0)
            {
                var toRemove = ListPool<int>.Get();
                foreach (var pair in _trackedInside)
                {
                    if (aliveIds.Contains(pair.Key))
                        continue;

                    toRemove.Add(pair.Key);
                    ApplyContributionDelta(runner, pair.Value.OwnerPlayerId, -pair.Value.Value, -1);
                }

                for (int i = 0; i < toRemove.Count; i++)
                    _trackedInside.Remove(toRemove[i]);
                ListPool<int>.Release(toRemove);
            }

            var delivered = 0;
            foreach (var pair in _trackedInside)
                delivered += Mathf.Max(0, pair.Value.Value);
            return delivered;
        }

        private void ClearTrackedLootContributions(NetworkRunner runner)
        {
            if (_trackedInside.Count == 0)
                return;

            foreach (var pair in _trackedInside)
                ApplyContributionDelta(runner, pair.Value.OwnerPlayerId, -pair.Value.Value, -1);
            _trackedInside.Clear();
        }

        private void ApplyGlobalProgress(NetworkRunner runner, int deliveredValue)
        {
            if (runner == null)
                return;

            foreach (var playerRef in runner.ActivePlayers)
            {
                var playerObject = runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    continue;

                var player = playerObject.GetComponent<NetworkPlayer>();
                if (player == null)
                    continue;

                player.SetMatchProgress(deliveredValue, _targetValue, _victoryTriggered, _victoryExitAt);
            }
        }

        private static void ApplyContributionDelta(NetworkRunner runner, int ownerPlayerId, int valueDelta, int itemDelta)
        {
            if (runner == null || ownerPlayerId < 0)
                return;

            foreach (var playerRef in runner.ActivePlayers)
            {
                if (playerRef.PlayerId != ownerPlayerId)
                    continue;

                var playerObject = runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    return;

                var player = playerObject.GetComponent<NetworkPlayer>();
                if (player == null)
                    return;

                player.AddDeliveryContribution(valueDelta, itemDelta);
                return;
            }
        }

        private static class ListPool<T>
        {
            private static readonly Stack<List<T>> Pool = new();

            public static List<T> Get()
            {
                if (Pool.Count > 0)
                {
                    var list = Pool.Pop();
                    list.Clear();
                    return list;
                }

                return new List<T>(16);
            }

            public static void Release(List<T> list)
            {
                if (list == null)
                    return;

                list.Clear();
                Pool.Push(list);
            }
        }
    }
}
