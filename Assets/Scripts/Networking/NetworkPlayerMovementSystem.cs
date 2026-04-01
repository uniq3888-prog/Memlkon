using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerMovementSystem : MonoBehaviour
    {
        [SerializeField]
        private float _lookSensitivity = 2f;

        [SerializeField]
        [Min(1f)]
        private float _runForwardMultiplier = 1.7f;

        public void Simulate(
            NetworkPlayer owner,
            NetworkCharacterController controller,
            Transform cameraPivot,
            PlayerInputData input,
            bool hasStateAuthority,
            bool hasInputAuthority,
            float baseMaxSpeed,
            ref float yaw,
            ref float pitch,
            out bool isRunning)
        {
            isRunning = false;
            if (owner == null || controller == null)
                return;

            if (hasStateAuthority || hasInputAuthority)
            {
                yaw = Mathf.Repeat(yaw + input.Look.x * _lookSensitivity, 360f);
                pitch = Mathf.Clamp(pitch - input.Look.y * _lookSensitivity, -80f, 80f);
            }

            owner.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (hasInputAuthority && cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            var move = new Vector3(input.Move.x, 0f, input.Move.y);
            var runForward = input.IsRunning && input.Move.y > 0f;
            var runBlend = 0f;
            if (runForward)
            {
                var forwardFactor = Mathf.Clamp01(input.Move.y);
                var strafeFactor = Mathf.Clamp01(Mathf.Abs(input.Move.x));
                runBlend = forwardFactor * Mathf.Lerp(1f, 0.5f, strafeFactor);
            }

            var speedMultiplier = Mathf.Lerp(1f, Mathf.Max(1f, _runForwardMultiplier), runBlend);
            isRunning = runBlend > 0.01f;
            controller.maxSpeed = Mathf.Max(0.01f, baseMaxSpeed) * speedMultiplier;

            var worldMove = owner.transform.TransformDirection(move);
            controller.Move(worldMove);
        }
    }
}
