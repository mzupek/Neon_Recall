using System.Collections;
using System.Collections.Generic;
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
        [SerializeField] private TileHighlight _highlightPrefab;
        [SerializeField] private float _playbackSpeed = 1f;
        [SerializeField] private float pulseDuration = 0.45f;
        [SerializeField] private float pauseBetweenSteps = 0.25f;
        [SerializeField] private float pulsePauseDuration = 0.15f;

        private bool _isPlaying = false;
        private List<TileController> _tiles;
        private TileHighlight _highlightInstance;

        public bool IsPlaying => _isPlaying;
        public float PlaybackSpeed => _playbackSpeed;

        public event System.Action OnPlaybackComplete;

        private void Awake()
        {
            if (_beatSynchronizer == null)
                _beatSynchronizer = FindObjectOfType<BeatSynchronizer>();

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
                        _highlightInstance.SetTarget(tile.transform);
                        _highlightInstance.Show();
                        Debug.Log($"[SequencePlayer] Highlighting tile {tileIndex}");
                    }

                    // Pulse the active tile with enhanced visual feedback
                    tile.PlayPulse(_playbackSpeed);
                    
                    // Play audio note (concurrent, no yield)
                    if (tile.TileAudio != null)
                    {
                        tile.TileAudio.PlayNote();
                        Debug.Log($"[SequencePlayer] Playing audio for tile {tileIndex} during sequence");
                    }

                    // Log beat sync (optional)
                    if (_beatSynchronizer != null)
                    {
                        Debug.Log($"[BeatSync] Tile {tileIndex} played on beat {_beatSynchronizer.CurrentBeat}");
                    }
                    else
                    {
                        Debug.Log($"[BeatSync] (beat integration pending)");
                    }

                    // Wait for pulse duration
                    yield return new WaitForSeconds(pulseDuration);

                    // Hide highlight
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
            
            _isPlaying = false;
            OnPlaybackComplete?.Invoke();
        }

        /// <summary>
        /// Stops the current playback.
        /// </summary>
        public void StopPlayback()
        {
            StopAllCoroutines();
            _isPlaying = false;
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
