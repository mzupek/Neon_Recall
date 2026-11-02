using UnityEditor;
using UnityEngine;
using NeonRecall.Editor;

[InitializeOnLoad]
public static class RunBuildAdventure
{
    static RunBuildAdventure()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            
            Debug.Log("[RunBuildAdventure] Starting Adventure MVP scene build...");
            BuildAdventureMVP.BuildAll();
            Debug.Log("[RunBuildAdventure] Build complete!");
            
            // Delete this script after running once
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/RunBuildAdventure.cs");
            AssetDatabase.DeleteAsset("Assets/Scripts/Editor/RunBuildAdventure.cs.meta");
        };
    }
}
