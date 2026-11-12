using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Shell.GateHack
{
    public enum PressOutcome
    {
        Ignored,
        Correct,
        PatternComplete,
        Miss
    }

    /// <summary>
    /// Pure gameplay state machine for GateHack. Storyboard cues are presentation only —
    /// this class owns when the game waits, advances, unlocks, or ends.
    /// </summary>
    public sealed class GateHackRules
    {
        public const float WideCameraScale = 1f;
        public const float MaxPunchScale = 1.1f;

        private readonly GateHackTuning _tuning;
        private readonly List<int> _pattern = new List<int>();

        public GateHackPhase Phase { get; private set; } = GateHackPhase.Boot;
        public int HeroHp { get; private set; }
        public int LocksOpened { get; private set; }
        public int InputIndex { get; private set; }
        public bool IsWaitingForInput => Phase == GateHackPhase.YourTurn;
        public IReadOnlyList<int> Pattern => _pattern;
        public float CameraScale { get; private set; } = WideCameraScale;

        public GateHackRules(GateHackTuning tuning)
        {
            _tuning = tuning ?? GateHackTuning.CreateDefault();
            HeroHp = _tuning.heroMaxHp;
        }

        public void StartBattle()
        {
            HeroHp = _tuning.heroMaxHp;
            LocksOpened = 0;
            InputIndex = 0;
            _pattern.Clear();
            CameraScale = WideCameraScale;
            Phase = GateHackPhase.Establish;
        }

        public void FinishEstablish() => Phase = GateHackPhase.VsIntro;

        public void FinishVsIntro()
        {
            BuildPatternForCurrentLock();
            Phase = GateHackPhase.Watch;
        }

        public void FinishWatch()
        {
            InputIndex = 0;
            Phase = GateHackPhase.YourTurn;
        }

        public PressOutcome Press(int button)
        {
            if (Phase != GateHackPhase.YourTurn) return PressOutcome.Ignored;
            if (InputIndex < 0 || InputIndex >= _pattern.Count) return PressOutcome.Ignored;

            int expected = _pattern[InputIndex];
            if (button != expected)
            {
                Phase = GateHackPhase.Miss;
                return PressOutcome.Miss;
            }

            InputIndex++;
            if (InputIndex >= _pattern.Count)
            {
                Phase = GateHackPhase.Hit;
                return PressOutcome.PatternComplete;
            }

            return PressOutcome.Correct;
        }

        public void ResolveMiss()
        {
            HeroHp = Mathf.Max(0, HeroHp - _tuning.missDamage);
            InputIndex = 0;
            if (HeroHp <= 0)
            {
                Phase = GateHackPhase.Defeat;
                return;
            }

            // Same pattern, same lock — back to Watch. Opened locks stay open.
            Phase = GateHackPhase.Watch;
        }

        public void ResolveHit()
        {
            LocksOpened = Mathf.Min(_tuning.lockCount, LocksOpened + 1);
            InputIndex = 0;
            if (LocksOpened >= _tuning.lockCount)
            {
                Phase = GateHackPhase.Finisher;
                return;
            }

            BuildPatternForCurrentLock();
            Phase = GateHackPhase.Watch;
        }

        public void FinishFinisher() => Phase = GateHackPhase.Results;

        public void FinishDefeat() => Phase = GateHackPhase.Results;

        public void ApplyCameraPunch(float requestedScale)
        {
            float clamped = Mathf.Clamp(requestedScale, WideCameraScale, MaxPunchScale);
            CameraScale = clamped;
        }

        public void ResetCameraWide()
        {
            CameraScale = WideCameraScale;
        }

        public void BuildPatternForCurrentLock()
        {
            int length = _tuning.PatternLengthForLock(LocksOpened);
            _pattern.Clear();
            for (int i = 0; i < length; i++)
            {
                if (i < _tuning.authoredPatternSeed.Length)
                {
                    _pattern.Add(_tuning.authoredPatternSeed[i]);
                }
                else
                {
                    int[] extras = { 3, 9, 2, 8, 4 };
                    _pattern.Add(extras[(i - _tuning.authoredPatternSeed.Length) % extras.Length]);
                }
            }
            InputIndex = 0;
        }
    }
}
