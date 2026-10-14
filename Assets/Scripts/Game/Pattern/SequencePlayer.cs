using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Rhythm;
using NeonRecall.Game.Tiles;
using NeonRecall.Game.Visuals;
using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Plays back pattern sequences using beat-locked or fixed timing.
    /// Makes pattern callout visually obvious with configurable pulse duration and pauses.
    /// Supports beat subdivision for difficulty scaling (whole beats, half beats, etc.)
    /// </summary>
    public class SequencePlayer : MonoBehaviour
    {
        [Header("Playback Mode")]
        [Tooltip("Enable beat-locked playback (requires BeatClock in AudioManager)")]
        [SerializeField] private bool _useBeatSync = true;
        [Tooltip("Beat subdivision: 1 = whole beats, 2 = half beats, 4 = quarter beats")]
        [SerializeField] private int _beatSubdivision = 1;
        
        [Header("References")]
        [SerializeField] private BoardVisualsController _visualsController;
        [SerializeField] private TileHighlight _highlightPrefab;
        [Header("Fixed Timing (fallback when beat sync disabled)")]
        [SerializeField] private float _playbackSpeed = 1f;
        [Tooltip("Pause after WATCH appears before the first tile pulses, so playback doesn't take the player by surprise.")]
        [SerializeField] private float preSequenceDelay = 1.0f;
        [SerializeField] private float pulseDuration = 0.45f;
        [SerializeField] private float pauseBetweenSteps = 0.25f;
        [SerializeField] private float pulsePauseDuration = 0.15f;

        private bool _isPlaying = false;
        private List<TileController> _tiles;
        private TileHighlight _highlightInstance;
        private TileController _previousTile = null; // Track previous tile for path visualization

        // Decoy modifier: off-palette fake flashes mixed into playback (never part of
        // the pattern). The color is set per world to contrast with the real pulses.
        private bool _decoysEnabled = false;
        private Color _decoyColor = new Color(0.45f, 0.47f, 0.52f, 1f);

        public bool IsPlaying => _isPlaying;
        public float PlaybackSpeed => _playbackSpeed;
        public bool UseBeatSync => _useBeatSync;
        public int BeatSubdivision => _beatSubdivision;

        public event System.Action OnPlaybackComplete;
        
        /// <summary>
        /// Gets the current subscriber count for OnPlaybackComplete (for debugging).
        /// </summary>
        public int GetOnPlaybackCompleteSubscriberCount()
        {
            return OnPlaybackComplete?.GetInvocationList().Length ?? 0;
        }

        private void Awake()
        {
            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();

            // Instantiate highlight if prefab is assigned
            if (_highlightPrefab != null && _highlightInstance == null)
            {
                _highlightInstance = Instantiate(_highlightPrefab);
                _highlightInstance.gameObject.SetActive(true);
                Debug.Log("[SequencePlayer] Highlight instance created.");
            }
        }

        /// <summary>
        /// Sets the tile references for playback.
        /// </summary>
        public void SetTiles(List<TileController> tiles)
        {
            _tiles = tiles;
        }

        /// <summary>
        /// Plays back a sequence of tile indices with deterministic fixed timing.
        /// </summary>
        public void PlaySequence(List<int> tileIndices, List<TileController> allTiles)
        {
            // CRITICAL FIX: Use internal _tiles list if allTiles is empty or null
            // This handles cases where PatternManager._allTiles is empty but SequencePlayer._tiles still has references
            if (allTiles == null || allTiles.Count == 0)
            {
                if (_tiles != null && _tiles.Count > 0)
                {
                    Debug.LogWarning($"[SequencePlayer] allTiles parameter is empty ({allTiles?.Count ?? 0} tiles), using internal _tiles list ({_tiles.Count} tiles) instead.");
                    allTiles = _tiles;
                }
                else
                {
                    // Last resort: Find tiles from the scene
                    Debug.LogWarning($"[SequencePlayer] Both allTiles ({allTiles?.Count ?? 0}) and internal _tiles ({_tiles?.Count ?? 0}) are empty. Searching scene for tiles...");
                    TileController[] sceneTiles = FindObjectsOfType<TileController>();
                    if (sceneTiles != null && sceneTiles.Length > 0)
                    {
                        allTiles = new List<TileController>(sceneTiles);
                        Debug.Log($"[SequencePlayer] Found {allTiles.Count} tiles in scene. Using them for playback.");
                        
                        // Update internal _tiles list for future use
                        _tiles = allTiles;
                    }
                    else
                    {
                        Debug.LogError($"[SequencePlayer] Cannot play sequence - all tile lists are empty and no tiles found in scene!");
                        return;
                    }
                }
            }
            
            // CRITICAL FIX: If _isPlaying is true, it means a previous playback was interrupted
            // (e.g., game was paused or playback was stopped). Stop any existing coroutines and reset to allow new playback.
            if (_isPlaying)
            {
                Debug.LogWarning("[SequencePlayer] _isPlaying is true - previous playback was interrupted. Stopping coroutines and resetting.");
                StopAllCoroutines(); // Stop any stuck coroutines
                _isPlaying = false; // Reset flag
            }
            
            // Also stop any running coroutines (even if _isPlaying is false, there might be paused coroutines)
            StopAllCoroutines();
            
            // Decide between beat-locked and fixed-time playback
            if (_useBeatSync)
            {
                StartCoroutine(PlaySequenceBeatLockedCoroutine(tileIndices, allTiles));
            }
            else
            {
                StartCoroutine(PlaySequenceFixedTimeCoroutine(tileIndices, allTiles));
            }
        }

        /// <summary>
        /// Coroutine that plays back the sequence locked to beats.
        /// Each tile flashes on a beat (or subdivision).
        /// </summary>
        private IEnumerator PlaySequenceBeatLockedCoroutine(List<int> tileIndices, List<TileController> allTiles)
        {
            _isPlaying = true;
            _previousTile = null;

            // Get BeatClock from AudioManager
            BeatClock beatClock = AudioManager.Instance?.BeatClock;
            if (beatClock == null || !beatClock.IsRunning)
            {
                Debug.LogWarning("[SequencePlayer] BeatClock not available or not running. Falling back to fixed-time playback.");
                yield return PlaySequenceFixedTimeCoroutine(tileIndices, allTiles);
                yield break;
            }

            // Wait for next downbeat (or next beat for short delays)
            float timeUntilNextBeat = beatClock.GetTimeUntilNextBeat();
            if (timeUntilNextBeat < 0.1f) timeUntilNextBeat += beatClock.BeatInterval;
            yield return new WaitForSeconds(timeUntilNextBeat);

            // Calculate beat interval accounting for subdivision
            float subdivisionInterval = beatClock.BeatInterval / _beatSubdivision;

            int stepIndex = 0;
            foreach (int tileIndex in tileIndices)
            {
                stepIndex++;
                
                // Find the tile
                TileController tile = allTiles.Find(t => t.TileIndex == tileIndex);
                
                if (tile != null)
                {
                    Debug.Log($"[SequencePlayer] Playing tile {tileIndex} at step {stepIndex}/{tileIndices.Count} (beat-locked).");
                    
                    // Pulse the active tile
                    tile.PlayPulse(_playbackSpeed);
                    tile.PlayNote();

                    // Dim all tiles except the active one
                    if (_visualsController != null)
                    {
                        yield return _visualsController.DimAllExcept(tile, 0.5f, subdivisionInterval * 0.5f);
                    }

                    // Show highlight on active tile
                    if (_highlightInstance != null)
                    {
                        if (!_highlightInstance.gameObject.activeSelf)
                        {
                            _highlightInstance.gameObject.SetActive(true);
                        }
                        _highlightInstance.SetTarget(tile.transform);
                        _highlightInstance.Show();
                        Debug.Log($"[SequencePlayer] Highlighting tile {tileIndex}");
                    }

                    _previousTile = tile;

                    // Wait for most of the beat subdivision (leave a small gap before next beat)
                    yield return new WaitForSeconds(subdivisionInterval * 0.7f);

                    // Hide highlight before next step
                    if (_highlightInstance != null)
                    {
                        _highlightInstance.Hide();
                    }

                    // Restore all tiles
                    if (_visualsController != null)
                    {
                        yield return _visualsController.RestoreAllTiles(subdivisionInterval * 0.2f);
                    }

                    // Wait for the beat subdivision to complete (sync to next beat)
                    float remainingTime = beatClock.GetTimeUntilNextBeat() % subdivisionInterval;
                    if (remainingTime > 0.01f)
                    {
                        yield return new WaitForSeconds(remainingTime);
                    }
                }
                else
                {
                    Debug.LogWarning($"[SequencePlayer] Tile {tileIndex} not found in tile list!");
                }
            }

            CleanupPlayback(allTiles);
            _isPlaying = false;
            OnPlaybackComplete?.Invoke();
        }

        /// <summary>
        /// Coroutine that plays back the sequence with fixed timing (original implementation).
        /// </summary>
        private IEnumerator PlaySequenceFixedTimeCoroutine(List<int> tileIndices, List<TileController> allTiles)
        {
            _isPlaying = true;
            _previousTile = null; // Reset for new playback

            // Give the player a beat to register the WATCH banner before the pattern starts
            if (preSequenceDelay > 0f)
            {
                yield return new WaitForSeconds(preSequenceDelay);
            }

            // Decoy modifier: fake gray flashes interleaved between real steps
            Dictionary<int, TileController> decoyPlan = BuildDecoyPlan(tileIndices, allTiles);

            // The speed ramp compresses the playback cadence: pulse and pause times are
            // divided by the multiplier (the tile pulse animation is sped up separately
            // via PlayPulse). Without this, band/endless/Speed Round ramps did nothing
            // to the rhythm. Clamped so a misconfigured speed can't zero the timing.
            float speed = Mathf.Max(0.5f, _playbackSpeed);
            float scaledPulseDuration = pulseDuration / speed;
            float scaledPulsePause = pulsePauseDuration / speed;
            float scaledStepPause = pauseBetweenSteps / speed;

            int stepIndex = 0;

            foreach (int tileIndex in tileIndices)
            {
                stepIndex++;
                
                // Find the tile
                TileController tile = allTiles.Find(t => t.TileIndex == tileIndex);
                
                if (tile != null)
                {
                    Debug.Log($"[SequencePlayer] Playing tile {tileIndex} at step {stepIndex}/{tileIndices.Count}.");
                    
                    // Pulse the active tile with enhanced visual feedback
                    tile.PlayPulse(_playbackSpeed);

                    // Play the tile's own note so playback sounds exactly like the player's tap
                    tile.PlayNote();

                    // Dim all tiles except the active one (non-blocking visual effect)
                    if (_visualsController != null)
                    {
                        yield return _visualsController.DimAllExcept(tile, 0.5f, 1f / speed);
                    }

                    // Show highlight on active tile (optional)
                    if (_highlightInstance != null)
                    {
                        // Ensure highlight GameObject is active (needed for coroutines)
                        if (!_highlightInstance.gameObject.activeSelf)
                        {
                            _highlightInstance.gameObject.SetActive(true);
                        }
                        _highlightInstance.SetTarget(tile.transform);
                        _highlightInstance.Show();
                        Debug.Log($"[SequencePlayer] Highlighting tile {tileIndex}");
                    }

                    // Path visualizer disabled - no connection lines or sounds
                    // Original code:
                    // if (_visualsController != null && 
                    //     _previousTile != null &&
                    //     _visualsController.ShouldShowPathVisualizer(tileIndices.Count))
                    // {
                    //     // Get timing config for delay
                    //     var timingConfig = _visualsController.GetPathTimingConfig();
                    //     yield return new WaitForSeconds(timingConfig.pathConnectionDelay);
                    //     
                    //     _visualsController.DrawNeonConnection(_previousTile, tile);
                    // }
                    
                    // Update previous tile for next iteration
                    _previousTile = tile;

                    yield return new WaitForSeconds(scaledPulseDuration);

                    // Hide highlight after pulse completes
                    if (_highlightInstance != null)
                    {
                        _highlightInstance.Hide();
                    }

                    // Restore all tiles to normal brightness
                    if (_visualsController != null)
                    {
                        yield return _visualsController.RestoreAllTiles(1f / speed);
                    }

                    yield return new WaitForSeconds(scaledPulsePause);

                    // Decoy modifier: an off-palette fake flash after this step. Distinctly
                    // colored, no highlight ring, no dimming - the tell is the color.
                    if (decoyPlan != null && decoyPlan.TryGetValue(stepIndex, out TileController decoyTile) && decoyTile != null)
                    {
                        Debug.Log($"[SequencePlayer] Decoy flash on tile {decoyTile.TileIndex} after step {stepIndex}.");
                        yield return decoyTile.FlashColor(_decoyColor, pulseDuration * 0.7f / speed);
                        yield return new WaitForSeconds(scaledPulsePause);
                    }

                    yield return new WaitForSeconds(scaledStepPause);
                }
                else
                {
                    Debug.LogWarning($"[SequencePlayer] Tile {tileIndex} not found in tile list!");
                }
            }

            Debug.Log("[SequencePlayer] Pattern playback complete (fixed-time).");
            CleanupPlayback(allTiles);
            _isPlaying = false;
            OnPlaybackComplete?.Invoke();
        }

        /// <summary>
        /// Common cleanup after playback completes.
        /// </summary>
        private void CleanupPlayback(List<TileController> allTiles)
        {
            Debug.Log("[SequencePlayer] Pattern playback complete.");
            
            // Stop all pulse animations first
            foreach (var tile in allTiles)
            {
                if (tile != null)
                {
                    tile.StopEffects();
                }
            }
            
            // Ensure all tiles are fully restored to original state
            if (_visualsController != null)
            {
                _visualsController.RestoreAllTilesInstant();
                _visualsController.ClearNeonConnections();
            }
            
            // Ensure highlight is completely hidden (but keep GameObject active for coroutines)
            if (_highlightInstance != null)
            {
                _highlightInstance.HideInstant();
                _highlightInstance.SetTarget(null);
                // Don't deactivate GameObject - we need it active for coroutines to work
            }
            
            // Reset previous tile reference
            _previousTile = null;
        }

        /// <summary>
        /// Stops the current playback and hides the highlight.
        /// </summary>
        public void StopPlayback()
        {
            StopAllCoroutines();
            _isPlaying = false;
            
            // Hide highlight when stopping playback (e.g., when starting a new game)
            if (_highlightInstance != null)
            {
                _highlightInstance.HideInstant();
                _highlightInstance.SetTarget(null);
                Debug.Log("[SequencePlayer] Stopped playback and hid highlight.");
            }
        }

        /// <summary>
        /// Sets the playback speed multiplier (for fixed-time mode).
        /// </summary>
        public void SetPlaybackSpeed(float speed)
        {
            _playbackSpeed = Mathf.Clamp(speed, 0.5f, 3f);
        }
        
        /// <summary>
        /// Sets the beat subdivision (for beat-locked mode).
        /// </summary>
        public void SetBeatSubdivision(int subdivision)
        {
            _beatSubdivision = Mathf.Clamp(subdivision, 1, 4);
        }
        
        /// <summary>
        /// Sets whether to use beat synchronization.
        /// </summary>
        public void SetUseBeatSync(bool useBeatSync)
        {
            _useBeatSync = useBeatSync;
        }

        /// <summary>
        /// Enables/disables the Decoy modifier: off-palette fake flashes between real
        /// steps. The player must ignore them - only the palette-colored pulses count.
        /// Pass a color to set the world-contrasting decoy tint.
        /// </summary>
        public void SetDecoysEnabled(bool enabled, Color? decoyColor = null)
        {
            _decoysEnabled = enabled;
            if (decoyColor.HasValue)
            {
                _decoyColor = decoyColor.Value;
            }
        }

        /// <summary>
        /// Builds the deterministic decoy plan for a playback: which steps are followed
        /// by a fake flash and which tile flashes. Seeded by the pattern itself so the
        /// same sequence always produces the same decoys (replays look identical).
        /// Returns null when decoys are off or no non-pattern tile exists.
        /// </summary>
        private Dictionary<int, TileController> BuildDecoyPlan(List<int> tileIndices, List<TileController> allTiles)
        {
            if (!_decoysEnabled || tileIndices == null || tileIndices.Count < 2)
            {
                return null;
            }

            List<TileController> candidates = allTiles.FindAll(
                t => t != null && !tileIndices.Contains(t.TileIndex));
            if (candidates.Count == 0)
            {
                return null;
            }

            int seed = 17;
            foreach (int index in tileIndices)
            {
                seed = seed * 31 + index;
            }
            var rng = new System.Random(seed);

            // 1 decoy for short patterns, 2 for long ones - never after the last step,
            // so the pattern's ending stays unambiguous.
            int decoyCount = tileIndices.Count >= 5 ? 2 : 1;
            var plan = new Dictionary<int, TileController>();
            int attempts = 0;
            while (plan.Count < decoyCount && attempts < 20)
            {
                attempts++;
                int afterStep = 1 + rng.Next(tileIndices.Count - 1); // After steps 1..n-1
                if (!plan.ContainsKey(afterStep))
                {
                    plan[afterStep] = candidates[rng.Next(candidates.Count)];
                }
            }

            return plan;
        }

        /// <summary>
        /// Immediately highlights a tile using the same highlight system as pattern playback.
        /// Used for player tap feedback.
        /// </summary>
        public void HighlightTileImmediate(int tileIndex, List<TileController> tiles)
        {
            if (_highlightInstance == null)
            {
                Debug.LogWarning("[SequencePlayer] Highlight instance missing! Cannot highlight tile.");
                return;
            }

            if (tileIndex < 0 || tiles == null)
                return;

            // Ensure highlight GameObject is active (needed for coroutines)
            if (!_highlightInstance.gameObject.activeSelf)
            {
                _highlightInstance.gameObject.SetActive(true);
            }

            // Find the tile by index
            TileController tile = tiles.Find(t => t.TileIndex == tileIndex);
            if (tile == null)
            {
                Debug.LogWarning($"[SequencePlayer] Tile {tileIndex} not found in tile list!");
                return;
            }

            // Set target and show highlight (same animation as pattern playback)
            _highlightInstance.SetTarget(tile.transform);
            _highlightInstance.Show();
            
            // Auto-hide after a short duration (similar to pulse duration)
            StartCoroutine(HideHighlightAfterDelay(pulseDuration));
        }

        /// <summary>
        /// Coroutine to hide the highlight after a delay.
        /// </summary>
        private IEnumerator HideHighlightAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_highlightInstance != null)
            {
                _highlightInstance.Hide();
            }
        }

        /// <summary>
        /// Previews the next tile (read-only preview for Predict power-up).
        /// Does NOT mutate playback state, sequence indices, timers, or internal counters.
        /// </summary>
        public void PreviewNextTile(int tileIndex, List<TileController> tiles, float previewDuration)
        {
            if (_highlightInstance == null)
            {
                Debug.LogWarning("[SequencePlayer] Highlight instance missing! Cannot preview tile.");
                return;
            }

            if (tileIndex < 0 || tiles == null)
            {
                Debug.LogWarning("[SequencePlayer] Invalid parameters for preview.");
                return;
            }

            // Find the tile by index
            TileController tile = tiles.Find(t => t.TileIndex == tileIndex);
            if (tile == null)
            {
                Debug.LogWarning($"[SequencePlayer] Tile {tileIndex} not found in tile list!");
                return;
            }

            // Ensure highlight GameObject is active
            if (!_highlightInstance.gameObject.activeSelf)
            {
                _highlightInstance.gameObject.SetActive(true);
            }

            // Set target and show highlight (read-only - no state mutation)
            _highlightInstance.SetTarget(tile.transform);
            _highlightInstance.Show();
            
            Debug.Log($"[SequencePlayer] Previewing tile {tileIndex} for {previewDuration} seconds (read-only preview).");

            // Auto-hide after preview duration
            StartCoroutine(HidePreviewAfterDelay(previewDuration));
        }

        /// <summary>
        /// Coroutine to hide the preview highlight after a delay.
        /// </summary>
        private IEnumerator HidePreviewAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_highlightInstance != null)
            {
                _highlightInstance.Hide();
            }
        }
    }
}
