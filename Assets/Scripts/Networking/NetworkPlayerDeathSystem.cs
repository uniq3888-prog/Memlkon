using Fusion;
using System.Collections.Generic;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerDeathSystem : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField]
        [Min(1)]
        private int _maxHealth = 100;

        [Header("Spectator")]
        [SerializeField]
        [Min(1f)]
        private float _spectatorDistance = 4.5f;

        [SerializeField]
        [Min(0.1f)]
        private float _spectatorHeight = 1.65f;

        [SerializeField]
        [Range(0.05f, 1f)]
        private float _spectatorLookSensitivity = 0.2f;

        [SerializeField]
        [Range(-80f, 10f)]
        private float _spectatorMinPitch = -30f;

        [SerializeField]
        [Range(10f, 89f)]
        private float _spectatorMaxPitch = 70f;

        [Header("Ragdoll")]
        [SerializeField]
        private bool _enableRuntimeRagdoll = true;

        [SerializeField]
        private Transform _ragdollRoot;

        [SerializeField]
        [Min(1)]
        private int _ragdollSolverIterations = 6;

        [SerializeField]
        [Min(1)]
        private int _ragdollSolverVelocityIterations = 2;

        [SerializeField]
        private bool _enableRagdollJointProjection = false;

        private readonly List<Rigidbody> _ragdollBodies = new(16);
        private readonly List<Collider> _ragdollColliders = new(16);
        private readonly List<Joint> _ragdollJoints = new(16);

        private NetworkPlayer _spectatorTarget;
        private int _spectatorTargetIndex;
        private float _spectatorYaw;
        private float _spectatorPitch = 18f;
        private bool _hasLocalDeathState;
        private bool _localDeadStateCached;
        private NetworkButtons _deadPreviousButtons;

        private bool _ragdollPrepared;
        private bool _ragdollEnabled;
        private bool _ragdollStateInitialized;
        private bool _ragdollMissingWarningLogged;

        public int MaxHealth => Mathf.Max(1, _maxHealth);

        public string GetSpectatorTargetNickname()
        {
            if (_spectatorTarget == null || !_spectatorTarget.Object.IsValid)
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(_spectatorTarget.PlayerNickname))
                return _spectatorTarget.PlayerNickname;

            return _spectatorTarget.Object.InputAuthority != PlayerRef.None
                ? $"Player {_spectatorTarget.Object.InputAuthority.PlayerId}"
                : "Player";
        }

        public void ResetOnSpawn(int initialSpectatorPitch = 18)
        {
            _spectatorTarget = null;
            _spectatorTargetIndex = 0;
            _spectatorYaw = 0f;
            _spectatorPitch = initialSpectatorPitch;
            _hasLocalDeathState = false;
            _localDeadStateCached = false;
            _deadPreviousButtons = default;
        }

        public void ApplyDeathPresentation(
            NetworkPlayer owner,
            bool isDead,
            int currentHealth,
            GameObject thirdPersonRoot,
            Animator thirdPersonAnimator,
            NetworkCharacterController controller,
            bool thirdPersonDefaultCached,
            Quaternion thirdPersonDefaultLocalRotation)
        {
            if (owner == null || thirdPersonRoot == null)
                return;

            var dead = isDead && currentHealth <= 0;
            if (dead)
            {
                if (thirdPersonRoot != owner.gameObject)
                    thirdPersonRoot.SetActive(true);
                if (thirdPersonAnimator != null)
                    thirdPersonAnimator.enabled = false;
                if (controller != null)
                    controller.enabled = false;

                if (_enableRuntimeRagdoll)
                {
                    InitializeRagdoll(owner, thirdPersonRoot);
                    SetRagdollEnabled(controller, true);
                }
                else if (thirdPersonDefaultCached && thirdPersonRoot != owner.gameObject)
                {
                    thirdPersonRoot.transform.localRotation = Quaternion.Euler(90f, thirdPersonDefaultLocalRotation.eulerAngles.y, thirdPersonDefaultLocalRotation.eulerAngles.z);
                }

                var renderers = owner.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].enabled = true;
                return;
            }

            if (thirdPersonAnimator != null)
                thirdPersonAnimator.enabled = true;
            if (_enableRuntimeRagdoll)
            {
                InitializeRagdoll(owner, thirdPersonRoot);
                SetRagdollEnabled(controller, false);
            }
            else if (controller != null && (!_ragdollPrepared || !_ragdollEnabled))
            {
                controller.enabled = true;
            }

            if (thirdPersonDefaultCached && thirdPersonRoot != owner.gameObject)
                thirdPersonRoot.transform.localRotation = thirdPersonDefaultLocalRotation;
        }

        public void HandleLocalDeathState(NetworkRunner runner, bool hasInputAuthority, bool isDead, int currentHealth, bool matchWon)
        {
            if (!hasInputAuthority || runner == null)
                return;

            var effectiveDead = isDead && currentHealth <= 0;
            var shouldTransmitVoice = true;
            var useDeadOnlyRouting = effectiveDead && !matchWon;
            if (!_hasLocalDeathState || _localDeadStateCached != effectiveDead)
            {
                var bridge = runner.GetComponent<FusionSessionBridge>();
                bridge?.Session?.SetLocalVoiceTransmissionEnabled(shouldTransmitVoice);
                bridge?.Session?.SetLocalVoiceSpectatorRouting(useDeadOnlyRouting);
                _hasLocalDeathState = true;
                _localDeadStateCached = effectiveDead;

                if (!effectiveDead)
                    _spectatorTarget = null;
            }
            else
            {
                var bridge = runner.GetComponent<FusionSessionBridge>();
                bridge?.Session?.SetLocalVoiceTransmissionEnabled(shouldTransmitVoice);
                bridge?.Session?.SetLocalVoiceSpectatorRouting(useDeadOnlyRouting);
            }
        }

        public void ProcessDeadInput(
            NetworkPlayer owner,
            PlayerInputData input,
            bool hasInputAuthority,
            NetworkRunner runner,
            Camera playerCamera,
            LayerMask spectatorCollisionMask)
        {
            if (owner == null || !hasInputAuthority)
                return;

            var pressed = input.Buttons.GetPressed(_deadPreviousButtons);
            _deadPreviousButtons = input.Buttons;

            if (pressed.IsSet((int)PlayerActionButtons.SpectateNext))
                SelectSpectatorTarget(owner, runner, +1);

            if (pressed.IsSet((int)PlayerActionButtons.SpectatePrevious))
                SelectSpectatorTarget(owner, runner, -1);

            UpdateSpectatorCamera(owner, runner, input, playerCamera, spectatorCollisionMask);
        }

        public void SelectSpectatorTarget(NetworkPlayer owner, NetworkRunner runner, int direction, bool forceFirst = false)
        {
            if (owner == null || runner == null)
                return;

            var living = new List<NetworkPlayer>(8);
            foreach (var playerRef in runner.ActivePlayers)
            {
                var playerObject = runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    continue;

                var candidate = playerObject.GetComponent<NetworkPlayer>();
                if (candidate == null || candidate == owner || candidate.IsDead || candidate.IsNpc)
                    continue;

                living.Add(candidate);
            }

            if (living.Count == 0)
            {
                _spectatorTarget = null;
                _spectatorTargetIndex = 0;
                return;
            }

            if (forceFirst || _spectatorTarget == null)
            {
                _spectatorTargetIndex = 0;
                _spectatorTarget = living[0];
                return;
            }

            var currentIndex = living.IndexOf(_spectatorTarget);
            if (currentIndex < 0)
                currentIndex = 0;

            var nextIndex = currentIndex + Mathf.Clamp(direction, -1, 1);
            if (nextIndex < 0)
                nextIndex = living.Count - 1;
            else if (nextIndex >= living.Count)
                nextIndex = 0;

            _spectatorTargetIndex = nextIndex;
            _spectatorTarget = living[_spectatorTargetIndex];
        }

        private void UpdateSpectatorCamera(
            NetworkPlayer owner,
            NetworkRunner runner,
            PlayerInputData input,
            Camera playerCamera,
            LayerMask spectatorCollisionMask)
        {
            if (owner == null || runner == null || playerCamera == null)
                return;

            playerCamera.gameObject.SetActive(true);
            _spectatorYaw += input.Look.x * _spectatorLookSensitivity;
            _spectatorPitch = Mathf.Clamp(_spectatorPitch - input.Look.y * _spectatorLookSensitivity, _spectatorMinPitch, _spectatorMaxPitch);

            if (_spectatorTarget == null || !_spectatorTarget.Object.IsValid || _spectatorTarget.IsDead)
                SelectSpectatorTarget(owner, runner, +1, true);

            if (_spectatorTarget == null)
                return;

            var lookAt = _spectatorTarget.transform.position + Vector3.up * _spectatorHeight;
            var orbitRotation = Quaternion.Euler(_spectatorPitch, _spectatorYaw, 0f);
            var desiredPosition = lookAt + orbitRotation * new Vector3(0f, 0f, -_spectatorDistance);

            if (Physics.Linecast(lookAt, desiredPosition, out var hit, spectatorCollisionMask, QueryTriggerInteraction.Ignore))
                desiredPosition = hit.point + (lookAt - desiredPosition).normalized * 0.2f;

            var cameraTransform = playerCamera.transform;
            cameraTransform.position = desiredPosition;
            cameraTransform.rotation = Quaternion.LookRotation((lookAt - desiredPosition).normalized, Vector3.up);
        }

        private void InitializeRagdoll(
            NetworkPlayer owner,
            GameObject thirdPersonRoot)
        {
            if (_ragdollPrepared)
                return;

            _ragdollBodies.Clear();
            _ragdollColliders.Clear();
            _ragdollJoints.Clear();

            var root = ResolveRagdollRoot(owner.transform, thirdPersonRoot != null ? thirdPersonRoot.transform : null);
            if (root == null)
            {
                LogMissingRagdollSetup();
                return;
            }

            var ownerRigidbody = owner.GetComponent<Rigidbody>();

            var bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                var rb = bodies[i];
                if (rb == null || rb == ownerRigidbody)
                    continue;

                rb.solverIterations = Mathf.Max(1, _ragdollSolverIterations);
                rb.solverVelocityIterations = Mathf.Max(1, _ragdollSolverVelocityIterations);
                _ragdollBodies.Add(rb);
            }

            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null || col is CharacterController)
                    continue;

                if (col.transform == owner.transform)
                    continue;

                _ragdollColliders.Add(col);
            }

            var joints = root.GetComponentsInChildren<Joint>(true);
            for (int i = 0; i < joints.Length; i++)
            {
                var joint = joints[i];
                if (joint == null)
                    continue;

                if (_enableRagdollJointProjection)
                {
                    if (joint is CharacterJoint characterJoint)
                        characterJoint.enableProjection = true;
                    else if (joint is ConfigurableJoint configurableJoint)
                        configurableJoint.projectionMode = JointProjectionMode.PositionAndRotation;
                }

                _ragdollJoints.Add(joint);
            }

            if (_ragdollBodies.Count == 0 || _ragdollColliders.Count == 0)
            {
                LogMissingRagdollSetup();
                return;
            }

            _ragdollPrepared = true;
            SetRagdollEnabled(owner.GetComponent<NetworkCharacterController>(), false);
        }

        private void SetRagdollEnabled(NetworkCharacterController controller, bool enabled)
        {
            if (!_ragdollPrepared)
                return;

            if (_ragdollStateInitialized && _ragdollEnabled == enabled)
                return;

            _ragdollStateInitialized = true;
            _ragdollEnabled = enabled;

            for (int i = 0; i < _ragdollJoints.Count; i++)
            {
                var joint = _ragdollJoints[i];
                if (joint != null)
                    joint.enableCollision = enabled;
            }

            for (int i = 0; i < _ragdollColliders.Count; i++)
            {
                var col = _ragdollColliders[i];
                if (col != null)
                    col.enabled = enabled;
            }

            for (int i = 0; i < _ragdollBodies.Count; i++)
            {
                var rb = _ragdollBodies[i];
                if (rb == null)
                    continue;

                if (enabled)
                {
                    rb.isKinematic = false;
                    rb.detectCollisions = true;
                    var inheritedVelocity = controller != null ? controller.Velocity : Vector3.zero;
                    if (inheritedVelocity.sqrMagnitude < 0.0001f)
                        inheritedVelocity = Vector3.down * 0.15f;

                    rb.linearVelocity = inheritedVelocity;
                    rb.WakeUp();
                }
                else
                {
                    if (!rb.isKinematic)
                    {
                        rb.linearVelocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }

                    rb.isKinematic = true;
                    rb.detectCollisions = false;
                    rb.Sleep();
                }
            }

            if (controller != null)
                controller.enabled = !enabled;
        }

        private void LogMissingRagdollSetup()
        {
            if (_ragdollMissingWarningLogged)
                return;

            _ragdollMissingWarningLogged = true;
            Debug.LogWarning($"[{nameof(NetworkPlayer)}] Ragdoll is enabled, but no prepared ragdoll was found. Add a configured RagdollRoot with Rigidbody/Collider/Joint hierarchy.");
        }

        private Transform ResolveRagdollRoot(Transform ownerTransform, Transform thirdPersonRoot)
        {
            if (_ragdollRoot != null)
                return _ragdollRoot;

            if (thirdPersonRoot != null)
                _ragdollRoot = thirdPersonRoot.Find("RagdollRoot");

            if (_ragdollRoot == null && ownerTransform != null)
                _ragdollRoot = ownerTransform.Find("RagdollRoot");

            return _ragdollRoot;
        }
    }
}
