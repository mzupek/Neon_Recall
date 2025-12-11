using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Tiles;
using NeonRecall.Game.Visuals;
using UnityEngine;
#if UNITY_ADDRESSABLES
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace NeonRecall.Game.Board
{
    /// <summary>
    /// Spawns a 9×9 grid of neon tiles with random colors and musical pitches.
    /// Assigns Classic Neon Pack colors and registers tiles with PatternManager.
    /// </summary>
    public class BoardSpawner : MonoBehaviour
    {
#if UNITY_ADDRESSABLES
        [SerializeField] private AssetReference _tilePrefabReference;
#else
        [SerializeField] private GameObject _tilePrefab;
#endif
        [SerializeField] private int _gridSize = 9;
        [SerializeField] private float _spacing = 1.2f;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private BoardVisualsController _visualsController;

        // Classic Neon Pack Colors (HEX values)
        private readonly Color[] _neonColors = new Color[]
        {
            new Color(1f, 0f, 0.784f),      // Electric Pink: #FF00C8
            new Color(0f, 0.898f, 1f),      // Neon Blue: #00E5FF
            new Color(0.224f, 1f, 0.078f),  // Acid Green: #39FF14
            new Color(0.698f, 0f, 1f),      // Hot Purple: #B200FF
            new Color(0.965f, 1f, 0f)       // Laser Yellow: #F6FF00
        };

        private List<TileController> _spawnedTiles = new List<TileController>();
        private bool _isSpawning = false;
        private bool _hasSpawned = false;

        public List<TileController> SpawnedTiles => _spawnedTiles;
        public bool IsSpawning => _isSpawning;
        public bool HasSpawned => _hasSpawned;

        public event System.Action OnBoardSpawned;

        private void Awake()
        {
            if (_patternManager == null)
                _patternManager = FindObjectOfType<PatternManager>();

            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();
        }

        // Removed automatic spawning in Start() - board now spawns only when SpawnBoard() is called

        /// <summary>
        /// Spawns the complete 9×9 grid of tiles.
        /// Called by GameStarter when Start button is pressed.
        /// </summary>
        public void SpawnBoard()
        {
            // Prevent duplicate spawning
            if (_hasSpawned)
            {
                Debug.LogWarning("[BoardSpawner] Board has already been spawned. Ignoring duplicate spawn request.");
                return;
            }

            if (_isSpawning)
            {
                Debug.LogWarning("[BoardSpawner] Board is already spawning!");
                return;
            }

#if UNITY_ADDRESSABLES
            if (_tilePrefabReference == null)
            {
                Debug.LogError("[BoardSpawner] Tile prefab reference is not assigned!");
                return;
            }
#else
            if (_tilePrefab == null)
            {
                Debug.LogError("[BoardSpawner] Tile prefab is not assigned!");
                return;
            }
#endif

            StartCoroutine(SpawnBoardCoroutine());
        }

        /// <summary>
        /// Coroutine that spawns tiles using Addressables or regular prefab instantiation.
        /// </summary>
        private IEnumerator SpawnBoardCoroutine()
        {
            _isSpawning = true;
            _spawnedTiles.Clear();

            // Calculate grid bounds for centering at origin (0,0)
            float totalSize = (_gridSize - 1) * _spacing;
            Vector2 centerOffset = new Vector2(-totalSize / 2f, -totalSize / 2f);

            int tileIndex = 0;

            for (int row = 0; row < _gridSize; row++)
            {
                for (int col = 0; col < _gridSize; col++)
                {
                    GameObject tileObj = null;

#if UNITY_ADDRESSABLES
                    // Load tile prefab using Addressables
                    AsyncOperationHandle<GameObject> handle = _tilePrefabReference.InstantiateAsync();
                    yield return handle;

                    if (handle.Status == AsyncOperationStatus.Succeeded)
                    {
                        tileObj = handle.Result;
                    }
                    else
                    {
                        Debug.LogError($"Failed to load tile prefab: {handle.OperationException}");
                        continue;
                    }
#else
                    // Instantiate regular prefab
                    tileObj = Instantiate(_tilePrefab);
                    yield return null; // Allow one frame for instantiation
#endif

                    if (tileObj != null)
                    {
                        tileObj.transform.SetParent(transform);
                        
                        // Calculate position - centered at origin (0,0)
                        // Formula: spawnPosition = (x * Spacing, y * Spacing) + centerOffset
                        Vector3 position = new Vector3(
                            col * _spacing + centerOffset.x,
                            row * _spacing + centerOffset.y,
                            0f
                        );
                        tileObj.transform.position = position;

                        // Get TileController component
                        TileController tileController = tileObj.GetComponent<TileController>();
                        if (tileController == null)
                        {
                            tileController = tileObj.AddComponent<TileController>();
                        }

                        // Assign random neon color
                        Color randomColor = _neonColors[Random.Range(0, _neonColors.Length)];

                        // Initialize tile
                        tileController.Initialize(tileIndex, randomColor);

                        // Debug report after initialization
                        tileController.DebugReportIndex();

                        // Register with PatternManager
                        if (_patternManager != null)
                        {
                            _patternManager.RegisterTile(tileController);
                        }

                        _spawnedTiles.Add(tileController);
                        tileIndex++;
                    }
                }
            }

            _isSpawning = false;
            _hasSpawned = true;

            // Initialize BoardVisualsController with the tile list
            if (_visualsController != null)
            {
                _visualsController.Initialize(_spawnedTiles);
                Debug.Log("[BoardSpawner] BoardVisualsController initialized with tile list.");
            }
            else
            {
                Debug.LogWarning("[BoardSpawner] BoardVisualsController not found. Visual feedback may not work.");
            }

            // Apply volume settings to all tiles
            foreach (var tile in _spawnedTiles)
            {
                if (tile != null && tile.TileAudio != null)
                {
                    tile.TileAudio.ApplyVolume();
                }
            }

            OnBoardSpawned?.Invoke();

            Debug.Log($"[BoardSpawner] Board spawned. Total tiles: {_spawnedTiles.Count}");

            // Full tile index report
            Debug.Log("[BoardSpawner] Full tile index report:");
            foreach (var tile in _spawnedTiles)
            {
                if (tile != null)
                {
                    Debug.Log($"Tile index={tile.TileIndex}, position={tile.transform.position}");
                }
            }
        }

        /// <summary>
        /// Destroys all spawned tiles and clears the board.
        /// </summary>
        public void ClearBoard()
        {
            foreach (TileController tile in _spawnedTiles)
            {
                if (tile != null && tile.gameObject != null)
                {
#if UNITY_ADDRESSABLES
                    Addressables.ReleaseInstance(tile.gameObject);
#else
                    Destroy(tile.gameObject);
#endif
                }
            }

            _spawnedTiles.Clear();
        }

        /// <summary>
        /// Sets the tile prefab reference (for runtime assignment).
        /// </summary>
#if UNITY_ADDRESSABLES
        public void SetTilePrefabReference(AssetReference prefabReference)
        {
            _tilePrefabReference = prefabReference;
        }
#else
        public void SetTilePrefab(GameObject prefab)
        {
            _tilePrefab = prefab;
        }
#endif
    }
}

