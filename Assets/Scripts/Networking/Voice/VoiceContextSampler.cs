using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Captures the current world state of a player for voice phrase context.
    /// Used by HostVoiceCaptureService when finalizing a phrase to store
    /// what the player was doing when they spoke.
    /// </summary>
    public class VoiceContextSampler
    {
        private const float NearPlayerRadius = 10f;
        private const float LookingAtPlayerRadius = 12f;
        private const float LookingAtPlayerDotThreshold = 0.75f;
        private const float RunSpeedThreshold = 3f;
        private const float MoveSpeedThreshold = 0.3f;

        /// <summary>
        /// Samples the current context for a given player.
        /// </summary>
        /// <param name="player">The player whose context to capture</param>
        /// <param name="allPlayers">All active players in the session (for proximity checks)</param>
        public VoicePhraseContext Sample(NetworkPlayer player, IReadOnlyList<NetworkPlayer> allPlayers)
        {
            var context = new VoicePhraseContext();

            // Safety: if the player's NetworkObject isn't spawned yet, return default context
            if (player == null || player.Object == null || !player.Object.IsValid)
            {
                Debug.LogWarning("[VoiceContextSampler] Player not spawned yet, returning default context");
                return context;
            }

            var playerTransform = player.transform;
            context.Position = playerTransform.position;

            // Build look direction from yaw/pitch via the view transform
            var viewTransform = player.GetViewTransform();
            context.LookDirection = viewTransform != null ? viewTransform.forward : playerTransform.forward;

            // Determine action state from player properties
            context.ActionState = DeriveActionState(player);

            // Get currently held item ID
            context.HeldItemId = player.GetSlotItemId(player.ActiveSlot);

            // Check proximity to other players
            context.IsNearOtherPlayer = CheckNearOtherPlayer(player, allPlayers);
            context.IsLookingAtOtherPlayer = CheckLookingAtOtherPlayer(player, allPlayers);

            return context;
        }

        private PlayerActionState DeriveActionState(NetworkPlayer player)
        {
            try
            {
                // Check if using an item (action sequence changed recently)
                if (player.LastUseActionSequence > 0)
                {
                    int heldItemId = player.GetSlotItemId(player.ActiveSlot);
                    if (heldItemId > 0)
                        return PlayerActionState.UsingItem;
                    return PlayerActionState.Interacting;
                }

                if (player.IsRunning)
                    return PlayerActionState.Running;

                // Use the NetworkCharacterController velocity to detect movement
                var controller = player.GetComponent<NetworkCharacterController>();
                if (controller != null)
                {
                    float speed = controller.Velocity.magnitude;
                    if (speed > RunSpeedThreshold)
                        return PlayerActionState.Running;
                    if (speed > MoveSpeedThreshold)
                        return PlayerActionState.Moving;
                }
            }
            catch (System.InvalidOperationException)
            {
                // Networked properties not available yet (before Spawned)
                Debug.LogWarning("[VoiceContextSampler] Networked properties not ready, returning Idle");
            }

            return PlayerActionState.Idle;
        }

        private bool CheckNearOtherPlayer(NetworkPlayer player, IReadOnlyList<NetworkPlayer> allPlayers)
        {
            if (allPlayers == null)
                return false;

            var pos = player.transform.position;
            float radiusSqr = NearPlayerRadius * NearPlayerRadius;

            for (int i = 0; i < allPlayers.Count; i++)
            {
                var other = allPlayers[i];
                if (other == null || other == player || other.IsNpc)
                    continue;

                // Skip players that aren't fully spawned
                if (other.Object == null || !other.Object.IsValid)
                    continue;

                float distSqr = (other.transform.position - pos).sqrMagnitude;
                if (distSqr <= radiusSqr)
                    return true;
            }

            return false;
        }

        private bool CheckLookingAtOtherPlayer(NetworkPlayer player, IReadOnlyList<NetworkPlayer> allPlayers)
        {
            if (allPlayers == null)
                return false;

            var viewTransform = player.GetViewTransform();
            var origin = (viewTransform != null ? viewTransform.position : player.transform.position) + Vector3.up * 0.1f;
            var lookDir = viewTransform != null ? viewTransform.forward : player.transform.forward;
            if (lookDir.sqrMagnitude < 0.0001f)
                return false;

            lookDir.Normalize();
            var maxDistanceSqr = LookingAtPlayerRadius * LookingAtPlayerRadius;

            for (int i = 0; i < allPlayers.Count; i++)
            {
                var other = allPlayers[i];
                if (other == null || other == player || other.IsNpc)
                    continue;

                if (other.Object == null || !other.Object.IsValid || other.IsDead || other.CurrentHealth <= 0)
                    continue;

                var targetPos = other.transform.position + Vector3.up * 1.6f;
                var toTarget = targetPos - origin;
                var distSqr = toTarget.sqrMagnitude;
                if (distSqr > maxDistanceSqr || distSqr < 0.0001f)
                    continue;

                var dirToTarget = toTarget.normalized;
                var dot = Vector3.Dot(lookDir, dirToTarget);
                if (dot < LookingAtPlayerDotThreshold)
                    continue;

                var distance = Mathf.Sqrt(distSqr);
                if (Physics.Raycast(origin, dirToTarget, out var hit, distance, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.transform.IsChildOf(other.transform))
                        continue;
                }

                return true;
            }

            return false;
        }
    }
}
