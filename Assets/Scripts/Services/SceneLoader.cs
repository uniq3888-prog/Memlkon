using System;
using System.Collections;
using UnityEngine.SceneManagement;

namespace MimesisClone.Services
{
    public class SceneLoader : ISceneLoader
    {
        private readonly ICoroutineRunner _runner;
        private readonly string _menuSceneName;
        private readonly string _gameSceneName;

        private string _currentMapName;

        public SceneLoader(ICoroutineRunner runner, string menuSceneName, string gameSceneName)
        {
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));
            _menuSceneName = menuSceneName ?? throw new ArgumentNullException(nameof(menuSceneName));
            _gameSceneName = gameSceneName ?? throw new ArgumentNullException(nameof(gameSceneName));
        }

        public UnityEngine.Coroutine LoadMenu()
        {
            return _runner.Run(LoadMenuRoutine());
        }

        public UnityEngine.Coroutine LoadGame()
        {
            return _runner.Run(LoadGameRoutine());
        }

        public UnityEngine.Coroutine LoadMap(string mapSceneName)
        {
            if (string.IsNullOrWhiteSpace(mapSceneName))
                throw new ArgumentException("Map scene name is empty.", nameof(mapSceneName));

            return _runner.Run(LoadMapRoutine(mapSceneName));
        }

        public UnityEngine.Coroutine UnloadCurrentMap()
        {
            return _runner.Run(UnloadCurrentMapRoutine());
        }

        public UnityEngine.Coroutine SwitchMap(string mapSceneName)
        {
            if (string.IsNullOrWhiteSpace(mapSceneName))
                throw new ArgumentException("Map scene name is empty.", nameof(mapSceneName));

            return _runner.Run(SwitchMapRoutine(mapSceneName));
        }

        private IEnumerator LoadMenuRoutine()
        {
            yield return UnloadCurrentMapRoutine();
            var op = SceneManager.LoadSceneAsync(_menuSceneName, LoadSceneMode.Single);
            if (op != null)
                yield return op;
        }

        private IEnumerator LoadGameRoutine()
        {
            yield return UnloadCurrentMapRoutine();
            var op = SceneManager.LoadSceneAsync(_gameSceneName, LoadSceneMode.Single);
            if (op != null)
                yield return op;
        }

        private IEnumerator LoadMapRoutine(string mapSceneName)
        {
            if (_currentMapName == mapSceneName && SceneManager.GetSceneByName(mapSceneName).isLoaded)
                yield break;

            if (!string.IsNullOrEmpty(_currentMapName))
                yield return UnloadCurrentMapRoutine();

            var op = SceneManager.LoadSceneAsync(mapSceneName, LoadSceneMode.Additive);
            if (op != null)
                yield return op;

            _currentMapName = mapSceneName;
        }

        private IEnumerator UnloadCurrentMapRoutine()
        {
            if (string.IsNullOrEmpty(_currentMapName))
                yield break;

            var scene = SceneManager.GetSceneByName(_currentMapName);
            if (scene.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(scene);
                if (op != null)
                    yield return op;
            }

            _currentMapName = null;
        }

        private IEnumerator SwitchMapRoutine(string mapSceneName)
        {
            yield return UnloadCurrentMapRoutine();
            yield return LoadMapRoutine(mapSceneName);
        }
    }
}
