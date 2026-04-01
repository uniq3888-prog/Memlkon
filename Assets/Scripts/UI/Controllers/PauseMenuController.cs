using MimesisClone.Networking;
using MimesisClone.Services;
using MimesisClone.UI;
using MimesisClone.UI.Views;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MimesisClone.UI.Controllers
{
    public sealed class PauseMenuController
    {
        private readonly IRoomConnector _roomConnector;
        private readonly IFusionSession _fusionSession;
        private readonly ScreenManager _screenManager;
        private readonly PauseMenuView _view;
        private readonly UiAudioSystem _uiAudio;
        private readonly System.Action _openSettingsAction;

        private bool _isVisible;
        private string _currentRoomCode;
        public bool IsVisible => _isVisible;

        public PauseMenuController(
            IRoomConnector roomConnector,
            IFusionSession fusionSession,
            ScreenManager screenManager,
            PauseMenuView view,
            UiAudioSystem uiAudio = null,
            System.Action openSettingsAction = null)
        {
            _roomConnector = roomConnector;
            _fusionSession = fusionSession;
            _screenManager = screenManager;
            _view = view;
            _uiAudio = uiAudio;
            _openSettingsAction = openSettingsAction;
            _view.BindResume(Hide);
            _view.BindCopyCode(CopyRoomCodeToClipboard);
            _view.BindSettings(OpenSettings);
            _view.BindExitToMenu(ExitToMenu);
            Hide();
        }

        public void Tick()
        {
            if (!IsPauseAllowed())
            {
                if (_isVisible)
                    Hide();
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_isVisible)
                    Hide();
                else
                    Show();
            }
        }

        private void Show()
        {
            _isVisible = true;
            _screenManager?.Show(PauseMenuView.ScreenId);
            _uiAudio?.PlayPauseOpen();

            if (_fusionSession != null && _fusionSession.IsHost)
            {
                _currentRoomCode = _roomConnector?.GetCurrentRoomCode();
                _view.SetRoomCode(_currentRoomCode);
            }
            else
            {
                _currentRoomCode = string.Empty;
                _view.SetRoomCode(string.Empty);
            }

            _fusionSession?.SetInputBlocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Hide()
        {
            _isVisible = false;
            if (_screenManager != null)
                _screenManager.HideCurrent();
            else
                _view.Hide();

            _fusionSession?.SetInputBlocked(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OpenSettings()
        {
            _openSettingsAction?.Invoke();
        }

        private void ExitToMenu()
        {
            _isVisible = false;
            if (_screenManager != null)
                _screenManager.HideCurrent();
            else
                _view.Hide();

            _fusionSession?.SetInputBlocked(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _fusionSession?.Shutdown();
        }

        private void CopyRoomCodeToClipboard()
        {
            if (string.IsNullOrWhiteSpace(_currentRoomCode))
                return;

            GUIUtility.systemCopyBuffer = _currentRoomCode;
        }

        private bool IsPauseAllowed()
        {
            if (_fusionSession?.Runner == null || !_fusionSession.Runner.IsRunning)
                return true;

            var localRef = _fusionSession.Runner.LocalPlayer;
            if (localRef == PlayerRef.None)
                return true;

            var localObject = _fusionSession.Runner.GetPlayerObject(localRef);
            if (localObject == null)
                return true;

            var localPlayer = localObject.GetComponent<NetworkPlayer>();
            if (localPlayer == null)
                return true;

            if (localPlayer.MatchWon)
                return false;

            return !localPlayer.IsDead || localPlayer.CurrentHealth > 0;
        }
    }
}
