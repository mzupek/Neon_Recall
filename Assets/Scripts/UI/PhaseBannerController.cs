using System.Collections;
using NeonRecall.Game.Pattern;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Shows a phase banner so the player always knows whether to watch or respond.
    /// "WATCH" stays visible during pattern playback; "YOUR TURN" appears when input
    /// opens and fades out shortly after. Driven by PatternManager.OnStateChanged.
    /// </summary>
    public class PhaseBannerController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject _bannerPanel;
        [SerializeField] private TextMeshProUGUI _bannerText;

        // Fallback to Unity UI Text if TextMeshPro not available
        #if !TMP_PRESENT && !UNITY_TEXTMESHPRO
        [SerializeField] private Text _bannerTextLegacy;
        #endif

        [Header("Behavior")]
        [Tooltip("Text shown while the pattern is playing back.")]
        [SerializeField] private string _watchText = "WATCH";
        [Tooltip("Text shown when player input opens.")]
        [SerializeField] private string _yourTurnText = "YOUR TURN";
        [Tooltip("Delay before showing YOUR TURN, to line up with PatternManager's input delay after playback (seconds).")]
        [SerializeField] private float _yourTurnShowDelay = 0.5f;
        [Tooltip("How long YOUR TURN stays fully visible before fading (seconds).")]
        [SerializeField] private float _yourTurnHoldDuration = 0.6f;
        [Tooltip("Fade-out duration for YOUR TURN (seconds).")]
        [SerializeField] private float _yourTurnFadeDuration = 0.4f;

        [Header("Colors")]
        [SerializeField] private Color _watchColor = new Color(1f, 0.75f, 0.2f);   // amber: observe
        [SerializeField] private Color _yourTurnColor = new Color(0.3f, 1f, 0.5f); // green: go

        [Header("Contrast")]
        [Tooltip("Optional backdrop image on the banner panel. Auto-found on the panel if not assigned.")]
        [SerializeField] private Image _backgroundImage;
        [Tooltip("Backdrop color behind the banner text (dark + semi-transparent separates it from the board).")]
        [SerializeField] private Color _backgroundColor = new Color(0f, 0f, 0f, 0.65f);
        [Tooltip("Black outline width around the banner text (TextMeshPro only).")]
        [Range(0f, 1f)]
        [SerializeField] private float _textOutlineWidth = 0.25f;
        [SerializeField] private Color _textOutlineColor = Color.black;
        [Tooltip("Scale punch when the banner appears (1 = no punch).")]
        [SerializeField] private float _appearPunchScale = 1.15f;
        [SerializeField] private float _appearPunchDuration = 0.15f;

        [Header("Watch Dimming")]
        [Tooltip("How long WATCH stays fully visible before dimming so the pattern underneath is unobstructed (seconds).")]
        [SerializeField] private float _watchProminentDuration = 0.7f;
        [Tooltip("Banner alpha while the pattern is playing (0 = invisible, 1 = fully opaque).")]
        [Range(0f, 1f)]
        [SerializeField] private float _watchDimmedAlpha = 0.3f;
        [Tooltip("How fast WATCH fades from prominent to dimmed (seconds).")]
        [SerializeField] private float _watchDimFadeDuration = 0.35f;

        [Header("System References")]
        [Tooltip("Auto-found if not assigned.")]
        [SerializeField] private PatternManager _patternManager;

        private CanvasGroup _canvasGroup;
        private Coroutine _fadeCoroutine;
        private Coroutine _punchCoroutine;
        private Vector3 _panelBaseScale = Vector3.one;

        // Level-modifier overrides (e.g. "REVERSE!" instead of "YOUR TURN") so the
        // active twist stays visible every round of the level. Null = default text.
        private string _watchTextOverride;
        private string _recallTextOverride;
        private Color _modifierColor = Color.white;

        /// <summary>
        /// Overrides the WATCH / YOUR TURN texts for the current level's modifier.
        /// Pass null for either text to keep its default. Clear with ClearModifierBanner().
        /// </summary>
        public void SetModifierBanner(string watchText, string recallText, Color color)
        {
            _watchTextOverride = watchText;
            _recallTextOverride = recallText;
            _modifierColor = color;
        }

        public void ClearModifierBanner()
        {
            _watchTextOverride = null;
            _recallTextOverride = null;
        }

        private void Awake()
        {
            if (_patternManager == null)
            {
                _patternManager = FindObjectOfType<PatternManager>();
            }

            // CanvasGroup lets us fade without touching per-element alphas
            if (_bannerPanel != null)
            {
                _canvasGroup = _bannerPanel.GetComponent<CanvasGroup>();
                if (_canvasGroup == null)
                {
                    _canvasGroup = _bannerPanel.AddComponent<CanvasGroup>();
                }
                _panelBaseScale = _bannerPanel.transform.localScale;

                // Dark backdrop so the banner separates from the glowing board
                if (_backgroundImage == null)
                {
                    _backgroundImage = _bannerPanel.GetComponent<Image>();
                }
                if (_backgroundImage != null)
                {
                    _backgroundImage.color = _backgroundColor;
                }

                _bannerPanel.SetActive(false);
            }

            // Text outline for readability over bright tiles
            #if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_bannerText != null && _textOutlineWidth > 0f)
            {
                _bannerText.fontStyle |= FontStyles.Bold;
                _bannerText.outlineWidth = _textOutlineWidth;
                _bannerText.outlineColor = _textOutlineColor;
            }
            #endif

            if (_patternManager != null)
            {
                _patternManager.OnStateChanged += HandleStateChanged;
            }
            else
            {
                Debug.LogWarning("[PhaseBannerController] PatternManager not found - phase banner will not update.");
            }
        }

        private void OnDestroy()
        {
            if (_patternManager != null)
            {
                _patternManager.OnStateChanged -= HandleStateChanged;
            }
        }

        /// <summary>
        /// Shows a one-off announcement (e.g. "LEVEL 2") that holds, then fades out.
        /// Used by the Endless Arcade level-up transition.
        /// </summary>
        public void ShowAnnouncement(string text, Color color, float holdSeconds = 1.2f)
        {
            if (_bannerPanel == null)
            {
                return;
            }

            ShowBanner(text, color, fadeOut: false);
            StopFade();
            _fadeCoroutine = StartCoroutine(FadeOutAfterHold(holdSeconds));
        }

        private void HandleStateChanged(PatternManager.RoundState state)
        {
            switch (state)
            {
                case PatternManager.RoundState.PlayingPattern:
                    ShowBanner(
                        !string.IsNullOrEmpty(_watchTextOverride) ? _watchTextOverride : _watchText,
                        !string.IsNullOrEmpty(_watchTextOverride) ? _modifierColor : _watchColor,
                        fadeOut: false);
                    // After a short prominent beat, dim WATCH so it doesn't obstruct
                    // the pattern playing underneath (it stays as a faint reminder).
                    _fadeCoroutine = StartCoroutine(DimAfterProminentHold());
                    break;

                case PatternManager.RoundState.WaitingForInput:
                    StopFade();
                    _fadeCoroutine = StartCoroutine(ShowYourTurnAfterDelay());
                    break;

                case PatternManager.RoundState.RoundComplete:
                case PatternManager.RoundState.Failed:
                case PatternManager.RoundState.Idle:
                    HideBanner();
                    break;
            }
        }

        private void ShowBanner(string text, Color color, bool fadeOut)
        {
            if (_bannerPanel == null)
            {
                return;
            }

            StopFade();

            _bannerPanel.SetActive(true);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
            }

            SetBannerText(text, color);

            // Scale punch to draw the eye when the phase changes
            if (_appearPunchScale > 1f)
            {
                if (_punchCoroutine != null)
                {
                    StopCoroutine(_punchCoroutine);
                }
                _punchCoroutine = StartCoroutine(PunchScale());
            }

            if (fadeOut)
            {
                _fadeCoroutine = StartCoroutine(FadeOutAfterHold());
            }
        }

        private IEnumerator PunchScale()
        {
            Transform panelTransform = _bannerPanel.transform;
            float elapsed = 0f;

            while (elapsed < _appearPunchDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _appearPunchDuration);
                // Quick pop out, settle back: peak at t=0.5
                float punchT = t < 0.5f ? (t * 2f) : (2f - t * 2f);
                float scale = Mathf.Lerp(1f, _appearPunchScale, punchT);
                panelTransform.localScale = _panelBaseScale * scale;
                yield return null;
            }

            panelTransform.localScale = _panelBaseScale;
            _punchCoroutine = null;
        }

        private void HideBanner()
        {
            StopFade();

            if (_bannerPanel != null)
            {
                _bannerPanel.SetActive(false);
            }
        }

        private void StopFade()
        {
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
        }

        private IEnumerator DimAfterProminentHold()
        {
            yield return new WaitForSeconds(_watchProminentDuration);

            float startAlpha = _canvasGroup != null ? _canvasGroup.alpha : 1f;
            float elapsed = 0f;
            while (elapsed < _watchDimFadeDuration)
            {
                elapsed += Time.deltaTime;
                if (_canvasGroup != null)
                {
                    float t = Mathf.Clamp01(elapsed / _watchDimFadeDuration);
                    _canvasGroup.alpha = Mathf.Lerp(startAlpha, _watchDimmedAlpha, t);
                }
                yield return null;
            }

            _fadeCoroutine = null;
        }

        private IEnumerator ShowYourTurnAfterDelay()
        {
            // Keep WATCH visible during the short gap between playback ending and input opening
            if (_yourTurnShowDelay > 0f)
            {
                yield return new WaitForSeconds(_yourTurnShowDelay);
            }

            ShowBanner(
                !string.IsNullOrEmpty(_recallTextOverride) ? _recallTextOverride : _yourTurnText,
                !string.IsNullOrEmpty(_recallTextOverride) ? _modifierColor : _yourTurnColor,
                fadeOut: true);
        }

        private IEnumerator FadeOutAfterHold(float holdOverrideSeconds = -1f)
        {
            float holdSeconds = holdOverrideSeconds >= 0f ? holdOverrideSeconds : _yourTurnHoldDuration;
            yield return new WaitForSeconds(holdSeconds);

            float elapsed = 0f;
            while (elapsed < _yourTurnFadeDuration)
            {
                elapsed += Time.deltaTime;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / _yourTurnFadeDuration);
                }
                yield return null;
            }

            if (_bannerPanel != null)
            {
                _bannerPanel.SetActive(false);
            }
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
            }

            _fadeCoroutine = null;
        }

        private void SetBannerText(string text, Color color)
        {
            #if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_bannerText != null)
            {
                _bannerText.text = text;
                _bannerText.color = color;
            }
            #else
            if (_bannerTextLegacy != null)
            {
                _bannerTextLegacy.text = text;
                _bannerTextLegacy.color = color;
            }
            #endif
        }
    }
}
