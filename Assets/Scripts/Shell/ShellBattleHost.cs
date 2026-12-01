using UnityEngine;
using NeonRecall.Game.Modes;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Owns the active battle session inside Adventure_Puzzle.
    /// Win → GameFlowManager → Results. Loss (Adventure) → continue screen: Continue goes back to the
    /// world start keeping everything earned; Quit goes to the map (Title until the map exists).
    /// The shell battle is always Adventure; Classic never runs here and keeps its own game over.
    /// </summary>
    public class ShellBattleHost : MonoBehaviour
    {
        private ShellHud _hud;
        private ShellPauseMenu _pause;
        private PadInput _padInput;
        private IBattleSession _session;
        private bool _finished;
        private ShellContinueScreen _continue;

        public ShellHud Hud => _hud;
        public ShellPauseMenu PauseMenu => _pause;
        public bool IsFinished => _finished;

        /// <summary>The continue screen, once a loss has shown it (null before).</summary>
        public ShellContinueScreen ContinueScreen => _continue;

        public static ShellBattleHost Ensure()
        {
            var existing = FindFirstObjectByType<ShellBattleHost>();
            if (existing != null) return existing;
            var go = new GameObject("ShellBattleHost");
            return go.AddComponent<ShellBattleHost>();
        }

        public PadInput PadInput => _padInput;

        public void Boot(IBattleSession session)
        {
            AudioVolumeService.EnsureLoaded();
            EnsureEventSystem();
            InputContextService.SetContext(InputContext.Battle);
            GameStateService.Ensure().SyncStateFromActiveScene();

            _hud = ShellHud.Create();
            _pause = ShellPauseMenu.Create();
            _padInput = gameObject.GetComponent<PadInput>();
            if (_padInput == null) _padInput = gameObject.AddComponent<ShellPadInput>();
            _padInput.OnPausePressed.AddListener(() =>
            {
                _pause.Toggle();
                _padInput.SetInputEnabled(!_pause.IsPaused);
            });
            _padInput.OnPadPressed.AddListener(OnPadPressed);
            if (_hud.PauseButton != null)
            {
                _hud.PauseButton.onClick.AddListener(() =>
                {
                    _pause.Toggle();
                    _padInput.SetInputEnabled(!_pause.IsPaused);
                });
            }

            _session = session;
            _finished = false;
            _session?.Begin();
        }

        private void Update()
        {
            if (_finished) return;
            if (_pause != null && _pause.IsPaused) return;
            _session?.Tick();
        }

        private void OnPadPressed(int button)
        {
            if (_finished) return;
            if (_pause != null && _pause.IsPaused) return;
            if (_padInput != null && !_padInput.IsEnabled) return;
            _session?.OnPadPressed(button);
        }

        public void ReportWin()
        {
            if (_finished) return;
            _finished = true;
            _padInput?.SetInputEnabled(false);
            _session?.End();
            Debug.Log("[ShellBattleHost] Win → Results");
            GameFlowManager.Instance.CompleteEncounter(true);
        }

        /// <summary>
        /// Adventure loss at 0 life: show the continue screen (Continue to world start, or Quit to map).
        /// Replaces the old loss → Results (Retry) route. No paid continues; unlimited.
        /// </summary>
        public void ReportLoss()
        {
            if (_finished) return;
            _finished = true;
            _padInput?.SetInputEnabled(false);
            _session?.End();
            GameFlowManager.Instance.RecordEncounterLoss();
            Debug.Log("[ShellBattleHost] Loss → continue screen (Adventure: continue to world start)");
            if (_continue == null) _continue = ShellContinueScreen.Create();
            _continue.Show();
        }

        /// <summary>Classic-style game over (continuePolicy gameOver). Not used by the Adventure shell today.</summary>
        public void ReportGameOver()
        {
            if (_finished) return;
            _finished = true;
            _padInput?.SetInputEnabled(false);
            _session?.End();
            Debug.Log("[ShellBattleHost] Game over → Results");
            GameFlowManager.Instance.CompleteEncounter(false);
        }

        /// <summary>World-start replay reached an encounter already won: it is not refought.</summary>
        public void ReportAlreadyCleared()
        {
            if (_finished) return;
            _finished = true;
            _padInput?.SetInputEnabled(false);
            Debug.Log("[ShellBattleHost] Encounter already cleared → Results (not refought)");
            GameStateService.Instance.GoResults(fade: true);
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        private void OnDestroy()
        {
            _session?.End();
        }
    }
}
