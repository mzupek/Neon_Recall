using UnityEngine;
using NeonRecall.Game.Board;
using NeonRecall.Game.Pattern;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Starts the Adventure mode when the scene loads.
    /// Spawns the board, sets up tiles, and kicks off the adventure.
    /// </summary>
    public class AdventureStarter : MonoBehaviour
    {
        [SerializeField] private AdventureMode _adventureMode;
        [SerializeField] private EncounterController _encounterController;
        [SerializeField] private BoardSpawner _boardSpawner;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private int _gridSize = 3;
        
        private void Start()
        {
            // Auto-find components if not assigned
            if (_adventureMode == null)
                _adventureMode = FindObjectOfType<AdventureMode>();
            
            if (_encounterController == null)
                _encounterController = FindObjectOfType<EncounterController>();
            
            if (_boardSpawner == null)
                _boardSpawner = FindObjectOfType<BoardSpawner>();
            
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();
            
            // Start the adventure
            StartAdventure();
        }
        
        private void StartAdventure()
        {
            Debug.Log("[AdventureStarter] Starting Adventure mode...");
            
            // Spawn the tile board for pattern gameplay
            if (_boardSpawner != null)
            {
                _boardSpawner.OnBoardSpawned += OnBoardReady;
                _boardSpawner.SpawnBoard(_gridSize);
            }
            else
            {
                Debug.LogError("[AdventureStarter] BoardSpawner not found!");
            }
        }
        
        private void OnBoardReady()
        {
            if (_boardSpawner != null)
            {
                _boardSpawner.OnBoardSpawned -= OnBoardReady;
            }
            
            Debug.Log("[AdventureStarter] Board ready, starting adventure sequence...");
            
            // Initialize pattern manager
            if (_patternManager != null)
            {
                _patternManager.ResetPattern();
                
                // Register tiles
                var tiles = FindObjectsOfType<Game.Tiles.TileController>();
                foreach (var tile in tiles)
                {
                    _patternManager.RegisterTile(tile);
                }
                
                Debug.Log($"[AdventureStarter] Registered {tiles.Length} tiles with PatternManager");
            }
            
            // Start the hero walking and adventure sequence
            if (_adventureMode != null)
            {
                _adventureMode.StartAdventure();
            }
            
            // Start first encounter after a brief delay
            if (_encounterController != null)
            {
                Invoke(nameof(StartFirstEncounter), 2f);
            }
        }
        
        private void StartFirstEncounter()
        {
            if (_encounterController != null)
            {
                _encounterController.StartNextEncounter();
            }
        }
    }
}
