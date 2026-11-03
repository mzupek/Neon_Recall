using UnityEngine;
using UnityEngine.UI;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Input;
using NeonRecall.UI;
using NeonRecall.Data;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Controls Adventure_Puzzle battle screen with hero/enemy portraits.
    /// Hooks puzzle events to trigger pose swaps and HP changes.
    /// Runtime-resilient: auto-finds or creates all UI elements.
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
        [SerializeField] private BattlePortrait _heroPortrait;
        [SerializeField] private BattlePortrait _enemyPortrait;
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Image _boardTintOverlay;
        
        private CharacterData _heroCharacterData;
        private int _enemyHP;
        private int _currentRound = 0;
        private int _damagePerHit = 10;
        
        private void Awake()
        {
            SetupReferences();
            SetupUI();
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
            
            // Always use a dedicated overlay canvas; scene HUD canvases may be world-space or hidden
            if (_canvas == null)
            {
                var existing = GameObject.Find("BattleCanvas");
                if (existing != null) _canvas = existing.GetComponent<Canvas>();
            }
        }
        
        /// <summary>
        /// Auto-find or create battle portrait UI.
        /// </summary>
        private void SetupUI()
        {
            // Ensure Canvas exists
            if (_canvas == null)
            {
                GameObject canvasObj = new GameObject("BattleCanvas");
                _canvas = canvasObj.AddComponent<Canvas>();
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = 100; // Above board
                var scaler = canvasObj.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                canvasObj.AddComponent<GraphicRaycaster>();
                
                Debug.Log("[BattleController] Created Canvas");
            }
            
            // Ensure EventSystem exists
            UnityEngine.EventSystems.EventSystem eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
                Debug.Log("[BattleController] Created EventSystem");
            }
            
            // Find or create board tint overlay
            if (_boardTintOverlay == null)
            {
                Transform tintTransform = _canvas.transform.Find("BoardTint");
                if (tintTransform != null)
                {
                    _boardTintOverlay = tintTransform.GetComponent<Image>();
                }
            }
            
            if (_boardTintOverlay == null)
            {
                GameObject tintObj = new GameObject("BoardTint");
                tintObj.transform.SetParent(_canvas.transform, false);
                
                RectTransform rt = tintObj.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                
                _boardTintOverlay = tintObj.AddComponent<Image>();
                _boardTintOverlay.color = new Color(0, 1, 1, 0.1f); // Subtle cyan tint
                _boardTintOverlay.raycastTarget = false;
                
                // Place behind portraits
                tintObj.transform.SetSiblingIndex(0);
            }
            
            // Find or create hero portrait (left side)
            if (_heroPortrait == null)
            {
                Transform heroTransform = _canvas.transform.Find("HeroPortrait");
                if (heroTransform != null)
                {
                    _heroPortrait = heroTransform.GetComponent<BattlePortrait>();
                }
            }
            
            if (_heroPortrait == null)
            {
                GameObject heroObj = new GameObject("HeroPortrait");
                heroObj.transform.SetParent(_canvas.transform, false);
                
                RectTransform rt = heroObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0, 0.5f);
                rt.anchorMax = new Vector2(0, 0.5f);
                rt.anchoredPosition = new Vector2(220, 0); // Left side with safe area margin (220px for notch/rounded corners)
                rt.sizeDelta = new Vector2(220, 400);
                
                _heroPortrait = heroObj.AddComponent<BattlePortrait>();
                Debug.Log("[BattleController] Created HeroPortrait");
            }
            
            // Find or create enemy portrait (right side)
            if (_enemyPortrait == null)
            {
                Transform enemyTransform = _canvas.transform.Find("EnemyPortrait");
                if (enemyTransform != null)
                {
                    _enemyPortrait = enemyTransform.GetComponent<BattlePortrait>();
                }
            }
            
            if (_enemyPortrait == null)
            {
                GameObject enemyObj = new GameObject("EnemyPortrait");
                enemyObj.transform.SetParent(_canvas.transform, false);
                
                RectTransform rt = enemyObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(1, 0.5f);
                rt.anchorMax = new Vector2(1, 0.5f);
                rt.anchoredPosition = new Vector2(-220, 0); // Right side with safe area margin (220px for notch/rounded corners)
                rt.sizeDelta = new Vector2(220, 400);
                
                _enemyPortrait = enemyObj.AddComponent<BattlePortrait>();
                Debug.Log("[BattleController] Created EnemyPortrait");
            }
            
            Debug.Log("[BattleController] UI setup complete");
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
                    Debug.Log($"[BattleController] Loaded encounter from flow: {_encounterConfig.displayName}");
                }
            }
            
            // Fallback: load default encounter
            if (_encounterConfig == null)
            {
                _encounterConfig = Resources.Load<EncounterConfig>("Encounters/gate_drone");
                Debug.LogWarning("[BattleController] No encounter from flow, using default gate_drone");
            }
            
            // Ensure encounter has character data
            if (_encounterConfig != null)
            {
                _encounterConfig.EnsureCharacterData();
                _enemyHP = _encounterConfig.enemyHP;
                
                // Apply board tint
                if (_boardTintOverlay != null)
                {
                    Color tint = _encounterConfig.boardTintColor;
                    tint.a = 0.1f; // Subtle overlay
                    _boardTintOverlay.color = tint;
                }
            }
            
            // Load hero character data
            _heroCharacterData = Resources.Load<CharacterData>("Characters/hero");
            if (_heroCharacterData == null)
            {
                // Create runtime hero data
                _heroCharacterData = ScriptableObject.CreateInstance<CharacterData>();
                _heroCharacterData.characterId = "hero";
                _heroCharacterData.displayName = "Hero";
                _heroCharacterData.tintColor = Color.cyan;
                Debug.LogWarning("[BattleController] Hero character data not found, created runtime instance");
            }
            
            _heroCharacterData.LoadPoses();
            
            // Initialize portraits
            if (_heroPortrait != null)
            {
                _heroPortrait.Initialize(_heroCharacterData, _heroMaxHP, isHero: true);
            }
            
            if (_enemyPortrait != null && _encounterConfig != null && _encounterConfig.enemyCharacter != null)
            {
                _enemyPortrait.Initialize(_encounterConfig.enemyCharacter, _encounterConfig.enemyHP, isHero: false);
            }
            
            Debug.Log($"[BattleController] Battle loaded: {(_encounterConfig != null ? _encounterConfig.displayName : "Unknown")}");
        }
        
        /// <summary>
        /// Start the battle sequence.
        /// </summary>
        private void StartBattle()
        {
            _currentRound = 0;
            _heroHP = _heroMaxHP;
            
            // Both start in ready pose
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("ready", animated: false);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("ready", animated: false);
            }
            
            Debug.Log("[BattleController] Battle started!");
        }
        
        /// <summary>
        /// Called when a new round starts (pattern playback begins).
        /// </summary>
        private void OnPatternStateChanged(PatternManager.RoundState state)
        {
            if (state == PatternManager.RoundState.PlayingPattern && _patternManager != null)
                OnRoundStart(_patternManager.CurrentRound);
        }

        private void OnRoundStart(int roundNumber)
        {
            _currentRound = roundNumber;
            
            // Both go to ready pose
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("ready", animated: true);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("ready", animated: true);
            }
            
            Debug.Log($"[BattleController] Round {roundNumber} start - both ready");
        }
        
        /// <summary>
        /// Called when player taps a tile (correct or wrong will be determined later).
        /// </summary>
        private void OnTileTapped(int tileIndex)
        {
            // Visual feedback happens immediately on tap
            // Actual correctness is determined in OnRoundComplete/OnPatternFailed
        }
        
        /// <summary>
        /// Called when player completes the pattern successfully.
        /// </summary>
        private void OnRoundComplete(int roundNumber)
        {
            Debug.Log($"[BattleController] Round {roundNumber} complete - correct sequence!");
            
            // Hero success, enemy hurt
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("success", animated: true);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("hurt", animated: true);
                
                // Damage enemy
                _enemyHP -= _damagePerHit;
                _enemyPortrait.UpdateHP(_enemyHP);
            }
            
            // Check for victory
            if (_enemyHP <= 0)
            {
                Invoke(nameof(OnVictory), 1f);
            }
            else
            {
                // Return to ready after delay
                Invoke(nameof(ResetToReady), 0.8f);
            }
        }
        
        /// <summary>
        /// Called when player makes a mistake in the pattern.
        /// </summary>
        private void OnPatternFailed()
        {
            Debug.Log($"[BattleController] Round {_currentRound} failed - wrong sequence!");
            
            // Hero hurt, enemy success (attack)
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("hurt", animated: true);
                
                // Damage hero
                _heroHP -= _damagePerHit;
                _heroPortrait.UpdateHP(_heroHP);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("success", animated: true); // "success" = attack for enemy
            }
            
            // Check for defeat
            if (_heroHP <= 0)
            {
                Invoke(nameof(OnDefeat), 1f);
            }
            else
            {
                // Return to ready after delay
                Invoke(nameof(ResetToReady), 0.8f);
            }
        }
        
        /// <summary>
        /// Return both to ready state.
        /// </summary>
        private void ResetToReady()
        {
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("ready", animated: false);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("ready", animated: false);
            }
        }
        
        /// <summary>
        /// Victory: hero wins, enemy defeated.
        /// </summary>
        private void OnVictory()
        {
            Debug.Log("[BattleController] VICTORY!");
            
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("win", animated: true);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("defeat", animated: true);
            }
            
            // Return to flow after delay
            Invoke(nameof(ReturnToFlow), 2f);
        }
        
        /// <summary>
        /// Defeat: hero lost.
        /// </summary>
        private void OnDefeat()
        {
            Debug.Log("[BattleController] DEFEAT!");
            
            if (_heroPortrait != null)
            {
                _heroPortrait.SetPose("defeat", animated: true);
            }
            
            if (_enemyPortrait != null)
            {
                _enemyPortrait.SetPose("win", animated: true);
            }
            
            // Return to flow after delay
            Invoke(nameof(ReturnToFlow), 2f);
        }
        
        /// <summary>
        /// Return to GameFlowManager after battle ends.
        /// </summary>
        private void ReturnToFlow()
        {
            var flowManager = GameFlowManager.Instance;
            if (flowManager != null)
            {
                if (_heroHP > 0)
                {
                    // Victory - continue adventure
                    flowManager.OnEncounterComplete(true);
                }
                else
                {
                    // Defeat - game over
                    flowManager.OnEncounterComplete(false);
                }
            }
            else
            {
                Debug.LogWarning("[BattleController] No GameFlowManager found to return to");
            }
        }
    }
}
