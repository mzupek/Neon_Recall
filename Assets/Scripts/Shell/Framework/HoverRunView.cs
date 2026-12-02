using System.Collections.Generic;
using AdventureLens.Core.Life;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Runtime 3/4-view World 1 hover track (placeholder primitives) plus the touch overlay
    /// (Left, Right, Jump, Duck) and heart pips inside the phone safe area.
    /// </summary>
    public sealed class HoverRunView : MonoBehaviour
    {
        private const float LaneWidth = 2.2f;
        private const float TileLength = 12f;
        private const int TileCount = 8;

        private HoverRunModule _run;
        private Transform _track;
        private Transform _rider;
        private Camera _cam;
        private RenderTexture _rt;
        private RawImage _viewport;
        private readonly List<Transform> _tiles = new List<Transform>();
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Image> _hearts = new List<Image>();
        private RectTransform _overlay;
        private RectTransform _heartRow;
        private float _blink;

        public Button LeftButton { get; private set; }
        public Button RightButton { get; private set; }
        public Button JumpButton { get; private set; }
        public Button DuckButton { get; private set; }
        public IReadOnlyList<Image> HeartPips => _hearts;
        public RawImage Viewport => _viewport;

        public static HoverRunView Create(RectTransform safeRoot, Font font, System.Action<HoverSteer> onSteer)
        {
            var go = new GameObject("HoverRunView");
            var view = go.AddComponent<HoverRunView>();
            view.Build(safeRoot, font, onSteer);
            return view;
        }

        public void Bind(HoverRunModule run)
        {
            _run = run;
            RebuildEvents();
            RefreshHearts();
            SyncRider(true);
        }

        public void Tick(float dt)
        {
            if (_run == null || !_run.IsRunning) return;
            SyncRider(false);
            ScrollTiles();
            PlaceEvents();
            BlinkRider(dt);
            RefreshHearts();
        }

        public void SetOverlayActive(bool active)
        {
            if (_overlay != null) _overlay.gameObject.SetActive(active);
            if (_viewport != null) _viewport.gameObject.SetActive(active);
            if (_heartRow != null) _heartRow.gameObject.SetActive(active);
            if (_cam != null) _cam.enabled = active && _rt != null && _rt.IsCreated();
        }

        public void Release()
        {
            _run = null;
            SetOverlayActive(false);
        }

        private void OnDestroy()
        {
            if (_rt != null)
            {
                if (_viewport != null) _viewport.texture = null;
                _rt.Release();
                Destroy(_rt);
            }
        }

        private void Build(RectTransform safeRoot, Font font, System.Action<HoverSteer> onSteer)
        {
            BuildTrackWorld();
            BuildViewport(safeRoot);
            BuildOverlay(safeRoot, font, onSteer);
            BuildHearts(safeRoot);
            SetOverlayActive(false);
        }

        private void BuildTrackWorld()
        {
            var root = new GameObject("HoverTrackWorld").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(80f, 0f, 0f);
            _track = root;

            var camGo = new GameObject("HoverTrackCamera");
            camGo.transform.SetParent(root, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.05f, 0.08f, 0.14f);
            _cam.orthographic = false;
            _cam.fieldOfView = 38f;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 80f;
            _cam.depth = -10;
            _cam.enabled = false;
            // 3/4 view: slightly above and behind the rider, looking down the track.
            camGo.transform.localPosition = new Vector3(0f, 6.2f, -8.5f);
            camGo.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);

            // Batchmode -nographics has no GPU. Creating or enabling a target camera logs
            // "RenderTexture.Create failed" every frame and breaks PlayMode LogAssert.
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                _rt = new RenderTexture(960, 540, 16);
                if (_rt.Create()) _cam.targetTexture = _rt;
                else
                {
                    Destroy(_rt);
                    _rt = null;
                }
            }

            var groundColor = new Color(0.12f, 0.16f, 0.22f);
            var laneColors = new[]
            {
                new Color(0.18f, 0.22f, 0.32f),
                new Color(0.22f, 0.28f, 0.38f),
                new Color(0.18f, 0.22f, 0.32f)
            };
            for (int t = 0; t < TileCount; t++)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tile.name = "GroundTile";
                tile.transform.SetParent(root, false);
                tile.transform.localScale = new Vector3(LaneWidth * 3.6f, 0.2f, TileLength);
                tile.transform.localPosition = new Vector3(0f, -0.1f, t * TileLength);
                tile.GetComponent<Collider>().enabled = false;
                tile.GetComponent<Renderer>().material.color = groundColor;
                _tiles.Add(tile.transform);
                for (int lane = 1; lane <= 3; lane++)
                {
                    var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    strip.name = "LaneStrip" + lane;
                    strip.transform.SetParent(tile.transform, false);
                    strip.transform.localScale = new Vector3(0.28f, 0.4f, 0.98f);
                    strip.transform.localPosition = new Vector3(LaneX(lane) / (LaneWidth * 3.6f), 0.7f, 0f);
                    strip.GetComponent<Collider>().enabled = false;
                    strip.GetComponent<Renderer>().material.color = laneColors[lane - 1];
                }
            }

            var riderGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            riderGo.name = "Rider";
            riderGo.transform.SetParent(root, false);
            riderGo.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            riderGo.GetComponent<Collider>().enabled = false;
            riderGo.GetComponent<Renderer>().material.color = new Color(0.2f, 0.95f, 1f);
            _rider = riderGo.transform;
        }

        private void BuildViewport(RectTransform safeRoot)
        {
            var go = new GameObject("HoverViewport", typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.03f, 0.28f);
            rt.anchorMax = new Vector2(0.97f, 0.82f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _viewport = go.AddComponent<RawImage>();
            _viewport.texture = _rt;
            _viewport.raycastTarget = false;
        }

        private void BuildOverlay(RectTransform safeRoot, Font font, System.Action<HoverSteer> onSteer)
        {
            var go = new GameObject("HoverOverlay", typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            _overlay = (RectTransform)go.transform;
            _overlay.anchorMin = Vector2.zero;
            _overlay.anchorMax = Vector2.one;
            _overlay.offsetMin = Vector2.zero;
            _overlay.offsetMax = Vector2.zero;

            LeftButton = MakeOverlayButton(_overlay, World1HoverConfig.OverlayLeft, "LEFT", PhoneLayout.World1.HoverLeft, new Color(0.15f, 0.55f, 0.9f, 0.45f), font, () => onSteer(HoverSteer.Left));
            RightButton = MakeOverlayButton(_overlay, World1HoverConfig.OverlayRight, "RIGHT", PhoneLayout.World1.HoverRight, new Color(0.15f, 0.55f, 0.9f, 0.45f), font, () => onSteer(HoverSteer.Right));
            JumpButton = MakeOverlayButton(_overlay, World1HoverConfig.OverlayJump, "JUMP", PhoneLayout.World1.HoverJump, new Color(0.2f, 0.85f, 0.45f, 0.45f), font, () => onSteer(HoverSteer.Jump));
            DuckButton = MakeOverlayButton(_overlay, World1HoverConfig.OverlayDuck, "DUCK", PhoneLayout.World1.HoverDuck, new Color(0.95f, 0.7f, 0.2f, 0.45f), font, () => onSteer(HoverSteer.Duck));
        }

        private void BuildHearts(RectTransform safeRoot)
        {
            var go = new GameObject("HoverHearts", typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            _heartRow = (RectTransform)go.transform;
            var r = PhoneLayout.World1.HoverHearts;
            _heartRow.anchorMin = new Vector2(r.X, r.Y);
            _heartRow.anchorMax = new Vector2(r.X + r.W, r.Y + r.H);
            _heartRow.offsetMin = Vector2.zero;
            _heartRow.offsetMax = Vector2.zero;

            for (int i = 0; i < 8; i++)
            {
                var pip = new GameObject("Heart" + (i + 1), typeof(RectTransform));
                pip.transform.SetParent(_heartRow, false);
                var rt = (RectTransform)pip.transform;
                rt.anchorMin = new Vector2(i / 8f, 0f);
                rt.anchorMax = new Vector2((i + 1) / 8f, 1f);
                rt.offsetMin = new Vector2(4f, 4f);
                rt.offsetMax = new Vector2(-4f, -4f);
                var img = pip.AddComponent<Image>();
                img.color = new Color(1f, 0.25f, 0.35f, 0.95f);
                img.raycastTarget = false;
                pip.SetActive(false);
                _hearts.Add(img);
            }
        }

        private static Button MakeOverlayButton(Transform parent, string name, string label, PhoneLayout.NormRect rect, Color color, Font font, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(rect.X, rect.Y);
            rt.anchorMax = new Vector2(rect.X + rect.W, rect.Y + rect.H);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            var tGo = new GameObject("Label", typeof(RectTransform));
            tGo.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tGo.transform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            var t = tGo.AddComponent<Text>();
            t.font = font;
            t.fontSize = 44;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 24;
            t.resizeTextMaxSize = 48;
            t.text = label;
            return b;
        }

        private void RebuildEvents()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }

            _spawned.Clear();
            if (_run == null) return;
            foreach (var e in _run.Events)
            {
                var go = GameObject.CreatePrimitive(e.Kind == HoverEventKind.Shard ? PrimitiveType.Sphere : PrimitiveType.Cube);
                go.name = e.Kind + "_" + e.Z;
                go.transform.SetParent(_track, false);
                go.GetComponent<Collider>().enabled = false;
                var rend = go.GetComponent<Renderer>();
                switch (e.Kind)
                {
                    case HoverEventKind.Shard:
                        go.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
                        rend.material.color = World1HoverConfig.Symbol(e.Symbol).Color;
                        break;
                    case HoverEventKind.LowObstacle:
                        go.transform.localScale = new Vector3(1.6f, 0.7f, 1.2f);
                        rend.material.color = new Color(0.9f, 0.35f, 0.15f);
                        break;
                    case HoverEventKind.HighObstacle:
                        go.transform.localScale = new Vector3(1.4f, 1.8f, 1.1f);
                        rend.material.color = new Color(0.85f, 0.2f, 0.55f);
                        break;
                    default:
                        go.transform.localScale = new Vector3(1.8f, 1.4f, 1.6f);
                        rend.material.color = new Color(0.45f, 0.45f, 0.5f);
                        break;
                }

                _spawned.Add(go);
            }

            PlaceEvents();
        }

        private void PlaceEvents()
        {
            if (_run == null) return;
            var events = _run.Events;
            for (int i = 0; i < events.Count && i < _spawned.Count; i++)
            {
                var e = events[i];
                var go = _spawned[i];
                if (go == null) continue;
                if (e.Consumed)
                {
                    go.SetActive(false);
                    continue;
                }

                go.SetActive(true);
                var y = e.Kind == HoverEventKind.LowObstacle ? 0.4f : e.Kind == HoverEventKind.HighObstacle ? 1.5f : 0.8f;
                go.transform.localPosition = new Vector3(LaneX(e.Lane), y, e.Z - _run.Distance);
            }
        }

        private void ScrollTiles()
        {
            var origin = _run != null ? _run.Distance : 0f;
            for (int i = 0; i < _tiles.Count; i++)
            {
                var z = Mathf.Floor(origin / TileLength) * TileLength + i * TileLength;
                _tiles[i].localPosition = new Vector3(0f, -0.1f, z - origin);
            }
        }

        private void SyncRider(bool immediate)
        {
            if (_rider == null || _run == null) return;
            var y = _run.Pose == HoverPose.Jump ? 1.8f : _run.Pose == HoverPose.Duck ? 0.35f : 0.9f;
            var scaleY = _run.Pose == HoverPose.Duck ? 0.45f : 0.9f;
            var target = new Vector3(LaneX(_run.Lane), y, 0f);
            _rider.localPosition = immediate ? target : Vector3.Lerp(_rider.localPosition, target, 14f * Time.unscaledDeltaTime);
            _rider.localScale = new Vector3(0.8f, scaleY, 0.8f);
        }

        private void BlinkRider(float dt)
        {
            if (_rider == null || _run == null) return;
            var rend = _rider.GetComponent<Renderer>();
            if (rend == null) return;
            if (_run.IsInvulnerable)
            {
                _blink += dt * 8f;
                var on = Mathf.PingPong(_blink, 1f) > 0.45f;
                rend.enabled = on;
            }
            else
            {
                rend.enabled = true;
                _blink = 0f;
            }
        }

        private void RefreshHearts()
        {
            IPlayerLife life = _run != null ? _run.Life : null;
            // GetHeart is indexed by current containers (Hearts), not the growth cap (MaxHearts).
            var max = life != null ? Mathf.Clamp(life.Hearts, 0, _hearts.Count) : 0;
            for (int i = 0; i < _hearts.Count; i++)
            {
                var img = _hearts[i];
                if (i >= max)
                {
                    img.gameObject.SetActive(false);
                    continue;
                }

                img.gameObject.SetActive(true);
                var state = life.GetHeart(i);
                if (state == HeartState.Full) img.color = new Color(1f, 0.25f, 0.35f, 0.95f);
                else if (state == HeartState.Half) img.color = new Color(1f, 0.55f, 0.25f, 0.7f);
                else img.color = new Color(0.25f, 0.2f, 0.25f, 0.55f);
            }
        }

        private static float LaneX(int lane) => (lane - 2) * LaneWidth;
    }
}
