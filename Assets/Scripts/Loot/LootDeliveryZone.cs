using UnityEngine;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class LootDeliveryZone : MonoBehaviour
    {
        [SerializeField]
        private Collider _zoneCollider;

        public Collider ZoneCollider => _zoneCollider;

        private void Reset()
        {
            _zoneCollider = GetComponent<Collider>();
            if (_zoneCollider != null)
                _zoneCollider.isTrigger = true;
        }

        private void OnValidate()
        {
            if (_zoneCollider == null)
                _zoneCollider = GetComponent<Collider>();

            if (_zoneCollider != null)
                _zoneCollider.isTrigger = true;
        }
    }
}
