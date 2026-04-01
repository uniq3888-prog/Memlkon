using UnityEngine;

namespace MimesisClone.Audio
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class AmbientZoneTrigger : MonoBehaviour
    {
        [SerializeField]
        private AmbientAudioSystem _audioSystem;

        [SerializeField]
        private ZoneAcousticEffectsSystem _acousticEffectsSystem;

        [SerializeField]
        private AmbientZoneType _zoneType = AmbientZoneType.Street;

        [SerializeField]
        private bool _setFallbackZoneOnExit;

        [SerializeField]
        private AmbientZoneType _fallbackZoneOnExit = AmbientZoneType.Street;

        private Collider _triggerCollider;
        private bool _listenerInside;
        private Transform _resolvedListener;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null)
                col.isTrigger = true;

            _triggerCollider = col;
        }

        private void Update()
        {
            CacheCollider();
            if (_triggerCollider == null)
                return;

            var listener = ResolveListener();
            if (listener == null)
                return;

            if (_resolvedListener != listener)
            {
                _resolvedListener = listener;
                _audioSystem?.SetListener(listener);
                _acousticEffectsSystem?.SetListener(listener);
            }

            var inside = IsPointInside(listener.position);
            if (inside == _listenerInside)
                return;

            _listenerInside = inside;
            if (inside)
                ApplyZone(listener, _zoneType);
            else if (_setFallbackZoneOnExit)
                ApplyZone(listener, _fallbackZoneOnExit);
        }

        private void OnValidate()
        {
            var col = GetComponent<Collider>();
            if (col != null)
                col.isTrigger = true;

            _triggerCollider = col;
        }

        private void CacheCollider()
        {
            if (_triggerCollider == null)
                _triggerCollider = GetComponent<Collider>();
        }

        private Transform ResolveListener()
        {
            if (_audioSystem != null && _audioSystem.Listener != null)
                return _audioSystem.Listener;

            if (_acousticEffectsSystem != null && _acousticEffectsSystem.Listener != null)
                return _acousticEffectsSystem.Listener;

            if (Camera.main != null)
                return Camera.main.transform;

            return null;
        }

        private void ApplyZone(Transform listener, AmbientZoneType zone)
        {
            if (listener == null)
                return;

            _audioSystem?.SetListener(listener);
            _audioSystem?.SetZone(zone);
            _acousticEffectsSystem?.SetListener(listener);
            _acousticEffectsSystem?.SetZone(zone);
        }

        private bool IsPointInside(Vector3 point)
        {
            if (_triggerCollider == null)
                return false;

            var closestPoint = _triggerCollider.ClosestPoint(point);
            return (closestPoint - point).sqrMagnitude <= 0.0001f;
        }
    }
}
