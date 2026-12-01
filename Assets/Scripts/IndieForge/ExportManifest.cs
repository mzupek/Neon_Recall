using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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

        /// <summary>Forge scenes (id, name, storyboardId): World 1 plays a scene's storyboard as its cutscene.</summary>
        public List<ExportSceneRef> scenes = new List<ExportSceneRef>();

        /// <summary>Manifest v3 art list (Forge visualAssets). Fills in art the storyboard sidecar does not list.</summary>
        public List<StoryboardAsset> visualAssets = new List<StoryboardAsset>();

        /// <summary>Manifest audio catalog (stings, music, noise). Shots reference these by id when they have audio blocks.</summary>
        public List<StoryboardAudio> audioAssets = new List<StoryboardAudio>();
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
        [JsonProperty("params")]
        public JObject paramsObject;
    }

    [Serializable]
    public class ExportSceneRef
    {
        public string id;
        public string name;
        public string storyboardId;
    }

    [Serializable]
    public class ExportStoryboardRef
    {
        public string id;
        public string name;
        public List<ExportShot> shots = new List<ExportShot>();
    }

    [Serializable]
    public class ExportShot
    {
        public string id;
        public string name;
        public float durationSec;
        public string notes;
        public ExportAspectRatio aspectRatio;
        public string backgroundImage;
        public string backgroundFile;
        public string backgroundVisualAssetId;
        public string backgroundClipId;
        public List<ExportLayer> layers = new List<ExportLayer>();
        public List<ExportAudioTrack> audioTrack = new List<ExportAudioTrack>();
        public List<StoryboardAudioBlock> audioBlocks = new List<StoryboardAudioBlock>();
        public List<StoryboardCameraKey> cameraTrack = new List<StoryboardCameraKey>();
        public List<StoryboardEffectKey> effectsTrack = new List<StoryboardEffectKey>();
        public List<StoryboardBackgroundKey> backgroundKeys = new List<StoryboardBackgroundKey>();
        public List<ExportCallout> callouts = new List<ExportCallout>();
    }

    /// <summary>
    /// One comic callout on a shot (Forge storyboards[].shots[].callouts[]). Timed fields
    /// (startMs/durationMs) may still appear in older packs and are tolerated but ignored.
    /// Playback is Zelda-style and tap-only, ordered by <see cref="order"/>.
    /// </summary>
    [Serializable]
    public class ExportCallout
    {
        public string id;
        public string kind;
        public string text;
        public ExportCalloutAnchor anchor;
        /// <summary>0-based playback order. Missing values fall back to array order.</summary>
        public int? order;
        public string speakerCharacterId;
        public string fontRef;
        public string paletteRef;
        public string styleKey;
        public string dialogueId;
        public string lineId;
        public string tailTargetKind;
        public string tailTargetId;
        public string tailLayerId;
        /// <summary>Ignored. Kept so older exports still deserialize.</summary>
        public float startMs;
        /// <summary>Ignored. Kept so older exports still deserialize.</summary>
        public float durationMs;
    }

    [Serializable]
    public class ExportCalloutAnchor
    {
        public float x;
        public float y;
    }

    /// <summary>
    /// Manifest audioTrack block. Times are milliseconds. audioAssetId always
    /// resolves to an audioAssets id. Role is "music" or "sfx" (stings are sfx).
    /// </summary>
    [Serializable]
    public class ExportAudioTrack
    {
        public string id;
        public string audioAssetId;
        public string audioId;
        public string audioFile;
        public string role;
        public float startMs;
        public float durationMs;
        public float volume = 1f;
        public bool loop;
        public float sourceInMs;
        public float sourceOutMs;
        public float fadeInMs;
        public float fadeOutMs;
    }

    [Serializable]
    public class ExportAspectRatio
    {
        public int width;
        public int height;
    }

    /// <summary>Manifest shot layer. Forge uses zOrder and poseFile; the sidecar used z and pose ids only.</summary>
    [Serializable]
    public class ExportLayer
    {
        public string id;
        public int zOrder;
        public float x = 0.5f;
        public float y = 0.5f;
        public float scale = 1f;
        public float rotation;
        public bool flipX;
        public float opacity = 1f;
        public bool visible = true;
        public float? visibleFromSec;
        public float? visibleToSec;
        public string characterId;
        public string poseId;
        public string poseFile;
        public string visualAssetId;
        public string assetStateId;
        public string text;
        public string clipId;
        public List<StoryboardLayerKey> keys = new List<StoryboardLayerKey>();
    }
}
