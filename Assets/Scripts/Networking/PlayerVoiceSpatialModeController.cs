using Fusion;
using UnityEngine;
#if FUSION_WEAVER
using Photon.Voice.Unity;
#endif

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkPlayer))]
    public sealed class PlayerVoiceSpatialModeController : MonoBehaviour
    {
        private NetworkPlayer _owner;

#if FUSION_WEAVER
        private Speaker _speaker;
        private AudioSource _voiceAudioSource;
        private float _nextResolveAt;
#endif

        private void Awake()
        {
            _owner = GetComponent<NetworkPlayer>();
        }

        private void LateUpdate()
        {
#if FUSION_WEAVER
            if (_owner == null || _owner.Runner == null || _owner.Object == null || !_owner.Object.IsValid)
                return;

            ResolveVoiceSource();
            if (_voiceAudioSource == null)
                return;

            var localPlayer = GetLocalPlayer(_owner.Runner);
            var localDead = localPlayer != null && localPlayer.IsDead && localPlayer.CurrentHealth <= 0;
            var ownerDead = _owner.IsDead && _owner.CurrentHealth <= 0;
            var shouldUseNonSpatial = (localDead && ownerDead) || (localPlayer != null && localPlayer.MatchWon);
            var targetSpatialBlend = shouldUseNonSpatial ? 0f : 1f;

            if (!Mathf.Approximately(_voiceAudioSource.spatialBlend, targetSpatialBlend))
                _voiceAudioSource.spatialBlend = targetSpatialBlend;
#endif
        }

#if FUSION_WEAVER
        private void ResolveVoiceSource()
        {
            if (_voiceAudioSource != null)
                return;

            if (Time.unscaledTime < _nextResolveAt)
                return;

            _nextResolveAt = Time.unscaledTime + 0.25f;
            if (_speaker == null)
                _speaker = GetComponentInChildren<Speaker>(true);

            if (_speaker != null)
                _voiceAudioSource = _speaker.GetComponent<AudioSource>();
        }

        private static NetworkPlayer GetLocalPlayer(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning)
                return null;

            var localRef = runner.LocalPlayer;
            if (localRef == PlayerRef.None)
                return null;

            var localObject = runner.GetPlayerObject(localRef);
            if (localObject == null)
                return null;

            return localObject.GetComponent<NetworkPlayer>();
        }
#endif
    }
}
