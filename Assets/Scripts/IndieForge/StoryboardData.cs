using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NeonRecall.IndieForge
{
    [Serializable]
    public class StoryboardData
    {
        public int schemaVersion;
        public string gameId;
        public StoryboardMeta storyboard;
        public List<StoryboardShot> shots = new List<StoryboardShot>();
        public List<StoryboardBinding> bindings = new List<StoryboardBinding>();
        public List<StoryboardEvent> events = new List<StoryboardEvent>();
        public List<StoryboardAsset> assets = new List<StoryboardAsset>();
        public List<StoryboardAudio> audio = new List<StoryboardAudio>();
        public List<StoryboardClip> clips = new List<StoryboardClip>();
        public List<StoryboardPreset> presets = new List<StoryboardPreset>();
        public List<StoryboardPoseRef> poses = new List<StoryboardPoseRef>();
    }

    [Serializable]
    public class StoryboardMeta
    {
        public string id;
        public string name;
        public List<string> shotIds = new List<string>();
    }

    [Serializable]
    public class StoryboardShot
    {
        public string id;
        public string name;
        public float startSec;
        public float durationSec;
        public string aspect;
        public string notes;
        public StoryboardBackground background;
        public List<StoryboardLayer> layers = new List<StoryboardLayer>();
        public List<StoryboardAudioBlock> audioBlocks = new List<StoryboardAudioBlock>();
        public List<StoryboardEventCue> eventCues = new List<StoryboardEventCue>();
        public List<StoryboardCameraKey> camera = new List<StoryboardCameraKey>();
        public List<StoryboardEffectKey> effects = new List<StoryboardEffectKey>();
        public List<StoryboardBackgroundKey> backgroundKeys = new List<StoryboardBackgroundKey>();
        public List<StoryboardCallout> callouts = new List<StoryboardCallout>();
    }

    public enum StoryboardCalloutKind
    {
        Bubble,
        Caption,
        Thought
    }

    /// <summary>Runtime callout after import. Timed export fields are not carried over.</summary>
    [Serializable]
    public class StoryboardCallout
    {
        public string id;
        public StoryboardCalloutKind kind = StoryboardCalloutKind.Bubble;
        public string text;
        public float anchorX = 0.5f;
        public float anchorY = 0.2f;
        public int order;
        public string speakerCharacterId;
        public string fontRef;
        public string paletteRef;
        public string styleKey;
        public string dialogueId;
        public string lineId;
        public string tailTargetKind;
        public string tailTargetId;
        public string tailLayerId;
    }

    [Serializable]
    public class StoryboardBackground
    {
        public string image;
        public string visualAssetId;
        public string clipId;
    }

    [Serializable]
    public class StoryboardBackgroundKey
    {
        public float t;
        public string image;
        public string visualAssetId;
        public string clipId;
    }

    [Serializable]
    public class StoryboardLayer
    {
        public string id;
        public int z;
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
        public string visualAssetId;
        public string assetStateId;
        public string text;
        public string clipId;
        public List<StoryboardLayerKey> keys = new List<StoryboardLayerKey>();
    }

    [Serializable]
    public class StoryboardLayerKey
    {
        public string id;
        public float t;
        public StoryboardAction action;
    }

    [Serializable]
    public class StoryboardAction
    {
        public string type;
        public string poseId;
        public string stateId;
        public string audioId;
        public float volume = 1f;
    }

    [Serializable]
    public class StoryboardAudioBlock
    {
        public string id;
        public string audioId;
        public string role;
        public float t;
        public float durationSec;
        public float sourceInSec;
        public float sourceOutSec;
        public bool loop;
        public float volume = 1f;
        public float fadeInSec;
        public float fadeOutSec;
    }

    [Serializable]
    public class StoryboardEventCue
    {
        public string id;
        public float t;
        public string eventId;
    }

    [Serializable]
    public class StoryboardCameraKey
    {
        public float t;
        public float zoom = 1f;
    }

    [Serializable]
    public class StoryboardEffectKey
    {
        public float t;
        public string presetId;
        public string moment;
    }

    [Serializable]
    public class StoryboardBinding
    {
        public string id;
        public string shotId;
        public string eventId;
        public string targetLayerId;
        public StoryboardAction action;
        public float durationSec;
        public string returnPolicy;
    }

    [Serializable]
    public class StoryboardEvent
    {
        public string id;
        public string name;
    }

    [Serializable]
    public class StoryboardAsset
    {
        public string id;
        public string name;
        public string category;
        public string defaultStateId;
        public string image;
        public string thumbnail;
        public List<string> tags = new List<string>();
        public List<StoryboardAssetState> states = new List<StoryboardAssetState>();
    }

    [Serializable]
    public class StoryboardAssetState
    {
        public string id;
        public string name;
        public string file;
    }

    [Serializable]
    public class StoryboardAudio
    {
        public string id;
        public string name;
        public string kind;
        public string file;
        public float durationSec;
    }

    [Serializable]
    public class StoryboardClip
    {
        public string id;
        public string moment;
        public string file;
        public float durationSec;
    }

    [Serializable]
    public class StoryboardPreset
    {
        public string id;
        public string type;
        [JsonProperty("params")]
        public JObject paramsObject;
        public Dictionary<string, object> Params =>
            paramsObject == null
                ? new Dictionary<string, object>()
                : paramsObject.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    }

    [Serializable]
    public class StoryboardPoseRef
    {
        public string id;
        public string characterId;
        public string name;
        public string slot;
        public string status;
        public string file;
    }
}
