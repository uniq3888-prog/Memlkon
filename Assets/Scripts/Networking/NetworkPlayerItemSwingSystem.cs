using MimesisClone.Loot;
using MimesisClone.Loot.Actions;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerItemSwingSystem : MonoBehaviour
    {
        [Header("Item Swing")]
        [SerializeField]
        [Min(0.01f)]
        private float _itemSwingWindupDuration = 0.09f;

        [SerializeField]
        [Min(0.01f)]
        private float _itemSwingStrikeDuration = 0.12f;

        [SerializeField]
        [Min(0.01f)]
        private float _itemSwingRecoverDuration = 0.14f;

        [SerializeField]
        private Transform _itemSwingWindupPoint;

        [SerializeField]
        private Transform _itemSwingStrikePoint;

        [SerializeField]
        private bool _drawItemSwingGizmo = true;

        [SerializeField]
        [Min(0.01f)]
        private float _itemSwingGizmoStickLength = 0.35f;

        private int _lastRenderedUseActionSequence = -1;
        private int _pendingItemSwingCount;
        private float _itemSwingPhaseStartedAt = -1f;
        private Vector3 _itemSwingCurrentLocalPosition = Vector3.zero;
        private Quaternion _itemSwingCurrentLocalRotation = Quaternion.identity;
        private ItemSwingPhase _itemSwingPhase;

        private enum ItemSwingPhase
        {
            Idle = 0,
            Windup = 1,
            Strike = 2,
            Recover = 3
        }

        public void Reset(int lastUseActionSequence)
        {
            _lastRenderedUseActionSequence = lastUseActionSequence;
            _pendingItemSwingCount = 0;
            _itemSwingPhase = ItemSwingPhase.Idle;
            _itemSwingPhaseStartedAt = -1f;
            _itemSwingCurrentLocalPosition = Vector3.zero;
            _itemSwingCurrentLocalRotation = Quaternion.identity;
        }

        public void Tick(
            bool isDead,
            int currentHealth,
            int lastUseActionSequence,
            bool canAnimateActiveItemSwing)
        {
            if (isDead && currentHealth <= 0)
            {
                _pendingItemSwingCount = 0;
                _itemSwingPhase = ItemSwingPhase.Idle;
                _itemSwingPhaseStartedAt = -1f;
                _itemSwingCurrentLocalPosition = Vector3.zero;
                _itemSwingCurrentLocalRotation = Quaternion.identity;
                _lastRenderedUseActionSequence = lastUseActionSequence;
                return;
            }

            if (_lastRenderedUseActionSequence < 0)
                _lastRenderedUseActionSequence = lastUseActionSequence;

            var sequenceDelta = lastUseActionSequence - _lastRenderedUseActionSequence;
            if (sequenceDelta > 0)
            {
                if (canAnimateActiveItemSwing)
                    _pendingItemSwingCount = Mathf.Min(3, _pendingItemSwingCount + sequenceDelta);

                _lastRenderedUseActionSequence = lastUseActionSequence;
            }

            if (_itemSwingPhase == ItemSwingPhase.Idle)
            {
                if (_pendingItemSwingCount <= 0)
                {
                    _itemSwingCurrentLocalPosition = Vector3.zero;
                    _itemSwingCurrentLocalRotation = Quaternion.identity;
                    return;
                }

                _pendingItemSwingCount--;
                _itemSwingPhase = ItemSwingPhase.Windup;
                _itemSwingPhaseStartedAt = Time.time;
            }

            var windupPosePos = _itemSwingWindupPoint != null ? _itemSwingWindupPoint.localPosition : Vector3.zero;
            var windupPoseRot = _itemSwingWindupPoint != null ? _itemSwingWindupPoint.localRotation : Quaternion.identity;
            var strikePosePos = _itemSwingStrikePoint != null ? _itemSwingStrikePoint.localPosition : Vector3.zero;
            var strikePoseRot = _itemSwingStrikePoint != null ? _itemSwingStrikePoint.localRotation : Quaternion.identity;

            if (_itemSwingPhase == ItemSwingPhase.Windup)
            {
                var duration = Mathf.Max(0.01f, _itemSwingWindupDuration);
                var t = Mathf.Clamp01((Time.time - _itemSwingPhaseStartedAt) / duration);
                _itemSwingCurrentLocalPosition = Vector3.Lerp(Vector3.zero, windupPosePos, t);
                _itemSwingCurrentLocalRotation = Quaternion.Slerp(Quaternion.identity, windupPoseRot, t);
                if (t >= 1f)
                {
                    _itemSwingPhase = ItemSwingPhase.Strike;
                    _itemSwingPhaseStartedAt = Time.time;
                }

                return;
            }

            if (_itemSwingPhase == ItemSwingPhase.Strike)
            {
                var duration = Mathf.Max(0.01f, _itemSwingStrikeDuration);
                var t = Mathf.Clamp01((Time.time - _itemSwingPhaseStartedAt) / duration);
                _itemSwingCurrentLocalPosition = Vector3.Lerp(windupPosePos, strikePosePos, t);
                _itemSwingCurrentLocalRotation = Quaternion.Slerp(windupPoseRot, strikePoseRot, t);
                if (t >= 1f)
                {
                    _itemSwingPhase = ItemSwingPhase.Recover;
                    _itemSwingPhaseStartedAt = Time.time;
                }

                return;
            }

            var recoverDuration = Mathf.Max(0.01f, _itemSwingRecoverDuration);
            var recoverT = Mathf.Clamp01((Time.time - _itemSwingPhaseStartedAt) / recoverDuration);
            _itemSwingCurrentLocalPosition = Vector3.Lerp(strikePosePos, Vector3.zero, recoverT);
            _itemSwingCurrentLocalRotation = Quaternion.Slerp(strikePoseRot, Quaternion.identity, recoverT);
            if (recoverT >= 1f)
            {
                _itemSwingPhase = ItemSwingPhase.Idle;
                _itemSwingPhaseStartedAt = -1f;
                _itemSwingCurrentLocalPosition = Vector3.zero;
                _itemSwingCurrentLocalRotation = Quaternion.identity;
            }
        }

        public void ApplyToPivot(Transform heldItemPivot, bool heldItemPivotDefaultCached, Vector3 heldItemPivotDefaultLocalPosition, Quaternion heldItemPivotDefaultLocalRotation)
        {
            if (heldItemPivot == null || !heldItemPivotDefaultCached)
                return;

            heldItemPivot.localPosition = heldItemPivotDefaultLocalPosition + _itemSwingCurrentLocalPosition;
            heldItemPivot.localRotation = heldItemPivotDefaultLocalRotation * _itemSwingCurrentLocalRotation;
        }

        public void DrawGizmos(
            Transform ownerTransform,
            Transform heldItemPivot)
        {
            if (!_drawItemSwingGizmo || ownerTransform == null)
                return;

            var pivot = heldItemPivot;
            if (pivot == null)
                pivot = ownerTransform.Find("CameraPivot/HeldItemPivot");
            if (pivot == null)
                pivot = ownerTransform.Find("HeldItemPivot");
            if (pivot == null)
                return;

#if UNITY_EDITOR
            var selected = Selection.activeTransform;
            if (selected == null)
                return;

            var windup = _itemSwingWindupPoint != null ? _itemSwingWindupPoint : pivot.Find("SwingWindupPoint");
            var strike = _itemSwingStrikePoint != null ? _itemSwingStrikePoint : pivot.Find("SwingStrikePoint");
            var selectedRelevant = selected == ownerTransform
                                   || selected == pivot
                                   || selected == windup
                                   || selected == strike
                                   || selected.IsChildOf(pivot);
            if (!selectedRelevant)
                return;
#else
            var windup = _itemSwingWindupPoint != null ? _itemSwingWindupPoint : pivot.Find("SwingWindupPoint");
            var strike = _itemSwingStrikePoint != null ? _itemSwingStrikePoint : pivot.Find("SwingStrikePoint");
#endif

            if (windup != null)
                DrawSwingStickGizmo(windup, new Color(1f, 0.75f, 0.2f, 0.95f), _itemSwingGizmoStickLength);

            if (strike != null)
                DrawSwingStickGizmo(strike, new Color(1f, 0.2f, 0.2f, 0.95f), _itemSwingGizmoStickLength);
        }

        public void ResolveSwingPoints(Transform heldItemPivot)
        {
            if (heldItemPivot == null)
                return;

            if (_itemSwingWindupPoint == null)
                _itemSwingWindupPoint = heldItemPivot.Find("SwingWindupPoint");

            if (_itemSwingStrikePoint == null)
                _itemSwingStrikePoint = heldItemPivot.Find("SwingStrikePoint");
        }

        public bool CanAnimateActiveItemSwing(GameObject heldItemVisual, int itemId)
        {
            if (itemId <= 0)
                return false;

            if (heldItemVisual != null)
                return heldItemVisual.GetComponentInChildren<MeleeAttackItemAction>(true) != null;

            if (!LootItemCatalog.TryGet(itemId, out var itemData) || itemData == null)
                return false;

            if (!LootItemActionResolver.TryResolveFromPrefab(itemData, out var actionBehaviour) || actionBehaviour == null)
                return false;

            return actionBehaviour is MeleeAttackItemAction;
        }

        private static void DrawSwingStickGizmo(Transform pose, Color color, float stickLength)
        {
            if (pose == null)
                return;

            var worldPosition = pose.position;
            var worldRotation = pose.rotation;

            Gizmos.color = color;
            var forward = worldRotation * Vector3.forward;
            var len = Mathf.Max(0.01f, stickLength);
            var start = worldPosition - forward * (len * 0.5f);
            var end = worldPosition + forward * (len * 0.5f);
            Gizmos.DrawLine(start, end);
        }
    }
}
