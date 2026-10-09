using System.Collections;
using NeonRecall.Progression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// Full-screen level introduction card for Endless Arcade: world icon, "LEVEL X"
    /// and the world name, shown while the new world's music comes in so the player
    /// can vibe with the theme before the sequence starts. Tap anywhere to skip.
    /// Builds all of its UI at runtime, so no scene setup is required.
    /// </summary>
    public class LevelIntroController : MonoBehaviour, IPointerClickHandler
    {
        [Header("Timing")]
        [Tooltip("Fade-in duration of the intro card (seconds).")]
        [SerializeField] private float _fadeInDuration = 0.35f;
        [Tooltip("How long the card holds fully visible while the music vibes (seconds).")]
        [SerializeField] private float _holdDuration = 2.5f;
        [Tooltip("Fade-out duration of the intro card (seconds).")]
        [SerializeField] private float _fadeOutDuration = 0.4f;

        [Header("Look")]
        [Tooltip("Opacity of the full-screen dim behind the card (0-1).")]
        [SerializeField] private float _dimAlpha = 0.6f;
        [SerializeField] private Color _cardColor = new Color(0.05f, 0.05f, 0.12f, 0.92f);

        private CanvasGroup _canvasGroup;
        private Image _dimImage;
        private Image _iconImage;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _levelText;
        private TMP_Text _worldNameText;
        private TMP_Text _skipHintText;
#endif

        private bool _visualsBuilt;
        private bool _skipRequested;
        private Coroutine _introCoroutine;
        private System.Action _onComplete;

        public bool IsShowing => _introCoroutine != null;

        /// <summary>
        /// Finds the existing controller or creates one on its own dedicated canvas.
        /// A dedicated canvas is essential: the HUD canvas is held at CanvasGroup
        /// alpha 0 until the round starts, which would render the intro invisible.
        /// </summary>
        public static LevelIntroController GetOrCreate()
        {
            var existing = FindObjectOfType<LevelIntroController>(true);
            if (existing != null)
            {
                return existing;
            }

            var canvasGo = new GameObject("LevelIntroCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000; // Above every other canvas in the scene

            // Match the scaling of the rest of the UI so sizes/fonts look consistent
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            var referenceScaler = FindReferenceScaler();
            if (referenceScaler != null)
            {
                scaler.uiScaleMode = referenceScaler.uiScaleMode;
                scaler.referenceResolution = referenceScaler.referenceResolution;
                scaler.screenMatchMode = referenceScaler.screenMatchMode;
                scaler.matchWidthOrHeight = referenceScaler.matchWidthOrHeight;
                scaler.referencePixelsPerUnit = referenceScaler.referencePixelsPerUnit;
            }

            canvasGo.AddComponent<GraphicRaycaster>(); // Needed for tap-to-skip

            var go = new GameObject("LevelIntroOverlay", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvasGo.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go.AddComponent<LevelIntroController>();
        }

        private static CanvasScaler FindReferenceScaler()
        {
            foreach (var scaler in FindObjectsOfType<CanvasScaler>())
            {
                if (scaler.isActiveAndEnabled)
                {
                    return scaler;
                }
            }
            return null;
        }

        private void Awake()
        {
            BuildVisuals();
            SetVisible(false);
        }

        /// <summary>
        /// Shows the intro card for the given level/world, then invokes onComplete
        /// after the card fades out (or the player taps to skip).
        /// </summary>
        public void ShowIntro(int level, WorldData world, System.Action onComplete)
        {
            string subtitle = world != null ? world.WorldName.ToUpperInvariant() : string.Empty;
            Color subtitleColor = world != null ? world.PrimaryColor : Color.white;
            ShowIntro($"LEVEL {level}", subtitle, subtitleColor, world, onComplete);
        }

        /// <summary>
        /// Shows the intro card with a custom title/subtitle (e.g. the "CAMPAIGN
        /// COMPLETE" celebration), then invokes onComplete after the fade-out.
        /// </summary>
        public void ShowIntro(string title, string subtitle, Color subtitleColor, WorldData world, System.Action onComplete)
        {
            // Coroutines can't run on an inactive object - never strand the caller,
            // gameplay is held until the completion callback fires.
            if (!gameObject.activeInHierarchy)
            {
                Debug.LogWarning("[LevelIntroController] Overlay inactive - skipping intro.");
                onComplete?.Invoke();
                return;
            }

            BuildVisuals();

            // If an intro is already running, finish it instantly so its callback
            // still fires before the new one starts.
            if (_introCoroutine != null)
            {
                StopCoroutine(_introCoroutine);
                _introCoroutine = null;
                var pending = _onComplete;
                _onComplete = null;
                pending?.Invoke();
            }

            _onComplete = onComplete;
            _skipRequested = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_levelText != null)
            {
                _levelText.text = title;
            }

            if (_worldNameText != null)
            {
                _worldNameText.text = subtitle;
                _worldNameText.color = subtitleColor;
            }
#endif

            if (_iconImage != null)
            {
                Sprite icon = world != null ? world.WorldIcon : null;
                _iconImage.sprite = icon;
                _iconImage.enabled = icon != null;
            }

            transform.SetAsLastSibling(); // Render on top of the HUD
            _introCoroutine = StartCoroutine(IntroRoutine());
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            _skipRequested = true;
        }

        private IEnumerator IntroRoutine()
        {
            SetVisible(true);

            for (float elapsed = 0f; elapsed < _fadeInDuration && !_skipRequested; elapsed += Time.deltaTime)
            {
                _canvasGroup.alpha = Mathf.Clamp01(elapsed / _fadeInDuration);
                yield return null;
            }
            _canvasGroup.alpha = 1f;

            for (float elapsed = 0f; elapsed < _holdDuration && !_skipRequested; elapsed += Time.deltaTime)
            {
                yield return null;
            }

            for (float elapsed = 0f; elapsed < _fadeOutDuration; elapsed += Time.deltaTime)
            {
                _canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / _fadeOutDuration);
                yield return null;
            }

            SetVisible(false);
            _introCoroutine = null;

            var callback = _onComplete;
            _onComplete = null;
            callback?.Invoke();
        }

        private void SetVisible(bool visible)
        {
            _canvasGroup.alpha = 0f; // Alpha is animated by the intro routine
            _canvasGroup.blocksRaycasts = visible;
            _canvasGroup.interactable = visible;
            if (_dimImage != null)
            {
                _dimImage.raycastTarget = visible; // Capture the tap-to-skip only while shown
            }

            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(visible);
            }
        }

        private void BuildVisuals()
        {
            if (_visualsBuilt)
            {
                return;
            }

            _canvasGroup = gameObject.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            _canvasGroup.alpha = 0f;

            // Full-screen dim; also the raycast target that receives the skip tap
            _dimImage = gameObject.GetComponent<Image>();
            if (_dimImage == null)
            {
                _dimImage = gameObject.AddComponent<Image>();
            }
            _dimImage.color = new Color(0f, 0f, 0f, _dimAlpha);
            _dimImage.raycastTarget = false;

            // Centered card
            var cardGo = new GameObject("Card", typeof(RectTransform));
            var cardRect = (RectTransform)cardGo.transform;
            cardRect.SetParent(transform, false);
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(520f, 460f);
            var cardImage = cardGo.AddComponent<Image>();
            cardImage.color = _cardColor;
            cardImage.raycastTarget = false;

            // World icon at the top of the card
            var iconGo = new GameObject("WorldIcon", typeof(RectTransform));
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.SetParent(cardRect, false);
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.anchoredPosition = new Vector2(0f, -28f);
            iconRect.sizeDelta = new Vector2(180f, 180f);
            _iconImage = iconGo.AddComponent<Image>();
            _iconImage.preserveAspect = true;
            _iconImage.raycastTarget = false;
            _iconImage.enabled = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _levelText = CreateLabel(cardRect, "LevelText", 44f, new Vector2(0f, -222f), 56f);
            _levelText.color = Color.white;

            // Subtitle can be long (modifier taglines, campaign finale): top-aligned
            // so wrapping grows downward (middle alignment expands up into the title),
            // with auto-sizing so two lines always fit the box.
            _worldNameText = CreateLabel(cardRect, "WorldNameText", 32f, new Vector2(0f, -286f), 84f);
            _worldNameText.alignment = TextAlignmentOptions.Top;
            _worldNameText.enableAutoSizing = true;
            _worldNameText.fontSizeMax = 32f;
            _worldNameText.fontSizeMin = 20f;

            _skipHintText = CreateLabel(cardRect, "SkipHint", 16f, new Vector2(0f, -392f), 30f);
            _skipHintText.text = "TAP TO SKIP";
            _skipHintText.color = new Color(1f, 1f, 1f, 0.45f);
#endif

            _visualsBuilt = true;
        }

#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private static TMP_Text CreateLabel(RectTransform parent, string labelName, float fontSize, Vector2 offsetFromTop, float height = 56f)
        {
            var go = new GameObject(labelName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = offsetFromTop;
            rect.sizeDelta = new Vector2(480f, height);

            var text = go.AddComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
#endif
    }
}
