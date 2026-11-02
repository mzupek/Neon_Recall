using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NeonRecall.Editor;

[InitializeOnLoad]
public static class RebuildTitleOnly
{
    static RebuildTitleOnly()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            
            Debug.Log("[RebuildTitle] Rebuilding Title scene with PlaythroughTest...");
            
            // Call the private method via reflection
            var buildAdventureMVPType = typeof(BuildAdventureMVP);
            var buildTitleMethod = buildAdventureMVPType.GetMethod("BuildTitleScene", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            
            if (buildTitleMethod != null)
            {
                buildTitleMethod.Invoke(null, null);
                Debug.Log("[RebuildTitle] ✓ Title scene rebuilt successfully");
            }
            else
            {
                Debug.LogError("[RebuildTitle] Could not find BuildTitleScene method");
            }
            
            // Delete this script after running
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/RebuildTitleOnly.cs");
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/RebuildTitleOnly.cs.meta");
        };
    }
}
