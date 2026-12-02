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
        private const float TileLength = 12f;
        private const int TileCount = 8;
        /// <summary>Isolates the hover camera from the World 1 scene so environment meshes cannot leak into the viewport.</summary>
        public const int TrackLayer = 29;
        private const int HeartPipCapacity = 10;

        private HoverRunModule _run;
        private Transform _track;
        private Transform _rider;
        private Transform _laneMarker;
        private Light _light;
        private Camera _cam;
        private RenderTexture _rt;
        private RawImage _viewport;
        private Text _nextShard;
        private readonly List<Transform> _tiles = new List<Transform>();
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Image> _hearts = new List<Image>();
        private readonly List<Renderer> _riderRenderers = new List<Renderer>();
        private RectTransform _overlay;
        private RectTransform _heartRow;
        private float _blink;

        public Button LeftButton { get; private set; }
        public Button RightButton { get; private set; }
        public Button JumpButton { get; private set; }
        public Button DuckButton { get; private set; }
        public IReadOnlyList<Image> HeartPips => _hearts;
        public RawImage Viewport => _viewport;
        public Camera TrackCamera => _cam;
        public RenderTexture TrackTexture => _rt;
        public IReadOnlyList<GameObject> SpawnedEvents => _spawned;
        public Text NextShardLabel => _nextShard;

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
            RefreshNextShard();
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
            RefreshNextShard();
        }

        public void SetOverlayActive(bool active)
        {
            if (_overlay != null) _overlay.gameObject.SetActive(active);
            if (_viewport != null) _viewport.gameObject.SetActive(active);
            if (_heartRow != null) _heartRow.gameObject.SetActive(active);
            if (_nextShard != null) _nextShard.gameObject.SetActive(active);
            if (_cam != null) _cam.enabled = active && _rt != null && _rt.IsCreated();
            if (_light != null) _light.enabled = active;
        }

        public void Release()
        {
            _run = null;
            SetOverlayActive(false);
        }

        /// <summary>Force the track camera to draw into its RenderTexture (editor capture / mid-run preview).</summary>
        public void RenderTrack()
        {
            if (_cam == null || _rt == null || !_rt.IsCreated()) return;
            _cam.targetTexture = _rt;
            _cam.Render();
        }

        /// <summary>CPU copy of the track view, or null when there is no GPU.</summary>
        public Texture2D CopyTrackPixels()
        {
            if (_cam == null || _rt == null || !_rt.IsCreated()) return null;
            RenderTrack();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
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
            BuildNextShard(safeRoot, font);
            SetOverlayActive(false);
        }

        private void BuildTrackWorld()
        {
            var root = new GameObject("HoverTrackWorld").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(80f, 0f, 0f);
            _track = root;
            SetLayer(root.gameObject, TrackLayer);

            var camGo = new GameObject("HoverTrackCamera");
            camGo.transform.SetParent(root, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.03f, 0.05f, 0.1f);
            _cam.orthographic = false;
            _cam.fieldOfView = 44f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 90f;
            _cam.depth = -10;
            _cam.cullingMask = 1 << TrackLayer;
            _cam.enabled = false;
            // 3/4 view: all 3 lanes visible, rider in the lower third, approach down the center.
            var camPos = new Vector3(0f, 5.1f, -7.6f);
            var lookAt = new Vector3(0f, 0.5f, 9f);
            camGo.transform.localPosition = camPos;
            camGo.transform.localRotation = Quaternion.LookRotation(lookAt - camPos, Vector3.up);
            SetLayer(camGo, TrackLayer);

            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                _rt = new RenderTexture(1280, 720, 16);
                if (_rt.Create()) _cam.targetTexture = _rt;
                else
                {
                    Destroy(_rt);
                    _rt = null;
                }
            }

            var lightGo = new GameObject("HoverTrackLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(-2.4f, 8f, -3f);
            lightGo.transform.localRotation = Quaternion.Euler(50f, 25f, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.color = new Color(0.95f, 0.97f, 1f);
            _light.intensity = 1.15f;
            _light.cullingMask = 1 << TrackLayer;
            _light.shadows = LightShadows.None;
            SetLayer(lightGo, TrackLayer);

            var laneW = World1HoverConfig.LaneWidth;
            for (int t = 0; t < TileCount; t++)
            {
                var tile = new GameObject("GroundTile").transform;
                tile.SetParent(root, false);
                tile.localPosition = new Vector3(0f, 0f, t * TileLength);
                SetLayer(tile.gameObject, TrackLayer);
                _tiles.Add(tile);

                // Unscaled parent so lane dividers stay thin (they used to inherit the ground's 7.9 x scale
                // and fill the road, looking like one giant white trapezoid once colors failed).
                MakePrim(PrimitiveType.Cube, "Ground", tile, new Vector3(0f, -0.1f, 0f),
                    new Vector3(laneW * 3.6f, 0.2f, TileLength), World1HoverConfig.GroundColor);

                float[] dividerXs = { -laneW * 1.5f, -laneW * 0.5f, laneW * 0.5f, laneW * 1.5f };
                for (int d = 0; d < dividerXs.Length; d++)
                {
                    MakePrim(PrimitiveType.Cube, "LaneDivider" + d, tile, new Vector3(dividerXs[d], 0.04f, 0f),
                        new Vector3(0.1f, 0.12f, TileLength), World1HoverConfig.DividerColor, emissive: true);
                }
            }

            var riderRoot = new GameObject("Rider").transform;
            riderRoot.SetParent(root, false);
            riderRoot.localPosition = new Vector3(0f, 0.9f, 0f);
            SetLayer(riderRoot.gameObject, TrackLayer);
            _rider = riderRoot;
            // A larger outline capsule would hide the body (opaque, same origin). Bright body +
            // board + head is the readable silhouette, with a thin dark ring only under the board.
            MakePrim(PrimitiveType.Cylinder, "OutlineRing", riderRoot, new Vector3(0f, -0.82f, 0f),
                new Vector3(1.15f, 0.05f, 1.15f), World1HoverConfig.RiderOutlineColor);
            MakePrim(PrimitiveType.Capsule, "Body", riderRoot, new Vector3(0f, 0.15f, 0f), new Vector3(0.85f, 0.85f, 0.85f),
                World1HoverConfig.RiderColor, emissive: true);
            MakePrim(PrimitiveType.Sphere, "Head", riderRoot, new Vector3(0f, 0.95f, 0.05f), new Vector3(0.55f, 0.55f, 0.55f),
                Color.white, emissive: true);
            MakePrim(PrimitiveType.Cube, "Board", riderRoot, new Vector3(0f, -0.75f, 0.08f), new Vector3(1.05f, 0.14f, 1.5f),
                World1HoverConfig.BoardColor, emissive: true);
            _riderRenderers.Clear();
            _rider.GetComponentsInChildren(true, _riderRenderers);

            _laneMarker = MakePrim(PrimitiveType.Cylinder, "LaneMarker", root, new Vector3(0f, 0.03f, 0.15f),
                new Vector3(1.6f, 0.04f, 1.6f), World1HoverConfig.LaneMarkerColor, emissive: true).transform;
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

            for (int i = 0; i < HeartPipCapacity; i++)
            {
                var pip = new GameObject("Heart" + (i + 1), typeof(RectTransform));
                pip.transform.SetParent(_heartRow, false);
                var rt = (RectTransform)pip.transform;
                rt.anchorMin = new Vector2(i / (float)HeartPipCapacity, 0f);
                rt.anchorMax = new Vector2((i + 1) / (float)HeartPipCapacity, 1f);
                rt.offsetMin = new Vector2(4f, 4f);
                rt.offsetMax = new Vector2(-4f, -4f);
                var img = pip.AddComponent<Image>();
                img.color = new Color(1f, 0.25f, 0.35f, 0.95f);
                img.raycastTarget = false;
                pip.SetActive(false);
                _hearts.Add(img);
            }
        }

        private void BuildNextShard(RectTransform safeRoot, Font font)
        {
            var go = new GameObject("HoverNextShard", typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.62f, 0.83f);
            rt.anchorMax = new Vector2(0.97f, 0.91f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _nextShard = go.AddComponent<Text>();
            _nextShard.font = font;
            _nextShard.fontSize = 36;
            _nextShard.alignment = TextAnchor.MiddleRight;
            _nextShard.color = World1HoverConfig.ShardColor;
            _nextShard.raycastTarget = false;
            _nextShard.resizeTextForBestFit = true;
            _nextShard.resizeTextMinSize = 22;
            _nextShard.resizeTextMaxSize = 40;
            _nextShard.text = "";
            go.SetActive(false);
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
                var isShard = e.Kind == HoverEventKind.Shard;
                var go = MakePrim(
                    isShard ? PrimitiveType.Sphere : PrimitiveType.Cube,
                    e.Kind + "_" + e.Z,
                    _track,
                    Vector3.zero,
                    Vector3.one,
                    ColorFor(e),
                    emissive: true);
                switch (e.Kind)
                {
                    case HoverEventKind.Shard:
                        go.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
                        AttachShardLetter(go.transform, World1HoverConfig.Symbol(e.Symbol).Label);
                        break;
                    case HoverEventKind.LowObstacle:
                        go.transform.localScale = new Vector3(1.5f, 0.7f, 1.2f);
                        break;
                    case HoverEventKind.HighObstacle:
                        go.transform.localScale = new Vector3(1.4f, 1.9f, 1.1f);
                        break;
                    default:
                        go.transform.localScale = new Vector3(1.8f, 1.4f, 1.6f);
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
                var y = e.Kind == HoverEventKind.LowObstacle ? 0.4f
                    : e.Kind == HoverEventKind.HighObstacle ? 1.55f
                    : e.Kind == HoverEventKind.LaneBlock ? 0.8f
                    : 0.85f;
                go.transform.localPosition = new Vector3(World1HoverConfig.LaneWorldX(e.Lane), y, e.Z - _run.Distance);
                var letter = go.transform.Find("Letter");
                if (letter != null && _cam != null)
                {
                    letter.rotation = Quaternion.LookRotation(letter.position - _cam.transform.position, Vector3.up);
                }
            }
        }

        private void ScrollTiles()
        {
            var origin = _run != null ? _run.Distance : 0f;
            for (int i = 0; i < _tiles.Count; i++)
            {
                var z = Mathf.Floor(origin / TileLength) * TileLength + i * TileLength;
                _tiles[i].localPosition = new Vector3(0f, 0f, z - origin);
            }
        }

        private void SyncRider(bool immediate)
        {
            if (_rider == null || _run == null) return;
            var y = _run.Pose == HoverPose.Jump ? 1.8f : _run.Pose == HoverPose.Duck ? 0.4f : 0.9f;
            var scaleY = _run.Pose == HoverPose.Duck ? 0.5f : 1f;
            var target = new Vector3(World1HoverConfig.LaneWorldX(_run.Lane), y, 0f);
            _rider.localPosition = immediate ? target : Vector3.Lerp(_rider.localPosition, target, 14f * Time.unscaledDeltaTime);
            _rider.localScale = new Vector3(1f, scaleY, 1f);
            if (_laneMarker != null)
            {
                var mx = immediate ? target.x : _rider.localPosition.x;
                _laneMarker.localPosition = new Vector3(mx, 0.03f, 0.15f);
            }
        }

        private void BlinkRider(float dt)
        {
            if (_run == null) return;
            var on = true;
            if (_run.IsInvulnerable)
            {
                _blink += dt * 8f;
                on = Mathf.PingPong(_blink, 1f) > 0.45f;
            }
            else
            {
                _blink = 0f;
            }

            for (int i = 0; i < _riderRenderers.Count; i++)
            {
                if (_riderRenderers[i] != null) _riderRenderers[i].enabled = on;
            }
        }

        private void RefreshHearts()
        {
            IPlayerLife life = _run != null ? _run.Life : null;
            // Show the cap (empty containers) so the bar does not shrink when a heart is lost.
            // GetHeart is only valid for current containers (Hearts), not the cap (MaxHearts).
            var slots = 0;
            var filled = 0;
            if (life != null)
            {
                slots = Mathf.Clamp(life.MaxHearts, 0, _hearts.Count);
                filled = Mathf.Clamp(life.Hearts, 0, slots);
            }

            for (int i = 0; i < _hearts.Count; i++)
            {
                var img = _hearts[i];
                if (i >= slots)
                {
                    img.gameObject.SetActive(false);
                    continue;
                }

                img.gameObject.SetActive(true);
                if (i < filled)
                {
                    var state = life.GetHeart(i);
                    if (state == HeartState.Full) img.color = new Color(1f, 0.25f, 0.35f, 0.95f);
                    else if (state == HeartState.Half) img.color = new Color(1f, 0.55f, 0.25f, 0.7f);
                    else img.color = new Color(0.25f, 0.2f, 0.25f, 0.55f);
                }
                else
                {
                    // Unearned container (above starting hearts, up to the max cap).
                    img.color = new Color(0.18f, 0.16f, 0.2f, 0.4f);
                }
            }
        }

        private void RefreshNextShard()
        {
            if (_nextShard == null) return;
            if (_run == null || !_run.IsRunning)
            {
                _nextShard.gameObject.SetActive(false);
                return;
            }

            _nextShard.gameObject.SetActive(true);
            if (_run.Passed >= _run.Checkpoints)
            {
                _nextShard.text = "NEXT  —";
                _nextShard.color = Color.white;
                return;
            }

            var sym = World1HoverConfig.Symbol(_run.Required[_run.Passed]);
            _nextShard.text = "NEXT  " + sym.Label;
            _nextShard.color = sym.Color;
        }

        private static Color ColorFor(HoverTrackEvent e)
        {
            switch (e.Kind)
            {
                case HoverEventKind.Shard: return World1HoverConfig.Symbol(e.Symbol).Color;
                case HoverEventKind.LowObstacle: return World1HoverConfig.LowObstacleColor;
                case HoverEventKind.HighObstacle: return World1HoverConfig.HighObstacleColor;
                default: return World1HoverConfig.LaneBlockColor;
            }
        }

        private static GameObject MakePrim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Color color, bool emissive = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = Quaternion.identity;
            var col = go.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = HoverRunMaterials.Make(color, emissive);
            SetLayer(go, TrackLayer);
            return go;
        }

        private static void AttachShardLetter(Transform parent, string letter)
        {
            var go = new GameObject("Letter", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * 0.018f;
            SetLayer(go, TrackLayer);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = false;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(80f, 80f);
            var label = go.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 64;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.fontStyle = FontStyle.Bold;
            label.text = letter ?? "?";
        }

        private static void SetLayer(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i).gameObject, layer);
        }
    }
}
