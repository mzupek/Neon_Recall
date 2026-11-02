using UnityEditor;
using UnityEngine;
using NeonRecall.Editor;

public static class InvokeBuild
{
    [MenuItem("Neon Recall/INVOKE Build Adventure MVP NOW")]
    public static void Invoke()
    {
        Debug.Log("=== STARTING ADVENTURE MVP BUILD ===");
        BuildAdventureMVP.BuildAll();
        Debug.Log("=== ADVENTURE MVP BUILD COMPLETE ===");
    }
}
