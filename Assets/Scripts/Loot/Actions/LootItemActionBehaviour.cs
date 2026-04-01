using UnityEngine;
using MimesisClone.Networking;

namespace MimesisClone.Loot.Actions
{
    public abstract class LootItemActionBehaviour : MonoBehaviour
    {
        public virtual bool TryExecuteUse(NetworkPlayer owner, int currentState, out int nextState)
        {
            nextState = HandleUse(currentState);
            return nextState != currentState;
        }

        public virtual int HandleUse(int currentState)
        {
            return currentState;
        }

        public virtual void ApplyState(int state)
        {
        }
    }
}
