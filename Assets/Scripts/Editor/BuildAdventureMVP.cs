using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Automated builder for multi-scene Adventure MVP.
    /// Creates all scenes from scratch with ZERO manual Inspector work.
    /// Uses robust asset loading via AssetDatabase search.
    /// Menu: Neon Recall > Build Adventure MVP
    /// </summary>
    public static class BuildAdventureMVP
    {
        private const string SCENES_PATH = "Assets/Scenes";
        
        [MenuItem("Neon Recall/Build Adventure MVP")]
        public static void BuildAll()
        {
            Debug.Log("[BuildAdventureMVP] Starting automated scene construction...");
            
            // Ensure scenes folder exists
            if (!Directory.Exists(SCENES_PATH))
            {
                Directory.CreateDirectory(SCENES_PATH);
            }
            
            // Build each scene
            BuildTitleScene();
            BuildBackstoryScene();
            BuildWalkScene();
            BuildTransitionScene();
            BuildPuzzleScene();
            BuildResultsScene();
            
            // Update Build Settings
            UpdateBuildSettings();
            
            Debug.Log("[BuildAdventureMVP] ✓ All scenes created and added to Build Settings!");
            EditorUtility.DisplayDialog("Adventure MVP", "All scenes built successfully!\n\nReady to play from Title scene.", "OK");
        }
        
        private static void BuildTitleScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Title scene...");
            
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupCamera();
            
            // Canvas
            var canvas = CreateCanvas("TitleCanvas");
            CreateEventSystem();
            
            // Background image
            var bg = CreateImage(canvas.transform, "Background", new Vector2(0, 0), new Vector2(1920, 1080));
            var bgImage = bg.GetComponent<Image>();
            bgImage.color = new Color(0.05f, 0.05f, 0.15f); // Dark blue-black
            
            // Title text
            var title = CreateText(canvas.transform, "TitleText", new Vector2(0, 200), "NEON RECALL", 80);
            title.color = Color.cyan;
            
            // Start button
            var startBtn = CreateButton(canvas.transform, "StartButton", new Vector2(0, -50), new Vector2(300, 80), "ADVENTURE");
            startBtn.onClick.AddListener(() => Game.Modes.GameFlowManager.Instance.StartNewGame());
            
            // Classic button
            var classicBtn = CreateButton(canvas.transform, "ClassicButton", new Vector2(0, -150), new Vector2(300, 80), "CLASSIC");
            classicBtn.onClick.AddListener(() => Game.Modes.GameFlowManager.Instance.LoadClassicMode());
            
            // Add AutoPlaythroughTest for automated testing
            var testGo = new GameObject("PlaythroughTest");
            testGo.AddComponent<AutoPlaythroughTest>();
            
            EditorSceneManager.SaveScene(scene, $"{SCENES_PATH}/Title.unity");
            Debug.Log("  ✓ Title scene saved");
        }
        
        private static void BuildBackstoryScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Backstory scene...");
            
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupCamera();
            
            var canvas = CreateCanvas("BackstoryCanvas");
            CreateEventSystem();
            
            // Background
            var bg = CreateImage(canvas.transform, "Background", Vector2.zero, new Vector2(1920, 1080));
            bg.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.15f);
            
            // Text display
            var textDisplay = CreateText(canvas.transform, "TextDisplay", new Vector2(0, 100), "", 32);
            textDisplay.alignment = TextAnchor.MiddleCenter;
            var textRect = textDisplay.GetComponent<RectTransform>();
            textRect.sizeDelta = new Vector2(1400, 600);
            
            // Continue button
            var continueBtn = CreateButton(canvas.transform, "ContinueButton", new Vector2(0, -300), new Vector2(250, 70), "CONTINUE");
            
            // Skip button
            var skipBtn = CreateButton(canvas.transform, "SkipButton", new Vector2(400, -300), new Vector2(200, 70), "SKIP");
            
            // Controller
            var controller = new GameObject("BackstoryController");
            var backstoryController = controller.AddComponent<UI.BackstoryController>();
            
            // Wire references via SerializedObject
            SerializedObject so = new SerializedObject(backstoryController);
            so.FindProperty("_textDisplay").objectReferenceValue = textDisplay;
            so.FindProperty("_continueButton").objectReferenceValue = continueBtn;
            so.FindProperty("_skipButton").objectReferenceValue = skipBtn;
            so.ApplyModifiedProperties();
            
            // Create BackstoryData asset if needed
            string dataPath = "Assets/Resources/BackstoryData.asset";
            if (!File.Exists(dataPath))
            {
                var data = ScriptableObject.CreateInstance<UI.BackstoryData>();
                if (!Directory.Exists("Assets/Resources"))
                {
                    Directory.CreateDirectory("Assets/Resources");
                }
                AssetDatabase.CreateAsset(data, dataPath);
                AssetDatabase.SaveAssets();
            }
            
            EditorSceneManager.SaveScene(scene, $"{SCENES_PATH}/Backstory.unity");
            Debug.Log("  ✓ Backstory scene saved");
        }
        
        private static void BuildWalkScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Adventure_Walk scene...");
            
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            
            // Camera setup
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographic = true;
                mainCam.orthographicSize = 5f;
                mainCam.backgroundColor = Color.black;
            }
            
            // Create parallax layers with explicit sorting order
            // Far to near: sky(0) < city(10) < ground(20) < rider(30) < foreground(40)
            CreateParallaxLayer("bg_far_sky", -3f, 0.1f, 0);
            CreateParallaxLayer("bg_mid_city", -2f, 0.3f, 10);
            CreateParallaxLayer("bg_near_ground", -1f, 0.6f, 20);
            CreateParallaxLayer("bg_foreground", 1f, 0.9f, 40); // z=1 to be in front of rider
            
            // Create rider prefab and copy to Resources for runtime fallback
            var riderPrefab = CreateHoverRiderPrefab();
            
            // Walk controller
            var controllerObj = new GameObject("WalkController");
            var controller = controllerObj.AddComponent<Game.Modes.WalkController>();
            
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("_riderPrefab").objectReferenceValue = riderPrefab;
            so.FindProperty("_rideSpeed").floatValue = 2f;
            so.FindProperty("_groundY").floatValue = -2f;
            so.FindProperty("_checkpointDistance").floatValue = 10f;
            so.ApplyModifiedProperties();
            
            // CRITICAL: Mark dirty and save to persist the reference
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, $"{SCENES_PATH}/Adventure_Walk.unity");
            
            // Force asset database refresh
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            
            Debug.Log("  ✓ Adventure_Walk scene saved with _riderPrefab assigned");
            
            // Verify the assignment was saved
            var verifyScene = EditorSceneManager.OpenScene($"{SCENES_PATH}/Adventure_Walk.unity", OpenSceneMode.Single);
            var verifyController = Object.FindFirstObjectByType<Game.Modes.WalkController>();
            if (verifyController != null)
            {
                SerializedObject verifySo = new SerializedObject(verifyController);
                var verifyPrefab = verifySo.FindProperty("_riderPrefab").objectReferenceValue;
                if (verifyPrefab != null)
                {
                    Debug.Log($"  ✓ Verified: _riderPrefab is assigned to {verifyPrefab.name}");
                }
                else
                {
                    Debug.LogError("  ✗ VERIFICATION FAILED: _riderPrefab is still null after save!");
                }
            }
        }
        
        private static GameObject CreateHoverRiderPrefab()
        {
            // Create rider parent
            var riderObj = new GameObject("HoverRider");
            
            // Main sprite renderer for rider
            var spriteObj = new GameObject("RiderSprite");
            spriteObj.transform.SetParent(riderObj.transform);
            spriteObj.transform.localPosition = Vector3.zero;
            
            var sr = spriteObj.AddComponent<SpriteRenderer>();
            var riderSprite = FindAssetByName<Sprite>("hero_ride");
            if (riderSprite == null)
            {
                Debug.LogError("  ! hero_ride sprite not found!");
                return null;
            }
            sr.sprite = riderSprite;
            sr.sortingOrder = 30; // Above ground (20), below foreground (40)
            
            // Add HoverRide script
            var hoverRide = spriteObj.AddComponent<Game.Modes.HoverRide>();
            
            // Create cyan glow underneath
            var glowObj = new GameObject("Glow");
            glowObj.transform.SetParent(riderObj.transform);
            glowObj.transform.localPosition = new Vector3(0, -0.5f, 0);
            glowObj.transform.localScale = new Vector3(1.5f, 0.5f, 1f);
            
            var glowSr = glowObj.AddComponent<SpriteRenderer>();
            // Create a simple circular sprite texture
            var glowTexture = CreateGlowTexture();
            var glowSprite = Sprite.Create(glowTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            glowSr.sprite = glowSprite;
            glowSr.color = new Color(0, 1, 1, 0.4f); // Cyan with alpha
            glowSr.sortingOrder = 5;
            
            // Set blend mode to additive (using material)
            var additiveMat = new Material(Shader.Find("Sprites/Default"));
            additiveMat.SetInt("_BlendOp", (int)UnityEngine.Rendering.BlendOp.Add);
            additiveMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            additiveMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            glowSr.material = additiveMat;
            
            // Add trail renderer
            var trail = spriteObj.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.startWidth = 0.3f;
            trail.endWidth = 0.05f;
            trail.material = additiveMat;
            trail.startColor = new Color(0, 1, 1, 0.6f);
            trail.endColor = new Color(0, 0.5f, 1, 0);
            trail.enabled = false;
            
            // Wire up references in HoverRide
            SerializedObject hoverSo = new SerializedObject(hoverRide);
            hoverSo.FindProperty("_glowObject").objectReferenceValue = glowObj;
            hoverSo.FindProperty("_trail").objectReferenceValue = trail;
            hoverSo.ApplyModifiedProperties();
            
            // Save as prefab in both locations (Prefabs and Resources)
            string prefabPath = "Assets/Prefabs/Hero/HoverRider.prefab";
            string resourcesPath = "Assets/Resources/Adventure/HoverRider.prefab";
            
            if (!Directory.Exists("Assets/Prefabs/Hero"))
            {
                Directory.CreateDirectory("Assets/Prefabs/Hero");
            }
            
            if (!Directory.Exists("Assets/Resources/Adventure"))
            {
                Directory.CreateDirectory("Assets/Resources/Adventure");
                AssetDatabase.Refresh();
            }
            
            // Save main prefab
            var prefab = PrefabUtility.SaveAsPrefabAsset(riderObj, prefabPath);
            
            // Copy to Resources for runtime fallback
            AssetDatabase.CopyAsset(prefabPath, resourcesPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            
            Object.DestroyImmediate(riderObj);
            
            Debug.Log($"  ✓ Created HoverRider prefab at {prefabPath}");
            Debug.Log($"  ✓ Copied to Resources at {resourcesPath}");
            return prefab;
        }
        
        private static Texture2D CreateGlowTexture()
        {
            int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[size * size];
            
            Vector2 center = new Vector2(size / 2f, size / 2f);
            float radius = size / 2f;
            
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float alpha = 1f - Mathf.Clamp01(dist / radius);
                    alpha = Mathf.Pow(alpha, 2f); // Smooth falloff
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            }
            
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
        
        private static void CreateParallaxLayer(string spriteName, float z, float scrollSpeed, int sortingOrder)
        {
            var go = new GameObject($"Parallax_{spriteName}");
            go.transform.position = new Vector3(0, 0, z);
            
            // Find sprite asset robustly
            Sprite sprite = FindAssetByName<Sprite>(spriteName);
            if (sprite == null)
            {
                Debug.LogWarning($"  ! Sprite not found: {spriteName}");
                return;
            }
            
            // Create multiple tiles to cover wide aspect ratios
            int tileCount = 3;
            float spriteWidth = sprite.bounds.size.x;
            
            for (int i = 0; i < tileCount; i++)
            {
                var tileObj = new GameObject($"Tile_{i}");
                tileObj.transform.SetParent(go.transform);
                tileObj.transform.localPosition = new Vector3(i * spriteWidth, 0, 0);
                
                var sr = tileObj.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = sortingOrder;
            }
            
            // Add ParallaxLayer component with settings
            var parallax = go.AddComponent<Game.Modes.ParallaxLayer>();
            SerializedObject so = new SerializedObject(parallax);
            so.FindProperty("_scrollSpeed").floatValue = scrollSpeed;
            so.FindProperty("_sortingOrder").intValue = sortingOrder;
            so.ApplyModifiedProperties();
            
            Debug.Log($"  ✓ Parallax layer: {spriteName} (z={z}, scroll={scrollSpeed}, order={sortingOrder}, tiles={tileCount})");
        }
        
        /// <summary>
        /// Find asset by name using AssetDatabase search.
        /// More robust than hardcoded paths.
        /// </summary>
        private static T FindAssetByName<T>(string assetName) where T : UnityEngine.Object
        {
            string typeName = typeof(T).Name;
            string filter = $"{assetName} t:{typeName}";
            string[] guids = AssetDatabase.FindAssets(filter);
            
            if (guids.Length == 0)
            {
                // Try without type filter
                guids = AssetDatabase.FindAssets(assetName);
            }
            
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null && asset.name == assetName)
                {
                    return asset;
                }
            }
            
            return null;
        }
        
        private static void BuildTransitionScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Transition scene...");
            
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupCamera();
            
            var canvas = CreateCanvas("TransitionCanvas");
            CreateEventSystem();
            var canvasGroup = canvas.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            
            // Background
            var bg = CreateImage(canvas.transform, "Background", Vector2.zero, new Vector2(1920, 1080));
            bg.GetComponent<Image>().color = Color.black;
            
            // Encounter name
            var encounterName = CreateText(canvas.transform, "EncounterName", new Vector2(0, 100), "SECURITY GATE", 72);
            encounterName.color = Color.red;
            
            // Subtitle
            var subtitle = CreateText(canvas.transform, "Subtitle", new Vector2(0, 0), "BREACH THE LOCK", 36);
            subtitle.color = Color.cyan;
            
            // Controller
            var controller = new GameObject("TransitionController");
            var transitionController = controller.AddComponent<UI.TransitionController>();
            
            SerializedObject so = new SerializedObject(transitionController);
            so.FindProperty("_encounterNameText").objectReferenceValue = encounterName;
            so.FindProperty("_encounterSubtitleText").objectReferenceValue = subtitle;
            so.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
            so.FindProperty("_displayDuration").floatValue = 2f;
            so.ApplyModifiedProperties();
            
            // Mark dirty and save properly
            EditorUtility.SetDirty(transitionController);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, $"{SCENES_PATH}/Transition.unity");
            AssetDatabase.SaveAssets();
            
            Debug.Log("  ✓ Transition scene saved with refs assigned");
        }
        
        private static void BuildPuzzleScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Adventure_Puzzle scene by copying Gameplay...");
            
            // Copy Gameplay.unity to Adventure_Puzzle.unity
            string gameplayPath = $"{SCENES_PATH}/Gameplay.unity";
            string puzzlePath = $"{SCENES_PATH}/Adventure_Puzzle.unity";
            
            AssetDatabase.CopyAsset(gameplayPath, puzzlePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            
            // Open the copied scene and add Adventure-specific components
            var scene = EditorSceneManager.OpenScene(puzzlePath, OpenSceneMode.Single);
            
            // Add Adventure HUD Canvas
            var canvas = CreateCanvas("AdventureHUD");
            CreateEventSystem();
            
            // HP Bar (top-left)
            var hpBar = CreateText(canvas.transform, "PlayerHP", new Vector2(-700, 450), "HP: 100/100", 28);
            hpBar.alignment = TextAnchor.UpperLeft;
            
            // Energy Bar (top-right)
            var energyBar = CreateText(canvas.transform, "PlayerEnergy", new Vector2(700, 450), "ENERGY: 100", 28);
            energyBar.alignment = TextAnchor.UpperRight;
            
            // Ability buttons container (bottom-center)
            var abilitiesContainer = new GameObject("AbilitiesContainer");
            abilitiesContainer.transform.SetParent(canvas.transform);
            var abilitiesRect = abilitiesContainer.AddComponent<RectTransform>();
            abilitiesRect.anchoredPosition = new Vector2(0, -400);
            abilitiesRect.sizeDelta = new Vector2(800, 100);
            
            EditorSceneManager.SaveScene(scene);
            Debug.Log("  ✓ Adventure_Puzzle scene created from Gameplay with Adventure HUD");
        }
        
        private static void BuildResultsScene()
        {
            Debug.Log("[BuildAdventureMVP] Building Results scene...");
            
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupCamera();
            
            var canvas = CreateCanvas("ResultsCanvas");
            CreateEventSystem();
            
            // Background
            var bg = CreateImage(canvas.transform, "Background", Vector2.zero, new Vector2(1920, 1080));
            bg.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.15f);
            
            // Title
            var title = CreateText(canvas.transform, "Title", new Vector2(0, 300), "VICTORY", 72);
            title.color = Color.cyan;
            
            // Score
            var score = CreateText(canvas.transform, "Score", new Vector2(0, 150), "SCORE: 0", 48);
            
            // HP
            var hp = CreateText(canvas.transform, "HP", new Vector2(0, 50), "HP: 100 / 100", 36);
            
            // Retry button
            var retryBtn = CreateButton(canvas.transform, "RetryButton", new Vector2(-150, -200), new Vector2(250, 80), "RETRY");
            
            // Title button
            var titleBtn = CreateButton(canvas.transform, "TitleButton", new Vector2(150, -200), new Vector2(250, 80), "TITLE");
            
            // Controller
            var controller = new GameObject("ResultsController");
            var resultsController = controller.AddComponent<UI.ResultsController>();
            
            SerializedObject so = new SerializedObject(resultsController);
            so.FindProperty("_titleText").objectReferenceValue = title;
            so.FindProperty("_scoreText").objectReferenceValue = score;
            so.FindProperty("_hpText").objectReferenceValue = hp;
            so.FindProperty("_retryButton").objectReferenceValue = retryBtn;
            so.FindProperty("_titleButton").objectReferenceValue = titleBtn;
            so.ApplyModifiedProperties();
            
            EditorSceneManager.SaveScene(scene, $"{SCENES_PATH}/Results.unity");
            Debug.Log("  ✓ Results scene saved");
        }
        
        private static void UpdateBuildSettings()
        {
            Debug.Log("[BuildAdventureMVP] Updating Build Settings...");
            
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            
            // Adventure scenes in order
            string[] adventureScenes = new string[]
            {
                $"{SCENES_PATH}/Title.unity",
                $"{SCENES_PATH}/Backstory.unity",
                $"{SCENES_PATH}/Adventure_Walk.unity",
                $"{SCENES_PATH}/Transition.unity",
                $"{SCENES_PATH}/Adventure_Puzzle.unity",
                $"{SCENES_PATH}/Results.unity",
                $"{SCENES_PATH}/Gameplay.unity" // Keep Classic at end
            };
            
            foreach (string scenePath in adventureScenes)
            {
                if (File.Exists(scenePath))
                {
                    scenes.Add(new EditorBuildSettingsScene(scenePath, true));
                }
            }
            
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"  ✓ Added {scenes.Count} scenes to Build Settings");
        }
        
        // Helper methods
        
        private static GameObject CreateCanvas(string name)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            go.AddComponent<CanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            
            return go;
        }
        
        private static void CreateEventSystem()
        {
            // Check if EventSystem already exists
            if (GameObject.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null)
            {
                return;
            }
            
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            
            // Use legacy StandaloneInputModule
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            
            Debug.Log("  EventSystem created with StandaloneInputModule");
        }
        
        private static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.05f, 0.15f); // Dark blue-black
            }
        }
        
        private static GameObject CreateImage(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            var img = go.AddComponent<Image>();
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return go;
        }
        
        private static Text CreateText(Transform parent, string name, Vector2 pos, string text, int fontSize = 24)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            var textComp = go.AddComponent<Text>();
            textComp.text = text;
            textComp.fontSize = fontSize;
            textComp.alignment = TextAnchor.MiddleCenter;
            textComp.color = Color.white;
            textComp.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(800, 100);
            
            return textComp;
        }
        
        private static Button CreateButton(Transform parent, string name, Vector2 pos, Vector2 size, string label)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            
            var img = go.AddComponent<Image>();
            img.color = new Color(0.2f, 0.2f, 0.2f);
            
            var btn = go.AddComponent<Button>();
            
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            
            // Button text
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform);
            var textComp = textGo.AddComponent<Text>();
            textComp.text = label;
            textComp.fontSize = 32;
            textComp.alignment = TextAnchor.MiddleCenter;
            textComp.color = Color.white;
            textComp.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            textRect.anchoredPosition = Vector2.zero;
            
            return btn;
        }
    }
}
