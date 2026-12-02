using System.Linq;
using NeonRecall.Shell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Creates Assets/Scenes/Adventure_WorldMap.unity (camera only; WorldMapDirector attaches at runtime) and lists it
    /// in Build Settings right after Adventure_World1. Safe to re-run. Batchmode:
    /// -executeMethod NeonRecall.Editor.WorldMapSceneSetup.CreateOrUpdate
    /// </summary>
    public static class WorldMapSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/" + ShellScenes.WorldMap + ".unity";

        [MenuItem("Neon Recall/Setup/Create World Map Scene")]
        public static void CreateOrUpdate()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = new GameObject("Main Camera");
                cam.tag = "MainCamera";
                var c = cam.AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
                c.orthographic = true;
                cam.AddComponent<AudioListener>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
                Debug.Log($"[WorldMapSceneSetup] Created {ScenePath}");
            }

            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.All(s => s.path != ScenePath))
            {
                var after = scenes.FindIndex(s => s.path.EndsWith("/" + ShellScenes.World1 + ".unity"));
                scenes.Insert(after >= 0 ? after + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                AssetDatabase.SaveAssets();
                Debug.Log($"[WorldMapSceneSetup] Added {ScenePath} ({AssetDatabase.AssetPathToGUID(ScenePath)}) to Build Settings");
            }

            Debug.Log($"[WorldMapSceneSetup] Build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)))}");
        }
    }
}
