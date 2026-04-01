using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerAnimationEvents : MonoBehaviour
    {
        [SerializeField]
        private NetworkPlayer _owner;

        public void SetOwner(NetworkPlayer owner)
        {
            _owner = owner;
        }

        private void Awake()
        {
            if (_owner == null)
                _owner = GetComponentInParent<NetworkPlayer>();
        }

        private void OnValidate()
        {
            if (_owner == null)
                _owner = GetComponentInParent<NetworkPlayer>();
        }

        // Animation Event hook: called from locomotion clips.
        public void Step()
        {
            _owner?.HandleAnimationStepEvent();
        }

        // Optional variant if clips pass foot index (0/1).
        public void Step(int footId)
        {
            _owner?.HandleAnimationStepEvent(footId);
        }
    }
}
