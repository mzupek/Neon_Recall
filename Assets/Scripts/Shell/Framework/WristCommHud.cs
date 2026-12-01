using System;
using System.Collections.Generic;
using AdventureLens.Core.Comm;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// SW9: the Wrist Comm face inside the shared battle HUD (same canvas, same fade). Pads (unlocked /
    /// locked, locked shard colours) and powers with charges. Hearts stay in the HUD's hero box: no
    /// second gadget, no second HP pool. Only built when the themeSlot wrist_comm_hud and
    /// settings.commBoard exist; today's export has neither, so it stays absent.
    /// </summary>
    public sealed class WristCommHud : MonoBehaviour
    {
        private static readonly Color LockedPad = new Color(0.18f, 0.2f, 0.24f, 0.85f);
        private static readonly Color DefaultPad = new Color(0.18f, 0.77f, 0.71f, 1f);

        private CommState _comm;
        private RectTransform _padRow;
        private Text _powers;
        private readonly List<Image> _pips = new List<Image>();

        public WristCommModel Model { get; private set; }

        /// <summary>Attach the face to the HUD, or return null when the content has no Wrist Comm.</summary>
        public static WristCommHud Attach(ShellHud hud, CommState comm)
        {
            if (hud == null || comm == null) return null;
            var model = WristCommModel.Build(comm);
            if (!model.Visible)
            {
                Debug.Log($"[WristCommHud] Not shown: themeSlot {(model.Slot == null ? "wrist_comm_hud missing" : "ok")}, commBoard {(comm.HasBoardData ? "ok" : "missing")} in the Forge export.");
                return null;
            }

            var existing = hud.GetComponentInChildren<WristCommHud>(true);
            if (existing != null)
            {
                existing.Bind(comm);
                return existing;
            }

            var go = new GameObject("WristCommHud", typeof(RectTransform));
            go.transform.SetParent(hud.transform, false);
            var face = go.AddComponent<WristCommHud>();
            face.Build();
            face.Bind(comm);
            Debug.Log($"[WristCommHud] Bound to theme slot \"{model.Slot.name}\" ({model.Slot.key}) ref={model.Slot.reference ?? "-"}");
            return face;
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            // Bottom-right: the hearts box owns bottom-left.
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 24f);
            rt.sizeDelta = new Vector2(360f, 96f);
            var bg = gameObject.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.1f, 0.75f);
            bg.raycastTarget = false;

            var row = new GameObject("Pads", typeof(RectTransform));
            row.transform.SetParent(transform, false);
            _padRow = (RectTransform)row.transform;
            _padRow.anchorMin = new Vector2(0f, 0.45f);
            _padRow.anchorMax = new Vector2(1f, 1f);
            _padRow.offsetMin = new Vector2(12f, 0f);
            _padRow.offsetMax = new Vector2(-12f, -8f);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;

            var txt = new GameObject("Powers", typeof(RectTransform));
            txt.transform.SetParent(transform, false);
            var trt = (RectTransform)txt.transform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0.45f);
            trt.offsetMin = new Vector2(12f, 6f);
            trt.offsetMax = new Vector2(-12f, 0f);
            _powers = txt.AddComponent<Text>();
            _powers.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _powers.fontSize = 22;
            _powers.color = Color.white;
            _powers.alignment = TextAnchor.MiddleLeft;
            _powers.raycastTarget = false;
        }

        private void Bind(CommState comm)
        {
            Unhook();
            _comm = comm;
            _comm.PadUnlocked += OnPad;
            _comm.PowerChargesChanged += OnPower;
            _comm.SetLocked += OnLocked;
            Refresh();
        }

        private void OnPad(int _) => Refresh();
        private void OnPower(string a, int b) => Refresh();
        private void OnLocked(LockInReport _) => Refresh();

        public void Refresh()
        {
            if (_comm == null) return;
            Model = WristCommModel.Build(_comm);
            while (_pips.Count < Model.Pads.Count)
            {
                var pip = new GameObject("Pad" + (_pips.Count + 1), typeof(RectTransform));
                pip.transform.SetParent(_padRow, false);
                var le = pip.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 34f;
                var img = pip.AddComponent<Image>();
                img.raycastTarget = false;
                _pips.Add(img);
            }

            for (int i = 0; i < _pips.Count; i++)
            {
                var active = i < Model.Pads.Count;
                _pips[i].gameObject.SetActive(active);
                if (!active) continue;
                var p = Model.Pads[i];
                _pips[i].color = !p.Unlocked ? LockedPad : ParseColor(p.Color, DefaultPad);
            }

            var parts = new List<string>();
            foreach (var pw in Model.Powers)
            {
                if (pw.Available) parts.Add($"{(pw.Name ?? pw.Id).ToUpperInvariant()} {pw.Charges}/{pw.Cap}");
            }

            _powers.text = string.Join("   ", parts);
        }

        private static Color ParseColor(string hex, Color fallback) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        private void Unhook()
        {
            if (_comm == null) return;
            _comm.PadUnlocked -= OnPad;
            _comm.PowerChargesChanged -= OnPower;
            _comm.SetLocked -= OnLocked;
            _comm = null;
        }

        private void OnDestroy() => Unhook();
    }
}
