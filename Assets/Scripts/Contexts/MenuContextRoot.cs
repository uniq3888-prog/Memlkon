using BehaviourInject;
using MimesisClone.UI;
using UnityEngine;

namespace MimesisClone.Contexts
{
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public class MenuContextRoot : MonoBehaviour
    {
        public const string ContextName = "menu";

        [SerializeField]
        private MenuUiBootstrap _menuUiBootstrap;

        [SerializeField]
        private RuntimePanelSettingsProvider _panelSettingsProvider;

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

            if (_menuUiBootstrap != null)
                _context.RegisterDependency(_menuUiBootstrap);
            if (_panelSettingsProvider != null)
                _context.RegisterDependency(_panelSettingsProvider);
        }

        private void OnDestroy()
        {
            if (_ownsContext && _context != null)
                _context.Destroy();
        }
    }
}
