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
            
            // Start adventure immediately - board will spawn async but adventure hero starts now
            StartAdventure();
        }
        
        private void StartAdventure()
        {
            Debug.Log("[AdventureStarter] Starting restructured Adventure mode...");
            
            // Start adventure mode FIRST so hero spawns
            if (_adventureMode != null)
            {
                _adventureMode.StartAdventure();
                Debug.Log("[AdventureStarter] Adventure started, hero should be walking");
            }
            
            // Spawn tile board in parallel (hidden until puzzle mode)
            if (_boardSpawner != null)
            {
                StartCoroutine(SpawnBoardAsync());
            }
            else
            {
                Debug.LogError("[AdventureStarter] BoardSpawner not found!");
            }
        }
        
        private System.Collections.IEnumerator SpawnBoardAsync()
        {
            _boardSpawner.SpawnBoard(_gridSize);
            
            // Wait for board to spawn
            yield return new WaitForSeconds(1f);
            
            Debug.Log("[AdventureStarter] Board spawned in background");
        }
    }
}
