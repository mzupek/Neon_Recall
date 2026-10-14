using NeonRecall.Game.Config;
using NeonRecall.Game.Rhythm;
using UnityEngine;

namespace NeonRecall.Game.Audio
{
    /// <summary>
    /// Master audio controller for managing background music, SFX volume, and FX sounds.
    /// Singleton pattern for easy access from anywhere.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Beat Synchronization")]
        [Tooltip("Beat clock for rhythm synchronization (auto-created if not assigned)")]
        [SerializeField] private BeatClock _beatClock;
        
        [Header("Background Music")]
        [Tooltip("Default gameplay music track config (backbeat.mp3)")]
        [SerializeField] private MusicTrackConfig _defaultGameplayMusic;
        [Tooltip("Main menu music track config")]
        [SerializeField] private MusicTrackConfig _menuMusicConfig;
        [SerializeField] private float _backgroundVolume = 0.5f;
        [Tooltip("Auto-created if not assigned. Leave as None - will be created automatically.")]
        [SerializeField] private AudioSource _musicSource;
        
        // Legacy support: Keep old fields for backward compatibility during migration
        [Header("Legacy Support (Deprecated - Use MusicTrackConfig instead)")]
        [Tooltip("DEPRECATED: Use MusicTrackConfig instead. Kept for backward compatibility.")]
        [SerializeField] private AudioClip _gameplayMusicClip;
        [Tooltip("DEPRECATED: Use MusicTrackConfig instead. Kept for backward compatibility.")]
        [SerializeField] private AudioClip _menuMusicClip;
        [Tooltip("DEPRECATED: Use MusicTrackConfig instead. Kept for backward compatibility.")]
        [SerializeField] private float _originalMusicBPM = 120f;
        
        private MusicTrackConfig _currentMusicTrack = null;
        private AudioClip _currentMusicClip = null; // Keep for legacy compatibility

        [Header("FX Sounds")]
        [Tooltip("FX sound clip for path visualizer connections and streaks (e.g., lightening.mp3 or your new path visualizer sound). Assign in Inspector.")]
        [SerializeField] private AudioClip _fxClip;
        [Tooltip("Auto-created if not assigned. Leave as None - will be created automatically.")]
        [SerializeField] private AudioSource _fxSource;

        [Header("SFX Settings")]
        [SerializeField] public float sfxVolume = 1f;

        [Header("UI Feedback")]
        [Tooltip("Subtle click sound played when the player taps a tile. Assign a short, quiet clip.")]
        [SerializeField] private AudioClip _tileTapClip;
        [Tooltip("Volume multiplier for the tile tap click (scaled by SFX volume).")]
        [Range(0f, 1f)]
        [SerializeField] private float _tileTapVolume = 0.5f;

        private void Awake()
        {
            // Singleton pattern
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            // Initialize music AudioSource
            if (_musicSource == null)
            {
                GameObject musicObj = new GameObject("MusicSource");
                musicObj.transform.SetParent(transform);
                _musicSource = musicObj.AddComponent<AudioSource>();
                _musicSource.loop = true;
                _musicSource.playOnAwake = false;
                _musicSource.volume = _backgroundVolume;
            }

            // Initialize FX AudioSource
            if (_fxSource == null)
            {
                GameObject fxObj = new GameObject("FXSource");
                fxObj.transform.SetParent(transform);
                _fxSource = fxObj.AddComponent<AudioSource>();
                _fxSource.loop = false;
                _fxSource.playOnAwake = false;
                _fxSource.volume = 1f;
            }

            Debug.Log($"[AudioManager] Initialized with SFX volume: {sfxVolume}, Background volume: {_backgroundVolume}");
            
            // Initialize or find BeatClock
            if (_beatClock == null)
            {
                GameObject beatClockObj = new GameObject("BeatClock");
                beatClockObj.transform.SetParent(transform);
                _beatClock = beatClockObj.AddComponent<BeatClock>();
                Debug.Log("[AudioManager] BeatClock auto-created.");
            }
            
            // Start menu music on initialization (game starts in menu)
            // This will be stopped when gameplay starts and restarted when returning to menu
            if (_menuMusicConfig != null)
            {
                PlayMenuMusic();
            }
            else if (_menuMusicClip != null)
            {
                // Legacy support: create temporary config from old clip
                PlayMenuMusic();
            }
        }

        /// <summary>
        /// Gets the BeatClock instance.
        /// </summary>
        public BeatClock BeatClock => _beatClock;
        
        /// <summary>
        /// True while any background music (menu or gameplay) is playing.
        /// </summary>
        public bool IsMusicPlaying => _musicSource != null && _musicSource.isPlaying;

        /// <summary>
        /// Starts playing gameplay background music with beat synchronization.
        /// </summary>
        /// <param name="trackConfig">Music track config (uses default if null)</param>
        /// <param name="pitchMultiplier">Pitch multiplier for difficulty (default 1.0)</param>
        /// <param name="useBeatSync">If true, uses DSP-locked playback with BeatClock</param>
        public void PlayBackgroundMusic(MusicTrackConfig trackConfig = null, float pitchMultiplier = 1f, bool useBeatSync = true)
        {
            MusicTrackConfig config = trackConfig ?? _defaultGameplayMusic;
            
            // Legacy support: if no config, try to use old clip
            if (config == null && _gameplayMusicClip != null)
            {
                Debug.LogWarning("[AudioManager] No MusicTrackConfig assigned, using legacy AudioClip. Please create a MusicTrackConfig asset.");
                // Fall back to old method
                PlayBackgroundMusicLegacy(_gameplayMusicClip);
                return;
            }
            
            if (config == null || config.musicClip == null)
            {
                Debug.LogWarning("[AudioManager] No gameplay music track config assigned!");
                return;
            }

            if (_musicSource == null)
            {
                Debug.LogError("[AudioManager] Music AudioSource is null!");
                return;
            }

            // Only change clip if it's different (prevents restarting same track)
            if (_musicSource.clip != config.musicClip || !_musicSource.isPlaying)
            {
                _currentMusicTrack = config;
                _musicSource.clip = config.musicClip;
                _musicSource.pitch = pitchMultiplier;
                _musicSource.loop = true;
                _musicSource.volume = _backgroundVolume;
                
                if (useBeatSync && _beatClock != null)
                {
                    // Start BeatClock and schedule music playback
                    double scheduledStartTime = AudioSettings.dspTime + 0.1; // 100ms buffer
                    double actualStartTime = _beatClock.StartClock(config.bpm, config.firstBeatOffset, scheduledStartTime);
                    
                    _musicSource.PlayScheduled(actualStartTime);
                    _currentMusicClip = config.musicClip;
                    
                    Debug.Log($"[AudioManager] Started gameplay music with beat sync: {config.trackName} at {pitchMultiplier}x pitch, BPM={config.bpm}, scheduled at DSP {actualStartTime:F3}");
                }
                else
                {
                    // Fallback to simple play (no beat sync)
                    _musicSource.Play();
                    _currentMusicClip = config.musicClip;
                    
                    Debug.Log($"[AudioManager] Started gameplay music (no beat sync): {config.trackName} at {pitchMultiplier}x pitch");
                }
            }
        }
        
        /// <summary>
        /// Legacy method for backward compatibility.
        /// Can be called directly for AudioClip-based systems (like ThemeManager).
        /// </summary>
        public void PlayBackgroundMusicLegacy(AudioClip clip)
        {
            if (clip == null)
            {
                Debug.LogWarning("[AudioManager] No gameplay music clip assigned!");
                return;
            }

            if (_musicSource == null)
            {
                Debug.LogError("[AudioManager] Music AudioSource is null!");
                return;
            }

            if (_musicSource.clip != clip || !_musicSource.isPlaying)
            {
                _musicSource.clip = clip;
                _musicSource.loop = true;
                _musicSource.volume = _backgroundVolume;
                _musicSource.pitch = 1f;
                _musicSource.Play();
                _currentMusicClip = clip;
                Debug.Log($"[AudioManager] Started gameplay background music (legacy): {clip.name}");
            }
        }
        
        /// <summary>
        /// Starts playing menu background music.
        /// </summary>
        public void PlayMenuMusic()
        {
            // Try config first, then legacy clip
            if (_menuMusicConfig != null && _menuMusicConfig.musicClip != null)
            {
                if (_musicSource == null)
                {
                    Debug.LogError("[AudioManager] Music AudioSource is null!");
                    return;
                }

                if (_musicSource.clip != _menuMusicConfig.musicClip || !_musicSource.isPlaying)
                {
                    _currentMusicTrack = _menuMusicConfig;
                    _musicSource.clip = _menuMusicConfig.musicClip;
                    _musicSource.loop = true;
                    _musicSource.volume = _backgroundVolume;
                    _musicSource.pitch = 1f; // Menu music plays at normal pitch
                    _musicSource.Play();
                    _currentMusicClip = _menuMusicConfig.musicClip;
                    Debug.Log($"[AudioManager] Started menu background music: {_menuMusicConfig.trackName}");
                }
            }
            else if (_menuMusicClip != null)
            {
                // Legacy support
                if (_musicSource == null)
                {
                    Debug.LogError("[AudioManager] Music AudioSource is null!");
                    return;
                }

                if (_musicSource.clip != _menuMusicClip || !_musicSource.isPlaying)
                {
                    _musicSource.clip = _menuMusicClip;
                    _musicSource.loop = true;
                    _musicSource.volume = _backgroundVolume;
                    _musicSource.pitch = 1f;
                    _musicSource.Play();
                    _currentMusicClip = _menuMusicClip;
                    Debug.Log($"[AudioManager] Started menu background music (legacy): {_menuMusicClip.name}");
                }
            }
            else
            {
                Debug.LogWarning("[AudioManager] No menu music track config or clip assigned!");
            }
        }

        /// <summary>
        /// Stops background music (both menu and gameplay music) and stops BeatClock.
        /// </summary>
        public void StopBackgroundMusic()
        {
            if (_musicSource != null && _musicSource.isPlaying)
            {
                _musicSource.Stop();
                _currentMusicClip = null;
                Debug.Log("[AudioManager] Stopped background music.");
            }
            
            if (_beatClock != null && _beatClock.IsRunning)
            {
                _beatClock.StopClock();
                Debug.Log("[AudioManager] Stopped BeatClock.");
            }
        }

        /// <summary>
        /// Sets the pitch of background music (0.5-3.0 range, 1.0 = normal speed).
        /// </summary>
        public void SetMusicPitch(float pitch)
        {
            if (_musicSource == null) return;

            pitch = Mathf.Clamp(pitch, 0.5f, 3.0f);
            _musicSource.pitch = pitch;
            Debug.Log($"[AudioManager] Set music pitch to {pitch:F2}x");
        }

        /// <summary>
        /// Sets background music pitch based on difficulty profile.
        /// Uses musicPitchMultiplier from profile (default: Easy=0.9, Normal=1.0, Hard=1.15).
        /// </summary>
        public void SetMusicPitchByDifficulty(DifficultyProfile profile)
        {
            if (profile == null)
            {
                Debug.LogWarning("[AudioManager] Cannot set pitch - DifficultyProfile is null!");
                return;
            }

            float pitchMultiplier = profile.musicPitchMultiplier;
            SetMusicPitch(pitchMultiplier);
        }

        /// <summary>
        /// Plays a one-shot FX sound (e.g., streak milestone, power-up).
        /// </summary>
        public void PlayFX(AudioClip clip = null, float volume = 1f)
        {
            // Log stack trace to identify caller
            System.Diagnostics.StackTrace stackTrace = new System.Diagnostics.StackTrace();
            string caller = stackTrace.GetFrame(1)?.GetMethod()?.DeclaringType?.Name + "." + stackTrace.GetFrame(1)?.GetMethod()?.Name;
            Debug.Log($"[AudioManager] PlayFX called from: {caller}");
            
            AudioClip fxClipToPlay = clip != null ? clip : _fxClip;
            if (fxClipToPlay == null)
            {
                Debug.LogWarning("[AudioManager] No FX clip assigned!");
                return;
            }

            if (_fxSource == null)
            {
                Debug.LogError("[AudioManager] FX AudioSource is null!");
                return;
            }

            _fxSource.PlayOneShot(fxClipToPlay, volume);
            Debug.Log($"[AudioManager] Played FX sound: {fxClipToPlay.name} at volume {volume:F2} (called from {caller})");
        }

        /// <summary>
        /// Plays the subtle tile tap click. Safe no-op if no clip is assigned.
        /// </summary>
        public void PlayTileTap()
        {
            if (_tileTapClip == null || _fxSource == null)
            {
                return;
            }

            _fxSource.PlayOneShot(_tileTapClip, _tileTapVolume * sfxVolume);
        }

        /// <summary>
        /// Sets background music volume (separate from SFX volume).
        /// </summary>
        public void SetBackgroundVolume(float volume)
        {
            _backgroundVolume = Mathf.Clamp01(volume);
            if (_musicSource != null)
            {
                _musicSource.volume = _backgroundVolume;
            }
            Debug.Log($"[AudioManager] Set background volume to {_backgroundVolume:F2}");
        }

        /// <summary>
        /// Applies audio settings to all tile audio sources.
        /// Called when volume changes or board is spawned.
        /// </summary>
        public void ApplySettings()
        {
            Debug.Log($"[AudioManager] Applied SFX volume: {sfxVolume}");
            
            // Find all TileAudio components and apply volume
            var tileAudios = FindObjectsOfType<Tiles.TileAudio>();
            foreach (var tileAudio in tileAudios)
            {
                if (tileAudio != null)
                {
                    tileAudio.ApplyVolume();
                }
            }
        }

        /// <summary>
        /// Sets the SFX volume and applies to all tiles.
        /// </summary>
        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            ApplySettings();
        }
    }
}

