using AdventureLens.Core.Content;
using UnityEngine;

namespace NeonRecall.Title
{
    /// <summary>
    /// Neon Recall's door to the baked Forge content. Works the same in the editor and in player builds.
    /// If the baked asset is missing, it logs one loud error and returns null; callers then use safe defaults.
    /// </summary>
    public static class NeonRecallContent
    {
        public const string LinkResourcesPath = "NeonRecallContentLink";

        /// <summary>Device-safe mirror of Forge audio, one clip per audioAssets id.</summary>
        public const string ForgeAudioResourcesFolder = "Audio/Forge";

        /// <summary>Forge key of the Gate Drone encounter.</summary>
        public const string GateDroneEncounterKey = "enc-gate-drone";

        /// <summary>The Gate Drone's attack table (Forge attackTables[].name).</summary>
        public const string GateDroneAttackTableName = "Gate Drone attacks";

        /// <summary>Forge difficultyProfiles key used when nothing else is chosen.</summary>
        public const string DefaultDifficultyKey = "normal";

        private static ContentDatabase _cached;
        private static bool _looked;
        private static ContentDatabase _override;

        /// <summary>Forge difficulty key for the next encounter (story, normal or hard).</summary>
        public static string DifficultyKey { get; set; } = DefaultDifficultyKey;

        public static ContentDatabase Database
        {
            get
            {
                if (_override != null)
                {
                    return _override;
                }

                if (!_looked)
                {
                    _looked = true;
                    var link = Resources.Load<NeonRecallContentLink>(LinkResourcesPath);
                    _cached = link != null ? link.database : null;
                    if (_cached == null || !_cached.HasContent)
                    {
                        _cached = null;
                        Debug.LogError(
                            "[NeonRecallContent] Baked Forge content is MISSING (Resources/" + LinkResourcesPath +
                            " -> NeonRecallContent.asset). Using built-in safe defaults (5 hearts, 20 points each, miss = 10). " +
                            "Fix: Adventure Lens > Import Forge Export, then Adventure Lens > Neon Recall > Link Baked Content.");
                    }
                    else
                    {
                        Debug.Log($"[NeonRecallContent] Using baked Forge content {_cached.header.contentHash} (schema v{_cached.header.schemaVersion}.{_cached.header.schemaMinor}).");
                    }
                }

                return _cached;
            }
        }

        /// <summary>Tests only: use this database instead of the baked one (null clears it).</summary>
        public static void SetOverrideForTests(ContentDatabase database)
        {
            _override = database;
        }

        /// <summary>Forget the cached lookup so the next read loads the link again.</summary>
        public static void ResetCache()
        {
            _looked = false;
            _cached = null;
        }

        public static AudioClip LoadAudio(AudioAssetRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.id))
            {
                return null;
            }

            var clip = Resources.Load<AudioClip>(ForgeAudioResourcesFolder + "/" + record.id);
            if (clip == null)
            {
                Debug.LogWarning($"[NeonRecallContent] Forge audio \"{record.name}\" ({record.id}) has no clip at Resources/{ForgeAudioResourcesFolder}/{record.id}.");
            }

            return clip;
        }

        public static AudioClip LoadAudioByNameContains(string text)
        {
            var db = Database;
            return db == null ? null : LoadAudio(db.FindAudioByNameContains(text));
        }

        /// <summary>Button N plays Forge "Gate Security Keypad Tone 0N".</summary>
        public static AudioClip LoadKeypadTone(int buttonNumber)
        {
            if (buttonNumber < 1 || buttonNumber > 9)
            {
                return null;
            }

            return LoadAudioByNameContains($"Keypad Tone 0{buttonNumber}");
        }

        public static AudioClip LoadKeypadPress() => LoadAudioByNameContains("Keypad Press");
    }
}
