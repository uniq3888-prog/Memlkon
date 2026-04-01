using System;
using BehaviourInject;
using MimesisClone.Services;
using MimesisClone.UI.Views;

namespace MimesisClone.UI.Controllers
{
    public class JoinRoomController
    {
        [Inject]
        public IRoomConnector RoomConnector;

        private readonly ScreenManager _screenManager;
        private readonly JoinRoomView _view;
        private readonly UiAudioSystem _uiAudio;

        public JoinRoomController(ScreenManager screenManager, JoinRoomView view, UiAudioSystem uiAudio = null)
        {
            _screenManager = screenManager;
            _view = view;
            _uiAudio = uiAudio;
        }

        public void Bind()
        {
            _view.BindJoin(OnJoinRequested);
            _view.BindBack(OnBack);
        }

        private void OnJoinRequested(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                _uiAudio?.PlayError();
                return;
            }

            RoomConnector?.JoinRoom(code);
        }

        private void OnBack()
        {
            _screenManager.Show(MenuScreenView.ScreenId);
        }
    }
}
