using MimesisClone.UI.Views;
using UnityEngine;

namespace MimesisClone.UI.Controllers
{
    public sealed class PreloaderUiController
    {
        private readonly PreloaderView _view;
        private readonly float _spinSpeed;

        private float _angle;

        public PreloaderUiController(PreloaderView view, float spinSpeed = 180f)
        {
            _view = view;
            _spinSpeed = spinSpeed;
            _view.SetStatus("Loading...");
        }

        public void Tick(float deltaTime)
        {
            _angle += _spinSpeed * deltaTime;
            _view.SetSpinnerRotation(_angle);
        }
    }
}
