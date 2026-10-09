using NeonRecall.Core;
using NeonRecall.Game.Modes;
using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// In-game pause: shows a pause button during active runs and a pause menu
    /// (Resume / Quit to Menu) on top of everything. Also auto-pauses when the
    /// app goes to the background (e.g. incoming phone call).
    /// Entirely runtime-built - no scene wiring required.
    /// </summary>
    public class PauseController : MonoBehaviour
    {
        private const int CanvasSortingOrder = 150;

        private GameObject _pauseButtonRoot;
        private GameObject _pausePanel;
        private GameStateManager _gameStateManager;
        private GameModeController _gameModeController;

        // True only when the pause menu should be showing (pause initiated here,
        // not by other systems that also use the Paused state, e.g. reward flow).
        private bool _menuPauseActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("PauseController");
            go.AddComponent<PauseController>();
        }

        private void Awake()
        {
            _gameStateManager = GameStateManager.Instance;
            _gameModeController = FindObjectOfType<GameModeController>(true);

            BuildUI();

            EventBus.OnRunStatusChanged += HandleRunStatusChanged;
            EventBus.OnGameResumed += HandleGameResumed;
        }

        private void OnDestroy()
        {
            EventBus.OnRunStatusChanged -= HandleRunStatusChanged;
            EventBus.OnGameResumed -= HandleGameResumed;
        }

        private void OnApplicationPause(bool paused)
        {
            // Incoming call / app backgrounded: pause automatically so the player
            // doesn't lose the run mid-sequence.
            if (paused)
            {
                TryPause();
            }
        }

        // ------------------------------------------------------------------ //
        //  Pause / resume logic
        // ------------------------------------------------------------------ //

        private void TryPause()
        {
            if (_gameStateManager == null || _gameStateManager.CurrentState != GameState.Playing)
            {
                return;
            }

            _gameStateManager.PauseGame();
            AudioListener.pause = true;
            _menuPauseActive = true;

            // Self-heal: scene-wide button sweeps (e.g. menu hide/show logic) must
            // never leave Resume/Quit deactivated inside the panel.
            foreach (Transform child in _pausePanel.transform)
            {
                child.gameObject.SetActive(true);
            }

            _pausePanel.SetActive(true);
        }

        private void ResumeFromMenu()
        {
            AudioListener.pause = false;
            _menuPauseActive = false;
            _pausePanel.SetActive(false);

            if (_gameStateManager != null)
            {
                _gameStateManager.ResumeGame();
            }
        }

        private void QuitToMenu()
        {
            // Restore time/audio before tearing the run down.
            AudioListener.pause = false;
            _menuPauseActive = false;
            _pausePanel.SetActive(false);

            if (_gameStateManager != null)
            {
                _gameStateManager.ResumeGame();
            }

            if (_gameModeController == null)
            {
                // Include inactive objects: scene-wide hide/show sweeps must not be
                // able to make the quit path lose the controller.
                _gameModeController = FindObjectOfType<GameModeController>(true);
            }
            if (_gameModeController != null && !_gameModeController.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("[PauseController] GameModeController object was inactive - reactivating it to quit.");
                _gameModeController.gameObject.SetActive(true);
            }

            if (_gameModeController == null)
            {
                // Last resort: never leave the player stuck in a dead run. Force the
                // state machine back to the menu so the game stays playable.
                Debug.LogError("[PauseController] GameModeController not found - forcing state back to Menu.");
                RunController orphanRun = FindObjectOfType<RunController>(true);
                if (orphanRun != null)
                {
                    orphanRun.SetStatus(RunStatus.NotStarted);
                }
                if (_gameStateManager != null)
                {
                    _gameStateManager.ChangeState(GameState.Menu);
                }
                return;
            }

            RunController currentRun = _gameModeController.CurrentRun;
            if (currentRun != null)
            {
                currentRun.SetStatus(RunStatus.NotStarted);
            }

            _gameModeController.EndRun();
            _gameModeController.ShowDifficultyButtons();
        }

        private void HandleRunStatusChanged(RunStatus status)
        {
            bool runActive = status == RunStatus.Active || status == RunStatus.Paused;
            _pauseButtonRoot.SetActive(runActive);

            if (!runActive && _menuPauseActive)
            {
                // Run ended while paused (shouldn't normally happen) - clean up.
                AudioListener.pause = false;
                _menuPauseActive = false;
                _pausePanel.SetActive(false);
            }
        }

        private void HandleGameResumed()
        {
            // Another system resumed the game (e.g. reward flow force-resume).
            if (_menuPauseActive)
            {
                AudioListener.pause = false;
                _menuPauseActive = false;
            }
            _pausePanel.SetActive(false);
        }

        // ------------------------------------------------------------------ //
        //  Runtime UI construction
        // ------------------------------------------------------------------ //

        private void BuildUI()
        {
            // Own overlay canvas so the menu renders above the HUD.
            var canvasGo = new GameObject("PauseCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Safe-area wrapper so the button clears notches / home indicator.
            var safeGo = new GameObject("SafeArea", typeof(RectTransform));
            var safeRect = (RectTransform)safeGo.transform;
            safeRect.SetParent(canvasGo.transform, false);
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = Vector2.zero;
            safeRect.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaHandler>();

            BuildPauseButton(safeRect);
            BuildPausePanel((RectTransform)canvasGo.transform);
        }

        private void BuildPauseButton(RectTransform parent)
        {
            _pauseButtonRoot = new GameObject("PauseButton", typeof(RectTransform));
            var rect = (RectTransform)_pauseButtonRoot.transform;
            rect.SetParent(parent, false);
            // Bottom-right corner, to the right of the HUD's QuitButton.
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(-70f, 80f);
            rect.sizeDelta = new Vector2(90f, 75f);

            var bg = _pauseButtonRoot.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f);

            var button = _pauseButtonRoot.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(TryPause);

            CreateLabel(rect, "Icon", "II", 40f, new Color(0.9f, 0.95f, 1f, 0.95f));

            _pauseButtonRoot.SetActive(false); // Hidden until a run is active.
        }

        private void BuildPausePanel(RectTransform canvasRect)
        {
            _pausePanel = new GameObject("PausePanel", typeof(RectTransform));
            var panelRect = (RectTransform)_pausePanel.transform;
            panelRect.SetParent(canvasRect, false);
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;

            // Full-screen dim that also blocks taps from reaching the game.
            var dim = _pausePanel.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0.03f, 0.88f);

            CreateLabel(panelRect, "Title", "PAUSED", 96f, new Color(0f, 1f, 1f, 1f),
                anchoredY: 160f);

            CreateMenuButton(panelRect, "ResumeButton", "RESUME",
                new Color(0.1f, 0.8f, 0.4f, 0.9f), -20f, ResumeFromMenu);
            CreateMenuButton(panelRect, "QuitButton", "QUIT TO MENU",
                new Color(0.85f, 0.25f, 0.35f, 0.9f), -140f, QuitToMenu);

            _pausePanel.SetActive(false);
        }

        private static void CreateMenuButton(RectTransform parent, string name, string label,
            Color color, float anchoredY, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, anchoredY);
            rect.sizeDelta = new Vector2(420f, 90f);

            var bg = go.AddComponent<Image>();
            bg.color = color;

            var button = go.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(onClick);

            CreateLabel(rect, "Label", label, 40f, Color.white);
        }

        private static TMP_Text CreateLabel(RectTransform parent, string name, string content,
            float fontSize, Color color, float anchoredY = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, anchoredY);
            rect.sizeDelta = new Vector2(800f, fontSize * 1.4f);

            var text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.raycastTarget = false;
            return text;
        }
    }
}
