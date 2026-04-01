using MimesisClone.Loot;
using MimesisClone.Loot.Actions;
using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerMeleeSystem : MonoBehaviour
    {
        [Header("Debug Melee")]
        [SerializeField]
        private bool _debugMelee;

        [SerializeField]
        private bool _debugMeleeVerbose;

        [SerializeField]
        [Min(0.01f)]
        private float _debugMeleeDrawDuration = 0.35f;

        private readonly List<int> _meleeWeaponItemIds = new(8);
        private readonly HashSet<int> _meleeWeaponItemIdSet = new();
        private bool _meleeWeaponItemIdsCached;
        private float _nextMeleeAt;
        private float _nextMeleeCooldownDebugAt;

        public bool DebugMeleeEnabled => _debugMelee;

        public bool TryAttack(
            NetworkPlayer attacker,
            CharacterController attackerCharacterController,
            bool hasStateAuthority,
            bool attackerIsDead,
            Vector3 origin,
            Vector3 direction,
            int damage,
            float range,
            float radius,
            float cooldown,
            LayerMask hitMask)
        {
            if (attacker == null || !hasStateAuthority || attackerIsDead)
                return false;

            if (Time.time < _nextMeleeAt)
            {
                if (_debugMelee && Time.time >= _nextMeleeCooldownDebugAt)
                {
                    _nextMeleeCooldownDebugAt = Time.time + 0.15f;
                    Debug.Log($"[MeleeDebug:{attacker.name}] blocked by cooldown; nextAt={_nextMeleeAt:F2}, now={Time.time:F2}", attacker);
                }

                return false;
            }

            _nextMeleeAt = Time.time + Mathf.Max(0.01f, cooldown);
            attacker.PlayMeleeSwingAudio();
            if (direction.sqrMagnitude < 0.0001f)
                direction = attacker.transform.forward;
            direction.Normalize();

            var castRadius = Mathf.Max(0.01f, radius);
            var castRange = Mathf.Max(0.1f, range);
            var castStartOffset = GetMeleeCastStartOffset(attackerCharacterController, castRadius);
            var castOrigin = origin + direction * castStartOffset;
            DrawMeleeDebugCast(_debugMelee, castOrigin, direction, castRange, castRadius, Color.yellow, _debugMeleeDrawDuration);

            if (_debugMeleeVerbose)
                Debug.Log($"[MeleeDebug:{attacker.name}] castOrigin shift={castStartOffset:F2}; from={origin} to={castOrigin}", attacker);

            var hits = Physics.SphereCastAll(castOrigin, castRadius, direction, castRange, hitMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
            {
                if (_debugMelee)
                    Debug.Log($"[MeleeDebug:{attacker.name}] no hits; origin={castOrigin}, dir={direction}, range={castRange:F2}, radius={castRadius:F2}", attacker);
                return true;
            }

            NetworkPlayer nearestTarget = null;
            var bestDistance = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                var candidate = hit.collider.GetComponentInParent<NetworkPlayer>();
                if (candidate == null || candidate == attacker || candidate.IsDead)
                {
                    if (_debugMeleeVerbose)
                    {
                        var candidateName = candidate != null ? candidate.name : "null";
                        Debug.Log($"[MeleeDebug:{attacker.name}] rejected hit[{i}] collider={hit.collider.name}, dist={hit.distance:F2}, candidate={candidateName}", attacker);
                    }

                    continue;
                }

                if (hit.distance >= bestDistance)
                    continue;

                bestDistance = hit.distance;
                nearestTarget = candidate;

                if (_debugMeleeVerbose)
                    Debug.Log($"[MeleeDebug:{attacker.name}] candidate hit[{i}] target={candidate.name}, dist={hit.distance:F2}", attacker);
            }

            if (nearestTarget == null)
            {
                if (hits.Length > 0)
                {
                    attacker.PlayMeleeImpactSurfaceAudio(hits[0].collider);
                    attacker.NotifyMeleeImpactSurface(IsMetalSurface(hits[0].collider));
                }

                if (_debugMelee)
                    Debug.Log($"[MeleeDebug:{attacker.name}] hits found ({hits.Length}) but no valid NetworkPlayer target", attacker);
                return true;
            }

            var beforeHp = nearestTarget.CurrentHealth;
            nearestTarget.ApplyDamage(Mathf.Max(1, damage), attacker);
            if (beforeHp > 0 && nearestTarget.IsDead && nearestTarget.CurrentHealth <= 0)
                attacker.AddKill();
            attacker.PlayMeleeImpactBodyAudio();
            if (_debugMelee)
            {
                DrawMeleeDebugTargetLine(true, castOrigin, nearestTarget.transform.position + Vector3.up * 1.1f, Color.red, _debugMeleeDrawDuration);
                Debug.Log($"[MeleeDebug:{attacker.name}] damage applied to {nearestTarget.name}; hp {beforeHp} -> {nearestTarget.CurrentHealth}, dist={bestDistance:F2}", attacker);
            }

            return true;
        }

        public bool IsMeleeWeaponItemId(int itemId)
        {
            if (itemId <= 0)
                return false;

            EnsureMeleeWeaponItemCache();
            return _meleeWeaponItemIdSet.Contains(itemId);
        }

        public bool TryPickRandomMeleeWeaponItemId(out int itemId)
        {
            EnsureMeleeWeaponItemCache();
            if (_meleeWeaponItemIds.Count == 0)
            {
                itemId = 0;
                return false;
            }

            itemId = _meleeWeaponItemIds[Random.Range(0, _meleeWeaponItemIds.Count)];
            return true;
        }

        private void EnsureMeleeWeaponItemCache()
        {
            if (_meleeWeaponItemIdsCached)
                return;

            _meleeWeaponItemIdsCached = true;
            _meleeWeaponItemIds.Clear();
            _meleeWeaponItemIdSet.Clear();

            var items = LootItemCatalog.All;
            if (items == null || items.Count == 0)
                return;

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.ItemId <= 0)
                    continue;

                if (!LootItemActionResolver.TryResolveFromPrefab(item, out var action) || action == null)
                    continue;

                if (action is not MeleeAttackItemAction)
                    continue;

                _meleeWeaponItemIds.Add(item.ItemId);
                _meleeWeaponItemIdSet.Add(item.ItemId);
            }
        }

        private static float GetMeleeCastStartOffset(CharacterController attackerCharacterController, float castRadius)
        {
            var capsuleRadius = 0.3f;
            if (attackerCharacterController != null)
                capsuleRadius = Mathf.Max(capsuleRadius, attackerCharacterController.radius);

            return capsuleRadius + castRadius + 0.05f;
        }

        private static bool IsMetalSurface(Collider collider)
        {
            if (collider == null)
                return false;

            var materialName = collider.sharedMaterial != null ? collider.sharedMaterial.name : string.Empty;
            if (!string.IsNullOrEmpty(materialName) && materialName.IndexOf("metal", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            var objectName = collider.gameObject.name;
            return objectName.IndexOf("metal", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void DrawMeleeDebugCast(bool debugMelee, Vector3 origin, Vector3 direction, float range, float radius, Color color, float duration)
        {
            if (!debugMelee)
                return;

            var end = origin + direction * range;
            Debug.DrawLine(origin, end, color, duration);

            DrawDebugRing(origin, direction, radius, color, duration);
            DrawDebugRing(end, direction, radius, color, duration);
            Debug.DrawLine(origin + Vector3.up * radius, end + Vector3.up * radius, color, duration);
            Debug.DrawLine(origin - Vector3.up * radius, end - Vector3.up * radius, color, duration);
        }

        private static void DrawMeleeDebugTargetLine(bool debugMelee, Vector3 from, Vector3 to, Color color, float duration)
        {
            if (!debugMelee)
                return;

            Debug.DrawLine(from, to, color, duration);
        }

        private static void DrawDebugRing(Vector3 center, Vector3 normal, float radius, Color color, float duration)
        {
            var n = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.forward;
            var tangent = Vector3.Cross(n, Vector3.up);
            if (tangent.sqrMagnitude < 0.0001f)
                tangent = Vector3.Cross(n, Vector3.right);
            tangent.Normalize();
            var bitangent = Vector3.Cross(n, tangent).normalized;

            const int segments = 12;
            var prev = center + tangent * radius;
            for (int i = 1; i <= segments; i++)
            {
                var angle = i * Mathf.PI * 2f / segments;
                var point = center + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radius;
                Debug.DrawLine(prev, point, color, duration);
                prev = point;
            }
        }
    }
}
