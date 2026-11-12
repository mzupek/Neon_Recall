using UnityEngine;
using NeonRecall.Game.Modes;

namespace NeonRecall.Shell
{
    /// <summary>
    /// Owns the active battle session inside Adventure_Puzzle and routes
    /// win/loss exclusively through GameFlowManager → Results.
    /// </summary>
    public class ShellBattleHost : MonoBehaviour
    {
        private ShellHud _hud;
        private ShellPauseMenu _pause;
        private PadInput _padInput;
        private IBattleSession _session;
        private bool _finished;

        public ShellHud Hud => _hud;
        public ShellPauseMenu PauseMenu => _pause;
        public bool IsFinished => _finished;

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

        public void ReportLoss()
        {
            if (_finished) return;
            _finished = true;
            _padInput?.SetInputEnabled(false);
            _session?.End();
            Debug.Log("[ShellBattleHost] Loss → Results");
            GameFlowManager.Instance.CompleteEncounter(false);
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
