using UnityEngine;
using UnityEngine.Video;
using System;
using System.Collections.Generic;

namespace NeonRecall.Data
{
    [CreateAssetMenu(fileName = "ChapterData", menuName = "Neon Recall/Chapter Data")]
    public class ChapterData : ScriptableObject
    {
        public string chapterName;
        public List<ChapterStep> steps = new List<ChapterStep>();
    }
    
    [Serializable]
    public class ChapterStep
    {
        public StepType type;
        
        // StoryPanels
        public List<string> textPanels = new List<string>();
        public Sprite optionalImage;
        
        // Dialogue
        public List<DialogueLine> dialogueLines = new List<DialogueLine>();
        
        // Cutscene
        public VideoClip videoClip; // Can be null for placeholder
        public bool skippable = true;
        
        // Ride
        public float segmentLength = 10f;
        public string checkpointId;
        
        // Encounter
        public EncounterConfig encounterConfig;
        
        // Results (uses GameFlowManager state)
    }
    
    public enum StepType
    {
        StoryPanels,
        Dialogue,
        Cutscene,
        Ride,
        Encounter,
        Results
    }
    
    [Serializable]
    public class DialogueLine
    {
        public string speakerId;           // e.g. "hero", "enemy_drone"
        public string text;
        public string portraitPoseId;      // e.g. "hero_ready", "hero_success"
        public DialogueSide side = DialogueSide.Left;
    }
    
    public enum DialogueSide
    {
        Left,
        Right
    }
    
    [Serializable]
    public class EncounterConfig
    {
        public string enemyId;
        public int difficulty = 1;
        public int sequenceLength = 4;
        public int rounds = 1;
        public bool partialCreditEnabled = false;
        public int enemyHP = 30;
    }
}
