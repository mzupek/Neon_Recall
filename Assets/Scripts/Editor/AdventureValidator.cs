using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Linq;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Validates Adventure mode scenes: checks components, references, sprites.
    /// Menu: Neon Recall > Validate Adventure
    /// </summary>
    public static class AdventureValidator
    {
        [MenuItem("Neon Recall/Validate Adventure")]
        public static void ValidateAdventure()
        {
            Debug.Log("=== ADVENTURE VALIDATION START ===");
            
            // Get Adventure scenes from Build Settings
            string[] adventureScenes = new string[]
            {
                "Assets/Scenes/Title.unity",
                "Assets/Scenes/Backstory.unity",
                "Assets/Scenes/Adventure_Walk.unity",
                "Assets/Scenes/Transition.unity",
                "Assets/Scenes/Adventure_Puzzle.unity",
                "Assets/Scenes/Results.unity"
            };
            
            int passCount = 0;
            int failCount = 0;
            
            foreach (string scenePath in adventureScenes)
            {
                if (ValidateScene(scenePath))
                {
                    passCount++;
                }
                else
                {
                    failCount++;
                }
            }
            
            Debug.Log($"\n=== VALIDATION COMPLETE: {passCount} PASS, {failCount} FAIL ===");
            
            if (failCount > 0)
            {
                Debug.LogWarning("Some scenes failed validation. Run 'Neon Recall > Build Adventure MVP' to rebuild.");
            }
        }
        
        private static bool ValidateScene(string scenePath)
        {
            if (!System.IO.File.Exists(scenePath))
            {
                Debug.LogError($"[FAIL] {scenePath} - Scene file not found!");
                return false;
            }
            
            // Open scene for inspection
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool passed = true;
            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();
            
            string sceneName = scene.name;
            
            // Validate based on scene type
            switch (sceneName)
            {
                case "Title":
                    ValidateTitleScene(errors, warnings);
                    break;
                case "Backstory":
                    ValidateBackstoryScene(errors, warnings);
                    break;
                case "Adventure_Walk":
                    ValidateWalkScene(errors, warnings);
                    break;
                case "Transition":
                    ValidateTransitionScene(errors, warnings);
                    break;
                case "Adventure_Puzzle":
                    ValidatePuzzleScene(errors, warnings);
                    break;
                case "Results":
                    ValidateResultsScene(errors, warnings);
                    break;
                default:
                    warnings.Add($"Unknown scene type: {sceneName}");
                    break;
            }
            
            // Report results
            if (errors.Count > 0)
            {
                passed = false;
                Debug.LogError($"[FAIL] {sceneName}:");
                foreach (var error in errors)
                {
                    Debug.LogError($"  ✗ {error}");
                }
            }
            
            if (warnings.Count > 0)
            {
                foreach (var warning in warnings)
                {
                    Debug.LogWarning($"  ⚠ {warning}");
                }
            }
            
            if (passed)
            {
                Debug.Log($"[PASS] {sceneName}");
            }
            
            return passed;
        }
        
        private static void ValidateTitleScene(List<string> errors, List<string> warnings)
        {
            // Check for Canvas
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                errors.Add("No Canvas found");
            }
            
            // Check for EventSystem
            UnityEngine.EventSystems.EventSystem eventSystem = Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                errors.Add("No EventSystem found");
            }
            
            // Check for buttons
            var buttons = Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None);
            if (buttons.Length < 2)
            {
                warnings.Add($"Expected at least 2 buttons (Adventure, Classic), found {buttons.Length}");
            }
        }
        
        private static void ValidateBackstoryScene(List<string> errors, List<string> warnings)
        {
            var controller = Object.FindFirstObjectByType<UI.BackstoryController>();
            if (controller == null)
            {
                errors.Add("BackstoryController not found");
                return;
            }
            
            // Check for BackstoryData in Resources
            var data = Resources.Load<UI.BackstoryData>("BackstoryData");
            if (data == null)
            {
                errors.Add("BackstoryData not found in Resources");
            }
        }
        
        private static void ValidateWalkScene(List<string> errors, List<string> warnings)
        {
            var controller = Object.FindFirstObjectByType<Game.Modes.WalkController>();
            if (controller == null)
            {
                errors.Add("WalkController not found");
                return;
            }
            
            // Check for parallax layers
            var parallaxLayers = Object.FindObjectsByType<Game.Modes.ParallaxLayer>(FindObjectsSortMode.None);
            if (parallaxLayers.Length < 3)
            {
                warnings.Add($"Expected at least 3 parallax layers, found {parallaxLayers.Length}");
            }
            
            // Check for rider prefab reference
            SerializedObject so = new SerializedObject(controller);
            var prefabProp = so.FindProperty("_riderPrefab");
            if (prefabProp.objectReferenceValue == null)
            {
                errors.Add("WalkController._riderPrefab not assigned");
            }
            
            // Check for main camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                errors.Add("No main camera found");
            }
        }
        
        private static void ValidateTransitionScene(List<string> errors, List<string> warnings)
        {
            var controller = Object.FindFirstObjectByType<UI.TransitionController>();
            if (controller == null)
            {
                errors.Add("TransitionController not found");
            }
        }
        
        private static void ValidatePuzzleScene(List<string> errors, List<string> warnings)
        {
            // Check for essential puzzle components
            var patternManager = Object.FindFirstObjectByType<Game.Pattern.PatternManager>();
            if (patternManager == null)
            {
                warnings.Add("PatternManager not found (Adventure_Puzzle should be copied from Gameplay)");
            }
            
            // Check for camera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                errors.Add("No main camera found");
            }
        }
        
        private static void ValidateResultsScene(List<string> errors, List<string> warnings)
        {
            var controller = Object.FindFirstObjectByType<UI.ResultsController>();
            if (controller == null)
            {
                errors.Add("ResultsController not found");
            }
        }
    }
}
