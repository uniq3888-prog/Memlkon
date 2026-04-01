using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public class PlayerHeadBob : MonoBehaviour
    {
        [Header("Head Bob Settings")]
        [SerializeField] private float bobSpeed = 14f;
        [SerializeField] private float bobAmount = 0.05f;
        [SerializeField] private float bobHorizontalAmount = 0.02f;
        [SerializeField] private float bobSmoothTransition = 12f;
        [SerializeField] private bool enableHeadBob = true;

        [Header("Optional: Manual Camera Override")]
        [SerializeField] private Transform cameraOverride;

        private CharacterController _characterController;
        private Transform _cameraTransform;
        private NetworkObject _networkObject;
        private NetworkPlayer _networkPlayer;

        private float _timer;
        private Vector3 _originalCameraPosition;
        private bool _isInitialized;
        private bool _wasMovingLastFrame;
        private bool _missingCameraLogged;

        private Vector3 _lastPosition;
        private float _currentMovementSpeed;
        private const float MovementThreshold = 0.01f;

        public float HeadBobTimer => _timer;
        public bool IsPlayerMoving => _currentMovementSpeed > MovementThreshold && _characterController != null && _characterController.isGrounded;
        public float MovementSpeed => _currentMovementSpeed;
        public bool IsHeadBobActive => enableHeadBob && _isInitialized;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();
            _networkObject = GetComponent<NetworkObject>();
            _networkPlayer = GetComponent<NetworkPlayer>();

            if (cameraOverride != null)
            {
                _cameraTransform = cameraOverride;
            }
            else
            {
                FindCameraTransform();
            }

        }

        private void Start()
        {
            InitializeHeadBob();
        }

        private void LateUpdate()
        {
            if (_networkObject != null && !_networkObject.HasInputAuthority)
                return;

            if (_networkPlayer != null && _networkPlayer.IsDead)
                return;

            if (_cameraTransform == null)
            {
                if (cameraOverride != null)
                    _cameraTransform = cameraOverride;
                else
                    FindCameraTransform();

                if (_cameraTransform == null)
                {
                    if (!_missingCameraLogged)
                    {
                        _missingCameraLogged = true;
                        Debug.LogWarning("PlayerHeadBob: Camera transform not found for local player. Assign cameraOverride or ensure camera is a child of Player.");
                    }
                    return;
                }

                InitializeHeadBob();
            }

            if (!_isInitialized || !enableHeadBob)
                return;

            UpdateMovementDetection();
            ApplyHeadBob();
        }

        private void FindCameraTransform()
        {
            if (transform.childCount > 0)
            {
                var firstChild = transform.GetChild(0);
                if (firstChild.GetComponent<Camera>() != null)
                {
                    _cameraTransform = firstChild;
                    return;
                }
            }

            if (Camera.main != null && Camera.main.transform.IsChildOf(transform))
                _cameraTransform = Camera.main.transform;
        }

        private void InitializeHeadBob()
        {
            if (_cameraTransform == null)
                return;

            _originalCameraPosition = _cameraTransform.localPosition;
            _lastPosition = transform.position;
            _isInitialized = true;
        }

        private void UpdateMovementDetection()
        {
            var currentPosition = transform.position;
            var deltaPosition = currentPosition - _lastPosition;
            deltaPosition.y = 0f;

            _currentMovementSpeed = deltaPosition.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            _lastPosition = currentPosition;
        }

        private void ApplyHeadBob()
        {
            var isMoving = _currentMovementSpeed > MovementThreshold && _characterController != null && _characterController.isGrounded;

            if (isMoving)
            {
                _timer += Time.deltaTime * bobSpeed;

                var speedMultiplier = Mathf.Clamp01(_currentMovementSpeed / 5f);
                var yOffset = Mathf.Sin(_timer) * bobAmount * speedMultiplier;
                var xOffset = Mathf.Cos(_timer * 0.5f) * bobHorizontalAmount * speedMultiplier;

                var targetPosition = _originalCameraPosition + new Vector3(xOffset, yOffset, 0f);
                _cameraTransform.localPosition = Vector3.Lerp(_cameraTransform.localPosition, targetPosition, Time.deltaTime * bobSmoothTransition);

                _wasMovingLastFrame = true;
            }
            else
            {
                SmoothReturnToOrigin();

                if (_wasMovingLastFrame)
                {
                    _timer = 0f;
                    _wasMovingLastFrame = false;
                }
            }
        }

        private void SmoothReturnToOrigin()
        {
            _cameraTransform.localPosition = Vector3.Lerp(
                _cameraTransform.localPosition,
                _originalCameraPosition,
                Time.deltaTime * bobSmoothTransition);
        }

        public void SetHeadBobEnabled(bool enabled)
        {
            enableHeadBob = enabled;

            if (!enabled)
                SmoothReturnToOrigin();
        }

        public void SetBobIntensity(float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            bobAmount = 0.05f * intensity;
            bobHorizontalAmount = 0.02f * intensity;
        }

        public void ResetCameraPosition()
        {
            if (_cameraTransform != null && _isInitialized)
            {
                _cameraTransform.localPosition = _originalCameraPosition;
                _timer = 0f;
            }
        }

        private void OnValidate()
        {
            bobSpeed = Mathf.Clamp(bobSpeed, 1f, 30f);
            bobAmount = Mathf.Clamp(bobAmount, 0f, 0.2f);
            bobHorizontalAmount = Mathf.Clamp(bobHorizontalAmount, 0f, 0.1f);
            bobSmoothTransition = Mathf.Clamp(bobSmoothTransition, 1f, 30f);
        }
    }
}
