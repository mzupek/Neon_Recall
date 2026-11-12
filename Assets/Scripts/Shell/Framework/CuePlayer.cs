using System;
using System.Collections;
using UnityEngine;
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

        private CanvasGroup _promptGroup;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
        private TMP_Text _promptLabel;
#else
        private Text _promptLabel;
#endif
        private Coroutine _active;
        private bool _skipToHoldRequested;
        private bool _continueRequested;
        private bool _forceComplete;
        private float _cueStartUnscaled;
        private float _debounceSec = DefaultInputDebounceSec;
        private Action _onEnterHold;
        private Action _onDismiss;

        public string Id { get; private set; }
        public CuePhase Phase { get; private set; } = CuePhase.Idle;
        public bool IsCueActive => Phase == CuePhase.Playing || Phase == CuePhase.Holding;
        public float DebounceSec => _debounceSec;

        public static CuePlayer Create(Transform parent)
        {
            var go = new GameObject("CuePlayer");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var player = go.AddComponent<CuePlayer>();
            player.BuildPrompt();
            return player;
        }

        /// <summary>
        /// Play <paramref name="playUntilHoldReady"/>, then hold until continue input.
        /// Tap during playback → hold. Tap during hold (after debounce) → complete.
        /// </summary>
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
            _forceComplete = false;
            _cueStartUnscaled = Time.unscaledTime;
            Id = cueId ?? "cue";
            Phase = CuePhase.Playing;
            SetPromptVisible(false);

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
                if (DebounceElapsed && ReadContinuePressed())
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

            // Consume the skip tap — require a fresh press to dismiss.
            yield return null;
            _continueRequested = false;

            while (!_forceComplete)
            {
                if (DebounceElapsed && (_continueRequested || ReadContinuePressed()))
                {
                    break;
                }
                PulsePrompt();
                yield return null;
            }

            SetPromptVisible(false);
            try { _onDismiss?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning($"[CuePlayer] onDismiss: {ex.Message}"); }

            Phase = CuePhase.Completed;
            Id = null;
            _active = null;
            _skipToHoldRequested = false;
            _continueRequested = false;
            _forceComplete = false;
        }

        /// <summary>Queue a cue on this behaviour (preempts prior). Returns immediately; use AwaitActive.</summary>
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

        /// <summary>Test/automation: skip to hold if playing, or dismiss if holding.</summary>
        public void DebugTapContinue()
        {
            if (Phase == CuePhase.Playing) _skipToHoldRequested = true;
            else if (Phase == CuePhase.Holding) _continueRequested = true;
        }

        /// <summary>Test/automation: force complete regardless of phase.</summary>
        public void ForceComplete()
        {
            _forceComplete = true;
            _skipToHoldRequested = true;
            _continueRequested = true;
        }

        private bool DebounceElapsed => (Time.unscaledTime - _cueStartUnscaled) >= _debounceSec;

        private void EnterHold()
        {
            Phase = CuePhase.Holding;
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
            var canvas = BattleLayerStack.EnsureOverlayCanvas("CueContinueCanvas", BattleLayerStack.Cues + 10);
            canvas.transform.SetParent(transform, false);

            var promptGo = new GameObject("ContinuePrompt");
            promptGo.transform.SetParent(canvas.transform, false);
            var rt = promptGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.08f);
            rt.anchorMax = new Vector2(0.5f, 0.08f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 72f);

            _promptGroup = promptGo.AddComponent<CanvasGroup>();
            _promptGroup.alpha = 0f;
            _promptGroup.blocksRaycasts = false;
            _promptGroup.interactable = false;

#if TMP_PRESENT || UNITY_TEXTMESHPRO
            _promptLabel = promptGo.AddComponent<TextMeshProUGUI>();
            _promptLabel.alignment = TextAlignmentOptions.Center;
            _promptLabel.fontSize = 36;
            _promptLabel.text = "Tap to continue";
            _promptLabel.color = Color.white;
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
        }

        private void PulsePrompt()
        {
            if (_promptGroup == null || Phase != CuePhase.Holding) return;
            float pulse = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            _promptGroup.alpha = pulse;
        }

        private static bool ReadContinuePressed()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            return false;
#else
            if (Input.GetMouseButtonDown(0)) return true;
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                return true;
            return false;
#endif
        }

        private void OnDestroy()
        {
            if (_active != null) StopCoroutine(_active);
        }
    }
}
