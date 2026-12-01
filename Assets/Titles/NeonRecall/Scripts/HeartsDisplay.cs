using System.Collections.Generic;
using AdventureLens.Core.Life;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.Title
{
    /// <summary>A row of hearts for the hero's life. Live (bound to a PlayerLife) or a fixed snapshot (Results).</summary>
    public sealed class HeartsDisplay : MonoBehaviour
    {
        private readonly List<Image> _images = new List<Image>();
        private readonly List<HeartState> _shown = new List<HeartState>();
        private IPlayerLife _life;
        private float _size = 36f;
        private float _spacing = 6f;
        private RectTransform _rt;

        /// <summary>What each heart currently shows (for tests and logs).</summary>
        public IReadOnlyList<HeartState> Shown => _shown;

        public static HeartsDisplay Create(Transform parent, float heartSize = 36f, float spacing = 6f)
        {
            var go = new GameObject("Hearts", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<HeartsDisplay>();
            view._size = heartSize;
            view._spacing = spacing;
            view._rt = (RectTransform)go.transform;
            view._rt.anchorMin = new Vector2(0f, 0.5f);
            view._rt.anchorMax = new Vector2(0f, 0.5f);
            view._rt.pivot = new Vector2(0f, 0.5f);
            view._rt.anchoredPosition = Vector2.zero;
            view._rt.sizeDelta = new Vector2(heartSize, heartSize);
            return view;
        }

        /// <summary>Copy another element's anchors and position, centred on it (used on Results).</summary>
        public void PlaceLike(RectTransform other)
        {
            if (other == null || _rt == null)
            {
                return;
            }

            _rt.anchorMin = other.anchorMin;
            _rt.anchorMax = other.anchorMax;
            _rt.pivot = new Vector2(0.5f, 0.5f);
            _rt.anchoredPosition = other.anchoredPosition;
            _rt.localRotation = other.localRotation;
            Layout();
        }

        public void Bind(IPlayerLife life)
        {
            Unbind();
            _life = life;
            if (_life != null)
            {
                _life.Changed += OnChanged;
                Render(_life.Hearts, _life.GetHeart);
            }
        }

        public void ShowSnapshot(LifeSnapshot snapshot)
        {
            Unbind();
            Render(snapshot.Hearts, snapshot.GetHeart);
        }

        private void OnChanged(IPlayerLife life) => Render(life.Hearts, life.GetHeart);

        private void Render(int count, System.Func<int, HeartState> stateAt)
        {
            while (_images.Count < count)
            {
                var go = new GameObject("Heart_" + (_images.Count + 1), typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = true;
                _images.Add(img);
            }

            _shown.Clear();
            for (var i = 0; i < _images.Count; i++)
            {
                var active = i < count;
                _images[i].gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }

                var state = stateAt(i);
                _shown.Add(state);
                _images[i].sprite = HeartSprites.For(state);
            }

            Layout();
        }

        private void Layout()
        {
            var count = _shown.Count;
            var width = count > 0 ? count * _size + (count - 1) * _spacing : _size;
            if (_rt != null)
            {
                _rt.sizeDelta = new Vector2(width, _size);
            }

            for (var i = 0; i < _images.Count; i++)
            {
                var rt = (RectTransform)_images[i].transform;
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(_size, _size);
                rt.anchoredPosition = new Vector2(i * (_size + _spacing), 0f);
            }
        }

        private void Unbind()
        {
            if (_life != null)
            {
                _life.Changed -= OnChanged;
                _life = null;
            }
        }

        private void OnDestroy() => Unbind();
    }
}
