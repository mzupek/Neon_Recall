using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Input;
using NeonRecall.UI;
using NeonRecall.Data;
using NeonRecall.Core;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Controls Adventure_Puzzle battle screen with full Battle HUD.
    /// Hooks puzzle events to show round progress, HP changes, combos, and callouts.
    /// Auto-starts the puzzle with no button press needed.
    /// </summary>
    public class BattleController : MonoBehaviour
    {
        [Header("Encounter")]
        [SerializeField] private EncounterConfig _encounterConfig;
        
        [Header("Hero Stats")]
        [SerializeField] private int _heroHP = 100;
        [SerializeField] private int _heroMaxHP = 100;
        
        [Header("References (auto-found)")]
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private InputManager _inputManager;
        [SerializeField] private Canvas _canvas;
        
        // Battle HUD elements
        private RectTransform _safeAreaContainer;
        private BattlePortrait _heroPortrait;
        private BattlePortrait _enemyPortrait;
        private Slider _heroHPBar;
        private Slider _enemyHPBar;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _enemyNameText;
        private TMP_Text _roundCounterText;
        private TMP_Text _comboText;
        private TMP_Text _calloutText;
#else
        private Text _enemyNameText;
        private Text _roundCounterText;
        private Text _comboText;
        private Text _calloutText;
#endif
        private Button _pauseButton;
        private CanvasGroup _comboGroup;
        private CanvasGroup _calloutGroup;
        
        private CharacterData _heroCharacterData;
        private int _enemyHP;
        private int _enemyMaxHP;
        private int _currentRound = 0;
        private int _maxRounds = 10;
        private int _damagePerHit = 10;
        private int _currentCombo = 0;
        
        private void Awake()
        {
            SetupReferences();
            SetupBattleCanvas();
            SetupBattleHUD();
        }
        
        private void OnEnable()
        {
            // Subscribe to puzzle events
            if (_patternManager != null)
            {
                _patternManager.OnStateChanged += OnPatternStateChanged;
                _patternManager.OnRoundComplete += OnRoundComplete;
                _patternManager.OnPatternFailed += OnPatternFailed;
            }
            
            if (_inputManager != null)
            {
                _inputManager.OnTileTapped += OnTileTapped;
            }
        }
        
        private void OnDisable()
        {
            if (_patternManager != null)
            {
                _patternManager.OnStateChanged -= OnPatternStateChanged;
                _patternManager.OnRoundComplete -= OnRoundComplete;
                _patternManager.OnPatternFailed -= OnPatternFailed;
            }
            
            if (_inputManager != null)
            {
                _inputManager.OnTileTapped -= OnTileTapped;
            }
        }
        
        private void Start()
        {
            LoadEncounter();
            StartBattle();
        }
        
        /// <summary>
        /// Auto-find or create pattern/input managers.
        /// </summary>
        private void SetupReferences()
        {
            if (_patternManager == null)
            {
                _patternManager = FindObjectOfType<PatternManager>();
            }
            
            if (_inputManager == null)
            {
                _inputManager = FindObjectOfType<InputManager>();
            }
        }
        
        /// <summary>
        /// Ensure BattleCanvas exists with proper settings.
        /// </summary>
        private void SetupBattleCanvas()
        {
            var existing = GameObject.Find("BattleCanvas");
            if (existing != null)
            {
                _canvas = existing.GetComponent<Canvas>();
            }
            
            if (_canvas == null)
            {
                GameObject canvasObj = new GameObject("BattleCanvas");
                _canvas = canvasObj.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 100;
                
                var scaler = canvasObj.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                
                canvasObj.AddComponent<GraphicRaycaster>();
                Debug.Log("[BattleController] Created BattleCanvas");
            }
            
            // Ensure EventSystem exists
            var eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
        }
        
        /// <summary>
        /// Build complete Battle HUD with safe area support.
        /// </summary>
        private void SetupBattleHUD()
        {
            // Create safe area container
            CreateSafeAreaContainer();
            
            // Top center: enemy name and round counter
            CreateTopCenterInfo();
            
            // Left: hero portrait + HP bar
            CreateHeroPortrait();
            
            // Right: enemy portrait + HP bar
            CreateEnemyPortrait();
            
            // Combo meter (hidden initially)
            CreateComboMeter();
            
            // Callout text (hidden initially)
            CreateCalloutText();
            
            // Top-right: pause button
            CreatePauseButton();
            
            Debug.Log("[BattleController] Battle HUD created");
        }
        
        private void CreateSafeAreaContainer()
        {
            var obj = new GameObject("SafeAreaContainer");
            obj.transform.SetParent(_canvas.transform, false);
            
            _safeAreaContainer = obj.AddComponent<RectTransform>();
            _safeAreaContainer.anchorMin = Vector2.zero;
            _safeAreaContainer.anchorMax = Vector2.one;
            _safeAreaContainer.offsetMin = Vector2.zero;
            _safeAreaContainer.offsetMax = Vector2.zero;
            
            // Apply safe area
            ApplySafeArea(_safeAreaContainer);
        }
        
        private void ApplySafeArea(RectTransform rectTransform)
        {
            var safeArea = Screen.safeArea;
            var anchorMin = safeArea.position;
            var anchorMax = safeArea.position + safeArea.size;
            
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
        
        private void CreateTopCenterInfo()
        {
            var container = new GameObject("TopCenterInfo");
            container.transform.SetParent(_safeAreaContainer, false);
            
            var rt = container.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, -20);
            rt.sizeDelta = new Vector2(600, 80);
            
            // Enemy name
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var nameObj = new GameObject("EnemyName");
            nameObj.transform.SetParent(container.transform, false);
            var nameRt = nameObj.AddComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.5f, 1f);
            nameRt.anchorMax = new Vector2(0.5f, 1f);
            nameRt.pivot = new Vector2(0.5f, 1f);
            nameRt.anchoredPosition = new Vector2(0, 0);
            nameRt.sizeDelta = new Vector2(400, 40);
            
            _enemyNameText = nameObj.AddComponent<TextMeshProUGUI>();
            _enemyNameText.text = "ENEMY";
            _enemyNameText.fontSize = 32;
            _enemyNameText.fontStyle = FontStyles.Bold;
            _enemyNameText.alignment = TextAlignmentOptions.Center;
            _enemyNameText.color = new Color(1f, 0f, 1f); // Magenta
            
            // Round counter
            var roundObj = new GameObject("RoundCounter");
            roundObj.transform.SetParent(container.transform, false);
            var roundRt = roundObj.AddComponent<RectTransform>();
            roundRt.anchorMin = new Vector2(0.5f, 0f);
            roundRt.anchorMax = new Vector2(0.5f, 0f);
            roundRt.pivot = new Vector2(0.5f, 0f);
            roundRt.anchoredPosition = new Vector2(0, 0);
            roundRt.sizeDelta = new Vector2(300, 35);
            
            _roundCounterText = roundObj.AddComponent<TextMeshProUGUI>();
            _roundCounterText.text = "ROUND 0/10";
            _roundCounterText.fontSize = 28;
            _roundCounterText.alignment = TextAlignmentOptions.Center;
            _roundCounterText.color = new Color(0f, 1f, 1f); // Cyan
#endif
        }
        
        private void CreateHeroPortrait()
        {
            var container = new GameObject("HeroContainer");
            container.transform.SetParent(_safeAreaContainer, false);
            
            var rt = container.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(40, 0);
            rt.sizeDelta = new Vector2(220, 400);
            
            // Portrait
            var portraitObj = new GameObject("HeroPortrait");
            portraitObj.transform.SetParent(container.transform, false);
            var portraitRt = portraitObj.AddComponent<RectTransform>();
            portraitRt.anchorMin = new Vector2(0.5f, 1f);
            portraitRt.anchorMax = new Vector2(0.5f, 1f);
            portraitRt.pivot = new Vector2(0.5f, 1f);
            portraitRt.anchoredPosition = new Vector2(0, -10);
            portraitRt.sizeDelta = new Vector2(200, 300);
            
            _heroPortrait = portraitObj.AddComponent<BattlePortrait>();
            
            // HP bar
            CreateHPBar(container, "HeroHP", out _heroHPBar, new Vector2(0, -320), new Color(0f, 1f, 0f));
        }
        
        private void CreateEnemyPortrait()
        {
            var container = new GameObject("EnemyContainer");
            container.transform.SetParent(_safeAreaContainer, false);
            
            var rt = container.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-40, 0);
            rt.sizeDelta = new Vector2(220, 400);
            
            // Portrait
            var portraitObj = new GameObject("EnemyPortrait");
            portraitObj.transform.SetParent(container.transform, false);
            var portraitRt = portraitObj.AddComponent<RectTransform>();
            portraitRt.anchorMin = new Vector2(0.5f, 1f);
            portraitRt.anchorMax = new Vector2(0.5f, 1f);
            portraitRt.pivot = new Vector2(0.5f, 1f);
            portraitRt.anchoredPosition = new Vector2(0, -10);
            portraitRt.sizeDelta = new Vector2(200, 300);
            
            _enemyPortrait = portraitObj.AddComponent<BattlePortrait>();
            
            // HP bar
            CreateHPBar(container, "EnemyHP", out _enemyHPBar, new Vector2(0, -320), new Color(1f, 0f, 0f));
        }
        
        private void CreateHPBar(GameObject parent, string name, out Slider slider, Vector2 position, Color fillColor)
        {
            var barObj = new GameObject(name);
            barObj.transform.SetParent(parent.transform, false);
            
            var rt = barObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(200, 20);
            
            slider = barObj.AddComponent<Slider>();
            barObj.SetActive(false); // BattlePortrait already draws the HP bar
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = 1;
            
            // Background
            var bgObj = new GameObject("Background");
            bgObj.transform.SetParent(barObj.transform, false);
            var bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.2f, 0.2f, 0.2f);
            
            // Fill area
            var fillAreaObj = new GameObject("Fill Area");
            fillAreaObj.transform.SetParent(barObj.transform, false);
            var fillAreaRt = fillAreaObj.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = Vector2.zero;
            fillAreaRt.anchorMax = Vector2.one;
            fillAreaRt.offsetMin = Vector2.zero;
            fillAreaRt.offsetMax = Vector2.zero;
            
            // Fill
            var fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillAreaObj.transform, false);
            var fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillObj.AddComponent<Image>();
            fillImg.color = fillColor;
            
            slider.fillRect = fillRt;
        }
        
        private void CreateComboMeter()
        {
            var obj = new GameObject("ComboMeter");
            obj.transform.SetParent(_safeAreaContainer, false);
            
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, 200);
            rt.sizeDelta = new Vector2(200, 50);
            
            _comboGroup = obj.AddComponent<CanvasGroup>();
            _comboGroup.alpha = 0;
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _comboText = obj.AddComponent<TextMeshProUGUI>();
            _comboText.text = "x2";
            _comboText.fontSize = 48;
            _comboText.fontStyle = FontStyles.Bold;
            _comboText.alignment = TextAlignmentOptions.Center;
            _comboText.color = new Color(1f, 1f, 0f); // Yellow
#endif
        }
        
        private void CreateCalloutText()
        {
            var obj = new GameObject("Callout");
            obj.transform.SetParent(_canvas.transform, false);
            
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(800, 150);
            
            _calloutGroup = obj.AddComponent<CanvasGroup>();
            _calloutGroup.alpha = 0;
            
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _calloutText = obj.AddComponent<TextMeshProUGUI>();
            _calloutText.text = "WATCH";
            _calloutText.fontSize = 96;
            _calloutText.fontStyle = FontStyles.Bold;
            _calloutText.alignment = TextAlignmentOptions.Center;
            _calloutText.color = new Color(0f, 1f, 1f); // Cyan
            
            // Outline for better visibility
            var outline = obj.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(4, -4);
#endif
        }
        
        private void CreatePauseButton()
        {
            var obj = new GameObject("PauseButton");
            obj.transform.SetParent(_safeAreaContainer, false);
            
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20, -20);
            rt.sizeDelta = new Vector2(60, 60);
            
            var img = obj.AddComponent<Image>();
            img.color = new Color(0f, 1f, 1f, 0.5f);
            
            _pauseButton = obj.AddComponent<Button>();
            _pauseButton.targetGraphic = img;
            _pauseButton.onClick.AddListener(OnPauseClicked);
            
            // Label
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var labelObj = new GameObject("Label");
            labelObj.transform.SetParent(obj.transform, false);
            var labelRt = labelObj.AddComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = "||";
            label.fontSize = 32;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
#endif
        }
        
        /// <summary>
        /// Load encounter configuration and character data.
        /// </summary>
        private void LoadEncounter()
        {
            // Try to get encounter from GameFlowManager
            var flowManager = GameFlowManager.Instance;
            if (flowManager != null)
            {
                var encounter = flowManager.GetCurrentEncounter();
                if (encounter != null && encounter.encounterConfig != null)
                {
                    _encounterConfig = encounter.encounterConfig;
                }
            }
            
            // Fallback: load default encounter
            if (_encounterConfig == null)
            {
                _encounterConfig = Resources.Load<EncounterConfig>("Encounters/gate_drone");
            }
            
            // Ensure encounter has character data
            if (_encounterConfig != null)
            {
                _encounterConfig.EnsureCharacterData();
                _enemyHP = _encounterConfig.enemyHP;
                _enemyMaxHP = _enemyHP;
                
                // Update enemy name
                if (_enemyNameText != null)
                {
                    _enemyNameText.text = _encounterConfig.displayName.ToUpper();
                }
            }
            
            // Load hero character data
            _heroCharacterData = Resources.Load<CharacterData>("Characters/hero");
            if (_heroCharacterData == null)
            {
                _heroCharacterData = ScriptableObject.CreateInstance<CharacterData>();
                _heroCharacterData.characterId = "hero";
                _heroCharacterData.displayName = "Hero";
                _heroCharacterData.tintColor = Color.cyan;
            }
            
            _heroCharacterData.LoadPoses();
            
            // Initialize portraits
            if (_heroPortrait != null)
            {
                _heroPortrait.Initialize(_heroCharacterData, _heroMaxHP, isHero: true);
            }
            
            if (_enemyPortrait != null && _encounterConfig != null && _encounterConfig.enemyCharacter != null)
            {
                _enemyPortrait.Initialize(_encounterConfig.enemyCharacter, _enemyMaxHP, isHero: false);
            }
            
            // Update HP bars
            UpdateHPBars();
        }
        
        /// <summary>
        /// Start the battle by auto-starting the puzzle.
        /// </summary>
        private void StartBattle()
        {
            _currentRound = 1;
            UpdateRoundCounter();
            
            // Auto-start the puzzle (no button press needed)
            if (_patternManager != null)
            {
                // Start the pattern manager directly
                StartCoroutine(AutoStartPuzzle());
            }
            
            Debug.Log("[BattleController] Battle started");
        }
        
        private System.Collections.IEnumerator AutoStartPuzzle()
        {
            // Wait one frame for everything to initialize
            yield return null;
            
            // Start the puzzle
            // Spawn the board and start the first round through the normal run flow.
            var gmc = FindObjectOfType<GameModeController>(true);
            if (gmc != null && !gmc.gameObject.activeInHierarchy) gmc.gameObject.SetActive(true);
            if (gmc != null)
            {
                gmc.StartArcadeRun();
                Debug.Log("[BattleController] Puzzle auto-started via GameModeController");
            }
            else if (_patternManager != null)
            {
                _patternManager.StartNewRound();
                Debug.LogWarning("[BattleController] No GameModeController; started round without board spawn");
            }
        }
        
        private void OnPatternStateChanged(PatternManager.RoundState state)
        {
            switch (state)
            {
                case PatternManager.RoundState.PlayingPattern:
                    ShowCallout("WATCH");
                    break;
                case PatternManager.RoundState.WaitingForInput:
                    ShowCallout("YOUR TURN");
                    break;
            }
        }
        
        private void OnRoundComplete(int roundNumber)
        {
            _currentRound = roundNumber + 1;
            _currentCombo++;
            
            // Deal damage to enemy
            _enemyHP -= _damagePerHit;
            if (_enemyHP < 0) _enemyHP = 0;
            
            // Update UI
            UpdateHPBars();
            UpdateRoundCounter();
            UpdateCombo();
            
            // Enemy pose
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose(_enemyHP > 0 ? "hurt" : "defeat");
            }
            
            // Check for victory
            if (_enemyHP <= 0)
            {
                OnBattleWon();
            }
        }
        
        private void OnPatternFailed()
        {
            ShowCallout("MISS");
            _currentCombo = 0;
            UpdateCombo();
            
            // Take damage
            _heroHP -= _damagePerHit;
            if (_heroHP < 0) _heroHP = 0;
            
            UpdateHPBars();
            
            // Hero pose
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose(_heroHP > 0 ? "hurt" : "defeat");
            }
            
            // Check for defeat
            if (_heroHP <= 0)
            {
                OnBattleLost();
            }
        }
        
        private void OnTileTapped(int tileIndex)
        {
            // Visual feedback on tile tap
        }
        
        private void UpdateHPBars()
        {
            if (_heroHPBar != null)
            {
                _heroHPBar.value = (float)_heroHP / _heroMaxHP;
            }
            
            if (_enemyHPBar != null)
            {
                _enemyHPBar.value = (float)_enemyHP / _enemyMaxHP;
            }
        }
        
        private void UpdateRoundCounter()
        {
            if (_roundCounterText != null)
            {
                _roundCounterText.text = $"ROUND {_currentRound}/{_maxRounds}";
            }
        }
        
        private void UpdateCombo()
        {
            if (_comboGroup == null || _comboText == null) return;
            
            if (_currentCombo >= 2)
            {
                _comboText.text = $"x{Mathf.Min(_currentCombo, 3)}";
                StopCoroutine(nameof(FadeCombo));
                StartCoroutine(FadeCombo(true));
            }
            else
            {
                StopCoroutine(nameof(FadeCombo));
                StartCoroutine(FadeCombo(false));
            }
        }
        
        private System.Collections.IEnumerator FadeCombo(bool fadeIn)
        {
            float start = _comboGroup.alpha;
            float target = fadeIn ? 1f : 0f;
            float duration = 0.3f;
            float elapsed = 0f;
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                _comboGroup.alpha = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }
            
            _comboGroup.alpha = target;
        }
        
        private void ShowCallout(string text)
        {
            if (_calloutText == null || _calloutGroup == null) return;
            
            _calloutText.text = text;
            StopCoroutine(nameof(FadeCallout));
            StartCoroutine(FadeCallout());
        }
        
        private System.Collections.IEnumerator FadeCallout()
        {
            // Fade in
            _calloutGroup.alpha = 0f;
            float elapsed = 0f;
            float fadeInDuration = 0.3f;
            
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.deltaTime;
                _calloutGroup.alpha = elapsed / fadeInDuration;
                yield return null;
            }
            
            _calloutGroup.alpha = 1f;
            
            // Hold
            yield return new WaitForSeconds(1f);
            
            // Fade out
            elapsed = 0f;
            float fadeOutDuration = 0.5f;
            
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                _calloutGroup.alpha = 1f - (elapsed / fadeOutDuration);
                yield return null;
            }
            
            _calloutGroup.alpha = 0f;
        }
        
        private void OnPauseClicked()
        {
            // Simple pause toggle
            if (Time.timeScale > 0)
            {
                Time.timeScale = 0;
                Debug.Log("[BattleController] Game paused");
            }
            else
            {
                Time.timeScale = 1;
                Debug.Log("[BattleController] Game resumed");
            }
        }
        
        private void OnBattleWon()
        {
            ShowCallout("VICTORY!");
            Debug.Log("[BattleController] Battle won!");
            
            // Transition to results or next encounter
            StartCoroutine(TransitionAfterBattle(true));
        }
        
        private void OnBattleLost()
        {
            ShowCallout("DEFEATED");
            Debug.Log("[BattleController] Battle lost!");
            
            // Transition to game over or retry
            StartCoroutine(TransitionAfterBattle(false));
        }
        
        private System.Collections.IEnumerator TransitionAfterBattle(bool won)
        {
            yield return new WaitForSeconds(3f);
            
            // TODO: Transition to results screen
            Debug.Log($"[BattleController] Transitioning... (won: {won})");
        }
    }
}
