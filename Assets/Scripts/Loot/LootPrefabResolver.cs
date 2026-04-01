using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MimesisClone.Loot
{
    public static class LootPrefabResolver
    {
        private static readonly Dictionary<string, NetworkObject> Cache = new();

        public static bool TryResolve(LootItemData itemData, out NetworkObject prefab)
        {
            prefab = null;
            if (itemData == null || string.IsNullOrWhiteSpace(itemData.name))
                return false;

            var key = itemData.name;
            if (Cache.TryGetValue(key, out prefab) && prefab != null)
                return true;

            // Primary convention: Resources/Network/Loot/<ItemDataName>.prefab
            prefab = Resources.Load<NetworkObject>($"Network/Loot/{key}");
            if (prefab == null)
            {
                // Fallback: Resources/Network/<ItemDataName>.prefab
                prefab = Resources.Load<NetworkObject>($"Network/{key}");
            }

            if (prefab == null)
                return false;

            Cache[key] = prefab;
            return true;
        }
    }
}
