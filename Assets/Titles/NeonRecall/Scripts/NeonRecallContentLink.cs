using AdventureLens.Core.Content;
using UnityEngine;

namespace NeonRecall.Title
{
    /// <summary>
    /// Lives in Resources so player builds can find the baked Forge content without Application.dataPath.
    /// Points at Assets/Titles/NeonRecall/Generated/NeonRecallContent.asset. Made by
    /// "Adventure Lens > Neon Recall > Link Baked Content" (and automatically after a bake); not edited by hand.
    /// </summary>
    public sealed class NeonRecallContentLink : ScriptableObject
    {
        public ContentDatabase database;
    }
}
