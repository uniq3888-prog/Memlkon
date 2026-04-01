using UnityEngine;

namespace MimesisClone.Loot.Actions
{
    public static class LootItemActionResolver
    {
        public static bool TryResolveFromPrefab(LootItemData itemData, out LootItemActionBehaviour action)
        {
            action = null;
            if (itemData == null)
                return false;

            if (!LootPrefabResolver.TryResolve(itemData, out var prefab) || prefab == null)
                return false;

            action = prefab.GetComponentInChildren<LootItemActionBehaviour>(true);
            return action != null;
        }
    }
}
