using UnityEngine;

namespace NeonRecall.UI
{
    /// <summary>
    /// Holds backstory text panels for the Adventure mode intro.
    /// </summary>
    [CreateAssetMenu(fileName = "BackstoryData", menuName = "Neon Recall/Backstory Data")]
    public class BackstoryData : ScriptableObject
    {
        [TextArea(3, 10)]
        public string[] panels = new string[]
        {
            "In the neon-lit sprawl of 2084, the techno realms hum with data...",
            "A rogue AI has corrupted the network, scrambling memory patterns across the grid.",
            "Only you—a memory hacker—can restore order by matching the patterns.",
            "Breach the gates. Defeat the drones. Face the Neon Sentinel. Save the grid."
        };
    }
}
