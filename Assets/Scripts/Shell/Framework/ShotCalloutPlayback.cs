using System.Collections.Generic;
using NeonRecall.IndieForge;
using UnityEngine;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Zelda-style, tap-only callout playback: one line at a time, typewriter, then a wait for a tap.
    /// Pure (no Unity objects): EditMode can drive it with Tick and Tap. Nothing auto-advances to the
    /// next callout or the next shot; the typewriter only finishes the current line's characters.
    /// </summary>
    public sealed class ShotCalloutPlayback
    {
        public const float CharsPerSec = 40f;

        public enum Phase
        {
            Idle,
            Typing,
            Complete,
            Done
        }

        public enum TapResult
        {
            Ignored,
            CompletedLine,
            NextCallout,
            AdvanceShot
        }

        private readonly List<StoryboardCallout> _items = new List<StoryboardCallout>();
        private float _typed;

        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public int Index { get; private set; }
        public int Count => _items.Count;
        public bool HasCallouts => _items.Count > 0;
        public bool IsDone => CurrentPhase == Phase.Done;
        public bool ShowAdvanceMarker => CurrentPhase == Phase.Complete;

        public StoryboardCallout Current
        {
            get
            {
                if (CurrentPhase == Phase.Idle || CurrentPhase == Phase.Done) return null;
                if (Index < 0 || Index >= _items.Count) return null;
                return _items[Index];
            }
        }

        public string FullText => Current != null ? Current.text ?? "" : "";

        public string VisibleText
        {
            get
            {
                if (CurrentPhase == Phase.Complete) return FullText;
                if (CurrentPhase != Phase.Typing) return "";
                var n = Mathf.Clamp(Mathf.FloorToInt(_typed), 0, FullText.Length);
                return FullText.Substring(0, n);
            }
        }

        /// <summary>Start a shot's callouts. An empty list means the next tap advances the shot, as today.</summary>
        public void Begin(IReadOnlyList<StoryboardCallout> callouts)
        {
            _items.Clear();
            if (callouts != null)
            {
                for (int i = 0; i < callouts.Count; i++)
                {
                    if (callouts[i] != null) _items.Add(callouts[i]);
                }
            }

            Index = 0;
            _typed = 0f;
            if (_items.Count == 0)
            {
                CurrentPhase = Phase.Done;
                return;
            }

            StartCurrent();
        }

        public void Clear()
        {
            _items.Clear();
            Index = 0;
            _typed = 0f;
            CurrentPhase = Phase.Idle;
        }

        /// <summary>Advance the typewriter. Completing the characters waits for a tap; it does not auto-advance.</summary>
        public void Tick(float unscaledDeltaTime)
        {
            if (CurrentPhase != Phase.Typing) return;
            _typed += Mathf.Max(0f, unscaledDeltaTime) * CharsPerSec;
            if (_typed >= FullText.Length)
            {
                _typed = FullText.Length;
                CurrentPhase = Phase.Complete;
            }
        }

        /// <summary>
        /// Tap while typing completes the line. Tap on a completed line goes to the next callout,
        /// or advances the shot after the last one. Debounce belongs to the caller.
        /// </summary>
        public TapResult Tap()
        {
            if (CurrentPhase == Phase.Idle) return TapResult.Ignored;
            if (CurrentPhase == Phase.Done) return TapResult.AdvanceShot;

            if (CurrentPhase == Phase.Typing)
            {
                _typed = FullText.Length;
                CurrentPhase = Phase.Complete;
                return TapResult.CompletedLine;
            }

            if (Index + 1 < _items.Count)
            {
                Index++;
                StartCurrent();
                return TapResult.NextCallout;
            }

            CurrentPhase = Phase.Done;
            return TapResult.AdvanceShot;
        }

        private void StartCurrent()
        {
            _typed = 0f;
            // Read the item directly: FullText goes through Current, which is null while Phase is still Idle.
            var text = Index >= 0 && Index < _items.Count && _items[Index] != null ? (_items[Index].text ?? "") : "";
            CurrentPhase = string.IsNullOrEmpty(text) ? Phase.Complete : Phase.Typing;
        }
    }
}
