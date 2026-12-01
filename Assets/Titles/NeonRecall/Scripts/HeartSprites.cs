using AdventureLens.Core.Life;
using UnityEngine;

namespace NeonRecall.Title
{
    /// <summary>Placeholder heart art drawn in code (full, half, empty). Swap for Forge art later.</summary>
    public static class HeartSprites
    {
        private const int Size = 64;
        private static Sprite _full;
        private static Sprite _half;
        private static Sprite _empty;

        public static readonly Color FillColor = new Color(1f, 0.18f, 0.42f, 1f);
        public static readonly Color EmptyColor = new Color(0.16f, 0.12f, 0.2f, 0.9f);
        public static readonly Color OutlineColor = new Color(0.05f, 0.95f, 1f, 1f);

        public static Sprite For(HeartState state)
        {
            switch (state)
            {
                case HeartState.Full: return _full != null ? _full : (_full = Make(1f, "Heart_Full"));
                case HeartState.Half: return _half != null ? _half : (_half = Make(0.5f, "Heart_Half"));
                default: return _empty != null ? _empty : (_empty = Make(0f, "Heart_Empty"));
            }
        }

        private static Sprite Make(float fillFraction, string name)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[Size * Size];
            for (var py = 0; py < Size; py++)
            {
                for (var px = 0; px < Size; px++)
                {
                    // Heart curve (x^2 + y^2 - 1)^3 - x^2 y^3 <= 0, in about [-1.3, 1.3].
                    var x = (px + 0.5f) / Size * 2.6f - 1.3f;
                    var y = (py + 0.5f) / Size * 2.6f - 1.2f;
                    var inside = Heart(x, y) <= 0f;
                    var insideInner = Heart(x * 1.16f, y * 1.16f + 0.03f) <= 0f;
                    Color c = Color.clear;
                    if (inside && !insideInner)
                    {
                        c = OutlineColor;
                    }
                    else if (insideInner)
                    {
                        var filled = (px + 0.5f) / Size <= fillFraction;
                        c = filled ? FillColor : EmptyColor;
                    }

                    pixels[py * Size + px] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }

        private static float Heart(float x, float y)
        {
            var a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y;
        }
    }
}
