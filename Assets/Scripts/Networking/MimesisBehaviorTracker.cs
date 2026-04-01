using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public class MimesisBehaviorTracker : MonoBehaviour
    {
        private sealed class PlayerBehaviorState
        {
            public Vector3 LastPosition;
            public float LastYaw;
            public bool HasLastSample;
            public readonly List<Vector3> Anchors = new();
            public MimesisBehaviorProfile Profile = MimesisBehaviorProfile.Default;
        }

        [SerializeField]
        [Min(0.1f)]
        private float _sampleInterval = 0.5f;

        private readonly Dictionary<int, PlayerBehaviorState> _playerStates = new();
        private float _nextSampleAt;
        private MimesisBehaviorProfile _profile = MimesisBehaviorProfile.Default;

        [SerializeField]
        [Min(4)]
        private int _maxAnchors = 96;

        [SerializeField]
        [Min(0.1f)]
        private float _anchorMinDistance = 1.6f;

        public MimesisBehaviorProfile Profile => _profile;

        public void Tick(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            if (Time.time < _nextSampleAt)
                return;

            _nextSampleAt = Time.time + _sampleInterval;

            var speedAccum = 0f;
            var speedCount = 0;
            var pauseCount = 0;
            var yawSpeedAccum = 0f;
            var yawCount = 0;
            var movingSamples = 0;
            var strafeSamples = 0;
            var backpedalSamples = 0;
            var runForwardSamples = 0;

            foreach (var playerRef in runner.ActivePlayers)
            {
                var obj = runner.GetPlayerObject(playerRef);
                if (obj == null)
                    continue;

                var player = obj.GetComponent<NetworkPlayer>();
                if (player == null || player.IsNpc)
                    continue;

                var playerId = player.Object != null && player.Object.InputAuthority != PlayerRef.None
                    ? player.Object.InputAuthority.PlayerId
                    : 0;
                if (playerId <= 0)
                    continue;

                if (!_playerStates.TryGetValue(playerId, out var state))
                {
                    state = new PlayerBehaviorState();
                    _playerStates[playerId] = state;
                }

                var pos = player.transform.position;
                var yaw = player.transform.eulerAngles.y;

                if (state.HasLastSample)
                {
                    var delta = pos - state.LastPosition;
                    var speed = delta.magnitude / Mathf.Max(_sampleInterval, 0.01f);
                    speedAccum += speed;
                    speedCount++;
                    if (speed < 0.1f)
                        pauseCount++;

                    if (speed > 0.15f)
                    {
                        movingSamples++;
                        var localVel = player.transform.InverseTransformDirection(delta / Mathf.Max(_sampleInterval, 0.01f));
                        if (Mathf.Abs(localVel.x) > Mathf.Abs(localVel.z) && Mathf.Abs(localVel.x) > 0.15f)
                            strafeSamples++;

                        if (localVel.z < -0.1f)
                            backpedalSamples++;

                        // Approximate sprint detection from forward-biased high speed.
                        if (localVel.z > 0.65f && Mathf.Abs(localVel.x) < 0.2f && speed > 2.6f)
                            runForwardSamples++;
                    }

                    var yawSpeed = Mathf.Abs(Mathf.DeltaAngle(state.LastYaw, yaw)) / Mathf.Max(_sampleInterval, 0.01f);
                    yawSpeedAccum += yawSpeed;
                    yawCount++;
                }

                state.LastPosition = pos;
                state.LastYaw = yaw;
                state.HasLastSample = true;
                RegisterAnchor(state, pos);

                state.Profile = BuildProfileForPlayer(player, state);
            }

            if (speedCount == 0)
                return;

            var avgSpeed = speedAccum / speedCount;
            var pauseRatio = (float)pauseCount / speedCount;
            var avgYawSpeed = yawCount > 0 ? yawSpeedAccum / yawCount : 90f;
            var strafeRatio = movingSamples > 0 ? (float)strafeSamples / movingSamples : MimesisBehaviorProfile.Default.StrafePreference;
            var backpedalRatio = movingSamples > 0 ? (float)backpedalSamples / movingSamples : MimesisBehaviorProfile.Default.BackpedalPreference;
            var runRatio = movingSamples > 0 ? (float)runForwardSamples / movingSamples : MimesisBehaviorProfile.Default.RunForwardPreference;

            _profile = new MimesisBehaviorProfile
            {
                TargetMoveSpeed = Mathf.Clamp(avgSpeed / 3f, 0.35f, 1f),
                PauseChancePerDecision = Mathf.Clamp(0.1f + pauseRatio * 0.8f, 0.08f, 0.65f),
                PauseMinSeconds = 0.25f,
                PauseMaxSeconds = Mathf.Clamp(0.75f + pauseRatio * 2f, 0.8f, 2.4f),
                TurnResponsiveness = Mathf.Clamp(avgYawSpeed / 12f, 4f, 18f),
                StrafePreference = Mathf.Clamp(strafeRatio, 0.2f, 0.85f),
                BackpedalPreference = Mathf.Clamp(backpedalRatio, 0.05f, 0.6f),
                RunForwardPreference = Mathf.Clamp(runRatio, 0.05f, 0.75f)
            };
        }

        public MimesisBehaviorProfile GetProfileForPlayer(int playerId)
        {
            if (playerId > 0 && _playerStates.TryGetValue(playerId, out var state))
                return state.Profile;

            return _profile;
        }

        public bool TryGetImitationAnchor(Vector3 nearPosition, float maxDistance, out Vector3 anchor)
        {
            return TryGetImitationAnchorForPlayer(0, nearPosition, maxDistance, out anchor);
        }

        public bool TryGetImitationAnchorForPlayer(int playerId, Vector3 nearPosition, float maxDistance, out Vector3 anchor)
        {
            var anchors = playerId > 0 && _playerStates.TryGetValue(playerId, out var state)
                ? state.Anchors
                : null;

            if (anchors == null || anchors.Count == 0)
            {
                anchor = default;
                return false;
            }

            var candidates = 0;
            for (int i = 0; i < anchors.Count; i++)
            {
                if (Vector3.Distance(anchors[i], nearPosition) <= maxDistance)
                    candidates++;
            }

            if (candidates > 0)
            {
                var pick = Random.Range(0, candidates);
                for (int i = 0; i < anchors.Count; i++)
                {
                    if (Vector3.Distance(anchors[i], nearPosition) > maxDistance)
                        continue;

                    if (pick-- == 0)
                    {
                        anchor = anchors[i];
                        return true;
                    }
                }
            }

            anchor = anchors[Random.Range(0, anchors.Count)];
            return true;
        }

        private MimesisBehaviorProfile BuildProfileForPlayer(NetworkPlayer player, PlayerBehaviorState state)
        {
            if (player == null || state == null)
                return MimesisBehaviorProfile.Default;

            var currentVelocity = player.Object != null && player.Object.IsValid
                ? player.GetComponent<NetworkCharacterController>()?.Velocity ?? Vector3.zero
                : Vector3.zero;
            currentVelocity.y = 0f;
            var speed = currentVelocity.magnitude;
            var localVelocity = player.transform.InverseTransformDirection(currentVelocity);
            var isMoving = speed > 0.15f;
            var isStrafing = isMoving && Mathf.Abs(localVelocity.x) > Mathf.Abs(localVelocity.z) && Mathf.Abs(localVelocity.x) > 0.15f;
            var isBackpedaling = isMoving && localVelocity.z < -0.1f;
            var isRunningForward = player.IsRunning && localVelocity.z > 0.25f && Mathf.Abs(localVelocity.x) < 0.35f;
            var pauseBias = isMoving ? 0.12f : 0.55f;

            return new MimesisBehaviorProfile
            {
                TargetMoveSpeed = Mathf.Clamp(speed / 3f, 0.35f, 1f),
                PauseChancePerDecision = pauseBias,
                PauseMinSeconds = isMoving ? 0.2f : 0.55f,
                PauseMaxSeconds = isMoving ? 0.9f : 1.8f,
                TurnResponsiveness = Mathf.Clamp(Mathf.Abs(localVelocity.x) * 10f + Mathf.Abs(localVelocity.z) * 6f, 4f, 18f),
                StrafePreference = isStrafing ? 0.82f : 0.12f,
                BackpedalPreference = isBackpedaling ? 0.45f : 0.08f,
                RunForwardPreference = isRunningForward ? 0.78f : 0.16f
            };
        }

        private void RegisterAnchor(PlayerBehaviorState state, Vector3 position)
        {
            if (state == null)
                return;

            var anchors = state.Anchors;
            if (anchors.Count > 0)
            {
                var last = anchors[anchors.Count - 1];
                if (Vector3.Distance(last, position) < _anchorMinDistance)
                    return;
            }

            anchors.Add(position);
            if (anchors.Count > _maxAnchors)
                anchors.RemoveAt(0);
        }
    }
}
