using System.Collections;
using BehaviourInject;
using MimesisClone.Services;
using UnityEngine;

namespace MimesisClone.Preloader
{
    [DefaultExecutionOrder(-900)]
    public class PreloaderBootstrap : MonoBehaviour
    {
        [Inject]
        public ISceneLoader SceneLoader;

        private void Start()
        {
            StartCoroutine(LoadMenuRoutine());
        }

        private IEnumerator LoadMenuRoutine()
        {
            if (SceneLoader == null)
            {
                Debug.LogError("[PreloaderBootstrap] SceneLoader not injected.");
                yield break;
            }

            yield return SceneLoader.LoadMenu();
        }
    }
}
