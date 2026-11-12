using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NeonRecall.UI
{
    /// <summary>
    /// Displays adventure results screen with Retry and Title buttons.
    /// Runtime-resilient: auto-finds or creates all UI elements.
    /// </summary>
    public class ResultsController : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshProUGUI _scoreText;
        [SerializeField] private TextMeshProUGUI _hpText;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _titleButton;
        
        private void Start()
        {
            // Auto-find or create all UI elements
            SetupUI();
            
            // Display results
            DisplayResults();
            
            // Wire buttons
            WireButtons();
        }
        
        private void SetupUI()
        {
            // Find or create Canvas
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                Debug.Log("[ResultsController] No Canvas found, creating...");
                GameObject canvasObj = new GameObject("Canvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.AddComponent<CanvasScaler>();
                canvasObj.AddComponent<GraphicRaycaster>();
            }
            
            // Ensure EventSystem exists
            UnityEngine.EventSystems.EventSystem eventSystem = FindObjectOfType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem == null)
            {
                Debug.Log("[ResultsController] No EventSystem found, creating...");
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
            
            // Prefer authored scene labels (Title / Score / HP) — avoid duplicate TitleText overlays.
            if (_titleText == null)
            {
                _titleText = FindLabel(canvas.transform, "TitleText", "Title");
            }
            if (_titleText == null)
            {
                Debug.Log("[ResultsController] Creating title text at runtime");
                _titleText = CreateText("TitleText", canvas.transform, new Vector2(0, 200), 48);
            }

            if (_scoreText == null)
            {
                _scoreText = FindLabel(canvas.transform, "ScoreText", "Score");
            }
            if (_scoreText == null)
            {
                Debug.Log("[ResultsController] Creating score text at runtime");
                _scoreText = CreateText("ScoreText", canvas.transform, new Vector2(0, 50), 32);
            }

            if (_hpText == null)
            {
                _hpText = FindLabel(canvas.transform, "HPText", "HP");
            }
            if (_hpText == null)
            {
                Debug.Log("[ResultsController] Creating HP text at runtime");
                _hpText = CreateText("HPText", canvas.transform, new Vector2(0, 0), 32);
            }

            DestroyDuplicateLabels(canvas.transform, _titleText, _scoreText, _hpText);
            
            // Find or create Retry button
            if (_retryButton == null)
            {
                _retryButton = GameObject.Find("RetryButton")?.GetComponent<Button>();
            }
            
            if (_retryButton == null)
            {
                Debug.Log("[ResultsController] Creating Retry button at runtime");
                _retryButton = CreateButton("RetryButton", canvas.transform, new Vector2(0, -150), "RETRY");
            }
            
            // Find or create Title button
            if (_titleButton == null)
            {
                _titleButton = GameObject.Find("TitleButton")?.GetComponent<Button>();
            }
            
            if (_titleButton == null)
            {
                Debug.Log("[ResultsController] Creating Quit button at runtime");
                _titleButton = CreateButton("TitleButton", canvas.transform, new Vector2(0, -220), "QUIT");
            }
            else
            {
                // Shell: Results Quit returns to Title.
                var label = _titleButton.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null && (label.text == "TITLE" || string.IsNullOrEmpty(label.text)))
                {
                    label.text = "QUIT";
                }
            }
            
            Debug.Log("[ResultsController] UI setup complete");
        }
        
        private static TextMeshProUGUI FindLabel(Transform root, params string[] names)
        {
            foreach (var name in names)
            {
                var direct = GameObject.Find(name)?.GetComponent<TextMeshProUGUI>();
                if (direct != null) return direct;
            }

            if (root == null) return null;
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null) continue;
                foreach (var name in names)
                {
                    if (tmp.gameObject.name == name) return tmp;
                }
            }
            return null;
        }

        private static void DestroyDuplicateLabels(Transform root, params TextMeshProUGUI[] keep)
        {
            if (root == null) return;
            var keepSet = new System.Collections.Generic.HashSet<TextMeshProUGUI>(keep);
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null || keepSet.Contains(tmp)) continue;
                string n = tmp.gameObject.name;
                bool duplicateName =
                    n == "TitleText" || n == "Title" ||
                    n == "ScoreText" || n == "Score" ||
                    n == "HPText" || n == "HP";
                if (!duplicateName) continue;
                // Extra copy of the same role as a kept label.
                bool sameRole = false;
                foreach (var k in keep)
                {
                    if (k == null) continue;
                    if (RolesMatch(k.gameObject.name, n)) { sameRole = true; break; }
                }
                if (sameRole)
                {
                    Debug.Log($"[ResultsController] Removing duplicate label {n}");
                    Object.Destroy(tmp.gameObject);
                }
            }
        }

        private static bool RolesMatch(string a, string b)
        {
            string na = NormalizeRole(a);
            string nb = NormalizeRole(b);
            return na == nb;
        }

        private static string NormalizeRole(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = name.Replace("Text", "");
            return name.ToLowerInvariant();
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, Vector2 position, float fontSize)
        {
            GameObject textObj = new GameObject(name);
            textObj.transform.SetParent(parent, false);
            
            RectTransform rt = textObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(600, fontSize + 20);
            
            TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            
            // Try to load LegacyRuntime font
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null)
            {
                text.font = font;
            }
            
            return text;
        }
        
        private Button CreateButton(string name, Transform parent, Vector2 position, string labelText)
        {
            GameObject buttonObj = new GameObject(name);
            buttonObj.transform.SetParent(parent, false);
            
            RectTransform rt = buttonObj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(200, 50);
            
            Image img = buttonObj.AddComponent<Image>();
            img.color = new Color(0.1f, 0.3f, 0.5f, 0.8f);
            img.raycastTarget = true;
            
            Button btn = buttonObj.AddComponent<Button>();
            btn.targetGraphic = img;
            
            // Add label
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(buttonObj.transform, false);
            
            RectTransform labelRt = labelObj.AddComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            
            TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = labelText;
            label.fontSize = 18;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            
            return btn;
        }
        
        private void DisplayResults()
        {
            var flow = Game.Modes.GameFlowManager.Instance;
            
            if (flow == null)
            {
                Debug.LogError("[ResultsController] GameFlowManager instance is null!");
                if (_titleText != null)
                {
                    _titleText.text = "GAME OVER";
                    _titleText.color = Color.red;
                }
                return;
            }
            
            bool victory = flow.LastBattleWon == true;
            
            if (_titleText != null)
            {
                _titleText.text = victory ? "VICTORY" : "GAME OVER";
                _titleText.color = victory ? Color.cyan : Color.red;
            }
            
            if (_scoreText != null)
            {
                _scoreText.text = $"SCORE: {flow.Score}";
            }
            
            if (_hpText != null)
            {
                _hpText.text = $"HP: {flow.PlayerHP} / {flow.PlayerMaxHP}";
                _hpText.color = flow.PlayerHP > flow.PlayerMaxHP * 0.5f ? Color.green : Color.yellow;
            }
            
            Debug.Log($"[ResultsController] Displayed results: {(victory ? "VICTORY" : "DEFEAT")}, Score={flow.Score}, HP={flow.PlayerHP}");
        }
        
        private void WireButtons()
        {
            var flow = Game.Modes.GameFlowManager.Instance;
            
            if (flow == null)
            {
                Debug.LogError("[ResultsController] GameFlowManager instance is null! Cannot wire buttons.");
                return;
            }
            
            if (_retryButton != null)
            {
                _retryButton.onClick.RemoveAllListeners();
                _retryButton.onClick.AddListener(() => flow.RetryAdventure());
                Debug.Log("[ResultsController] Retry button wired");
            }
            else
            {
                Debug.LogError("[ResultsController] _retryButton still null after setup!");
            }
            
            if (_titleButton != null)
            {
                _titleButton.onClick.RemoveAllListeners();
                _titleButton.onClick.AddListener(() => flow.ReturnToTitle());
                Debug.Log("[ResultsController] Title button wired");
            }
            else
            {
                Debug.LogError("[ResultsController] _titleButton still null after setup!");
            }
        }
    }
}
