using NeonRecall.Game.Config;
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

        [Header("Background Music")]
        [Tooltip("Gameplay background music (backbeat.mp3) - plays during active gameplay.")]
        [SerializeField] private AudioClip _gameplayMusicClip;
        [Tooltip("Main menu background music (techno loop with melody) - plays when in menu.")]
        [SerializeField] private AudioClip _menuMusicClip;
        [SerializeField] private float _backgroundVolume = 0.5f;
        [Tooltip("Auto-created if not assigned. Leave as None - will be created automatically.")]
        [SerializeField] private AudioSource _musicSource;
        
        [Tooltip("Original BPM of the gameplay music file (used for tempo matching). Set this to match your backbeat.mp3's recorded tempo.")]
        [SerializeField] private float _originalMusicBPM = 120f;
        
        private AudioClip _currentMusicClip = null;

        [Header("FX Sounds")]
        [Tooltip("FX sound clip for path visualizer connections and streaks (e.g., lightening.mp3 or your new path visualizer sound). Assign in Inspector.")]
        [SerializeField] private AudioClip _fxClip;
        [Tooltip("Auto-created if not assigned. Leave as None - will be created automatically.")]
        [SerializeField] private AudioSource _fxSource;

        [Header("SFX Settings")]
        [SerializeField] public float sfxVolume = 1f;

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
            
            // Start menu music on initialization (game starts in menu)
            // This will be stopped when gameplay starts and restarted when returning to menu
            if (_menuMusicClip != null)
            {
                PlayMenuMusic();
            }
        }

        /// <summary>
        /// Starts playing gameplay background music (backbeat.mp3) - looping.
        /// Used during active gameplay.
        /// </summary>
        public void PlayBackgroundMusic(AudioClip clip = null)
        {
            AudioClip musicClip = clip != null ? clip : _gameplayMusicClip;
            if (musicClip == null)
            {
                Debug.LogWarning("[AudioManager] No gameplay music clip assigned!");
                return;
            }

            if (_musicSource == null)
            {
                Debug.LogError("[AudioManager] Music AudioSource is null!");
                return;
            }

            // Only change clip if it's different (prevents restarting same track)
            if (_musicSource.clip != musicClip || !_musicSource.isPlaying)
            {
                _musicSource.clip = musicClip;
                _musicSource.loop = true;
                _musicSource.volume = _backgroundVolume;
                _musicSource.pitch = 1f; // Reset pitch for gameplay music (will be synced to pattern BPM)
                _musicSource.Play();
                _currentMusicClip = musicClip;
                Debug.Log($"[AudioManager] Started gameplay background music: {musicClip.name}");
            }
        }
        
        /// <summary>
        /// Starts playing menu background music (techno loop with melody) - looping.
        /// Used when in the main menu (difficulty selection screen).
        /// </summary>
        public void PlayMenuMusic()
        {
            if (_menuMusicClip == null)
            {
                Debug.LogWarning("[AudioManager] No menu music clip assigned!");
                return;
            }

            if (_musicSource == null)
            {
                Debug.LogError("[AudioManager] Music AudioSource is null!");
                return;
            }

            // Only change clip if it's different (prevents restarting same track)
            if (_musicSource.clip != _menuMusicClip || !_musicSource.isPlaying)
            {
                _musicSource.clip = _menuMusicClip;
                _musicSource.loop = true;
                _musicSource.volume = _backgroundVolume;
                _musicSource.pitch = 1f; // Menu music plays at normal pitch (no BPM sync)
                _musicSource.Play();
                _currentMusicClip = _menuMusicClip;
                Debug.Log($"[AudioManager] Started menu background music: {_menuMusicClip.name}");
            }
        }

        /// <summary>
        /// Stops background music (both menu and gameplay music).
        /// </summary>
        public void StopBackgroundMusic()
        {
            if (_musicSource != null && _musicSource.isPlaying)
            {
                _musicSource.Stop();
                _currentMusicClip = null;
                Debug.Log("[AudioManager] Stopped background music.");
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
        /// Syncs background music BPM to match pattern playback tempo.
        /// Calculates pitch ratio: targetBPM / originalMusicBPM
        /// </summary>
        /// <param name="targetBPM">Target BPM to match (from BeatSynchronizer or calculated from pattern timing)</param>
        public void SyncMusicBPMToPattern(float targetBPM)
        {
            if (_musicSource == null || _originalMusicBPM <= 0f)
            {
                Debug.LogWarning($"[AudioManager] Cannot sync BPM - MusicSource is null or originalMusicBPM is invalid ({_originalMusicBPM})");
                return;
            }

            // Calculate pitch ratio: targetBPM / originalMusicBPM
            // Example: if music is 120 BPM and pattern is 100 BPM, pitch = 100/120 = 0.833 (slower)
            //          if music is 120 BPM and pattern is 140 BPM, pitch = 140/120 = 1.167 (faster)
            float pitchRatio = targetBPM / _originalMusicBPM;
            
            // Clamp to Unity's AudioSource.pitch range (0.5-3.0)
            pitchRatio = Mathf.Clamp(pitchRatio, 0.5f, 3.0f);
            
            _musicSource.pitch = pitchRatio;
            
            Debug.Log($"[AudioManager] Synced music BPM: {_originalMusicBPM} BPM → {targetBPM} BPM (pitch: {pitchRatio:F3}x)");
        }

        /// <summary>
        /// Plays a one-shot FX sound (e.g., streak milestone, power-up).
        /// </summary>
        public void PlayFX(AudioClip clip = null, float volume = 1f)
        {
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
            Debug.Log($"[AudioManager] Played FX sound: {fxClipToPlay.name} at volume {volume:F2}");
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

