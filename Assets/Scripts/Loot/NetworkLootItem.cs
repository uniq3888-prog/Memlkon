using Fusion;
using UnityEngine;

namespace MimesisClone.Loot
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkLootItem : NetworkBehaviour
    {
        [SerializeField]
        private Rigidbody _rigidbody;

        [SerializeField]
        private Collider _collider;

        [Networked]
        public int ItemId { get; private set; }

        [Networked]
        public NetworkBool IsFakeLoot { get; private set; }

        [Networked]
        public int LastCarrierPlayerId { get; private set; } = -1;

        private bool _initialized;

        public bool InitializeItem(int itemId, bool isFakeLoot = false, int ownerPlayerId = -1)
        {
            if (!Object.HasStateAuthority || itemId <= 0)
                return false;

            ItemId = itemId;
            IsFakeLoot = isFakeLoot;
            LastCarrierPlayerId = ownerPlayerId;
            _initialized = true;
            ApplyVisual();
            return true;
        }

        public override void Spawned()
        {
            ResolveReferences();
            ApplyVisual();
        }

        public override void FixedUpdateNetwork()
        {
        }

        public override void Render()
        {
            if (!_initialized && ItemId > 0)
                _initialized = true;

            ApplyVisual();
        }

        public void ApplyDropImpulse(Vector3 impulse)
        {
            if (!Object.HasStateAuthority)
                return;

            ResolveReferences();
            if (_rigidbody == null)
                return;

            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.angularVelocity = Vector3.zero;
            _rigidbody.WakeUp();
            _rigidbody.AddForce(impulse, ForceMode.VelocityChange);
        }

        private void ResolveReferences()
        {
            if (_rigidbody == null)
                _rigidbody = GetComponent<Rigidbody>();

            if (_collider == null)
                _collider = GetComponent<Collider>();
        }

        private void ApplyVisual()
        {
            if (!_initialized || ItemId <= 0)
                return;

            ResolveReferences();
        }
    }
}
