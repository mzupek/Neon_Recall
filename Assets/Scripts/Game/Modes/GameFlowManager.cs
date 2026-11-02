using UnityEngine;
using UnityEngine.SceneManagement;
using NeonRecall.Data;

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
        
        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            _instance = this;
            DontDestroyOnLoad(gameObject);
            
            if (!_isInitialized)
            {
                Initialize();
            }
        }
        
        private void Initialize()
        {
            _isInitialized = true;
            
            // Define encounters
            Encounters = new EncounterData[]
            {
                new EncounterData("Security Gate", EncounterType.Gate, pattern: 4),
                new EncounterData("Data Bridge", EncounterType.Bridge, pattern: 5),
                new EncounterData("Security Drone", EncounterType.Drone, hp: 30, abs: new AbilityData[]
                {
                    new AbilityData("Quick Strike", 3, 10),
                    new AbilityData("Power Strike", 5, 25)
                }),
                new EncounterData("Neon Sentinel", EncounterType.Boss, hp: 100, abs: new AbilityData[]
                {
                    new AbilityData("Quick Strike", 3, 10),
                    new AbilityData("Power Strike", 6, 30),
                    new AbilityData("Burst Attack", 8, 45)
                })
            };
            
            Debug.Log("[GameFlowManager] Initialized with 4 encounters");
        }
        
        public void StartNewGame()
        {
            LogTimestamp("[GameFlowManager] StartNewGame called");
            PlayerHP = PlayerMaxHP;
            PlayerEnergy = 100;
            Score = 0;
            CurrentEncounterIndex = 0;
            
            LogTimestamp("[GameFlowManager] State reset complete");
            LogTimestamp($"[GameFlowManager] Loading scene: {SCENE_BACKSTORY}");
            LoadScene(SCENE_BACKSTORY);
        }
        
        private void LogTimestamp(string message)
        {
            Debug.Log($"[{System.DateTime.Now:HH:mm:ss.fff}] {message}");
        }
        
        public void LoadClassicMode()
        {
            Debug.Log("[GameFlowManager] Loading Classic mode");
            LoadScene("Gameplay");
        }
        
        public void ResumeAdventure()
        {
            // Called from backstory - go to first walk
            LogTimestamp("[GameFlowManager] ResumeAdventure called (from backstory)");
            LoadScene(SCENE_WALK);
        }
        
        public void StartNextEncounter()
        {
            if (CurrentEncounterIndex >= Encounters.Length)
            {
                // Victory!
                CompleteAdventure(true);
                return;
            }
            
            var encounter = Encounters[CurrentEncounterIndex];
            Debug.Log($"[GameFlowManager] Starting encounter {CurrentEncounterIndex}: {encounter.name}");
            
            // Walk → Transition → Puzzle
            LoadScene(SCENE_TRANSITION);
        }
        
        public void LoadPuzzleScene()
        {
            // Called from transition after displaying encounter card
            Debug.Log("[GameFlowManager] Loading puzzle scene");
            LoadScene(SCENE_PUZZLE);
        }
        
        public void CompleteEncounter(bool success, int damageDealt = 0)
        {
            if (!success)
            {
                Debug.Log("[GameFlowManager] Encounter failed");
                LoadScene(SCENE_RESULTS);
                return;
            }
            
            Score += 100;
            CurrentEncounterIndex++;
            
            Debug.Log($"[GameFlowManager] Encounter complete! Index now: {CurrentEncounterIndex}");
            
            if (CurrentEncounterIndex >= Encounters.Length)
            {
                CompleteAdventure(true);
            }
            else
            {
                // Back to walk for next checkpoint
                LoadScene(SCENE_WALK);
            }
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
            
            // Fallback to old encounter system for compatibility
            if (CurrentEncounterIndex >= 0 && CurrentEncounterIndex < Encounters.Length)
            {
                var encounter = Encounters[CurrentEncounterIndex];
                // Convert to ChapterStep
                return new Data.ChapterStep
                {
                    type = Data.StepType.Encounter,
                    encounterConfig = new Data.EncounterConfig
                    {
                        enemyId = encounter.name,
                        sequenceLength = encounter.patternLength,
                        enemyHP = encounter.enemyHP,
                        difficulty = 1
                    }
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
        
        public void RetryAdventure()
        {
            Debug.Log("[GameFlowManager] Retrying adventure");
            StartNewGame();
        }
        
        public void ReturnToTitle()
        {
            Debug.Log("[GameFlowManager] Returning to title");
            PlayerHP = PlayerMaxHP;
            PlayerEnergy = 100;
            Score = 0;
            CurrentEncounterIndex = 0;
            LoadScene(SCENE_TITLE);
        }
        
        private void LoadScene(string sceneName)
        {
            LogTimestamp($"[GameFlowManager] LoadScene called: {sceneName}");
            SceneManager.LoadScene(sceneName);
            LogTimestamp($"[GameFlowManager] SceneManager.LoadScene returned for: {sceneName}");
        }
    }
}
