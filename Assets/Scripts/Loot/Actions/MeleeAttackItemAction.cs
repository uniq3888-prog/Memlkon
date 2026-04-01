using MimesisClone.Networking;
using UnityEngine;

namespace MimesisClone.Loot.Actions
{
    public sealed class MeleeAttackItemAction : LootItemActionBehaviour
    {
        [SerializeField]
        [Min(1)]
        private int _damage = 25;

        [SerializeField]
        [Min(0.2f)]
        private float _range = 2f;

        [SerializeField]
        [Min(0.05f)]
        private float _radius = 0.35f;

        [SerializeField]
        [Min(0.05f)]
        private float _cooldown = 0.65f;

        [SerializeField]
        private LayerMask _hitMask = ~0;

        public override bool TryExecuteUse(NetworkPlayer owner, int currentState, out int nextState)
        {
            nextState = currentState;
            if (owner == null)
                return false;

            return owner.TryPerformMeleeAttack(_damage, _range, _radius, _cooldown, _hitMask);
        }
    }
}
