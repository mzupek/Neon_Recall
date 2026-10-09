using System.Collections;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Board;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Visuals;
using NeonRecall.Progression;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Game.Theme
{
    /// <summary>
    /// Manages runtime theme switching and application.
    /// Wraps WorldData for theme functionality.
    /// Applies theme to BoardVisualsController, AudioManager, and SequencePlayer.
    /// </summary>
    public class ThemeManager : MonoBehaviour
    {
        [Header("Theme Configuration")]
        [SerializeField] private WorldData _defaultTheme;
        [SerializeField] private WorldData _currentTheme;

        [Header("System References")]
        [SerializeField] private BoardVisualsController _visualsController;
        [SerializeField] private AudioManager _audioManager;
        [SerializeField] private SequencePlayer _sequencePlayer;
        [SerializeField] private BoardSpawner _boardSpawner;

        [Header("Background")]
        [Tooltip("UI Image showing the theme background. Auto-found by name 'BackgroundImage' if not assigned.")]
        [SerializeField] private Image _backgroundImage;
        [Tooltip("Fade duration when swapping the background sprite (seconds).")]
        [SerializeField] private float _backgroundFadeDuration = 0.4f;

        private Coroutine _backgroundFadeCoroutine;

        public WorldData CurrentTheme => _currentTheme;
        public event System.Action<WorldData> OnThemeChanged;

        private void Awake()
        {
            // Auto-find system references if not assigned
            if (_visualsController == null)
                _visualsController = FindObjectOfType<BoardVisualsController>();

            if (_audioManager == null)
                _audioManager = FindObjectOfType<AudioManager>();

            if (_sequencePlayer == null)
                _sequencePlayer = FindObjectOfType<SequencePlayer>();

            if (_boardSpawner == null)
                _boardSpawner = FindObjectOfType<BoardSpawner>();

            if (_backgroundImage == null)
            {
                GameObject backgroundObj = GameObject.Find("BackgroundImage");
                if (backgroundObj != null)
                {
                    _backgroundImage = backgroundObj.GetComponent<Image>();
                }
            }

            // Set default theme if current theme is null
            if (_currentTheme == null && _defaultTheme != null)
            {
                _currentTheme = _defaultTheme;
            }

            // Apply initial theme
            if (_currentTheme != null)
            {
                ApplyTheme(_currentTheme);
            }
        }

        /// <summary>
        /// Selects and applies a theme.
        /// </summary>
        public void SelectTheme(WorldData theme)
        {
            if (theme == null)
            {
                Debug.LogWarning("[ThemeManager] Cannot select null theme. Using default.");
                theme = _defaultTheme;
            }

            if (theme == _currentTheme)
            {
                Debug.Log("[ThemeManager] Theme already active.");
                return;
            }

            _currentTheme = theme;
            ApplyTheme(theme);
            OnThemeChanged?.Invoke(theme);
            EventBus.PublishWorldUnlocked(theme); // Fire event for theme change
        }

        /// <summary>
        /// Applies theme settings to all relevant systems.
        /// </summary>
        private void ApplyTheme(WorldData theme)
        {
            if (theme == null)
            {
                Debug.LogWarning("[ThemeManager] Cannot apply null theme.");
                return;
            }

            Debug.Log($"[ThemeManager] Applying theme: {theme.WorldName}");

            // Apply to BoardVisualsController (tile colors, glow intensity)
            ApplyVisualTheme(theme);

            // Apply to AudioManager (music clip, SFX pitch)
            ApplyAudioTheme(theme);

            // Apply to SequencePlayer (pattern speed modifier)
            ApplySequenceTheme(theme);
        }

        /// <summary>
        /// Applies visual theme properties to BoardVisualsController.
        /// </summary>
        private void ApplyVisualTheme(WorldData theme)
        {
            // Background image swap (with fade when changing mid-run)
            if (theme.BackgroundSprite != null && _backgroundImage != null)
            {
                if (_backgroundFadeCoroutine != null)
                {
                    StopCoroutine(_backgroundFadeCoroutine);
                }

                if (gameObject.activeInHierarchy && Application.isPlaying && _backgroundImage.sprite != null)
                {
                    _backgroundFadeCoroutine = StartCoroutine(FadeBackgroundTo(theme.BackgroundSprite));
                }
                else
                {
                    _backgroundImage.sprite = theme.BackgroundSprite;
                }
            }

            // Tile colors: future spawns pick this up from BoardSpawner; live tiles are re-tinted below
            if (_boardSpawner == null)
            {
                _boardSpawner = FindObjectOfType<BoardSpawner>();
            }

            if (_boardSpawner != null)
            {
                // Per-tile palette: primary-to-secondary gradient across the board, so
                // tiles vary within a board instead of being monochrome. Live tiles are
                // re-tinted immediately (flash restore colors are re-cached inside).
                _boardSpawner.SetTilePalette(theme.PrimaryColor, theme.SecondaryColor);
                _boardSpawner.RefreshTileColors();
            }

            Debug.Log($"[ThemeManager] Visual theme applied: Primary={theme.PrimaryColor}, Secondary={theme.SecondaryColor}, Background={(theme.BackgroundSprite != null ? theme.BackgroundSprite.name : "none")}");
        }

        /// <summary>
        /// Quick dip-to-dark fade while the background sprite swaps, so the change
        /// reads as a deliberate transition instead of a pop.
        /// </summary>
        private IEnumerator FadeBackgroundTo(Sprite newSprite)
        {
            Color originalColor = _backgroundImage.color;
            float half = Mathf.Max(0.01f, _backgroundFadeDuration * 0.5f);

            for (float elapsed = 0f; elapsed < half; elapsed += Time.deltaTime)
            {
                float t = elapsed / half;
                _backgroundImage.color = Color.Lerp(originalColor, Color.black, t);
                yield return null;
            }

            _backgroundImage.sprite = newSprite;

            for (float elapsed = 0f; elapsed < half; elapsed += Time.deltaTime)
            {
                float t = elapsed / half;
                _backgroundImage.color = Color.Lerp(Color.black, originalColor, t);
                yield return null;
            }

            _backgroundImage.color = originalColor;
            _backgroundFadeCoroutine = null;
        }

        /// <summary>
        /// Applies audio theme properties to AudioManager.
        /// </summary>
        private void ApplyAudioTheme(WorldData theme)
        {
            if (_audioManager == null)
            {
                Debug.LogWarning("[ThemeManager] AudioManager not found - cannot apply audio theme.");
                return;
            }

            // Switch background music
            if (theme.BackgroundMusic != null)
            {
                // Use legacy method since WorldData stores AudioClip, not MusicTrackConfig
                // TODO: Consider updating WorldData to use MusicTrackConfig in the future
                _audioManager.PlayBackgroundMusicLegacy(theme.BackgroundMusic);
                Debug.Log($"[ThemeManager] Background music switched to: {theme.BackgroundMusic.name}");
            }

            // TODO: Apply SFX pitch table from theme.SfxPitchTable
            // This would require AudioManager to support pitch tables per theme

            Debug.Log("[ThemeManager] Audio theme applied.");
        }

        /// <summary>
        /// Applies sequence theme properties to SequencePlayer.
        /// </summary>
        private void ApplySequenceTheme(WorldData theme)
        {
            if (_sequencePlayer == null)
            {
                Debug.LogWarning("[ThemeManager] SequencePlayer not found - cannot apply sequence theme.");
                return;
            }

            // Apply pattern speed modifier
            if (theme.PatternSpeedModifier != 1.0f)
            {
                // Get current speed and apply modifier
                float currentSpeed = _sequencePlayer.PlaybackSpeed;
                float modifiedSpeed = currentSpeed * theme.PatternSpeedModifier;
                _sequencePlayer.SetPlaybackSpeed(modifiedSpeed);
                Debug.Log($"[ThemeManager] Pattern speed modified: {currentSpeed} → {modifiedSpeed} (modifier: {theme.PatternSpeedModifier})");
            }
        }

        /// <summary>
        /// Resets theme to default.
        /// </summary>
        public void ResetToDefault()
        {
            if (_defaultTheme != null)
            {
                SelectTheme(_defaultTheme);
            }
        }
    }
}


