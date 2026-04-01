using BehaviourInject;
using MimesisClone.Loot;
using MimesisClone.Networking;
using MimesisClone.UI;
using UnityEngine;

namespace MimesisClone.Contexts
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MimesisBehaviorTracker))]
    [RequireComponent(typeof(MimesisNpcDirector))]
    [RequireComponent(typeof(LootDeliverySystem))]
    public class GameContextRoot : MonoBehaviour
    {
        public const string ContextName = "game";

        [SerializeField]
        private GameUiBootstrap _gameUiBootstrap;

        [SerializeField]
        private RuntimePanelSettingsProvider _panelSettingsProvider;

        [SerializeField]
        private MimesisBehaviorTracker _mimesisBehaviorTracker;

        [SerializeField]
        private MimesisNpcDirector _mimesisNpcDirector;

        [SerializeField]
        private LootDeliverySystem _lootDeliverySystem;

        private Context _context;
        private bool _ownsContext;

        private void Awake()
        {
            if (Context.Exists(ContextName))
            {
                Destroy(gameObject);
                return;
            }

            _context = Context.Create(ContextName)
                    .SetParentContext(ApplicationContext.ContextName);
            _ownsContext = true;

            if (_mimesisBehaviorTracker == null)
                _mimesisBehaviorTracker = GetComponent<MimesisBehaviorTracker>() ?? gameObject.AddComponent<MimesisBehaviorTracker>();
            if (_mimesisNpcDirector == null)
                _mimesisNpcDirector = GetComponent<MimesisNpcDirector>() ?? gameObject.AddComponent<MimesisNpcDirector>();
            if (_lootDeliverySystem == null)
                _lootDeliverySystem = GetComponent<LootDeliverySystem>() ?? gameObject.AddComponent<LootDeliverySystem>();

            if (_gameUiBootstrap != null)
                _context.RegisterDependency(_gameUiBootstrap);
            if (_panelSettingsProvider != null)
                _context.RegisterDependency(_panelSettingsProvider);
            if (_mimesisBehaviorTracker != null)
                _context.RegisterDependency(_mimesisBehaviorTracker);
            if (_mimesisNpcDirector != null)
                _context.RegisterDependency(_mimesisNpcDirector);
            if (_lootDeliverySystem != null)
                _context.RegisterDependency(_lootDeliverySystem);
        }

        private void OnDestroy()
        {
            if (_ownsContext && _context != null)
                _context.Destroy();
        }
    }
}
