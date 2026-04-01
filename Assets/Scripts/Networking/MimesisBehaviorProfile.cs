using UnityEngine;

namespace MimesisClone.Networking
{
    public struct MimesisBehaviorProfile
    {
        public float TargetMoveSpeed;
        public float PauseChancePerDecision;
        public float PauseMinSeconds;
        public float PauseMaxSeconds;
        public float TurnResponsiveness;
        public float StrafePreference;
        public float BackpedalPreference;
        public float RunForwardPreference;

        public static MimesisBehaviorProfile Default => new()
        {
            TargetMoveSpeed = 0.9f,
            PauseChancePerDecision = 0.22f,
            PauseMinSeconds = 0.35f,
            PauseMaxSeconds = 1.4f,
            TurnResponsiveness = 9f,
            StrafePreference = 0.45f,
            BackpedalPreference = 0.2f,
            RunForwardPreference = 0.22f
        };
    }
}
