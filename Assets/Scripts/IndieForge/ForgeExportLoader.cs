using NeonRecall.Shell;
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace NeonRecall.IndieForge
{
    /// <summary>
    /// Loads a Forge export from disk. When the manifest has storyboards[] with shots,
    /// those drive the cues (clips, stills, audio blocks). Otherwise falls back to the
    /// legacy storyboard.json sidecar. Missing referenced ids throw.
    /// </summary>
    public sealed class ForgeExportLoader
    {
        public const string DefaultGameId = "game-neon-recall";
        public static string DefaultExportRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "IndieForge", DefaultGameId));

        public string Root { get; private set; }
        public ExportManifest Manifest { get; private set; }
        public StoryboardData Storyboard { get; private set; }

        public IReadOnlyDictionary<string, ExportCharacter> Characters => _characters;
        public IReadOnlyDictionary<string, string> PoseFilesById => _poseFilesById;
        public IReadOnlyDictionary<string, StoryboardAsset> Assets => _assets;
        public IReadOnlyDictionary<string, StoryboardAudio> Audio => _audio;
        public IReadOnlyDictionary<string, StoryboardClip> Clips => _clips;
        public IReadOnlyDictionary<string, StoryboardPreset> Presets => _presets;
        public IReadOnlyDictionary<string, StoryboardShot> ShotsByName => _shotsByName;
        public IReadOnlyDictionary<string, StoryboardShot> ShotsById => _shotsById;
        public IReadOnlyDictionary<string, StoryboardEvent> Events => _events;
        public IReadOnlyList<StoryboardBinding> Bindings => Storyboard.bindings;

        private readonly Dictionary<string, ExportCharacter> _characters = new Dictionary<string, ExportCharacter>();
        private readonly Dictionary<string, string> _poseFilesById = new Dictionary<string, string>();
        private readonly Dictionary<string, StoryboardAsset> _assets = new Dictionary<string, StoryboardAsset>();
        private readonly Dictionary<string, StoryboardAudio> _audio = new Dictionary<string, StoryboardAudio>();
        private readonly Dictionary<string, StoryboardClip> _clips = new Dictionary<string, StoryboardClip>();
        private readonly Dictionary<string, StoryboardPreset> _presets = new Dictionary<string, StoryboardPreset>();
        private readonly Dictionary<string, StoryboardShot> _shotsByName = new Dictionary<string, StoryboardShot>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, StoryboardShot> _shotsById = new Dictionary<string, StoryboardShot>();
        private readonly Dictionary<string, StoryboardEvent> _events = new Dictionary<string, StoryboardEvent>();
        private readonly Dictionary<string, StoryboardPoseRef> _poseRefs = new Dictionary<string, StoryboardPoseRef>();
        private readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, AudioClip> _audioCache = new Dictionary<string, AudioClip>();

        public static ForgeExportLoader LoadOrThrow(string root = null)
        {
            var loader = new ForgeExportLoader();
            loader.Load(root ?? DefaultExportRoot);
            return loader;
        }

        public void Load(string root)
        {
            Root = Path.GetFullPath(root);
            if (!Directory.Exists(Root))
            {
                throw new FileNotFoundException($"Forge export root missing: {Root}");
            }

            string manifestPath = Path.Combine(Root, "manifest.json");
            if (!File.Exists(manifestPath)) throw new FileNotFoundException(manifestPath);

            Manifest = JsonConvert.DeserializeObject<ExportManifest>(File.ReadAllText(manifestPath))
                       ?? throw new InvalidDataException("manifest.json deserialized null");

            if (HasManifestStoryboards(Manifest))
            {
                Storyboard = MapStoryboardsFromManifest(Manifest);
                Debug.Log($"[ForgeExportLoader] Cues from manifest storyboards[] (shots={Storyboard.shots.Count})");
            }
            else
            {
                string storyboardPath = Path.Combine(Root, "storyboard.json");
                if (!File.Exists(storyboardPath)) throw new FileNotFoundException(storyboardPath);
                Storyboard = JsonConvert.DeserializeObject<StoryboardData>(File.ReadAllText(storyboardPath))
                             ?? throw new InvalidDataException("storyboard.json deserialized null");
                Debug.Log("[ForgeExportLoader] Manifest has no storyboards[]; fell back to storyboard.json");
            }

            IndexManifest();
            IndexStoryboard();
            ValidateAllIds();
            MergeBakedAudio();
            Debug.Log($"[ForgeExportLoader] Loaded {Root} shots={Storyboard.shots.Count} assets={_assets.Count}");
        }

        private void IndexManifest()
        {
            foreach (var character in Manifest.characters ?? new List<ExportCharacter>())
            {
                _characters[character.id] = character;
            }

            foreach (var clip in Manifest.clips ?? new List<ExportClip>())
            {
                if (clip == null || string.IsNullOrEmpty(clip.id)) continue;
                _clips[clip.id] = new StoryboardClip
                {
                    id = clip.id,
                    moment = clip.moment,
                    file = clip.file,
                    durationSec = clip.durationSec
                };
            }

            foreach (var audio in Manifest.audioAssets ?? new List<StoryboardAudio>())
            {
                if (audio == null || string.IsNullOrEmpty(audio.id) || _audio.ContainsKey(audio.id)) continue;
                _audio[audio.id] = audio;
            }

            foreach (var preset in Manifest.presets ?? new List<ExportPreset>())
            {
                if (preset == null || string.IsNullOrEmpty(preset.id) || _presets.ContainsKey(preset.id)) continue;
                _presets[preset.id] = new StoryboardPreset
                {
                    id = preset.id,
                    type = preset.type,
                    paramsObject = preset.paramsObject
                };
            }
        }

        /// <summary>True when the v3 manifest carries playable storyboard shots (not just id/name refs).</summary>
        public static bool HasManifestStoryboards(ExportManifest manifest)
        {
            if (manifest?.storyboards == null) return false;
            foreach (var board in manifest.storyboards)
            {
                if (board?.shots != null && board.shots.Count > 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Build the runtime storyboard from manifest storyboards[]. Gate Drone shots
        /// (d43c1c66) win on name collisions so cue lookups stay stable. Does not invent audio.
        /// </summary>
        public static StoryboardData MapStoryboardsFromManifest(ExportManifest manifest)
        {
            var data = new StoryboardData
            {
                schemaVersion = manifest != null ? manifest.schemaVersion : 0,
                gameId = manifest?.game != null ? manifest.game.id : null
            };
            if (manifest == null) return data;

            var boards = new List<ExportStoryboardRef>();
            const string gateId = "d43c1c66-d399-4617-ac08-b786a3076c04";
            foreach (var board in manifest.storyboards ?? new List<ExportStoryboardRef>())
            {
                if (board != null && board.id == gateId) boards.Insert(0, board);
                else if (board != null) boards.Add(board);
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (boards.Count > 0)
            {
                data.storyboard = new StoryboardMeta { id = boards[0].id, name = boards[0].name };
            }

            foreach (var board in boards)
            {
                foreach (var src in board.shots ?? new List<ExportShot>())
                {
                    if (src == null) continue;
                    var shot = MapShot(src);
                    data.shots.Add(shot);
                    if (!string.IsNullOrEmpty(shot.name))
                    {
                        if (names.Add(shot.name) && data.storyboard != null)
                        {
                            data.storyboard.shotIds.Add(shot.id);
                        }
                    }

                    foreach (var layer in src.layers ?? new List<ExportLayer>())
                    {
                        if (layer == null || string.IsNullOrEmpty(layer.poseId) || string.IsNullOrEmpty(layer.poseFile)) continue;
                        bool exists = false;
                        foreach (var pose in data.poses)
                        {
                            if (pose.id == layer.poseId) { exists = true; break; }
                        }
                        if (exists) continue;
                        data.poses.Add(new StoryboardPoseRef
                        {
                            id = layer.poseId,
                            characterId = layer.characterId,
                            file = layer.poseFile
                        });
                    }
                }
            }

            return data;
        }


        public static StoryboardAudioBlock MapAudioTrack(ExportAudioTrack src)
        {
            if (src == null) return null;
            string audioId = !string.IsNullOrEmpty(src.audioAssetId) ? src.audioAssetId : src.audioId;
            return new StoryboardAudioBlock
            {
                id = src.id,
                audioId = audioId,
                role = src.role,
                t = src.startMs / 1000f,
                durationSec = src.durationMs / 1000f,
                sourceInSec = src.sourceInMs / 1000f,
                sourceOutSec = src.sourceOutMs / 1000f,
                loop = src.loop,
                volume = src.volume,
                fadeInSec = src.fadeInMs / 1000f,
                fadeOutSec = src.fadeOutMs / 1000f
            };
        }

        public static StoryboardShot MapShot(ExportShot src)
        {
            var shot = new StoryboardShot
            {
                id = src.id,
                name = src.name,
                durationSec = src.durationSec,
                notes = src.notes,
                aspect = src.aspectRatio != null ? src.aspectRatio.width + ":" + src.aspectRatio.height : null,
                camera = src.cameraTrack ?? new List<StoryboardCameraKey>(),
                effects = src.effectsTrack ?? new List<StoryboardEffectKey>(),
                backgroundKeys = src.backgroundKeys ?? new List<StoryboardBackgroundKey>()
            };

            var blocks = new List<StoryboardAudioBlock>();
            if (src.audioTrack != null)
            {
                foreach (var track in src.audioTrack)
                {
                    var mapped = MapAudioTrack(track);
                    if (mapped != null) blocks.Add(mapped);
                }
            }
            if (src.audioBlocks != null)
            {
                foreach (var b in src.audioBlocks)
                {
                    if (b != null) blocks.Add(b);
                }
            }
            shot.audioBlocks = blocks;

            bool hasBg = !string.IsNullOrEmpty(src.backgroundClipId)
                         || !string.IsNullOrEmpty(src.backgroundVisualAssetId)
                         || !string.IsNullOrEmpty(src.backgroundFile)
                         || !string.IsNullOrEmpty(src.backgroundImage);
            if (hasBg)
            {
                shot.background = new StoryboardBackground
                {
                    clipId = src.backgroundClipId,
                    visualAssetId = src.backgroundVisualAssetId,
                    image = !string.IsNullOrEmpty(src.backgroundFile) ? src.backgroundFile : src.backgroundImage
                };
            }

            foreach (var layer in src.layers ?? new List<ExportLayer>())
            {
                if (layer == null) continue;
                shot.layers.Add(new StoryboardLayer
                {
                    id = layer.id,
                    z = layer.zOrder,
                    x = layer.x,
                    y = layer.y,
                    scale = layer.scale,
                    rotation = layer.rotation,
                    flipX = layer.flipX,
                    opacity = layer.opacity,
                    visible = layer.visible,
                    visibleFromSec = layer.visibleFromSec,
                    visibleToSec = layer.visibleToSec,
                    characterId = layer.characterId,
                    poseId = layer.poseId,
                    visualAssetId = layer.visualAssetId,
                    assetStateId = layer.assetStateId,
                    text = layer.text,
                    clipId = layer.clipId,
                    keys = layer.keys ?? new List<StoryboardLayerKey>()
                });
            }

            shot.callouts = MapCallouts(src.callouts);
            return shot;
        }

        /// <summary>
        /// Map exported shot callouts: sort by 0-based order (array index when order is missing),
        /// skip empty text, apply safe defaults. startMs/durationMs are ignored.
        /// </summary>
        public static List<StoryboardCallout> MapCallouts(IList<ExportCallout> src)
        {
            var mapped = new List<(StoryboardCallout callout, int index, int order)>();
            if (src != null)
            {
                for (int i = 0; i < src.Count; i++)
                {
                    var item = MapCallout(src[i], i);
                    if (item != null) mapped.Add((item, i, item.order));
                }
            }

            mapped.Sort((a, b) =>
            {
                int cmp = a.order.CompareTo(b.order);
                return cmp != 0 ? cmp : a.index.CompareTo(b.index);
            });

            var list = new List<StoryboardCallout>(mapped.Count);
            for (int i = 0; i < mapped.Count; i++) list.Add(mapped[i].callout);
            return list;
        }

        public static StoryboardCallout MapCallout(ExportCallout src, int arrayIndex = 0)
        {
            if (src == null) return null;
            var text = src.text != null ? src.text.Trim() : "";
            if (string.IsNullOrEmpty(text))
            {
                Debug.LogWarning($"[ForgeExportLoader] Skipping callout '{src.id}' with empty text.");
                return null;
            }

            var anchor = SanitizeAnchor(src.anchor);
            var kind = ParseKind(src.kind);
            var callout = new StoryboardCallout
            {
                id = src.id,
                kind = kind,
                text = text,
                anchorX = anchor.x,
                anchorY = anchor.y,
                order = src.order ?? arrayIndex,
                speakerCharacterId = src.speakerCharacterId,
                fontRef = src.fontRef,
                paletteRef = src.paletteRef,
                styleKey = src.styleKey,
                dialogueId = src.dialogueId,
                lineId = src.lineId,
                tailTargetKind = kind == StoryboardCalloutKind.Caption ? null : src.tailTargetKind,
                tailTargetId = kind == StoryboardCalloutKind.Caption ? null : src.tailTargetId,
                tailLayerId = kind == StoryboardCalloutKind.Caption ? null : src.tailLayerId
            };
            return callout;
        }

        public static StoryboardCalloutKind ParseKind(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return StoryboardCalloutKind.Bubble;
            switch (kind.Trim().ToLowerInvariant())
            {
                case "caption": return StoryboardCalloutKind.Caption;
                case "thought": return StoryboardCalloutKind.Thought;
                case "bubble": return StoryboardCalloutKind.Bubble;
                default:
                    return StoryboardCalloutKind.Bubble;
            }
        }

        public static Vector2 SanitizeAnchor(ExportCalloutAnchor anchor)
        {
            if (anchor == null) return new Vector2(0.5f, 0.2f);
            return PhoneLayout.Callout.SanitizeAnchor(new Vector2(anchor.x, anchor.y));
        }

        private void IndexStoryboard()
        {
            foreach (var pose in Storyboard.poses ?? new List<StoryboardPoseRef>())
            {
                _poseRefs[pose.id] = pose;
                string file = ResolvePoseFile(pose);
                if (string.IsNullOrEmpty(file))
                {
                    throw new InvalidDataException($"Pose id '{pose.id}' has no resolvable file");
                }
                _poseFilesById[pose.id] = file;
            }

            // Also index every manifest character pose slot for gap-fill by slot name.
            foreach (var character in Manifest.characters)
            {
                foreach (var pose in character.poses ?? new List<ExportPoseFile>())
                {
                    if (string.IsNullOrEmpty(pose.file)) continue;
                    string abs = Path.Combine(Root, pose.file.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(abs))
                    {
                        throw new FileNotFoundException($"Manifest pose file missing: {abs}");
                    }
                }
            }

            foreach (var asset in Storyboard.assets ?? new List<StoryboardAsset>())
            {
                _assets[asset.id] = asset;
            }

            MergeManifestArt();

            foreach (var audio in Storyboard.audio ?? new List<StoryboardAudio>())
            {
                _audio[audio.id] = audio;
            }

            foreach (var clip in Storyboard.clips ?? new List<StoryboardClip>())
            {
                _clips[clip.id] = clip;
            }

            foreach (var preset in Storyboard.presets ?? new List<StoryboardPreset>())
            {
                _presets[preset.id] = preset;
            }

            foreach (var ev in Storyboard.events ?? new List<StoryboardEvent>())
            {
                _events[ev.id] = ev;
            }

            foreach (var shot in Storyboard.shots ?? new List<StoryboardShot>())
            {
                _shotsById[shot.id] = shot;
                if (!string.IsNullOrEmpty(shot.name) && !_shotsByName.ContainsKey(shot.name))
                {
                    _shotsByName[shot.name] = shot;
                }
            }
        }

        /// <summary>
        /// Step 4: the manifest's own art list (visualAssets) fills in what storyboard.json lacks, such as the
        /// Lock Strip Housing and Power Fault Warning. Storyboard entries win when both list an id.
        /// Entries whose files are missing are skipped with a warning instead of failing the whole export.
        /// </summary>
        private void MergeManifestArt()
        {
            int added = 0;
            foreach (var asset in Manifest.visualAssets ?? new List<StoryboardAsset>())
            {
                if (asset == null || string.IsNullOrEmpty(asset.id) || _assets.ContainsKey(asset.id)) continue;
                if (asset.states == null) asset.states = new List<StoryboardAssetState>();
                if (!ManifestArtFilesExist(asset, out var missing))
                {
                    Debug.LogWarning($"[ForgeExportLoader] Manifest art \"{asset.name}\" skipped; file missing: {missing}");
                    continue;
                }

                _assets[asset.id] = asset;
                added++;
            }

            if (added > 0)
            {
                Debug.Log($"[ForgeExportLoader] Added {added} art entries from manifest visualAssets");
            }
        }

        private bool ManifestArtFilesExist(StoryboardAsset asset, out string missing)
        {
            missing = null;
            if (!string.IsNullOrEmpty(asset.image) && !File.Exists(Path.Combine(Root, asset.image.Replace('/', Path.DirectorySeparatorChar))))
            {
                missing = asset.image;
                return false;
            }

            foreach (var state in asset.states)
            {
                if (state == null || string.IsNullOrEmpty(state.file) ||
                    !File.Exists(Path.Combine(Root, state.file.Replace('/', Path.DirectorySeparatorChar))))
                {
                    missing = state?.file ?? "(state with no file)";
                    return false;
                }
            }

            return !string.IsNullOrEmpty(asset.image) || asset.states.Count > 0;
        }

        private string ResolvePoseFile(StoryboardPoseRef pose)
        {
            if (!string.IsNullOrEmpty(pose.file))
            {
                return Path.Combine(Root, pose.file.Replace('/', Path.DirectorySeparatorChar));
            }

            if (_characters.TryGetValue(pose.characterId, out var character))
            {
                string slot = !string.IsNullOrEmpty(pose.slot) ? pose.slot : pose.name;
                foreach (var p in character.poses)
                {
                    if (string.Equals(p.slot, slot, StringComparison.OrdinalIgnoreCase))
                    {
                        return Path.Combine(Root, p.file.Replace('/', Path.DirectorySeparatorChar));
                    }
                }
            }

            // Convention fallback used by schema v1 exporter.
            if (!string.IsNullOrEmpty(pose.characterId) && !string.IsNullOrEmpty(pose.slot))
            {
                string candidate = Path.Combine(Root, "poses", $"{pose.characterId}_{pose.slot}.png");
                if (File.Exists(candidate)) return candidate;
            }

            return null;
        }

        private void ValidateAllIds()
        {
            foreach (var shot in Storyboard.shots)
            {
                if (shot.background != null)
                {
                    ValidateBackground(shot.background.image, shot.background.visualAssetId, shot.background.clipId, shot.name);
                }

                foreach (var layer in shot.layers ?? new List<StoryboardLayer>())
                {
                    if (!string.IsNullOrEmpty(layer.poseId) && !_poseFilesById.ContainsKey(layer.poseId))
                    {
                        // Try late-bind from character slot if poseRefs incomplete.
                        TryLateBindPose(layer.poseId, layer.characterId);
                        if (!_poseFilesById.ContainsKey(layer.poseId))
                        {
                            throw new InvalidDataException($"Shot '{shot.name}' layer poseId missing: {layer.poseId}");
                        }
                    }

                    if (!string.IsNullOrEmpty(layer.visualAssetId))
                    {
                        RequireAsset(layer.visualAssetId, shot.name);
                        if (!string.IsNullOrEmpty(layer.assetStateId))
                        {
                            RequireAssetState(layer.visualAssetId, layer.assetStateId, shot.name);
                        }
                    }

                    if (!string.IsNullOrEmpty(layer.clipId)) RequireClip(layer.clipId, shot.name);

                    foreach (var key in layer.keys ?? new List<StoryboardLayerKey>())
                    {
                        if (key.action == null) continue;
                        if (key.action.type == "setPose" && !string.IsNullOrEmpty(key.action.poseId))
                        {
                            if (!_poseFilesById.ContainsKey(key.action.poseId))
                            {
                                TryLateBindPose(key.action.poseId, layer.characterId);
                                if (!_poseFilesById.ContainsKey(key.action.poseId))
                                {
                                    throw new InvalidDataException($"Shot '{shot.name}' setPose poseId missing: {key.action.poseId}");
                                }
                            }
                        }
                        if (key.action.type == "setState" && !string.IsNullOrEmpty(key.action.stateId) && !string.IsNullOrEmpty(layer.visualAssetId))
                        {
                            RequireAssetState(layer.visualAssetId, key.action.stateId, shot.name);
                        }
                    }
                }

                foreach (var block in shot.audioBlocks ?? new List<StoryboardAudioBlock>())
                {
                    if (!string.IsNullOrEmpty(block.audioId)) RequireAudio(block.audioId, shot.name);
                }

                foreach (var cue in shot.eventCues ?? new List<StoryboardEventCue>())
                {
                    if (!_events.ContainsKey(cue.eventId))
                    {
                        throw new InvalidDataException($"Shot '{shot.name}' event cue id missing: {cue.eventId}");
                    }
                }

                foreach (var fx in shot.effects ?? new List<StoryboardEffectKey>())
                {
                    if (!string.IsNullOrEmpty(fx.presetId) && !_presets.ContainsKey(fx.presetId))
                    {
                        throw new InvalidDataException($"Shot '{shot.name}' preset missing: {fx.presetId}");
                    }
                }
            }

            foreach (var binding in Storyboard.bindings ?? new List<StoryboardBinding>())
            {
                if (!_events.ContainsKey(binding.eventId))
                {
                    throw new InvalidDataException($"Binding event missing: {binding.eventId}");
                }
                if (binding.action == null) continue;
                if (binding.action.type == "playSfx" && !string.IsNullOrEmpty(binding.action.audioId))
                {
                    RequireAudio(binding.action.audioId, "binding");
                }
                if (binding.action.type == "setState" && !string.IsNullOrEmpty(binding.targetLayerId) && !string.IsNullOrEmpty(binding.action.stateId))
                {
                    // target layer resolved at play time; state validated when asset known
                }
            }

            // File existence for every indexed media path.
            foreach (var path in _poseFilesById.Values) RequireFile(path);
            foreach (var asset in _assets.Values)
            {
                if (!string.IsNullOrEmpty(asset.image)) RequireRelative(asset.image);
                foreach (var state in asset.states) RequireRelative(state.file);
            }
            foreach (var audio in _audio.Values) RequireRelative(audio.file);
            foreach (var clip in _clips.Values) RequireRelative(clip.file);
        }

        private void TryLateBindPose(string poseId, string characterId)
        {
            if (_poseFilesById.ContainsKey(poseId)) return;

            // Watch/layers sometimes store raw forge pose ids that match character pose PNG names indirectly.
            // Search all character pose files for an id substring match, then by character+common slots.
            foreach (var character in _characters.Values)
            {
                if (!string.IsNullOrEmpty(characterId) && character.id != characterId) continue;
                foreach (var pose in character.poses)
                {
                    string abs = Path.Combine(Root, pose.file.Replace('/', Path.DirectorySeparatorChar));
                    // Forge often names source pose files by pose uuid; exported files use character_slot.
                    // Accept if the poseId equals a known storyboard pose ref already handled.
                    if (File.Exists(abs))
                    {
                        // Map by scanning storyboard pose refs with same character for matching id already done.
                    }
                }
            }

            // Direct PNG named by pose id under poses/ (rare).
            string direct = Path.Combine(Root, "poses", poseId + ".png");
            if (File.Exists(direct))
            {
                _poseFilesById[poseId] = direct;
            }
        }

        private void ValidateBackground(string image, string visualAssetId, string clipId, string ctx)
        {
            if (!string.IsNullOrEmpty(image)) RequireRelative(image);
            if (!string.IsNullOrEmpty(visualAssetId)) RequireAsset(visualAssetId, ctx);
            if (!string.IsNullOrEmpty(clipId)) RequireClip(clipId, ctx);
        }

        private void RequireAsset(string id, string ctx)
        {
            if (!_assets.ContainsKey(id)) throw new InvalidDataException($"[{ctx}] asset missing: {id}");
        }

        private void RequireAssetState(string assetId, string stateId, string ctx)
        {
            var asset = _assets[assetId];
            foreach (var state in asset.states)
            {
                if (state.id == stateId) return;
            }
            throw new InvalidDataException($"[{ctx}] asset state missing: {assetId}/{stateId}");
        }

        private void RequireAudio(string id, string ctx)
        {
            if (!_audio.ContainsKey(id)) throw new InvalidDataException($"[{ctx}] audio missing: {id}");
        }

        private void RequireClip(string id, string ctx)
        {
            if (!_clips.ContainsKey(id)) throw new InvalidDataException($"[{ctx}] clip missing: {id}");
        }

        private void RequireRelative(string relative)
        {
            if (string.IsNullOrEmpty(relative)) return;
            RequireFile(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static void RequireFile(string abs)
        {
            if (!File.Exists(abs)) throw new FileNotFoundException(abs);
        }

        public StoryboardShot GetShotByNameOrThrow(string name)
        {
            if (_shotsByName.TryGetValue(name, out var shot)) return shot;
            throw new InvalidDataException($"Shot not found: {name}");
        }

        public Texture2D LoadPoseTexture(string poseId)
        {
            if (!_poseFilesById.TryGetValue(poseId, out var path))
            {
                throw new InvalidDataException($"Pose not indexed: {poseId}");
            }
            return LoadTexture(path);
        }

        public Texture2D LoadCharacterSlotTexture(string characterId, string slot)
        {
            if (!_characters.TryGetValue(characterId, out var character))
            {
                throw new InvalidDataException($"Character missing: {characterId}");
            }
            foreach (var pose in character.poses)
            {
                if (string.Equals(pose.slot, slot, StringComparison.OrdinalIgnoreCase))
                {
                    return LoadTexture(Path.Combine(Root, pose.file.Replace('/', Path.DirectorySeparatorChar)));
                }
            }
            throw new InvalidDataException($"Character '{characterId}' missing slot '{slot}'");
        }

        public Texture2D LoadAssetStateTexture(string assetId, string stateNameOrId)
        {
            var asset = RequireAssetObj(assetId);
            foreach (var state in asset.states)
            {
                if (state.id == stateNameOrId || string.Equals(state.name, stateNameOrId, StringComparison.OrdinalIgnoreCase))
                {
                    return LoadTexture(Path.Combine(Root, state.file.Replace('/', Path.DirectorySeparatorChar)));
                }
            }
            if (!string.IsNullOrEmpty(asset.image))
            {
                return LoadTexture(Path.Combine(Root, asset.image.Replace('/', Path.DirectorySeparatorChar)));
            }
            throw new InvalidDataException($"Asset '{assetId}' has no state '{stateNameOrId}'");
        }

        public Texture2D LoadAssetImage(string assetId)
        {
            var asset = RequireAssetObj(assetId);
            if (!string.IsNullOrEmpty(asset.image))
            {
                return LoadTexture(Path.Combine(Root, asset.image.Replace('/', Path.DirectorySeparatorChar)));
            }
            if (asset.states != null && asset.states.Count > 0)
            {
                return LoadTexture(Path.Combine(Root, asset.states[0].file.Replace('/', Path.DirectorySeparatorChar)));
            }
            throw new InvalidDataException($"Asset '{assetId}' has no image");
        }

        public Texture2D LoadRelativeTexture(string relative)
        {
            return LoadTexture(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));
        }

        public string GetClipAbsolutePath(string clipId)
        {
            if (!_clips.TryGetValue(clipId, out var clip)) throw new InvalidDataException($"Clip missing: {clipId}");
            return Path.Combine(Root, clip.file.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// Step 3: storyboard.json is an older sidecar and lists only some audio. Add the rest from the baked
        /// Forge manifest (audioAssets) so name lookups (e.g. "Tone 03") find them. Default export only.
        /// </summary>
        private void MergeBakedAudio()
        {
            if (!string.Equals(Root, DefaultExportRoot, StringComparison.OrdinalIgnoreCase)) return;
            var db = NeonRecall.Title.NeonRecallContent.Database;
            if (db == null || db.audioAssets == null) return;
            foreach (var a in db.audioAssets)
            {
                if (a == null || string.IsNullOrEmpty(a.id) || _audio.ContainsKey(a.id)) continue;
                _audio[a.id] = new StoryboardAudio { id = a.id, name = a.name, kind = a.kind, file = a.file, durationSec = a.durationSec };
            }
        }

        public AudioClip LoadAudio(string audioId)
        {
            if (_audioCache.TryGetValue(audioId, out var cached) && cached != null) return cached;
            if (!_audio.TryGetValue(audioId, out var audio)) throw new InvalidDataException($"Audio missing: {audioId}");

            // Device-safe: Resources mirror under Audio/Forge/{id} (imported AudioClip).
            var resourcesClip = Resources.Load<AudioClip>("Audio/Forge/" + audioId);
            if (resourcesClip != null)
            {
                _audioCache[audioId] = resourcesClip;
                return resourcesClip;
            }

            string path = Path.Combine(Root, audio.file.Replace('/', Path.DirectorySeparatorChar));
            var clip = LoadAudioAtPath(path);
            _audioCache[audioId] = clip;
            return clip;
        }

        public AudioClip FindAudioByNameContains(string needle)
        {
            foreach (var audio in _audio.Values)
            {
                if (audio.name != null && audio.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return LoadAudio(audio.id);
                }
            }
            return null;
        }

        public StoryboardAsset FindAssetByNameContains(string needle)
        {
            foreach (var asset in _assets.Values)
            {
                if (asset.name != null && asset.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return asset;
                }
            }
            return null;
        }

        public string HeroCharacterId
        {
            get
            {
                foreach (var c in _characters.Values)
                {
                    if (string.Equals(c.role, "hero", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c.name, "Hero", StringComparison.OrdinalIgnoreCase))
                    {
                        return c.id;
                    }
                }
                throw new InvalidDataException("Hero character missing in manifest");
            }
        }

        public string DroneCharacterId
        {
            get
            {
                foreach (var c in _characters.Values)
                {
                    if (c.id == HeroCharacterId) continue;
                    return c.id;
                }
                throw new InvalidDataException("Drone character missing in manifest");
            }
        }

        private StoryboardAsset RequireAssetObj(string assetId)
        {
            if (!_assets.TryGetValue(assetId, out var asset)) throw new InvalidDataException($"Asset missing: {assetId}");
            return asset;
        }

        private Texture2D LoadTexture(string absolutePath)
        {
            if (_textureCache.TryGetValue(absolutePath, out var cached) && cached != null) return cached;
            if (!File.Exists(absolutePath)) throw new FileNotFoundException(absolutePath);
            byte[] bytes = File.ReadAllBytes(absolutePath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes)) throw new InvalidDataException($"Failed LoadImage: {absolutePath}");
            tex.name = Path.GetFileName(absolutePath);
            _textureCache[absolutePath] = tex;
            return tex;
        }

        private static AudioClip LoadAudioAtPath(string absolutePath)
        {
            if (!File.Exists(absolutePath)) throw new FileNotFoundException(absolutePath);

            string dataPath = Application.dataPath.Replace('\\', '/');
            string abs = absolutePath.Replace('\\', '/');
            if (abs.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
            {
                string assetPath = "Assets" + abs.Substring(dataPath.Length);
                var imported = LoadAudioClipAsset(assetPath);
                if (imported != null) return imported;
            }

            throw new InvalidOperationException($"AudioClip not available (import pending?): {absolutePath}");
        }

        public AudioClip LoadProjectAudio(string resourcesOrAssetPath)
        {
            // Prefer Resources paths (device-safe). Accept "Audio/..." or full Assets/... paths.
            if (!string.IsNullOrEmpty(resourcesOrAssetPath))
            {
                string resourcesKey = resourcesOrAssetPath;
                if (resourcesKey.StartsWith("Assets/Resources/", StringComparison.OrdinalIgnoreCase))
                {
                    resourcesKey = resourcesKey.Substring("Assets/Resources/".Length);
                }
                else if (resourcesKey.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    // Non-Resources asset path — try AssetDatabase in Editor only below.
                    resourcesKey = null;
                }

                if (resourcesKey != null)
                {
                    if (resourcesKey.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
                        resourcesKey.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ||
                        resourcesKey.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                    {
                        resourcesKey = resourcesKey.Substring(0, resourcesKey.LastIndexOf('.'));
                    }
                    var fromResources = Resources.Load<AudioClip>(resourcesKey);
                    if (fromResources != null) return fromResources;
                }
            }

            var clip = LoadAudioClipAsset(resourcesOrAssetPath);
            if (clip != null) return clip;
            return Resources.Load<AudioClip>(resourcesOrAssetPath);
        }

        /// <summary>Find first storyboard preset of the given type, or null.</summary>
        public StoryboardPreset FindPresetByType(string type)
        {
            foreach (var preset in _presets.Values)
            {
                if (string.Equals(preset.type, type, StringComparison.OrdinalIgnoreCase))
                {
                    return preset;
                }
            }
            return null;
        }

        private static AudioClip LoadAudioClipAsset(string assetPath)
        {
            // Reflection keeps NeonRecall runtime asmdef free of a UnityEditor reference.
            var assetDatabase = Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
            if (assetDatabase == null) return null;
            var method = assetDatabase.GetMethod(
                "LoadAssetAtPath",
                new[] { typeof(string), typeof(Type) });
            if (method == null) return null;
            return method.Invoke(null, new object[] { assetPath, typeof(AudioClip) }) as AudioClip;
        }
    }
}
