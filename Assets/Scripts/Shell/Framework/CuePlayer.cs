using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Generic Adventure Lens cue runner: play media → hold on last frame → complete on tap.
    /// Nothing auto-advances on timers, clip end, or coroutine end alone — clip end only
    /// transitions Playing → Holding. Completion requires continue input after debounce.
    /// </summary>
    public sealed class CuePlayer : MonoBehaviour, ICue
    {
        public const float DefaultInputDebounceSec = 0.25f;

        private Canvas _promptCanvas;
        private CanvasGroup _promptGroup;
        private CanvasGroup _dimmerGroup;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _promptLabel;
#else
        private Text _promptLabel;
#endif
        private Coroutine _active;
        private bool _skipToHoldRequested;
        private bool _continueRequested;
        private bool _tapQueued;
        private Image _tapTargetImage;
        private bool _forceComplete;
        private float _cueStartUnscaled;
        private float _holdEnteredUnscaled;
        private float _debounceSec = DefaultInputDebounceSec;
        private Action _onEnterHold;
        private Action _onDismiss;

        /// <summary>Name of the full-screen tap target a touch (or a UI click) lands on while a cue is active.</summary>
        public const string TapTargetName = "CueTapTarget";

        /// <summary>The full-screen tap target (raycastable only while a cue is Playing or Holding).</summary>
        public Image TapTarget => _tapTargetImage;

        public string Id { get; private set; }
        public CuePhase Phase { get; private set; } = CuePhase.Idle;
        public bool IsCueActive => Phase == CuePhase.Playing || Phase == CuePhase.Holding;
        public float DebounceSec => _debounceSec;

        /// <summary>Raised when a fullscreen cue starts (true) or ends (false). Encounter hides pad/HUD.</summary>
        public static event Action<bool> FullscreenCueActiveChanged;

        /// <summary>Raise chrome-hide for non-CuePlayer beats (e.g. HACK! countdown).</summary>
        public static void NotifyFullscreen(bool active) => FullscreenCueActiveChanged?.Invoke(active);

        public static CuePlayer Create(Transform parent)
        {
            var go = new GameObject("CuePlayer");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            BattleLayerStack.StretchFull(rt);
            var player = go.AddComponent<CuePlayer>();
            player.BuildPrompt();
            return player;
        }

        public IEnumerator PlayAndHold(
            string cueId,
            IEnumerator playUntilHoldReady,
            float inputDebounceSec = DefaultInputDebounceSec,
            Action onEnterHold = null,
            Action onDismiss = null)
        {
            if (_active != null)
            {
                StopCoroutine(_active);
                _active = null;
            }

            _debounceSec = Mathf.Max(0f, inputDebounceSec);
            _onEnterHold = onEnterHold;
            _onDismiss = onDismiss;
            _skipToHoldRequested = false;
            _continueRequested = false;
            _tapQueued = false;
            _forceComplete = false;
            _cueStartUnscaled = Time.unscaledTime;
            _holdEnteredUnscaled = 0f;
            Id = cueId ?? "cue";
            Phase = CuePhase.Playing;
            SetPromptVisible(false);
            SetDimmerVisible(true);
            SetTapTarget(true);
            FullscreenCueActiveChanged?.Invoke(true);

            bool playbackDone = false;
            Exception playbackError = null;
            var playback = StartCoroutine(RunPlayback(playUntilHoldReady, () =>
            {
                playbackDone = true;
            }, ex =>
            {
                playbackError = ex;
                playbackDone = true;
            }));

            while (!playbackDone && !_skipToHoldRequested && !_forceComplete)
            {
                // Tap during play → hold only (never complete past hold).
                if (DebounceElapsed && ContinuePressed())
                {
                    _skipToHoldRequested = true;
                    break;
                }
                yield return null;
            }

            if (playback != null) StopCoroutine(playback);
            if (playbackError != null)
            {
                Debug.LogWarning($"[CuePlayer] cue '{Id}' playback error: {playbackError.Message}");
            }

            EnterHold();

            // Consume the skip-to-hold press — require a fresh press to dismiss.
            yield return null;
            yield return null;
            _continueRequested = false;

            while (!_forceComplete)
            {
                // Extra guard: ignore continue until a beat after entering hold (pad-solve bleed).
                bool holdDebounceOk = (Time.unscaledTime - _holdEnteredUnscaled) >= _debounceSec;
                if (DebounceElapsed && holdDebounceOk && (_continueRequested || ContinuePressed()))
                {
                    break;
                }
                PulsePrompt();
                yield return null;
            }

            SetPromptVisible(false);
            SetDimmerVisible(false);
            SetTapTarget(false);
            try { _onDismiss?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning($"[CuePlayer] onDismiss: {ex.Message}"); }

            Phase = CuePhase.Completed;
            FullscreenCueActiveChanged?.Invoke(false);
            Id = null;
            _active = null;
            _skipToHoldRequested = false;
            _continueRequested = false;
            _tapQueued = false;
            _forceComplete = false;
        }

        public void StartCue(
            string cueId,
            IEnumerator playUntilHoldReady,
            float inputDebounceSec = DefaultInputDebounceSec,
            Action onEnterHold = null,
            Action onDismiss = null)
        {
            if (_active != null) StopCoroutine(_active);
            _active = StartCoroutine(PlayAndHold(cueId, playUntilHoldReady, inputDebounceSec, onEnterHold, onDismiss));
        }

        public IEnumerator AwaitActive()
        {
            while (IsCueActive) yield return null;
        }

        public void DebugTapContinue()
        {
            if (Phase == CuePhase.Playing) _skipToHoldRequested = true;
            else if (Phase == CuePhase.Holding) _continueRequested = true;
        }

        public void ForceComplete()
        {
            _forceComplete = true;
            _skipToHoldRequested = true;
            _continueRequested = true;
            SetPromptVisible(false);
            SetDimmerVisible(false);
            SetTapTarget(false);
            if (Phase == CuePhase.Playing || Phase == CuePhase.Holding)
            {
                Phase = CuePhase.Completed;
                FullscreenCueActiveChanged?.Invoke(false);
            }
        }

        private bool DebounceElapsed => (Time.unscaledTime - _cueStartUnscaled) >= _debounceSec;

        private void EnterHold()
        {
            Phase = CuePhase.Holding;
            _holdEnteredUnscaled = Time.unscaledTime;
            SetDimmerVisible(true);
            SetPromptVisible(true);
            try { _onEnterHold?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning($"[CuePlayer] onEnterHold: {ex.Message}"); }
        }

        private IEnumerator RunPlayback(IEnumerator body, Action onDone, Action<Exception> onError)
        {
            if (body == null)
            {
                onDone?.Invoke();
                yield break;
            }

            while (true)
            {
                if (_skipToHoldRequested || _forceComplete)
                {
                    onDone?.Invoke();
                    yield break;
                }

                object current;
                try
                {
                    if (!body.MoveNext())
                    {
                        onDone?.Invoke();
                        yield break;
                    }
                    current = body.Current;
                }
                catch (Exception ex)
                {
                    onError?.Invoke(ex);
                    yield break;
                }

                yield return current;
            }
        }

        private void BuildPrompt()
        {
            // Root overlay — never parent under Stage/presenter or anchors go off-center.
            _promptCanvas = BattleLayerStack.EnsureOverlayCanvas("CueContinueCanvas", BattleLayerStack.CuePrompt);
            if (_promptCanvas.transform.parent != null)
                _promptCanvas.transform.SetParent(null, false);
            BattleLayerStack.StretchFull(_promptCanvas.GetComponent<RectTransform>());

            var dimGo = new GameObject("CueDimmer");
            dimGo.transform.SetParent(_promptCanvas.transform, false);
            var dimRt = dimGo.AddComponent<RectTransform>();
            BattleLayerStack.StretchFull(dimRt);
            var dimImg = dimGo.AddComponent<Image>();
            // Light veil only — VS/Results cards own their own plate dim/vignette.
            dimImg.color = new Color(0f, 0f, 0f, 0.12f);
            dimImg.raycastTarget = false;
            _dimmerGroup = dimGo.AddComponent<CanvasGroup>();
            _dimmerGroup.alpha = 0f;
            _dimmerGroup.blocksRaycasts = false;

            var tapGo = new GameObject(TapTargetName, typeof(RectTransform));
            tapGo.transform.SetParent(_promptCanvas.transform, false);
            BattleLayerStack.StretchFull((RectTransform)tapGo.transform);
            _tapTargetImage = tapGo.AddComponent<Image>();
            _tapTargetImage.color = new Color(0f, 0f, 0f, 0f);
            _tapTargetImage.raycastTarget = false;
            tapGo.AddComponent<CueTapTargetHandler>().Owner = this;

            var promptGo = new GameObject("ContinuePrompt");
            promptGo.transform.SetParent(_promptCanvas.transform, false);
            var rt = promptGo.AddComponent<RectTransform>();
            // Full-width bottom bar so centered text is centered at every aspect ratio.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 80f);
            rt.offsetMin = new Vector2(0f, 72f);
            rt.offsetMax = new Vector2(0f, 152f);

            _promptGroup = promptGo.AddComponent<CanvasGroup>();
            _promptGroup.alpha = 0f;
            _promptGroup.blocksRaycasts = false;
            _promptGroup.interactable = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _promptLabel = promptGo.AddComponent<TextMeshProUGUI>();
            _promptLabel.alignment = TextAlignmentOptions.Center;
            _promptLabel.horizontalAlignment = HorizontalAlignmentOptions.Center;
            _promptLabel.verticalAlignment = VerticalAlignmentOptions.Middle;
            _promptLabel.fontSize = 36;
            _promptLabel.text = "Tap to continue";
            _promptLabel.color = Color.white;
            _promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _promptLabel.margin = Vector4.zero;
#else
            _promptLabel = promptGo.AddComponent<Text>();
            _promptLabel.alignment = TextAnchor.MiddleCenter;
            _promptLabel.fontSize = 28;
            _promptLabel.text = "Tap to continue";
            _promptLabel.color = Color.white;
            _promptLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _promptLabel.verticalOverflow = VerticalWrapMode.Overflow;
#endif
        }

        private void SetPromptVisible(bool visible)
        {
            if (_promptGroup == null) return;
            _promptGroup.alpha = visible ? 1f : 0f;
            if (_promptCanvas != null)
            {
                _promptCanvas.overrideSorting = true;
                _promptCanvas.sortingOrder = BattleLayerStack.CuePrompt;
            }
        }

        private void SetDimmerVisible(bool visible)
        {
            if (_dimmerGroup == null) return;
            _dimmerGroup.alpha = visible ? 1f : 0f;
        }

        private void PulsePrompt()
        {
            if (_promptGroup == null || Phase != CuePhase.Holding) return;
            float pulse = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            _promptGroup.alpha = pulse;
        }

        private void SetTapTarget(bool active)
        {
            if (_tapTargetImage != null) _tapTargetImage.raycastTarget = active;
        }

        /// <summary>A press on the full-screen tap target (touch, mouse or a UI pointer event).</summary>
        internal void QueueTap()
        {
            if (IsCueActive) _tapQueued = true;
        }

        private bool ContinuePressed()
        {
            if (_tapQueued)
            {
                _tapQueued = false;
                return true;
            }

            return ReadContinuePressed();
        }

        /// <summary>
        /// Touch and mouse arrive through the tap target (an EventSystem press), so a press is never counted twice.
        /// The raw mouse/touch poll stays only as a fallback when a scene has no EventSystem; Space/Return are
        /// editor and development-build shortcuts.
        /// </summary>
        private static bool ReadContinuePressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return false;
#else
            if (EventSystem.current == null)
            {
                if (Input.GetMouseButtonDown(0)) return true;
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                return true;
#endif
            return false;
#endif
        }

        private sealed class CueTapTargetHandler : MonoBehaviour, IPointerDownHandler
        {
            public CuePlayer Owner;

            public void OnPointerDown(PointerEventData eventData) => Owner?.QueueTap();
        }

        private void OnDestroy()
        {
            if (_active != null) StopCoroutine(_active);
            if (Phase == CuePhase.Playing || Phase == CuePhase.Holding)
                FullscreenCueActiveChanged?.Invoke(false);
            if (_promptCanvas != null)
                Destroy(_promptCanvas.gameObject);
        }
    }
}
