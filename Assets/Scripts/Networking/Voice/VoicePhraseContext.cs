using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Snapshot of world state at the moment a voice phrase was spoken.
    /// Used for context-matching when deciding which phrase an NPC should play.
    /// </summary>
    public struct VoicePhraseContext
    {
        public Vector3 Position;
        public Vector3 LookDirection;
        public PlayerActionState ActionState;
        public int HeldItemId;
        public bool IsNearOtherPlayer;
        public bool IsLookingAtOtherPlayer;

        /// <summary>
        /// Computes a 0–1 similarity score between this context and another.
        /// Higher scores mean the NPC's current situation closely matches
        /// the situation when the phrase was originally spoken.
        /// </summary>
        public float MatchScore(VoicePhraseContext other)
        {
            float score = 0f;
            const float totalWeights = 5f;

            // Action state match (weight: 1.5) — most important
            if (ActionState == other.ActionState)
                score += 1.5f;

            // Proximity to other player match (weight: 1.0)
            if (IsNearOtherPlayer == other.IsNearOtherPlayer)
                score += 1.0f;

            // Looking at player match (weight: 1.0)
            if (IsLookingAtOtherPlayer == other.IsLookingAtOtherPlayer)
                score += 1.0f;

            // Look direction similarity (weight: 0.75)
            // Dot product: 1 = same direction, -1 = opposite
            float dot = Vector3.Dot(LookDirection.normalized, other.LookDirection.normalized);
            float lookScore = Mathf.Clamp01((dot + 1f) * 0.5f); // remap -1..1 to 0..1
            score += lookScore * 0.75f;

            // Held item match (weight: 0.75)
            if (HeldItemId == other.HeldItemId)
                score += 0.75f;

            return score / totalWeights;
        }
    }

    public enum PlayerActionState
    {
        Idle,
        Moving,
        Running,
        Interacting,
        UsingItem
    }
}
