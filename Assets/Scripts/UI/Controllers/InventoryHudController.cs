using Fusion;
using MimesisClone.Loot;
using MimesisClone.Networking;
using System.Text;
using UnityEngine;
using CursorLockMode = UnityEngine.CursorLockMode;

namespace MimesisClone.UI.Controllers
{
    public sealed class InventoryHudController
    {
        private readonly IFusionSession _fusionSession;
        private readonly Views.InventoryHudView _view;
        private const float ReturnToMenuDelaySeconds = 10f;

        private NetworkPlayer _localPlayer;
        private NetworkPlayerAudioSystem _localAudioSystem;
        private Camera _localCamera;
        private int _lastKnownHealth = -1;
        private float _damageFlash;
        private float _allDeadReturnAt = -1f;
        private bool _exitRequested;
        private DeathUiMode _deathUiMode = DeathUiMode.Alive;
        private bool _allDeadCursorApplied;
        private bool _audioForcedNonSpatial;
        private bool _forcedInputBlockedByVictory;

        private enum DeathUiMode
        {
            Alive = 0,
            Spectator = 1,
            AllPlayersDead = 2,
            Victory = 3
        }

        public InventoryHudController(IFusionSession fusionSession, Views.InventoryHudView view)
        {
            _fusionSession = fusionSession;
            _view = view;
            _view.BindExitToMenu(ExitToMenu);
        }

        public void LateTick()
        {
            if (_fusionSession?.Runner == null || !_fusionSession.Runner.IsRunning)
                return;

            ResolveLocalPlayer();
            UpdateMatchProgressUi();
            UpdateDeathUiState();
            if (_deathUiMode != DeathUiMode.Alive)
                return;

            UpdateHealth();
            UpdateDamageFlash();
            UpdateInventorySlots();
            UpdateHoverLabel();
        }

        private void ResolveLocalPlayer()
        {
            var previousPlayer = _localPlayer;
            if (_localPlayer != null && _localPlayer.Object != null && _localPlayer.Object.IsValid && _localPlayer.Object.HasInputAuthority)
            {
                if (_localCamera == null)
                    _localPlayer.TryGetLocalCamera(out _localCamera);
                if (_localAudioSystem == null)
                    _localAudioSystem = _localPlayer.GetComponent<NetworkPlayerAudioSystem>();
                return;
            }

            _localPlayer = null;
            _localAudioSystem = null;
            _localCamera = null;

            var localPlayerRef = _fusionSession.Runner.LocalPlayer;
            if (localPlayerRef == PlayerRef.None)
                return;

            var localObject = _fusionSession.Runner.GetPlayerObject(localPlayerRef);
            if (localObject == null)
                return;

            _localPlayer = localObject.GetComponent<NetworkPlayer>();
            _localAudioSystem = _localPlayer != null ? _localPlayer.GetComponent<NetworkPlayerAudioSystem>() : null;
            _localPlayer?.TryGetLocalCamera(out _localCamera);

            if (_localPlayer != previousPlayer)
            {
                _lastKnownHealth = _localPlayer != null ? _localPlayer.CurrentHealth : -1;
                _damageFlash = 0f;
                _view.SetDamageFlash(0f);
                _allDeadReturnAt = -1f;
                _exitRequested = false;
                _deathUiMode = DeathUiMode.Alive;
                _view.SetAliveMode();
                ReleaseAllDeadCursor();
            }
        }

        private void UpdateDeathUiState()
        {
            if (_localPlayer != null && _localPlayer.MatchWon)
            {
                if (_deathUiMode != DeathUiMode.Victory)
                {
                    _deathUiMode = DeathUiMode.Victory;
                    _exitRequested = false;
                    ApplyAllDeadCursor();
                }

                _fusionSession?.SetInputBlocked(true);
                _forcedInputBlockedByVictory = true;
                ForceNonSpatialVoicePlayback();
                var matchSecondsLeft = GetMatchSecondsLeft();
                _view.SetVictoryMode(BuildVictoryStatsText(), matchSecondsLeft);
                if (!_exitRequested && matchSecondsLeft <= 0)
                    ExitToMenu();
                return;
            }

            if (_localPlayer == null || !_localPlayer.IsDead || _localPlayer.CurrentHealth > 0)
            {
                if (_deathUiMode != DeathUiMode.Alive)
                {
                    _deathUiMode = DeathUiMode.Alive;
                    _allDeadReturnAt = -1f;
                    _exitRequested = false;
                    _view.SetAliveMode();
                    ReleaseAllDeadCursor();
                }
                ReleaseVictoryInputBlock();
                return;
            }

            var hasAliveOthers = HasAliveOtherPlayers();
            if (hasAliveOthers)
            {
                if (_deathUiMode != DeathUiMode.Spectator)
                {
                    _deathUiMode = DeathUiMode.Spectator;
                    _allDeadReturnAt = -1f;
                    _exitRequested = false;
                    _view.SetSpectatorMode();
                    ReleaseAllDeadCursor();
                }
                _view.SetSpectatorTarget(ResolveSpectatorTargetNickname());
                ReleaseVictoryInputBlock();
                return;
            }

            if (_deathUiMode != DeathUiMode.AllPlayersDead)
            {
                _deathUiMode = DeathUiMode.AllPlayersDead;
                _allDeadReturnAt = Time.time + ReturnToMenuDelaySeconds;
                _exitRequested = false;
            }

            var secondsLeft = Mathf.CeilToInt(Mathf.Max(0f, _allDeadReturnAt - Time.time));
            _view.SetAllPlayersDeadMode(secondsLeft);
            ApplyAllDeadCursor();
            if (!_exitRequested && Time.time >= _allDeadReturnAt)
                ExitToMenu();
        }

        private void ReleaseVictoryInputBlock()
        {
            if (!_forcedInputBlockedByVictory)
                return;

            _fusionSession?.SetInputBlocked(false);
            _forcedInputBlockedByVictory = false;
        }

        private void UpdateMatchProgressUi()
        {
            if (_localPlayer == null)
            {
                _view.SetTarget(0, 0);
                return;
            }

            _view.SetTarget(_localPlayer.MatchDeliveredValue, _localPlayer.MatchTargetValue);
        }

        private bool HasAliveOtherPlayers()
        {
            var runner = _fusionSession?.Runner;
            if (runner == null)
                return false;

            foreach (var playerRef in runner.ActivePlayers)
            {
                var playerObject = runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    continue;

                var candidate = playerObject.GetComponent<NetworkPlayer>();
                if (candidate == null || candidate == _localPlayer)
                    continue;

                if (!candidate.IsDead && candidate.CurrentHealth > 0)
                    return true;
            }

            return false;
        }

        private void ExitToMenu()
        {
            if (_exitRequested)
                return;

            _exitRequested = true;
            ApplyAllDeadCursor();
            _fusionSession?.Shutdown();
        }

        private int GetMatchSecondsLeft()
        {
            var runner = _fusionSession?.Runner;
            if (runner == null || _localPlayer == null || _localPlayer.MatchExitMenuAt <= 0f)
                return 60;

            return Mathf.CeilToInt(Mathf.Max(0f, _localPlayer.MatchExitMenuAt - runner.SimulationTime));
        }

        private string BuildVictoryStatsText()
        {
            var runner = _fusionSession?.Runner;
            if (runner == null)
                return string.Empty;

            var builder = new StringBuilder(256);
            builder.AppendLine("Player | Money | Items | Kills | Status");

            foreach (var playerRef in runner.ActivePlayers)
            {
                var playerObject = runner.GetPlayerObject(playerRef);
                if (playerObject == null)
                    continue;

                var candidate = playerObject.GetComponent<NetworkPlayer>();
                if (candidate == null || candidate.IsNpc)
                    continue;

                var status = (!candidate.IsDead && candidate.CurrentHealth > 0) ? "Alive" : "Dead";
                var nickname = string.IsNullOrWhiteSpace(candidate.PlayerNickname)
                    ? $"Player {playerRef.PlayerId}"
                    : candidate.PlayerNickname;
                builder
                    .Append(nickname)
                    .Append(" | ")
                    .Append(candidate.DeliveredValue)
                    .Append("$ | ")
                    .Append(candidate.DeliveredItemCount)
                    .Append(" | ")
                    .Append(candidate.KillCount)
                    .Append(" | ")
                    .Append(status)
                    .AppendLine();
            }

            return builder.ToString();
        }

        private string ResolveSpectatorTargetNickname()
        {
            if (_localPlayer == null)
                return string.Empty;

            var nickname = _localPlayer.GetSpectatorTargetNickname();
            if (string.IsNullOrWhiteSpace(nickname))
                return "--";

            return nickname;
        }

        private void ForceNonSpatialVoicePlayback()
        {
            if (_audioForcedNonSpatial)
                return;

            _audioForcedNonSpatial = true;

            var voicePlayers = Object.FindObjectsByType<MimesisClone.Networking.Voice.NpcVoicePlayer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < voicePlayers.Length; i++)
            {
                var source = voicePlayers[i] != null ? voicePlayers[i].GetComponent<AudioSource>() : null;
                if (source != null)
                    source.spatialBlend = 0f;
            }

#if FUSION_WEAVER
            var speakerSources = Object.FindObjectsByType<Photon.Voice.Unity.Speaker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < speakerSources.Length; i++)
            {
                var source = speakerSources[i] != null ? speakerSources[i].GetComponent<AudioSource>() : null;
                if (source != null)
                    source.spatialBlend = 0f;
            }
#endif
        }

        private void ApplyAllDeadCursor()
        {
            if (_allDeadCursorApplied)
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _allDeadCursorApplied = true;
        }

        private void ReleaseAllDeadCursor()
        {
            if (!_allDeadCursorApplied)
                return;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _allDeadCursorApplied = false;
        }

        private void UpdateInventorySlots()
        {
            for (int i = 0; i < 4; i++)
            {
                LootItemData itemData = null;
                if (_localPlayer != null)
                {
                    var itemId = _localPlayer.GetSlotItemId(i);
                    if (itemId > 0)
                        LootItemCatalog.TryGet(itemId, out itemData);
                }

                var isActive = _localPlayer != null && _localPlayer.ActiveSlot == i;
                _view.SetSlot(i, itemData, isActive);
            }
        }

        private void UpdateHealth()
        {
            if (_localPlayer == null)
            {
                _view.SetHealth(0, 100);
                _lastKnownHealth = -1;
                return;
            }

            var currentHealth = _localPlayer.CurrentHealth;
            var maxHealth = Mathf.Max(1, _localPlayer.MaxHealth);
            if (_lastKnownHealth >= 0 && currentHealth < _lastKnownHealth)
            {
                var damageTaken = _lastKnownHealth - currentHealth;
                var normalizedDamage = Mathf.Clamp01((float)damageTaken / maxHealth);
                var flashBoost = Mathf.Lerp(0.28f, 0.9f, normalizedDamage);
                _damageFlash = Mathf.Clamp01(Mathf.Max(_damageFlash * 0.85f, _damageFlash + flashBoost));
                _localAudioSystem?.PlayDamageFeedback(damageTaken, maxHealth, true);
            }

            _lastKnownHealth = currentHealth;
            _view.SetHealth(_localPlayer.CurrentHealth, _localPlayer.MaxHealth);
        }

        private void UpdateDamageFlash()
        {
            _damageFlash = Mathf.Max(0f, _damageFlash - Time.deltaTime * 1.75f);
            _view.SetDamageFlash(_damageFlash);
        }

        private void UpdateHoverLabel()
        {
            if (_localPlayer == null || _localCamera == null)
            {
                _view.SetHover(null);
                return;
            }

            if (!_localPlayer.TryGetLookedAtLoot(out var loot) || loot == null || loot.ItemId <= 0 || !LootItemCatalog.TryGet(loot.ItemId, out var data))
            {
                _view.SetHover(null);
                return;
            }

            _view.SetHover(data);
        }
    }
}
