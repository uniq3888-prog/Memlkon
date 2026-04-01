using UnityEngine;

namespace MimesisClone.Services
{
    public interface ISceneLoader
    {
        Coroutine LoadMenu();
        Coroutine LoadGame();
        Coroutine LoadMap(string mapSceneName);
        Coroutine UnloadCurrentMap();
        Coroutine SwitchMap(string mapSceneName);
    }
}
