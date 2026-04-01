using UnityEngine;

namespace MimesisClone.Loot.Actions
{
    public class FlashlightItemAction : LootItemActionBehaviour
    {
        [SerializeField]
        private GameObject _targetLight;

        public override int HandleUse(int currentState)
        {
            return currentState == 0 ? 1 : 0;
        }

        public override bool TryExecuteUse(MimesisClone.Networking.NetworkPlayer owner, int currentState, out int nextState)
        {
            var changed = base.TryExecuteUse(owner, currentState, out nextState);
            if (changed && owner != null)
                owner.PlayFlashlightToggleAudio(nextState != 0);
            return changed;
        }

        public override void ApplyState(int state)
        {
            if (_targetLight == null)
                return;

            _targetLight.SetActive(state != 0);
        }
    }
}
