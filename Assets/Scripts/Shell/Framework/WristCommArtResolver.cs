using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// MVP lookup for Wrist Comm art. The schema does not link commBoard.pads[] or the
    /// wrist_comm_hud theme slot to visualAssets, so this matches by id/name, then by tag.
    /// </summary>
    public sealed class WristCommArtResolver
    {
        public const string HudFrameId = "c9075e34-ed12-4e36-b995-8722f80281f4";
        public const string HudFrameName = "PH Wrist Comm HUD Frame";

        private static readonly Regex PadName = new Regex(
            @"^(?:PH\s+)?Comm Pad\s+(\d+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly string[] ArtTags = { "placeholder", "mvp", "comm" };

        public StoryboardAsset Frame { get; private set; }
        private readonly Dictionary<int, StoryboardAsset> _pads = new Dictionary<int, StoryboardAsset>();

        public IReadOnlyDictionary<int, StoryboardAsset> Pads => _pads;
        public bool HasFrame => Frame != null;

        public StoryboardAsset Pad(int index) => _pads.TryGetValue(index, out var a) ? a : null;

        public static WristCommArtResolver Resolve(IEnumerable<StoryboardAsset> assets)
        {
            var result = new WristCommArtResolver();
            if (assets == null) return result;

            var list = new List<StoryboardAsset>();
            foreach (var a in assets)
            {
                if (a != null && !string.IsNullOrEmpty(a.id)) list.Add(a);
            }

            result.Frame = PickFrame(list);
            for (int n = 1; n <= 8; n++)
            {
                var pad = PickPad(list, n);
                if (pad != null) result._pads[n] = pad;
            }

            return result;
        }

        private static StoryboardAsset PickFrame(List<StoryboardAsset> assets)
        {
            foreach (var a in assets)
            {
                if (string.Equals(a.id, HudFrameId, StringComparison.OrdinalIgnoreCase)) return a;
            }

            foreach (var a in assets)
            {
                if (string.Equals(a.name, HudFrameName, StringComparison.OrdinalIgnoreCase)) return a;
            }

            foreach (var a in assets)
            {
                if (HasArtTag(a) && NameContains(a, "HUD Frame")) return a;
            }

            foreach (var a in assets)
            {
                if (NameContains(a, "Wrist Comm HUD Frame")) return a;
            }

            return null;
        }

        private static StoryboardAsset PickPad(List<StoryboardAsset> assets, int index)
        {
            string exact = "PH Comm Pad " + index;
            foreach (var a in assets)
            {
                if (string.Equals(a.name, exact, StringComparison.OrdinalIgnoreCase)) return a;
            }

            foreach (var a in assets)
            {
                var m = PadName.Match(a.name ?? "");
                if (m.Success && m.Groups[1].Value == index.ToString()) return a;
            }

            foreach (var a in assets)
            {
                if (!HasArtTag(a)) continue;
                var m = PadName.Match(a.name ?? "");
                if (m.Success && m.Groups[1].Value == index.ToString()) return a;
            }

            return null;
        }

        private static bool HasArtTag(StoryboardAsset a)
        {
            if (a.tags == null) return false;
            foreach (var tag in a.tags)
            {
                if (string.IsNullOrEmpty(tag)) continue;
                foreach (var want in ArtTags)
                {
                    if (string.Equals(tag, want, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }

            return false;
        }

        private static bool NameContains(StoryboardAsset a, string needle) =>
            a.name != null && a.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
