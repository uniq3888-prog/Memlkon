using Fusion;
using MimesisClone.Loot;
using MimesisClone.Loot.Actions;
using MimesisClone.Services;
using System;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkCharacterController))]
    [RequireComponent(typeof(NetworkPlayerMeleeSystem))]
    [RequireComponent(typeof(NetworkPlayerDeathSystem))]
    [RequireComponent(typeof(NetworkPlayerItemSwingSystem))]
    [RequireComponent(typeof(NetworkPlayerMovementSystem))]
    [RequireComponent(typeof(NetworkPlayerIkSystem))]
    [RequireComponent(typeof(NetworkPlayerInventorySystem))]
    public class NetworkPlayer : NetworkBehaviour
    {
        public static event Action<NetworkPlayer, int> LootPickedUp;
        public static event Action<NetworkPlayer, NetworkPlayer> PlayerKilled;
        public event Action<NetworkPlayer, int> Damaged;

        [SerializeField]
        private Transform _cameraPivot;

        [SerializeField]
        private Camera _playerCamera;

        [SerializeField]
        private GameObject _thirdPersonRoot;

        [SerializeField]
        private Animator _thirdPersonAnimator;

        [Header("Systems")]
        [SerializeField]
        private NetworkPlayerMeleeSystem _meleeSystem;

        [SerializeField]
        private NetworkPlayerDeathSystem _deathSystem;

        [SerializeField]
        private NetworkPlayerItemSwingSystem _itemSwingSystem;

        [SerializeField]
        private NetworkPlayerMovementSystem _movementSystem;

        [SerializeField]
        private NetworkPlayerIkSystem _ikSystem;

        [SerializeField]
        private NetworkPlayerInventorySystem _inventorySystem;

        [SerializeField]
        private NetworkPlayerAudioSystem _audioSystem;

        private NetworkCharacterController _controller;
        private CharacterController _characterController;
        private INetworkPlayerInputSource _inputSource;
        private Transform _heldItemPivot;
        private Vector3 _heldItemPivotDefaultLocalPosition = Vector3.zero;
        private Quaternion _heldItemPivotDefaultLocalRotation = Quaternion.identity;
        private bool _heldItemPivotDefaultCached;
        private GameObject _heldItemVisual;
        private int _heldVisualItemId = -1;
        private int _heldVisualSlot = -1;
        private float _baseMaxSpeed;
        private Quaternion _thirdPersonDefaultLocalRotation = Quaternion.identity;
        private bool _thirdPersonDefaultCached;
        private const int InventorySize = 4;
        private int _lastStepFrame = -1;
        private float _lastStepTime = -999f;
        private int _lastRenderedAudioUseActionSequence = -1;
        private int _lastRenderedAudioHealth = -1;
        private int _lastRenderedMeleeSurfaceImpactSequence = -1;
        private int _lastRenderedFlashlightItemId = -1;
        private int _lastRenderedFlashlightSlot = -1;
        private int _lastRenderedFlashlightState;
        private bool _flashlightAudioStateInitialized;
        private bool _nicknameRequested;

        [SerializeField]
        [Min(0.01f)]
        private float _minStepEventInterval = 0.1f;

        [Networked]
        private float Yaw { get; set; }

        [Networked]
        private float Pitch { get; set; }

        [Networked]
        public int ActiveSlot { get; private set; }

        [Networked]
        public NetworkBool IsRunning { get; private set; }

        [Networked]
        public NetworkBool IsNpc { get; private set; }

        [Networked]
        public int LastUseActionSequence { get; private set; }

        [Networked]
        public int LastMeleeSurfaceImpactSequence { get; private set; }

        [Networked]
        public int LastMeleeSurfaceImpactType { get; private set; }

        [Networked]
        public int CurrentHealth { get; private set; }

        [Networked]
        public NetworkBool IsDead { get; private set; }

        [Networked]
        public int KillCount { get; private set; }

        [Networked]
        public int DeliveredValue { get; private set; }

        [Networked]
        public int DeliveredItemCount { get; private set; }

        [Networked]
        public int MatchTargetValue { get; private set; }

        [Networked]
        public int MatchDeliveredValue { get; private set; }

        [Networked]
        public NetworkBool MatchWon { get; private set; }

        [Networked]
        public float MatchExitMenuAt { get; private set; }

        [Networked, Capacity(24)]
        public string PlayerNickname { get; private set; }

        [Networked]
        public int MimicSourcePlayerId { get; private set; }

        [Networked]
        private NetworkButtons PreviousButtons { get; set; }

        [Networked, Capacity(InventorySize)]
        private NetworkArray<int> InventorySlots => default;

        [Networked, Capacity(InventorySize)]
        private NetworkArray<int> SlotActionStates => default;

        public int SlotCount => InventorySize;
        public int MaxHealth => _deathSystem != null ? _deathSystem.MaxHealth : 100;

        public void SetNpcFlag(bool isNpc)
        {
            if (!Object.HasStateAuthority)
                return;

            IsNpc = isNpc;
            if (isNpc)
            {
                PlayerNickname = "Mimic";
                MimicSourcePlayerId = 0;
            }
        }

        public void SetMimicSourcePlayer(NetworkPlayer donor)
        {
            if (!Object.HasStateAuthority || !IsNpc)
                return;

            if (donor == null || donor.Object == null || !donor.Object.IsValid || donor.Object.InputAuthority == PlayerRef.None)
            {
                MimicSourcePlayerId = 0;
                return;
            }

            MimicSourcePlayerId = donor.Object.InputAuthority.PlayerId;
        }

        public Transform GetViewTransform()
        {
            ResolveReferences();
            return _cameraPivot != null ? _cameraPivot : transform;
        }

        public override void Spawned()
        {
            _controller = GetComponent<NetworkCharacterController>();
            _characterController = GetComponent<CharacterController>();
            _inputSource = GetComponent<INetworkPlayerInputSource>();
            _baseMaxSpeed = Mathf.Max(0.01f, _controller.maxSpeed);
            ResolveReferences();
            if (_controller != null)
                _controller.rotationSpeed = 0f;

            if (Object.HasStateAuthority)
            {
                var spawnEuler = transform.rotation.eulerAngles;
                Yaw = spawnEuler.y;
                CurrentHealth = MaxHealth;
                IsDead = false;
                KillCount = 0;
                DeliveredValue = 0;
                DeliveredItemCount = 0;
                MatchTargetValue = 0;
                MatchDeliveredValue = 0;
                MatchWon = false;
                MatchExitMenuAt = -1f;
                var fallbackPlayerId = Object.InputAuthority != PlayerRef.None ? Object.InputAuthority.PlayerId : 0;
                PlayerNickname = IsNpc ? "Mimic" : $"Player {fallbackPlayerId}";
                MimicSourcePlayerId = IsNpc ? 0 : fallbackPlayerId;

                if (_cameraPivot != null)
                {
                    var spawnPitch = _cameraPivot.localEulerAngles.x;
                    if (spawnPitch > 180f)
                        spawnPitch -= 360f;

                    Pitch = Mathf.Clamp(spawnPitch, -80f, 80f);
                }
                else
                {
                    Pitch = 0f;
                }
            }

            var isLocal = Object.HasInputAuthority;
            ApplyLocalVisuals(isLocal);
            _nicknameRequested = false;
            if (isLocal && !IsNpc)
                TrySubmitLocalNickname();

            if (isLocal)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            _deathSystem.ResetOnSpawn();
            _itemSwingSystem.Reset(LastUseActionSequence);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ClearHeldItemVisual();

            if (Object.HasInputAuthority)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public override void FixedUpdateNetwork()
        {
            var hasInput = GetInput(out PlayerInputData input);
            if (IsNpc && _inputSource == null)
                _inputSource = GetComponent<INetworkPlayerInputSource>();

            if (!hasInput && Object.HasStateAuthority && IsNpc && _inputSource != null)
                hasInput = _inputSource.TryBuildInput(Runner, this, out input);

            if (!hasInput)
                return;

            if (Object.HasInputAuthority && !_nicknameRequested && !IsNpc)
                TrySubmitLocalNickname();

            if (IsDead && CurrentHealth <= 0)
            {
                IsRunning = false;
                ProcessDeadInput(input);
                return;
            }

            ResolveReferences();
            if (_movementSystem != null)
            {
                var yaw = Yaw;
                var pitch = Pitch;
                _movementSystem.Simulate(this, _controller, _cameraPivot, input, Object.HasStateAuthority, Object.HasInputAuthority, _baseMaxSpeed, ref yaw, ref pitch, out var isRunning);
                Yaw = yaw;
                Pitch = pitch;
                IsRunning = isRunning;
            }
            else
            {
                IsRunning = false;
            }

            ProcessInventoryInput(input);
        }

        public override void Render()
        {
            ResolveReferences();
            if (_thirdPersonAnimator == null || _controller == null)
                return;

            var localVelocity = transform.InverseTransformDirection(_controller.Velocity);
            var referenceSpeed = Mathf.Max(_baseMaxSpeed, 0.01f);
            var horizontal = Mathf.Clamp(localVelocity.x / referenceSpeed, -1f, 1f);
            var vertical = Mathf.Clamp(localVelocity.z / referenceSpeed, -1f, 1.5f);

            _thirdPersonAnimator.SetFloat("Horizontal", horizontal);
            _thirdPersonAnimator.SetFloat("Vertical", vertical);

            ApplyDeathPresentation();
            HandleLocalDeathState();
            UpdateHeldItemSwingState();
            ApplyHeldItemPivotSwing();
            UpdateCombatAudioFromNetworkState();

            UpdateHeldItemVisual();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            ResolveReferences();
            if (_thirdPersonAnimator == null || _heldItemPivot == null)
                return;

            var hasActiveItem = InventorySlots.Get(Mathf.Clamp(ActiveSlot, 0, InventorySize - 1)) > 0;
            if (!hasActiveItem)
            {
                _thirdPersonAnimator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _thirdPersonAnimator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                return;
            }

            _ikSystem?.ApplyRightHandIk(_thirdPersonAnimator, _heldItemPivot);
        }

        public bool TryGetLocalCamera(out Camera camera)
        {
            ResolveReferences();
            camera = Object.HasInputAuthority ? _playerCamera : null;
            return camera != null;
        }

        public int GetSlotItemId(int index)
        {
            if (index < 0 || index >= InventorySize)
                return 0;

            return InventorySlots.Get(index);
        }

        public bool HasAnyLoot()
        {
            for (int i = 0; i < InventorySize; i++)
            {
                if (InventorySlots.Get(i) > 0)
                    return true;
            }

            return false;
        }

        public void CopyInventoryFrom(NetworkPlayer source)
        {
            if (!Object.HasStateAuthority || source == null)
                return;

            for (int i = 0; i < InventorySize; i++)
            {
                InventorySlots.Set(i, source.GetSlotItemId(i));
                SlotActionStates.Set(i, source.GetSlotActionState(i));
            }

            ActiveSlot = Mathf.Clamp(source.ActiveSlot, 0, InventorySize - 1);
        }

        public bool EnsureNpcHasMeleeWeaponSelected(out int selectedSlot, bool selectWeaponSlot = true)
        {
            selectedSlot = -1;
            if (!Object.HasStateAuthority || !IsNpc)
                return false;

            if (_meleeSystem == null)
                return false;

            if (!_meleeSystem.TryPickRandomMeleeWeaponItemId(out var fallbackWeaponItemId))
                return false;

            var emptySlot = -1;
            for (int i = 0; i < InventorySize; i++)
            {
                var itemId = InventorySlots.Get(i);
                if (itemId <= 0)
                {
                    if (emptySlot < 0)
                        emptySlot = i;
                    continue;
                }

                if (!_meleeSystem.IsMeleeWeaponItemId(itemId))
                    continue;

                selectedSlot = i;
                break;
            }

            if (selectedSlot < 0)
            {
                selectedSlot = emptySlot >= 0 ? emptySlot : UnityEngine.Random.Range(0, InventorySize);
                InventorySlots.Set(selectedSlot, fallbackWeaponItemId);
                SlotActionStates.Set(selectedSlot, 0);
            }

            if (selectWeaponSlot)
                ActiveSlot = Mathf.Clamp(selectedSlot, 0, InventorySize - 1);
            return true;
        }

        public bool TryGetLookedAtLoot(out NetworkLootItem loot)
        {
            if (!TryBuildAimRay(out var rayOrigin, out var rayDirection))
            {
                loot = null;
                return false;
            }

            return TryFindNearbyLoot(rayOrigin, rayDirection, out loot);
        }

        private void ResolveReferences()
        {
            if (_cameraPivot == null)
            {
                var pivot = transform.Find("CameraPivot");
                _cameraPivot = pivot;
            }

            if (_playerCamera == null && _cameraPivot != null)
                _playerCamera = _cameraPivot.GetComponentInChildren<Camera>(true);

            if (_heldItemPivot == null && _cameraPivot != null)
            {
                _heldItemPivot = transform.Find("HeldItemPivot");
                if (_heldItemPivot == null)
                {
                    var pivotGo = new GameObject("HeldItemPivot");
                    _heldItemPivot = pivotGo.transform;
                    _heldItemPivot.SetParent(_cameraPivot, false);
                    _heldItemPivot.localPosition = new Vector3(0.22f, -0.2f, 0.55f);
                    _heldItemPivot.localRotation = Quaternion.identity;
                }
            }

            if (!_heldItemPivotDefaultCached && _heldItemPivot != null)
            {
                _heldItemPivotDefaultLocalPosition = _heldItemPivot.localPosition;
                _heldItemPivotDefaultLocalRotation = _heldItemPivot.localRotation;
                _heldItemPivotDefaultCached = true;
            }

            if (_heldItemPivot != null)
                _itemSwingSystem?.ResolveSwingPoints(_heldItemPivot);

            if (_thirdPersonAnimator == null)
                _thirdPersonAnimator = GetComponentInChildren<Animator>(true);

            if (_thirdPersonRoot == null && _thirdPersonAnimator != null)
                _thirdPersonRoot = _thirdPersonAnimator.gameObject;

            if (_thirdPersonAnimator != null)
            {
                var animationEvents = _thirdPersonAnimator.GetComponent<NetworkPlayerAnimationEvents>() ??
                                      _thirdPersonAnimator.gameObject.AddComponent<NetworkPlayerAnimationEvents>();
                animationEvents.SetOwner(this);
            }

            if (!_thirdPersonDefaultCached && _thirdPersonRoot != null)
            {
                _thirdPersonDefaultLocalRotation = _thirdPersonRoot.transform.localRotation;
                _thirdPersonDefaultCached = true;
            }

            if (_meleeSystem == null)
                _meleeSystem = GetComponent<NetworkPlayerMeleeSystem>();

            if (_deathSystem == null)
                _deathSystem = GetComponent<NetworkPlayerDeathSystem>();

            if (_itemSwingSystem == null)
                _itemSwingSystem = GetComponent<NetworkPlayerItemSwingSystem>();

            if (_movementSystem == null)
                _movementSystem = GetComponent<NetworkPlayerMovementSystem>();

            if (_ikSystem == null)
                _ikSystem = GetComponent<NetworkPlayerIkSystem>();

            if (_inventorySystem == null)
                _inventorySystem = GetComponent<NetworkPlayerInventorySystem>();

            if (_audioSystem == null)
                _audioSystem = GetComponent<NetworkPlayerAudioSystem>() ?? gameObject.AddComponent<NetworkPlayerAudioSystem>();

            _ = GetComponent<PlayerVoiceSpatialModeController>() ?? gameObject.AddComponent<PlayerVoiceSpatialModeController>();

        }

        private void ApplyLocalVisuals(bool isLocal)
        {
            if (_playerCamera != null)
                _playerCamera.gameObject.SetActive(isLocal);

            if (_thirdPersonRoot != null && _thirdPersonRoot != gameObject)
                _thirdPersonRoot.SetActive(true);

            var renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
                renderer.enabled = !isLocal;
        }

        private void ProcessInventoryInput(PlayerInputData input)
        {
            var previousActiveSlot = Mathf.Clamp(ActiveSlot, 0, InventorySize - 1);
            if (Object.HasStateAuthority)
            {
                var pressedButtons = input.Buttons.GetPressed(PreviousButtons);
                PreviousButtons = input.Buttons;

                if (input.SelectedSlot >= 0 && input.SelectedSlot < InventorySize)
                {
                    ActiveSlot = input.SelectedSlot;
                }
                else if (input.SlotDelta != 0)
                {
                    var direction = input.SlotDelta > 0 ? 1 : -1;
                    var next = ActiveSlot + direction;
                    if (next < 0)
                        next = InventorySize - 1;
                    else if (next >= InventorySize)
                        next = 0;

                    ActiveSlot = next;
                }

                if (pressedButtons.IsSet((int)PlayerActionButtons.Pickup))
                {
                    if (TryBuildAimRay(out var aimOrigin, out var aimDirection))
                    {
                        if (TryPickupNearbyLoot(aimOrigin, aimDirection))
                            PlayInventoryPickupAudio();
                    }
                }

                if (pressedButtons.IsSet((int)PlayerActionButtons.Drop))
                {
                    if (TryBuildAimRay(out var aimOrigin, out var aimDirection))
                    {
                        if (TryDropActiveLoot(aimOrigin, aimDirection))
                            PlayInventoryDropAudio();
                    }
                }

                if (pressedButtons.IsSet((int)PlayerActionButtons.UseItemAction))
                {
                    if (TryUseActiveItemAction())
                        LastUseActionSequence++;
                }

                if (Object.HasInputAuthority && IsDead)
                {
                    if (pressedButtons.IsSet((int)PlayerActionButtons.SpectateNext))
                        SelectSpectatorTarget(+1);

                    if (pressedButtons.IsSet((int)PlayerActionButtons.SpectatePrevious))
                        SelectSpectatorTarget(-1);
                }

                PlaySlotAudioIfChanged(previousActiveSlot);
                return;
            }

            if (!Object.HasInputAuthority)
                return;

            var pressedLocalButtons = input.Buttons.GetPressed(_localPreviousButtons);
            _localPreviousButtons = input.Buttons;

            if (!TryBuildAimRay(out var localAimOrigin, out var localAimDirection))
                return;

            if (pressedLocalButtons.IsSet((int)PlayerActionButtons.Pickup))
                Rpc_RequestPickup(localAimOrigin, localAimDirection);

            if (pressedLocalButtons.IsSet((int)PlayerActionButtons.Drop))
                Rpc_RequestDrop(localAimOrigin, localAimDirection);

            if (IsDead && pressedLocalButtons.IsSet((int)PlayerActionButtons.SpectateNext))
                SelectSpectatorTarget(+1);

            if (IsDead && pressedLocalButtons.IsSet((int)PlayerActionButtons.SpectatePrevious))
                SelectSpectatorTarget(-1);

            PlaySlotAudioIfChanged(previousActiveSlot);
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void Rpc_RequestPickup(Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (!Object.HasStateAuthority)
                return;

            if (!SanitizeAim(ref aimOrigin, ref aimDirection))
                return;

            if (TryPickupNearbyLoot(aimOrigin, aimDirection))
                PlayInventoryPickupAudio();
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void Rpc_RequestDrop(Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (!Object.HasStateAuthority)
                return;

            if (!SanitizeAim(ref aimOrigin, ref aimDirection))
                return;

            if (TryDropActiveLoot(aimOrigin, aimDirection))
                PlayInventoryDropAudio();
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void Rpc_RequestSetNickname(string nickname)
        {
            if (!Object.HasStateAuthority || IsNpc)
                return;

            PlayerNickname = PlayerProfileService.SanitizeNickname(nickname);
        }

        private void TrySubmitLocalNickname()
        {
            if (!Object.HasInputAuthority || Runner == null || IsNpc)
                return;

            var bridge = Runner.GetComponent<FusionSessionBridge>();
            var nickname = bridge?.Session?.GetLocalPlayerNickname();
            if (string.IsNullOrWhiteSpace(nickname))
                return;

            Rpc_RequestSetNickname(nickname);
            _nicknameRequested = true;
        }

        private bool SanitizeAim(ref Vector3 aimOrigin, ref Vector3 aimDirection)
        {
            return _inventorySystem != null && _inventorySystem.SanitizeAim(transform, ref aimOrigin, ref aimDirection);
        }

        private bool TryBuildAimRay(out Vector3 aimOrigin, out Vector3 aimDirection)
        {
            ResolveReferences();
            if (_inventorySystem == null)
            {
                aimOrigin = default;
                aimDirection = default;
                return false;
            }

            return _inventorySystem.TryBuildAimRay(transform, _playerCamera, _cameraPivot, Object.HasInputAuthority, Yaw, Pitch, out aimOrigin, out aimDirection);
        }

        private bool TryPickupNearbyLoot(Vector3 rayOrigin, Vector3 rayDirection)
        {
            if (_inventorySystem == null)
                return false;

            return _inventorySystem.TryPickupNearbyLoot(
                this,
                Runner,
                IsNpc,
                rayOrigin,
                rayDirection,
                ActiveSlot,
                InventorySize,
                GetSlotItemId,
                (slot, itemId) => InventorySlots.Set(slot, itemId),
                (slot, state) => SlotActionStates.Set(slot, state),
                itemId => LootPickedUp?.Invoke(this, itemId));
        }

        private bool TryFindNearbyLoot(Vector3 rayOrigin, Vector3 rayDirection, out NetworkLootItem nearestLoot)
        {
            if (_inventorySystem == null)
            {
                nearestLoot = null;
                return false;
            }

            return _inventorySystem.TryFindNearbyLoot(rayOrigin, rayDirection, out nearestLoot);
        }

        private bool TryDropActiveLoot(Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (_inventorySystem == null)
                return false;

            return _inventorySystem.TryDropActiveLoot(
                this,
                Runner,
                IsNpc,
                ActiveSlot,
                GetSlotItemId,
                (slot, itemId) => InventorySlots.Set(slot, itemId),
                (slot, state) => SlotActionStates.Set(slot, state),
                aimOrigin,
                aimDirection);
        }

        private bool TryMeleeAttack(Vector3 origin, Vector3 direction, int damage, float range, float radius, float cooldown, LayerMask hitMask)
        {
            if (_meleeSystem == null)
                return false;

            return _meleeSystem.TryAttack(
                this,
                _characterController,
                Object.HasStateAuthority,
                IsDead,
                origin,
                direction,
                damage,
                range,
                radius,
                cooldown,
                hitMask);
        }

        public bool TryPerformMeleeAttack(int damage, float range, float radius, float cooldown, LayerMask hitMask)
        {
            if (!TryBuildAimRay(out var origin, out var direction))
            {
                if (_meleeSystem != null && _meleeSystem.DebugMeleeEnabled)
                    Debug.Log($"[MeleeDebug:{name}] TryBuildAimRay failed", this);
                return false;
            }

            return TryMeleeAttack(origin, direction, damage, range, radius, cooldown, hitMask);
        }

        public void ApplyDamage(int damage, NetworkPlayer attacker = null)
        {
            if (!Object.HasStateAuthority || IsDead || damage <= 0)
                return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
            Damaged?.Invoke(attacker, damage);
            if (CurrentHealth > 0)
                return;

            IsDead = true;
            IsRunning = false;
            if (attacker != null)
                PlayerKilled?.Invoke(this, attacker);
            DropAllLootOnDeath();
            ClearHeldItemVisual();
        }

        public void AddKill()
        {
            if (!Object.HasStateAuthority)
                return;

            KillCount++;
        }

        public void AddDeliveryContribution(int valueDelta, int itemDelta)
        {
            if (!Object.HasStateAuthority)
                return;

            DeliveredValue = Mathf.Max(0, DeliveredValue + valueDelta);
            DeliveredItemCount = Mathf.Max(0, DeliveredItemCount + itemDelta);
        }

        public void SetMatchProgress(int deliveredValue, int targetValue, bool won, float exitMenuAt)
        {
            if (!Object.HasStateAuthority)
                return;

            MatchDeliveredValue = Mathf.Max(0, deliveredValue);
            MatchTargetValue = Mathf.Max(0, targetValue);
            MatchWon = won;
            MatchExitMenuAt = exitMenuAt;
        }

        private void DropAllLootOnDeath()
        {
            if (_inventorySystem == null || Runner == null)
                return;

            var aimOrigin = transform.position + Vector3.up * 1.4f;
            var aimDirection = transform.forward;
            if (aimDirection.sqrMagnitude < 0.0001f)
                aimDirection = Vector3.forward;

            _inventorySystem.DropAllLootOnDeath(
                this,
                Runner,
                IsNpc,
                InventorySize,
                GetSlotItemId,
                (slot, itemId) => InventorySlots.Set(slot, itemId),
                (slot, state) => SlotActionStates.Set(slot, state),
                ActiveSlot,
                aimOrigin,
                aimDirection);
        }

        private bool TryUseActiveItemAction()
        {
            var slot = Mathf.Clamp(ActiveSlot, 0, InventorySize - 1);
            var itemId = InventorySlots.Get(slot);
            var currentState = SlotActionStates.Get(slot);
            if (_inventorySystem == null)
                return false;

            if (!_inventorySystem.TryUseActiveItemAction(this, _heldItemVisual, itemId, currentState, out var nextState))
                return false;

            SlotActionStates.Set(slot, nextState);
            return true;
        }

        private void UpdateHeldItemVisual()
        {
            if (IsDead && CurrentHealth <= 0)
            {
                ClearHeldItemVisual();
                return;
            }

            if (_heldItemPivot == null)
            {
                ClearHeldItemVisual();
                return;
            }

            var slot = Mathf.Clamp(ActiveSlot, 0, InventorySize - 1);
            var itemId = InventorySlots.Get(slot);
            var itemState = SlotActionStates.Get(slot);
            if (itemId <= 0)
            {
                ClearHeldItemVisual();
                return;
            }

            if (!LootItemCatalog.TryGet(itemId, out var itemData) || itemData == null)
            {
                ClearHeldItemVisual();
                return;
            }

            if (_heldItemVisual == null || _heldVisualItemId != itemId || _heldVisualSlot != slot || _heldItemVisual.transform.parent != _heldItemPivot)
            {
                RebuildHeldItemVisual(itemId, slot, itemData, _heldItemPivot);
            }

            ApplyHeldItemTransform(itemData);
            ApplyHeldItemRuntimeState(itemData, itemState);
            UpdateFlashlightAudioFromNetworkState(itemId, slot, itemState);
        }

        private void RebuildHeldItemVisual(int itemId, int slot, LootItemData itemData, Transform targetPivot)
        {
            ClearHeldItemVisual();

            if (!LootPrefabResolver.TryResolve(itemData, out var prefab) || prefab == null)
                return;

            _heldItemVisual = Instantiate(prefab.gameObject, targetPivot, false);
            _heldItemVisual.name = $"{prefab.name}_HeldVisual";
            StripHeldItemRuntimeComponents(_heldItemVisual);
            ApplyHeldItemTransform(itemData);
            _heldVisualItemId = itemId;
            _heldVisualSlot = slot;
        }

        private void ApplyHeldItemTransform(LootItemData itemData)
        {
            if (_heldItemVisual == null || itemData == null)
                return;

            _heldItemVisual.transform.localPosition = itemData.HeldLocalPosition;
            _heldItemVisual.transform.localRotation = Quaternion.Euler(itemData.HeldLocalEuler);
        }

        private void ApplyHeldItemRuntimeState(LootItemData itemData, int state)
        {
            if (_heldItemVisual == null || itemData == null)
                return;

            var actions = _heldItemVisual.GetComponentsInChildren<LootItemActionBehaviour>(true);
            for (int i = 0; i < actions.Length; i++)
                actions[i].ApplyState(state);
        }

        private void StripHeldItemRuntimeComponents(GameObject root)
        {
            if (root == null)
                return;

            var behaviours = root.GetComponentsInChildren<Fusion.NetworkBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
                Destroy(behaviours[i]);

            var networkObjects = root.GetComponentsInChildren<Fusion.NetworkObject>(true);
            for (int i = 0; i < networkObjects.Length; i++)
                Destroy(networkObjects[i]);

            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
                Destroy(colliders[i]);

            var rigidbodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rigidbodies.Length; i++)
                Destroy(rigidbodies[i]);
        }

        private void ClearHeldItemVisual()
        {
            if (_heldItemVisual != null)
                Destroy(_heldItemVisual);

            _heldItemVisual = null;
            _heldVisualItemId = -1;
            _heldVisualSlot = -1;
            _lastRenderedFlashlightItemId = -1;
            _lastRenderedFlashlightSlot = -1;
            _flashlightAudioStateInitialized = false;
            _itemSwingSystem.Reset(LastUseActionSequence);
        }

        private void UpdateHeldItemSwingState()
        {
            if (_itemSwingSystem == null)
                return;

            _itemSwingSystem.Tick(
                IsDead,
                CurrentHealth,
                LastUseActionSequence,
                CanAnimateActiveItemSwing());
        }

        private void ApplyHeldItemPivotSwing()
        {
            if (_itemSwingSystem == null)
                return;
            _itemSwingSystem.ApplyToPivot(_heldItemPivot, _heldItemPivotDefaultCached, _heldItemPivotDefaultLocalPosition, _heldItemPivotDefaultLocalRotation);
        }

        private bool CanAnimateActiveItemSwing()
        {
            var itemId = InventorySlots.Get(Mathf.Clamp(ActiveSlot, 0, InventorySize - 1));
            return _itemSwingSystem.CanAnimateActiveItemSwing(_heldItemVisual, itemId);
        }

        private void OnDrawGizmos()
        {
            if (_itemSwingSystem == null)
                return;
            _itemSwingSystem.DrawGizmos(transform, _heldItemPivot);
        }

        private void ProcessDeadInput(PlayerInputData input)
        {
            if (_deathSystem == null)
                return;
            _deathSystem.ProcessDeadInput(
                this,
                input,
                Object.HasInputAuthority,
                Runner,
                _playerCamera,
                _inventorySystem != null ? _inventorySystem.DropCollisionMask : ~0);
        }

        private void ApplyDeathPresentation()
        {
            if (_deathSystem == null)
                return;

            var dead = IsDead && CurrentHealth <= 0;
            _deathSystem.ApplyDeathPresentation(
                this,
                IsDead,
                CurrentHealth,
                _thirdPersonRoot,
                _thirdPersonAnimator,
                _controller,
                _thirdPersonDefaultCached,
                _thirdPersonDefaultLocalRotation);

            if (_characterController != null && _characterController.enabled == dead)
                _characterController.enabled = !dead;

            if (_controller != null && _controller.enabled == dead)
                _controller.enabled = !dead;
        }

        private void HandleLocalDeathState()
        {
            if (_deathSystem == null)
                return;
            _deathSystem.HandleLocalDeathState(Runner, Object.HasInputAuthority, IsDead, CurrentHealth, MatchWon);
        }

        private void SelectSpectatorTarget(int direction, bool forceFirst = false)
        {
            if (_deathSystem == null)
                return;
            _deathSystem.SelectSpectatorTarget(this, Runner, direction, forceFirst);
        }

        public string GetSpectatorTargetNickname()
        {
            return _deathSystem != null ? _deathSystem.GetSpectatorTargetNickname() : string.Empty;
        }

        private NetworkButtons _localPreviousButtons;

        private int GetSlotActionStateInternal(int index)
        {
            if (index < 0 || index >= InventorySize)
                return 0;

            return SlotActionStates.Get(index);
        }

        public int GetSlotActionState(int index)
        {
            return GetSlotActionStateInternal(index);
        }

        internal void PlayFlashlightToggleAudio(bool enabled)
        {
            _audioSystem?.PlayFlashlightToggle(enabled);
        }

        internal void PlayMeleeSwingAudio()
        {
            _audioSystem?.PlayMeleeSwing();
        }

        internal void PlayMeleeImpactBodyAudio()
        {
            _audioSystem?.PlayMeleeImpactBody();
        }

        internal void PlayMeleeImpactSurfaceAudio(Collider collider)
        {
            _audioSystem?.PlayMeleeImpactWall(collider);
        }

        internal void NotifyMeleeImpactSurface(bool isMetal)
        {
            if (!Object.HasStateAuthority)
                return;

            LastMeleeSurfaceImpactType = isMetal ? 1 : 0;
            LastMeleeSurfaceImpactSequence++;
        }

        internal void HandleAnimationStepEvent()
        {
            HandleAnimationStepEvent(-1);
        }

        internal void HandleAnimationStepEvent(int footId)
        {
            if (IsDead)
                return;

            if (Time.frameCount == _lastStepFrame)
                return;

            if (Time.time - _lastStepTime < _minStepEventInterval)
                return;

            if (Object.HasStateAuthority && _characterController != null && !_characterController.isGrounded)
                return;

            var velocity = _controller != null ? _controller.Velocity : Vector3.zero;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < 0.01f)
                return;

            _lastStepFrame = Time.frameCount;
            _lastStepTime = Time.time;
            _audioSystem?.PlayFootstep(transform.position);
        }

        internal void PlayInventoryPickupAudio()
        {
            if (Object == null || !Object.IsValid)
            {
                _audioSystem?.PlayInventoryPickup();
                return;
            }

            if (Object.HasStateAuthority)
            {
                var target = Object.InputAuthority;
                if (target != PlayerRef.None)
                    RPC_PlayInventoryPickupAudio(target);
                else
                    _audioSystem?.PlayInventoryPickup();

                return;
            }

            if (Object.HasInputAuthority)
                _audioSystem?.PlayInventoryPickup();
        }

        internal void PlayInventoryDropAudio()
        {
            if (Object == null || !Object.IsValid)
            {
                _audioSystem?.PlayInventoryDrop();
                return;
            }

            if (Object.HasStateAuthority)
            {
                RPC_PlayInventoryDropAudio();
                return;
            }

            if (Object.HasInputAuthority)
                _audioSystem?.PlayInventoryDrop();
        }

        internal void PlayFakeLootPickupAudio()
        {
            if (Object == null || !Object.IsValid)
            {
                _audioSystem?.PlayFakeLootDestroyed();
                return;
            }

            if (Object.HasStateAuthority)
            {
                RPC_PlayFakeLootPickupAudio();
                return;
            }

            if (Object.HasInputAuthority)
                _audioSystem?.PlayFakeLootDestroyed();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, HostMode = RpcHostMode.SourceIsServer)]
        private void RPC_PlayInventoryDropAudio()
        {
            _audioSystem?.PlayInventoryDrop();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, HostMode = RpcHostMode.SourceIsServer)]
        private void RPC_PlayInventoryPickupAudio([RpcTarget] PlayerRef player)
        {
            _audioSystem?.PlayInventoryPickup();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, HostMode = RpcHostMode.SourceIsServer)]
        private void RPC_PlayFakeLootPickupAudio()
        {
            _audioSystem?.PlayFakeLootDestroyed();
        }

        private void PlaySlotAudioIfChanged(int previousSlot)
        {
            var currentSlot = Mathf.Clamp(ActiveSlot, 0, InventorySize - 1);
            if (currentSlot == previousSlot)
                return;

            _audioSystem?.PlayInventorySlotSwitch();
            if (InventorySlots.Get(currentSlot) > 0)
                _audioSystem?.PlayInventoryEquip();
        }

        private void UpdateCombatAudioFromNetworkState()
        {
            if (_audioSystem == null)
                return;

            if (_lastRenderedAudioUseActionSequence < 0)
                _lastRenderedAudioUseActionSequence = LastUseActionSequence;
            else if (!Object.HasStateAuthority && LastUseActionSequence != _lastRenderedAudioUseActionSequence)
            {
                if (CanAnimateActiveItemSwing())
                    _audioSystem.PlayMeleeSwing();

                _lastRenderedAudioUseActionSequence = LastUseActionSequence;
            }

            if (_lastRenderedAudioHealth < 0)
                _lastRenderedAudioHealth = CurrentHealth;
            else if (!Object.HasStateAuthority && CurrentHealth < _lastRenderedAudioHealth)
            {
                _audioSystem.PlayMeleeImpactBody();
                _lastRenderedAudioHealth = CurrentHealth;
            }
            else
            {
                _lastRenderedAudioHealth = CurrentHealth;
            }

            if (_lastRenderedMeleeSurfaceImpactSequence < 0)
                _lastRenderedMeleeSurfaceImpactSequence = LastMeleeSurfaceImpactSequence;
            else if (!Object.HasStateAuthority && LastMeleeSurfaceImpactSequence != _lastRenderedMeleeSurfaceImpactSequence)
            {
                _audioSystem.PlayMeleeImpactSurface(LastMeleeSurfaceImpactType != 0);
                _lastRenderedMeleeSurfaceImpactSequence = LastMeleeSurfaceImpactSequence;
            }
        }

        private void UpdateFlashlightAudioFromNetworkState(int itemId, int slot, int state)
        {
            if (_audioSystem == null || Object.HasStateAuthority)
                return;

            var hasFlashlightAction = _heldItemVisual != null && _heldItemVisual.GetComponentInChildren<FlashlightItemAction>(true) != null;
            if (!hasFlashlightAction)
            {
                _flashlightAudioStateInitialized = false;
                _lastRenderedFlashlightItemId = -1;
                _lastRenderedFlashlightSlot = -1;
                return;
            }

            var isSameSelection = _flashlightAudioStateInitialized &&
                                  _lastRenderedFlashlightItemId == itemId &&
                                  _lastRenderedFlashlightSlot == slot;

            if (!isSameSelection)
            {
                _lastRenderedFlashlightItemId = itemId;
                _lastRenderedFlashlightSlot = slot;
                _lastRenderedFlashlightState = state;
                _flashlightAudioStateInitialized = true;
                return;
            }

            if (state == _lastRenderedFlashlightState)
                return;

            _lastRenderedFlashlightState = state;
            _audioSystem.PlayFlashlightToggle(state != 0);
        }

    }
}
