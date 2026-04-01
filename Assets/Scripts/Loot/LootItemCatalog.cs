using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Loot
{
    public static class LootItemCatalog
    {
        private static readonly Dictionary<int, LootItemData> ById = new();
        private static readonly List<LootItemData> Items = new();
        private static bool _loaded;

        public static IReadOnlyList<LootItemData> All
        {
            get
            {
                EnsureLoaded();
                return Items;
            }
        }

        public static bool TryGet(int itemId, out LootItemData data)
        {
            EnsureLoaded();
            return ById.TryGetValue(itemId, out data);
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
                return;

            _loaded = true;
            ById.Clear();
            Items.Clear();

            var loaded = Resources.LoadAll<LootItemData>("Loot/Items");
            if (loaded == null || loaded.Length == 0)
            {
                Debug.LogWarning("[LootItemCatalog] No loot items found in Resources/Loot/Items.");
                return;
            }

            foreach (var item in loaded)
            {
                if (item == null || item.ItemId <= 0)
                    continue;

                if (ById.ContainsKey(item.ItemId))
                {
                    Debug.LogWarning($"[LootItemCatalog] Duplicate item id '{item.ItemId}' on '{item.name}'.");
                    continue;
                }

                ById[item.ItemId] = item;
                Items.Add(item);
            }
        }
    }
}
