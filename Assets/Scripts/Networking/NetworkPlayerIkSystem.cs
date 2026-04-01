using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerIkSystem : MonoBehaviour
    {
        [SerializeField]
        [Range(0f, 1f)]
        private float _rightHandIkPositionWeight = 1f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _rightHandIkRotationWeight = 1f;

        [SerializeField]
        private Vector3 _rightHandIkPositionOffset = Vector3.zero;

        public void ApplyRightHandIk(Animator animator, Transform heldItemPivot)
        {
            if (animator == null || heldItemPivot == null)
                return;

            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _rightHandIkPositionWeight);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _rightHandIkRotationWeight);
            var ikPosition = heldItemPivot.TransformPoint(_rightHandIkPositionOffset);
            animator.SetIKPosition(AvatarIKGoal.RightHand, ikPosition);
            animator.SetIKRotation(AvatarIKGoal.RightHand, heldItemPivot.rotation);
        }
    }
}
