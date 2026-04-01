using System;
using MimesisClone.Networking;
using MimesisClone.UI.Views;

namespace MimesisClone.UI.Controllers
{
    public sealed class GameLoadingController : IDisposable
    {
        private readonly IFusionSession _fusionSession;
        private readonly GameLoadingView _view;
        private readonly float _spinSpeed;

        private float _angle;
        private bool _subscribed;

        public GameLoadingController(IFusionSession fusionSession, GameLoadingView view, float spinSpeed = 180f)
        {
            _fusionSession = fusionSession;
            _view = view;
            _spinSpeed = spinSpeed;
            _view.SetTitle("Loading...");
            _view.SetStatus(_fusionSession?.LoadingStatusText ?? string.Empty);
            _view.BindCancel(OnCancelClicked);
            _view.SetCancelVisible(_fusionSession != null && _fusionSession.IsQueueRetrying);
            SetVisible(_fusionSession != null && _fusionSession.IsLoading);
            Subscribe();
        }

        public void Tick(float deltaTime)
        {
            if (!_view.IsVisible)
                return;

            _angle += _spinSpeed * deltaTime;
            _view.SetSpinnerRotation(_angle);
            _view.SetCancelVisible(_fusionSession != null && _fusionSession.IsQueueRetrying);
        }

        public void Dispose() => Unsubscribe();

        private void Subscribe()
        {
            if (_subscribed || _fusionSession == null)
                return;

            _fusionSession.LoadingStateChanged += OnLoadingChanged;
            _fusionSession.LoadingStatusChanged += OnLoadingStatusChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || _fusionSession == null)
                return;

            _fusionSession.LoadingStateChanged -= OnLoadingChanged;
            _fusionSession.LoadingStatusChanged -= OnLoadingStatusChanged;
            _subscribed = false;
        }

        private void OnLoadingChanged(bool isLoading)
        {
            SetVisible(isLoading);
        }

        private void OnLoadingStatusChanged(string status)
        {
            _view.SetStatus(status);
        }

        private void OnCancelClicked()
        {
            _fusionSession?.CancelConnectionRetry();
        }

        private void SetVisible(bool visible)
        {
            if (visible)
                _view.Show();
            else
                _view.Hide();
        }
    }
}
