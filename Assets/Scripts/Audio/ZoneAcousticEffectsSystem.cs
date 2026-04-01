using UnityEngine;

namespace MimesisClone.Audio
{
    [DisallowMultipleComponent]
    public sealed class ZoneAcousticEffectsSystem : MonoBehaviour
    {
        [Header("Listener")]
        [SerializeField]
        private Transform _listener;

        [Header("Reverb Zone")]
        [SerializeField]
        private AmbientZoneType _reverbZone = AmbientZoneType.FactoryExterior;

        [SerializeField]
        [Range(1f, 50f)]
        private float _reverbBlendSpeed = 10f;

        [SerializeField]
        [Range(-10000f, 2000f)]
        private float _wetLevelInZone = -2600f;

        private AudioReverbFilter _reverbFilter;
        private float _targetWetLevel = -10000f;

        public Transform Listener => _listener;

        public void SetListener(Transform listener)
        {
            _listener = listener;
            ResolveReverbFilter();
        }

        public void SetZone(AmbientZoneType zone)
        {
            _targetWetLevel = zone == _reverbZone ? _wetLevelInZone : -10000f;
            ResolveReverbFilter();
        }

        private void Update()
        {
            if (_reverbFilter == null && !ResolveReverbFilter())
                return;

            var current = _reverbFilter.reverbLevel;
            var next = Mathf.MoveTowards(current, _targetWetLevel, Time.deltaTime * _reverbBlendSpeed * 1000f);
            _reverbFilter.reverbLevel = next;
            _reverbFilter.enabled = next > -9999f;
        }

        private bool ResolveReverbFilter()
        {
            if (_listener == null)
                return false;

            AudioListener audioListener = _listener.GetComponent<AudioListener>();
            if (audioListener == null)
                audioListener = _listener.GetComponentInChildren<AudioListener>(true);

            if (audioListener == null)
                return false;

            _reverbFilter = audioListener.GetComponent<AudioReverbFilter>();
            if (_reverbFilter == null)
                _reverbFilter = audioListener.gameObject.AddComponent<AudioReverbFilter>();

            ConfigureReverbFilter(_reverbFilter);
            return true;
        }

        private static void ConfigureReverbFilter(AudioReverbFilter filter)
        {
            filter.reverbPreset = AudioReverbPreset.User;
            filter.dryLevel = 0f;
            filter.room = -2000f;
            filter.roomHF = -2500f;
            filter.roomLF = 0f;
            filter.decayTime = 1.25f;
            filter.decayHFRatio = 0.55f;
            filter.reflectionsLevel = -1800f;
            filter.reflectionsDelay = 0.012f;
            filter.reverbDelay = 0.028f;
            filter.hfReference = 5200f;
            filter.lfReference = 250f;
            filter.diffusion = 92f;
            filter.density = 100f;
        }
    }
}
