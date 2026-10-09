using System.Collections;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.UI
{
    /// <summary>
    /// HUD bar for the Endless Arcade energy (life) resource. Sits in the top-left
    /// slot, filling green when healthy and shifting to red as it drains. Every
    /// change is made loud: live numbers on the bar, a floating +/- popup, a green
    /// pulse on gain, and a shake + red flash + punch on drain. Builds its own
    /// visuals at runtime so the scene only needs an empty anchored GameObject.
    ///
    /// While energy is active it hides the RoundMeter (which shares the slot) and
    /// restores it when the run ends or a non-energy mode starts.
    /// </summary>
    public class EnergyMeterController : MonoBehaviour
    {
        [Header("Colors")]
        [SerializeField] private Color _fullColor = new Color(0.2f, 1f, 0.55f, 1f);   // neon green
        [SerializeField] private Color _midColor = new Color(1f, 0.85f, 0.2f, 1f);    // yellow
        [SerializeField] private Color _emptyColor = new Color(1f, 0.25f, 0.3f, 1f);  // red
        [SerializeField] private Color _backgroundColor = new Color(0.08f, 0.08f, 0.14f, 0.85f);

        [Header("Animation")]
        [SerializeField] private float _fillLerpSpeed = 4f;
        [Tooltip("Duration of the red flash + shake when energy drains (seconds).")]
        [SerializeField] private float _drainFlashDuration = 0.6f;
        [SerializeField] private float _drainPunchScale = 1.35f;
        [Tooltip("Horizontal shake distance on drain (pixels).")]
        [SerializeField] private float _drainShakeAmount = 10f;
        [Tooltip("Duration of the green pulse when energy is gained (seconds).")]
        [SerializeField] private float _gainPulseDuration = 0.4f;
        [SerializeField] private float _gainPunchScale = 1.12f;

        [Header("Change Popup")]
        [Tooltip("How long the floating +/- number stays visible (seconds).")]
        [SerializeField] private float _popupDuration = 0.9f;
        [Tooltip("How far the floating +/- number rises (pixels).")]
        [SerializeField] private float _popupRiseDistance = 46f;

        private RectTransform _fillRect;
        private Image _fillImage;
        private Image _backgroundImage;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _label;
        private TMP_Text _popupText;
        private RectTransform _popupRect;
#endif

        private float _targetPct = 1f;
        private float _displayedPct = 1f;
        private int _lastEnergy = -1;
        private int _maxEnergy = 100;
        private bool _visualsBuilt = false;
        private Coroutine _feedbackCoroutine;
        private Coroutine _popupCoroutine;
        private Vector2 _basePosition;
        private RectTransform _rectTransform;
        private GameObject _hiddenRoundMeter;

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
            _basePosition = _rectTransform.anchoredPosition;
            BuildVisuals();
            SetVisible(false);
            EventBus.OnEnergyChanged += OnEnergyChanged;
            EventBus.OnRunStarted += OnRunStarted;
        }

        private void OnDestroy()
        {
            EventBus.OnEnergyChanged -= OnEnergyChanged;
            EventBus.OnRunStarted -= OnRunStarted;
        }

        private void Update()
        {
            if (!_visualsBuilt || _fillRect == null)
            {
                return;
            }

            _displayedPct = Mathf.MoveTowards(_displayedPct, _targetPct, _fillLerpSpeed * Time.deltaTime);
            _fillRect.anchorMax = new Vector2(Mathf.Clamp01(_displayedPct), 1f);
            _fillRect.offsetMin = Vector2.zero;
            _fillRect.offsetMax = Vector2.zero;

            if (_fillImage != null && _feedbackCoroutine == null)
            {
                _fillImage.color = EvaluateFillColor(_displayedPct);
            }
        }

        /// <summary>
        /// Any run start defaults to hidden (RoundMeter restored); the arcade
        /// EnergySystem.BeginRun publishes an energy event right after, which shows it.
        /// </summary>
        private void OnRunStarted(Game.Run.RunController run)
        {
            SetVisible(false);
        }

        private void OnEnergyChanged(int current, int max)
        {
            SetVisible(true);

            _maxEnergy = max;
            _targetPct = max > 0 ? (float)current / max : 0f;

            int delta = _lastEnergy >= 0 ? current - _lastEnergy : 0;
            bool isFirstEvent = _lastEnergy < 0;
            _lastEnergy = current;

            UpdateLabel(current, max);

            if (isFirstEvent || delta == 0 || !gameObject.activeInHierarchy)
            {
                return;
            }

            ShowChangePopup(delta);

            if (_feedbackCoroutine != null)
            {
                StopCoroutine(_feedbackCoroutine);
            }
            _feedbackCoroutine = StartCoroutine(delta < 0 ? DrainFeedback() : GainFeedback());
        }

        private void UpdateLabel(int current, int max)
        {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_label != null)
            {
                _label.text = $"ENERGY {current}/{max}";
            }
#endif
        }

        private void SetVisible(bool visible)
        {
            if (!_visualsBuilt)
            {
                return;
            }

            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(visible);
            }

            if (visible)
            {
                // Take over the top-left slot from the RoundMeter
                if (_hiddenRoundMeter == null)
                {
                    var roundMeter = FindObjectOfType<RoundMeterController>();
                    if (roundMeter != null && roundMeter.gameObject.activeSelf)
                    {
                        _hiddenRoundMeter = roundMeter.gameObject;
                        _hiddenRoundMeter.SetActive(false);
                    }
                }
            }
            else
            {
                _lastEnergy = -1;
                if (_hiddenRoundMeter != null)
                {
                    _hiddenRoundMeter.SetActive(true);
                    _hiddenRoundMeter = null;
                }
#if TMP_PRESENT || UNITY_TEXTMESHPRO
                if (_popupText != null)
                {
                    _popupText.gameObject.SetActive(false);
                }
#endif
            }
        }

        private Color EvaluateFillColor(float pct)
        {
            // green -> yellow across the top half, yellow -> red across the bottom half
            return pct > 0.5f
                ? Color.Lerp(_midColor, _fullColor, (pct - 0.5f) * 2f)
                : Color.Lerp(_emptyColor, _midColor, pct * 2f);
        }

        /// <summary>
        /// Floating "+10" / "-30" that rises out of the bar and fades. This is the
        /// clearest signal of what just happened to the player's energy.
        /// </summary>
        private void ShowChangePopup(int delta)
        {
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            if (_popupText == null)
            {
                return;
            }

            _popupText.gameObject.SetActive(true);
            _popupText.text = delta > 0 ? $"+{delta}" : delta.ToString();
            _popupText.color = delta > 0 ? _fullColor : _emptyColor;

            if (_popupCoroutine != null)
            {
                StopCoroutine(_popupCoroutine);
            }
            _popupCoroutine = StartCoroutine(AnimatePopup());
#endif
        }

#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private IEnumerator AnimatePopup()
        {
            float elapsed = 0f;
            Vector2 start = new Vector2(0f, -8f);
            Color baseColor = _popupText.color;

            while (elapsed < _popupDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _popupDuration);

                _popupRect.anchoredPosition = start + new Vector2(0f, _popupRiseDistance * t);
                // Hold full opacity for the first third, then fade
                float alpha = t < 0.33f ? 1f : 1f - ((t - 0.33f) / 0.67f);
                _popupText.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);

                yield return null;
            }

            _popupText.gameObject.SetActive(false);
            _popupCoroutine = null;
        }
#endif

        private IEnumerator DrainFeedback()
        {
            float elapsed = 0f;

            while (elapsed < _drainFlashDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _drainFlashDuration);

                // Hard white -> red -> settle so the hit reads even in peripheral vision
                if (_fillImage != null)
                {
                    Color flashColor = t < 0.4f
                        ? Color.Lerp(Color.white, _emptyColor, t / 0.4f)
                        : Color.Lerp(_emptyColor, EvaluateFillColor(_displayedPct), (t - 0.4f) / 0.6f);
                    _fillImage.color = flashColor;
                }

                // Punch + horizontal shake, both decaying over the duration
                float decay = 1f - t;
                transform.localScale = Vector3.one * Mathf.Lerp(1f, _drainPunchScale, decay);
                float shake = Mathf.Sin(elapsed * 55f) * _drainShakeAmount * decay;
                _rectTransform.anchoredPosition = _basePosition + new Vector2(shake, 0f);

                yield return null;
            }

            transform.localScale = Vector3.one;
            _rectTransform.anchoredPosition = _basePosition;
            _feedbackCoroutine = null;
        }

        private IEnumerator GainFeedback()
        {
            float elapsed = 0f;

            while (elapsed < _gainPulseDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / _gainPulseDuration);

                // Bright green pulse that settles into the normal fill color
                if (_fillImage != null)
                {
                    Color bright = Color.Lerp(Color.white, _fullColor, 0.5f);
                    _fillImage.color = Color.Lerp(bright, EvaluateFillColor(_displayedPct), t);
                }

                float punchT = t < 0.5f ? (t * 2f) : (2f - t * 2f);
                transform.localScale = Vector3.one * Mathf.Lerp(1f, _gainPunchScale, punchT);

                yield return null;
            }

            transform.localScale = Vector3.one;
            _feedbackCoroutine = null;
        }

        /// <summary>
        /// Creates the bar hierarchy (background + fill + label + popup) as children.
        /// Anchor-based fill avoids needing a Filled-type sprite.
        /// </summary>
        private void BuildVisuals()
        {
            if (_visualsBuilt)
            {
                return;
            }

            _backgroundImage = CreateImageChild("Background", _backgroundColor);
            StretchToParent((RectTransform)_backgroundImage.transform);

            _fillImage = CreateImageChild("Fill", _fullColor);
            _fillRect = (RectTransform)_fillImage.transform;
            _fillRect.anchorMin = new Vector2(0f, 0f);
            _fillRect.anchorMax = new Vector2(1f, 1f);
            _fillRect.offsetMin = Vector2.zero;
            _fillRect.offsetMax = Vector2.zero;
            _fillRect.pivot = new Vector2(0f, 0.5f);

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            StretchToParent(labelRect);
            _label = labelGo.AddComponent<TextMeshProUGUI>();
            _label.text = "ENERGY";
            _label.fontSize = 18f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.white;
            _label.raycastTarget = false;
            // Thick dark outline so the text reads over BOTH the bright green fill
            // (left side) and the dark empty background (right side)
            _label.outlineWidth = 0.3f;
            _label.outlineColor = new Color32(0, 0, 0, 255);

            // Floating +/- popup, anchored to the bottom center of the bar
            var popupGo = new GameObject("ChangePopup", typeof(RectTransform));
            popupGo.transform.SetParent(transform, false);
            _popupRect = (RectTransform)popupGo.transform;
            _popupRect.anchorMin = new Vector2(0.5f, 0f);
            _popupRect.anchorMax = new Vector2(0.5f, 0f);
            _popupRect.sizeDelta = new Vector2(120f, 40f);
            _popupRect.anchoredPosition = new Vector2(0f, -8f);
            _popupText = popupGo.AddComponent<TextMeshProUGUI>();
            _popupText.fontSize = 30f;
            _popupText.fontStyle = FontStyles.Bold;
            _popupText.alignment = TextAlignmentOptions.Center;
            _popupText.raycastTarget = false;
            _popupText.outlineWidth = 0.2f;
            _popupText.outlineColor = Color.black;
            popupGo.SetActive(false);
#endif

            _visualsBuilt = true;
        }

        private Image CreateImageChild(string childName, Color color)
        {
            var go = new GameObject(childName, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void StretchToParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
