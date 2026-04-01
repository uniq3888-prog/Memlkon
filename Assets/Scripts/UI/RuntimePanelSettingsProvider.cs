using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MimesisClone.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public class RuntimePanelSettingsProvider : MonoBehaviour
    {
        [SerializeField]
        private Vector2Int _referenceResolution = new Vector2Int(1920, 1080);

        private void Awake()
        {
            var uiDocument = GetComponent<UIDocument>();
            if (uiDocument.panelSettings != null)
                return;

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = _referenceResolution;
            settings.match = 0.5f;

            if (settings.themeStyleSheet == null)
            {
                settings.themeStyleSheet = LoadTheme();
            }

            uiDocument.panelSettings = settings;
        }

        private static ThemeStyleSheet LoadTheme()
        {
#if UNITY_EDITOR
            var resourcesTheme = Resources.Load<ThemeStyleSheet>("UnityDefaultRuntimeTheme");
            if (resourcesTheme != null)
                return resourcesTheme;

            var guids = AssetDatabase.FindAssets("t:ThemeStyleSheet");
            if (guids != null && guids.Length > 0)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[0]);
                var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(path);
                if (theme != null)
                    return theme;
            }
#else
            var resourcesTheme = Resources.Load<ThemeStyleSheet>("UnityDefaultRuntimeTheme");
            if (resourcesTheme != null)
                return resourcesTheme;
#endif
            return ScriptableObject.CreateInstance<ThemeStyleSheet>();
        }
    }
}
