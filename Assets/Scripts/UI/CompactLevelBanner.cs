using System.Collections;
using NeonRecall.Game.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Compact level banner that slides in at top/bottom, doesn't cover the board.
    /// Auto-loads config from Resources.
    /// </summary>
    public class CompactLevelBanner : MonoBehaviour
    {
        private BoardTransitionConfig _config;
        private CanvasGroup _canvasGroup;
        private RectTransform _rectTransform;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _subtitleText;
        private Image _background;
        private Coroutine _currentAnimation;

        private static CompactLevelBanner _instance;
        public static CompactLevelBanner Instance => _instance;

        public static CompactLevelBanner GetOrCreate()
        {
            if (_instance != null) return _instance;

            // Find or create canvas
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObj = new GameObject("CompactBannerCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000; // High but not blocking
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }

            GameObject bannerObj = new GameObject("CompactLevelBanner");
            bannerObj.transform.SetParent(canvas.transform, false);
            
            return bannerObj.AddComponent<CompactLevelBanner>();
        }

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
            BuildUI();
        }

        private void LoadConfig()
        {
            _config = Resources.Load<BoardTransitionConfig>("BoardTransitionConfig_Default");
            if (_config == null)
            {
                _config = ScriptableObject.CreateInstance<BoardTransitionConfig>();
            }
        }

        private void BuildUI()
        {
            _rectTransform = gameObject.AddComponent<RectTransform>();
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;

            // Position at top or bottom
            _rectTransform.anchorMin = new Vector2(0, _config.bannerAtTop ? 1 : 0);
            _rectTransform.anchorMax = new Vector2(1, _config.bannerAtTop ? 1 : 0);
            _rectTransform.pivot = new Vector2(0.5f, _config.bannerAtTop ? 1 : 0);
            _rectTransform.sizeDelta = new Vector2(0, 120); // Height
            _rectTransform.anchoredPosition = Vector2.zero;

            // Background
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            
            _background = bgObj.AddComponent<Image>();
            _background.color = new Color(0f, 0f, 0f, 0.8f);

            // Title text
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.1f, 0.5f);
            titleRect.anchorMax = new Vector2(0.9f, 0.9f);
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            
            _titleText = titleObj.AddComponent<TextMeshProUGUI>();
            _titleText.fontSize = 48;
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.color = Color.white;

            // Subtitle text
            GameObject subtitleObj = new GameObject("SubtitleText");
            subtitleObj.transform.SetParent(transform, false);
            RectTransform subtitleRect = subtitleObj.AddComponent<RectTransform>();
            subtitleRect.anchorMin = new Vector2(0.1f, 0.1f);
            subtitleRect.anchorMax = new Vector2(0.9f, 0.5f);
            subtitleRect.offsetMin = Vector2.zero;
            subtitleRect.offsetMax = Vector2.zero;
            
            _subtitleText = subtitleObj.AddComponent<TextMeshProUGUI>();
            _subtitleText.fontSize = 24;
            _subtitleText.alignment = TextAlignmentOptions.Center;
            _subtitleText.color = new Color(1f, 1f, 1f, 0.8f);
        }

        public void ShowBanner(string title, string subtitle = "", Color? color = null)
        {
            if (_currentAnimation != null)
            {
                StopCoroutine(_currentAnimation);
            }

            _currentAnimation = StartCoroutine(ShowBannerCoroutine(title, subtitle, color ?? Color.white));
        }

        private IEnumerator ShowBannerCoroutine(string title, string subtitle, Color color)
        {
            _titleText.text = title;
            _titleText.color = color;
            _subtitleText.text = subtitle;
            _subtitleText.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));

            // Start off-screen
            float startY = _config.bannerAtTop ? 150f : -150f;
            _rectTransform.anchoredPosition = new Vector2(0, startY);
            _canvasGroup.alpha = 1f;

            // Slide in
            float elapsed = 0f;
            while (elapsed < _config.bannerSlideDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / _config.bannerSlideDuration);
                _rectTransform.anchoredPosition = Vector2.Lerp(new Vector2(0, startY), Vector2.zero, t);
                yield return null;
            }

            _rectTransform.anchoredPosition = Vector2.zero;

            // Hold
            yield return new WaitForSeconds(_config.bannerHoldDuration);

            // Slide out
            elapsed = 0f;
            while (elapsed < _config.bannerSlideDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / _config.bannerSlideDuration);
                _rectTransform.anchoredPosition = Vector2.Lerp(Vector2.zero, new Vector2(0, startY), t);
                _canvasGroup.alpha = 1f - t;
                yield return null;
            }

            _canvasGroup.alpha = 0f;
            _currentAnimation = null;
        }
    }
}
