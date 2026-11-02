using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

namespace NeonRecall.Editor
{
    /// <summary>
    /// Editor script to automatically set up the Adventure_Proto scene with all components
    /// and references properly wired. Uses real GUIDs from .meta files.
    /// </summary>
    public static class AdventureSceneSetup
    {
        [MenuItem("Neon Recall/Setup Adventure Scene")]
        public static void SetupAdventureScene()
        {
            Debug.Log("[AdventureSceneSetup] Starting Adventure scene setup...");
            
            // Open the Adventure_Proto scene
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/Adventure_Proto.unity", OpenSceneMode.Single);
            
            // Get or create required prefabs/assets
            GameObject heroPrefab = LoadAssetByGUID<GameObject>("Assets/Prefabs/Hero/Hacker_Hero_Rig.prefab");
            
            if (heroPrefab == null)
            {
                Debug.LogError("[AdventureSceneSetup] Could not find Hero prefab!");
                return;
            }
            
            // Find or create GameController
            GameObject gameControllerObj = GameObject.Find("GameController");
            if (gameControllerObj == null)
            {
                gameControllerObj = new GameObject("GameController");
            }
            
            // Add Adventure components
            var adventureMode = gameControllerObj.GetComponent<Game.Modes.AdventureMode>();
            if (adventureMode == null)
            {
                adventureMode = gameControllerObj.AddComponent<Game.Modes.AdventureMode>();
            }
            
            var encounterController = gameControllerObj.GetComponent<Game.Modes.EncounterController>();
            if (encounterController == null)
            {
                encounterController = gameControllerObj.AddComponent<Game.Modes.EncounterController>();
            }
            
            // Set up default encounters
            encounterController.SetupDefaultEncounters();
            
            // Add pattern manager and other required systems
            var patternManager = gameControllerObj.GetComponent<Game.Pattern.PatternManager>();
            if (patternManager == null)
            {
                patternManager = gameControllerObj.AddComponent<Game.Pattern.PatternManager>();
            }
            
            var inputManager = gameControllerObj.GetComponent<Game.Input.InputManager>();
            if (inputManager == null)
            {
                inputManager = gameControllerObj.AddComponent<Game.Input.InputManager>();
            }
            
            var sequencePlayer = gameControllerObj.GetComponent<Game.Pattern.SequencePlayer>();
            if (sequencePlayer == null)
            {
                sequencePlayer = gameControllerObj.AddComponent<Game.Pattern.SequencePlayer>();
            }
            
            var visualsController = gameControllerObj.GetComponent<Game.Visuals.BoardVisualsController>();
            if (visualsController == null)
            {
                visualsController = gameControllerObj.AddComponent<Game.Visuals.BoardVisualsController>();
            }
            
            // Wire up references using SerializedObject for proper Unity serialization
            SerializedObject adventureSO = new SerializedObject(adventureMode);
            adventureSO.FindProperty("_heroPrefab").objectReferenceValue = heroPrefab;
            adventureSO.FindProperty("_walkSpeed").floatValue = 2f;
            adventureSO.FindProperty("_encounterController").objectReferenceValue = encounterController;
            adventureSO.FindProperty("_patternManager").objectReferenceValue = patternManager;
            adventureSO.FindProperty("_mainCamera").objectReferenceValue = Camera.main;
            adventureSO.ApplyModifiedProperties();
            
            SerializedObject encounterSO = new SerializedObject(encounterController);
            encounterSO.FindProperty("_patternManager").objectReferenceValue = patternManager;
            encounterSO.FindProperty("_inputManager").objectReferenceValue = inputManager;
            encounterSO.FindProperty("_adventureMode").objectReferenceValue = adventureMode;
            encounterSO.FindProperty("_playerMaxHP").intValue = 100;
            encounterSO.FindProperty("_playerEnergy").intValue = 100;
            encounterSO.ApplyModifiedProperties();
            
            SerializedObject patternSO = new SerializedObject(patternManager);
            patternSO.FindProperty("_sequencePlayer").objectReferenceValue = sequencePlayer;
            patternSO.FindProperty("_inputManager").objectReferenceValue = inputManager;
            patternSO.FindProperty("_visualsController").objectReferenceValue = visualsController;
            patternSO.FindProperty("_initialPatternLength").intValue = 3;
            patternSO.FindProperty("_patternLengthIncrement").intValue = 1;
            patternSO.ApplyModifiedProperties();
            
            // Set up board spawner
            SetupBoardSpawner();
            
            // Set up HUD
            SetupAdventureHUD(encounterController);
            
            // Mark scene as dirty and save
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            
            Debug.Log("[AdventureSceneSetup] Adventure scene setup complete!");
        }
        
        private static void SetupBoardSpawner()
        {
            GameObject boardSpawnerObj = GameObject.Find("BoardSpawner");
            if (boardSpawnerObj == null)
            {
                boardSpawnerObj = new GameObject("BoardSpawner");
                boardSpawnerObj.transform.position = new Vector3(0f, -3f, 0f);
            }
            
            var boardSpawner = boardSpawnerObj.GetComponent<Game.Board.BoardSpawner>();
            if (boardSpawner == null)
            {
                boardSpawner = boardSpawnerObj.AddComponent<Game.Board.BoardSpawner>();
            }
            
            // Try to find a tile prefab to use
            string[] tilePrefabGUIDs = AssetDatabase.FindAssets("t:Prefab Tile");
            if (tilePrefabGUIDs.Length > 0)
            {
                string tilePath = AssetDatabase.GUIDToAssetPath(tilePrefabGUIDs[0]);
                GameObject tilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(tilePath);
                
                if (tilePrefab != null)
                {
                    SerializedObject spawnerSO = new SerializedObject(boardSpawner);
                    spawnerSO.FindProperty("_tilePrefab").objectReferenceValue = tilePrefab;
                    spawnerSO.ApplyModifiedProperties();
                }
            }
        }
        
        private static void SetupAdventureHUD(Game.Modes.EncounterController encounterController)
        {
            // Find or create Canvas
            Canvas canvas = GameObject.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("Canvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }
            
            // Create HUD GameObject
            GameObject hudObj = new GameObject("AdventureHUD");
            hudObj.transform.SetParent(canvas.transform, false);
            
            var adventureHUD = hudObj.AddComponent<UI.AdventureHUD>();
            
            // Create UI elements
            CreatePlayerStatsUI(hudObj.transform, adventureHUD);
            CreateEncounterPanelUI(hudObj.transform, adventureHUD);
            CreateCombatPanelUI(hudObj.transform, adventureHUD);
            CreateResultsPanelUI(hudObj.transform, adventureHUD);
            
            // Wire HUD to encounter controller
            SerializedObject encounterSO = new SerializedObject(encounterController);
            encounterSO.FindProperty("_adventureHUD").objectReferenceValue = adventureHUD;
            encounterSO.ApplyModifiedProperties();
        }
        
        private static void CreatePlayerStatsUI(Transform parent, UI.AdventureHUD hud)
        {
            GameObject statsPanel = new GameObject("PlayerStats");
            statsPanel.transform.SetParent(parent, false);
            
            RectTransform statsRect = statsPanel.AddComponent<RectTransform>();
            statsRect.anchorMin = new Vector2(0, 1);
            statsRect.anchorMax = new Vector2(0, 1);
            statsRect.pivot = new Vector2(0, 1);
            statsRect.anchoredPosition = new Vector2(20, -20);
            statsRect.sizeDelta = new Vector2(200, 100);
            
            // Create HP bar
            CreateSlider(statsPanel.transform, "HP Bar", new Vector2(0, -10), out var hpBar, out var hpText);
            
            // Create Energy bar
            CreateSlider(statsPanel.transform, "Energy Bar", new Vector2(0, -50), out var energyBar, out var energyText);
            
            // Wire up to HUD
            SerializedObject hudSO = new SerializedObject(hud);
            hudSO.FindProperty("_playerHPBar").objectReferenceValue = hpBar;
            hudSO.FindProperty("_playerHPText").objectReferenceValue = hpText;
            hudSO.FindProperty("_energyBar").objectReferenceValue = energyBar;
            hudSO.FindProperty("_energyText").objectReferenceValue = energyText;
            hudSO.ApplyModifiedProperties();
        }
        
        private static void CreateSlider(Transform parent, string name, Vector2 position, 
            out UnityEngine.UI.Slider slider, out TMPro.TextMeshProUGUI text)
        {
            GameObject sliderObj = new GameObject(name);
            sliderObj.transform.SetParent(parent, false);
            
            RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0, 1);
            sliderRect.anchorMax = new Vector2(0, 1);
            sliderRect.pivot = new Vector2(0, 1);
            sliderRect.anchoredPosition = position;
            sliderRect.sizeDelta = new Vector2(180, 30);
            
            slider = sliderObj.AddComponent<UnityEngine.UI.Slider>();
            slider.maxValue = 100;
            slider.value = 100;
            
            // Create background
            GameObject bg = new GameObject("Background");
            bg.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRect = bg.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;
            var bgImage = bg.AddComponent<UnityEngine.UI.Image>();
            bgImage.color = new Color(0.2f, 0.2f, 0.2f);
            
            // Create fill area
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform fillAreaRect = fillArea.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = Vector2.zero;
            fillAreaRect.anchorMax = Vector2.one;
            fillAreaRect.sizeDelta = Vector2.zero;
            
            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fillRect = fill.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;
            var fillImage = fill.AddComponent<UnityEngine.UI.Image>();
            fillImage.color = Color.green;
            
            slider.fillRect = fillRect;
            
            // Create text
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(sliderObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            
            text = textObj.AddComponent<TMPro.TextMeshProUGUI>();
            text.text = "100 / 100";
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.fontSize = 14;
        }
        
        private static void CreateEncounterPanelUI(Transform parent, UI.AdventureHUD hud)
        {
            GameObject panel = CreatePanel(parent, "EncounterPanel", new Vector2(0, 0));
            panel.SetActive(false);
            
            TMPro.TextMeshProUGUI nameText = CreateText(panel.transform, "EncounterName", new Vector2(0, 50), "Encounter");
            nameText.fontSize = 24;
            nameText.alignment = TMPro.TextAlignmentOptions.Center;
            
            TMPro.TextMeshProUGUI statusText = CreateText(panel.transform, "Status", new Vector2(0, 0), "Status");
            statusText.fontSize = 18;
            statusText.alignment = TMPro.TextAlignmentOptions.Center;
            
            SerializedObject hudSO = new SerializedObject(hud);
            hudSO.FindProperty("_encounterPanel").objectReferenceValue = panel;
            hudSO.FindProperty("_encounterNameText").objectReferenceValue = nameText;
            hudSO.FindProperty("_encounterStatusText").objectReferenceValue = statusText;
            hudSO.ApplyModifiedProperties();
        }
        
        private static void CreateCombatPanelUI(Transform parent, UI.AdventureHUD hud)
        {
            GameObject panel = CreatePanel(parent, "CombatPanel", new Vector2(0, 0));
            panel.SetActive(false);
            
            TMPro.TextMeshProUGUI enemyName = CreateText(panel.transform, "EnemyName", new Vector2(0, 100), "Enemy");
            enemyName.fontSize = 20;
            enemyName.alignment = TMPro.TextAlignmentOptions.Center;
            
            CreateSlider(panel.transform, "EnemyHPBar", new Vector2(-90, 50), out var enemyHP, out var enemyHPText);
            
            GameObject abilityContainer = new GameObject("AbilityButtons");
            abilityContainer.transform.SetParent(panel.transform, false);
            RectTransform abilityRect = abilityContainer.AddComponent<RectTransform>();
            abilityRect.anchorMin = new Vector2(0.5f, 0);
            abilityRect.anchorMax = new Vector2(0.5f, 0);
            abilityRect.pivot = new Vector2(0.5f, 0);
            abilityRect.anchoredPosition = new Vector2(0, 50);
            abilityRect.sizeDelta = new Vector2(400, 100);
            
            // Create ability button prefab
            GameObject buttonPrefab = CreateButton(panel.transform, "AbilityButtonPrefab", Vector2.zero, "Ability");
            buttonPrefab.SetActive(false);
            
            SerializedObject hudSO = new SerializedObject(hud);
            hudSO.FindProperty("_combatPanel").objectReferenceValue = panel;
            hudSO.FindProperty("_enemyNameText").objectReferenceValue = enemyName;
            hudSO.FindProperty("_enemyHPBar").objectReferenceValue = enemyHP;
            hudSO.FindProperty("_enemyHPText").objectReferenceValue = enemyHPText;
            hudSO.FindProperty("_abilityButtonContainer").objectReferenceValue = abilityContainer.transform;
            hudSO.FindProperty("_abilityButtonPrefab").objectReferenceValue = buttonPrefab.GetComponent<UnityEngine.UI.Button>();
            hudSO.ApplyModifiedProperties();
        }
        
        private static void CreateResultsPanelUI(Transform parent, UI.AdventureHUD hud)
        {
            GameObject panel = CreatePanel(parent, "ResultsPanel", new Vector2(0, 0));
            panel.SetActive(false);
            
            TMPro.TextMeshProUGUI title = CreateText(panel.transform, "Title", new Vector2(0, 100), "VICTORY");
            title.fontSize = 32;
            title.alignment = TMPro.TextAlignmentOptions.Center;
            
            TMPro.TextMeshProUGUI stats = CreateText(panel.transform, "Stats", new Vector2(0, 0), "Stats");
            stats.fontSize = 18;
            stats.alignment = TMPro.TextAlignmentOptions.Center;
            
            GameObject retryBtn = CreateButton(panel.transform, "RetryButton", new Vector2(0, -100), "Retry");
            
            SerializedObject hudSO = new SerializedObject(hud);
            hudSO.FindProperty("_resultsPanel").objectReferenceValue = panel;
            hudSO.FindProperty("_resultsTitle").objectReferenceValue = title;
            hudSO.FindProperty("_resultsStats").objectReferenceValue = stats;
            hudSO.FindProperty("_retryButton").objectReferenceValue = retryBtn.GetComponent<UnityEngine.UI.Button>();
            hudSO.ApplyModifiedProperties();
        }
        
        private static GameObject CreatePanel(Transform parent, string name, Vector2 position)
        {
            GameObject panel = new GameObject(name);
            panel.transform.SetParent(parent, false);
            
            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(400, 300);
            
            var image = panel.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.1f, 0.1f, 0.15f, 0.9f);
            
            return panel;
        }
        
        private static TMPro.TextMeshProUGUI CreateText(Transform parent, string name, Vector2 position, string text)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent, false);
            
            RectTransform rect = textObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(350, 50);
            
            var tmp = textObj.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 16;
            
            return tmp;
        }
        
        private static GameObject CreateButton(Transform parent, string name, Vector2 position, string text)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(150, 50);
            
            var image = btnObj.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0.2f, 0.5f, 0.8f);
            
            var button = btnObj.AddComponent<UnityEngine.UI.Button>();
            
            // Create text child
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);
            
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;
            
            var tmp = textObj.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.text = text;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.fontSize = 18;
            
            return btnObj;
        }
        
        private static T LoadAssetByGUID<T>(string path) where T : Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
    }
}
