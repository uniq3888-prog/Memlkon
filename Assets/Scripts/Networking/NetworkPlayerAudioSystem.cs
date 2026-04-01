using MimesisClone.Audio;
using UnityEngine;

namespace MimesisClone.Networking
{
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerAudioSystem : MonoBehaviour
    {
        [Header("Audio Source")]
        [SerializeField]
        private AudioSource _worldSource;

        [SerializeField]
        private AudioSource _uiSource;

        [SerializeField]
        private AudioSource _flashlightHumSource;

        [Header("Footsteps")]
        [SerializeField]
        [Range(0f, 1f)]
        private float _footstepVolume = 0.38f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _meleeVolume = 0.72f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _inventoryVolume = 0.62f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _flashlightToggleVolume = 0.5f;

        [SerializeField]
        [Range(0f, 1f)]
        private float _damageVolume = 0.78f;

        private void Awake()
        {
            EnsureSources();
        }

        public void PlayFootstep(Vector3 position)
        {
            var stepClip = ResolveFootstepClip(position, out _, out _);
            PlayWorld(stepClip, _footstepVolume);
        }

        public void PlayMeleeSwing()
        {
            PlayWorld(GameSfxClipLibrary.Get("melee_swing"), _meleeVolume);
        }

        public void PlayMeleeImpactBody()
        {
            PlayWorld(GameSfxClipLibrary.Get("melee_impact_body"), _meleeVolume);
        }

        public void PlayMeleeImpactWall(Collider collider)
        {
            var clip = IsMetalSurface(collider)
                ? GameSfxClipLibrary.Get("melee_impact_metal")
                : GameSfxClipLibrary.Get("melee_impact_wall");
            PlayWorld(clip, _meleeVolume);
        }

        public void PlayMeleeImpactSurface(bool isMetal)
        {
            var clip = isMetal
                ? GameSfxClipLibrary.Get("melee_impact_metal")
                : GameSfxClipLibrary.Get("melee_impact_wall");
            PlayWorld(clip, _meleeVolume);
        }

        public void PlayInventoryPickup()
        {
            PlayUi(GameSfxClipLibrary.Get("inventory_pickup"), _inventoryVolume);
        }

        public void PlayInventoryDrop()
        {
            PlayWorld(GameSfxClipLibrary.Get("inventory_drop"), _inventoryVolume);
        }

        public void PlayFakeLootDestroyed()
        {
            PlayWorld(GameSfxClipLibrary.Get("loot_fake_destroy"), _inventoryVolume * 0.9f);
        }

        public void PlayInventoryEquip()
        {
            PlayUi(GameSfxClipLibrary.Get("inventory_equip"), _inventoryVolume);
        }

        public void PlayInventorySlotSwitch()
        {
            PlayUi(GameSfxClipLibrary.Get("inventory_slot_switch"), _inventoryVolume * 0.9f);
        }

        public void PlayFlashlightToggle(bool enabled)
        {
            PlayWorld(GameSfxClipLibrary.Get(enabled ? "flashlight_on" : "flashlight_off"), _flashlightToggleVolume);
            UpdateFlashlightHum(enabled);
        }

        public void PlayDamageFeedback(int damage, int maxHealth, bool localAuthority)
        {
            if (!localAuthority)
                return;

            PlayUi(GameSfxClipLibrary.Get("damage_hit"), _damageVolume);

            var normalized = maxHealth > 0 ? Mathf.Clamp01((float)damage / maxHealth) : 0f;
            if (normalized < 0.35f)
                return;

            PlayUi(GameSfxClipLibrary.Get("damage_muffle"), _damageVolume * 0.9f);
            StartCoroutine(MuffleCoroutine(Mathf.Lerp(0.12f, 0.22f, normalized), Mathf.Lerp(0.65f, 0.42f, normalized)));
        }

        private System.Collections.IEnumerator MuffleCoroutine(float duration, float targetVolume)
        {
            var initial = AudioListener.volume;
            AudioListener.volume = Mathf.Min(initial, targetVolume);
            yield return new WaitForSeconds(duration);
            AudioListener.volume = initial;
        }

        private void UpdateFlashlightHum(bool enabled)
        {
            if (_flashlightHumSource == null)
                return;

            var humClip = GameSfxClipLibrary.Get("flashlight_hum");
            if (humClip != null && _flashlightHumSource.clip != humClip)
                _flashlightHumSource.clip = humClip;

            if (!enabled)
            {
                if (_flashlightHumSource.isPlaying)
                    _flashlightHumSource.Stop();
                return;
            }

            if (_flashlightHumSource.clip == null || _flashlightHumSource.isPlaying)
                return;

            _flashlightHumSource.Play();
        }

        private AudioClip ResolveFootstepClip(Vector3 position, out string surfaceName, out string hitColliderName)
        {
            surfaceName = "Concrete";
            hitColliderName = "<none>";
            var rayOrigin = position + Vector3.up * 0.25f;
            if (Physics.Raycast(rayOrigin, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                hitColliderName = hit.collider != null ? hit.collider.name : "<null>";
                if (IsGrassSurface(hit.collider))
                {
                    surfaceName = "Grass";
                    return GameSfxClipLibrary.Get("footstep_grass");
                }
            }

            return GameSfxClipLibrary.Get("footstep_concrete");
        }

        private static bool IsGrassSurface(Collider collider)
        {
            if (collider == null)
                return false;

            if (collider.CompareTag("Grass"))
                return true;

            var name = collider.gameObject.name;
            return name.IndexOf("grass", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsMetalSurface(Collider collider)
        {
            if (collider == null)
                return false;

            var materialName = collider.sharedMaterial != null ? collider.sharedMaterial.name : string.Empty;
            if (!string.IsNullOrEmpty(materialName) && materialName.IndexOf("metal", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            var objectName = collider.gameObject.name;
            return objectName.IndexOf("metal", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void EnsureSources()
        {
            if (_worldSource == null)
                _worldSource = EnsureAudioSource("WorldSfxSource", true);
            ConfigureWorldSource(_worldSource);

            if (_uiSource == null)
                _uiSource = EnsureAudioSource("UiSfxSource", false);
            ConfigureUiSource(_uiSource);

            if (_flashlightHumSource == null)
                _flashlightHumSource = EnsureAudioSource("FlashlightHumSource", true);
            ConfigureFlashlightHumSource(_flashlightHumSource);
        }

        private AudioSource EnsureAudioSource(string childName, bool spatial)
        {
            var child = transform.Find(childName);
            if (child == null)
            {
                var childObject = new GameObject(childName);
                child = childObject.transform;
                child.SetParent(transform, false);
            }

            var source = child.GetComponent<AudioSource>();
            if (source == null)
                source = child.gameObject.AddComponent<AudioSource>();

            source.spatialBlend = spatial ? 1f : 0f;
            return source;
        }

        private static void ConfigureWorldSource(AudioSource source)
        {
            if (source == null)
                return;

            source.playOnAwake = false;
            source.loop = false;
            source.minDistance = 1f;
            source.maxDistance = 14f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
        }

        private static void ConfigureUiSource(AudioSource source)
        {
            if (source == null)
                return;

            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.dopplerLevel = 0f;
        }

        private static void ConfigureFlashlightHumSource(AudioSource source)
        {
            if (source == null)
                return;

            source.playOnAwake = false;
            source.loop = true;
            source.minDistance = 0.6f;
            source.maxDistance = 8f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = 0.25f;
            source.dopplerLevel = 0f;
        }

        private void PlayWorld(AudioClip clip, float volume)
        {
            if (clip == null || _worldSource == null)
                return;

            _worldSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void PlayUi(AudioClip clip, float volume)
        {
            if (clip == null || _uiSource == null)
                return;

            _uiSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
