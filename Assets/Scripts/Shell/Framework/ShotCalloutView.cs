using System.Collections.Generic;
using NeonRecall.IndieForge;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// One Zelda-style comic callout inside the PhoneLayout safe area. All graphics have
    /// raycastTarget = false; the existing full-screen ContinueTapTarget receives taps.
    /// </summary>
    public sealed class ShotCalloutView : MonoBehaviour
    {
        public const string RootName = "ShotCalloutView";

        private Font _font;
        private RectTransform _root;
        private RectTransform _box;
        private Image _boxImage;
        private Text _speaker;
        private Text _body;
        private Text _marker;
        private readonly List<Image> _tailParts = new List<Image>();
        private readonly List<RectTransform> _tailRects = new List<RectTransform>();

        public RectTransform Root => _root;
        public RectTransform Box => _box;
        public string VisibleText => _body != null ? _body.text : "";
        public string SpeakerText => _speaker != null ? _speaker.text : "";
        public bool MarkerVisible => _marker != null && _marker.gameObject.activeSelf;
        public bool TailVisible
        {
            get
            {
                for (int i = 0; i < _tailParts.Count; i++)
                {
                    if (_tailParts[i] != null && _tailParts[i].gameObject.activeSelf) return true;
                }

                return false;
            }
        }

        public static ShotCalloutView Create(RectTransform safeRoot, Font font)
        {
            var go = new GameObject(RootName, typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            var view = go.AddComponent<ShotCalloutView>();
            view._font = font;
            view.Build();
            view.Hide();
            return view;
        }

        private void Build()
        {
            _root = (RectTransform)transform;
            BattleLayerStack.StretchFull(_root);

            for (int i = 0; i < 3; i++)
            {
                var part = MakeImage(_root, "Tail" + i, new Color(1f, 1f, 1f, 0f));
                _tailParts.Add(part);
                _tailRects.Add((RectTransform)part.transform);
            }

            var boxGo = new GameObject("Box", typeof(RectTransform));
            boxGo.transform.SetParent(_root, false);
            _box = (RectTransform)boxGo.transform;
            _box.anchorMin = _box.anchorMax = new Vector2(0.5f, 0.5f);
            _box.pivot = new Vector2(0.5f, 0.5f);
            _boxImage = boxGo.AddComponent<Image>();
            _boxImage.raycastTarget = false;

            _speaker = MakeLabel(_box, "Speaker", 28, FontStyle.Bold, TextAnchor.LowerLeft);
            _body = MakeLabel(_box, "Body", 36, FontStyle.Normal, TextAnchor.UpperLeft);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Overflow;
            _marker = MakeLabel(_box, "Marker", 28, FontStyle.Normal, TextAnchor.LowerRight);
            _marker.text = "▼";
        }

        private Text MakeLabel(RectTransform parent, string name, int fontSize, FontStyle style, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.resizeTextForBestFit = false;
            t.fontStyle = style;
            t.alignment = align;
            t.raycastTarget = false;
            t.color = Color.black;
            return t;
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>Show one callout (replacing the last) at the authored anchor, clamped into the safe area.</summary>
        public void Show(StoryboardCallout callout, string visibleText, bool showMarker, IReadOnlyList<ExportLayer> layers, string speakerName)
        {
            if (callout == null)
            {
                Hide();
                return;
            }

            _root.gameObject.SetActive(true);
            var safeRef = PhoneLayout.CurrentSafeRefSize();
            var safePx = Screen.safeArea;
            var wantTail = callout.kind != StoryboardCalloutKind.Caption && !string.IsNullOrEmpty(callout.tailLayerId);
            Vector2? tailAnchor = null;
            if (wantTail) tailAnchor = FindLayerAnchor(layers, callout.tailLayerId);
            wantTail = wantTail && tailAnchor.HasValue;

            var box = PhoneLayout.Callout.Place(
                safeRef,
                new Vector2(callout.anchorX, callout.anchorY),
                visibleText ?? "",
                !string.IsNullOrEmpty(speakerName),
                showMarker,
                wantTail,
                tailAnchor,
                Screen.width,
                Screen.height,
                safePx);

            ApplyBox(box, callout.kind, visibleText ?? "", speakerName ?? "", showMarker);
        }

        private void ApplyBox(PhoneLayout.CalloutBox box, StoryboardCalloutKind kind, string visibleText, string speakerName, bool showMarker)
        {
            var fill = FillColor(kind);
            var ink = kind == StoryboardCalloutKind.Caption ? Color.white : new Color(0.08f, 0.08f, 0.1f, 1f);
            _boxImage.color = fill;
            _box.sizeDelta = new Vector2(box.Rect.width, box.Rect.height);
            _box.anchoredPosition = PhoneLayout.Callout.SafeCenterToAnchored(box.Rect, box.SafeRef);

            float padX = PhoneLayout.Callout.PadX;
            float padY = PhoneLayout.Callout.PadY;
            float speakerH = string.IsNullOrEmpty(speakerName) ? 0f : PhoneLayout.Callout.SpeakerHeight;
            PlaceLabel(_speaker, padX, box.Rect.height - padY - speakerH, box.Rect.width - 2f * padX, speakerH);
            _speaker.text = speakerName ?? "";
            _speaker.gameObject.SetActive(!string.IsNullOrEmpty(speakerName));
            _speaker.color = ink;

            var bodyTop = box.Rect.height - padY - speakerH;
            var bodyH = Mathf.Max(PhoneLayout.Callout.MinFontSize, bodyTop - padY - (showMarker ? PhoneLayout.Callout.MarkerSize * 0.4f : 0f));
            PlaceLabel(_body, padX, padY + (showMarker ? PhoneLayout.Callout.MarkerSize * 0.35f : 0f), box.Rect.width - 2f * padX, bodyH);
            _body.fontSize = Mathf.RoundToInt(box.FontSize);
            _body.color = ink;
            _body.text = visibleText ?? "";

            PlaceLabel(_marker, box.Rect.width - padX - PhoneLayout.Callout.MarkerSize, padY * 0.3f, PhoneLayout.Callout.MarkerSize, PhoneLayout.Callout.MarkerSize);
            _marker.color = ink;
            _marker.gameObject.SetActive(showMarker);

            DrawTail(box, kind, fill);
        }

        private static void PlaceLabel(Text label, float x, float y, float w, float h)
        {
            var rt = (RectTransform)label.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private void DrawTail(PhoneLayout.CalloutBox box, StoryboardCalloutKind kind, Color fill)
        {
            for (int i = 0; i < _tailParts.Count; i++)
            {
                _tailParts[i].gameObject.SetActive(false);
            }

            if (!box.HasTail || kind == StoryboardCalloutKind.Caption) return;

            var from = box.TailFrom;
            var to = box.TailTo;
            var delta = to - from;
            if (delta.sqrMagnitude < 4f) return;

            if (kind == StoryboardCalloutKind.Thought)
            {
                for (int i = 0; i < 3; i++)
                {
                    float u = 0.25f + i * 0.25f;
                    var p = Vector2.Lerp(from, to, u);
                    var size = Mathf.Lerp(18f, 8f, i / 2f);
                    PlaceTailPart(_tailRects[i], _tailParts[i], p, new Vector2(size, size), 0f, fill, box.SafeRef);
                }
            }
            else
            {
                var len = delta.magnitude;
                var angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                var mid = (from + to) * 0.5f;
                PlaceTailPart(_tailRects[0], _tailParts[0], mid, new Vector2(len, 16f), angle, fill, box.SafeRef);
            }
        }

        private static void PlaceTailPart(RectTransform rt, Image img, Vector2 safePoint, Vector2 size, float angle, Color fill, Vector2 safeRef)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.localEulerAngles = new Vector3(0f, 0f, angle);
            rt.anchoredPosition = safePoint - safeRef * 0.5f;
            img.color = fill;
            img.gameObject.SetActive(true);
        }

        private static Color FillColor(StoryboardCalloutKind kind)
        {
            switch (kind)
            {
                case StoryboardCalloutKind.Caption:
                    return new Color(0.06f, 0.07f, 0.12f, 0.92f);
                case StoryboardCalloutKind.Thought:
                    return new Color(0.92f, 0.94f, 1f, 0.96f);
                default:
                    return new Color(1f, 0.97f, 0.9f, 0.98f);
            }
        }

        private static Vector2? FindLayerAnchor(IReadOnlyList<ExportLayer> layers, string layerId)
        {
            if (layers == null || string.IsNullOrEmpty(layerId)) return null;
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                if (layer != null && layer.id == layerId) return new Vector2(layer.x, layer.y);
            }

            return null;
        }
    }
}
