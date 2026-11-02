using UnityEngine;
using NeonRecall.Game.Board;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Starts the restructured Adventure mode when scene loads.
    /// Spawns tile board, then kicks off the walk-to-puzzle flow.
    /// </summary>
    public class AdventureStarterRestructured : MonoBehaviour
    {
        [SerializeField] private AdventureModeRestructured _adventureMode;
        [SerializeField] private BoardSpawner _boardSpawner;
        [SerializeField] private int _gridSize = 3;
        
        private void Start()
        {
            if (_adventureMode == null)
            {
                _adventureMode = FindObjectOfType<AdventureModeRestructured>();
            }
            
            if (_boardSpawner == null)
            {
                _boardSpawner = FindObjectOfType<BoardSpawner>();
            }
            
            StartAdventure();
        }
        
        private void StartAdventure()
        {
            Debug.Log("[AdventureStarter] Starting restructured Adventure mode...");
            
            // Spawn tile board (hidden until puzzle mode)
            if (_boardSpawner != null)
            {
                StartCoroutine(SpawnBoardAndStart());
            }
            else
            {
                Debug.LogError("[AdventureStarter] BoardSpawner not found!");
            }
        }
        
        private System.Collections.IEnumerator SpawnBoardAndStart()
        {
            _boardSpawner.SpawnBoard(_gridSize);
            
            // Wait for board to actually spawn
            yield return new WaitForSeconds(0.5f);
            
            Debug.Log("[AdventureStarter] Board ready, starting adventure...");
            
            // Register tiles with PatternManager
            var patternManager = FindObjectOfType<Game.Pattern.PatternManager>();
            if (patternManager != null)
            {
                patternManager.ResetPattern();
                
                var tiles = FindObjectsOfType<Game.Tiles.TileController>();
                foreach (var tile in tiles)
                {
                    patternManager.RegisterTile(tile);
                }
                
                Debug.Log($"[AdventureStarter] Registered {tiles.Length} tiles");
            }
            
            // Start adventure mode
            if (_adventureMode != null)
            {
                _adventureMode.StartAdventure();
            }
        }
    }
}
