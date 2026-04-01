using System.IO;
using MimesisClone.Loot;
using UnityEditor;
using UnityEngine;

namespace MimesisClone.Editor
{
    [CustomEditor(typeof(LootItemData))]
    public class LootItemDataEditor : UnityEditor.Editor
    {
        private const int IconSize = 256;
        private const string IconFolder = "Assets/Resources/Loot/Icons";
        private const float MinDistanceFactor = 1.1f;
        private const float MaxDistanceFactor = 5f;
        private const float MinFov = 15f;
        private const float MaxFov = 60f;
        private const string PreviewYawProp = "_iconPreviewYaw";
        private const string PreviewPitchProp = "_iconPreviewPitch";
        private const string PreviewDistanceProp = "_iconPreviewDistance";
        private const string PreviewFovProp = "_iconPreviewFov";
        private const string MaxWorldSizeProp = "_maxWorldSize";
        private Rect _previewRect;

        public override void OnInspectorGUI()
        {
            EnsurePreviewProperties();
            DrawDefaultInspector();

            EditorGUILayout.Space();
            DrawPreviewControls();
            DrawPreview();

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Recalculate Size", GUILayout.Height(28f)))
                    RecalculateSizeForTarget();

                if (GUILayout.Button("Render Icon", GUILayout.Height(28f)))
                    RenderIconForTarget();
            }
        }

        private void RecalculateSizeForTarget()
        {
            var item = (LootItemData)target;
            if (item == null)
                return;

            var prefab = FindLootPrefab(item.name);
            if (prefab == null)
            {
                Debug.LogError($"[LootItemDataEditor] Prefab not found for '{item.name}'. Expected 'Assets/Resources/Network/Loot/{item.name}.prefab' or 'Assets/Resources/Network/{item.name}.prefab'.");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (instance == null)
                return;

            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var bounds = CalculateBounds(instance);
                var maxSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.01f);
                serializedObject.Update();
                var prop = serializedObject.FindProperty(MaxWorldSizeProp);
                if (prop != null)
                {
                    prop.floatValue = maxSize;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(item);
                    AssetDatabase.SaveAssets();
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private void RenderIconForTarget()
        {
            var item = (LootItemData)target;
            if (item == null)
                return;

            var prefab = FindLootPrefab(item.name);
            if (prefab == null)
            {
                Debug.LogError($"[LootItemDataEditor] Prefab not found for '{item.name}'. Expected 'Assets/Resources/Network/Loot/{item.name}.prefab' or 'Assets/Resources/Network/{item.name}.prefab'.");
                return;
            }

            EnsureFolder("Assets/Resources");
            EnsureFolder("Assets/Resources/Loot");
            EnsureFolder(IconFolder);

            var pngPath = $"{IconFolder}/{item.name}.png";
            RenderPrefabToPng(prefab, pngPath, IconSize, GetPreviewYaw(), GetPreviewPitch(), GetPreviewDistance(), GetPreviewFov());
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
            if (sprite == null)
            {
                Debug.LogError($"[LootItemDataEditor] Failed to import sprite at '{pngPath}'.");
                return;
            }

            var so = new SerializedObject(item);
            so.FindProperty("_hudSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static GameObject FindLootPrefab(string itemName)
        {
            var primaryPath = $"Assets/Resources/Network/Loot/{itemName}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(primaryPath);
            if (prefab != null)
                return prefab;

            var fallbackPath = $"Assets/Resources/Network/{itemName}.prefab";
            return AssetDatabase.LoadAssetAtPath<GameObject>(fallbackPath);
        }

        private void DrawPreviewControls()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Icon Preview", EditorStyles.boldLabel);
                SetPreviewYaw(EditorGUILayout.Slider("Yaw", GetPreviewYaw(), -180f, 180f));
                SetPreviewPitch(EditorGUILayout.Slider("Pitch", GetPreviewPitch(), -80f, 80f));
                SetPreviewDistance(EditorGUILayout.Slider("Distance", GetPreviewDistance(), MinDistanceFactor, MaxDistanceFactor));
                SetPreviewFov(EditorGUILayout.Slider("FOV", GetPreviewFov(), MinFov, MaxFov));

                if (GUILayout.Button("Reset View"))
                {
                    SetPreviewYaw(-35f);
                    SetPreviewPitch(18f);
                    SetPreviewDistance(2.3f);
                    SetPreviewFov(30f);
                }
            }
        }

        private void DrawPreview()
        {
            var item = (LootItemData)target;
            var prefab = item != null ? FindLootPrefab(item.name) : null;

            _previewRect = GUILayoutUtility.GetRect(1f, 220f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(_previewRect, new Color(0.12f, 0.12f, 0.12f, 1f));

            if (prefab == null)
            {
                GUI.Label(_previewRect, "Prefab not found for this LootItemData name.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            HandlePreviewInput(_previewRect);

            var previewTexture = RenderPrefabPreview(prefab, Mathf.RoundToInt(_previewRect.width), Mathf.RoundToInt(_previewRect.height), GetPreviewYaw(), GetPreviewPitch(), GetPreviewDistance(), GetPreviewFov());
            if (previewTexture != null)
            {
                GUI.DrawTexture(_previewRect, previewTexture, ScaleMode.StretchToFill, true);
                Object.DestroyImmediate(previewTexture);
            }

            if (Event.current.type == EventType.Repaint)
                Repaint();
        }

        private void HandlePreviewInput(Rect rect)
        {
            var e = Event.current;
            if (!rect.Contains(e.mousePosition))
                return;

            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                SetPreviewYaw(GetPreviewYaw() + e.delta.x * 0.5f);
                SetPreviewPitch(Mathf.Clamp(GetPreviewPitch() - e.delta.y * 0.4f, -80f, 80f));
                e.Use();
            }

            if (e.type == EventType.ScrollWheel)
            {
                SetPreviewDistance(Mathf.Clamp(GetPreviewDistance() + e.delta.y * 0.05f, MinDistanceFactor, MaxDistanceFactor));
                e.Use();
            }
        }

        private void EnsurePreviewProperties()
        {
            if (serializedObject.FindProperty(PreviewYawProp) == null)
            {
                serializedObject.Update();
                return;
            }
        }

        private float GetPreviewYaw() => GetFloatProperty(PreviewYawProp, -35f);
        private float GetPreviewPitch() => GetFloatProperty(PreviewPitchProp, 18f);
        private float GetPreviewDistance() => GetFloatProperty(PreviewDistanceProp, 2.3f);
        private float GetPreviewFov() => GetFloatProperty(PreviewFovProp, 30f);

        private void SetPreviewYaw(float value) => SetFloatProperty(PreviewYawProp, value);
        private void SetPreviewPitch(float value) => SetFloatProperty(PreviewPitchProp, value);
        private void SetPreviewDistance(float value) => SetFloatProperty(PreviewDistanceProp, value);
        private void SetPreviewFov(float value) => SetFloatProperty(PreviewFovProp, value);

        private float GetFloatProperty(string propertyName, float fallback)
        {
            serializedObject.Update();
            var prop = serializedObject.FindProperty(propertyName);
            return prop != null ? prop.floatValue : fallback;
        }

        private void SetFloatProperty(string propertyName, float value)
        {
            serializedObject.Update();
            var prop = serializedObject.FindProperty(propertyName);
            if (prop == null)
                return;

            prop.floatValue = value;
            serializedObject.ApplyModifiedProperties();
        }

        private static Texture2D RenderPrefabPreview(GameObject prefab, int width, int height, float yaw, float pitch, float distanceFactor, float fov)
        {
            width = Mathf.Max(width, 32);
            height = Mathf.Max(height, 32);

            var preview = new PreviewRenderUtility();
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0.08f, 0.08f, 0.08f, 1f);
            preview.camera.nearClipPlane = 0.01f;
            preview.camera.farClipPlane = 100f;
            preview.camera.fieldOfView = fov;
            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35f, 35f, 0f);
            preview.lights[1].intensity = 0.9f;
            preview.lights[1].transform.rotation = Quaternion.Euler(340f, 218f, 177f);
            preview.ambientColor = new Color(0.55f, 0.55f, 0.55f, 1f);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                preview.AddSingleGO(instance);
                var bounds = CalculateBounds(instance);
                var objectSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.1f);
                var distance = objectSize * Mathf.Max(distanceFactor, MinDistanceFactor);
                var dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
                var cameraPos = bounds.center - dir * distance;

                preview.camera.transform.position = cameraPos;
                preview.camera.transform.LookAt(bounds.center);

                preview.BeginStaticPreview(new Rect(0, 0, width, height));
                preview.camera.Render();
                var rendered = preview.EndStaticPreview();
                var texture = new Texture2D(rendered.width, rendered.height, TextureFormat.RGBA32, false);
                texture.SetPixels(rendered.GetPixels());
                texture.Apply(false, false);
                return texture;
            }
            finally
            {
                Object.DestroyImmediate(instance);
                preview.Cleanup();
            }
        }

        private static void RenderPrefabToPng(GameObject prefab, string outputPath, int size, float yaw, float pitch, float distanceFactor, float fov)
        {
            var preview = new PreviewRenderUtility();
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            // Chroma background, converted to transparent in post.
            var chroma = new Color(0f, 1f, 0f, 1f);
            preview.camera.backgroundColor = chroma;
            preview.camera.nearClipPlane = 0.01f;
            preview.camera.farClipPlane = 100f;
            preview.camera.fieldOfView = fov;
            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(35f, 35f, 0f);
            preview.lights[1].intensity = 0.9f;
            preview.lights[1].transform.rotation = Quaternion.Euler(340f, 218f, 177f);
            preview.ambientColor = new Color(0.55f, 0.55f, 0.55f, 1f);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;

            try
            {
                preview.AddSingleGO(instance);
                var bounds = CalculateBounds(instance);
                var objectSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.1f);
                var distance = objectSize * Mathf.Max(distanceFactor, MinDistanceFactor);
                var direction = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
                var cameraPos = bounds.center - direction * distance;

                preview.camera.transform.position = cameraPos;
                preview.camera.transform.LookAt(bounds.center);

                preview.BeginStaticPreview(new Rect(0, 0, size, size));
                preview.camera.Render();
                var rendered = preview.EndStaticPreview();

                var texture = new Texture2D(rendered.width, rendered.height, TextureFormat.RGBA32, false);
                texture.SetPixels(rendered.GetPixels());
                var pixels = texture.GetPixels32();
                var keyR = (byte)0;
                var keyG = (byte)255;
                var keyB = (byte)0;
                const int threshold = 8;

                for (int i = 0; i < pixels.Length; i++)
                {
                    var c = pixels[i];
                    var dr = Mathf.Abs(c.r - keyR);
                    var dg = Mathf.Abs(c.g - keyG);
                    var db = Mathf.Abs(c.b - keyB);
                    if (dr <= threshold && dg <= threshold && db <= threshold)
                    {
                        c.a = 0;
                    }
                    else
                    {
                        c.a = 255;
                    }

                    pixels[i] = c;
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, false);
                var png = texture.EncodeToPNG();
                File.WriteAllBytes(outputPath, png);

                Object.DestroyImmediate(texture);
            }
            finally
            {
                Object.DestroyImmediate(instance);
                preview.Cleanup();
            }
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(root.transform.position, Vector3.one);

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return bounds;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            var name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(name))
                return;

            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
