using System;
using System.Collections.Generic;

namespace NeonRecall.IndieForge
{
    [Serializable]
    public class ExportManifest
    {
        public int schemaVersion;
        public string exportedAt;
        public ExportGameInfo game;
        public List<ExportCharacter> characters = new List<ExportCharacter>();
        public List<ExportClip> clips = new List<ExportClip>();
        public List<ExportPreset> presets = new List<ExportPreset>();
        public List<ExportStoryboardRef> storyboards = new List<ExportStoryboardRef>();

        /// <summary>Manifest v3 art list (Forge visualAssets). Fills in art the storyboard sidecar does not list.</summary>
        public List<StoryboardAsset> visualAssets = new List<StoryboardAsset>();
    }

    [Serializable]
    public class ExportGameInfo
    {
        public string id;
        public string name;
        public string engine;
    }

    [Serializable]
    public class ExportCharacter
    {
        public string id;
        public string name;
        public string role;
        public List<ExportPoseFile> poses = new List<ExportPoseFile>();
    }

    [Serializable]
    public class ExportPoseFile
    {
        public string slot;
        public string file;
        public int width;
        public int height;
        public string status;
    }

    [Serializable]
    public class ExportClip
    {
        public string id;
        public string moment;
        public string characterId;
        public float durationSec;
        public string file;
        public string thumbnail;
    }

    [Serializable]
    public class ExportPreset
    {
        public string id;
        public string type;
    }

    [Serializable]
    public class ExportStoryboardRef
    {
        public string id;
        public string name;
    }
}
