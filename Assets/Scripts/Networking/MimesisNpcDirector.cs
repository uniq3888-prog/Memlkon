using System.Collections.Generic;
using BehaviourInject;
using Fusion;
using MimesisClone.Loot;
using MimesisClone.Networking.Voice;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MimesisBehaviorTracker))]
    public class MimesisNpcDirector : MonoBehaviour
    {
        [SerializeField]
        private NpcSpawnPointRegistry _npcSpawnPoints;

        [SerializeField]
        private LootSpawnPointRegistry _lootSpawnPoints;

        private const int MaxMimicCap = 3;

        [SerializeField]
        [Min(0f)]
        private float _safeSpawnDistance = 8f;

        [SerializeField]
        [Range(10f, 180f)]
        private float _playerViewAngle = 90f;

        [SerializeField]
        [Min(0f)]
        private float _spawnDelayAfterFirstLootMin = 25f;

        [SerializeField]
        [Min(0f)]
        private float _spawnDelayAfterFirstLootMax = 45f;

        [SerializeField]
        [Range(1, 10)]
        private int _lootPickupsBeforeSpawnMin = 1;

        [SerializeField]
        [Range(1, 10)]
        private int _lootPickupsBeforeSpawnMax = 4;

        [Inject]
        public IFusionSession FusionSession;

        private readonly List<NetworkObject> _spawnedNpcs = new();
        private MimesisBehaviorTracker _behaviorTracker;
        private float _nextSpawnAttemptTime;
        private bool _spawnGateOpenedByLoot;
        private float _spawnGateOpenAt;
        private int _lootPickupCount;
        private int _lootPickupsRequiredForSpawn;
        private NetworkRunner _sessionRunner;
        private bool _sessionActive;
        private bool _spawningEnabled = true;
        private bool _hadAliveMimics;
        private bool _respawnCycleDelayPending;
        private float _respawnCycleDelayUntil;

        [SerializeField]
        [Min(0.1f)]
        private float _spawnAttemptInterval = 1.25f;

        [SerializeField]
        [Min(0f)]
        private float _respawnCycleDelaySeconds = 60f;

        [SerializeField]
        private bool _debugLogs = true;

        private void Awake()
        {
            if (_npcSpawnPoints == null)
                _npcSpawnPoints = GetComponentInChildren<NpcSpawnPointRegistry>(true);
            _behaviorTracker = GetComponent<MimesisBehaviorTracker>();
            RollLootPickupThreshold();
            ResetSessionState();
        }

        private void OnEnable()
        {
            NetworkPlayer.LootPickedUp += HandleLootPickedUp;
            NetworkPlayer.PlayerKilled += HandlePlayerKilled;
        }

        private void OnDisable()
        {
            NetworkPlayer.LootPickedUp -= HandleLootPickedUp;
            NetworkPlayer.PlayerKilled -= HandlePlayerKilled;
        }

        private void Update()
        {
            var runner = FusionSession?.Runner;
            var serverRunning = runner != null && runner.IsRunning && runner.IsServer;
            if (!serverRunning)
            {
                if (_sessionActive)
                {
                    ResetSessionState();
                    _sessionActive = false;
                    _sessionRunner = null;
                }
                return;
            }

            if (!_sessionActive || _sessionRunner != runner)
            {
                ResetSessionState();
                RollLootPickupThreshold();
                _sessionRunner = runner;
                _sessionActive = true;
            }

            if (_npcSpawnPoints == null)
                _npcSpawnPoints = ResolveNpcRegistryFromLoadedScenes();

            if (_lootSpawnPoints == null)
                _lootSpawnPoints = ResolveLootRegistryFromLoadedScenes();

            CleanupNpcList(runner);
            UpdateRespawnCycleDelayState();

            MaintainNpcPopulation(runner);

            if (_behaviorTracker != null)
                _behaviorTracker.Tick(runner);
        }

        private void ResetSessionState()
        {
            _spawnGateOpenedByLoot = false;
            _spawnGateOpenAt = 0f;
            _nextSpawnAttemptTime = 0f;
            _lootPickupCount = 0;
            _spawnedNpcs.Clear();
            _npcSpawnPoints = null;
            _lootSpawnPoints = null;
            _spawningEnabled = true;
            _hadAliveMimics = false;
            _respawnCycleDelayPending = false;
            _respawnCycleDelayUntil = 0f;
        }

        private void RollLootPickupThreshold()
        {
            var minPickups = Mathf.Max(1, _lootPickupsBeforeSpawnMin);
            var maxPickups = Mathf.Max(minPickups, _lootPickupsBeforeSpawnMax);
            _lootPickupsRequiredForSpawn = Random.Range(minPickups, maxPickups + 1);
        }

        private void MaintainNpcPopulation(NetworkRunner runner)
        {
            if (!_spawningEnabled)
                return;

            if (_respawnCycleDelayPending)
            {
                if (Time.time < _respawnCycleDelayUntil)
                    return;

                _respawnCycleDelayPending = false;
                PurgeDeadMimics(runner);
                if (_debugLogs)
                    Debug.Log("[NpcDirector] Respawn cycle delay finished. Starting new mimic cycle.", this);
            }

            if (!_spawnGateOpenedByLoot)
                return;

            if (Time.time < _spawnGateOpenAt)
                return;

            var humanPlayers = CountHumanPlayers(runner);
            if (humanPlayers <= 0)
                return;

            var desiredNpcCount = Mathf.Min(MaxMimicCap, GetDesiredNpcCount(humanPlayers));
            var aliveNpcCount = CountAliveMimics();
            if (aliveNpcCount >= desiredNpcCount)
                return;

            if (Time.time < _nextSpawnAttemptTime)
                return;

            _nextSpawnAttemptTime = Time.time + _spawnAttemptInterval;

            if (!TryFindSpawnTransform(runner, out var spawnPos, out var spawnRot))
            {
                if (_debugLogs)
                    Debug.Log($"[NpcDirector] No valid spawn point. humans={humanPlayers} aliveNpc={aliveNpcCount}/{desiredNpcCount}", this);
                return;
            }

            if (!TryGetInventoryDonor(runner, out var donor))
            {
                if (_debugLogs)
                    Debug.Log("[NpcDirector] Waiting for an available unique donor player.", this);
                return;
            }

            SpawnNpc(runner, spawnPos, spawnRot, donor);
            if (_debugLogs)
                Debug.Log($"[NpcDirector] Spawned NPC at {spawnPos}. aliveNpc={CountAliveMimics()}/{desiredNpcCount}", this);
        }

        private void UpdateRespawnCycleDelayState()
        {
            var hasAliveMimics = CountAliveMimics() > 0;
            if (!hasAliveMimics && _hadAliveMimics)
            {
                var delay = Mathf.Max(0f, _respawnCycleDelaySeconds);
                if (delay > 0f)
                {
                    _respawnCycleDelayPending = true;
                    _respawnCycleDelayUntil = Time.time + delay;
                    if (_debugLogs)
                        Debug.Log($"[NpcDirector] All mimics eliminated. New cycle in {delay:F1}s.", this);
                }
            }

            _hadAliveMimics = hasAliveMimics;
        }

        private int CountHumanPlayers(NetworkRunner runner)
        {
            var count = 0;
            foreach (var playerRef in runner.ActivePlayers)
            {
                var obj = runner.GetPlayerObject(playerRef);
                if (obj == null)
                    continue;

                var player = obj.GetComponent<NetworkPlayer>();
                if (player != null && !player.IsNpc)
                    count++;
            }

            return count;
        }

        private bool TryFindSpawnTransform(NetworkRunner runner, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;

            var points = _npcSpawnPoints?.Points;
            if (points == null || points.Count == 0)
                return false;

            var shuffled = new List<NpcSpawnPoint>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] != null)
                    shuffled.Add(points[i]);
            }

            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                var swap = Random.Range(0, i + 1);
                (shuffled[i], shuffled[swap]) = (shuffled[swap], shuffled[i]);
            }

            for (int i = 0; i < shuffled.Count; i++)
            {
                var point = shuffled[i];
                if (point == null)
                    continue;

                if (IsSpawnPointSafeFromPlayers(runner, point.transform))
                {
                    position = point.transform.position;
                    rotation = point.transform.rotation;
                    return true;
                }
            }

            return false;
        }

        private static NpcSpawnPointRegistry ResolveNpcRegistryFromLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                var roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    var registry = roots[r].GetComponentInChildren<NpcSpawnPointRegistry>(true);
                    if (registry != null)
                        return registry;
                }
            }

            return null;
        }

        private static LootSpawnPointRegistry ResolveLootRegistryFromLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                var roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    var registry = roots[r].GetComponentInChildren<LootSpawnPointRegistry>(true);
                    if (registry != null)
                        return registry;
                }
            }

            return null;
        }

        private bool IsSpawnPointSafeFromPlayers(NetworkRunner runner, Transform spawn)
        {
            foreach (var playerRef in runner.ActivePlayers)
            {
                var obj = runner.GetPlayerObject(playerRef);
                if (obj == null)
                    continue;

                var player = obj.GetComponent<NetworkPlayer>();
                if (player == null || player.IsNpc)
                    continue;

                var view = player.GetViewTransform();
                var toSpawn = spawn.position - view.position;
                var distance = toSpawn.magnitude;
                if (distance < _safeSpawnDistance)
                    return false;

                if (distance <= 0.01f)
                    continue;

                var angle = Vector3.Angle(view.forward, toSpawn / distance);
                if (angle > _playerViewAngle * 0.5f)
                    continue;

                if (!Physics.Linecast(view.position, spawn.position, out var hit, ~0, QueryTriggerInteraction.Ignore))
                    return false;

                if (hit.transform == spawn || hit.transform.IsChildOf(spawn))
                    return false;
            }

            return true;
        }

        private void SpawnNpc(NetworkRunner runner, Vector3 position, Quaternion rotation, NetworkPlayer donor)
        {
            var prefab = Resources.Load<NetworkObject>("Network/Player");
            if (prefab == null)
                return;

            var npcObject = runner.Spawn(prefab, position, rotation, PlayerRef.None);
            if (npcObject == null)
                return;

            var player = npcObject.GetComponent<NetworkPlayer>();
            if (player == null)
            {
                runner.Despawn(npcObject);
                return;
            }

            player.SetNpcFlag(true);
            player.SetMimicSourcePlayer(donor);
            if (donor != null)
                player.CopyInventoryFrom(donor);

            var brain = npcObject.GetComponent<MimesisNpcBrain>();
            if (brain == null)
            {
                if (_debugLogs)
                    Debug.LogWarning("[NpcDirector] Spawned player prefab has no MimesisNpcBrain component.", this);
                runner.Despawn(npcObject);
                return;
            }

            brain.Configure(_behaviorTracker, _lootSpawnPoints);
            brain.ConfigureDebug(false, 1f);

            _spawnedNpcs.Add(npcObject);
        }


        private bool TryGetInventoryDonor(NetworkRunner runner, out NetworkPlayer donor)
        {
            donor = null;
            var preferredCandidates = new List<NetworkPlayer>();
            var fallbackCandidates = new List<NetworkPlayer>();
            var usedDonorIds = new HashSet<int>();
            CollectAssignedDonorIds(usedDonorIds);

            foreach (var playerRef in runner.ActivePlayers)
            {
                var obj = runner.GetPlayerObject(playerRef);
                if (obj == null)
                    continue;

                var player = obj.GetComponent<NetworkPlayer>();
                if (player == null || player.IsNpc)
                    continue;

                var donorId = GetDonorPlayerId(player);
                if (donorId <= 0 || usedDonorIds.Contains(donorId))
                    continue;

                if (player.HasAnyLoot())
                    preferredCandidates.Add(player);
                else
                    fallbackCandidates.Add(player);
            }

            if (preferredCandidates.Count > 0)
            {
                donor = preferredCandidates[Random.Range(0, preferredCandidates.Count)];
                return true;
            }

            if (fallbackCandidates.Count == 0)
                return false;

            donor = fallbackCandidates[Random.Range(0, fallbackCandidates.Count)];
            return true;
        }

        private void HandlePlayerKilled(NetworkPlayer victim, NetworkPlayer killer)
        {
            if (victim == null || killer == null)
                return;

            if (!killer.IsNpc || victim.IsNpc)
                return;

            var runner = FusionSession?.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            CleanupNpcList(runner);
            var humanPlayers = CountHumanPlayers(runner);
            var desiredNpcCount = Mathf.Min(MaxMimicCap, GetDesiredNpcCount(humanPlayers));
            if (CountAliveMimics() >= desiredNpcCount)
                return;

            var donorId = GetDonorPlayerId(victim);
            if (donorId <= 0)
                return;

            var usedDonorIds = new HashSet<int>();
            CollectAssignedDonorIds(usedDonorIds);
            if (usedDonorIds.Contains(donorId))
                return;

            SpawnNpc(runner, victim.transform.position, victim.transform.rotation, victim);
            if (_debugLogs)
                Debug.Log($"[NpcDirector] Spawned replacement mimic from killed player donor={donorId}. aliveNpc={CountAliveMimics()}/{desiredNpcCount}", this);
        }

        private static int GetDesiredNpcCount(int humanPlayers)
        {
            if (humanPlayers <= 0)
                return 0;

            if (humanPlayers <= 2)
                return 1;

            if (humanPlayers == 3)
                return 2;

            return 3;
        }

        private static int GetDonorPlayerId(NetworkPlayer player)
        {
            if (player == null || player.Object == null || !player.Object.IsValid || player.Object.InputAuthority == PlayerRef.None)
                return 0;

            return player.Object.InputAuthority.PlayerId;
        }

        private void CollectAssignedDonorIds(HashSet<int> donorIds)
        {
            if (donorIds == null)
                return;

            donorIds.Clear();
            for (int i = 0; i < _spawnedNpcs.Count; i++)
            {
                var npcObj = _spawnedNpcs[i];
                if (npcObj == null || !npcObj.IsValid)
                    continue;

                var npcPlayer = npcObj.GetComponent<NetworkPlayer>();
                if (npcPlayer == null || !npcPlayer.IsNpc)
                    continue;
                if (npcPlayer.IsDead)
                    continue;

                if (npcPlayer.MimicSourcePlayerId > 0)
                    donorIds.Add(npcPlayer.MimicSourcePlayerId);
            }
        }

        private void HandleLootPickedUp(NetworkPlayer picker, int itemId)
        {
            if (picker == null || picker.IsNpc)
                return;

            var runner = FusionSession?.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            if (_spawnGateOpenedByLoot)
                return;

            _lootPickupCount++;
            if (_lootPickupCount < _lootPickupsRequiredForSpawn)
            {
                if (_debugLogs)
                    Debug.Log($"[NpcDirector] Loot pickup {_lootPickupCount}/{_lootPickupsRequiredForSpawn}. Waiting before opening spawn gate.", this);
                return;
            }

            _spawnGateOpenedByLoot = true;
            var minDelay = Mathf.Max(0f, _spawnDelayAfterFirstLootMin);
            var maxDelay = Mathf.Max(minDelay, _spawnDelayAfterFirstLootMax);
            _spawnGateOpenAt = Time.time + Random.Range(minDelay, maxDelay);

            if (_debugLogs)
                Debug.Log($"[NpcDirector] Spawn gate opened by loot pickup (itemId={itemId}) by {picker.name}. Pickups={_lootPickupCount}/{_lootPickupsRequiredForSpawn}. Next spawn window at {_spawnGateOpenAt:F2}.", this);
        }

        private void CleanupNpcList(NetworkRunner runner = null)
        {
            for (int i = _spawnedNpcs.Count - 1; i >= 0; i--)
            {
                var obj = _spawnedNpcs[i];
                if (obj == null || !obj.IsValid)
                    _spawnedNpcs.RemoveAt(i);
            }
        }

        private int CountAliveMimics()
        {
            var alive = 0;
            for (int i = 0; i < _spawnedNpcs.Count; i++)
            {
                var obj = _spawnedNpcs[i];
                if (obj == null || !obj.IsValid)
                    continue;

                var player = obj.GetComponent<NetworkPlayer>();
                if (player == null || !player.IsNpc || player.IsDead)
                    continue;

                alive++;
            }

            return alive;
        }

        private void PurgeDeadMimics(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            for (int i = _spawnedNpcs.Count - 1; i >= 0; i--)
            {
                var obj = _spawnedNpcs[i];
                if (obj == null || !obj.IsValid)
                {
                    _spawnedNpcs.RemoveAt(i);
                    continue;
                }

                var player = obj.GetComponent<NetworkPlayer>();
                if (player == null || !player.IsNpc)
                {
                    _spawnedNpcs.RemoveAt(i);
                    continue;
                }

                if (!player.IsDead)
                    continue;

                runner.Despawn(obj);
                _spawnedNpcs.RemoveAt(i);
            }
        }

        public void SetSpawningEnabled(bool enabled)
        {
            _spawningEnabled = enabled;
        }

        public void DespawnAllNpcs()
        {
            var runner = FusionSession?.Runner;
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            for (int i = _spawnedNpcs.Count - 1; i >= 0; i--)
            {
                var npcObj = _spawnedNpcs[i];
                if (npcObj == null || !npcObj.IsValid)
                    continue;

                runner.Despawn(npcObj);
            }

            _spawnedNpcs.Clear();
        }
    }
}
