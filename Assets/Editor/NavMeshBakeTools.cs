using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MimesisClone.EditorTools
{
    public static class NavMeshBakeTools
    {
        [MenuItem("Tools/Mimesis/Bake Current Scene NavMesh")]
        private static void BakeCurrentSceneNavMesh()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[NavMeshBakeTools] Active scene is not loaded.");
                return;
            }

            var surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (surfaces == null || surfaces.Length == 0)
            {
                Debug.LogWarning("[NavMeshBakeTools] No NavMeshSurface found in active scene.");
                return;
            }

            for (int i = 0; i < surfaces.Length; i++)
            {
                if (surfaces[i] == null)
                    continue;

                surfaces[i].BuildNavMesh();
                EditorUtility.SetDirty(surfaces[i]);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[NavMeshBakeTools] NavMesh baked and scene saved: {scene.path}");
        }
    }
}
