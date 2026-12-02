using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NeonRecall.Game.Modes;
using NeonRecall.IndieForge;
using NeonRecall.Shell;
using NeonRecall.Shell.Framework;
using NeonRecall.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace NeonRecall.Tests.PlayMode
{
    /// <summary>
    /// The full MVP path played the way a phone player plays it: only by tapping the REAL on-screen controls.
    /// Every tap is a UI pointer event (down, up, click) sent through the EventSystem to whatever the
    /// GraphicRaycaster finds at the control's screen position. So a control that is hidden, disabled, off screen,
    /// zero size or covered by another UI element cannot be tapped, and the test fails.
    /// No Debug* hooks, no keys.
    ///
    /// Win:  Title Start button > intro (with optional injected callouts) > world map > Meet Your Mentor (plus empty
    ///       line slots) > map > Hover Runs: 4 hover runs on the overlay (Left/Right/Jump/Duck) each followed by its
    ///       symbol lock-in (pads 4→8) > map > The Gate: approach (optional shard) > two-phase Gate > Results > NEXT > map.
    /// Gate-loss: Continue > the Gate node restarts (approach, Gate), pads kept at 8 > win > Results.
    /// Hover-fail: miss a lock-in (or 0 hearts) > Continue > the Hover Runs node restarts, board resets to 4.
    /// Continue: Title Continue > saved map (no intro) > Replay Intro > map.
    /// </summary>
    public class World1WalkthroughPlayModeTests
    {
        private const float TapSettleSec = 0.3f; // longer than the 0.25s tap debounce of cards and cues

        /// <summary>Clamped so a hitch cannot burn a multi-minute guard in one frame.</summary>
        private static float FrameDt => Mathf.Min(Mathf.Max(0f, Time.unscaledDeltaTime), 0.05f);
        private const int TestTimeoutMs = 180000;

        private static void UnpauseEditorIfNeeded()
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorApplication.isPaused)
                UnityEditor.EditorApplication.isPaused = false;
#endif
            Time.timeScale = 1f;
        }

#if UNITY_EDITOR
        private const string TestRunnerName = "Code-based tests runner";

        private static void PinTestRunner()
        {
            var runner = FindTestRunner();
            if (runner == null) return;
            if (!runner.activeSelf) runner.SetActive(true);
            Object.DontDestroyOnLoad(runner);
            foreach (var mb in runner.GetComponents<MonoBehaviour>())
            {
                if (mb != null && !mb.enabled) mb.enabled = true;
            }
        }

        private static GameObject FindTestRunner()
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go != null && go.name == TestRunnerName) return go;
            }
            return null;
        }
#endif

        private static IEnumerator WaitDebounce()
        {
            UnpauseEditorIfNeeded();
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>Wait real time (for cue debounce). Frame-capped so a hitch cannot skip the wait, and 3 frames cannot stand in for 0.25s at high batchmode fps.</summary>
        private static IEnumerator WaitRealtime(float seconds)
        {
            float t = Mathf.Max(0f, seconds);
            while (t > 0f)
            {
                UnpauseEditorIfNeeded();
                t -= FrameDt;
                yield return null;
            }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            InputContextService.ResetForTests();
            ProgressionService.ResetForTests();
            AdventureSessionService.ResetForTests();
            World1Director.PendingTestCallouts = null;
            World1Director.SkipTapDebounceForTests = true;
            World1HoverConfig.UseTestTrack = true;
            WorldMapService.ResetState();
            // Never touch the real save in persistentDataPath.
            WorldMapSave.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "nr_walkthrough_save.json");
            WorldMapSave.Clear();
#if UNITY_EDITOR
            // Editor capture/playthrough harnesses persist Armed in SessionState across batchmode runs
            // and will steal the scene (Title/Battle/Results) mid-walkthrough if left on.
            foreach (var key in new[]
            {
                "NeonRecall.PresentationPass.Armed",
                "ShellFlowSmoke.Armed",
                "NeonRecall.MainMenuConsole.Armed",
                "NeonRecall.ResultsConsole.Armed",
                "NeonRecall.MainMenuScreen.Armed",
                "NeonRecall.ResultsScreen.Armed",
                "NeonRecall.WinCard.Armed",
                "NeonRecall.BattleIntro.Armed",
                "NeonRecall.BattleStoryIntro.Armed",
                "NeonRecall.BattleFlowFix2.Armed",
                "NeonRecall.HitMissSfx.Armed",
                "NeonRecall.PlaythroughRecorderVerify.Armed"
            })
            {
                UnityEditor.SessionState.SetBool(key, false);
            }
            PinTestRunner();
#endif
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            World1Director.PendingTestCallouts = null;
            World1Director.SkipTapDebounceForTests = false;
            World1HoverConfig.UseTestTrack = false;
            WorldMapSave.Clear();
            WorldMapSave.PathOverride = null;
            WorldMapService.ResetState();
            yield return null;
        }

        [UnityTest]
        [Timeout(TestTimeoutMs)]
        public IEnumerator Tap_Title_Start_Through_Mentor_Hover_Runs_LockIns_Approach_TwoPhase_Gate_To_Results()
        {
            yield return StartFromTitle(ThreeFixtureCallouts());
            var db = AdventureSessionService.Current.Content;
            var hover = db.FindEncounter("enc-hover-test");
            var gate = db.FindEncounter("enc-gate-drone");

            yield return DriveIntroCallouts(new[] { "Callout one", "Callout two", "Callout three" });

            var stats = new WalkStats();
            yield return DriveWorld1ToBattle(stats);

            var world = db.FindWorld(db.header.startWorldId);
            var expected = new List<string> { "Cutscene:" + world.entrySceneId };
            foreach (var set in hover.lockInSetIds)
            {
                expected.Add("HoverRun:" + set);
                expected.Add("LockIn:" + set);
            }

            expected.Insert(1, "Cutscene:" + db.FindStage("meet_your_mentor").entrySceneId);
            expected.Add("Cleared:" + hover.id);
            expected.Add("GateApproach");
            expected.Add("ApproachShard");
            expected.Add("Battle:" + gate.id);
            CollectionAssert.AreEqual(expected, stats.Log, string.Join(" > ", stats.Log));
            CollectionAssert.AreEqual(new[] { 4, 5, 6, 7 }, stats.PadsAtLockInStart, "pad count at the start of each lock-in: one new pad per lock-in");
            Assert.AreEqual(8, stats.PadsAfter, "pads 5-8 all unlocked after the 4th lock-in");
            Assert.AreEqual(4, stats.HoverRunsPlayed, "4 hover runs");
            Assert.Greater(stats.LaneTaps, 0, "overlay buttons were tapped");
            Assert.Greater(stats.PadTaps, 0);
            Assert.AreEqual(4, stats.UnlockBanners.Count, "a PAD N UNLOCKED banner after each lock-in");
            for (int i = 0; i < 4; i++) Assert.AreEqual($"PAD {5 + i} UNLOCKED", stats.UnlockBanners[i]);
            Assert.IsTrue(AdventureSessionService.Current.Flags.GetBool("hoverboard_test_passed"));

            yield return WaitForScene(ShellScenes.Battle, 15f);
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name, "the Gate loads after the approach beat");
            var gateStats = new GateStats();
            yield return DriveGate(win: true, gateStats);
            Assert.IsTrue(gateStats.SawHack, "phase 2 (the wrist-comm hack) played");
            Assert.Greater(gateStats.PadTaps, 12, "locks (3+4+5 presses) and the hack were tapped on the keypad");
            Assert.Greater(gateStats.CueTaps, 0, "cues (establish, VS, finisher) were tapped through");

            yield return WaitForScene(ShellScenes.Results, 15f);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name, "a Gate win loads Results");
            Assert.AreEqual(true, GameFlowManager.Instance.LastBattleWon);
            yield return null;
            var results = Object.FindFirstObjectByType<ResultsController>();
            Assert.IsNotNull(results, "Results screen");
            AssertTappable(results.TitleButton.gameObject, "Results TITLE button");

            // Map checks along the way: first visit only the Mentor open, the others locked but drawn.
            Assert.AreEqual(3, stats.MapVisits, "intro → map, Mentor → map, Hover Runs → map, then The Gate");
            Assert.AreEqual("Open,Locked,Locked", stats.MapStates[0]);
            Assert.AreEqual("Cleared,Open,Locked", stats.MapStates[1]);
            Assert.AreEqual("Cleared,Cleared,Open", stats.MapStates[2]);
            Assert.IsTrue(stats.LockedTapIgnored, "a locked node's button is not interactable");
            Assert.IsTrue(AdventureSessionService.Current.Flags.GetBool("has_hoverboard"), "the Mentor grants the hoverboard");

            // Results NEXT returns to the map with every World 1 node cleared, and the save exists for Title Continue.
            AssertTappable(results.PrimaryButton.gameObject, "Results NEXT button");
            yield return WaitDebounce();
            yield return Tap(results.PrimaryButton.gameObject, "Results NEXT button");
            yield return WaitForScene(ShellScenes.WorldMap, 15f);
            yield return WaitForMap();
            var map = WorldMapDirector.Active;
            foreach (var n in map.Definition.Nodes) Assert.AreEqual(WorldMapNodeState.Cleared, map.StateOf(n.Id), n.Label + " cleared");
            Assert.IsTrue(WorldMapSave.Exists, "thin save written");
            Assert.IsTrue(WorldMapSave.TryRead().progress.HasSeenIntro(map.Definition.WorldId));
        }

        [UnityTest]
        [Timeout(TestTimeoutMs)]
        public IEnumerator Tap_Gate_Loss_Continue_Button_Restarts_The_Gate_Node_Then_Wins()
        {
            yield return StartFromTitle();
            var db = AdventureSessionService.Current.Content;
            var hover = db.FindEncounter("enc-hover-test");
            var gate = db.FindEncounter("enc-gate-drone");

            yield return DriveWorld1ToBattle(new WalkStats());
            yield return WaitForScene(ShellScenes.Battle, 15f);
            yield return DriveGate(win: false, new GateStats());

            var host = Object.FindFirstObjectByType<ShellBattleHost>();
            Assert.IsNotNull(host);
            Assert.IsTrue(host.IsFinished);
            Assert.IsNotNull(host.ContinueScreen);
            Assert.IsTrue(host.ContinueScreen.IsShowing, "a Gate loss shows the continue prompt");
            Assert.AreEqual(ShellScenes.Battle, SceneManager.GetActiveScene().name);

            // Tap the real Continue button: big, on screen, not covered.
            var cont = host.ContinueScreen.ContinueButton;
            var rect = (RectTransform)cont.transform;
            Assert.GreaterOrEqual(rect.rect.height, 120f, "Continue is phone-sized (was 56 high)");
            Assert.GreaterOrEqual(rect.rect.width, 400f, "Continue is phone-sized (was 300 wide)");
            yield return Tap(cont.gameObject, "Continue button");

            yield return WaitForScene(ShellScenes.World1, 15f);
            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name, "Continue restarts inside the node");
            Assert.AreEqual(1, AdventureSessionService.Current.Continues);
            yield return WaitForDirector();
            Assert.AreEqual(World1RunMode.Node, World1Director.Active.RunMode);
            Assert.AreEqual("The Gate", WorldMapService.ActiveNode.Label, "the Gate node restarts (approach, then the Gate)");

            var stats = new WalkStats();
            yield return DriveWorld1ToBattle(stats);
            CollectionAssert.AreEqual(new[]
            {
                "GateApproach",
                "ApproachShard",
                "Battle:" + gate.id
            }, stats.Log, string.Join(" > ", stats.Log));
            Assert.IsTrue(AdventureSessionService.Current.IsCleared(hover.id));
            Assert.AreEqual(0, stats.HoverRunsPlayed, "the cleared hover chain is not replayed");
            Assert.AreEqual(8, AdventureSessionService.Current.Comm.PadCount, "pads kept across the continue");

            yield return WaitForScene(ShellScenes.Battle, 15f);
            yield return DriveGate(win: true, new GateStats());
            yield return WaitForScene(ShellScenes.Results, 15f);
            Assert.AreEqual(ShellScenes.Results, SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        [Timeout(TestTimeoutMs)]
        public IEnumerator Tap_LockIn_Miss_Continue_Restarts_Hover_With_Board_At_Four()
        {
            yield return StartFromTitle();
            var hover = AdventureSessionService.Current.Content.FindEncounter("enc-hover-test");
            var stats = new WalkStats();
            yield return DriveWorld1ToBattle(stats, loseOnLockIn: 2);
            Assert.AreEqual(World1FlowState.Lost, World1Director.Active.Flow.State);
            Assert.AreEqual(5, stats.PadsAfter, "run 1 lock-in unlocked pad 5 before the miss");
            var screen = World1Director.Active.ContinueScreen;
            Assert.IsNotNull(screen);
            Assert.IsTrue(screen.IsShowing, "a lock-in miss shows Continue at World Start");
            Canvas.ForceUpdateCanvases();
            yield return null;
            yield return Tap(screen.ContinueButton.gameObject, "Continue button after lock-in miss");

            yield return WaitForScene(ShellScenes.World1, 15f);
            yield return WaitForDirector();
            Assert.AreEqual(World1RunMode.Node, World1Director.Active.RunMode, "Continue restarts inside the Hover Runs node");
            Assert.AreEqual("Hover Runs", WorldMapService.ActiveNode.Label);
            Assert.AreEqual(4, AdventureSessionService.Current.Comm.PadCount, "the board resets to 4");
            Assert.IsFalse(AdventureSessionService.Current.Comm.IsSetLocked(hover.lockInSetIds[0]));

            var replay = new WalkStats();
            yield return DriveOpeningToHover(replay);
            Assert.AreEqual(World1FlowState.HoverRun, World1Director.Active.Flow.State);
            Assert.AreEqual(hover.lockInSetIds[0], World1Director.Active.Flow.Chain.CurrentSetId, "hover restarts at run 1");
            Assert.AreEqual(4, AdventureSessionService.Current.Comm.PadCount);
            Assert.AreEqual(4, World1Director.Active.Flow.Chain.RemainingSets.Count);
        }

        [UnityTest]
        [Timeout(TestTimeoutMs)]
        public IEnumerator Title_Continue_Reopens_The_Saved_Map_And_Replay_Intro_Returns_To_It()
        {
            // A save after the intro and the Mentor (what a player has after one node).
            var session = AdventureSessionService.StartNew();
            var def = WorldMapDefinition.Build(session.Content, session.Content.header.startWorldId);
            var progress = new WorldMapProgress { currentWorldId = def.WorldId };
            progress.MarkIntroSeen(def.WorldId);
            def.MarkCleared(def.Nodes[0], progress, session);
            WorldMapSave.Write(session, progress);
            AdventureSessionService.ResetForTests();

            var op = SceneManager.LoadSceneAsync(ShellScenes.Title);
            while (op != null && !op.isDone) yield return null;
            TitleMenuController title = null;
            float wait = 10f;
            while ((title == null || title.ContinueButton == null) && wait > 0f)
            {
                title = Object.FindFirstObjectByType<TitleMenuController>();
                wait -= FrameDt;
                yield return null;
            }

            Assert.IsNotNull(title?.ContinueButton, "Title Continue button");
            Assert.IsTrue(title.ContinueButton.interactable, "Continue is enabled when a save exists");
            wait = 5f;
            while (GameStateService.Instance.IsLoading && wait > 0f) { wait -= FrameDt; yield return null; }
            yield return Tap(title.ContinueButton.gameObject, "Title Continue button");
            yield return WaitForScene(ShellScenes.WorldMap, 15f);
            Assert.AreEqual(ShellScenes.WorldMap, SceneManager.GetActiveScene().name, "Continue reopens the map (no intro)");
            yield return WaitForMap();
            var map = WorldMapDirector.Active;
            Assert.AreEqual(WorldMapNodeState.Cleared, map.StateOf(def.Nodes[0].Id));
            Assert.AreEqual(WorldMapNodeState.Open, map.StateOf(def.Nodes[1].Id));
            Assert.AreEqual(WorldMapNodeState.Locked, map.StateOf(def.Nodes[2].Id));
            Assert.IsTrue(AdventureSessionService.Current.Flags.GetBool("has_hoverboard"), "flags come back from the save");
            Assert.IsFalse(map.NodeButtons[def.Nodes[2].Id].interactable, "locked Gate is not tappable");

            Assert.IsNotNull(map.ReplayIntroButton, "later entries offer Replay Intro");
            yield return Tap(map.ReplayIntroButton.gameObject, "Replay Intro button");
            yield return WaitForScene(ShellScenes.World1, 15f);
            yield return WaitForDirector();
            Assert.AreEqual(World1RunMode.Intro, World1Director.Active.RunMode);
            float guard = 60f;
            while (SceneManager.GetActiveScene().name == ShellScenes.World1 && guard > 0f)
            {
                var d = World1Director.Active;
                if (d != null && d.Flow != null && d.Flow.State == World1FlowState.Cutscene)
                {
                    yield return WaitDebounce();
                    if (d.Flow.State == World1FlowState.Cutscene) yield return Tap(d.ContinueTarget.gameObject, "intro continue target");
                }
                else yield return null;
                guard -= FrameDt;
            }

            yield return WaitForScene(ShellScenes.WorldMap, 15f);
            Assert.AreEqual(ShellScenes.WorldMap, SceneManager.GetActiveScene().name, "the replayed intro returns to the map");
        }

        // ---------- map ----------

        private static IEnumerator WaitForMap()
        {
            float wait = 5f;
            while (WorldMapDirector.Active == null || WorldMapDirector.Active.Definition == null)
            {
                wait -= FrameDt;
                if (wait <= 0f) break;
                yield return null;
            }

            Assert.IsNotNull(WorldMapDirector.Active, "WorldMapDirector attached");
            float fade = 3f;
            while (GameStateService.Instance != null && GameStateService.Instance.IsLoading && fade > 0f)
            {
                fade -= FrameDt;
                yield return null;
            }

            GameStateService.Instance?.DisarmFadeRaycasts();
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        /// <summary>On the map: record node states, check a locked node cannot be tapped, then tap the next open node for real.</summary>
        private static IEnumerator TapNextMapNode(WalkStats stats)
        {
            yield return WaitForMap();
            var map = WorldMapDirector.Active;
            var def = map.Definition;
            stats.MapVisits++;
            stats.MapStates.Add(string.Join(",", def.Nodes.Select(n => map.StateOf(n.Id).ToString())));
            foreach (var n in def.Nodes)
            {
                if (map.StateOf(n.Id) == WorldMapNodeState.Locked)
                {
                    Assert.IsTrue(map.NodeButtons[n.Id].gameObject.activeInHierarchy, n.Label + " is drawn while locked");
                    Assert.IsFalse(map.NodeButtons[n.Id].interactable, n.Label + " cannot be tapped while locked");
                    stats.LockedTapIgnored = true;
                }
            }

            var next = def.NextOpenNode(WorldMapService.Progress, AdventureSessionService.Current);
            Assert.IsNotNull(next, "an open node to enter: " + stats.MapStates[stats.MapStates.Count - 1]);
            yield return Tap(map.NodeButtons[next.Id].gameObject, "map node " + next.Label);
            yield return WaitForScene(ShellScenes.World1, 15f);
            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name, "tapping " + next.Label + " enters the node");
            yield return WaitForDirector(); // the fade into the node must finish before its first tap
            Assert.AreEqual(World1RunMode.Node, World1Director.Active.RunMode);
            Assert.AreEqual(next.Id, WorldMapService.ActiveNodeId);
        }

        // ---------- real taps ----------

        /// <summary>
        /// Taps a control the way a finger does. Asserts it is active, interactable (when it is a Button), has a
        /// real size, lies on screen, and is the topmost raycast hit at its centre. Then sends pointer down, up and
        /// click through the EventSystem to that hit.
        /// </summary>
        private static IEnumerator Tap(GameObject target, string what)
        {
            var hit = AssertTappable(target, what);
            var es = EventSystem.current;
            var rt = (RectTransform)target.transform;
            var ped = new PointerEventData(es)
            {
                button = PointerEventData.InputButton.Left,
                pointerId = -1,
                position = ScreenCenter(rt),
                pressPosition = ScreenCenter(rt),
                pointerCurrentRaycast = hit,
                pointerPressRaycast = hit
            };
            var go = hit.gameObject;
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerEnterHandler);
            var pressed = ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerDownHandler);
            ped.pointerPress = pressed != null ? pressed : go;
            ped.rawPointerPress = go;
            ped.eligibleForClick = true;
            yield return null;
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.ExecuteHierarchy(go, ped, ExecuteEvents.pointerExitHandler);
            yield return null;
        }

        private static RaycastResult AssertTappable(GameObject target, string what)
        {
            Assert.IsNotNull(target, what + ": exists");
            Assert.IsTrue(target.activeInHierarchy, what + ": active");
            var button = target.GetComponent<Button>();
            if (button != null) Assert.IsTrue(button.IsInteractable(), what + ": interactable");
            var graphic = target.GetComponent<Graphic>();
            Assert.IsNotNull(graphic, what + ": has a graphic to hit");
            Assert.IsTrue(graphic.raycastTarget, what + ": raycast target");
            var rt = (RectTransform)target.transform;
            Assert.Greater(rt.rect.width, 1f, what + ": width");
            Assert.Greater(rt.rect.height, 1f, what + ": height");

            var canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            foreach (var c in corners)
            {
                var sp = RectTransformUtility.WorldToScreenPoint(cam, c);
                Assert.That(sp.x, Is.InRange(-1f, Screen.width + 1f), $"{what}: corner x {sp.x} on a {Screen.width}x{Screen.height} screen");
                Assert.That(sp.y, Is.InRange(-1f, Screen.height + 1f), $"{what}: corner y {sp.y} on a {Screen.width}x{Screen.height} screen");
            }

            var es = EventSystem.current;
            Assert.IsNotNull(es, what + ": EventSystem");
            var ped = new PointerEventData(es) { position = ScreenCenter(rt), pointerId = -1 };
            var hits = new List<RaycastResult>();
            es.RaycastAll(ped, hits);
            Assert.IsNotEmpty(hits, what + ": something is under the finger");
            var top = hits[0].gameObject;
            Assert.IsTrue(top == target || top.transform.IsChildOf(target.transform),
                $"{what}: the topmost UI at its centre is '{top.name}' ({Path(top)}), not the control");
            return hits[0];
        }

        private static Vector2 ScreenCenter(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>().rootCanvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var a = RectTransformUtility.WorldToScreenPoint(cam, c[0]);
            var b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static string Path(GameObject go)
        {
            var s = go.name;
            for (var t = go.transform.parent; t != null; t = t.parent) s = t.name + "/" + s;
            return s;
        }

        /// <summary>Every given control is a live, on-screen, interactable button and none overlap another.</summary>
        private static void AssertControlsOnScreen(IEnumerable<Button> buttons, string what)
        {
            var rects = new List<KeyValuePair<string, Rect>>();
            var screen = new Rect(-1f, -1f, Screen.width + 2f, Screen.height + 2f);
            foreach (var b in buttons)
            {
                Assert.IsTrue(b.gameObject.activeInHierarchy, $"{what}: {b.name} active");
                Assert.IsTrue(b.IsInteractable(), $"{what}: {b.name} interactable");
                var r = ScreenRect((RectTransform)b.transform);
                Assert.Greater(r.width, 8f, $"{what}: {b.name} width");
                Assert.Greater(r.height, 8f, $"{what}: {b.name} height");
                Assert.IsTrue(screen.Contains(r.min) && screen.Contains(r.max), $"{what}: {b.name} on screen {r} of {Screen.width}x{Screen.height}");
                rects.Add(new KeyValuePair<string, Rect>(b.name, r));
            }

            for (int i = 0; i < rects.Count; i++)
            {
                for (int j = i + 1; j < rects.Count; j++)
                {
                    Assert.IsFalse(rects[i].Value.Overlaps(rects[j].Value), $"{what}: {rects[i].Key} overlaps {rects[j].Key}");
                }
            }
        }

        // ---------- drivers ----------

        private sealed class WalkStats
        {
            public List<string> Log = new List<string>();
            public List<int> PadsAtLockInStart = new List<int>();
            public int PadsAfter;
            public int HoverRunsPlayed;
            public int LaneTaps;
            public int PadTaps;
            public List<string> UnlockBanners = new List<string>();
            public int MapVisits;
            public List<string> MapStates = new List<string>();
            public bool LockedTapIgnored;
        }

        private sealed class GateStats
        {
            public bool SawHack;
            public int PadTaps;
            public int CueTaps;
        }

        /// <summary>
        /// Fixture in the Forge 3.1 callout shape (EXPORT.md, 35ffa50 / 6b34b77): required
        /// order (equals array index), id, kind, text, anchor; no startMs, durationMs or
        /// calloutAdvance; unset optional keys left out. Generic text only — no story lines,
        /// and no writes into Forge export files.
        /// </summary>
        private static List<ExportCallout> ThreeFixtureCallouts()
        {
            return new List<ExportCallout>
            {
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.5f, y = 0.25f },
                    id = "callout-1",
                    kind = "bubble",
                    order = 0,
                    text = "Callout one"
                },
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.5f, y = 0.18f },
                    id = "callout-2",
                    kind = "caption",
                    order = 1,
                    text = "Callout two"
                },
                new ExportCallout
                {
                    anchor = new ExportCalloutAnchor { x = 0.55f, y = 0.3f },
                    id = "callout-3",
                    kind = "thought",
                    order = 2,
                    text = "Callout three"
                }
            };
        }

        /// <summary>
        /// Tap through a 3-callout intro shot on the real continue target: one visible at a time,
        /// text in order, and the shot index advances only after the last line.
        /// </summary>
        private static IEnumerator DriveIntroCallouts(string[] expected)
        {
            var d = World1Director.Active;
            Assert.IsNotNull(d);
            Assert.AreEqual(World1FlowState.Cutscene, d.Flow.State);
            Assert.AreEqual(0, d.ShotIndex, "the intro starts on the first shot");
            Assert.AreEqual(expected.Length, d.CalloutCount, "fixture callouts were injected on a copy of the intro shot");
            var startShot = d.ShotIndex;
            var shotCount = d.ShotCount;

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(startShot, d.ShotIndex, "the shot must not advance before the last callout");
                Assert.AreEqual(World1FlowState.Cutscene, d.Flow.State);
                Assert.IsNotNull(d.CalloutView);
                Assert.IsTrue(d.CalloutView.Root.gameObject.activeInHierarchy, "exactly one callout view is showing");
                if (d.Callouts.CurrentPhase == ShotCalloutPlayback.Phase.Typing)
                {
                    yield return Tap(d.ContinueTarget.gameObject, $"complete callout {i + 1} typewriter");
                    yield return WaitDebounce();
                }

                Assert.AreEqual(expected[i], d.VisibleCalloutText, "callout text in fixture order");
                Assert.AreEqual(expected[i], d.CalloutView.VisibleText);
                Assert.IsTrue(d.CalloutMarkerVisible, "▼ after the line is complete");
                Assert.AreEqual("", d.PromptText, "▼ replaces 'Tap to continue' while callouts remain");
                Assert.AreEqual(startShot, d.ShotIndex);
                yield return Tap(d.ContinueTarget.gameObject, i + 1 < expected.Length
                    ? $"advance to callout {i + 2}"
                    : "advance the shot after the last callout");
                yield return WaitDebounce();
            }

            if (shotCount > 1)
            {
                Assert.AreEqual(startShot + 1, d.ShotIndex, "the intro shot advances only after the last callout");
                Assert.AreEqual(World1FlowState.Cutscene, d.Flow.State);
                Assert.AreEqual(0, d.CalloutCount, "later intro shots keep their authored (empty) callouts");
            }
            else
            {
                Assert.AreNotEqual(World1FlowState.Cutscene, d.Flow.State, "a one-shot cutscene completes after the last callout");
            }
        }

        private static IEnumerator StartFromTitle(List<ExportCallout> introCallouts = null)
        {
            World1Director.PendingTestCallouts = introCallouts;
            var op = SceneManager.LoadSceneAsync(ShellScenes.Title);
            while (op != null && !op.isDone) yield return null;
            TitleMenuController title = null;
            float wait = 10f;
            while ((title == null || title.StartButton == null) && wait > 0f)
            {
                title = Object.FindFirstObjectByType<TitleMenuController>();
                wait -= FrameDt;
                yield return null;
            }

            Assert.IsNotNull(title, "TitleMenuController in Title.unity");
            Assert.IsNotNull(title.StartButton, "Start button");
            // A route from the previous test may still be fading out; Start is ignored until it ends.
            wait = 5f;
            while (GameStateService.Instance != null && GameStateService.Instance.IsLoading && wait > 0f)
            {
                wait -= FrameDt;
                yield return null;
            }

            Assert.IsFalse(GameStateService.Instance.IsLoading, "scene router idle before Start");
            yield return Tap(title.StartButton.gameObject, "Title Start button");
            yield return WaitForScene(ShellScenes.World1, 15f);
            Assert.AreEqual(ShellScenes.World1, SceneManager.GetActiveScene().name, "Start opens World 1, not the Gate");
            yield return WaitForDirector();
        }

        private static IEnumerator WaitForDirector()
        {
            float wait = 5f;
            while ((World1Director.Active == null || World1Director.Active.Flow == null) && wait > 0f)
            {
                wait -= FrameDt;
                yield return null;
            }

            Assert.IsNotNull(World1Director.Active, "World1Director attached");
            Assert.IsNotNull(World1Director.Active.Flow);
            // Let the Title → World 1 fade finish so SceneFadeCanvas cannot steal later taps
            // or complete a stale route.
            float fade = 3f;
            while (GameStateService.Instance != null && GameStateService.Instance.IsLoading && fade > 0f)
            {
                fade -= FrameDt;
                yield return null;
            }

            GameStateService.Instance?.DisarmFadeRaycasts();
        }

        /// <summary>Plays World 1 by tapping its on-screen controls until the Gate is requested.</summary>
        private static IEnumerator DriveWorld1ToBattle(WalkStats stats, int loseOnLockIn = 0)
        {
            float guard = 420f;
            World1Flow flow = null;
            object lastLockIn = null;
            object lastHover = null;
            bool padsChecked = false;
            int lockInsStarted = 0;
            while (guard > 0f)
            {
                UnpauseEditorIfNeeded();
                var sceneName = SceneManager.GetActiveScene().name;
                if (sceneName == ShellScenes.WorldMap)
                {
                    // A node (or the intro) ended: its log is done; pick the next node on the map.
                    if (flow != null) stats.Log.AddRange(flow.Log);
                    flow = null;
                    yield return TapNextMapNode(stats);
                    guard -= FrameDt;
                    continue;
                }

                if (sceneName != ShellScenes.World1)
                {
                    Assert.Fail("left World 1 / the map during the walkthrough; now in " + sceneName);
                }

                var d = World1Director.Active;
                if (d == null || d.Flow == null || (flow != null && !ReferenceEquals(flow, d.Flow) && flow.State == World1FlowState.Done))
                {
                    guard -= FrameDt;
                    yield return null;
                    continue;
                }

                if (!ReferenceEquals(flow, d.Flow))
                {
                    if (flow != null) stats.Log.AddRange(flow.Log);
                    flow = d.Flow;
                }

                if (flow.State == World1FlowState.BattleRequested) break;
                if (flow.State == World1FlowState.Lost && loseOnLockIn > 0) break;
                switch (flow.State)
                {
                    case World1FlowState.Cutscene:
                        yield return WaitDebounce();
                        if (flow.State == World1FlowState.Cutscene) yield return Tap(d.ContinueTarget.gameObject, "full-screen continue target (cutscene)");
                        break;

                    case World1FlowState.LockInOutro:
                        yield return WaitDebounce();
                        if (flow.State == World1FlowState.LockInOutro)
                        {
                            var wonCard = d.StatusText == "LOCKED IN";
                            if (loseOnLockIn == 0) Assert.AreEqual("LOCKED IN", d.StatusText, "the card says LOCKED IN");
                            yield return Tap(d.ContinueTarget.gameObject, wonCard ? "full-screen continue target (LOCKED IN card)" : "full-screen continue target (LOCK-IN FAILED card)");
                            if (wonCard)
                            {
                                Assert.IsTrue(d.IsBannerShowing, "PAD N UNLOCKED banner is showing");
                                stats.UnlockBanners.Add(d.BannerText);
                            }

                            stats.PadsAfter = flow.Session.Comm.PadCount;
                        }

                        break;

                    case World1FlowState.GateApproach:
                        yield return WaitDebounce();
                        if (flow.State != World1FlowState.GateApproach) break;
                        if (d.ApproachShardButton != null && d.ApproachShardButton.gameObject.activeInHierarchy)
                        {
                            yield return Tap(d.ApproachShardButton.gameObject, "optional Gate approach shard");
                        }

                        yield return WaitDebounce();
                        if (flow.State == World1FlowState.GateApproach)
                        {
                            yield return Tap(d.ContinueTarget.gameObject, "full-screen continue target (Gate approach)");
                        }

                        break;

                    case World1FlowState.HoverRun:
                        if (!ReferenceEquals(lastHover, flow.HoverRun))
                        {
                            lastHover = flow.HoverRun;
                            stats.HoverRunsPlayed++;
                        }

                        yield return TapHoverCheckpoint(d, stats);
                        break;

                    case World1FlowState.LockIn:
                        if (!ReferenceEquals(lastLockIn, flow.LockIn))
                        {
                            lastLockIn = flow.LockIn;
                            padsChecked = false;
                            lockInsStarted++;
                            stats.PadsAtLockInStart.Add(flow.Session.Comm.PadCount);
                        }

                        if (d.IsLockInAwaitingPress)
                        {
                            if (!padsChecked)
                            {
                                padsChecked = true;
                                var live = new List<Button>();
                                foreach (var kv in d.PadButtons)
                                {
                                    if (kv.Value.gameObject.activeSelf) live.Add(kv.Value);
                                }

                                Assert.AreEqual(flow.Session.Comm.PadCount, live.Count, "exactly the unlocked pads are shown");
                                AssertControlsOnScreen(live, "lock-in pads");
                            }

                            var pad = d.ExpectedPad;
                            Assert.That(pad, Is.InRange(1, 8), "the expected pad is a real pad");
                            Assert.IsTrue(d.PadButtons[pad].gameObject.activeSelf, $"expected pad {pad} is shown");
                            if (loseOnLockIn > 0 && lockInsStarted == loseOnLockIn)
                            {
                                var wrong = 0;
                                foreach (var kv in d.PadButtons)
                                {
                                    if (kv.Value.gameObject.activeSelf && kv.Key != pad) { wrong = kv.Key; break; }
                                }

                                Assert.Greater(wrong, 0, "a wrong pad is on screen to miss the lock-in");
                                yield return Tap(d.PadButtons[wrong].gameObject, $"miss lock-in on Pad{wrong}");
                            }
                            else
                            {
                                yield return Tap(d.PadButtons[pad].gameObject, $"lock-in Pad{pad}");
                            }

                            stats.PadTaps++;
                        }
                        else
                        {
                            yield return null; // watching the pattern
                        }

                        break;

                    case World1FlowState.Lost:
                        if (loseOnLockIn > 0) { guard = 0f; break; }
                        Assert.Fail("World 1 lost unexpectedly");
                        break;

                    default:
                        yield return null;
                        break;
                }

                guard -= FrameDt;
            }

            Assert.IsNotNull(flow);
            if (loseOnLockIn == 0)
            {
                Assert.AreEqual(World1FlowState.BattleRequested, flow.State, "World 1 reached the Gate: " + string.Join(" > ", flow.Log));
            }
            else
            {
                Assert.AreEqual(World1FlowState.Lost, flow.State, "World 1 lost on the intended lock-in: " + string.Join(" > ", flow.Log));
            }

            stats.Log.AddRange(flow.Log);
        }

        private static IEnumerator DriveOpeningToHover(WalkStats stats)
        {
            float guard = 60f;
            while (guard > 0f)
            {
                var d = World1Director.Active;
                if (d == null || d.Flow == null)
                {
                    guard -= FrameDt;
                    yield return null;
                    continue;
                }

                if (d.Flow.State == World1FlowState.HoverRun)
                {
                    stats.Log.AddRange(d.Flow.Log);
                    yield break;
                }

                if (d.Flow.State == World1FlowState.Cutscene)
                {
                    yield return WaitDebounce();
                    if (d.Flow.State == World1FlowState.Cutscene)
                        yield return Tap(d.ContinueTarget.gameObject, "full-screen continue target (opening)");
                }
                else
                {
                    yield return null;
                }

                guard -= FrameDt;
            }

            Assert.Fail("did not reach the restarted hover section");
        }

        private static IEnumerator TapHoverCheckpoint(World1Director d, WalkStats stats)
        {
            var run = d.Flow.HoverRun;
            Assert.IsNotNull(run);
            Assert.IsTrue(run.IsRunning);
            Assert.AreEqual(3, run.Lanes, "3 movement lanes");
            var overlay = new[] { d.HoverLeftButton, d.HoverRightButton, d.HoverJumpButton, d.HoverDuckButton };
            foreach (var b in overlay) Assert.IsNotNull(b, "hover overlay button");
            AssertControlsOnScreen(overlay, "hover overlay");

            // Director.Update already advances the run with unscaledDeltaTime. An extra
            // 0.12s Tick every yield overshoots the whole track at batchmode frame rates
            // and misses every shard. Only pump if the editor clock is frozen, and never
            // jump past the next cue (or the finish) so overlay taps can land.
            var cue = run.NextCue();
            if (cue != null && run.Distance + 0.5f >= cue.Z)
            {
                Button btn;
                switch (cue.Action)
                {
                    case HoverSteer.Left: btn = d.HoverLeftButton; break;
                    case HoverSteer.Right: btn = d.HoverRightButton; break;
                    case HoverSteer.Jump: btn = d.HoverJumpButton; break;
                    default: btn = d.HoverDuckButton; break;
                }

                yield return Tap(btn.gameObject, "hover " + cue.Action);
                run.ConsumeCue(cue);
                stats.LaneTaps++;
            }

            if (d.Flow.State == World1FlowState.HoverRun && d.Flow.HoverRun != null && d.Flow.HoverRun.IsRunning)
            {
                var live = d.Flow.HoverRun;
                if (Time.unscaledDeltaTime <= 0.00001f)
                {
                    float step = 0.02f;
                    var next = live.NextCue();
                    if (next != null)
                    {
                        float toCue = (next.Z - 0.25f - live.Distance) / Mathf.Max(0.01f, live.Speed);
                        if (toCue > 0f) step = Mathf.Min(step, toCue);
                    }
                    else
                    {
                        float toEnd = (live.EndZ - 0.05f - live.Distance) / Mathf.Max(0.01f, live.Speed);
                        if (toEnd > 0f) step = Mathf.Min(step, toEnd);
                    }

                    live.Tick(step);
                    if (d.HoverView != null) d.HoverView.Tick(step);
                }
            }

            yield return null;
        }

        private static IEnumerator DriveGate(bool win, GateStats stats)
        {
            float wait = 8f;
            while (GateDroneEncounter.Active == null && wait > 0f)
            {
                wait -= FrameDt;
                yield return null;
            }

            var enc = GateDroneEncounter.Active;
            Assert.IsNotNull(enc, "Gate encounter in Adventure_Puzzle");
            float guard = 240f;
            while (enc != null && enc.Host != null && !enc.Host.IsFinished && guard > 0f)
            {
                var presenter = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                if (presenter != null && presenter.IsCuePlaying)
                {
                    // CuePlayer's 0.25s debounce is unscaled real time. Three frames is
                    // not enough at batchmode frame rates; wait the real debounce then tap.
                    yield return WaitRealtime(CuePlayer.DefaultInputDebounceSec + 0.05f);
                    GameObject target = null;
                    foreach (var img in Object.FindObjectsByType<Image>(FindObjectsSortMode.None))
                    {
                        // Only a cue that is Playing or Holding makes its full-screen target raycastable.
                        if (img.name == CuePlayer.TapTargetName && img.raycastTarget) target = img.gameObject;
                    }

                    if (target != null)
                    {
                        yield return Tap(target, "full-screen cue tap target");
                        stats.CueTaps++;
                    }

                    guard -= FrameDt;
                    continue;
                }

                if (enc.IsHackWaitingForInput) stats.SawHack = true;
                if (enc.Core != null && enc.TryGetExpectedPad(out var tile) && enc.PadView != null)
                {
                    var press = tile;
                    if (!win) press = tile == 9 ? 1 : tile + 1;
                    Assert.IsTrue(enc.PadView.Buttons.ContainsKey(press), "keypad button " + press);
                    var btn = enc.PadView.Buttons[press];
                    var size = ((RectTransform)btn.transform).rect;
                    Assert.Greater(size.width, 110f, "Gate pad buttons are bigger than the old 110");
                    yield return Tap(btn.gameObject, $"Gate pad button {press}");
                    stats.PadTaps++;
                }
                else
                {
                    yield return null;
                }

                guard -= FrameDt;
            }

            Assert.IsNotNull(enc);
            var why = enc.Host == null ? "host missing" : "host.IsFinished=false";
            if (enc.Host != null && !enc.Host.IsFinished)
            {
                var p = Object.FindFirstObjectByType<StoryboardBattlePresenter>();
                why += $" cue={p != null && p.IsCuePlaying} cueId={(p != null ? p.ActiveCueId : null)} pads={stats.PadTaps} cues={stats.CueTaps} hack={stats.SawHack} guard={guard:0.0}";
            }
            Assert.IsTrue(enc.Host != null && enc.Host.IsFinished, "the Gate finished: " + why);
            yield return null;
        }

        private static IEnumerator WaitForScene(string name, float timeout)
        {
            float t = timeout;
            while (SceneManager.GetActiveScene().name != name && t > 0f)
            {
                t -= FrameDt;
                yield return null;
            }

            yield return null;
        }
    }
}
