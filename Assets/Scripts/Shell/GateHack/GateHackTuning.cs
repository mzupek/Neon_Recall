using UnityEngine;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Runtime tuning for Gate Drone lock-hack (created in code; no Inspector wiring).
    /// </summary>
    public class GateHackTuning : ScriptableObject
    {
        public int heroMaxHp = 100;
        public int missDamage = 10;
        public int lockCount = 3;
        public int[] patternLengths = { 3, 4, 5 };
        public int[] authoredPatternSeed = { 1, 5, 7 };
        public float watchStepDelay = 0.55f;
        public float inputTimeoutPerStep = 0f; // 0 = no timeout for MVP
        public float betweenLockDelay = 0.35f;

        public static GateHackTuning CreateDefault()
        {
            var t = CreateInstance<GateHackTuning>();
            t.name = "GateHackTuning";
            return t;
        }

        public int PatternLengthForLock(int lockIndexZeroBased)
        {
            if (patternLengths == null || patternLengths.Length == 0) return 3;
            int i = Mathf.Clamp(lockIndexZeroBased, 0, patternLengths.Length - 1);
            return Mathf.Max(1, patternLengths[i]);
        }
    }
}
