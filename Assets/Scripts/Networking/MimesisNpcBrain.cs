using System.Collections.Generic;
using Fusion;
using MimesisClone.Loot;
using MimesisClone.Networking.Voice;
using UnityEngine;
using UnityEngine.AI;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkPlayer))]
    public class MimesisNpcBrain : NetworkBehaviour, INetworkPlayerInputSource
    {
        [SerializeField]
        [Min(1f)]
        private float _wanderRadius = 14f;

        [SerializeField]
        [Min(0.1f)]
        private float _reachDistance = 1.25f;

        [SerializeField]
        [Min(0.1f)]
        private float _decisionInterval = 0.65f;

        [SerializeField]
        [Min(0.1f)]
        private float _maxNavSampleDistance = 6f;

        [SerializeField]
        [Range(1, 32)]
        private int _targetSearchAttempts = 12;

        [SerializeField]
        [Min(0.1f)]
        private float _stuckCheckInterval = 1f;

        [SerializeField]
        [Min(0.01f)]
        private float _stuckMoveThreshold = 0.15f;

        [SerializeField]
        [Range(0.01f, 1f)]
        private float _lookGain = 0.18f;

        [SerializeField]
        [Range(1f, 30f)]
        private float _maxLookInput = 16f;

        [SerializeField]
        [Range(0f, 15f)]
        private float _lookDeadZone = 1.2f;

        [SerializeField]
        [Range(2f, 60f)]
        private float _lookSnapAngle = 12f;

        [SerializeField]
        [Min(1)]
        private int _stuckChecksBeforeRetarget = 2;

        [Header("Encounter")]
        [SerializeField]
        [Min(1f)]
        private float _encounterRange = 9f;

        [SerializeField]
        [Min(0.5f)]
        private float _encounterInnerDistance = 2f;

        [SerializeField]
        [Min(0.75f)]
        private float _encounterOuterDistance = 4f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _encounterStrafeChance = 0.8f;

        [SerializeField]
        [Min(0.05f)]
        private float _encounterStrafeSwitchMin = 0.35f;

        [SerializeField]
        [Min(0.1f)]
        private float _encounterStrafeSwitchMax = 1.1f;

        [SerializeField]
        [Min(0.1f)]
        private float _encounterMoveDecisionMin = 0.25f;

        [SerializeField]
        [Min(0.15f)]
        private float _encounterMoveDecisionMax = 0.75f;

        [SerializeField]
        [Min(0.5f)]
        private float _encounterDisengageDistance = 7.5f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _encounterDisengagePlayerLookDot = -0.2f;

        [SerializeField]
        [Min(0.1f)]
        private float _encounterDistanceGrowthToDisengage = 0.35f;

        [SerializeField]
        [Min(0.5f)]
        private float _encounterWatchMinDuration = 1.4f;

        [SerializeField]
        [Min(0.6f)]
        private float _encounterWatchMaxDuration = 3.2f;

        [SerializeField]
        [Min(0.5f)]
        private float _encounterReengageDistance = 6f;

        [SerializeField]
        [Min(1f)]
        private float _slotSwitchMinInterval = 7f;

        [SerializeField]
        [Min(1f)]
        private float _slotSwitchMaxInterval = 18f;

        [Header("Run")]
        [SerializeField]
        [Min(0.5f)]
        private float _runStartDistance = 9f;

        [SerializeField]
        [Min(0.25f)]
        private float _runStopDistance = 3.5f;

        [SerializeField]
        [Min(0.1f)]
        private float _encounterRunStartDistance = 6.5f;

        [Header("Action Imitation")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _imitateSameItemChance = 0.82f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _imitateSwitchToItemChance = 0.58f;

        [SerializeField]
        [Min(0f)]
        private float _imitateDelayMin = 0.12f;

        [SerializeField]
        [Min(0f)]
        private float _imitateDelayMax = 0.55f;

        [SerializeField]
        [Min(0.02f)]
        private float _imitateBurstIntervalMin = 0.06f;

        [SerializeField]
        [Min(0.03f)]
        private float _imitateBurstIntervalMax = 0.28f;

        [Header("Attack")]
        [SerializeField]
        [Min(1f)]
        private float _attackTriggerDistance = 2.4f;

        [SerializeField]
        [Min(0.25f)]
        private float _attackTriggerHoldSeconds = 2.25f;

        [SerializeField]
        [Min(1f)]
        private float _attackChaseBreakDistance = 10f;

        [SerializeField]
        [Min(0.5f)]
        private float _attackReleaseGraceSeconds = 1.4f;

        [SerializeField]
        [Min(0.5f)]
        private float _attackApproachStopDistance = 1.8f;

        [SerializeField]
        [Min(1f)]
        private float _attackRunStartDistance = 6f;

        [SerializeField]
        [Range(0.1f, 0.95f)]
        private float _attackRunDutyCycle = 0.9f;

        [SerializeField]
        [Min(0.2f)]
        private float _attackRunCycleDuration = 1.1f;

        [SerializeField]
        [Min(0.05f)]
        private float _attackMoveDecisionMin = 0.18f;

        [SerializeField]
        [Min(0.1f)]
        private float _attackMoveDecisionMax = 0.55f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _attackPauseChance = 0.06f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _attackStrafeChance = 0.35f;

        [SerializeField]
        [Min(0.05f)]
        private float _attackUseIntervalMin = 0.2f;

        [SerializeField]
        [Min(0.06f)]
        private float _attackUseIntervalMax = 0.42f;

        [SerializeField]
        [Range(-1f, 1f)]
        private float _attackStartWhenPlayerLooksAwayDot = 0.1f;

        [SerializeField]
        [Min(0.05f)]
        private float _attackLookAwayDelay = 0.35f;

        [SerializeField]
        [Min(0.2f)]
        private float _attackWatchTimeout = 4.5f;

        [SerializeField]
        private bool _requireDialogueBeforeAttack = true;

        [SerializeField]
        [Min(1)]
        private int _requiredDialoguePhrases = 1;

        [SerializeField]
        [Min(0.5f)]
        private float _attackAfterDialogueDelayMin = 3f;

        [SerializeField]
        [Min(0.6f)]
        private float _attackAfterDialogueDelayMax = 7f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _attackAfterDialogueChance = 0.78f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _disengageAfterDialogueChance = 0.24f;

        [SerializeField]
        [Min(0.5f)]
        private float _ignoreAfterDialogueMin = 5f;

        [SerializeField]
        [Min(0.6f)]
        private float _ignoreAfterDialogueMax = 12f;

        [SerializeField]
        private bool _allowSilentAttackFallback = true;

        [SerializeField]
        [Min(2f)]
        private float _silentFallbackDelayMin = 7f;

        [SerializeField]
        [Min(2.1f)]
        private float _silentFallbackDelayMax = 14f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _silentFallbackAttackChancePerRoll = 0.48f;

        [SerializeField]
        [Min(0.5f)]
        private float _silentFallbackRollIntervalMin = 1.5f;

        [SerializeField]
        [Min(0.6f)]
        private float _silentFallbackRollIntervalMax = 3.25f;

        [SerializeField]
        [Min(0.5f)]
        private float _silentFallbackTargetMemorySeconds = 10f;

        [SerializeField]
        private bool _retaliateOnPlayerDamage = true;

        [SerializeField]
        [Min(1)]
        private int _retaliationHitsMin = 2;

        [SerializeField]
        [Min(1)]
        private int _retaliationHitsMax = 4;

        [SerializeField]
        [Min(0.25f)]
        private float _retaliationHitMemorySeconds = 9f;

        [SerializeField]
        [Min(0f)]
        private float _retaliationAttackDelayMin = 0.45f;

        [SerializeField]
        [Min(0.01f)]
        private float _retaliationAttackDelayMax = 1.4f;

        [SerializeField]
        private bool _debugLogs = false;

        [SerializeField]
        [Min(0.1f)]
        private float _debugInterval = 1.5f;

        private NetworkPlayer _player;
        private Vector3 _currentTarget;
        private float _nextDecisionAt;
        private float _pauseUntil;
        private bool _hasTarget;
        private MimesisBehaviorTracker _tracker;
        private LootSpawnPointRegistry _lootSpawnPoints;
        private float _nextDebugAt;
        private NavMeshAgent _agent;
        private NavMeshPath _candidatePath;
        private Vector3 _lastStuckCheckPos;
        private float _nextStuckCheckAt;
        private float _lastRemainingDistance = -1f;
        private int _stuckChecksWithoutProgress;
        private int _encounterStrafeSign = 1;
        private float _nextEncounterStrafeSwitchAt;
        private Vector2 _encounterMove = Vector2.zero;
        private float _nextEncounterMoveDecisionAt;
        private float _nextSlotSwitchAt;
        private bool _runHeld;
        private NetworkPlayer _encounterFocusTarget;
        private float _encounterWatchUntil;
        private float _lastEncounterDistance = -1f;
        private int _lastObservedTargetUseSequence = -1;
        private float _lastObservedTargetUseAt = -1f;
        private float _pendingImitateAt = -1f;
        private float _pendingImitateInterval = 0.12f;
        private int _pendingImitateItemId;
        private int _pendingImitateCount;
        private NetworkPlayer _attackTarget;
        private float _proximitySince = -1f;
        private float _attackReleaseAt = -1f;
        private float _playerLookAwaySince = -1f;
        private float _playerObservedSince = -1f;
        private float _attackRunCycleStartedAt = -1f;
        private float _nextAttackMoveDecisionAt;
        private Vector2 _attackMove = Vector2.zero;
        private int _attackStrafeSign = 1;
        private float _nextAttackUseAt;
        private VoicePlaybackScheduler _voiceScheduler;
        private NpcVoicePlayer _npcVoicePlayer;
        private int _attackDialogueTargetPlayerId;
        private int _lastDialogueUseSequence = -1;
        private int _dialoguePhraseCount;
        private bool _attackDecisionMade;
        private bool _attackDecisionIsAttack;
        private float _attackDecisionAt = -1f;
        private int _silentFallbackTargetPlayerId;
        private float _silentFallbackEligibleAt = -1f;
        private float _silentFallbackNextRollAt = -1f;
        private float _silentFallbackLastSeenAt = -1f;
        private int _retaliationTargetPlayerId;
        private int _retaliationHitCount;
        private int _retaliationHitsRequired;
        private float _retaliationLastHitAt = -1f;
        private float _retaliationForceAttackAt = -1f;
        private int _pendingReplicatedPhraseId = -1;
        private float _pendingReplicatedPhraseRetryUntil = -1f;

        public void Configure(MimesisBehaviorTracker tracker, LootSpawnPointRegistry lootSpawnPoints)
        {
            _tracker = tracker;
            _lootSpawnPoints = lootSpawnPoints;
        }

        public void ConfigureDebug(bool enabled, float interval)
        {
            _debugLogs = enabled;
            _debugInterval = Mathf.Max(0.1f, interval);
        }

        private bool _voiceConfigured;

        public override void Spawned()
        {
            ResetRuntimeState();
            _player = GetComponent<NetworkPlayer>();
            if (_player != null)
                _player.Damaged += OnSelfDamaged;
            if (Object != null && Object.HasStateAuthority && _player != null && _player.IsNpc)
                _player.EnsureNpcHasMeleeWeaponSelected(out _, false);
            ConfigureVoicePlayback();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (_player != null)
                _player.Damaged -= OnSelfDamaged;

            _npcVoicePlayer?.StopPlayback();
            ResetRuntimeState();
        }

        private void Update()
        {
            if (!_voiceConfigured)
                ConfigureVoicePlayback();

            if (_voiceScheduler != null && _player != null && _player.IsNpc)
                _voiceScheduler.SetSourcePlayerId(_player.MimicSourcePlayerId);

            TryPlayPendingReplicatedPhrase();
        }

        /// <summary>
        /// Configures NPC voice playback on all peers (host + clients).
        /// Adds NpcVoicePlayer and VoicePlaybackScheduler components so the
        /// NPC can play back voice phrases received via the network.
        /// </summary>
        private void ConfigureVoicePlayback()
        {
            if (_voiceConfigured)
                return;

            // Only configure voice on actual NPCs, not human players
            if (_player == null || !_player.IsNpc)
                return;

            // Find FusionSession via the bridge on the Runner's GO
            var bridge = Runner != null ? Runner.GetComponent<FusionSessionBridge>() : null;
            var session = bridge != null ? bridge.Session : null;
            if (session == null || session.VoicePhraseLibrary == null)
            {
                Debug.LogWarning($"[NpcBrain] Voice setup blocked: Runner={Runner != null}, bridge={bridge != null}, session={session != null}, library={session?.VoicePhraseLibrary != null}");
                return;
            }

            // Add NpcVoicePlayer if not already present (handles AudioSource setup)
            var voicePlayer = GetComponentInChildren<NpcVoicePlayer>();
            if (voicePlayer == null)
                voicePlayer = gameObject.AddComponent<NpcVoicePlayer>();
            _npcVoicePlayer = voicePlayer;

            // Add and configure the playback scheduler
            var scheduler = GetComponentInChildren<VoicePlaybackScheduler>();
            if (scheduler == null)
                scheduler = gameObject.AddComponent<VoicePlaybackScheduler>();

            // Gather active human players for context sampling
            var allPlayers = new List<NetworkPlayer>();
            foreach (var playerRef in Runner.ActivePlayers)
            {
                var obj = Runner.GetPlayerObject(playerRef);
                if (obj == null) continue;
                var np = obj.GetComponent<NetworkPlayer>();
                if (np != null) allPlayers.Add(np);
            }

            var sampler = new VoiceContextSampler();
            scheduler.Configure(
                session.VoicePhraseLibrary,
                voicePlayer,
                sampler,
                _player,
                allPlayers,
                _player.MimicSourcePlayerId,
                HandleAuthoritativePhrasePlayback,
                Object != null && Object.HasStateAuthority);

            _voiceScheduler = scheduler;
            _voiceConfigured = true;
            Debug.Log($"[NpcBrain] Voice playback configured on {(Runner.IsServer ? "host" : "client")} for {name}");
        }

        private void ResetRuntimeState()
        {
            _currentTarget = Vector3.zero;
            _nextDecisionAt = 0f;
            _pauseUntil = 0f;
            _hasTarget = false;
            _nextDebugAt = 0f;
            _lastStuckCheckPos = Vector3.zero;
            _nextStuckCheckAt = 0f;
            _lastRemainingDistance = -1f;
            _stuckChecksWithoutProgress = 0;
            _encounterStrafeSign = 1;
            _nextEncounterStrafeSwitchAt = 0f;
            _encounterMove = Vector2.zero;
            _nextEncounterMoveDecisionAt = 0f;
            _nextSlotSwitchAt = 0f;
            _runHeld = false;
            _encounterFocusTarget = null;
            _encounterWatchUntil = 0f;
            _lastEncounterDistance = -1f;
            _lastObservedTargetUseSequence = -1;
            _lastObservedTargetUseAt = -1f;
            _pendingImitateAt = -1f;
            _pendingImitateInterval = 0.12f;
            _pendingImitateItemId = 0;
            _pendingImitateCount = 0;
            _attackTarget = null;
            _proximitySince = -1f;
            _attackReleaseAt = -1f;
            _playerLookAwaySince = -1f;
            _playerObservedSince = -1f;
            _attackRunCycleStartedAt = -1f;
            _nextAttackMoveDecisionAt = 0f;
            _attackMove = Vector2.zero;
            _attackStrafeSign = 1;
            _nextAttackUseAt = 0f;
            _voiceConfigured = false;
            _voiceScheduler = null;
            _npcVoicePlayer = null;
            _pendingReplicatedPhraseId = -1;
            _pendingReplicatedPhraseRetryUntil = -1f;
            ResetAttackPriming();
            ResetRetaliationState();
        }

        private void HandleAuthoritativePhrasePlayback(VoicePhrase phrase)
        {
            if (phrase == null || Object == null || !Object.HasStateAuthority)
                return;

            RPC_PlayNpcPhrase(phrase.PhraseId);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All, HostMode = RpcHostMode.SourceIsServer)]
        private void RPC_PlayNpcPhrase(int phraseId)
        {
            TryPlayReplicatedPhrase(phraseId, true);
        }

        private void TryPlayPendingReplicatedPhrase()
        {
            if (_pendingReplicatedPhraseId <= 0)
                return;

            if (_pendingReplicatedPhraseRetryUntil > 0f && Time.time > _pendingReplicatedPhraseRetryUntil)
            {
                _pendingReplicatedPhraseId = -1;
                _pendingReplicatedPhraseRetryUntil = -1f;
                return;
            }

            TryPlayReplicatedPhrase(_pendingReplicatedPhraseId, false);
        }

        private void TryPlayReplicatedPhrase(int phraseId, bool allowQueue)
        {
            if (phraseId <= 0)
                return;

            if (!_voiceConfigured)
                ConfigureVoicePlayback();

            var bridge = Runner != null ? Runner.GetComponent<FusionSessionBridge>() : null;
            var session = bridge != null ? bridge.Session : null;
            var library = session != null ? session.VoicePhraseLibrary : null;
            if (library == null || _npcVoicePlayer == null)
            {
                if (allowQueue)
                {
                    _pendingReplicatedPhraseId = phraseId;
                    _pendingReplicatedPhraseRetryUntil = Time.time + 3f;
                }
                return;
            }

            var phrase = library.GetById(phraseId);
            if (phrase == null)
            {
                if (allowQueue)
                {
                    _pendingReplicatedPhraseId = phraseId;
                    _pendingReplicatedPhraseRetryUntil = Time.time + 3f;
                }
                return;
            }

            _npcVoicePlayer.PlayPhrase(phrase);
            _pendingReplicatedPhraseId = -1;
            _pendingReplicatedPhraseRetryUntil = -1f;
        }

        public bool TryBuildInput(NetworkRunner runner, NetworkPlayer player, out PlayerInputData input)
        {
            input = default;
            input.SelectedSlot = -1;
            if (runner == null || player == null || !player.IsNpc)
                return false;

            if (Object == null || !Object.IsValid)
                return false;

            if (!Object.HasStateAuthority)
                return false;

            if (player.IsDead)
            {
                BuildDeadInput(ref input);
                return true;
            }

            if (!EnsureAgent())
                return false;

            SyncAgentPose();

            var donorPlayerId = _player != null ? _player.MimicSourcePlayerId : 0;
            var profile = _tracker != null
                ? _tracker.GetProfileForPlayer(donorPlayerId)
                : MimesisBehaviorProfile.Default;
            UpdateDecisionState(runner, player, profile);
            var encounterTarget = ResolveEncounterTarget(runner, player);
            UpdateAttackState(player, encounterTarget);
            var attackTarget = ResolveAttackTarget();

            if (Time.time < _pauseUntil && !_hasTarget)
            {

                HaltAgentNavigation();
                input.Move = Vector2.zero;
                input.IsRunning = false;
                _runHeld = false;
            }
            else if (attackTarget != null)
            {
                ResumeAgentNavigation();
                player.EnsureNpcHasMeleeWeaponSelected(out _, true);
                BuildAttackInput(player, attackTarget, ref input);
            }
            else if (encounterTarget != null)
            {
                ResumeAgentNavigation();
                BuildEncounterInput(player, encounterTarget, profile, ref input);
            }
            else if (Time.time < _encounterWatchUntil && !_hasTarget)
            {

                HaltAgentNavigation();
                BuildWatchInput(runner, player, ref input);
            }
            else
            {

                ResumeAgentNavigation();
                _encounterMove = Vector2.zero;
                _nextEncounterMoveDecisionAt = 0f;
                _lastEncounterDistance = -1f;
                _runHeld = false;
                UpdateAgentDestination(runner, player);
                CheckStuckAndRepath(runner, player);
                BuildMovementInput(player, profile, ref input);
            }

            TryScheduleSlotSwitch(player, ref input);

            if (Random.value < 0.002f && player.GetSlotItemId(player.ActiveSlot) > 0)
                input.Buttons.Set((int)PlayerActionButtons.UseItemAction, true);

            if (attackTarget == null)
                TryImitateTargetAction(player, encounterTarget, ref input);

            LogDebug($"Input move={input.Move} look={input.Look} hasTarget={_hasTarget} target={_currentTarget} pauseUntil={_pauseUntil:F2}");
            return true;
        }

        private void BuildDeadInput(ref PlayerInputData input)
        {
            input.Move = Vector2.zero;
            input.Look = Vector2.zero;
            input.IsRunning = false;
            _runHeld = false;
            _hasTarget = false;
            _attackTarget = null;
            _proximitySince = -1f;
            _attackReleaseAt = -1f;
            ClearEncounterState();
            HaltAgentNavigation();
            if (_agent != null)
                _agent.ResetPath();
        }

        private void UpdateDecisionState(NetworkRunner runner, NetworkPlayer player, MimesisBehaviorProfile profile)
        {
            if (Time.time < _nextDecisionAt && _hasTarget)
                return;

            _nextDecisionAt = Time.time + _decisionInterval;

            _pauseUntil = 0f;
            if (!_hasTarget && _encounterFocusTarget == null && Time.time >= _encounterWatchUntil && Random.value < profile.PauseChancePerDecision * 0.35f)
            {
                _pauseUntil = Time.time + Random.Range(profile.PauseMinSeconds, profile.PauseMaxSeconds);
                LogDebug($"PauseSet until={_pauseUntil:F2} hasTarget={_hasTarget}");
            }

            if (_hasTarget && Vector3.Distance(transform.position, _currentTarget) <= _reachDistance)
                _hasTarget = false;

            if (!_hasTarget && TrySelectTarget(runner, player, out var target))
            {
                _currentTarget = target;
                _hasTarget = true;
                LogDebug($"Target acquired: {_currentTarget}");
            }
        }

        private bool TrySelectTarget(NetworkRunner runner, NetworkPlayer self, out Vector3 target)
        {
            target = transform.position;
            if (TrySelectLootSearchTarget(self, out target))
                return true;

            var desiredOrigin = transform.position;

            if (!NavMesh.SamplePosition(desiredOrigin, out var originHit, Mathf.Max(_wanderRadius, _maxNavSampleDistance), NavMesh.AllAreas))
            {
                LogDebug($"Origin not on NavMesh. origin={desiredOrigin}");
                return false;
            }

            var sampleRadius = Mathf.Max(_wanderRadius, _maxNavSampleDistance);
            for (int i = 0; i < _targetSearchAttempts; i++)
            {
                var random = Random.insideUnitCircle * _wanderRadius;
                var desired = originHit.position + new Vector3(random.x, 0f, random.y);
                if (!NavMesh.SamplePosition(desired, out var hit, sampleRadius, NavMesh.AllAreas))
                    continue;

                if ((hit.position - self.transform.position).sqrMagnitude < _reachDistance * _reachDistance)
                    continue;

                if (!HasReachablePath(self.transform.position, hit.position))
                    continue;

                target = hit.position;
                return true;
            }

            return false;
        }

        private void BuildMovementInput(NetworkPlayer player, MimesisBehaviorProfile profile, ref PlayerInputData input)
        {
            if (!_hasTarget)
                return;

            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
            {
                LogDebug("MoveStop: agent invalid/off navmesh");
                input.Move = Vector2.zero;
                return;
            }

            if (!_agent.pathPending && _agent.remainingDistance <= _reachDistance)
            {
                _hasTarget = false;
                LogDebug("MoveStop: reached target");
                input.Move = Vector2.zero;
                return;
            }

            var desiredVel = _agent.desiredVelocity;
            desiredVel.y = 0f;
            if (desiredVel.sqrMagnitude < 0.0001f)
            {
                if (!_agent.pathPending && _agent.pathStatus != NavMeshPathStatus.PathComplete)
                    _agent.SetDestination(_currentTarget);

                LogDebug($"MoveStop: desiredVel=0 pathPending={_agent.pathPending} pathStatus={_agent.pathStatus} rem={_agent.remainingDistance:F2}");
                input.Move = Vector2.zero;
                return;
            }

            var desiredDir = desiredVel.normalized;
            var localDir = transform.InverseTransformDirection(desiredDir);
            var targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            var yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
            var lookX = BuildLookInput(yawDelta, 1f);
            input.Look = new Vector2(lookX, 0f);

            // Digital keyboard-like input: only -1/0/1 per axis.
            var strafeSign = Mathf.Abs(localDir.x) >= 0.35f ? Mathf.Sign(localDir.x) : 0f;
            var forwardSign = Mathf.Abs(localDir.z) >= 0.35f ? Mathf.Sign(localDir.z) : 0f;
            input.Move = new Vector2(strafeSign, forwardSign);
            var runCandidateDistance = _agent.pathPending ? Vector3.Distance(transform.position, _currentTarget) : Mathf.Max(0f, _agent.remainingDistance);
            input.IsRunning = EvaluateRunHold(forwardSign > 0f, runCandidateDistance, _runStartDistance, _runStopDistance);



        }

        private void BuildEncounterInput(NetworkPlayer self, NetworkPlayer targetPlayer, MimesisBehaviorProfile profile, ref PlayerInputData input)
        {
            if (targetPlayer == null)
                return;

            var targetPosition = targetPlayer.transform.position;
            var selfPosition = transform.position;
            var toTarget = targetPosition - selfPosition;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
                return;

            var desiredDir = toTarget.normalized;
            var targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            var yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
            var lookX = BuildLookInput(yawDelta, Mathf.Lerp(0.9f, 1.4f, Mathf.Clamp01(profile.TurnResponsiveness / 18f)));
            input.Look = new Vector2(lookX, 0f);

            var distance = toTarget.magnitude;

            if (Time.time >= _nextEncounterMoveDecisionAt)
            {
                var forward = 0f;
                if (distance > _encounterOuterDistance)
                    forward = 1f;
                else if (distance < _encounterInnerDistance)
                    forward = Random.value < profile.BackpedalPreference ? -1f : 0f;
                else if (Random.value < profile.BackpedalPreference * 0.15f)
                    forward = -1f;

                if (Time.time >= _nextEncounterStrafeSwitchAt)
                {
                    _encounterStrafeSign = Random.value < 0.5f ? -1 : 1;
                    _nextEncounterStrafeSwitchAt = Time.time + Random.Range(_encounterStrafeSwitchMin, _encounterStrafeSwitchMax);
                }

                var strafe = 0f;
                var strafeChance = Mathf.Clamp01((_encounterStrafeChance + profile.StrafePreference) * 0.5f);
                if (Random.value < strafeChance)
                    strafe = _encounterStrafeSign;

                _encounterMove = new Vector2(strafe, forward);
                _nextEncounterMoveDecisionAt = Time.time + Random.Range(_encounterMoveDecisionMin, Mathf.Max(_encounterMoveDecisionMin + 0.01f, _encounterMoveDecisionMax));
            }

            if (Mathf.Abs(yawDelta) > 120f)
                _encounterMove = Vector2.zero;

            var desiredMove = BuildEncounterNavMove(self, targetPosition, desiredDir, distance, profile);
            input.Move = desiredMove;
            input.IsRunning = EvaluateRunHold(desiredMove.y > 0.1f, distance, _encounterRunStartDistance, _encounterOuterDistance + 0.25f);
        }

        private Vector2 BuildEncounterNavMove(NetworkPlayer self, Vector3 targetPosition, Vector3 desiredDir, float distance, MimesisBehaviorProfile profile)
        {
            if (_agent == null || !_agent.isOnNavMesh || self == null)
                return _encounterMove;

            var desiredDistance = distance;
            if (_encounterMove.y > 0.5f)
                desiredDistance = Mathf.Max(_encounterInnerDistance + 0.1f, distance - 0.75f);
            else if (_encounterMove.y < -0.5f)
                desiredDistance = Mathf.Min(_encounterOuterDistance + 0.75f, distance + 0.85f);
            else
                desiredDistance = Mathf.Clamp(distance, _encounterInnerDistance + 0.15f, _encounterOuterDistance);

            var tangent = Vector3.Cross(Vector3.up, desiredDir).normalized;
            var tangentOffset = tangent * (_encounterMove.x * Mathf.Lerp(0.85f, 1.4f, Mathf.Clamp01(profile.StrafePreference)));
            var desiredPoint = targetPosition - desiredDir * desiredDistance + tangentOffset;

            if (!NavMesh.SamplePosition(desiredPoint, out var sampled, 1.8f, NavMesh.AllAreas) ||
                !HasReachablePath(self.transform.position, sampled.position))
            {
                var fallbackPoint = targetPosition - desiredDir * Mathf.Clamp(desiredDistance, _encounterInnerDistance + 0.1f, _encounterOuterDistance + 0.25f);
                if (!NavMesh.SamplePosition(fallbackPoint, out sampled, 2.2f, NavMesh.AllAreas) ||
                    !HasReachablePath(self.transform.position, sampled.position))
                    return Vector2.zero;
            }

            _agent.speed = Mathf.Max(1.35f, profile.TargetMoveSpeed * 5.1f);
            _agent.acceleration = 14f;
            _agent.angularSpeed = 720f;
            _agent.stoppingDistance = 0.05f;
            _agent.SetDestination(sampled.position);

            var desiredVelocity = _agent.desiredVelocity;
            desiredVelocity.y = 0f;
            if (desiredVelocity.sqrMagnitude < 0.0001f)
                return Vector2.zero;

            var localDesired = self.transform.InverseTransformDirection(desiredVelocity.normalized);
            return new Vector2(
                Mathf.Clamp(localDesired.x, -1f, 1f),
                Mathf.Clamp(localDesired.z, -1f, 1f));
        }

        private void UpdateAttackState(NetworkPlayer self, NetworkPlayer encounterTarget)
        {
            if (self == null || self.IsDead)
            {
                _attackTarget = null;
                _proximitySince = -1f;
                _attackReleaseAt = -1f;
                _playerLookAwaySince = -1f;
                _playerObservedSince = -1f;
                _attackRunCycleStartedAt = -1f;
                _nextAttackMoveDecisionAt = 0f;
                _attackMove = Vector2.zero;
                _nextAttackUseAt = 0f;
                ResetAttackPriming();
                ResetRetaliationState();
                return;
            }

            if (_attackTarget != null)
            {
                if (_attackTarget.IsDead)
                {
                    _attackTarget = null;
                    _proximitySince = -1f;
                    _attackReleaseAt = -1f;
                    _playerLookAwaySince = -1f;
                    _playerObservedSince = -1f;
                    _attackRunCycleStartedAt = -1f;
                    _nextAttackMoveDecisionAt = 0f;
                    _attackMove = Vector2.zero;
                    _nextAttackUseAt = 0f;
                    ResetAttackPriming();
                    return;
                }

                var chaseDistance = Vector3.Distance(self.transform.position, _attackTarget.transform.position);
                if (chaseDistance <= _attackChaseBreakDistance)
                {
                    _attackReleaseAt = -1f;
                    return;
                }

                if (_attackReleaseAt < 0f)
                    _attackReleaseAt = Time.time + _attackReleaseGraceSeconds;

                if (Time.time >= _attackReleaseAt)
                {
                    _attackTarget = null;
                    _proximitySince = -1f;
                    _attackReleaseAt = -1f;
                    _playerLookAwaySince = -1f;
                    _playerObservedSince = -1f;
                    _attackRunCycleStartedAt = -1f;
                    _nextAttackMoveDecisionAt = 0f;
                    _attackMove = Vector2.zero;
                    _nextAttackUseAt = 0f;
                    ResetAttackPriming();
                }

                return;
            }

            if (TryResolveRetaliationTarget(self, out var retaliationTarget))
            {
                _attackTarget = retaliationTarget;
                _attackReleaseAt = -1f;
                _proximitySince = -1f;
                _playerLookAwaySince = -1f;
                _playerObservedSince = -1f;
                _attackRunCycleStartedAt = Time.time + Random.Range(0f, Mathf.Max(0.2f, _attackRunCycleDuration));
                _nextAttackMoveDecisionAt = 0f;
                _attackMove = Vector2.zero;
                _nextAttackUseAt = Time.time;
                ResetAttackPriming();
                ResetRetaliationState();
                return;
            }

            if (encounterTarget == null || encounterTarget.IsDead)
            {
                _proximitySince = -1f;
                _playerLookAwaySince = -1f;
                _playerObservedSince = -1f;
                _attackRunCycleStartedAt = -1f;
                _nextAttackMoveDecisionAt = 0f;
                _attackMove = Vector2.zero;
                _nextAttackUseAt = 0f;
                if (_silentFallbackLastSeenAt < 0f || (Time.time - _silentFallbackLastSeenAt) > Mathf.Max(0.5f, _silentFallbackTargetMemorySeconds))
                    ResetAttackPriming();
                return;
            }

            var distance = Vector3.Distance(self.transform.position, encounterTarget.transform.position);
            if (distance > _attackTriggerDistance)
                _proximitySince = -1f;
            else
            {
                if (_proximitySince < 0f)
                    _proximitySince = Time.time;
            }

            var playerForward = encounterTarget.GetViewTransform().forward;
            var toNpc = self.transform.position - encounterTarget.transform.position;
            toNpc.y = 0f;
            var playerLooksAtNpc = false;
            if (toNpc.sqrMagnitude > 0.0001f)
            {
                toNpc.Normalize();
                var lookDot = Vector3.Dot(playerForward.normalized, toNpc);
                playerLooksAtNpc = lookDot >= _attackStartWhenPlayerLooksAwayDot;
            }

            if (playerLooksAtNpc)
            {
                if (_playerObservedSince < 0f)
                    _playerObservedSince = Time.time;
                _playerLookAwaySince = -1f;
            }
            else
            {
                if (_playerLookAwaySince < 0f)
                    _playerLookAwaySince = Time.time;
                _playerObservedSince = -1f;
            }

            var triggeredByCloseProximity = _proximitySince >= 0f && (Time.time - _proximitySince) >= _attackTriggerHoldSeconds;
            var triggeredByLookAway = _playerLookAwaySince >= 0f && (Time.time - _playerLookAwaySince) >= _attackLookAwayDelay;
            var triggeredByLongWatch = _playerObservedSince >= 0f && (Time.time - _playerObservedSince) >= _attackWatchTimeout;

            var targetPlayerId = encounterTarget.Object != null && encounterTarget.Object.InputAuthority != PlayerRef.None
                ? encounterTarget.Object.InputAuthority.PlayerId
                : 0;
            if (targetPlayerId > 0)
                _silentFallbackLastSeenAt = Time.time;

            if (targetPlayerId != _attackDialogueTargetPlayerId)
            {
                _attackDialogueTargetPlayerId = targetPlayerId;
                _lastDialogueUseSequence = encounterTarget.LastUseActionSequence;
                _dialoguePhraseCount = 0;
                _attackDecisionMade = false;
                _attackDecisionIsAttack = false;
                _attackDecisionAt = -1f;

                if (_silentFallbackTargetPlayerId > 0 && _silentFallbackTargetPlayerId != targetPlayerId)
                {
                    _silentFallbackTargetPlayerId = 0;
                    _silentFallbackEligibleAt = -1f;
                    _silentFallbackNextRollAt = -1f;
                    _silentFallbackLastSeenAt = -1f;
                }
            }

            if (playerLooksAtNpc && encounterTarget.LastUseActionSequence != _lastDialogueUseSequence)
            {
                var delta = Mathf.Max(1, encounterTarget.LastUseActionSequence - _lastDialogueUseSequence);
                _dialoguePhraseCount += delta;
                _lastDialogueUseSequence = encounterTarget.LastUseActionSequence;
                _attackDecisionMade = false;
                _attackDecisionIsAttack = false;
                _attackDecisionAt = -1f;
            }

            if (_requireDialogueBeforeAttack)
            {
                var requiredPhrases = Mathf.Max(1, _requiredDialoguePhrases);
                if (_dialoguePhraseCount < requiredPhrases)
                {
                    if (!TrySilentFallbackDecision(targetPlayerId, playerLooksAtNpc))
                        return;
                }

                if (_dialoguePhraseCount >= requiredPhrases)
                {
                    if (!_attackDecisionMade)
                        PlanDialogueOutcome();

                    if (!_attackDecisionMade)
                        return;

                    if (!_attackDecisionIsAttack)
                        return;

                    if (Time.time < _attackDecisionAt)
                        return;
                }
            }

            if (!_requireDialogueBeforeAttack)
                _silentFallbackEligibleAt = -1f;

            if (!triggeredByCloseProximity && !triggeredByLookAway && !triggeredByLongWatch)
                return;

            _attackTarget = encounterTarget;
            _attackReleaseAt = -1f;
            _proximitySince = -1f;
            _playerLookAwaySince = -1f;
            _playerObservedSince = -1f;
            _attackRunCycleStartedAt = Time.time + Random.Range(0f, Mathf.Max(0.2f, _attackRunCycleDuration));
            _nextAttackMoveDecisionAt = 0f;
            _attackMove = Vector2.zero;
            _nextAttackUseAt = Time.time;
            ResetAttackPriming();
        }

        private void PlanDialogueOutcome()
        {
            _attackDecisionMade = true;

            var attackChance = Mathf.Clamp01(_attackAfterDialogueChance);
            var disengageChance = Mathf.Clamp01(_disengageAfterDialogueChance);
            if (attackChance + disengageChance > 1f)
            {
                var scale = 1f / (attackChance + disengageChance);
                attackChance *= scale;
                disengageChance *= scale;
            }

            var roll = Random.value;
            if (roll <= attackChance)
            {
                _attackDecisionIsAttack = true;
                var minDelay = Mathf.Max(0f, _attackAfterDialogueDelayMin);
                var maxDelay = Mathf.Max(minDelay, _attackAfterDialogueDelayMax);
                _attackDecisionAt = Time.time + Random.Range(minDelay, maxDelay);
                LogDebug($"Dialogue outcome=ATTACK in {(_attackDecisionAt - Time.time):F2}s");
                return;
            }

            _attackDecisionIsAttack = false;
            _attackDecisionAt = -1f;

            if (roll <= attackChance + disengageChance)
            {
                LogDebug("Dialogue outcome=DISENGAGE");
                ExitEncounterToWatch();
                return;
            }

            var ignoreMin = Mathf.Max(0.1f, _ignoreAfterDialogueMin);
            var ignoreMax = Mathf.Max(ignoreMin, _ignoreAfterDialogueMax);
            _encounterWatchUntil = Time.time + Random.Range(ignoreMin, ignoreMax);
            LogDebug($"Dialogue outcome=IGNORE until {_encounterWatchUntil:F2}");
            ClearEncounterState();
        }

        private bool TrySilentFallbackDecision(int targetPlayerId, bool playerLooksAtNpc)
        {
            if (!_allowSilentAttackFallback || targetPlayerId <= 0)
                return false;

            if (_silentFallbackTargetPlayerId != targetPlayerId)
            {
                _silentFallbackTargetPlayerId = targetPlayerId;
                var minDelay = Mathf.Max(2f, _silentFallbackDelayMin);
                var maxDelay = Mathf.Max(minDelay, _silentFallbackDelayMax);
                _silentFallbackEligibleAt = Time.time + Random.Range(minDelay, maxDelay);
                _silentFallbackNextRollAt = _silentFallbackEligibleAt;
            }

            if (_silentFallbackEligibleAt < 0f || Time.time < _silentFallbackEligibleAt)
                return false;

            if (Time.time < _silentFallbackNextRollAt)
                return false;

            var minInterval = Mathf.Max(0.5f, _silentFallbackRollIntervalMin);
            var maxInterval = Mathf.Max(minInterval, _silentFallbackRollIntervalMax);
            _silentFallbackNextRollAt = Time.time + Random.Range(minInterval, maxInterval);

            var baseChance = Mathf.Clamp01(_silentFallbackAttackChancePerRoll);
            var visibilityFactor = playerLooksAtNpc ? 0.6f : 1.3f;
            var rollChance = Mathf.Clamp01(baseChance * visibilityFactor);
            if (Random.value > rollChance)
                return false;

            _attackDecisionMade = true;
            _attackDecisionIsAttack = true;
            _attackDecisionAt = Time.time;
            LogDebug("Silent fallback outcome=ATTACK");
            return true;
        }

        private void ResetAttackPriming()
        {
            _attackDialogueTargetPlayerId = 0;
            _lastDialogueUseSequence = -1;
            _dialoguePhraseCount = 0;
            _attackDecisionMade = false;
            _attackDecisionIsAttack = false;
            _attackDecisionAt = -1f;
            _silentFallbackTargetPlayerId = 0;
            _silentFallbackEligibleAt = -1f;
            _silentFallbackNextRollAt = -1f;
            _silentFallbackLastSeenAt = -1f;
        }

        private void OnSelfDamaged(NetworkPlayer attacker, int damage)
        {
            if (!_retaliateOnPlayerDamage || !Object.HasStateAuthority || _player == null || !_player.IsNpc || damage <= 0)
                return;

            if (attacker == null || attacker.IsDead || attacker.IsNpc || attacker.Object == null || attacker.Object.InputAuthority == PlayerRef.None)
                return;

            var attackerPlayerId = attacker.Object.InputAuthority.PlayerId;
            if (attackerPlayerId <= 0)
                return;

            if (_retaliationTargetPlayerId != attackerPlayerId ||
                (_retaliationLastHitAt >= 0f && (Time.time - _retaliationLastHitAt) > Mathf.Max(0.25f, _retaliationHitMemorySeconds)))
            {
                _retaliationTargetPlayerId = attackerPlayerId;
                _retaliationHitCount = 0;
                var minHits = Mathf.Max(1, _retaliationHitsMin);
                var maxHits = Mathf.Max(minHits, _retaliationHitsMax);
                _retaliationHitsRequired = Random.Range(minHits, maxHits + 1);
                _retaliationForceAttackAt = -1f;
            }

            _retaliationHitCount++;
            _retaliationLastHitAt = Time.time;

            if (_retaliationHitCount < _retaliationHitsRequired || _retaliationForceAttackAt >= 0f)
                return;

            var minDelay = Mathf.Max(0f, _retaliationAttackDelayMin);
            var maxDelay = Mathf.Max(minDelay, _retaliationAttackDelayMax);
            _retaliationForceAttackAt = Time.time + Random.Range(minDelay, maxDelay);
            LogDebug($"Retaliation primed target={attackerPlayerId} hits={_retaliationHitCount}/{_retaliationHitsRequired} delay={(_retaliationForceAttackAt - Time.time):F2}s");
        }

        private bool TryResolveRetaliationTarget(NetworkPlayer self, out NetworkPlayer target)
        {
            target = null;
            if (!_retaliateOnPlayerDamage || _retaliationTargetPlayerId <= 0 || _retaliationForceAttackAt < 0f)
                return false;

            if (_retaliationLastHitAt >= 0f && (Time.time - _retaliationLastHitAt) > Mathf.Max(0.25f, _retaliationHitMemorySeconds))
            {
                ResetRetaliationState();
                return false;
            }

            if (Time.time < _retaliationForceAttackAt)
                return false;

            if (Runner == null)
            {
                ResetRetaliationState();
                return false;
            }

            foreach (var playerRef in Runner.ActivePlayers)
            {
                var playerObject = Runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    continue;

                var candidate = playerObject.GetComponent<NetworkPlayer>();
                if (candidate == null || candidate == self || candidate.IsNpc || candidate.IsDead || candidate.Object == null || candidate.Object.InputAuthority == PlayerRef.None)
                    continue;

                if (candidate.Object.InputAuthority.PlayerId != _retaliationTargetPlayerId)
                    continue;

                target = candidate;
                return true;
            }

            ResetRetaliationState();
            return false;
        }

        private bool TrySelectLootSearchTarget(NetworkPlayer self, out Vector3 target)
        {
            target = transform.position;
            var points = _lootSpawnPoints?.Points;
            if (self == null || points == null || points.Count == 0)
                return false;

            var candidates = new List<LootSpawnPoint>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i];
                if (point == null)
                    continue;

                if ((point.transform.position - self.transform.position).sqrMagnitude <= _reachDistance * _reachDistance)
                    continue;

                candidates.Add(point);
            }

            if (candidates.Count == 0)
                return false;

            for (int i = candidates.Count - 1; i > 0; i--)
            {
                var swap = Random.Range(0, i + 1);
                (candidates[i], candidates[swap]) = (candidates[swap], candidates[i]);
            }

            var attempts = Mathf.Min(candidates.Count, Mathf.Max(_targetSearchAttempts, 6));
            for (int i = 0; i < attempts; i++)
            {
                var point = candidates[i];
                if (!NavMesh.SamplePosition(point.transform.position, out var hit, Mathf.Max(1.5f, _maxNavSampleDistance), NavMesh.AllAreas))
                    continue;

                if (!HasReachablePath(self.transform.position, hit.position))
                    continue;

                target = hit.position;
                return true;
            }

            return false;
        }

        private void ResetRetaliationState()
        {
            _retaliationTargetPlayerId = 0;
            _retaliationHitCount = 0;
            _retaliationHitsRequired = 0;
            _retaliationLastHitAt = -1f;
            _retaliationForceAttackAt = -1f;
        }

        private NetworkPlayer ResolveAttackTarget()
        {
            if (_attackTarget == null)
                return null;

            if (_attackTarget.IsDead)
                return null;

            return _attackTarget;
        }

        private void BuildAttackInput(NetworkPlayer self, NetworkPlayer target, ref PlayerInputData input)
        {
            if (self == null || target == null)
                return;

            var toTarget = target.transform.position - self.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
                return;

            var desiredDir = toTarget.normalized;
            var distance = toTarget.magnitude;
            var targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            var yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
            input.Look = new Vector2(BuildLookInput(yawDelta, 1.45f), 0f);

            var stopDistance = Mathf.Max(0.5f, _attackApproachStopDistance);
            var retreatDistance = Mathf.Max(0.25f, stopDistance * 0.65f);
            if (Time.time >= _nextAttackMoveDecisionAt)
            {
                var forwardSign = 0f;
                if (distance > _attackTriggerDistance + 0.3f)
                {
                    forwardSign = 1f;
                }
                else if (distance > stopDistance)
                {
                    forwardSign = Random.value < 0.9f ? 1f : 0f;
                }
                else if (distance < retreatDistance)
                {
                    forwardSign = Random.value < 0.2f ? -1f : 0f;
                }
                else
                {
                    if (Random.value < _attackPauseChance)
                        forwardSign = 0f;
                    else
                        forwardSign = Random.value < 0.82f ? 1f : 0f;
                }

                if (Mathf.Abs(yawDelta) > 100f)
                    forwardSign = 0f;

                var strafeSign = 0f;
                if (Mathf.Abs(yawDelta) < 75f && Random.value < _attackStrafeChance)
                {
                    if (Random.value < 0.22f)
                        _attackStrafeSign = -_attackStrafeSign;
                    strafeSign = _attackStrafeSign;
                }

                _attackMove = new Vector2(strafeSign, forwardSign);
                _nextAttackMoveDecisionAt = Time.time + Random.Range(
                    Mathf.Max(0.05f, _attackMoveDecisionMin),
                    Mathf.Max(_attackMoveDecisionMin + 0.01f, _attackMoveDecisionMax));
            }

            var desiredMove = BuildAttackNavMove(self, target.transform.position, desiredDir, distance, stopDistance);
            input.Move = desiredMove;
            var forwardMove = desiredMove.y;
            var wantsRun = EvaluateRunHold(
                forwardMove > 0f,
                distance,
                Mathf.Max(stopDistance + 0.25f, _attackRunStartDistance),
                Mathf.Max(stopDistance, _attackTriggerDistance));
            input.IsRunning = ApplyNpcRunLimiter(wantsRun);

            if (HasAttackLineOfSight(self, target) &&
                distance <= _attackTriggerDistance + 0.15f &&
                Mathf.Abs(yawDelta) <= 70f &&
                Time.time >= _nextAttackUseAt)
            {
                input.Buttons.Set((int)PlayerActionButtons.UseItemAction, true);
                var useMin = Mathf.Max(0.05f, _attackUseIntervalMin);
                var useMax = Mathf.Max(useMin + 0.01f, _attackUseIntervalMax);
                _nextAttackUseAt = Time.time + Random.Range(useMin, useMax);
            }
        }

        private Vector2 BuildAttackNavMove(NetworkPlayer self, Vector3 targetPosition, Vector3 desiredDir, float distance, float stopDistance)
        {
            if (_agent == null || !_agent.isOnNavMesh || self == null)
                return _attackMove;

            var desiredDistance = Mathf.Clamp(stopDistance, 0.6f, _attackTriggerDistance);
            if (_attackMove.y > 0.2f)
                desiredDistance = Mathf.Max(0.7f, stopDistance - 0.05f);
            else if (_attackMove.y < -0.2f)
                desiredDistance = stopDistance + 0.6f;

            var tangent = Vector3.Cross(Vector3.up, desiredDir).normalized;
            var tangentOffset = tangent * (_attackMove.x * 0.9f);
            var desiredPoint = targetPosition - desiredDir * desiredDistance + tangentOffset;

            if (!NavMesh.SamplePosition(desiredPoint, out var sampled, 1.8f, NavMesh.AllAreas) ||
                !HasReachablePath(self.transform.position, sampled.position))
            {
                var chasePoint = targetPosition - desiredDir * desiredDistance;
                if (!NavMesh.SamplePosition(chasePoint, out sampled, 2.4f, NavMesh.AllAreas) ||
                    !HasReachablePath(self.transform.position, sampled.position))
                {
                    _agent.SetDestination(targetPosition);
                    var directVelocity = _agent.desiredVelocity;
                    directVelocity.y = 0f;
                    if (directVelocity.sqrMagnitude < 0.0001f)
                        return Vector2.zero;

                    var directLocal = self.transform.InverseTransformDirection(directVelocity.normalized);
                    return new Vector2(
                        Mathf.Clamp(directLocal.x, -1f, 1f),
                        Mathf.Clamp(directLocal.z, -1f, 1f));
                }
            }

            _agent.speed = Mathf.Max(1.45f, (_tracker != null ? _tracker.GetProfileForPlayer(self.MimicSourcePlayerId).TargetMoveSpeed : MimesisBehaviorProfile.Default.TargetMoveSpeed) * 5.35f);
            _agent.acceleration = 16f;
            _agent.angularSpeed = 720f;
            _agent.stoppingDistance = 0.05f;
            _agent.SetDestination(sampled.position);

            var desiredVelocity = _agent.desiredVelocity;
            desiredVelocity.y = 0f;
            if (desiredVelocity.sqrMagnitude < 0.0001f)
                return Vector2.zero;

            var localDesired = self.transform.InverseTransformDirection(desiredVelocity.normalized);
            return new Vector2(
                Mathf.Clamp(localDesired.x, -1f, 1f),
                Mathf.Clamp(localDesired.z, -1f, 1f));
        }

        private static bool HasAttackLineOfSight(NetworkPlayer self, NetworkPlayer target)
        {
            if (self == null || target == null)
                return false;

            var from = self.transform.position + Vector3.up * 1.25f;
            var to = target.transform.position + Vector3.up * 1.15f;
            if (!Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore))
                return true;

            var hitPlayer = hit.collider != null ? hit.collider.GetComponentInParent<NetworkPlayer>() : null;
            return hitPlayer == target;
        }

        private bool ApplyNpcRunLimiter(bool wantsRun)
        {
            if (!wantsRun)
            {
                _attackRunCycleStartedAt = -1f;
                return false;
            }

            var cycle = Mathf.Max(0.2f, _attackRunCycleDuration);
            if (_attackRunCycleStartedAt < 0f)
                _attackRunCycleStartedAt = Time.time;

            var elapsed = Time.time - _attackRunCycleStartedAt;
            if (elapsed >= cycle)
            {
                _attackRunCycleStartedAt = Time.time;
                elapsed = 0f;
            }

            var runWindow = cycle * Mathf.Clamp01(_attackRunDutyCycle);
            return elapsed <= runWindow;
        }

        private void BuildWatchInput(NetworkRunner runner, NetworkPlayer self, ref PlayerInputData input)
        {
            input.Move = Vector2.zero;
            input.IsRunning = false;
            _runHeld = false;
            var visible = FindEncounterTarget(runner, self);
            if (visible == null)
                return;

            var toTarget = visible.transform.position - self.transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f)
                return;

            var desiredDir = toTarget.normalized;
            var targetYaw = Mathf.Atan2(desiredDir.x, desiredDir.z) * Mathf.Rad2Deg;
            var yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
            var lookX = BuildLookInput(yawDelta, 0.8f);
            input.Look = new Vector2(lookX, 0f);
        }

        private NetworkPlayer FindEncounterTarget(NetworkRunner runner, NetworkPlayer self)
        {
            NetworkPlayer best = null;
            var bestDist = _encounterRange;
            var eye = self.transform.position + Vector3.up * 1.6f;

            foreach (var playerRef in runner.ActivePlayers)
            {
                var obj = runner.GetPlayerObject(playerRef);
                if (obj == null)
                    continue;

                var candidate = obj.GetComponent<NetworkPlayer>();
                if (candidate == null || candidate == self || candidate.IsNpc || candidate.IsDead)
                    continue;

                var targetPos = candidate.transform.position + Vector3.up * 1.6f;
                var dist = Vector3.Distance(self.transform.position, candidate.transform.position);
                if (dist > bestDist)
                    continue;

                var rayDir = targetPos - eye;
                var rayDistance = rayDir.magnitude;
                if (rayDistance > 0.001f)
                {
                    rayDir /= rayDistance;
                    if (Physics.Raycast(eye, rayDir, out var hitInfo, rayDistance, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hitInfo.transform.IsChildOf(self.transform))
                        {
                            var secondOrigin = eye + rayDir * 0.3f;
                            var secondDistance = Mathf.Max(0f, rayDistance - 0.3f);
                            if (secondDistance > 0.01f && Physics.Raycast(secondOrigin, rayDir, out var secondHit, secondDistance, ~0, QueryTriggerInteraction.Ignore))
                            {
                                if (!secondHit.transform.IsChildOf(candidate.transform))
                                    continue;
                            }
                        }
                        else if (!hitInfo.transform.IsChildOf(candidate.transform))
                        {
                            continue;
                        }
                    }
                }

                bestDist = dist;
                best = candidate;
            }

            return best;
        }

        private NetworkPlayer ResolveEncounterTarget(NetworkRunner runner, NetworkPlayer self)
        {
            var candidate = FindEncounterTarget(runner, self);

            if (_encounterFocusTarget == null)
            {
                if (candidate != null)
                {
                    var candidateDistance = Vector3.Distance(self.transform.position, candidate.transform.position);
                    if (Time.time >= _encounterWatchUntil || candidateDistance <= _encounterReengageDistance)
                    {
                        _encounterFocusTarget = candidate;
                        _lastEncounterDistance = candidateDistance;
                        _encounterWatchUntil = 0f;
                        _lastObservedTargetUseSequence = candidate.LastUseActionSequence;
                        _lastObservedTargetUseAt = Time.time;
                        _pendingImitateAt = -1f;
                        _pendingImitateItemId = 0;
                        _pendingImitateCount = 0;
                    }
                }

                return _encounterFocusTarget;
            }

            if (candidate == null)
            {
                ClearEncounterState();
                return null;
            }

            if (candidate != _encounterFocusTarget)
            {
                _encounterFocusTarget = candidate;
                _lastObservedTargetUseSequence = candidate.LastUseActionSequence;
                _lastObservedTargetUseAt = Time.time;
                _pendingImitateAt = -1f;
                _pendingImitateItemId = 0;
                _pendingImitateCount = 0;
            }

            var currentDistance = Vector3.Distance(self.transform.position, _encounterFocusTarget.transform.position);
            if (ShouldDisengageEncounter(self, _encounterFocusTarget, currentDistance))
            {
                LogDebug($"Encounter disengage dist={currentDistance:F2}");
                ExitEncounterToWatch();
                return null;
            }

            _lastEncounterDistance = currentDistance;
            return _encounterFocusTarget;
        }

        private bool ShouldDisengageEncounter(NetworkPlayer self, NetworkPlayer target, float currentDistance)
        {
            if (target == null)
                return true;

            if (_lastEncounterDistance < 0f)
                return false;

            var distanceGrowth = currentDistance - _lastEncounterDistance;
            if (distanceGrowth < _encounterDistanceGrowthToDisengage)
                return false;

            if (currentDistance <= _encounterDisengageDistance)
                return false;

            var targetForward = target.GetViewTransform().forward;
            var toNpc = (self.transform.position - target.transform.position);
            toNpc.y = 0f;
            if (toNpc.sqrMagnitude < 0.0001f)
                return false;

            toNpc.Normalize();
            var lookDot = Vector3.Dot(targetForward.normalized, toNpc);
            return lookDot <= _encounterDisengagePlayerLookDot;
        }

        private void ExitEncounterToWatch()
        {
            ClearEncounterState();
            var minDuration = Mathf.Max(0.1f, _encounterWatchMinDuration);
            var maxDuration = Mathf.Max(minDuration, _encounterWatchMaxDuration);
            _encounterWatchUntil = Time.time + Random.Range(minDuration, maxDuration);
        }

        private void ClearEncounterState()
        {
            _encounterFocusTarget = null;
            _encounterMove = Vector2.zero;
            _nextEncounterMoveDecisionAt = 0f;
            _lastEncounterDistance = -1f;
            _lastObservedTargetUseSequence = -1;
            _lastObservedTargetUseAt = -1f;
            _pendingImitateAt = -1f;
            _pendingImitateInterval = 0.12f;
            _pendingImitateItemId = 0;
            _pendingImitateCount = 0;
            _runHeld = false;
            _playerLookAwaySince = -1f;
            _playerObservedSince = -1f;
            _attackRunCycleStartedAt = -1f;
            _nextAttackMoveDecisionAt = 0f;
            _attackMove = Vector2.zero;
            _nextAttackUseAt = 0f;
            ResetAttackPriming();
        }

        private void TryImitateTargetAction(NetworkPlayer self, NetworkPlayer encounterTarget, ref PlayerInputData input)
        {
            if (self == null || encounterTarget == null)
                return;

            var targetSequence = encounterTarget.LastUseActionSequence;
            if (_lastObservedTargetUseSequence < 0)
            {
                _lastObservedTargetUseSequence = targetSequence;
                _lastObservedTargetUseAt = Time.time;
            }

            if (targetSequence != _lastObservedTargetUseSequence)
            {
                var sequenceDelta = Mathf.Max(1, targetSequence - _lastObservedTargetUseSequence);
                var observedGap = _lastObservedTargetUseAt < 0f ? _imitateBurstIntervalMax : Mathf.Max(0.01f, Time.time - _lastObservedTargetUseAt);
                _lastObservedTargetUseSequence = targetSequence;
                _lastObservedTargetUseAt = Time.time;

                var targetActiveItemId = encounterTarget.GetSlotItemId(encounterTarget.ActiveSlot);
                if (targetActiveItemId > 0)
                {
                    if (_pendingImitateItemId != targetActiveItemId)
                    {
                        _pendingImitateItemId = targetActiveItemId;
                        _pendingImitateCount = 0;
                    }

                    _pendingImitateCount += sequenceDelta;
                    var burstMin = Mathf.Max(0.02f, _imitateBurstIntervalMin);
                    var burstMax = Mathf.Max(burstMin, _imitateBurstIntervalMax);
                    _pendingImitateInterval = Mathf.Clamp(observedGap * Random.Range(0.8f, 1.25f), burstMin, burstMax);

                    if (_pendingImitateAt < 0f)
                    {
                        var minDelay = Mathf.Max(0f, _imitateDelayMin);
                        var maxDelay = Mathf.Max(minDelay, _imitateDelayMax);
                        _pendingImitateAt = Time.time + Random.Range(minDelay, maxDelay);
                    }
                }
            }

            if (_pendingImitateAt < 0f || Time.time < _pendingImitateAt || _pendingImitateItemId <= 0 || _pendingImitateCount <= 0)
                return;

            var didImitate = false;
            var currentNpcItemId = self.GetSlotItemId(self.ActiveSlot);
            if (currentNpcItemId == _pendingImitateItemId)
            {
                if (Random.value <= _imitateSameItemChance)
                {
                    input.Buttons.Set((int)PlayerActionButtons.UseItemAction, true);
                    didImitate = true;
                }
            }
            else if (Random.value <= _imitateSwitchToItemChance)
            {
                for (int i = 0; i < self.SlotCount; i++)
                {
                    if (self.GetSlotItemId(i) != _pendingImitateItemId)
                        continue;

                    input.SelectedSlot = i;
                    input.Buttons.Set((int)PlayerActionButtons.UseItemAction, true);
                    didImitate = true;
                    break;
                }
            }

            _pendingImitateCount--;
            if (_pendingImitateCount <= 0)
            {
                _pendingImitateAt = -1f;
                _pendingImitateItemId = 0;
                _pendingImitateCount = 0;
                return;
            }

            // Keep imitating bursts; if action failed this tick, retry shortly.
            var retryScale = didImitate ? 1f : 0.6f;
            _pendingImitateAt = Time.time + Mathf.Max(0.02f, _pendingImitateInterval * retryScale);
        }

        private bool EnsureAgent()
        {
            if (_agent == null)
                _agent = GetComponent<NavMeshAgent>();

            if (_agent == null && _player != null && _player.IsNpc)
                _agent = gameObject.AddComponent<NavMeshAgent>();

            if (_agent == null)
                return false;

            _agent.updatePosition = false;
            _agent.updateRotation = false;
            _agent.autoBraking = false;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            _agent.avoidancePriority = 50;

            if (!_agent.enabled)
                _agent.enabled = true;

            if (_agent.isOnNavMesh)
                return true;

            if (NavMesh.SamplePosition(transform.position, out var hit, 4f, NavMesh.AllAreas))
            {
                _agent.Warp(hit.position);
                return _agent.isOnNavMesh;
            }

            return false;
        }

        private void SyncAgentPose()
        {
            if (_agent == null)
                return;

            _agent.nextPosition = transform.position;
        }

        private void HaltAgentNavigation()
        {
            if (_agent == null)
                return;

            _agent.isStopped = true;
            _agent.velocity = Vector3.zero;
        }

        private void ResumeAgentNavigation()
        {
            if (_agent == null)
                return;

            _agent.isStopped = false;
        }

        private void UpdateAgentDestination(NetworkRunner runner, NetworkPlayer player)
        {
            if (_agent == null || !_agent.isOnNavMesh || !_hasTarget)
                return;

            _agent.speed = Mathf.Max(1.25f, (_tracker != null ? _tracker.Profile.TargetMoveSpeed : MimesisBehaviorProfile.Default.TargetMoveSpeed) * 5f);
            _agent.acceleration = 12f;
            _agent.angularSpeed = 720f;
            _agent.stoppingDistance = _reachDistance;
            _agent.SetDestination(_currentTarget);
        }

        private void CheckStuckAndRepath(NetworkRunner runner, NetworkPlayer player)
        {
            if (_agent == null || !_agent.isOnNavMesh || !_hasTarget)
                return;

            if (Time.time < _nextStuckCheckAt)
                return;

            _nextStuckCheckAt = Time.time + _stuckCheckInterval;
            var moved = Vector3.Distance(transform.position, _lastStuckCheckPos);
            _lastStuckCheckPos = transform.position;
            var remaining = _agent.remainingDistance;

            if (_agent.pathPending || _agent.remainingDistance <= _reachDistance * 2f)
            {
                _lastRemainingDistance = remaining;
                _stuckChecksWithoutProgress = 0;
                return;
            }

            var progress = _lastRemainingDistance < 0f ? 999f : _lastRemainingDistance - remaining;
            _lastRemainingDistance = remaining;
            if (moved >= _stuckMoveThreshold && progress > 0.05f)
            {
                _stuckChecksWithoutProgress = 0;
                return;
            }

            _stuckChecksWithoutProgress++;
            if (_stuckChecksWithoutProgress < _stuckChecksBeforeRetarget)
                return;

            _stuckChecksWithoutProgress = 0;

            if (_agent.pathStatus == NavMeshPathStatus.PathInvalid || _agent.pathStatus == NavMeshPathStatus.PathPartial)
                _agent.ResetPath();

            if (TrySelectTarget(runner, player, out var retarget))
            {
                _currentTarget = retarget;
                _agent.ResetPath();
                _agent.SetDestination(_currentTarget);
                LogDebug($"Repath due to stuck. New target: {_currentTarget}");
            }
        }

        private bool HasReachablePath(Vector3 from, Vector3 to)
        {
            if (_candidatePath == null)
                _candidatePath = new NavMeshPath();

            if (!NavMesh.SamplePosition(from, out var fromHit, 2f, NavMesh.AllAreas))
                return false;

            if (!NavMesh.CalculatePath(fromHit.position, to, NavMesh.AllAreas, _candidatePath))
                return false;

            return _candidatePath.status == NavMeshPathStatus.PathComplete
                   && _candidatePath.corners != null
                   && _candidatePath.corners.Length >= 2;
        }

        private float BuildLookInput(float yawDelta, float gainMultiplier)
        {
            var absYaw = Mathf.Abs(yawDelta);
            if (absYaw <= _lookDeadZone)
                return 0f;

            if (absYaw >= _lookSnapAngle)
                return Mathf.Sign(yawDelta) * _maxLookInput;

            return Mathf.Clamp(yawDelta * _lookGain * gainMultiplier, -_maxLookInput, _maxLookInput);
        }

        private bool EvaluateRunHold(bool canRunForward, float distanceToGoal, float startDistance, float stopDistance)
        {
            if (!canRunForward)
            {
                _runHeld = false;
                return false;
            }

            var start = Mathf.Max(stopDistance + 0.01f, startDistance);
            var stop = Mathf.Max(0.1f, stopDistance);

            if (!_runHeld && distanceToGoal >= start)
                _runHeld = true;
            else if (_runHeld && distanceToGoal <= stop)
                _runHeld = false;

            return _runHeld;
        }

        private void TryScheduleSlotSwitch(NetworkPlayer player, ref PlayerInputData input)
        {
            if (Time.time < _nextSlotSwitchAt)
                return;

            var minInterval = Mathf.Max(1f, _slotSwitchMinInterval);
            var maxInterval = Mathf.Max(minInterval, _slotSwitchMaxInterval);
            _nextSlotSwitchAt = Time.time + Random.Range(minInterval, maxInterval);

            var nonEmpty = 0;
            var activeHasItem = player.GetSlotItemId(player.ActiveSlot) > 0;
            for (int i = 0; i < player.SlotCount; i++)
            {
                if (player.GetSlotItemId(i) > 0)
                    nonEmpty++;
            }

            if (nonEmpty <= 1)
                return;

            if (activeHasItem && Random.value < 0.78f)
                return;

            for (int i = 0; i < 12; i++)
            {
                var idx = Random.Range(0, player.SlotCount);
                if (idx == player.ActiveSlot)
                    continue;

                if (player.GetSlotItemId(idx) <= 0)
                    continue;

                input.SelectedSlot = idx;
                return;
            }
        }

        private void LogDebug(string message)
        {
            if (!_debugLogs)
                return;

            if (Time.time < _nextDebugAt)
                return;

            _nextDebugAt = Time.time + _debugInterval;
            Debug.Log($"[NpcBrain:{name}] {message}", this);
        }

    }
}

