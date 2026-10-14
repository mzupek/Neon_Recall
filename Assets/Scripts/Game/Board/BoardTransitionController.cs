using System.Collections;
using NeonRecall.Game.Audio;
using NeonRecall.Game.Config;
using NeonRecall.Game.Rhythm;
using TMPro;
using UnityEngine;

namespace NeonRecall.Game.Board
{
    /// <summary>
    /// Handles cube-flip board transitions and world title displays.
    /// Auto-loads config from Resources if not assigned.
    /// </summary>
    public class BoardTransitionController : MonoBehaviour
    {
        private BoardTransitionConfig _config;
        private Transform _boardTransform;
        private CanvasGroup _boardCanvasGroup;
        private TextMeshProUGUI _worldTitleText;
        private CanvasGroup _worldTitleCanvasGroup;
        private int _levelIndex = 0;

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
            
            // Try to find or create CanvasGroup for fade effects
            if (_boardTransform != null)
            {
                _boardCanvasGroup = _boardTransform.GetComponent<CanvasGroup>();
                if (_boardCanvasGroup == null)
                {
                    _boardCanvasGroup = _boardTransform.gameObject.AddComponent<CanvasGroup>();
                }
            }
        }

        /// <summary>
        /// Performs a level transition with cube-flip animation.
        /// Blocks until complete, landing on next downbeat if BeatClock available.
        /// </summary>
        public IEnumerator PerformLevelTransition(System.Action duringTransition, bool isWorldChange = false)
        {
            if (!_config.enableTransitions || _boardTransform == null)
            {
                // Instant transition
                duringTransition?.Invoke();
                yield break;
            }

            FlipDirection direction = _config.GetFlipDirectionForLevel(_levelIndex);
            _levelIndex++;

            if (isWorldChange && _config.enableWorldDoubleFlip)
            {
                // Double flip for world transitions
                yield return FlipOut(direction, true);
                
                // Reset transform and spawn new board while hidden
                ResetBoardTransform();
                duringTransition?.Invoke();
                
                // Wait one frame for spawn coroutine to start
                yield return null;
                
                // Wait for board spawn to complete before revealing
                var boardSpawner = _boardTransform.GetComponent<NeonRecall.Game.Board.BoardSpawner>();
                if (boardSpawner != null)
                {
                    while (boardSpawner.IsSpawning || !boardSpawner.HasSpawned)
                    {
                        yield return null;
                    }
                }
                
                yield return FlipIn(direction, true);
            }
            else
            {
                // Single flip for level transitions
                yield return FlipOut(direction, false);
                
                // Reset transform and spawn new board while hidden
                ResetBoardTransform();
                duringTransition?.Invoke();
                
                // Wait one frame for spawn coroutine to start
                yield return null;
                
                // Wait for board spawn to complete before revealing
                var boardSpawner = _boardTransform.GetComponent<NeonRecall.Game.Board.BoardSpawner>();
                if (boardSpawner != null)
                {
                    while (boardSpawner.IsSpawning || !boardSpawner.HasSpawned)
                    {
                        yield return null;
                    }
                }
                
                yield return FlipIn(direction, false);
            }
        }

        /// <summary>
        /// Resets board transform to identity state before spawning new tiles.
        /// </summary>
        private void ResetBoardTransform()
        {
            if (_boardTransform == null) return;
            
            _boardTransform.localScale = Vector3.one;
            _boardTransform.localPosition = Vector3.zero;
            if (_boardCanvasGroup != null)
            {
                _boardCanvasGroup.alpha = 1f;
            }
        }

        /// <summary>
        /// Shows world title during transition.
        /// </summary>
        public IEnumerator ShowWorldTitle(string worldName, Color worldColor)
        {
            EnsureWorldTitleUI();
            
            if (_worldTitleText == null || _worldTitleCanvasGroup == null)
                yield break;

            _worldTitleText.text = worldName;
            _worldTitleText.color = worldColor;
            _worldTitleCanvasGroup.alpha = 0f;
            _worldTitleText.gameObject.SetActive(true);

            // Fade in
            float fadeTime = _config.worldFlashDuration;
            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                _worldTitleCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeTime);
                yield return null;
            }

            // Hold
            yield return new WaitForSeconds(_config.worldTitleDuration);

            // Fade out
            elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                _worldTitleCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeTime);
                yield return null;
            }

            _worldTitleText.gameObject.SetActive(false);
        }

        private IEnumerator FlipOut(FlipDirection direction, bool fast)
        {
            if (_boardTransform == null) yield break;

            float duration = fast ? _config.flipDuration * 0.5f : _config.flipDuration;
            
            // Try to sync with next beat
            BeatClock beatClock = AudioManager.Instance?.BeatClock;
            if (beatClock != null && beatClock.IsRunning)
            {
                float timeUntilBeat = beatClock.GetTimeUntilNextBeat();
                if (timeUntilBeat > 0.05f && timeUntilBeat < duration * 2f)
                {
                    duration = timeUntilBeat;
                }
            }

            Vector3 originalScale = _boardTransform.localScale;
            Vector3 originalPosition = _boardTransform.position;
            float originalAlpha = _boardCanvasGroup != null ? _boardCanvasGroup.alpha : 1f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = _config.flipEasing.Evaluate(elapsed / duration);

                // Squash along flip axis
                Vector3 scale = originalScale;
                Vector3 offset = Vector3.zero;
                
                switch (direction)
                {
                    case FlipDirection.Right:
                        scale.x = Mathf.Lerp(1f, _config.squashAmount, t);
                        offset.x = Mathf.Lerp(0f, 2f, t);
                        break;
                    case FlipDirection.Left:
                        scale.x = Mathf.Lerp(1f, _config.squashAmount, t);
                        offset.x = Mathf.Lerp(0f, -2f, t);
                        break;
                    case FlipDirection.Down:
                        scale.y = Mathf.Lerp(1f, _config.squashAmount, t);
                        offset.y = Mathf.Lerp(0f, -2f, t);
                        break;
                    case FlipDirection.Up:
                        scale.y = Mathf.Lerp(1f, _config.squashAmount, t);
                        offset.y = Mathf.Lerp(0f, 2f, t);
                        break;
                }

                _boardTransform.localScale = scale;
                _boardTransform.position = originalPosition + offset;

                if (_boardCanvasGroup != null)
                {
                    float darken = Mathf.Lerp(1f, _config.darkenMultiplier, t);
                    _boardCanvasGroup.alpha = originalAlpha * darken;
                }

                yield return null;
            }

            // Fully squashed and off-screen
            _boardTransform.localScale = Vector3.zero;
            if (_boardCanvasGroup != null)
            {
                _boardCanvasGroup.alpha = 0f;
            }
        }

        private IEnumerator FlipIn(FlipDirection direction, bool fast)
        {
            if (_boardTransform == null) yield break;

            float duration = fast ? _config.flipDuration * 0.5f : _config.flipDuration;

            Vector3 targetScale = Vector3.one;
            Vector3 targetPosition = _boardTransform.position;
            float targetAlpha = 1f;

            // Start from opposite edge
            Vector3 startOffset = Vector3.zero;
            switch (direction)
            {
                case FlipDirection.Right:
                    startOffset.x = -2f;
                    break;
                case FlipDirection.Left:
                    startOffset.x = 2f;
                    break;
                case FlipDirection.Down:
                    startOffset.y = 2f;
                    break;
                case FlipDirection.Up:
                    startOffset.y = -2f;
                    break;
            }

            _boardTransform.position = targetPosition + startOffset;
            _boardTransform.localScale = Vector3.one * _config.squashAmount;
            if (_boardCanvasGroup != null)
            {
                _boardCanvasGroup.alpha = 0f;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = _config.flipEasing.Evaluate(elapsed / duration);

                // Un-squash and slide in
                Vector3 scale = targetScale;
                Vector3 offset = Vector3.Lerp(startOffset, Vector3.zero, t);
                
                switch (direction)
                {
                    case FlipDirection.Right:
                    case FlipDirection.Left:
                        scale.x = Mathf.Lerp(_config.squashAmount, 1f, t);
                        break;
                    case FlipDirection.Down:
                    case FlipDirection.Up:
                        scale.y = Mathf.Lerp(_config.squashAmount, 1f, t);
                        break;
                }

                _boardTransform.localScale = scale;
                _boardTransform.position = targetPosition + offset;

                if (_boardCanvasGroup != null)
                {
                    float brighten = Mathf.Lerp(_config.darkenMultiplier, 1f, t);
                    _boardCanvasGroup.alpha = targetAlpha * brighten;
                }

                yield return null;
            }

            // Fully restored
            _boardTransform.localScale = targetScale;
            _boardTransform.position = targetPosition;
            if (_boardCanvasGroup != null)
            {
                _boardCanvasGroup.alpha = targetAlpha;
            }
        }

        private void EnsureWorldTitleUI()
        {
            if (_worldTitleText != null) return;

            // Find or create canvas for world title
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("WorldTitleCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100; // Above everything
                canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }

            // Create world title text
            GameObject titleObj = new GameObject("WorldTitleText");
            titleObj.transform.SetParent(canvas.transform, false);
            
            _worldTitleText = titleObj.AddComponent<TextMeshProUGUI>();
            _worldTitleText.fontSize = 72;
            _worldTitleText.alignment = TextAlignmentOptions.Center;
            _worldTitleText.fontStyle = FontStyles.Bold;
            _worldTitleText.color = Color.white;
            
            RectTransform rectTransform = titleObj.GetComponent<RectTransform>();
            rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.sizeDelta = new Vector2(800, 200);
            rectTransform.anchoredPosition = Vector2.zero;
            
            _worldTitleCanvasGroup = titleObj.AddComponent<CanvasGroup>();
            _worldTitleCanvasGroup.alpha = 0f;
            
            titleObj.SetActive(false);
        }

        /// <summary>
        /// Resets level index (called when starting a new run).
        /// </summary>
        public void ResetLevelIndex()
        {
            _levelIndex = 0;
        }
    }
}
