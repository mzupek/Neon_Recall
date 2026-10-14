using System.Collections;
using System.Collections.Generic;
using NeonRecall.Game.Audio;
using UnityEngine;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Handles musical pitch generation and playback for tiles.
    /// Uses shared AudioPitchMapper for consistent pitch/volume with PatternAudioController.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class TileAudio : MonoBehaviour
    {
        [Header("Audio Settings")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Pulse audio clip for touch input feedback. Auto-assigned from PatternAudioController if not set.")]
        [SerializeField] private AudioClip _duneToneClip;
        [Tooltip("Shared pitch mapper for consistent pitch/volume. Auto-assigned from PatternAudioController if not set.")]
        [SerializeField] private AudioPitchMapper _pitchMapper;
        
        [Header("Instrument Settings")]
        [Tooltip("Number of AudioSources for overlapping notes (allows notes to ring out like an instrument). Default 2.")]
        [Range(1, 4)]
        [SerializeField] private int _audioSourcePoolSize = 2;

        private int _tileIndex = -1;
        private Coroutine _playNoteCoroutine;
        private List<AudioSource> _audioSourcePool = new List<AudioSource>();
        private int _currentSourceIndex = 0;

        private void Awake()
        {
            // Auto-assign AudioSource if missing
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (audioSource != null)
            {
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
                
                // Stop any audio that might be playing
                if (audioSource.isPlaying)
                {
                    audioSource.Stop();
                }
            }
            
            // Create pool of AudioSources for overlapping notes
            if (_audioSourcePoolSize > 1)
            {
                for (int i = 0; i < _audioSourcePoolSize; i++)
                {
                    GameObject sourceObj = new GameObject($"TileAudioSource_{i}");
                    sourceObj.transform.SetParent(transform);
                    AudioSource source = sourceObj.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 0f;
                    _audioSourcePool.Add(source);
                }
            }
        }

        private void Start()
        {
            // Try to auto-assign pulse clip and pitch mapper from PatternAudioController
            if (_duneToneClip == null || _pitchMapper == null)
            {
                PatternAudioController patternAudio = FindObjectOfType<PatternAudioController>();
                if (patternAudio != null)
                {
                    if (_duneToneClip == null)
                    {
                        _duneToneClip = patternAudio.GetPulseClip();
                    }
                    
                    if (_pitchMapper == null)
                    {
                        _pitchMapper = patternAudio.GetPitchMapper();
                    }
                }
                
                if (_pitchMapper == null)
                {
                    Debug.LogWarning($"[TileAudio] AudioPitchMapper not found for tile {_tileIndex}. Assign it in Inspector or on PatternAudioController.");
                }
            }
        }

        /// <summary>
        /// Assigns a tile index (pitch assigned via AudioPitchMapper).
        /// </summary>
        public void AssignPitch(int tileIndex)
        {
            _tileIndex = tileIndex;
        }

        /// <summary>
        /// Gets an available AudioSource from the pool for overlapping notes.
        /// Returns the main AudioSource if pool is disabled (size = 1).
        /// </summary>
        private AudioSource GetAvailableAudioSource()
        {
            // If pool is disabled or not created, use main source
            if (_audioSourcePoolSize <= 1 || _audioSourcePool.Count == 0)
            {
                return audioSource;
            }

            // Find an AudioSource that's not playing (preferred)
            for (int i = 0; i < _audioSourcePool.Count; i++)
            {
                int index = (_currentSourceIndex + i) % _audioSourcePool.Count;
                if (!_audioSourcePool[index].isPlaying)
                {
                    _currentSourceIndex = index;
                    return _audioSourcePool[index];
                }
            }

            // All sources playing, use round-robin (will allow overlap - oldest note continues ringing)
            _currentSourceIndex = (_currentSourceIndex + 1) % _audioSourcePool.Count;
            return _audioSourcePool[_currentSourceIndex];
        }

        /// <summary>
        /// Plays the assigned musical note using coroutine-based playback.
        /// Uses AudioSource pool to allow notes to ring out and overlap (instrument feel).
        /// Allows the audio clip to play its full natural length without cutting it off.
        /// </summary>
        public void PlayNote()
        {
            if (audioSource == null || _tileIndex < 0)
            {
                Debug.LogWarning($"[TileAudio] Cannot play note - AudioSource is null or tile index not assigned.");
                return;
            }

            // Stop any existing playback coroutine (but don't stop audio - let it ring out)
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }

            // INSTRUMENT FIX: Don't stop previous audio - allow notes to overlap and ring out
            // The AudioSource pool handles multiple simultaneous notes

            // Start the coroutine
            _playNoteCoroutine = StartCoroutine(PlayNoteCoroutine());
        }

        /// <summary>
        /// Coroutine that plays the note using the shared AudioPitchMapper.
        /// </summary>
        private IEnumerator PlayNoteCoroutine()
        {
            if (_pitchMapper == null)
            {
                Debug.LogWarning($"[TileAudio] No AudioPitchMapper assigned for tile {_tileIndex}. Cannot play note.");
                yield break;
            }

            // Get an available AudioSource from the pool
            AudioSource sourceToUse = GetAvailableAudioSource();
            bool isTemporarySource = false;
            
            // If all sources are playing, create a temporary AudioSource
            if (sourceToUse.isPlaying)
            {
                GameObject tempSourceObj = new GameObject($"TileAudioTemp_{_tileIndex}_{Time.time}");
                tempSourceObj.transform.SetParent(transform);
                sourceToUse = tempSourceObj.AddComponent<AudioSource>();
                sourceToUse.playOnAwake = false;
                sourceToUse.loop = false;
                sourceToUse.spatialBlend = 0f;
                isTemporarySource = true;
            }
            
            // Use pulse clip if assigned
            if (_duneToneClip != null)
            {
                // Calculate pitch using shared mapper
                float finalPitch = _pitchMapper.CalculateFinalPitch(_tileIndex);
                float volume = _pitchMapper.GetNoteVolume();
                
                sourceToUse.pitch = finalPitch;
                sourceToUse.clip = _duneToneClip;
                sourceToUse.volume = volume;
                
                yield return null;
                
                sourceToUse.Play();
                
                // Wait for audio to finish naturally
                while (sourceToUse != null && sourceToUse.isPlaying)
                {
                    yield return null;
                }
                
                // Clean up temporary source
                if (isTemporarySource && sourceToUse != null && sourceToUse.gameObject != null)
                {
                    Destroy(sourceToUse.gameObject);
                }
            }

            _playNoteCoroutine = null;
        }

        /// <summary>
        /// Stops the currently playing note(s).
        /// Stops all AudioSources in the pool.
        /// </summary>
        public void StopNote()
        {
            if (_playNoteCoroutine != null)
            {
                StopCoroutine(_playNoteCoroutine);
                _playNoteCoroutine = null;
            }

            // Stop main AudioSource
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
            
            // Stop all AudioSources in pool
            foreach (var source in _audioSourcePool)
            {
                if (source != null && source.isPlaying)
                {
                    source.Stop();
                }
            }
        }

        /// <summary>
        /// Sets the base volume for tile audio (delegates to AudioPitchMapper).
        /// </summary>
        public void SetVolume(float newVolume)
        {
            // Volume is now controlled by AudioPitchMapper
            Debug.Log($"[TileAudio] SetVolume called with {newVolume} but volume is now controlled by AudioPitchMapper");
        }

        /// <summary>
        /// Applies master volume settings (delegates to AudioPitchMapper).
        /// </summary>
        public void ApplyVolume()
        {
            if (_pitchMapper == null)
                return;

            var mgr = AudioManager.Instance;
            float masterVolume = mgr != null ? mgr.sfxVolume : 1f;
            float baseVolume = _pitchMapper.GetNoteVolume();
            
            // Update main AudioSource
            if (audioSource != null)
            {
                audioSource.volume = baseVolume * masterVolume;
            }
            
            // Update all AudioSources in pool
            foreach (var source in _audioSourcePool)
            {
                if (source != null)
                {
                    source.volume = baseVolume * masterVolume;
                }
            }
        }
    }
}
