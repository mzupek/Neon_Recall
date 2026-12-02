using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NeonRecall.IndieForge;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Draws Adventure_WorldMap from <see cref="WorldMapService.Current"/>: the Forge backdrop (placeholder grid
    /// when missing), paths, one pip per node (locked: grey, visible, not tappable; open: cyan; cleared: green),
    /// and a hero marker. Tapping an open or cleared node walks the hero there, then enters the node.
    /// Touch first (UI buttons through the legacy StandaloneInputModule); keys only in the editor or a dev build.
    /// Attached automatically when the scene loads, like World1Director.
    /// </summary>
    public sealed class WorldMapDirector : MonoBehaviour
    {
        public const string NodeButtonPrefix = "MapNode_";
        public const string ReplayIntroButtonName = "ReplayIntroButton";
        public const string TitleButtonName = "MapTitleButton";
        public const string HeroName = "HeroMarker";

        private const float PipSize = 150f;
        private const float HeroWalkSec = 0.45f;

        private static readonly Color LockedColor = new Color(0.36f, 0.38f, 0.45f, 1f);
        private static readonly Color OpenColor = new Color(0.2f, 0.95f, 1f, 1f);
        private static readonly Color ClearedColor = new Color(0.35f, 1f, 0.45f, 1f);
        private static readonly Color PathLit = new Color(0.25f, 0.9f, 1f, 0.9f);
        private static readonly Color PathDim = new Color(0.4f, 0.42f, 0.5f, 0.55f);
        private static readonly Color HeroColor = new Color(1f, 0.82f, 0.15f, 1f);

        public static WorldMapDirector Active { get; private set; }
        private static bool _hooked;
        private static Sprite _circle;

        private WorldMapDefinition _def;
        private Font _font;
        private Canvas _canvas;
        private RectTransform _board;
        private RectTransform _hero;
        private Text _title;
        private Text _hint;
        private Button _replayIntro;
        private Button _titleButton;
        private readonly Dictionary<string, Button> _nodeButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> _nodeLabels = new Dictionary<string, Text>();
        private readonly Dictionary<string, Vector2> _nodePos = new Dictionary<string, Vector2>();
        private string _heroNodeId;
        private float _bob;

        // ---------- read-only views (tests, layout checks) ----------

        public WorldMapDefinition Definition => _def;
        public IReadOnlyDictionary<string, Button> NodeButtons => _nodeButtons;
        public Button ReplayIntroButton => _replayIntro;
        public Button TitleButton => _titleButton;
        public RectTransform Hero => _hero;
        public string HeroNodeId => _heroNodeId;
        public bool IsMoving { get; private set; }
        public bool HasBackdropArt { get; private set; }
        public string HintText => _hint != null ? _hint.text : "";

        public WorldMapNodeState StateOf(string nodeId) =>
            _def.StateOf(_def.Find(nodeId), WorldMapService.Progress, AdventureSessionService.Current);

        public Button ButtonFor(string label)
        {
            var node = _def?.Nodes.FirstOrDefault(n => string.Equals(n.Label, label, StringComparison.OrdinalIgnoreCase));
            return node != null && _nodeButtons.TryGetValue(node.Id, out var b) ? b : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            if (!_hooked)
            {
                _hooked = true;
                SceneManager.sceneLoaded += (scene, _) => TryAttach(scene);
            }

            TryAttach(SceneManager.GetActiveScene());
        }

        private static void TryAttach(Scene scene)
        {
            if (scene.name != ShellScenes.WorldMap || Active != null) return;
            var go = new GameObject("WorldMapDirector");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<WorldMapDirector>();
        }

        private void Awake() => Active = this;

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        private void Start()
        {
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
            InputContextService.SetContext(InputContext.World);
            ShellMusicService.Ensure().SilenceForeignAudio();
            WorldMapService.EnsureActive();
            _def = WorldMapService.Current;
            BuildUi();
            Refresh();
            Debug.Log($"[WorldMap] Map open: {_def.WorldName} source={_def.Source} backdrop={(HasBackdropArt ? _def.BackgroundAssetId : "placeholder")} " +
                      string.Join(" | ", _def.Nodes.Select(n => $"{n.Label}={StateOf(n.Id)}")));
        }

        private void Update()
        {
            if (_hero != null && !IsMoving)
            {
                _bob += Time.unscaledDeltaTime;
                if (_heroNodeId != null && _nodePos.TryGetValue(_heroNodeId, out var p))
                {
                    _hero.anchoredPosition = HeroSpot(p) + new Vector2(0f, Mathf.Sin(_bob * 3f) * 8f);
                }
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Keys are a desk convenience only: 1..9 enter that node in play order, I replays the intro.
            for (int i = 0; i < Mathf.Min(9, _def != null ? _def.Nodes.Count : 0); i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) TapNode(_def.Nodes[i].Id);
            }

            if (Input.GetKeyDown(KeyCode.I)) TapReplayIntro();
#endif
        }

        // ---------- input ----------

        /// <summary>A tap on a node pip. Locked nodes ignore it (their button is not interactable either).</summary>
        public bool TapNode(string nodeId)
        {
            if (IsMoving || GameStateService.Instance.IsLoading) return false;
            var node = _def.Find(nodeId);
            if (node == null || StateOf(nodeId) == WorldMapNodeState.Locked)
            {
                if (node != null) SetHint($"{node.Label} is locked");
                return false;
            }

            StartCoroutine(WalkThenEnter(node));
            return true;
        }

        public bool TapReplayIntro()
        {
            if (IsMoving || GameStateService.Instance.IsLoading || !_def.HasIntro) return false;
            WorldMapService.PlayIntro(replay: true);
            return true;
        }

        private IEnumerator WalkThenEnter(WorldMapNode node)
        {
            IsMoving = true;
            foreach (var b in _nodeButtons.Values) b.interactable = false;
            var route = RouteTo(node.Id);
            for (int i = 1; i < route.Count; i++)
            {
                var from = HeroSpot(route[i - 1]);
                var to = HeroSpot(route[i]);
                float t = 0f, dur = HeroWalkSec / Mathf.Max(1, route.Count - 1);
                while (t < dur)
                {
                    t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    _hero.anchoredPosition = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / dur));
                    yield return null;
                }
            }

            _heroNodeId = node.Id;
            if (!WorldMapService.EnterNode(node.Id))
            {
                IsMoving = false;
                Refresh();
            }
        }

        /// <summary>Points the hero passes: along a drawn path (with its waypoints) when one links the two nodes, else straight.</summary>
        private List<Vector2> RouteTo(string targetId)
        {
            var pts = new List<Vector2>();
            var start = _heroNodeId != null && _nodePos.ContainsKey(_heroNodeId) ? _nodePos[_heroNodeId] : _nodePos[targetId];
            pts.Add(start);
            var path = _def.Paths.FirstOrDefault(p => (p.From == _heroNodeId && p.To == targetId) || (p.To == _heroNodeId && p.From == targetId));
            if (path != null && path.Waypoints.Count >= 2)
            {
                var wps = new List<Vector2>();
                for (int i = 0; i + 1 < path.Waypoints.Count; i += 2) wps.Add(ToBoard(path.Waypoints[i], path.Waypoints[i + 1]));
                if (path.From != _heroNodeId) wps.Reverse();
                pts.AddRange(wps);
            }

            pts.Add(_nodePos[targetId]);
            return pts;
        }

        // ---------- drawing ----------

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            _canvas = BattleLayerStack.EnsureOverlayCanvas("WorldMapCanvas", BattleLayerStack.Background);
            var root = _canvas.transform;

            var backFill = MakeRect(root, "BackFill");
            BattleLayerStack.StretchFull(backFill);
            var fill = backFill.gameObject.AddComponent<Image>();
            fill.color = new Color(0.02f, 0.03f, 0.07f, 1f);
            fill.raycastTarget = false;

            // The board is the backdrop's rect (letterboxed so every node pos is on screen); nodes use its 0..1 space.
            _board = MakeRect(root, "MapBoard");
            BattleLayerStack.StretchFull(_board);
            var art = _board.gameObject.AddComponent<RawImage>();
            art.raycastTarget = false;
            var tex = LoadBackdrop();
            HasBackdropArt = tex != null;
            art.texture = tex != null ? tex : PlaceholderGrid();
            var fitter = _board.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = tex != null && tex.height > 0 ? (float)tex.width / tex.height : 16f / 9f;
            Canvas.ForceUpdateCanvases();

            var safe = PhoneLayout.CreateSafeAreaRoot(root, "SafeArea");
            _title = MakeText(safe, "MapTitle", new Vector2(0.03f, 0.9f), new Vector2(0.6f, 0.98f), 54, TextAnchor.MiddleLeft);
            _title.text = (_def.WorldName ?? "World").ToUpperInvariant() + " MAP";
            _hint = MakeText(safe, "MapHint", new Vector2(0.03f, 0.82f), new Vector2(0.6f, 0.89f), 38, TextAnchor.MiddleLeft);

            _titleButton = MakeButton(safe, TitleButtonName, "TITLE", new Vector2(0.84f, 0.88f), new Vector2(0.97f, 0.99f), () =>
            {
                if (IsMoving || GameStateService.Instance.IsLoading) return;
                WorldMapService.SaveNow();
                Game.Modes.GameFlowManager.Instance.ReturnToTitle();
            });
            if (_def.HasIntro)
            {
                _replayIntro = MakeButton(safe, ReplayIntroButtonName, "REPLAY INTRO", new Vector2(0.6f, 0.88f), new Vector2(0.82f, 0.99f), () => TapReplayIntro());
            }

            var pathLayer = MakeRect(_board, "Paths");
            BattleLayerStack.StretchFull(pathLayer);
            var nodeLayer = MakeRect(_board, "Nodes");
            BattleLayerStack.StretchFull(nodeLayer);

            foreach (var n in _def.Nodes) _nodePos[n.Id] = ToBoard(n.X, n.Y);
            foreach (var p in _def.Paths) DrawPath(pathLayer, p);
            foreach (var n in _def.Nodes) BuildNode(nodeLayer, n);

            _hero = MakeRect(nodeLayer, HeroName);
            _hero.sizeDelta = new Vector2(64f, 64f);
            _hero.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var heroImg = _hero.gameObject.AddComponent<Image>();
            heroImg.color = HeroColor;
            heroImg.raycastTarget = false;
            var heroNode = _def.HeroNode(WorldMapService.Progress, AdventureSessionService.Current);
            _heroNodeId = heroNode?.Id;
            if (heroNode != null) _hero.anchoredPosition = HeroSpot(_nodePos[heroNode.Id]);
            _hero.gameObject.SetActive(heroNode != null);
        }

        private Texture2D LoadBackdrop()
        {
            if (string.IsNullOrEmpty(_def.BackgroundAssetId)) return null;
            try
            {
                return ForgeExportLoader.LoadOrThrow().LoadAssetImage(_def.BackgroundAssetId);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WorldMap] Backdrop {_def.BackgroundAssetId} not readable, using placeholder: {e.Message}");
                return null;
            }
        }

        /// <summary>Board-local position (pivot centre) for a Forge pos (0..1, y down), pulled in so a pip and its label stay on the board.</summary>
        private Vector2 ToBoard(float x, float y)
        {
            var size = _board.rect.size;
            if (size.x <= 1f || size.y <= 1f) size = new Vector2(PhoneLayout.RefWidth, PhoneLayout.RefHeight);
            float mx = Mathf.Clamp01((PipSize * 0.6f) / size.x);
            float myTop = Mathf.Clamp01((PipSize * 0.5f + 8f) / size.y);
            float myBottom = Mathf.Clamp01((PipSize * 0.5f + 8f) / size.y);
            float cx = Mathf.Clamp(x, mx, 1f - mx);
            float cy = Mathf.Clamp(y, myTop, 1f - myBottom);
            return new Vector2((cx - 0.5f) * size.x, (0.5f - cy) * size.y);
        }

        private static Vector2 HeroSpot(Vector2 nodePos) => nodePos + new Vector2(0f, PipSize * 0.5f + 34f);

        private void DrawPath(RectTransform layer, WorldMapPath p)
        {
            if (!_nodePos.ContainsKey(p.From) || !_nodePos.ContainsKey(p.To)) return;
            var pts = new List<Vector2> { _nodePos[p.From] };
            for (int i = 0; i + 1 < p.Waypoints.Count; i += 2) pts.Add(ToBoard(p.Waypoints[i], p.Waypoints[i + 1]));
            pts.Add(_nodePos[p.To]);
            for (int i = 1; i < pts.Count; i++)
            {
                var seg = MakeRect(layer, $"Path_{p.From}_{p.To}_{i}");
                var a = pts[i - 1];
                var b = pts[i];
                seg.sizeDelta = new Vector2(Vector2.Distance(a, b), 12f);
                seg.anchoredPosition = (a + b) * 0.5f;
                seg.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                var img = seg.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = PathDim;
                seg.gameObject.AddComponent<PathSegmentTag>().ToNodeId = p.To;
            }
        }

        private void BuildNode(RectTransform layer, WorldMapNode n)
        {
            var rt = MakeRect(layer, NodeButtonPrefix + n.Id);
            rt.sizeDelta = new Vector2(PipSize, PipSize);
            rt.anchoredPosition = _nodePos[n.Id];
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = CircleSprite();
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var id = n.Id;
            button.onClick.AddListener(() => TapNode(id));
            _nodeButtons[n.Id] = button;

            var number = MakeText(rt, "Order", Vector2.zero, Vector2.one, 60, TextAnchor.MiddleCenter);
            number.text = (n.Order + 1).ToString();
            number.color = new Color(0.03f, 0.05f, 0.1f, 1f);

            // Label below the pip, or above it when the pip sits near the bottom edge.
            bool above = n.Y > 0.7f;
            var label = MakeRect(layer, "Label_" + n.Id);
            label.sizeDelta = new Vector2(420f, 96f);
            label.anchoredPosition = _nodePos[n.Id] + new Vector2(0f, above ? PipSize * 0.5f + 150f : -(PipSize * 0.5f + 52f));
            var text = label.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = 34;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            _nodeLabels[n.Id] = text;
        }

        /// <summary>Re-reads node states: colours, tappability, labels, paths, hint.</summary>
        public void Refresh()
        {
            var progress = WorldMapService.Progress;
            var session = AdventureSessionService.Current;
            foreach (var n in _def.Nodes)
            {
                var state = _def.StateOf(n, progress, session);
                var visible = _def.IsVisible(n, progress, session);
                var b = _nodeButtons[n.Id];
                b.gameObject.SetActive(visible);
                _nodeLabels[n.Id].gameObject.SetActive(visible);
                b.interactable = !IsMoving && state != WorldMapNodeState.Locked;
                var c = state == WorldMapNodeState.Cleared ? ClearedColor : state == WorldMapNodeState.Open ? OpenColor : LockedColor;
                ((Image)b.targetGraphic).color = c;
                var colors = b.colors;
                colors.normalColor = Color.white;
                colors.disabledColor = Color.white; // locked stays readable grey (the image carries the colour)
                colors.highlightedColor = Color.white;
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                b.colors = colors;
                _nodeLabels[n.Id].text = n.Label + "\n" + (state == WorldMapNodeState.Cleared ? "CLEARED" : state == WorldMapNodeState.Open ? "TAP TO ENTER" : "LOCKED");
                _nodeLabels[n.Id].color = state == WorldMapNodeState.Locked ? new Color(0.75f, 0.77f, 0.82f, 1f) : Color.white;
            }

            foreach (var seg in _board.GetComponentsInChildren<PathSegmentTag>(true))
            {
                var to = _def.Find(seg.ToNodeId);
                seg.GetComponent<Image>().color = to != null && _def.StateOf(to, progress, session) != WorldMapNodeState.Locked ? PathLit : PathDim;
            }

            var next = _def.NextOpenNode(progress, session);
            SetHint(next != null ? $"Tap {next.Label}" : _def.Nodes.Count > 0 ? "World cleared. Tap any node to replay" : "No map nodes in this world yet");
        }

        private void SetHint(string text)
        {
            if (_hint != null) _hint.text = text ?? "";
        }

        // ---------- helpers ----------

        private static RectTransform MakeRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private Text MakeText(Transform parent, string name, Vector2 min, Vector2 max, int size, TextAnchor anchor)
        {
            var rt = MakeRect(parent, name);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            return t;
        }

        private Button MakeButton(Transform parent, string name, string label, Vector2 min, Vector2 max, Action onTap)
        {
            var rt = MakeRect(parent, name);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.08f, 0.12f, 0.22f, 0.92f);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onTap());
            var t = MakeText(rt, "Label", Vector2.zero, Vector2.one, 36, TextAnchor.MiddleCenter);
            t.text = label;
            t.color = OpenColor;
            return b;
        }

        private static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "MapPip", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                float a = Mathf.Clamp01(r - d);
                bool ring = d > r - 10f;
                byte v = ring ? (byte)255 : (byte)215;
                px[y * n + x] = new Color32(v, v, v, (byte)(a * 255));
            }

            tex.SetPixels32(px);
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        /// <summary>Placeholder backdrop until map art is in Forge: dark navy with a cyan grid.</summary>
        private static Texture2D PlaceholderGrid()
        {
            const int w = 320, h = 180;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "MapPlaceholder", filterMode = FilterMode.Point };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool line = x % 20 == 0 || y % 20 == 0;
                px[y * w + x] = line ? new Color32(30, 90, 140, 255) : new Color32(8, 12, 28, 255);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private sealed class PathSegmentTag : MonoBehaviour
        {
            public string ToNodeId;
        }
    }
}
