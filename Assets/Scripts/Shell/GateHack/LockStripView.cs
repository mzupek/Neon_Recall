using UnityEngine;
using UnityEngine.UI;
using NeonRecall.IndieForge;

namespace NeonRecall.Shell.GateHack
{
    /// <summary>
    /// Builds the 3 lock indicators + lock progress from the Forge export.
    /// Strip advances only on a won round.
    /// </summary>
    public class LockStripView : MonoBehaviour
    {
        private ForgeExportLoader _loader;
        private Image[] _locks = new Image[3];
        private Image _fault;
        private string _indicatorId;
        private string _progressId;
        private CanvasGroup _group;

        public static LockStripView Create(Transform parent, ForgeExportLoader loader)
        {
            var go = new GameObject("LockStripView");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<LockStripView>();
            view._loader = loader;
            view.Build();
            return view;
        }

        public void SetVisible(bool visible)
        {
            if (_group == null) return;
            _group.alpha = visible ? 1f : 0f;
            _group.blocksRaycasts = false;
        }

        private void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            var rt = gameObject.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, -70);
            rt.sizeDelta = new Vector2(420, 90);

            var housing = _loader.FindAssetByNameContains("Lock Strip Housing");
            if (housing != null)
            {
                var h = CreateImage("Housing", transform, _loader.LoadAssetImage(housing.id));
                Stretch(h.rectTransform);
                h.raycastTarget = false;
            }

            var indicator = _loader.FindAssetByNameContains("Lock Indicator");
            var progress = _loader.FindAssetByNameContains("Lock Progress");
            if (indicator == null || progress == null)
            {
                throw new System.Exception("Lock Indicator / Lock Progress missing from export");
            }
            _indicatorId = indicator.id;
            _progressId = progress.id;

            // Only housing + 3 lock indicators (no Lock Progress row — it read as a duplicate strip).
            for (int i = 0; i < 3; i++)
            {
                var img = CreateImage($"Lock_{i}", transform, _loader.LoadAssetStateTexture(_indicatorId, "Locked"));
                var irt = img.rectTransform;
                irt.anchorMin = new Vector2(0.5f, 0.5f);
                irt.anchorMax = new Vector2(0.5f, 0.5f);
                irt.sizeDelta = new Vector2(64, 64);
                irt.anchoredPosition = new Vector2((i - 1) * 78f, 0f);
                _locks[i] = img;
            }

            var fault = _loader.FindAssetByNameContains("Power Fault Warning");
            if (fault != null)
            {
                _fault = CreateImage("PowerFault", transform, _loader.LoadAssetImage(fault.id));
                var frt = _fault.rectTransform;
                frt.anchorMin = new Vector2(0.5f, 0.5f);
                frt.anchorMax = new Vector2(0.5f, 0.5f);
                frt.sizeDelta = new Vector2(56, 56);
                frt.anchoredPosition = new Vector2(190, 0);
                _fault.enabled = false;
            }

            SetOpened(0);
            SetVisible(false);
        }

        public void SetOpened(int opened)
        {
            opened = Mathf.Clamp(opened, 0, 3);
            for (int i = 0; i < 3; i++)
            {
                string state = i < opened ? "Unlocked" : "Locked";
                _locks[i].sprite = SpriteFromTexture(_loader.LoadAssetStateTexture(_indicatorId, state));
            }
            // Progress asset kept in export for Forge completeness but not shown (duplicate-strip look).
            _ = _progressId;
        }

        public void SetUnlocking(int index)
        {
            if (index < 0 || index >= _locks.Length) return;
            _locks[index].sprite = SpriteFromTexture(_loader.LoadAssetStateTexture(_indicatorId, "Unlocking"));
        }

        public void ShowFault(bool show)
        {
            if (_fault != null) _fault.enabled = show;
        }

        private static Image CreateImage(string name, Transform parent, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.sprite = SpriteFromTexture(tex);
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static Sprite SpriteFromTexture(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
