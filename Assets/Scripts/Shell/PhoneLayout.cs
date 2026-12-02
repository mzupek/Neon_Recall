using UnityEngine;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Phone-first layout helpers (touch is the primary input; Neon Recall is a mobile game).
    /// All sizes are in canvas reference units: the shell canvases use a 1920x1080 CanvasScaler with
    /// "match width or height" 0.5 (BattleLayerStack.EnsureOverlayCanvas), so the on-screen size of one unit is
    /// <see cref="ScaleFactor"/> pixels. The pure functions below take the safe area size in those units, so
    /// EditMode tests can check 1920x1080 landscape and 1080x2400 portrait without a Game view.
    /// </summary>
    public static class PhoneLayout
    {
        public const float RefWidth = 1920f;
        public const float RefHeight = 1080f;

        /// <summary>Smallest comfortable touch target on a phone (about 9 mm at 400 dpi is roughly 140 units).</summary>
        public const float MinTouchTarget = 140f;

        /// <summary>Canvas units to pixels for CanvasScaler ScaleWithScreenSize, match 0.5, 1920x1080 reference.</summary>
        public static float ScaleFactor(int screenW, int screenH)
        {
            screenW = Mathf.Max(1, screenW);
            screenH = Mathf.Max(1, screenH);
            return Mathf.Exp(0.5f * Mathf.Log(screenW / RefWidth) + 0.5f * Mathf.Log(screenH / RefHeight));
        }

        /// <summary>Size of the safe area in canvas reference units.</summary>
        public static Vector2 SafeRefSize(Rect safePixels, int screenW, int screenH)
        {
            var s = ScaleFactor(screenW, screenH);
            return new Vector2(safePixels.width / s, safePixels.height / s);
        }

        /// <summary>The current screen's safe area size in canvas reference units.</summary>
        public static Vector2 CurrentSafeRefSize()
        {
            return SafeRefSize(Screen.safeArea, Screen.width, Screen.height);
        }

        /// <summary>A full-stretch child anchored to Screen.safeArea (notches and home bars stay clear).</summary>
        public static RectTransform CreateSafeAreaRoot(Transform parent, string name = "SafeArea")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            ApplySafeArea(rt);
            return rt;
        }

        public static void ApplySafeArea(RectTransform rt)
        {
            var safe = Screen.safeArea;
            var min = safe.position;
            var max = safe.position + safe.size;
            min.x /= Mathf.Max(1, Screen.width);
            min.y /= Mathf.Max(1, Screen.height);
            max.x /= Mathf.Max(1, Screen.width);
            max.y /= Mathf.Max(1, Screen.height);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        // ---------- Gate pad (GatePadView) ----------

        /// <summary>Gate keypad vertical offset from the safe area center (below the callout and the lock strip).</summary>
        public const float GatePadCenterY = -60f;

        public struct GatePadLayout
        {
            /// <summary>Square housing size.</summary>
            public float Size;

            public float ButtonSize;

            /// <summary>Centre-to-centre distance between neighbouring buttons.</summary>
            public float Pitch;

            /// <summary>Extra transparent hit area added on every side of a button (never overlaps its neighbour).</summary>
            public float HitPadding;
        }

        /// <summary>
        /// The keypad was 520 units with 110-unit buttons. It now grows with the screen up to 720 (buttons about 150),
        /// but never past the safe width, and never so tall that it reaches the callout or lock strip near the top.
        /// </summary>
        public static GatePadLayout GatePad(Vector2 safeRef)
        {
            var size = Mathf.Clamp(Mathf.Min(safeRef.x * 0.96f, safeRef.y * 0.66f), 420f, 720f);
            var pitch = size * 0.25f;          // same 130/520 proportions as the Forge housing art
            var button = pitch * 0.846f;       // 110/130
            var gap = pitch - button;
            return new GatePadLayout
            {
                Size = size,
                ButtonSize = button,
                Pitch = pitch * 1f,
                HitPadding = Mathf.Max(0f, gap * 0.5f - 1f)
            };
        }

        /// <summary>Scale of the new pad against the original 520-unit pad (the buttons and housing grow together).</summary>
        public static float GatePadScale(GatePadLayout l) => l.Size / 520f;

        // ---------- Continue screen (ShellContinueScreen) ----------

        public struct ContinueLayout
        {
            public Vector2 CardSize;
            public Vector2 ContinueButtonSize;
            public Vector2 QuitButtonSize;
            public float TitleY, BodyY, ContinueY, QuitY;
        }

        /// <summary>Card, 'Continue' (was 300x56) and 'Quit' buttons sized for thumbs, inside the safe area.</summary>
        public static ContinueLayout Continue(Vector2 safeRef)
        {
            var cardW = Mathf.Min(780f, safeRef.x * 0.92f);
            var cardH = Mathf.Min(640f, safeRef.y * 0.92f);
            var btnW = cardW - 120f;
            return new ContinueLayout
            {
                CardSize = new Vector2(cardW, cardH),
                ContinueButtonSize = new Vector2(btnW, 130f),
                QuitButtonSize = new Vector2(btnW, 100f),
                TitleY = cardH * 0.5f - 70f,
                BodyY = cardH * 0.5f - 175f,
                ContinueY = -(cardH * 0.5f) + 270f,
                QuitY = -(cardH * 0.5f) + 105f
            };
        }

        // ---------- World 1 screen (World1Director) ----------

        /// <summary>A rect in 0..1 of the safe area, origin bottom-left.</summary>
        public struct NormRect
        {
            public float X, Y, W, H;

            public NormRect(float x, float y, float w, float h)
            {
                X = x; Y = y; W = w; H = h;
            }

            public Rect ToUnits(Vector2 safeRef) => new Rect(X * safeRef.x, Y * safeRef.y, W * safeRef.x, H * safeRef.y);
        }

        /// <summary>Vertical bands and control grids of the World 1 screen, as fractions of the safe area.</summary>
        public static class World1
        {
            public const float SideMargin = 0.03f;
            public static readonly NormRect Title = new NormRect(0.03f, 0.91f, 0.94f, 0.07f);
            public static readonly NormRect Banner = new NormRect(0.03f, 0.83f, 0.94f, 0.07f);
            public static readonly NormRect Status = new NormRect(0.03f, 0.66f, 0.94f, 0.16f);
            public static readonly NormRect Controls = new NormRect(0.03f, 0.14f, 0.94f, 0.48f);
            public static readonly NormRect Prompt = new NormRect(0.03f, 0.04f, 0.94f, 0.08f);

            // Touch overlay (fractions of the safe area). Sized for thumbs on a phone at 1920x1080.
            public static readonly NormRect HoverLeft = new NormRect(0.02f, 0.02f, 0.22f, 0.20f);
            public static readonly NormRect HoverRight = new NormRect(0.26f, 0.02f, 0.22f, 0.20f);
            public static readonly NormRect HoverDuck = new NormRect(0.54f, 0.02f, 0.20f, 0.16f);
            public static readonly NormRect HoverJump = new NormRect(0.76f, 0.02f, 0.22f, 0.20f);
            public static readonly NormRect HoverHearts = new NormRect(0.03f, 0.84f, 0.50f, 0.06f);
            public static readonly NormRect EchoButton = new NormRect(0.72f, 0.86f, 0.25f, 0.10f);
            public static readonly NormRect ApproachShard = new NormRect(0.35f, 0.40f, 0.30f, 0.22f);

            public const float LaneGap = 0.02f;
            public const int PadColumns = 4;
            public const float PadColGap = 0.02f;
            public const float PadRowGap = 0.04f;

            /// <summary>Lane i of n (0-based), full height of Controls, side by side. Relative to the Controls rect.</summary>
            public static NormRect Lane(int index, int count)
            {
                count = Mathf.Max(1, count);
                var w = (1f - LaneGap * (count - 1)) / count;
                return new NormRect(index * (w + LaneGap), 0f, w, 1f);
            }

            /// <summary>Pad n (1-based) in a 4-column grid, row 1 on top. Relative to the Controls rect.</summary>
            public static NormRect Pad(int pad, int totalPads)
            {
                var rows = Mathf.Max(1, Mathf.CeilToInt(totalPads / (float)PadColumns));
                var col = (pad - 1) % PadColumns;
                var row = (pad - 1) / PadColumns;
                var w = (1f - PadColGap * (PadColumns - 1)) / PadColumns;
                var h = (1f - PadRowGap * (rows - 1)) / rows;
                return new NormRect(col * (w + PadColGap), 1f - (row + 1) * h - row * PadRowGap, w, h);
            }
        }

        // ---------- Shot callouts (World 1 cutscenes) ----------

        public const float CalloutFontSize = 36f;
        public const float CalloutFontSizeMax = 40f;
        public const float CalloutMinFontSize = 28f;
        public const float CalloutMaxWidthFrac = 0.62f;
        public const float CalloutSideMargin = 24f;
        public const float CalloutPadX = 28f;
        public const float CalloutPadY = 20f;
        public const float CalloutSpeakerHeight = 28f;
        public const float CalloutMarkerSize = 28f;
        /// <summary>Bottom of the allowed callout region, as a fraction of safe height (clears World1.Prompt).</summary>
        public const float CalloutPromptClearFrac = 0.14f;
        /// <summary>Top of the allowed callout region, as a fraction of safe height (clears World1.Title).</summary>
        public const float CalloutTopClearFrac = 0.88f;
        public static readonly Vector2 CalloutDefaultAnchor = new Vector2(0.5f, 0.2f);

        public struct CalloutBox
        {
            public Rect Rect;
            public Vector2 SafeRef;
            public Vector2 TailFrom;
            public Vector2 TailTo;
            public bool HasTail;
            public float FontSize;
            public float MaxWidth;
        }

        /// <summary>Layout helpers for Zelda-style shot callouts, in safe-area reference units.</summary>
        public static class Callout
        {
            public const float FontSize = CalloutFontSize;
            public const float FontSizeMax = CalloutFontSizeMax;
            public const float MinFontSize = CalloutMinFontSize;
            public const float MaxWidthFrac = CalloutMaxWidthFrac;
            public const float SideMargin = CalloutSideMargin;
            public const float PadX = CalloutPadX;
            public const float PadY = CalloutPadY;
            public const float SpeakerHeight = CalloutSpeakerHeight;
            public const float MarkerSize = CalloutMarkerSize;
            public const float PromptClearFrac = CalloutPromptClearFrac;
            public const float TopClearFrac = CalloutTopClearFrac;

            public static Vector2 SanitizeAnchor(Vector2 anchor)
            {
                if (float.IsNaN(anchor.x) || float.IsNaN(anchor.y) || float.IsInfinity(anchor.x) || float.IsInfinity(anchor.y)
                    || anchor.x < 0f || anchor.x > 1f || anchor.y < 0f || anchor.y > 1f)
                {
                    return CalloutDefaultAnchor;
                }

                return anchor;
            }

            /// <summary>Stage-normalized (x right, y down) to safe-area units (origin bottom-left) through a 16:9 envelope stage.</summary>
            public static Vector2 StageToSafe(Vector2 anchorYDown, Vector2 safeRef, int screenW, int screenH, Rect safePx)
            {
                anchorYDown = SanitizeAnchor(anchorYDown);
                screenW = Mathf.Max(1, screenW);
                screenH = Mathf.Max(1, screenH);
                var stageW = Mathf.Max(screenW, screenH * (RefWidth / RefHeight));
                var stageH = Mathf.Max(screenH, screenW * (RefHeight / RefWidth));
                var stageX = (screenW - stageW) * 0.5f;
                var stageY = (screenH - stageH) * 0.5f;
                var sx = stageX + anchorYDown.x * stageW;
                var sy = stageY + (1f - anchorYDown.y) * stageH;
                var scale = Mathf.Max(0.0001f, ScaleFactor(screenW, screenH));
                return new Vector2((sx - safePx.x) / scale, (sy - safePx.y) / scale);
            }

            public static float MaxWidth(Vector2 safeRef) => safeRef.x * MaxWidthFrac;

            public static CalloutBox Place(
                Vector2 safeRef,
                Vector2 anchorYDown,
                string text,
                bool hasSpeaker,
                bool hasMarker,
                bool wantTail,
                Vector2? tailAnchorYDown,
                int screenW,
                int screenH,
                Rect safePx)
            {
                var font = FontSize;
                var maxW = MaxWidth(safeRef);
                var chars = string.IsNullOrEmpty(text) ? 1 : text.Length;
                var natural = chars * font * 0.55f;
                var innerW = Mathf.Clamp(natural, font * 3f, Mathf.Max(font * 3f, maxW - 2f * PadX));
                var lines = Mathf.Max(1, Mathf.CeilToInt(natural / Mathf.Max(1f, innerW)));
                var boxW = Mathf.Clamp(innerW + 2f * PadX, font * 4f, maxW);
                var boxH = lines * font * 1.25f + 2f * PadY
                           + (hasSpeaker ? SpeakerHeight : 0f)
                           + (hasMarker ? MarkerSize * 0.45f : 0f);

                var allowed = AllowedRect(safeRef);
                var center = StageToSafe(anchorYDown, safeRef, screenW, screenH, safePx);
                center.x = Mathf.Clamp(center.x, allowed.xMin + boxW * 0.5f, allowed.xMax - boxW * 0.5f);
                center.y = Mathf.Clamp(center.y, allowed.yMin + boxH * 0.5f, allowed.yMax - boxH * 0.5f);
                // If the box is larger than the allowed region, pin it inside as far as possible.
                if (boxW > allowed.width) { boxW = allowed.width; center.x = allowed.center.x; }
                if (boxH > allowed.height) { boxH = allowed.height; center.y = allowed.center.y; }

                var rect = new Rect(center.x - boxW * 0.5f, center.y - boxH * 0.5f, boxW, boxH);
                Vector2 tailFrom = center;
                Vector2 tailTo = center;
                bool hasTail = false;
                if (wantTail && tailAnchorYDown.HasValue)
                {
                    tailTo = StageToSafe(tailAnchorYDown.Value, safeRef, screenW, screenH, safePx);
                    tailFrom = ClosestPointOnRect(rect, tailTo);
                    hasTail = (tailTo - tailFrom).sqrMagnitude > 4f;
                }

                return new CalloutBox
                {
                    Rect = rect,
                    SafeRef = safeRef,
                    TailFrom = tailFrom,
                    TailTo = tailTo,
                    HasTail = hasTail,
                    FontSize = font,
                    MaxWidth = maxW
                };
            }

            /// <summary>The region a callout box must stay inside (safe area minus prompt and title bands).</summary>
            public static Rect AllowedRect(Vector2 safeRef)
            {
                var yMin = PromptClearFrac * safeRef.y;
                var yMax = TopClearFrac * safeRef.y;
                return Rect.MinMaxRect(SideMargin, yMin, safeRef.x - SideMargin, yMax);
            }

            public static Vector2 ClosestPointOnRect(Rect rect, Vector2 point)
            {
                return new Vector2(Mathf.Clamp(point.x, rect.xMin, rect.xMax), Mathf.Clamp(point.y, rect.yMin, rect.yMax));
            }

            /// <summary>Convert a safe-area (origin bottom-left) rect's center to a center-anchored child's anchoredPosition.</summary>
            public static Vector2 SafeCenterToAnchored(Rect rect, Vector2 safeRef)
            {
                return new Vector2(rect.center.x - safeRef.x * 0.5f, rect.center.y - safeRef.y * 0.5f);
            }
        }
    }
}
