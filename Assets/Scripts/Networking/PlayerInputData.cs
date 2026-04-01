using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    public enum PlayerActionButtons
    {
        Pickup = 0,
        Drop = 1,
        UseItemAction = 2,
        SpectateNext = 3,
        SpectatePrevious = 4
    }

    public struct PlayerInputData : INetworkInput
    {
        public Vector2 Move;
        public Vector2 Look;
        public NetworkButtons Buttons;
        public NetworkBool IsRunning;
        public int SelectedSlot;
        public int SlotDelta;
    }
}
