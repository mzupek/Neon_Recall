using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Config;
using NeonRecall.Game.Rhythm;
using NeonRecall.Game.Tiles;
using NeonRecall.Progression;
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

        // Each tile's resting position/scale as laid out by BoardSpawner.
        // Animations always return tiles here, so they never drift or shrink.
        private readonly Dictionary<TileController, Vector3> _homePos = new Dictionary<TileController, Vector3>();
        private readonly Dictionary<TileController, Vector3> _homeScale = new Dictionary<TileController, Vector3>();

        private void RecordHome(TileController tile)
        {
            if (tile == null || _homePos.ContainsKey(tile)) return;
            _homePos[tile] = tile.transform.localPosition;
            _homeScale[tile] = tile.transform.localScale;
        }

        // Hide by turning off renderers and 2D lights only. Deactivating the GameObject
        // would unregister the tile from PatternManager ("No tiles registered!").
        private static void SetTileVisible(TileController tile, bool visible)
        {
            if (tile == null) return;
            foreach (var r in tile.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
            foreach (var l in tile.GetComponentsInChildren<UnityEngine.Rendering.Universal.Light2D>(true)) l.enabled = visible;
        }

        private void PruneHomes()
        {
            var dead = new List<TileController>();
            foreach (var k in _homePos.Keys) if (k == null) dead.Add(k);
            foreach (var k in dead) { _homePos.Remove(k); _homeScale.Remove(k); }
        }

        /// <summary>
        /// Waits for the board to finish spawning, then hides every tile (inactive, untappable)
        /// so nothing is visible until the level's fly-in. Layouts stay a surprise.
        /// </summary>
        public IEnumerator HideBoardTiles()
        {
            if (_boardTransform == null) yield break;
            var boardSpawner = _boardTransform.GetComponent<BoardSpawner>();
            if (boardSpawner == null) yield break;
            while (boardSpawner.IsSpawning || !boardSpawner.HasSpawned) yield return null;
            PruneHomes();
            foreach (var tile in boardSpawner.SpawnedTiles)
            {
                if (tile == null) continue;
                RecordHome(tile);
                tile.SetInputEnabled(false);
                SetTileVisible(tile, false);
            }
        }

        /// <summary>
        /// Runs countdown, then initial fly-in with dialog sequence on BoardTransitionController (active host).
        /// Called from GameModeController before it becomes inactive.
        /// Sequence: Countdown → Dialog → World title → Fly tiles in → Start round callback
        /// </summary>
        public IEnumerator RunCountdownThenInitialFlyIn(UI.CountdownController countdownController, System.Action onComplete, bool isWorldStart, int level, WorldData world, bool campaignComplete, LevelModifierType modifier)
        {
            // 0. Tiles hidden until the level starts
            yield return HideBoardTiles();

            // 1. Run countdown
            bool countdownComplete = false;
            countdownController.StartCountdown(() => countdownComplete = true);
            
            // Wait for countdown to finish
            float timeout = 10f;
            while (!countdownComplete && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            
            // 2-5. Show dialog, world title, fly in tiles, start round
            yield return RunInitialFlyInThenRound(onComplete, isWorldStart, level, world, campaignComplete, modifier);
        }

        /// <summary>
        /// Runs initial fly-in with dialog sequence on BoardTransitionController (active host).
        /// Called from GameModeController after countdown.
        /// Sequence: Show dialog → Dialog fades → Fly tiles in → Start round callback
        /// </summary>
        public IEnumerator RunInitialFlyInThenRound(System.Action onComplete, bool isWorldStart, int level, WorldData world, bool campaignComplete, LevelModifierType modifier)
        {
            // 0. Tiles hidden until the dialog has faded
            yield return HideBoardTiles();

            // 1. Show and wait for level dialog (intro card or compact banner)
            bool useCompactBanner = _config != null && _config.useCompactBanner;
            
            if (!useCompactBanner)
            {
                // Full-screen intro card
                var levelIntro = UI.LevelIntroController.GetOrCreate();
                if (levelIntro != null && world != null)
                {
                    bool introDone = false;
                    
                    if (campaignComplete)
                    {
                        levelIntro.ShowIntro(
                            "CAMPAIGN COMPLETE!",
                            "ENDLESS MODE - THE HIGH SCORE CHASE NEVER STOPS",
                            new Color(1f, 0.85f, 0.2f),
                            world,
                            () => introDone = true);
                    }
                    else if (modifier != LevelModifierType.None)
                    {
                        levelIntro.ShowIntro(
                            $"LEVEL {level}",
                            $"{LevelModifierInfo.DisplayName(modifier)} - {LevelModifierInfo.Tagline(modifier)}",
                            LevelModifierInfo.AccentColor(modifier),
                            world,
                            () => introDone = true);
                    }
                    else
                    {
                        levelIntro.ShowIntro(level, world, () => introDone = true);
                    }
                    
                    // Wait for intro to complete
                    float timeout = 10f;
                    while (!introDone && timeout > 0f)
                    {
                        timeout -= Time.deltaTime;
                        yield return null;
                    }
                }
            }
            // If using compact banner, skip it at run start (will show after tiles fly in)
            
            // 2. Show world title if world start (BEFORE tiles fly in, never overlap)
            if (isWorldStart && world != null)
            {
                Color worldColor = new Color(1f, 0.4f, 0.9f);
                yield return ShowWorldTitle($"WORLD {level / 6 + 1}", worldColor);
            }
            
            // 3. Fly tiles in
            yield return PerformInitialFlyIn(isWorldStart);
            
            // 4. Show compact banner AFTER tiles land (if enabled)
            if (useCompactBanner)
            {
                var compactBanner = UI.CompactLevelBanner.GetOrCreate();
                if (compactBanner != null)
                {
                    string title;
                    string subtitle = "";
                    Color color = Color.white;
                    
                    if (campaignComplete)
                    {
                        title = "CAMPAIGN COMPLETE!";
                        subtitle = "ENDLESS MODE UNLOCKED";
                        color = new Color(1f, 0.85f, 0.2f);
                    }
                    else if (modifier != LevelModifierType.None)
                    {
                        title = $"LEVEL {level}";
                        subtitle = $"{LevelModifierInfo.DisplayName(modifier)}";
                        color = LevelModifierInfo.AccentColor(modifier);
                    }
                    else
                    {
                        title = $"LEVEL {level}";
                        if (isWorldStart && world != null)
                        {
                            subtitle = world.WorldName.ToUpperInvariant();
                        }
                        color = isWorldStart ? new Color(1f, 0.4f, 0.9f) : Color.white;
                    }
                    
                    compactBanner.ShowBanner(title, subtitle, color);
                }
            }
            
            // 5. Complete - start round
            onComplete?.Invoke();
        }

        /// <summary>
        /// Performs initial fly-in for the first board at run/world start.
        /// Ensures tiles are hidden off-screen first, then flies them in.
        /// Call this AFTER dialog fades out.
        /// </summary>
        public IEnumerator PerformInitialFlyIn(bool isWorldStart = false)
        {
            if (!_config.enableTransitions || _boardTransform == null)
            {
                yield break;
            }

            var boardSpawner = _boardTransform.GetComponent<BoardSpawner>();
            if (boardSpawner == null)
            {
                yield break;
            }

            // Wait for board to spawn if needed
            while (boardSpawner.IsSpawning || !boardSpawner.HasSpawned)
            {
                yield return null;
            }

            // Get tiles and hide them off-screen first
            var tiles = new List<TileController>(boardSpawner.SpawnedTiles);
            float scatterDistance = _config.scatterDistance;
            if (isWorldStart && _config.enableWorldShuffleBoost)
            {
                scatterDistance *= _config.worldScatterMultiplier;
            }

            // Make sure tiles are hidden and their home layout is recorded
            yield return HideBoardTiles();

            // Now fly them in
            yield return FlyInTiles(tiles, scatterDistance);
        }

        /// <summary>
        /// Performs a level transition with tile-shuffle animation.
        /// ALWAYS plays, even when board doesn't change (quick reshuffle).
        /// Blocks until complete, staggered on beat subdivisions when BeatClock available.
        /// Call this AFTER dialog fades out.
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

            // Show world title BEFORE tiles fly in (for world changes)
            if (isWorldChange)
            {
                // Calculate world number from context (EndlessArcadeMode will have set this)
                var endlessMode = FindAnyObjectByType<NeonRecall.Game.Modes.EndlessArcadeMode>();
                if (endlessMode != null)
                {
                    int worldNum = (endlessMode.CurrentLevel / 6) + 1;
                    Color worldColor = new Color(1f, 0.4f, 0.9f);
                    yield return ShowWorldTitle($"WORLD {worldNum}", worldColor);
                }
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
                    RecordHome(tile);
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
                        Vector3 home = _homeScale.TryGetValue(tiles[i], out var hs) ? hs : tiles[i].transform.localScale;
                        tiles[i].transform.localScale = Vector3.Lerp(home, home * 0.3f, t);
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
                    SetTileVisible(tile, false);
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

            // Store target positions AND SCALES (BoardSpawner sets specific scale for screen-fill)
            var targetPositions = new List<Vector3>();
            var targetScales = new List<Vector3>();
            var startDirections = new List<Vector2>();
            
            foreach (var tile in tiles)
            {
                if (tile != null)
                {
                    SetTileVisible(tile, true);
                    targetPositions.Add(_homePos.TryGetValue(tile, out var hp) ? hp : tile.transform.localPosition);
                    targetScales.Add(_homeScale.TryGetValue(tile, out var hsc) ? hsc : tile.transform.localScale);
                    startDirections.Add(Random.insideUnitCircle.normalized);
                    
                    // Start from off-board position
                    Vector3 startOffset = startDirections[startDirections.Count - 1] * distance;
                    tile.transform.localPosition = targetPositions[targetPositions.Count - 1] + startOffset;
                    tile.transform.localScale = targetScales[targetScales.Count - 1] * 0.3f; // Scale down from target
                    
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
                    targetScales.Add(Vector3.one);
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
                        
                        // Lerp from 30% of target scale to full target scale (preserves BoardSpawner sizing)
                        Vector3 startScale = targetScales[i] * 0.3f;
                        tiles[i].transform.localScale = Vector3.Lerp(startScale, targetScales[i], easedT);
                        
                        var spriteRenderer = tiles[i].GetComponent<SpriteRenderer>();
                        if (spriteRenderer != null)
                        {
                            Color color = spriteRenderer.color;
                            color.a = easedT;
                            spriteRenderer.color = color;
                        }
                    }
                }

                yield return null;
            }

            // Ensure all tiles are at target positions and scales
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i] != null)
                {
                    tiles[i].transform.localPosition = targetPositions[i];
                    tiles[i].transform.localScale = targetScales[i]; // Restore exact target scale
                    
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
