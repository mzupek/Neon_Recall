using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Systems;
using NeonRecall.Game.Tiles;
using NeonRecall.Game.Visuals;
using UnityEngine;

namespace NeonRecall.Game.Pattern
{
    /// <summary>
    /// Plays back pattern sequences with rhythm synchronization.
    /// Makes pattern callout visually obvious with configurable pulse duration and pauses.
    /// </summary>
    public class SequencePlayer : MonoBehaviour
    {
        [SerializeField] private BeatSynchronizer _beatSynchronizer;
        [SerializeField] private BoardVisualsController _visualsController;
        [SerializeField] private PatternAudioController _patternAudioController;
        [SerializeField] private TileHighlight _highlightPrefab;
        [SerializeField] private float _playbackSpeed = 1f;
        [SerializeField] private float pulseDuration = 0.45f;
        [SerializeField] private float pauseBetweenSteps = 0.25f;
        [SerializeField] private float pulsePauseDuration = 0.15f;

        /// <summary>
        /// Gets the effective BPM of pattern playback based on pulse duration and pauses.
        /// BPM = 60 / (pulseDuration + pauseBetweenSteps)
        /// </summary>
        public float GetEffectiveBPM()
        {
            float timePerBeat = pulseDuration + pauseBetweenSteps;
            if (timePerBeat <= 0f) return 120f; // Fallback to 120 BPM
            
            float bpm = 60f / timePerBeat;
            return bpm;
        }

        private bool _isPlaying = false;
        private List<TileController> _tiles;
        private TileHighlight _highlightInstance;
        private TileController _previousTile = null; // Track previous tile for path visualization

        public bool IsPlaying => _isPlaying;
        public float PlaybackSpeed => _playbackSpeed;

        public event System.Action OnPlaybackComplete;

        private void Awake()
        {
            if (_beatSynchronizer == null)
                _beatSynchronizer = FindObjectOfType<BeatSynchronizer>();

            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();

            if (_patternAudioController == null)
            {
                _patternAudioController = FindObjectOfType<PatternAudioController>();
                if (_patternAudioController == null)
                {
                    Debug.LogWarning("[SequencePlayer] PatternAudioController not found! Pattern audio will not play. Create a GameObject with PatternAudioController component.");
                }
                else
                {
                    Debug.Log("[SequencePlayer] Found PatternAudioController via auto-search.");
                }
            }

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
        /// Plays back a sequence of tile indices with rhythm synchronization.
        /// </summary>
        public void PlaySequence(List<int> tileIndices, List<TileController> allTiles)
        {
            if (_isPlaying) return;

            StartCoroutine(PlaySequenceCoroutine(tileIndices, allTiles));
        }

        /// <summary>
        /// Coroutine that plays back the sequence with clear visual callouts.
        /// </summary>
        private IEnumerator PlaySequenceCoroutine(List<int> tileIndices, List<TileController> allTiles)
        {
            _isPlaying = true;
            _previousTile = null; // Reset for new playback

            int stepIndex = 0;
            foreach (int tileIndex in tileIndices)
            {
                stepIndex++;
                
                // Find the tile
                TileController tile = allTiles.Find(t => t.TileIndex == tileIndex);
                if (tile != null)
                {
                    Debug.Log($"[SequencePlayer] Playing tile {tileIndex} at step {stepIndex}/{tileIndices.Count}.");

                    // Dim all tiles except the active one
                    if (_visualsController != null)
                    {
                        yield return _visualsController.DimAllExcept(tile, 0.5f);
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

                    // Draw path connection if conditions are met
                    if (_visualsController != null && 
                        _previousTile != null &&
                        _visualsController.ShouldShowPathVisualizer(tileIndices.Count))
                    {
                        // Get timing config for delay
                        var timingConfig = _visualsController.GetPathTimingConfig();
                        yield return new WaitForSeconds(timingConfig.pathConnectionDelay);
                        
                        _visualsController.DrawNeonConnection(_previousTile, tile);
                    }
                    
                    // Update previous tile for next iteration
                    _previousTile = tile;

                    // Pulse the active tile with enhanced visual feedback
                    tile.PlayPulse(_playbackSpeed);
                    
                    // Play pattern pulse audio using PatternAudioController (pentatonic pitch mapping)
                    if (_patternAudioController != null)
                    {
                        _patternAudioController.PlayPatternPulse(tileIndex, 0f);
                        Debug.Log($"[SequencePlayer] Playing pattern pulse audio for tile {tileIndex} during sequence");
                    }
                    else
                    {
                        Debug.LogWarning($"[SequencePlayer] PatternAudioController is null! Cannot play pattern audio for tile {tileIndex}.");
                    }
                    // Note: TileAudio.PlayNote() is kept for player tap feedback, not pattern playback

                    // Log beat sync (optional)
                    if (_beatSynchronizer != null)
                    {
                        Debug.Log($"[BeatSync] Tile {tileIndex} played on beat {_beatSynchronizer.CurrentBeat}");
                    }
                    else
                    {
                        Debug.Log($"[BeatSync] (beat integration pending)");
                    }

                    // Wait for pulse duration (keep highlight visible during pulse)
                    yield return new WaitForSeconds(pulseDuration);

                    // Hide highlight after pulse completes
                    if (_highlightInstance != null)
                    {
                        _highlightInstance.Hide();
                    }

                    // Restore all tiles to normal brightness
                    if (_visualsController != null)
                    {
                        yield return _visualsController.RestoreAllTiles();
                    }

                    // Pause between pulses for clarity
                    yield return new WaitForSeconds(pulsePauseDuration);

                    // Wait for pause between steps
                    yield return new WaitForSeconds(pauseBetweenSteps);
                }
                else
                {
                    Debug.LogWarning($"[SequencePlayer] Tile {tileIndex} not found in tile list!");
                }
            }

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
            
            _isPlaying = false;
            OnPlaybackComplete?.Invoke();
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
        /// Sets the playback speed multiplier.
        /// </summary>
        public void SetPlaybackSpeed(float speed)
        {
            _playbackSpeed = Mathf.Clamp(speed, 0.5f, 3f);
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
    }
}
