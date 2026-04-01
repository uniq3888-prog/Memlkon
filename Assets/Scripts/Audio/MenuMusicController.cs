using System.Collections;
using MimesisClone.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MimesisClone.Audio
{
    [DisallowMultipleComponent]
    public sealed class MenuMusicController : MonoBehaviour
    {
        [Header("Music")]
        [SerializeField]
        private AudioClip _menuMusicClip;

        [SerializeField]
        [Range(0f, 1f)]
        private float _menuMusicVolume = 0.55f;

        [Header("Scenes")]
        [SerializeField]
        private string _menuSceneName = "Menu";

        [Header("Fade")]
        [SerializeField]
        [Min(0.01f)]
        private float _fadeInDuration = 1.25f;

        [SerializeField]
        [Min(0.01f)]
        private float _fadeOutDuration = 1f;

        private AudioSource _audioSource;
        private Coroutine _fadeRoutine;
        private IGameSettingsService _settingsService;

        private void Awake()
        {
            EnsureAudioSource();
            ConfigureAudioSource();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (_settingsService != null)
                _settingsService.AudioChanged += OnAudioSettingsChanged;
            ApplyForScene(SceneManager.GetActiveScene(), immediate: true);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_settingsService != null)
                _settingsService.AudioChanged -= OnAudioSettingsChanged;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyForScene(scene, immediate: false);
        }

        public void Initialize(IGameSettingsService settingsService)
        {
            if (_settingsService != null)
                _settingsService.AudioChanged -= OnAudioSettingsChanged;

            _settingsService = settingsService;
            if (isActiveAndEnabled && _settingsService != null)
                _settingsService.AudioChanged += OnAudioSettingsChanged;
        }

        private void OnAudioSettingsChanged()
        {
            ApplyForScene(SceneManager.GetActiveScene(), immediate: true);
        }

        private void ApplyForScene(Scene scene, bool immediate)
        {
            if (_audioSource == null || _menuMusicClip == null)
                return;

            var isMenuScene = string.Equals(scene.name, _menuSceneName, System.StringComparison.Ordinal);
            if (isMenuScene)
            {
                var targetMenuVolume = GetEffectiveMenuVolume();
                if (_audioSource.clip != _menuMusicClip)
                    _audioSource.clip = _menuMusicClip;

                if (!_audioSource.isPlaying && targetMenuVolume > 0.0001f)
                {
                    _audioSource.volume = immediate ? targetMenuVolume : 0f;
                    _audioSource.Play();
                }

                if (immediate)
                {
                    _audioSource.volume = targetMenuVolume;
                    if (targetMenuVolume <= 0.0001f && _audioSource.isPlaying)
                        _audioSource.Stop();
                }
                else
                {
                    if (targetMenuVolume <= 0.0001f)
                    {
                        _audioSource.volume = 0f;
                        if (_audioSource.isPlaying)
                            _audioSource.Stop();
                    }
                    else
                    {
                        if (!_audioSource.isPlaying)
                        {
                            _audioSource.volume = 0f;
                            _audioSource.Play();
                        }

                        StartFade(targetMenuVolume, _fadeInDuration, stopOnComplete: false);
                    }
                }

                return;
            }

            if (immediate)
            {
                _audioSource.volume = 0f;
                if (_audioSource.isPlaying)
                    _audioSource.Stop();
            }
            else
            {
                StartFade(0f, _fadeOutDuration, stopOnComplete: true);
            }
        }

        private void StartFade(float targetVolume, float duration, bool stopOnComplete)
        {
            if (_fadeRoutine != null)
                StopCoroutine(_fadeRoutine);

            _fadeRoutine = StartCoroutine(FadeRoutine(Mathf.Clamp01(targetVolume), Mathf.Max(0.01f, duration), stopOnComplete));
        }

        private IEnumerator FadeRoutine(float targetVolume, float duration, bool stopOnComplete)
        {
            var startVolume = _audioSource.volume;
            var elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                _audioSource.volume = Mathf.Lerp(startVolume, targetVolume, t);
                yield return null;
            }

            _audioSource.volume = targetVolume;
            if (stopOnComplete && _audioSource.isPlaying && targetVolume <= 0.0001f)
                _audioSource.Stop();

            _fadeRoutine = null;
        }

        private void EnsureAudioSource()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
        }

        private void ConfigureAudioSource()
        {
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0f;
            _audioSource.ignoreListenerPause = true;
            _audioSource.dopplerLevel = 0f;
            _audioSource.volume = 0f;
        }

        private float GetEffectiveMenuVolume()
        {
            var musicMultiplier = _settingsService != null
                ? Mathf.Clamp01(_settingsService.GetAudioVolume(GameAudioChannel.Music))
                : 1f;
            return Mathf.Clamp01(_menuMusicVolume * musicMultiplier);
        }
    }
}
