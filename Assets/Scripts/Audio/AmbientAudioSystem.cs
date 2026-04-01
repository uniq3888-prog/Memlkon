using System.Collections.Generic;
using MimesisClone.Services;
using UnityEngine;

namespace MimesisClone.Audio
{
    [DisallowMultipleComponent]
    public sealed class AmbientAudioSystem : MonoBehaviour
    {
        private IGameSettingsService _settingsService;

        [Header("Listener")]
        [SerializeField]
        private Transform _listener;

        [Header("Loop Clips")]
        [SerializeField]
        private AudioClip _streetLoop;

        [SerializeField]
        private AudioClip _factoryExteriorLoop;

        [SerializeField]
        private AudioClip _factoryInteriorLoop;

        [SerializeField]
        private AudioClip _factoryVentLoop;

        [Header("Loop Volumes")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _streetBaseVolume = 0.22f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _factoryExteriorBaseVolume = 0.25f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _factoryInteriorBaseVolume = 0.32f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _factoryVentBaseVolume = 0.17f;

        [SerializeField]
        [Min(0.1f)]
        private float _crossfadeSpeed = 0.8f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _ambientGlobalMultiplier = 0.237f;

        [Header("One-shot Clips")]
        [SerializeField]
        private AudioClip[] _streetOneShots;

        [SerializeField]
        private AudioClip[] _factoryExteriorOneShots;

        [SerializeField]
        private AudioClip[] _factoryInteriorOneShots;

        [Header("One-shot Settings")]
        [SerializeField]
        [Min(0.5f)]
        private float _oneShotIntervalMin = 8f;

        [SerializeField]
        [Min(0.5f)]
        private float _oneShotIntervalMax = 18f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _oneShotVolumeMin = 0.2f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _oneShotVolumeMax = 0.45f;

        [SerializeField]
        [Min(0f)]
        private float _oneShotSpawnRadius = 12f;

        [SerializeField]
        [Range(0.5f, 1.5f)]
        private float _oneShotPitchMin = 0.95f;

        [SerializeField]
        [Range(0.5f, 1.5f)]
        private float _oneShotPitchMax = 1.07f;

        [SerializeField]
        [Min(0f)]
        private float _oneShotCooldown = 2f;

        [Header("Runtime")]
        [SerializeField]
        private AmbientZoneType _startZone = AmbientZoneType.Street;

        private AmbientZoneType _currentZone;
        private float _nextOneShotAt;
        private readonly Dictionary<AudioClip, float> _clipCooldowns = new();

        private AudioSource _streetSource;
        private AudioSource _factoryExteriorSource;
        private AudioSource _factoryInteriorSource;
        private AudioSource _factoryVentSource;

        public Transform Listener => _listener;

        private void Awake()
        {
            _currentZone = _startZone;
            EnsureLoopSource(ref _streetSource, "StreetLoopSource", _streetLoop);
            EnsureLoopSource(ref _factoryExteriorSource, "FactoryExteriorLoopSource", _factoryExteriorLoop);
            EnsureLoopSource(ref _factoryInteriorSource, "FactoryInteriorLoopSource", _factoryInteriorLoop);
            EnsureLoopSource(ref _factoryVentSource, "FactoryVentLoopSource", _factoryVentLoop);

            PlayLoopIfAvailable(_streetSource);
            PlayLoopIfAvailable(_factoryExteriorSource);
            PlayLoopIfAvailable(_factoryInteriorSource);
            PlayLoopIfAvailable(_factoryVentSource);

            ApplyVolumesInstant(_currentZone);
            ScheduleNextOneShot();
        }

        private void Update()
        {
            TickLoopCrossfade(Time.deltaTime);
            TickOneShots();
        }

        public void SetListener(Transform listener)
        {
            _listener = listener;
        }

        public void SetZone(AmbientZoneType zone)
        {
            _currentZone = zone;
        }

        public void Initialize(IGameSettingsService settingsService)
        {
            _settingsService = settingsService;
        }

        private void TickLoopCrossfade(float deltaTime)
        {
            var t = Mathf.Max(0.01f, _crossfadeSpeed) * deltaTime;
            var ambientMultiplier = GetAmbientVolumeMultiplier();

            var targetStreet = _currentZone == AmbientZoneType.Street ? _streetBaseVolume : 0f;
            var targetFactoryExterior = _currentZone switch
            {
                AmbientZoneType.FactoryExterior => _factoryExteriorBaseVolume,
                AmbientZoneType.FactoryInterior => _factoryExteriorBaseVolume * 0.2f,
                _ => 0f
            };
            var targetFactoryInterior = _currentZone == AmbientZoneType.FactoryInterior ? _factoryInteriorBaseVolume : 0f;
            var targetVent = _currentZone == AmbientZoneType.FactoryInterior ? _factoryVentBaseVolume : 0f;

            FadeTo(_streetSource, targetStreet * ambientMultiplier, t);
            FadeTo(_factoryExteriorSource, targetFactoryExterior * ambientMultiplier, t);
            FadeTo(_factoryInteriorSource, targetFactoryInterior * ambientMultiplier, t);
            FadeTo(_factoryVentSource, targetVent * ambientMultiplier, t);
        }

        private void TickOneShots()
        {
            var ambientMultiplier = GetAmbientVolumeMultiplier();
            if (ambientMultiplier <= 0.0001f)
            {
                ScheduleNextOneShot();
                return;
            }

            if (Time.time < _nextOneShotAt)
                return;

            var clip = PickOneShotClipForZone(_currentZone);
            if (clip == null)
            {
                ScheduleNextOneShot();
                return;
            }

            if (_clipCooldowns.TryGetValue(clip, out var readyAt) && Time.time < readyAt)
            {
                ScheduleNextOneShot();
                return;
            }

            var position = ResolveOneShotPosition();
            var volume = Random.Range(_oneShotVolumeMin, _oneShotVolumeMax) * ambientMultiplier;
            var pitch = Random.Range(_oneShotPitchMin, _oneShotPitchMax);
            PlaySpatialOneShot(clip, position, volume, pitch);

            _clipCooldowns[clip] = Time.time + _oneShotCooldown;
            ScheduleNextOneShot();
        }

        private AudioClip PickOneShotClipForZone(AmbientZoneType zone)
        {
            AudioClip[] pool = zone switch
            {
                AmbientZoneType.FactoryExterior => _factoryExteriorOneShots,
                AmbientZoneType.FactoryInterior => _factoryInteriorOneShots,
                _ => _streetOneShots
            };

            if (pool == null || pool.Length == 0)
                return null;

            var filtered = new List<AudioClip>(pool.Length);
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                    filtered.Add(pool[i]);
            }

            if (filtered.Count == 0)
                return null;

            return filtered[Random.Range(0, filtered.Count)];
        }

        private Vector3 ResolveOneShotPosition()
        {
            var origin = _listener != null ? _listener.position : transform.position;
            var offset2D = Random.insideUnitCircle * _oneShotSpawnRadius;
            return origin + new Vector3(offset2D.x, Random.Range(-0.5f, 1.5f), offset2D.y);
        }

        private void PlaySpatialOneShot(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            if (clip == null)
                return;

            var go = new GameObject("AmbientOneShot");
            go.transform.position = position;
            go.transform.SetParent(transform, true);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = 20f;
            source.dopplerLevel = 0f;
            source.bypassListenerEffects = true;
            source.Play();
            Destroy(go, clip.length / Mathf.Max(0.01f, Mathf.Abs(pitch)) + 0.1f);
        }

        private void EnsureLoopSource(ref AudioSource source, string childName, AudioClip clip)
        {
            var child = transform.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(transform, false);
            }

            source = child.GetComponent<AudioSource>();
            if (source == null)
                source = child.gameObject.AddComponent<AudioSource>();

            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.ignoreListenerPause = true;
            source.bypassListenerEffects = true;
            source.dopplerLevel = 0f;
        }

        private static void PlayLoopIfAvailable(AudioSource source)
        {
            if (source == null || source.clip == null || source.isPlaying)
                return;

            source.Play();
        }

        private static void FadeTo(AudioSource source, float targetVolume, float step)
        {
            if (source == null)
                return;

            source.volume = Mathf.MoveTowards(source.volume, Mathf.Clamp01(targetVolume), step);
        }

        private float GetAmbientVolumeMultiplier()
        {
            var channel = _settingsService != null
                ? Mathf.Clamp01(_settingsService.GetAudioVolume(GameAudioChannel.Ambient))
                : 1f;
            return channel * Mathf.Clamp01(_ambientGlobalMultiplier);
        }

        private void ApplyVolumesInstant(AmbientZoneType zone)
        {
            if (_streetSource != null)
                _streetSource.volume = zone == AmbientZoneType.Street ? _streetBaseVolume : 0f;

            if (_factoryExteriorSource != null)
                _factoryExteriorSource.volume = zone == AmbientZoneType.FactoryExterior ? _factoryExteriorBaseVolume : (zone == AmbientZoneType.FactoryInterior ? _factoryExteriorBaseVolume * 0.2f : 0f);

            if (_factoryInteriorSource != null)
                _factoryInteriorSource.volume = zone == AmbientZoneType.FactoryInterior ? _factoryInteriorBaseVolume : 0f;

            if (_factoryVentSource != null)
                _factoryVentSource.volume = zone == AmbientZoneType.FactoryInterior ? _factoryVentBaseVolume : 0f;
        }

        private void ScheduleNextOneShot()
        {
            var min = Mathf.Max(0.5f, _oneShotIntervalMin);
            var max = Mathf.Max(min, _oneShotIntervalMax);
            _nextOneShotAt = Time.time + Random.Range(min, max);
        }

        private void OnDrawGizmosSelected()
        {
            var center = _listener != null ? _listener.position : transform.position;
            Gizmos.color = new Color(0.95f, 0.55f, 0.2f, 0.45f);
            Gizmos.DrawWireSphere(center, _oneShotSpawnRadius);
        }
    }
}
