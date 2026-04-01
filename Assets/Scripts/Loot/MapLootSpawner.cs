using System.Collections.Generic;
using BehaviourInject;
using Fusion;
using MimesisClone.Networking;
using UnityEngine;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    public class MapLootSpawner : MonoBehaviour
    {
        private const float MinSizeWeight = 0.2f;
        private const float SizeWeightPower = 1.15f;

        [SerializeField]
        private LootSpawnPointRegistry _spawnPoints;

        [SerializeField]
        [Min(1)]
        private int _minSpawnCount = 6;

        [SerializeField]
        [Min(1)]
        private int _maxSpawnCount = 10;

        [Inject]
        public IFusionSession FusionSession;

        private bool _spawned;

        private void Start()
        {
            TrySpawnLoot();
        }

        private void TrySpawnLoot()
        {
            if (_spawned || FusionSession?.Runner == null || !FusionSession.Runner.IsRunning || !FusionSession.Runner.IsServer)
                return;

            if (_spawnPoints == null)
                _spawnPoints = GetComponent<LootSpawnPointRegistry>();

            if (_spawnPoints == null)
                _spawnPoints = GetComponentInChildren<LootSpawnPointRegistry>(true);

            var points = _spawnPoints?.Points;
            var items = LootItemCatalog.All;

            if (points == null || points.Count == 0)
            {
                Debug.LogWarning("[MapLootSpawner] No loot spawn points found.");
                return;
            }

            if (items == null || items.Count == 0)
            {
                Debug.LogWarning("[MapLootSpawner] No loot items in catalog.");
                return;
            }

            var max = Mathf.Min(_maxSpawnCount, points.Count);
            var min = Mathf.Min(Mathf.Clamp(_minSpawnCount, 1, max), max);
            var spawnCount = Random.Range(min, max + 1);
            var selectedPoints = BuildSpawnPointSelection(points, spawnCount);
            var spawnedItemCounts = new Dictionary<int, int>();

            for (int i = 0; i < selectedPoints.Count; i++)
            {
                var spawnPoint = selectedPoints[i];
                var fittingItems = BuildFittingItems(items, spawnPoint.MaxSize);
                if (fittingItems.Count == 0)
                {
                    Debug.LogWarning($"[MapLootSpawner] No loot fits spawn point '{spawnPoint.name}' (MaxSize={spawnPoint.MaxSize:0.##}).");
                    continue;
                }

                var itemData = SelectBestFitItem(fittingItems, spawnPoint.MaxSize, spawnedItemCounts);
                if (itemData == null)
                    continue;

                var itemId = itemData.ItemId;
                if (!LootPrefabResolver.TryResolve(itemData, out var prefab))
                {
                    Debug.LogWarning($"[MapLootSpawner] No loot prefab found for item '{itemData.name}'. Expected Resources/Network/Loot/{itemData.name} or Resources/Network/{itemData.name}.");
                    continue;
                }

                if (spawnedItemCounts.TryGetValue(itemId, out var existingCount))
                    spawnedItemCounts[itemId] = existingCount + 1;
                else
                    spawnedItemCounts[itemId] = 1;

                FusionSession.Runner.Spawn(prefab, spawnPoint.transform.position, spawnPoint.transform.rotation, PlayerRef.None,
                    (runner, spawnedObject) =>
                    {
                        var networkLoot = spawnedObject.GetComponent<NetworkLootItem>();
                        if (networkLoot == null || !networkLoot.InitializeItem(itemId, false, -1))
                            runner.Despawn(spawnedObject);
                    });
            }

            _spawned = true;
        }

        private static List<LootItemData> BuildFittingItems(IReadOnlyList<LootItemData> items, float maxSize)
        {
            var fitting = new List<LootItemData>();
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item != null && item.MaxWorldSize <= maxSize)
                    fitting.Add(item);
            }

            return fitting;
        }

        private static List<LootSpawnPoint> BuildSpawnPointSelection(IReadOnlyList<LootSpawnPoint> points, int spawnCount)
        {
            var all = new List<LootSpawnPoint>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] != null)
                    all.Add(points[i]);
            }

            if (all.Count == 0)
                return all;

            var minSize = float.PositiveInfinity;
            var maxSize = float.NegativeInfinity;
            for (int i = 0; i < all.Count; i++)
            {
                var size = all[i].MaxSize;
                if (size < minSize)
                    minSize = size;
                if (size > maxSize)
                    maxSize = size;
            }

            var range = Mathf.Max(0f, maxSize - minSize);
            if (range < 0.01f)
            {
                Shuffle(all);
                if (all.Count > spawnCount)
                    all.RemoveRange(spawnCount, all.Count - spawnCount);
                return all;
            }

            var largeThreshold = minSize + range * 0.66f;
            var mediumThreshold = minSize + range * 0.33f;

            var large = new List<LootSpawnPoint>();
            var medium = new List<LootSpawnPoint>();
            var small = new List<LootSpawnPoint>();

            for (int i = 0; i < all.Count; i++)
            {
                var point = all[i];
                if (point.MaxSize >= largeThreshold)
                    large.Add(point);
                else if (point.MaxSize >= mediumThreshold)
                    medium.Add(point);
                else
                    small.Add(point);
            }

            Shuffle(large);
            Shuffle(medium);
            Shuffle(small);

            var ordered = new List<LootSpawnPoint>(spawnCount);
            var buckets = new List<List<LootSpawnPoint>> { large, medium, small };
            var bucketIndex = 0;

            while (ordered.Count < spawnCount)
            {
                var added = false;
                for (int step = 0; step < buckets.Count && ordered.Count < spawnCount; step++)
                {
                    var idx = (bucketIndex + step) % buckets.Count;
                    var bucket = buckets[idx];
                    if (bucket.Count == 0)
                        continue;

                    var last = bucket.Count - 1;
                    ordered.Add(bucket[last]);
                    bucket.RemoveAt(last);
                    added = true;
                }

                if (!added)
                    break;

                bucketIndex = (bucketIndex + 1) % buckets.Count;
            }

            return ordered;
        }

        private static LootItemData SelectBestFitItem(IReadOnlyList<LootItemData> fittingItems, float spawnMaxSize, IReadOnlyDictionary<int, int> spawnedItemCounts)
        {
            if (fittingItems == null || fittingItems.Count == 0)
                return null;

            var totalWeight = 0f;
            var weights = new float[fittingItems.Count];
            var normalizedMax = Mathf.Max(spawnMaxSize, 0.01f);

            for (int i = 0; i < fittingItems.Count; i++)
            {
                var item = fittingItems[i];
                if (item == null)
                {
                    weights[i] = 0f;
                    continue;
                }

                var fit = Mathf.Clamp01(item.MaxWorldSize / normalizedMax);
                var sizeWeight = Mathf.Lerp(MinSizeWeight, 1f, Mathf.Pow(fit, SizeWeightPower));
                spawnedItemCounts.TryGetValue(item.ItemId, out var usage);
                var repeatPenalty = 1f / (1f + usage);
                var weight = sizeWeight * repeatPenalty;
                weights[i] = weight;
                totalWeight += weight;
            }

            if (totalWeight <= 0f)
                return fittingItems[Random.Range(0, fittingItems.Count)];

            var roll = Random.value * totalWeight;
            for (int i = 0; i < fittingItems.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f && fittingItems[i] != null)
                    return fittingItems[i];
            }

            for (int i = fittingItems.Count - 1; i >= 0; i--)
            {
                if (fittingItems[i] != null)
                    return fittingItems[i];
            }

            return null;
        }

        private static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                var swapIndex = Random.Range(0, i + 1);
                (list[i], list[swapIndex]) = (list[swapIndex], list[i]);
            }
        }
    }
}
