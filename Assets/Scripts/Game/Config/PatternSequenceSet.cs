using System.Collections.Generic;
using UnityEngine;

namespace NeonRecall.Game.Config
{
    [System.Serializable]
    public class PatternSequenceEntry
    {
        public string sequenceId = "sequence_01";
        public List<int> tileIndices = new List<int>();
    }

    public enum SequenceSelectionMode
    {
        [Tooltip("Round 1 uses sequence 0, round 2 uses sequence 1, etc.")]
        Sequential,
        [Tooltip("Tetris-style bag: sequences drawn in random order without repeats until the bag empties, then reshuffled.")]
        ShuffleBag
    }

    [CreateAssetMenu(fileName = "PatternSequenceSet", menuName = "Neon Recall/Config/Pattern Sequence Set")]
    public class PatternSequenceSet : ScriptableObject
    {
        [Header("Optional Compatibility")]
        public BoardDefinition boardDefinition;

        [Header("Deterministic Sequence Flow")]
        [Tooltip("How the next sequence is chosen each round.")]
        public SequenceSelectionMode selectionMode = SequenceSelectionMode.Sequential;

        [Tooltip("Sequential mode only: when true, continue from the beginning once the set ends.")]
        public bool loopWhenExhausted = true;

        [Tooltip("Sequential: round 1 uses index 0, round 2 uses index 1, etc. ShuffleBag: order is randomized at runtime.")]
        public List<PatternSequenceEntry> sequences = new List<PatternSequenceEntry>();

        public bool TryGetSequenceForRound(int roundNumber, out List<int> sequence)
        {
            sequence = null;
            if (sequences == null || sequences.Count == 0)
            {
                return false;
            }

            int sequenceIndex = roundNumber - 1;
            if (sequenceIndex < 0)
            {
                sequenceIndex = 0;
            }

            if (sequenceIndex >= sequences.Count)
            {
                if (!loopWhenExhausted)
                {
                    return false;
                }

                sequenceIndex %= sequences.Count;
            }

            return TryGetSequenceAt(sequenceIndex, out sequence);
        }

        /// <summary>
        /// Gets the sequence at a specific index (used by shuffle-bag drawing in PatternManager).
        /// </summary>
        public bool TryGetSequenceAt(int sequenceIndex, out List<int> sequence)
        {
            sequence = null;
            if (sequences == null || sequenceIndex < 0 || sequenceIndex >= sequences.Count)
            {
                return false;
            }

            PatternSequenceEntry entry = sequences[sequenceIndex];
            if (entry == null || entry.tileIndices == null || entry.tileIndices.Count == 0)
            {
                return false;
            }

            sequence = new List<int>(entry.tileIndices);
            return true;
        }

        private void OnValidate()
        {
            if (sequences == null || boardDefinition == null)
            {
                return;
            }

            // Authoring guard: sequences must only reference cells that are active on
            // the paired board layout, otherwise the runtime falls back to random.
            for (int i = 0; i < sequences.Count; i++)
            {
                PatternSequenceEntry entry = sequences[i];
                if (entry == null || entry.tileIndices == null)
                {
                    continue;
                }

                foreach (int tileIndex in entry.tileIndices)
                {
                    if (!boardDefinition.IsCellActive(tileIndex))
                    {
                        Debug.LogWarning(
                            $"[PatternSequenceSet] '{name}' sequence {i} ('{entry.sequenceId}') references tile index {tileIndex} " +
                            $"which is not an active cell in board '{boardDefinition.name}'. It will fall back to random at runtime.",
                            this);
                    }
                }
            }
        }
    }
}
