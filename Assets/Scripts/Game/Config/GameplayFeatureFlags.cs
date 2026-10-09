using UnityEngine;

namespace NeonRecall.Game.Config
{
    [CreateAssetMenu(fileName = "GameplayFeatureFlags", menuName = "Neon Recall/Config/Gameplay Feature Flags")]
    public class GameplayFeatureFlags : ScriptableObject
    {
        [Header("Gameplay Systems")]
        public bool powerUpsEnabled = false;
        public bool frequentBonusesEnabled = false;

        [Header("Visual Assists")]
        public bool pathVisualizerEnabled = false;
    }
}
