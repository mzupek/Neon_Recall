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

        [Header("Board Container Settings")]
        [SerializeField] private bool _fillScreen = true; // Board fills screen, tiles scale to fit
        [SerializeField] private float _screenPaddingPercent = 0.05f; // 5% padding on all sides (reduced for better fill)
        [SerializeField] private float _spacingPercent = 0.03f; // 3% spacing between tiles (relative to tile size)
        
        [Header("Legacy Fixed Container (Optional - if fillScreen is false)")]
        [SerializeField] private bool _useFixedContainer = false;
        [SerializeField] private float _fixedBoardWidth = 10f;
        [SerializeField] private float _fixedBoardHeight = 10f;
        [SerializeField] private float _padding = 0.5f;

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
        /// Spawns the grid of tiles with configurable size.
        /// Called by GameStarter when Start button is pressed.
        /// </summary>
        /// <param name="gridSize">Grid size (3-9). If not provided, uses serialized _gridSize.</param>
        public void SpawnBoard(int? gridSize = null)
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

            // Use provided gridSize or fall back to serialized value
            if (gridSize.HasValue)
            {
                _gridSize = Mathf.Clamp(gridSize.Value, 3, 9);
            }

            StartCoroutine(SpawnBoardCoroutine());
        }

        /// <summary>
        /// Coroutine that spawns tiles using Addressables or regular prefab instantiation.
        /// Board fills screen, tiles scale to fit within the fixed board area.
        /// </summary>
        private IEnumerator SpawnBoardCoroutine()
        {
            _isSpawning = true;
            _spawnedTiles.Clear();

            Debug.Log($"[BoardSpawner] Spawning {_gridSize}×{_gridSize} grid");

            float tileScale = 1f;
            Vector2 centerOffset = Vector2.zero;
            float actualSpacing = _spacing;

            if (_fillScreen)
            {
                // Get camera to calculate screen bounds
                Camera mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    mainCamera = FindObjectOfType<Camera>();
                }

                if (mainCamera != null && mainCamera.orthographic)
                {
                    // Calculate available screen space (in world units)
                    // Use Screen dimensions for more accurate iOS device handling
                    float screenAspect = (float)Screen.width / Screen.height;
                    float orthoHeight = mainCamera.orthographicSize * 2f;
                    float orthoWidth = orthoHeight * screenAspect;
                    
                    // Ensure we're using the actual camera aspect if it differs
                    if (Mathf.Abs(mainCamera.aspect - screenAspect) > 0.01f)
                    {
                        Debug.Log($"[BoardSpawner] Screen aspect ({screenAspect:F3}) differs from camera aspect ({mainCamera.aspect:F3}). Using screen aspect.");
                    }

                    // Apply padding
                    float paddingWidth = orthoWidth * _screenPaddingPercent;
                    float paddingHeight = orthoHeight * _screenPaddingPercent;
                    float availableWidth = orthoWidth - (paddingWidth * 2f);
                    float availableHeight = orthoHeight - (paddingHeight * 2f);

                    // Calculate tile size to fit grid
                    // Formula: availableSpace = (gridSize * tileSize) + ((gridSize - 1) * spacing)
                    // spacing = tileSize * spacingPercent (spacing is gap between tiles)
                    // So: availableSpace = gridSize * tileSize + (gridSize - 1) * tileSize * spacingPercent
                    //     availableSpace = tileSize * (gridSize + (gridSize - 1) * spacingPercent)
                    float widthFactor = _gridSize + ((_gridSize - 1) * _spacingPercent);
                    float heightFactor = _gridSize + ((_gridSize - 1) * _spacingPercent);
                    
                    float tileWidth = availableWidth / widthFactor;
                    float tileHeight = availableHeight / heightFactor;
                    tileScale = Mathf.Min(tileWidth, tileHeight); // Keep tiles square

                    // Calculate actual spacing (gap between tiles) in world units
                    actualSpacing = tileScale * _spacingPercent;

                    // Center grid at origin
                    // Total size = gridSize tiles + (gridSize - 1) gaps
                    float totalWidth = (_gridSize * tileScale) + ((_gridSize - 1) * actualSpacing);
                    float totalHeight = (_gridSize * tileScale) + ((_gridSize - 1) * actualSpacing);
                    centerOffset = new Vector2(-totalWidth / 2f, -totalHeight / 2f);

                    Debug.Log($"[BoardSpawner] Screen-fill mode: Screen={orthoWidth:F2}×{orthoHeight:F2}, " +
                             $"Available={availableWidth:F2}×{availableHeight:F2}, " +
                             $"Tile scale={tileScale:F2}, Spacing={actualSpacing:F2}");
                }
                else
                {
                    Debug.LogWarning("[BoardSpawner] Cannot fill screen - no orthographic camera found. Using default spacing.");
                    float totalSize = (_gridSize - 1) * _spacing;
                    centerOffset = new Vector2(-totalSize / 2f, -totalSize / 2f);
                }
            }
            else if (_useFixedContainer)
            {
                // Legacy fixed container mode
                float availableWidth = _fixedBoardWidth - (_padding * 2f);
                float availableHeight = _fixedBoardHeight - (_padding * 2f);
                float totalWidthFactor = _gridSize + ((_gridSize - 1) * _spacing);
                float totalHeightFactor = _gridSize + ((_gridSize - 1) * _spacing);
                float maxTileWidth = availableWidth / totalWidthFactor;
                float maxTileHeight = availableHeight / totalHeightFactor;
                tileScale = Mathf.Min(maxTileWidth, maxTileHeight);
                actualSpacing = _spacing * tileScale;
                
                float totalSize = (_gridSize - 1) * actualSpacing;
                centerOffset = new Vector2(-totalSize / 2f, -totalSize / 2f);
                
                Debug.Log($"[BoardSpawner] Using fixed container scaling. Tile scale: {tileScale}");
            }
            else
            {
                // Original centering logic: center grid at origin (0,0)
                float totalSize = (_gridSize - 1) * _spacing;
                centerOffset = new Vector2(-totalSize / 2f, -totalSize / 2f);
            }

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
                        
                        // Position tiles: centerOffset positions top-left corner of grid
                        // Each tile center = centerOffset + col * (tileSize + spacing) + tileSize/2
                        float tileCenterOffset = tileScale / 2f;
                        Vector3 position = new Vector3(
                            centerOffset.x + (col * (tileScale + actualSpacing)) + tileCenterOffset,
                            centerOffset.y + (row * (tileScale + actualSpacing)) + tileCenterOffset,
                            0f
                        );
                        tileObj.transform.position = position;

                        // Apply scaling if calculated
                        if (tileScale != 1f)
                        {
                            tileObj.transform.localScale = Vector3.one * tileScale;
                        }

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

            // Update camera to fit the board if fillScreen is enabled
            if (_fillScreen)
            {
                UpdateCameraToFitBoard(tileScale, actualSpacing);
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
        /// Resets spawn state to allow respawning.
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
            _hasSpawned = false;
            _isSpawning = false;

            Debug.Log("[BoardSpawner] Board cleared and reset.");
        }

        /// <summary>
        /// Updates camera orthographic size to fit the spawned board.
        /// </summary>
        private void UpdateCameraToFitBoard(float tileScale, float spacing)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera == null)
            {
                mainCamera = FindObjectOfType<Camera>();
            }

            if (mainCamera != null && mainCamera.orthographic)
            {
                // Calculate total board size
                float totalWidth = (_gridSize * tileScale) + ((_gridSize - 1) * spacing);
                float totalHeight = (_gridSize * tileScale) + ((_gridSize - 1) * spacing);

                // Add padding
                float padding = totalWidth * _screenPaddingPercent;
                float boardWidthWithPadding = totalWidth + (padding * 2f);
                float boardHeightWithPadding = totalHeight + (padding * 2f);

                // Calculate required orthographic size
                // Use Screen dimensions for more accurate iOS device handling
                float screenAspect = (float)Screen.width / Screen.height;
                float verticalSize = boardHeightWithPadding / 2f;
                float horizontalSize = (boardWidthWithPadding / 2f) / screenAspect;

                // Use the larger to ensure board fits
                mainCamera.orthographicSize = Mathf.Max(verticalSize, horizontalSize);
                
                Debug.Log($"[BoardSpawner] Screen resolution: {Screen.width}×{Screen.height}, Aspect: {screenAspect:F3}");

                Debug.Log($"[BoardSpawner] Camera adjusted: orthoSize={mainCamera.orthographicSize:F2}, " +
                         $"board={totalWidth:F2}×{totalHeight:F2}");
            }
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

