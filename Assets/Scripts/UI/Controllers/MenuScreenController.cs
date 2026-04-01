using BehaviourInject;
using MimesisClone.Services;
using MimesisClone.UI.Views;
using UnityEngine;

namespace MimesisClone.UI.Controllers
{
    public class MenuScreenController
    {
        [Inject]
        public IRoomConnector RoomConnector;

        [Inject]
        public IPlayerProfileService PlayerProfileService;

        private readonly ScreenManager _screenManager;
        private readonly MenuScreenView _view;

        public MenuScreenController(ScreenManager screenManager, MenuScreenView view)
        {
            _screenManager = screenManager;
            _view = view;
        }

        public void Bind()
        {
            _view.BindStart(OnStartGame);
            _view.BindJoin(OnJoin);
            _view.BindSettings(OnSettings);
            _view.BindExit(OnExit);
            _view.BindNicknameEdit(OnEditNickname);
            _view.BindNicknameSave(OnSaveNickname);
            _view.BindNicknameCancel(OnCancelNicknameEdit);
            _view.SetNicknameText(PlayerProfileService?.Nickname ?? "Player");
            _view.SetNicknameEditorVisible(false);
        }

        private void OnStartGame()
        {
            RoomConnector?.HostRoom();
        }

        private void OnJoin()
        {
            _screenManager.Show(JoinRoomView.ScreenId);
        }

        private void OnSettings()
        {
            _screenManager.Show(SettingsScreenView.ScreenId);
        }

        private void OnExit()
        {
            Application.Quit();
        }

        private void OnEditNickname()
        {
            _view.SetNicknameEditorVisible(true, PlayerProfileService?.Nickname ?? "Player");
        }

        private void OnSaveNickname(string rawNickname)
        {
            var nickname = PlayerProfileService != null ? PlayerProfileService.SetNickname(rawNickname) : "Player";
            _view.SetNicknameText(nickname);
            _view.SetNicknameEditorVisible(false);
        }

        private void OnCancelNicknameEdit()
        {
            _view.SetNicknameEditorVisible(false);
        }
    }
}
