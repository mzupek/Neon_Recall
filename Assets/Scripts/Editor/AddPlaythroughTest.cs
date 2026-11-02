using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class AddPlaythroughTest
{
    static AddPlaythroughTest()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            
            Debug.Log("[AddPlaythroughTest] Opening Title scene...");
            var titleScene = EditorSceneManager.OpenScene("Assets/Scenes/Title.unity", OpenSceneMode.Single);
            
            // Check if AutoPlaythroughTest already exists
            var existing = GameObject.Find("PlaythroughTest");
            if (existing == null)
            {
                Debug.Log("[AddPlaythroughTest] Adding AutoPlaythroughTest component...");
                var go = new GameObject("PlaythroughTest");
                go.AddComponent<AutoPlaythroughTest>();
                
                EditorSceneManager.SaveScene(titleScene);
                Debug.Log("[AddPlaythroughTest] ✓ Added AutoPlaythroughTest to Title scene");
            }
            else
            {
                Debug.Log("[AddPlaythroughTest] AutoPlaythroughTest already exists");
            }
            
            // Delete this script after running once
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/AddPlaythroughTest.cs");
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/AddPlaythroughTest.cs.meta");
        };
    }
}
