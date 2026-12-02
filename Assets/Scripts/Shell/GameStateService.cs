using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonRecall.Shell
{
    public enum GameState
    {
        Boot,
        MainMenu,
        Battle,
        Paused,
        Results,
        World,
        Map
    }

    /// <summary>
    /// Persistent scene router and Adventure game-state owner.
    /// Exactly one instance (DontDestroyOnLoad while playing). Adventure is the only mode.
    /// </summary>
    public class GameStateService : MonoBehaviour
    {
        public const string ObjectName = "GameStateService";

        private static GameStateService _instance;
        private static bool _bootstrapped;

        private Canvas _fadeCanvas;
        private CanvasGroup _fadeGroup;
        private Coroutine _fadeRoutine;
        private GameState _stateBeforePause = GameState.MainMenu;
        private bool _loading;

        public static GameStateService Instance
        {
            get
            {
                if (_instance == null)
                {
                    Ensure();
                }

                return _instance;
            }
        }

        public GameState State { get; private set; } = GameState.Boot;
        public bool IsPaused => State == GameState.Paused;
        public bool IsLoading => _loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            Ensure();
        }

        public static GameStateService Ensure()
        {
            if (_instance != null) return _instance;

            var existing = Object.FindFirstObjectByType<GameStateService>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject(ObjectName);
            _instance = go.AddComponent<GameStateService>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Debug.LogWarning("[GameStateService] Duplicate destroyed — singleton enforced");
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (!_bootstrapped)
            {
                _bootstrapped = true;
                SyncStateFromActiveScene(immediate: true);
                Debug.Log("[GameStateService] Bootstrapped");
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public void GoTitle(bool fade = true) => LoadRouted(ShellScenes.Title, GameState.MainMenu, fade);

        public void GoBattle(bool fade = true) => LoadRouted(ShellScenes.Battle, GameState.Battle, fade);

        /// <summary>World 1 (intro, hover runs, lock-ins, mentor) before the Gate.</summary>
        public void GoWorld(bool fade = true) => LoadRouted(ShellScenes.World1, GameState.World, fade);

        /// <summary>The current world's map (Adventure_WorldMap): node select between World 1 node runs.</summary>
        public void GoMap(bool fade = true) => LoadRouted(ShellScenes.WorldMap, GameState.Map, fade);

        public void GoResults(bool fade = true) => LoadRouted(ShellScenes.Results, GameState.Results, fade);

        public void Pause()
        {
            if (State == GameState.Paused) return;
            if (State != GameState.Battle) return;
            _stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = _stateBeforePause;
            if (Time.timeScale <= 0f) Time.timeScale = 1f;
        }

        public void SyncStateFromActiveScene(bool immediate = false)
        {
            string name = SceneManager.GetActiveScene().name;
            if (name == ShellScenes.Title) State = GameState.MainMenu;
            else if (name == ShellScenes.Battle) State = GameState.Battle;
            else if (name == ShellScenes.Results) State = GameState.Results;
            else if (name == ShellScenes.World1) State = GameState.World;
            else if (name == ShellScenes.WorldMap) State = GameState.Map;
            else State = GameState.Boot;

            if (immediate && Time.timeScale <= 0f && State != GameState.Paused)
            {
                Time.timeScale = 1f;
            }
        }

        private void LoadRouted(string sceneName, GameState next, bool fade)
        {
            if (State == GameState.Paused) Resume();
            LoadSceneInternal(sceneName, next, fade);
        }

        private void LoadSceneInternal(string sceneName, GameState next, bool fade)
        {
            if (!Application.isPlaying)
            {
                State = next;
                return;
            }

            // Non-fade loads always win (editor harnesses / click recovery). Cancel a stuck fade.
            if (!fade)
            {
                if (_fadeRoutine != null)
                {
                    StopCoroutine(_fadeRoutine);
                    _fadeRoutine = null;
                }
                _loading = false;
                DisarmFadeRaycasts();
                if (_fadeGroup != null) _fadeGroup.alpha = 0f;
                State = next;
                SceneManager.LoadScene(sceneName);
                return;
            }

            if (_loading) return;

            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeAndLoad(sceneName, next));
        }

        private IEnumerator FadeAndLoad(string sceneName, GameState next)
        {
            _loading = true;
            EnsureFadeOverlay();
            yield return Fade(0f, 1f, 0.2f);
            State = next;
            var op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone) yield return null;
            SyncStateFromActiveScene();
            yield return Fade(1f, 0f, 0.25f);
            _loading = false;
            _fadeRoutine = null;
        }

        private void EnsureFadeOverlay()
        {
            if (_fadeGroup != null) return;

            var canvasGo = new GameObject("SceneFadeCanvas");
            canvasGo.transform.SetParent(transform, false);
            _fadeCanvas = canvasGo.AddComponent<Canvas>();
            _fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fadeCanvas.sortingOrder = BattleLayerStack.Fade;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            var imgGo = new GameObject("Fade");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = imgGo.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = true;
            _fadeGroup = imgGo.AddComponent<CanvasGroup>();
            _fadeGroup.alpha = 0f;
            _fadeGroup.blocksRaycasts = false;
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            EnsureFadeOverlay();
            SetFadeRaycastBlocking(true);
            float t = 0f;
            _fadeGroup.alpha = from;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                _fadeGroup.alpha = Mathf.Lerp(from, to, duration <= 0f ? 1f : t / duration);
                yield return null;
            }

            _fadeGroup.alpha = to;
            if (to > 0.01f) SetFadeRaycastBlocking(true);
            else DisarmFadeRaycasts();
        }

        /// <summary>
        /// SceneFadeCanvas sits at sort order 5000. After a route fade it must not keep
        /// eating UI clicks on Title/Results — disable raycasts entirely when idle.
        /// </summary>
        public void DisarmFadeRaycasts()
        {
            SetFadeRaycastBlocking(false);
        }

        private void SetFadeRaycastBlocking(bool block)
        {
            EnsureFadeOverlay();
            if (_fadeGroup != null)
            {
                _fadeGroup.blocksRaycasts = block;
                _fadeGroup.interactable = block;
            }

            if (_fadeCanvas != null)
            {
                var raycaster = _fadeCanvas.GetComponent<GraphicRaycaster>();
                if (raycaster != null) raycaster.enabled = block;
                var img = _fadeCanvas.GetComponentInChildren<Image>(true);
                if (img != null) img.raycastTarget = block;
            }
        }

        /// <summary>EditMode / tests helper.</summary>
        public static void ResetForTests()
        {
            _bootstrapped = false;
            if (_instance != null)
            {
                if (Application.isPlaying) Object.Destroy(_instance.gameObject);
                else Object.DestroyImmediate(_instance.gameObject);
                _instance = null;
            }
        }
    }
}
