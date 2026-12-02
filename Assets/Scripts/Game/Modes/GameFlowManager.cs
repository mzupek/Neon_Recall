using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Data;
using NeonRecall.Shell;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Persistent singleton managing Adventure mode flow across scenes.
    /// Tracks player state (HP, energy, score) and encounter progression.
    /// Self-bootstraps so Play works from any scene.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        private static GameFlowManager _instance;
        
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance == null)
            {
                var go = new GameObject("GameFlowManager");
                _instance = go.AddComponent<GameFlowManager>();
                DontDestroyOnLoad(go);
                // Initialize will be called by Awake
                Debug.Log("[GameFlowManager] Bootstrapped at runtime");
            }
        }
        
        public static GameFlowManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    Bootstrap();
                }
                return _instance;
            }
        }
        
        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            // Initialize once per instance
            if (!_isInitialized)
            {
                Initialize();
            }
        }
        
        // Player state
        public int PlayerHP { get; private set; } = 100;
        public int PlayerMaxHP { get; private set; } = 100;
        public int PlayerEnergy { get; private set; } = 100;
        public int Score { get; private set; } = 0;
        
        // Encounter progression
        public int CurrentEncounterIndex { get; private set; } = 0;
        public EncounterData[] Encounters { get; private set; }

        /// <summary>Last battle outcome for Results. Null until a battle finishes.</summary>
        public bool? LastBattleWon { get; private set; }
        
        // Chapter system
        private Data.ChapterData _currentChapter;
        private int _currentStepIndex = 0;
        
        // Scene names
        private const string SCENE_TITLE = "Title";
        private const string SCENE_BACKSTORY = "Backstory";
        private const string SCENE_WALK = "Adventure_Walk";
        private const string SCENE_TRANSITION = "Transition";
        private const string SCENE_PUZZLE = "Adventure_Puzzle";
        private const string SCENE_RESULTS = "Results";
        
        private bool _isInitialized = false;
        
        public class EncounterData
        {
            public string name;
            public EncounterType type;
            public int patternLength; // Gate/Bridge
            public int enemyHP; // Combat
            public AbilityData[] abilities; // Combat
            
            public EncounterData(string n, EncounterType t, int pattern = 0, int hp = 0, AbilityData[] abs = null)
            {
                name = n;
                type = t;
                patternLength = pattern;
                enemyHP = hp;
                abilities = abs ?? new AbilityData[0];
            }
        }
        
        public class AbilityData
        {
            public string name;
            public int patternLength;
            public int damage;
            
            public AbilityData(string n, int p, int d)
            {
                name = n;
                patternLength = p;
                damage = d;
            }
        }
        
        public enum EncounterType
        {
            Gate,
            Bridge,
            Drone,
            Boss
        }
        
        private void Initialize()
        {
            _isInitialized = true;
            
            // Define encounters - now with EncounterConfig support
            Encounters = new EncounterData[]
            {
                new EncounterData("Gate Drone", EncounterType.Gate, pattern: 4, hp: 20),
                new EncounterData("Sentinel", EncounterType.Boss, pattern: 6, hp: 50)
            };
            
            Debug.Log($"[GameFlowManager] Initialized with {Encounters.Length} encounters");
        }
        
        public void StartNewGame()
        {
            LogTimestamp("[GameFlowManager] StartNewGame called");
            ResetRunState();
            NeonRecall.Shell.Framework.AdventureSessionService.StartNew();
            NeonRecall.Shell.Framework.GateDroneBootFlags.MarkFreshStart();
            // Title → the start world's intro (first entry) → Adventure_WorldMap. Each map node plays on Adventure_World1
            // and returns to the map; the Gate node loads Battle → Results → map. Backstory/Walk stay unrouted.
            var db = NeonRecall.Title.NeonRecallContent.Database;
            var target = AdventureLens.Core.Flow.WorldStart.Resolve(db, db != null && db.header != null ? db.header.startWorldId : null);
            NeonRecall.Shell.Framework.World1Director.PendingWorldId = target.WorldId;
            LogTimestamp($"[GameFlowManager] New game → world {target.WorldId}: intro then {ShellScenes.WorldMap}");
            NeonRecall.Shell.Framework.WorldMapService.StartNewGame();
        }

        /// <summary>Title Continue: the thin save reopens its world map. No save → a new game.</summary>
        public void ContinueSavedGame()
        {
            ResetRunState();
            NeonRecall.Shell.Framework.GateDroneBootFlags.MarkRetry();
            if (NeonRecall.Shell.Framework.WorldMapService.ContinueFromSave()) return;
            Debug.Log("[GameFlowManager] No readable save → new game");
            StartNewGame();
        }

        public void ResetRunState()
        {
            PlayerHP = PlayerMaxHP;
            PlayerEnergy = 100;
            Score = 0;
            CurrentEncounterIndex = 0;
            LastBattleWon = null;
        }
        
        private void LogTimestamp(string message)
        {
            Debug.Log($"[{System.DateTime.Now:HH:mm:ss.fff}] {message}");
        }
        
        public void ResumeAdventure()
        {
            // Called from Backstory if that scene is used. Shell never routes to Walk.
            LogTimestamp("[GameFlowManager] ResumeAdventure → Battle (Walk skipped)");
            LoadScene(SCENE_PUZZLE);
        }
        
        public void StartNextEncounter()
        {
            if (CurrentEncounterIndex >= Encounters.Length)
            {
                CompleteAdventure(true);
                return;
            }
            
            var encounter = Encounters[CurrentEncounterIndex];
            Debug.Log($"[GameFlowManager] Starting encounter {CurrentEncounterIndex}: {encounter.name}");
            // Shell: go straight to battle (Transition optional; Walk cut from route).
            LoadScene(SCENE_PUZZLE);
        }
        
        public void LoadPuzzleScene()
        {
            // Called from transition after displaying encounter card
            Debug.Log("[GameFlowManager] Loading puzzle scene");
            LoadScene(SCENE_PUZZLE);
        }
        
        public void CompleteEncounter(bool success, int damageDealt = 0)
        {
            LastBattleWon = success;

            if (success)
            {
                // A battle won inside a map node (the Gate) clears that node; Results NEXT then opens the map.
                NeonRecall.Shell.Framework.WorldMapService.OnBattleWon();
                Score += 100;
                CurrentEncounterIndex++;
                Debug.Log($"[GameFlowManager] Encounter won. Index now: {CurrentEncounterIndex}");
            }
            else
            {
                Debug.Log("[GameFlowManager] Encounter failed");
            }

            // Shell rule: win or loss always lands on Results (never Walk).
            GameStateService.Instance.GoResults(fade: true);
        }
        
        /// <summary>
        /// Called by BattleController when encounter ends.
        /// </summary>
        public void OnEncounterComplete(bool victory)
        {
            Debug.Log($"[GameFlowManager] OnEncounterComplete: {(victory ? "Victory" : "Defeat")}");
            CompleteEncounter(victory);
        }
        
        public void TakeDamage(int damage)
        {
            PlayerHP = Mathf.Max(0, PlayerHP - damage);
            Debug.Log($"[GameFlowManager] Player took {damage} damage. HP: {PlayerHP}/{PlayerMaxHP}");
            
            if (PlayerHP <= 0)
            {
                CompleteEncounter(false);
            }
        }

        /// <summary>
        /// Syncs displayed/run HP without auto-failing the encounter (battle owns fail flow).
        /// </summary>
        public void SetPlayerHp(int hp)
        {
            PlayerHP = Mathf.Clamp(hp, 0, PlayerMaxHP);
        }

        /// <summary>
        /// Test/harness helper: set Results outcome without routing through scene fade.
        /// Does not load a scene — caller loads Results afterward.
        /// </summary>
        public void PrepareResultsState(bool victory, int score, int hp)
        {
            LastBattleWon = victory;
            Score = Mathf.Max(0, score);
            PlayerHP = Mathf.Clamp(hp, 0, PlayerMaxHP);
        }
        
        public void UseEnergy(int amount)
        {
            PlayerEnergy = Mathf.Max(0, PlayerEnergy - amount);
            Debug.Log($"[GameFlowManager] Used {amount} energy. Remaining: {PlayerEnergy}");
        }
        
        public Data.ChapterStep GetCurrentEncounter()
        {
            if (_currentChapter != null && _currentStepIndex >= 0 && _currentStepIndex < _currentChapter.steps.Count)
            {
                var step = _currentChapter.steps[_currentStepIndex];
                if (step.type == Data.StepType.Encounter)
                {
                    return step;
                }
            }
            
            // Fallback to encounter system for Adventure mode
            if (CurrentEncounterIndex >= 0 && CurrentEncounterIndex < Encounters.Length)
            {
                var encounter = Encounters[CurrentEncounterIndex];
                
                // Try to load EncounterConfig from Resources
                string enemyId = encounter.name.ToLower().Replace(" ", "_");
                Data.EncounterConfig config = Resources.Load<Data.EncounterConfig>($"Encounters/{enemyId}");
                
                if (config == null)
                {
                    // Create runtime config
                    config = ScriptableObject.CreateInstance<Data.EncounterConfig>();
                    config.enemyId = enemyId;
                    config.displayName = encounter.name;
                    config.enemyHP = encounter.enemyHP;
                    config.sequenceLength = encounter.patternLength;
                    config.rounds = encounter.type == EncounterType.Boss ? 3 : 1;
                    
                    // Set tint colors based on enemy type
                    if (enemyId.Contains("gate") || enemyId.Contains("drone"))
                    {
                        config.boardTintColor = new Color(0, 1, 1, 1); // Cyan for gate_drone
                        config.enemyTintColor = new Color(0.2f, 0.8f, 1f, 1);
                    }
                    else if (enemyId.Contains("sentinel"))
                    {
                        config.boardTintColor = new Color(1, 0, 1, 1); // Magenta for sentinel
                        config.enemyTintColor = new Color(1f, 0.2f, 0.8f, 1);
                    }
                    
                    config.EnsureCharacterData();
                }
                
                // Convert to ChapterStep
                return new Data.ChapterStep
                {
                    type = Data.StepType.Encounter,
                    encounterConfig = config
                };
            }
            
            return null;
        }
        
        // Keep old method for compatibility during transition
        public EncounterData GetCurrentEncounterLegacy()
        {
            if (CurrentEncounterIndex >= 0 && CurrentEncounterIndex < Encounters.Length)
            {
                return Encounters[CurrentEncounterIndex];
            }
            return null;
        }
        
        private void CompleteAdventure(bool victory)
        {
            Debug.Log($"[GameFlowManager] Adventure complete! Victory: {victory}");
            LoadScene(SCENE_RESULTS);
        }
        
        /// <summary>Adventure loss: remember it without leaving the battle (the continue screen is showing).</summary>
        public void RecordEncounterLoss()
        {
            LastBattleWon = false;
            Debug.Log("[GameFlowManager] Encounter failed → continue screen");
        }

        /// <summary>
        /// Continue (Adventure, unlimited): back to the world start. Flags and cleared encounters are kept,
        /// hearts and Echo refill at the next encounter start, and in-world encounter progress resets.
        /// Until the world map (Step 8) and worlds[].entrySceneId (export 3.1) exist, World 1 starts on the
        /// Adventure entry route (Title → Battle), so the Gate Drone is replayed from its first lock.
        /// </summary>
        public void ContinueFromWorldStart()
        {
            // SW5: the lost encounter's world restarts (map chain / worlds[].entrySceneId); the Gate until others route here.
            var lostKey = NeonRecall.Shell.Framework.AdventureSessionService.LastLostEncounterKey ?? NeonRecall.Title.NeonRecallContent.GateDroneEncounterKey;
            var target = NeonRecall.Shell.Framework.AdventureSessionService.ContinueToWorldStart(lostKey);
            LastBattleWon = null;
            PlayerHP = PlayerMaxHP;
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            GameStateService.Instance.Resume();
            // The intro comic shows once per save: the replay goes straight to the encounter.
            NeonRecall.Shell.Framework.GateDroneBootFlags.MarkRetry();
            NeonRecall.Shell.Framework.World1Director.PendingWorldId = target.WorldId;
            // On the map: the failure restarts inside the same node (hover from run 1, the Gate from its approach).
            if (NeonRecall.Shell.Framework.WorldMapService.RestartActiveNode()) return;
            LogTimestamp($"[GameFlowManager] Continue → world start {ShellScenes.World1} (world {target.WorldId}, entry scene {target.SceneId ?? "-"}; cleared encounters skipped)");
            GameStateService.Instance.GoWorld(fade: true);
        }

        /// <summary>Quit from the continue screen: to the world map, or Title until the map exists. Same save either way.</summary>
        public void QuitToMap()
        {
            if (NeonRecall.Shell.Framework.WorldMapService.IsAvailable)
            {
                ResetRunState();
                NeonRecall.Shell.Framework.WorldMapService.QuitToMap();
                return;
            }

            Debug.Log("[GameFlowManager] Quit to map → Title (no world map yet)");
            ReturnToTitle();
        }

        public void RetryAdventure()
        {
            Debug.Log("[GameFlowManager] Retry → Battle (same Gate Drone encounter)");
            ResetRunState();
            NeonRecall.Shell.Framework.GateDroneBootFlags.MarkRetry();
            GameStateService.Instance.GoBattle(fade: true);
        }
        
        /// <summary>Results NEXT after a node win: back to the world map (Title when no map run is active).</summary>
        public void ReturnToMap()
        {
            ResetRunState();
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            GameStateService.Instance.Resume();
            if (NeonRecall.Shell.Framework.WorldMapService.IsAvailable)
            {
                Debug.Log("[GameFlowManager] NEXT → world map");
                NeonRecall.Shell.Framework.WorldMapService.OpenMap();
                return;
            }

            ReturnToTitle();
        }

        public void ReturnToTitle()
        {
            Debug.Log("[GameFlowManager] Quit → Title");
            ResetRunState();
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            GameStateService.Instance.Resume();
            GameStateService.Instance.GoTitle(fade: true);
        }
        
        private void LoadScene(string sceneName)
        {
            // Legacy callers (ResumeAdventure / StartNextEncounter / etc.) — Walk stays unrouted.
            LogTimestamp($"[GameFlowManager] LoadScene called: {sceneName}");
            if (sceneName == SCENE_PUZZLE || sceneName == ShellScenes.Battle)
            {
                GameStateService.Instance.GoBattle(fade: true);
                return;
            }

            if (sceneName == SCENE_RESULTS || sceneName == ShellScenes.Results)
            {
                GameStateService.Instance.GoResults(fade: true);
                return;
            }

            if (sceneName == SCENE_TITLE || sceneName == ShellScenes.Title)
            {
                GameStateService.Instance.GoTitle(fade: true);
                return;
            }

            // Classic ("Gameplay") was removed; Adventure is the only mode.
            if (sceneName == "Gameplay")
            {
                Debug.LogWarning("[GameFlowManager] Classic Gameplay was removed — redirecting to Title");
                GameStateService.Instance.GoTitle(fade: true);
                return;
            }

            // Never route Walk/Transition from shell helpers; keep LoadScene for odd legacy paths only.
            if (sceneName == SCENE_WALK || sceneName == ShellScenes.Walk)
            {
                Debug.LogWarning("[GameFlowManager] Walk is unrouted — redirecting to Battle");
                GameStateService.Instance.GoBattle(fade: true);
                return;
            }

            SceneManager.LoadScene(sceneName);
            LogTimestamp($"[GameFlowManager] SceneManager.LoadScene returned for: {sceneName}");
        }
    }
}
