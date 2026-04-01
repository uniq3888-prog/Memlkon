using MimesisClone.Audio;
using UnityEngine;

namespace MimesisClone.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class UiAudioSystem : MonoBehaviour
    {
        [SerializeField]
        private AudioSource _audioSource;

        [SerializeField]
        [Range(0f, 1f)]
        private float _hoverVolume = 0.28f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _clickVolume = 0.4f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _errorVolume = 0.5f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _confirmVolume = 0.5f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _pauseOpenVolume = 0.45f;

        private void Awake()
        {
            if (!EnsureAudioSource())
            {
                enabled = false;
                return;
            }
        }

        private bool EnsureAudioSource()
        {
            if (_audioSource == null)
            {
                if (!TryGetComponent(out _audioSource) || _audioSource == null)
                    _audioSource = gameObject.AddComponent<AudioSource>();
            }

            if (_audioSource == null)
            {
                Debug.LogError($"[{nameof(UiAudioSystem)}] Failed to resolve AudioSource on '{name}'.", this);
                return false;
            }

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.ignoreListenerPause = true;
            return true;
        }

        public void PlayHover() => Play("ui_hover", _hoverVolume);
        public void PlayClick() => Play("ui_click", _clickVolume);
        public void PlayError() => Play("ui_error", _errorVolume);
        public void PlayConfirm() => Play("ui_confirm", _confirmVolume);
        public void PlayPauseOpen() => Play("ui_pause_open", _pauseOpenVolume);

        private void Play(string clipName, float volume)
        {
            if (_audioSource == null && !EnsureAudioSource())
                return;

            var clip = GameSfxClipLibrary.Get(clipName);
            if (clip == null)
                return;

            _audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
