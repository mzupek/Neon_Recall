using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Config;
using NeonRecall.Game.Rhythm;
using NeonRecall.Game.Tiles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Game.Board
{
    /// <summary>
    /// Handles tile-shuffle board transitions and world title displays.
    /// Auto-loads config from Resources if not assigned.
    /// </summary>
    public class BoardTransitionController : MonoBehaviour
    {
        private BoardTransitionConfig _config;
        private Transform _boardTransform;
        private TextMeshProUGUI _worldTitleText;
        private CanvasGroup _worldTitleCanvasGroup;

        private static BoardTransitionController _instance;
        public static BoardTransitionController Instance => _instance;
        
        /// <summary>
        /// Public access to config for other systems (e.g. EndlessArcadeMode checking useCompactBanner).
        /// </summary>
        public BoardTransitionConfig Config => _config;

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            LoadConfig();
        }

        private void LoadConfig()
        {
            _config = Resources.Load<BoardTransitionConfig>("BoardTransitionConfig_Default");
            if (_config == null)
            {
                Debug.LogWarning("[BoardTransitionController] Config not found in Resources, using defaults");
                _config = ScriptableObject.CreateInstance<BoardTransitionConfig>();
            }
        }

        /// <summary>
        /// Sets the board transform for transitions.
        /// </summary>
        public void SetBoardTransform(Transform boardTransform)
        {
            _boardTransform = boardTransform;
        }

        /// <summary>
        /// Performs a level transition with tile-shuffle animation.
        /// ALWAYS plays, even when board doesn't change (quick reshuffle).
        /// Blocks until complete, staggered on beat subdivisions when BeatClock available.
        /// </summary>
        public IEnumerator PerformLevelTransition(System.Action duringTransition, bool isWorldChange = false, bool sameBoard = false)
        {
            if (!_config.enableTransitions || _boardTransform == null)
            {
                // Instant transition
                duringTransition?.Invoke();
                yield break;
            }

            var boardSpawner = _boardTransform.GetComponent<BoardSpawner>();
            if (boardSpawner == null)
            {
                Debug.LogWarning("[BoardTransitionController] No BoardSpawner found on board transform");
                duringTransition?.Invoke();
                yield break;
            }

            // Scatter out old tiles
            var oldTiles = new List<TileController>(boardSpawner.SpawnedTiles);
            float scatterDistance = _config.scatterDistance;
            if (isWorldChange && _config.enableWorldShuffleBoost)
            {
                scatterDistance *= _config.worldScatterMultiplier;
            }

            yield return ScatterTiles(oldTiles, scatterDistance);

            // Spawn new board while tiles are scattered
            duringTransition?.Invoke();
            
            // Wait one frame for spawn coroutine to start
            yield return null;
            
            // Wait for board spawn to complete
            while (boardSpawner.IsSpawning || !boardSpawner.HasSpawned)
            {
                yield return null;
            }

            // Fly in new tiles staggered
            var newTiles = new List<TileController>(boardSpawner.SpawnedTiles);
            yield return FlyInTiles(newTiles, scatterDistance);
        }

        /// <summary>
        /// Scatters tiles outward to random offsets, fading and shrinking them.
        /// </summary>
        private IEnumerator ScatterTiles(List<TileController> tiles, float distance)
        {
            if (tiles == null || tiles.Count == 0)
            {
                yield break;
            }

            // Store original positions and assign random scatter directions
            var originalPositions = new List<Vector3>();
            var scatterDirections = new List<Vector2>();
            
            foreach (var tile in tiles)
            {
                if (tile != null)
                {
                    originalPositions.Add(tile.transform.localPosition);
                    scatterDirections.Add(Random.insideUnitCircle.normalized);
                }
                else
                {
                    originalPositions.Add(Vector3.zero);
                    scatterDirections.Add(Vector2.zero);
                }
            }

            float elapsed = 0f;
            while (elapsed < _config.scatterDuration)
            {
                elapsed += Time.deltaTime;
                float t = _config.shuffleEasing.Evaluate(elapsed / _config.scatterDuration);

                for (int i = 0; i < tiles.Count; i++)
                {
                    if (tiles[i] != null)
                    {
                        Vector3 offset = scatterDirections[i] * distance * t;
                        tiles[i].transform.localPosition = originalPositions[i] + offset;
                        
                        // Fade and shrink
                        tiles[i].transform.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.3f, t);
                        var spriteRenderer = tiles[i].GetComponent<SpriteRenderer>();
                        if (spriteRenderer != null)
                        {
                            Color color = spriteRenderer.color;
                            color.a = 1f - t;
                            spriteRenderer.color = color;
                        }
                    }
                }

                yield return null;
            }

            // Hide tiles completely
            foreach (var tile in tiles)
            {
                if (tile != null)
                {
                    tile.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Flies in tiles from scattered off-board positions, staggered on beat subdivisions.
        /// </summary>
        private IEnumerator FlyInTiles(List<TileController> tiles, float distance)
        {
            if (tiles == null || tiles.Count == 0)
            {
                yield break;
            }

            // Disable input on all tiles during transition
            foreach (var tile in tiles)
            {
                if (tile != null)
                {
                    tile.SetInputEnabled(false);
                }
            }

            // Store target positions and assign random start directions
            var targetPositions = new List<Vector3>();
            var startDirections = new List<Vector2>();
            
            foreach (var tile in tiles)
            {
                if (tile != null)
                {
                    targetPositions.Add(tile.transform.localPosition);
                    startDirections.Add(Random.insideUnitCircle.normalized);
                    
                    // Start from off-board position
                    Vector3 startOffset = startDirections[startDirections.Count - 1] * distance;
                    tile.transform.localPosition = targetPositions[targetPositions.Count - 1] + startOffset;
                    tile.transform.localScale = Vector3.one * 0.3f;
                    
                    // Set to fully transparent
                    var spriteRenderer = tile.GetComponent<SpriteRenderer>();
                    if (spriteRenderer != null)
                    {
                        Color color = spriteRenderer.color;
                        color.a = 0f;
                        spriteRenderer.color = color;
                    }
                }
                else
                {
                    targetPositions.Add(Vector3.zero);
                    startDirections.Add(Vector2.zero);
                }
            }

            // Check for BeatClock for beat-synced stagger
            BeatClock beatClock = FindAnyObjectByType<BeatClock>();
            float stagger = _config.staggerDelay;
            
            if (beatClock != null && beatClock.IsRunning)
            {
                // Use beat subdivisions (e.g., 16th notes)
                stagger = beatClock.BeatInterval / 4f;
            }

            // Animate tiles in with stagger
            int tilesComplete = 0;
            float[] tileStartTimes = new float[tiles.Count];
            
            for (int i = 0; i < tiles.Count; i++)
            {
                tileStartTimes[i] = i * stagger;
            }

            float elapsed = 0f;
            float maxDuration = tileStartTimes[tiles.Count - 1] + _config.flyInDuration;
            
            while (elapsed < maxDuration)
            {
                elapsed += Time.deltaTime;

                for (int i = 0; i < tiles.Count; i++)
                {
                    if (tiles[i] != null)
                    {
                        float tileElapsed = elapsed - tileStartTimes[i];
                        if (tileElapsed < 0f)
                        {
                            continue; // Not started yet
                        }

                        float t = Mathf.Clamp01(tileElapsed / _config.flyInDuration);
                        float easedT = _config.shuffleEasing.Evaluate(t);

                        Vector3 startPos = targetPositions[i] + (Vector3)(startDirections[i] * distance);
                        tiles[i].transform.localPosition = Vector3.Lerp(startPos, targetPositions[i], easedT);
                        tiles[i].transform.localScale = Vector3.Lerp(Vector3.one * 0.3f, Vector3.one, easedT);
                        
                        var spriteRenderer = tiles[i].GetComponent<SpriteRenderer>();
                        if (spriteRenderer != null)
                        {
                            Color color = spriteRenderer.color;
                            color.a = easedT;
                            spriteRenderer.color = color;
                        }

                        if (t >= 1f && tileElapsed - Time.deltaTime < _config.flyInDuration)
                        {
                            tilesComplete++;
                        }
                    }
                }

                yield return null;
            }

            // Ensure all tiles are at target positions
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] != null)
                {
                    tiles[i].transform.localPosition = targetPositions[i];
                    tiles[i].transform.localScale = Vector3.one;
                    
                    var spriteRenderer = tiles[i].GetComponent<SpriteRenderer>();
                    if (spriteRenderer != null)
                    {
                        Color color = spriteRenderer.color;
                        color.a = 1f;
                        spriteRenderer.color = color;
                    }
                    
                    // Re-enable input
                    tiles[i].SetInputEnabled(true);
                }
            }
        }

        /// <summary>
        /// Displays the world title with fade in/hold/fade out.
        /// </summary>
        public IEnumerator ShowWorldTitle(string title, Color color)
        {
            if (_worldTitleText == null)
            {
                CreateWorldTitleUI();
            }

            if (_worldTitleText == null || _worldTitleCanvasGroup == null)
            {
                yield break;
            }

            _worldTitleText.text = title;
            _worldTitleText.color = color;

            // Fade in
            float elapsed = 0f;
            while (elapsed < 0.3f)
            {
                elapsed += Time.deltaTime;
                _worldTitleCanvasGroup.alpha = Mathf.Clamp01(elapsed / 0.3f);
                yield return null;
            }

            _worldTitleCanvasGroup.alpha = 1f;

            // Hold
            yield return new WaitForSeconds(_config.worldTitleDuration);

            // Fade out
            elapsed = 0f;
            while (elapsed < 0.3f)
            {
                elapsed += Time.deltaTime;
                _worldTitleCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / 0.3f);
                yield return null;
            }

            _worldTitleCanvasGroup.alpha = 0f;
        }

        private void CreateWorldTitleUI()
        {
            // Find or create canvas
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("WorldTitleCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 900;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }

            GameObject titleObj = new GameObject("WorldTitle");
            titleObj.transform.SetParent(canvas.transform, false);

            _worldTitleCanvasGroup = titleObj.AddComponent<CanvasGroup>();
            _worldTitleCanvasGroup.alpha = 0f;

            RectTransform rect = titleObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(800, 200);

            _worldTitleText = titleObj.AddComponent<TextMeshProUGUI>();
            _worldTitleText.fontSize = 72;
            _worldTitleText.fontStyle = FontStyles.Bold;
            _worldTitleText.alignment = TextAlignmentOptions.Center;
            _worldTitleText.color = Color.white;
        }
    }
}
