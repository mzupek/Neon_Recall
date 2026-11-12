using UnityEngine;
using UnityEngine.UI;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
using TMPro;
#endif

namespace NeonRecall.Shell
{
    /// <summary>
    /// Temporary Adventure battle: debug Win/Loss paths plus a 3x3 pad that
    /// accepts mouse/touch and keyboard 1–9. Replaced by GateHack in Phases 1–5.
    /// </summary>
    public class StubBattleSession : MonoBehaviour, IBattleSession
    {
        private ShellBattleHost _host;
        private ShellHud _hud;
        private int _heroHp = 100;
        private int _locksOpened;
        private Image[] _padButtons = new Image[9];
        private bool _started;

        public static StubBattleSession Create(ShellBattleHost host)
        {
            var go = new GameObject("StubBattleSession");
            go.transform.SetParent(host.transform, false);
            var stub = go.AddComponent<StubBattleSession>();
            stub._host = host;
            return stub;
        }

        public void Begin()
        {
            _started = true;
            _hud = _host.Hud;
            _hud.SetHeroHp(_heroHp, 100);
            _hud.SetLocksOpened(_locksOpened);
            _hud.SetRound(1, 3);
            _hud.ShowCallout("WATCH");
            BuildDebugUi();
            BuildStubPad();
            Debug.Log("[StubBattleSession] Begun — use WIN / LOSE or pad 1-9");
        }

        public void Tick() { }

        public void OnPadPressed(int buttonNumber)
        {
            if (!_started) return;
            int index = buttonNumber - 1;
            if (index < 0 || index >= _padButtons.Length) return;
            FlashPad(index);
            _hud.ShowCallout($"PAD {buttonNumber}");
        }

        public void End()
        {
            _started = false;
        }

        private void BuildDebugUi()
        {
            var canvas = GameObject.Find("BattleCanvas")?.GetComponent<Canvas>();
            if (canvas == null) return;

            var panel = new GameObject("StubDebugPanel");
            panel.transform.SetParent(canvas.transform, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0, 40);
            rt.sizeDelta = new Vector2(520, 80);

            CreateDebugButton(panel.transform, "WinButton", "DEBUG WIN", new Vector2(-120, 0), () =>
            {
                _locksOpened = 3;
                _hud.SetLocksOpened(_locksOpened);
                _hud.ShowCallout("VICTORY");
                _host.ReportWin();
            });

            CreateDebugButton(panel.transform, "LoseButton", "DEBUG LOSE", new Vector2(120, 0), () =>
            {
                _heroHp = 0;
                _hud.SetHeroHp(_heroHp, 100);
                _hud.ShowCallout("DEFEATED");
                _host.ReportLoss();
            });
        }

        private void BuildStubPad()
        {
            var canvas = GameObject.Find("BattleCanvas")?.GetComponent<Canvas>();
            if (canvas == null) return;

            var pad = new GameObject("StubPad");
            pad.transform.SetParent(canvas.transform, false);
            var rt = pad.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(300, 300);
            rt.anchoredPosition = new Vector2(0, -40);

            for (int i = 0; i < 9; i++)
            {
                int number = i + 1;
                var cell = new GameObject($"Pad_{number}");
                cell.transform.SetParent(pad.transform, false);
                var crt = cell.AddComponent<RectTransform>();
                int row = 2 - (i / 3);
                int col = i % 3;
                crt.anchorMin = new Vector2(0.5f, 0.5f);
                crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.sizeDelta = new Vector2(84, 84);
                crt.anchoredPosition = new Vector2((col - 1) * 96f, (row - 1) * 96f);

                var img = cell.AddComponent<Image>();
                img.color = new Color(0.12f, 0.18f, 0.28f, 0.95f);
                _padButtons[i] = img;

                var btn = cell.AddComponent<Button>();
                btn.targetGraphic = img;
                int captured = number;
                btn.onClick.AddListener(() => OnPadPressed(captured));

                CreatePadLabel(cell.transform, number.ToString());
            }
        }

        private void FlashPad(int index)
        {
            if (_padButtons[index] == null) return;
            _padButtons[index].color = new Color(0.2f, 0.95f, 1f, 1f);
            StartCoroutine(RestorePadColor(index));
        }

        private System.Collections.IEnumerator RestorePadColor(int index)
        {
            yield return new WaitForSeconds(0.15f);
            if (_padButtons[index] != null)
            {
                _padButtons[index].color = new Color(0.12f, 0.18f, 0.28f, 0.95f);
            }
        }

        private static void CreateDebugButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200, 56);
            rt.anchoredPosition = pos;
            var img = obj.AddComponent<Image>();
            img.color = name.Contains("Win")
                ? new Color(0.1f, 0.55f, 0.3f, 0.95f)
                : new Color(0.55f, 0.15f, 0.2f, 0.95f);
            var btn = obj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            CreatePadLabel(obj.transform, label);
        }

        private static void CreatePadLabel(Transform parent, string text)
        {
            var obj = new GameObject("Label");
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
#if TMP_PRESENT || UNITY_TEXTMESHPRO
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 22;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
#else
            var label = obj.AddComponent<Text>();
            label.text = text;
            label.fontSize = 22;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#endif
        }
    }
}
