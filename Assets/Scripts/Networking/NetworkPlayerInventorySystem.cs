using Fusion;
using MimesisClone.Loot;
using MimesisClone.Loot.Actions;
using System;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerInventorySystem : MonoBehaviour
    {
        [SerializeField]
        [Min(1f)]
        private float _pickupRadius = 2.2f;

        [SerializeField]
        [Min(0.01f)]
        private float _pickupAimRadius = 0.12f;

        [SerializeField]
        private LayerMask _pickupMask = ~0;

        [SerializeField]
        [Min(1f)]
        private float _dropForwardOffset = 1.2f;

        [SerializeField]
        [Min(0f)]
        private float _dropUpOffset = 0.8f;

        [SerializeField]
        [Min(0f)]
        private float _dropImpulse = 2.5f;

        [SerializeField]
        [Min(0.05f)]
        private float _dropProbeRadius = 0.2f;

        [SerializeField]
        [Min(0f)]
        private float _dropProbeBackoffStep = 0.12f;

        [SerializeField]
        [Min(0f)]
        private float _dropGroundClearance = 0.05f;

        [SerializeField]
        [Min(0.25f)]
        private float _dropGroundProbeHeight = 1.25f;

        [SerializeField]
        [Min(0.5f)]
        private float _dropGroundProbeDistance = 3f;

        [SerializeField]
        private LayerMask _dropCollisionMask = ~0;

        public float DropImpulse => _dropImpulse;
        public LayerMask DropCollisionMask => _dropCollisionMask;

        public bool SanitizeAim(Transform ownerTransform, ref Vector3 aimOrigin, ref Vector3 aimDirection)
        {
            if (ownerTransform == null || aimDirection.sqrMagnitude < 0.0001f)
                return false;

            aimDirection.Normalize();
            var fallbackOrigin = ownerTransform.position + Vector3.up * 1.6f;
            if ((aimOrigin - fallbackOrigin).sqrMagnitude > 9f)
                aimOrigin = fallbackOrigin;
            return true;
        }

        public bool TryBuildAimRay(Transform ownerTransform, Camera playerCamera, Transform cameraPivot, bool hasInputAuthority, float yaw, float pitch, out Vector3 aimOrigin, out Vector3 aimDirection)
        {
            if (ownerTransform == null)
            {
                aimOrigin = default;
                aimDirection = default;
                return false;
            }

            if (hasInputAuthority && playerCamera != null)
            {
                aimOrigin = playerCamera.transform.position;
                aimDirection = playerCamera.transform.forward;
            }
            else
            {
                aimOrigin = cameraPivot != null ? cameraPivot.position : ownerTransform.position + Vector3.up * 1.6f;
                var pitchRotation = Quaternion.Euler(pitch, 0f, 0f);
                var yawRotation = Quaternion.Euler(0f, yaw, 0f);
                aimDirection = (yawRotation * pitchRotation) * Vector3.forward;
                if (aimDirection.sqrMagnitude < 0.0001f)
                    aimDirection = ownerTransform.forward;
            }

            if (aimDirection.sqrMagnitude < 0.0001f)
                return false;

            aimDirection.Normalize();
            return true;
        }

        public bool TryFindNearbyLoot(Vector3 rayOrigin, Vector3 rayDirection, out NetworkLootItem nearestLoot)
        {
            nearestLoot = null;
            var hits = Physics.SphereCastAll(rayOrigin, _pickupAimRadius, rayDirection, _pickupRadius, _pickupMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return false;

            var bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                var candidate = hit.collider.GetComponentInParent<NetworkLootItem>();
                if (candidate == null || candidate.Object == null || !candidate.Object.IsValid || candidate.ItemId <= 0)
                    continue;

                var distance = hit.distance;
                if (distance >= bestDistance || distance > _pickupRadius)
                    continue;

                bestDistance = distance;
                nearestLoot = candidate;
            }

            return nearestLoot != null;
        }

        public bool TryComputeDropSpawn(Transform ownerTransform, Vector3 aimOrigin, Vector3 aimDirection, out Vector3 spawnPosition, out Quaternion spawnRotation, out Vector3 impulseDirection)
        {
            if (ownerTransform == null)
            {
                spawnPosition = default;
                spawnRotation = default;
                impulseDirection = default;
                return false;
            }

            var lookDirection = aimDirection;
            if (lookDirection.sqrMagnitude < 0.0001f)
                lookDirection = ownerTransform.forward;
            lookDirection.Normalize();

            var flatForward = new Vector3(lookDirection.x, 0f, lookDirection.z);
            if (flatForward.sqrMagnitude < 0.0001f)
                flatForward = ownerTransform.forward;
            flatForward.Normalize();

            var probeOrigin = aimOrigin;
            var desired = probeOrigin + lookDirection * _dropForwardOffset + Vector3.up * _dropUpOffset;

            if (Physics.SphereCast(probeOrigin, _dropProbeRadius, lookDirection, out var wallHit, _dropForwardOffset + _dropProbeRadius, _dropCollisionMask, QueryTriggerInteraction.Ignore))
            {
                desired = wallHit.point - lookDirection * (_dropProbeRadius + _dropGroundClearance);
                desired += Vector3.up * _dropUpOffset;
            }

            var groundProbeStart = desired + Vector3.up * _dropGroundProbeHeight;
            if (Physics.Raycast(groundProbeStart, Vector3.down, out var groundHit, _dropGroundProbeDistance, _dropCollisionMask, QueryTriggerInteraction.Ignore))
            {
                var minY = groundHit.point.y + _dropProbeRadius + _dropGroundClearance;
                if (desired.y < minY)
                    desired.y = minY;
            }

            var candidate = desired;
            for (int i = 0; i < 10; i++)
            {
                if (!HasBlockingOverlap(ownerTransform, candidate, _dropProbeRadius))
                {
                    spawnPosition = candidate;
                    spawnRotation = Quaternion.LookRotation(flatForward);
                    impulseDirection = (flatForward + Vector3.up * 0.2f).normalized;
                    return true;
                }

                candidate -= flatForward * _dropProbeBackoffStep;
                candidate += Vector3.up * (_dropGroundClearance * 0.5f);
            }

            spawnPosition = default;
            spawnRotation = default;
            impulseDirection = default;
            return false;
        }

        public bool HasBlockingOverlap(Transform ownerTransform, Vector3 position, float radius)
        {
            var colliders = Physics.OverlapSphere(position, radius, _dropCollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null)
                    continue;

                if (ownerTransform != null && col.transform.IsChildOf(ownerTransform))
                    continue;

                return true;
            }

            return false;
        }

        public bool TryUseActiveItemAction(NetworkPlayer owner, GameObject heldItemVisual, int itemId, int currentState, out int nextState)
        {
            nextState = currentState;
            if (owner == null || itemId <= 0)
                return false;

            if (!LootItemCatalog.TryGet(itemId, out var itemData) || itemData == null)
                return false;

            LootItemActionBehaviour actionBehaviour = null;
            if (heldItemVisual != null)
                actionBehaviour = heldItemVisual.GetComponentInChildren<LootItemActionBehaviour>(true);

            if (actionBehaviour == null && !LootItemActionResolver.TryResolveFromPrefab(itemData, out actionBehaviour))
                return false;

            return actionBehaviour.TryExecuteUse(owner, currentState, out nextState);
        }

        public bool TryPickupNearbyLoot(
            NetworkPlayer owner,
            NetworkRunner runner,
            bool isNpc,
            Vector3 rayOrigin,
            Vector3 rayDirection,
            int activeSlot,
            int inventorySize,
            Func<int, int> getSlotItemId,
            Action<int, int> setSlotItemId,
            Action<int, int> setSlotActionState,
            Action<int> onLootPickedUp)
        {
            if (owner == null || runner == null || isNpc || getSlotItemId == null || setSlotItemId == null || setSlotActionState == null)
                return false;

            if (!TryFindNearbyLoot(rayOrigin, rayDirection, out var loot) || loot == null || loot.ItemId <= 0)
                return false;

            if (loot.IsFakeLoot)
            {
                owner.PlayFakeLootPickupAudio();
                runner.Despawn(loot.Object);
                return true;
            }

            var targetSlot = GetPreferredSlotForPickup(activeSlot, inventorySize, getSlotItemId);
            if (targetSlot < 0)
                return false;

            setSlotItemId(targetSlot, loot.ItemId);
            setSlotActionState(targetSlot, 0);
            onLootPickedUp?.Invoke(loot.ItemId);
            runner.Despawn(loot.Object);
            return true;
        }

        public bool DropAllLootOnDeath(
            NetworkPlayer owner,
            NetworkRunner runner,
            bool isNpc,
            int inventorySize,
            Func<int, int> getSlotItemId,
            Action<int, int> setSlotItemId,
            Action<int, int> setSlotActionState,
            int activeSlot,
            Vector3 aimOrigin,
            Vector3 aimDirection)
        {
            if (owner == null || runner == null || getSlotItemId == null || setSlotItemId == null || setSlotActionState == null)
                return false;

            var droppedAny = false;
            var baseDirection = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : owner.transform.forward;
            if (baseDirection.sqrMagnitude < 0.0001f)
                baseDirection = Vector3.forward;

            for (int slot = 0; slot < inventorySize; slot++)
            {
                var itemId = getSlotItemId(slot);
                if (itemId <= 0)
                    continue;

                var slotOffset = slot - (inventorySize - 1) * 0.5f;
                var slotDirection = Quaternion.AngleAxis(slotOffset * 25f, Vector3.up) * baseDirection;
                var slotOrigin = aimOrigin + Vector3.up * 0.1f + owner.transform.right * (slotOffset * 0.12f);

                if (!SpawnDroppedLoot(owner, runner, itemId, isNpc, slotOrigin, slotDirection))
                    continue;

                setSlotItemId(slot, 0);
                setSlotActionState(slot, 0);
                droppedAny = true;
            }

            if (droppedAny)
                owner.PlayInventoryDropAudio();

            var clampedActiveSlot = Mathf.Clamp(activeSlot, 0, Mathf.Max(0, inventorySize - 1));
            setSlotActionState(clampedActiveSlot, 0);
            return droppedAny;
        }

        public bool TryDropActiveLoot(
            NetworkPlayer owner,
            NetworkRunner runner,
            bool isNpc,
            int activeSlot,
            Func<int, int> getSlotItemId,
            Action<int, int> setSlotItemId,
            Action<int, int> setSlotActionState,
            Vector3 aimOrigin,
            Vector3 aimDirection)
        {
            if (owner == null || runner == null || isNpc || getSlotItemId == null || setSlotItemId == null || setSlotActionState == null)
                return false;

            var itemId = getSlotItemId(activeSlot);
            if (itemId <= 0)
                return false;

            if (!LootItemCatalog.TryGet(itemId, out var itemData) || itemData == null)
            {
                Debug.LogError($"[NetworkPlayer] Loot item with id '{itemId}' is not present in LootItemCatalog.");
                return false;
            }

            if (!LootPrefabResolver.TryResolve(itemData, out var prefab))
            {
                Debug.LogError($"[NetworkPlayer] No loot prefab found for item '{itemData.name}'. Expected Resources/Network/Loot/{itemData.name} or Resources/Network/{itemData.name}.");
                return false;
            }

            if (!TryComputeDropSpawn(owner.transform, aimOrigin, aimDirection, out var spawnPosition, out var spawnRotation, out var impulseDirection))
                return false;

            setSlotItemId(activeSlot, 0);
            setSlotActionState(activeSlot, 0);
            var impulse = impulseDirection * _dropImpulse;
            var ownerPlayerId = owner.Object != null && owner.Object.InputAuthority != PlayerRef.None ? owner.Object.InputAuthority.PlayerId : -1;
            return SpawnLootObject(runner, itemId, spawnPosition, spawnRotation, impulse, false, prefab, ownerPlayerId);
        }

        private static int GetPreferredSlotForPickup(int activeSlot, int inventorySize, Func<int, int> getSlotItemId)
        {
            if (activeSlot >= 0 && activeSlot < inventorySize && getSlotItemId(activeSlot) == 0)
                return activeSlot;

            for (int i = 0; i < inventorySize; i++)
            {
                if (getSlotItemId(i) == 0)
                    return i;
            }

            return -1;
        }

        private bool SpawnDroppedLoot(NetworkPlayer owner, NetworkRunner runner, int itemId, bool isFakeLoot, Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (owner == null || runner == null || itemId <= 0)
                return false;

            if (!LootItemCatalog.TryGet(itemId, out var itemData) || itemData == null)
                return false;

            if (!LootPrefabResolver.TryResolve(itemData, out var prefab))
                return false;

            if (!TryComputeDropSpawn(owner.transform, aimOrigin, aimDirection, out var spawnPosition, out var spawnRotation, out var impulseDirection))
            {
                spawnPosition = owner.transform.position + Vector3.up * 0.35f;
                var flatDirection = new Vector3(aimDirection.x, 0f, aimDirection.z);
                if (flatDirection.sqrMagnitude < 0.0001f)
                    flatDirection = owner.transform.forward;
                if (flatDirection.sqrMagnitude < 0.0001f)
                    flatDirection = Vector3.forward;
                flatDirection.Normalize();

                spawnRotation = Quaternion.LookRotation(flatDirection, Vector3.up);
                impulseDirection = (flatDirection + Vector3.up * 0.15f).normalized;
                if (impulseDirection.sqrMagnitude < 0.0001f)
                    impulseDirection = (owner.transform.forward + Vector3.up * 0.15f).normalized;
            }

            var impulse = impulseDirection * _dropImpulse;
            var ownerPlayerId = owner.Object != null && owner.Object.InputAuthority != PlayerRef.None ? owner.Object.InputAuthority.PlayerId : -1;
            return SpawnLootObject(runner, itemId, spawnPosition, spawnRotation, impulse, isFakeLoot, prefab, ownerPlayerId);
        }

        private static bool SpawnLootObject(
            NetworkRunner runner,
            int itemId,
            Vector3 spawnPosition,
            Quaternion spawnRotation,
            Vector3 impulse,
            bool isFakeLoot,
            NetworkObject prefab,
            int ownerPlayerId)
        {
            if (runner == null || prefab == null)
                return false;

            var spawnedSuccessfully = true;
            runner.Spawn(prefab, spawnPosition, spawnRotation, PlayerRef.None, (spawnRunner, spawnedObject) =>
            {
                var loot = spawnedObject.GetComponent<NetworkLootItem>();
                if (loot == null || !loot.InitializeItem(itemId, isFakeLoot, ownerPlayerId))
                {
                    spawnedSuccessfully = false;
                    spawnRunner.Despawn(spawnedObject);
                    return;
                }

                loot.ApplyDropImpulse(impulse);
            });

            return spawnedSuccessfully;
        }
    }
}
