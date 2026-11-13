using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NeonRecall.IndieForge;
using NeonRecall.Shell.GateHack;

namespace NeonRecall.Shell.Framework
{
    /// <summary>
    /// Terminal-style story / how-to cards + READY/SET/HACK countdown for Gate Drone.
    /// Story/how-to are CuePlayer tap-gated; countdown auto-runs.
    /// </summary>
    public sealed class BattleStoryIntroPlayer : MonoBehaviour
    {
        public const string StoryCueId = "StoryIntro";
        public const string HowToCueId = "HowToIntro";
        public const string CountdownCueId = "HackCountdown";

        private static readonly Color CyanText = new Color(0.45f, 1f, 1f, 1f);
        private static readonly Color MagentaAccent = new Color(1f, 0.15f, 0.85f, 1f);

        private StoryboardPlayer _player;
        private BattleStoryIntroConfig _config;
        private RectTransform _overlay;
        private TextMeshProUGUI _body;
        private TextMeshProUGUI _countdown;
        private CanvasGroup _countdownGroup;
        private bool _snapFullText;
        private string _fullRichText = "";

        public static BattleStoryIntroPlayer Create(Transform parent, StoryboardPlayer player)
        {
            var go = new GameObject("BattleStoryIntroPlayer");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            BattleLayerStack.StretchFull(rt);
            var intro = go.AddComponent<BattleStoryIntroPlayer>();
            intro._player = player;
            intro._config = BattleStoryIntroConfig.LoadOrDefault();
            intro.BuildUi();
            return intro;
        }

        public BattleStoryIntroConfig Config => _config;

        public void RequestSnapFullText() => _snapFullText = true;

        public IEnumerator PlayStoryTypewriter()
        {
            PrepareCardBackground(hideFighters: true);
            EnsureOverlay();
            _body.gameObject.SetActive(true);
            _countdown.gameObject.SetActive(false);
            _snapFullText = false;
            yield return TypeLines(_config.storyLines, emphasize: null);
        }

        public IEnumerator PlayHowToTypewriter()
        {
            PrepareCardBackground(hideFighters: true);
            EnsureOverlay();
            _body.gameObject.SetActive(true);
            _countdown.gameObject.SetActive(false);
            _snapFullText = false;
            yield return TypeLines(_config.howTo.lines, _config.howTo.emphasize);
        }

        public void SnapStoryOrHowToHold()
        {
            EnsureOverlay();
            _body.gameObject.SetActive(true);
            _countdown.gameObject.SetActive(false);
            if (!string.IsNullOrEmpty(_fullRichText))
                _body.text = _fullRichText;
            _snapFullText = false;
        }

        public IEnumerator PlayCountdown()
        {
            PrepareCardBackground(hideFighters: true);
            EnsureOverlay();
            _body.gameObject.SetActive(false);
            _countdown.gameObject.SetActive(true);
            _countdownGroup.alpha = 1f;

            float beat = Mathf.Max(0.25f, _config.countdownBeatSec);
            var beats = _config.countdownBeats ?? System.Array.Empty<string>();
            for (int i = 0; i < beats.Length; i++)
            {
                yield return PlayCountdownBeat(beats[i], CyanText, slam: false, beat);
                PlayTickSfx(i);
            }

            yield return PlayCountdownBeat(
                string.IsNullOrEmpty(_config.countdownSlamBeat) ? "HACK!" : _config.countdownSlamBeat,
                MagentaAccent,
                slam: true,
                beat);

            _countdown.gameObject.SetActive(false);
            ClearOverlay();
        }

        public void ClearOverlay()
        {
            if (_overlay != null)
            {
                Destroy(_overlay.gameObject);
                _overlay = null;
                _body = null;
                _countdown = null;
                _countdownGroup = null;
            }
            _fullRichText = "";
            _snapFullText = false;
        }

        private void PrepareCardBackground(bool hideFighters)
        {
            _player.ClearVersusCard();
            _player.SetStillBackground(_config.backgroundImage);
            _player.SetBackgroundDim(0.72f);
            _player.SetFightersVisible(!hideFighters);
            _player.ResetCameraWide();
        }

        private IEnumerator TypeLines(string[] lines, string[] emphasize)
        {
            if (lines == null || lines.Length == 0)
            {
                _body.text = "";
                yield break;
            }

            var built = new StringBuilder();
            _fullRichText = BuildFullRich(lines, emphasize);
            _body.text = "";
            float cps = Mathf.Max(8f, _config.typewriterCharsPerSec);

            for (int li = 0; li < lines.Length; li++)
            {
                if (li > 0) built.Append('\n');
                string plain = lines[li] ?? "";
                string richLine = ApplyEmphasis(plain, emphasize);
                // Type by plain characters; refresh body with completed rich lines + partial plain.
                for (int c = 0; c < plain.Length; c++)
                {
                    if (_snapFullText)
                    {
                        _body.text = _fullRichText;
                        yield break;
                    }

                    string partialPlain = plain.Substring(0, c + 1);
                    _body.text = built + EscapeTmp(partialPlain);
                    yield return new WaitForSecondsRealtime(1f / cps);
                }

                built.Append(richLine);
                _body.text = built.ToString();

                float pause = Mathf.Max(0f, _config.linePauseSec);
                float t = 0f;
                while (t < pause)
                {
                    if (_snapFullText)
                    {
                        _body.text = _fullRichText;
                        yield break;
                    }
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            _body.text = _fullRichText;
        }

        private IEnumerator PlayCountdownBeat(string label, Color color, bool slam, float duration)
        {
            _countdown.text = label ?? "";
            _countdown.color = color;
            _countdown.outlineWidth = slam ? 0.45f : 0.28f;
            _countdown.outlineColor = slam
                ? new Color(MagentaAccent.r, MagentaAccent.g, MagentaAccent.b, 0.95f)
                : new Color(0f, 0.75f, 1f, 0.85f);

            Vector2 origin = Vector2.zero;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                float scale;
                if (slam)
                {
                    // Slam in with overshoot, then short glitch jitter.
                    float slamU = Mathf.Clamp01(u / 0.35f);
                    scale = Mathf.Lerp(2.8f, 0.92f, 1f - Mathf.Pow(1f - slamU, 3f));
                    if (u > 0.35f) scale = Mathf.Lerp(0.92f, 1.05f, (u - 0.35f) / 0.65f);
                    float glitch = u > 0.2f && u < 0.55f ? Mathf.Sin(u * 90f) * 10f : 0f;
                    _countdown.rectTransform.anchoredPosition = origin + new Vector2(glitch, -glitch * 0.4f);
                    if (u > 0.2f && u < 0.45f && (Mathf.FloorToInt(u * 40f) % 2 == 0))
                        _countdown.color = Color.white;
                    else
                        _countdown.color = color;
                }
                else
                {
                    scale = Mathf.Lerp(1.55f, 1f, Smooth(u));
                    _countdown.rectTransform.anchoredPosition = origin;
                }

                _countdown.rectTransform.localScale = Vector3.one * scale;
                yield return null;
            }

            _countdown.rectTransform.localScale = Vector3.one;
            _countdown.rectTransform.anchoredPosition = origin;
            _countdown.color = color;
        }

        private static void PlayTickSfx(int index)
        {
            // Keypad tones for READY/SET ticks when available.
            int tone = Mathf.Clamp(index + 1, 1, 9);
            var clip = GateKeypadAudio.TryLoadTone(tone);
            if (clip != null)
                ShellMusicService.Ensure().PlaySfx(clip, 0.55f);
        }

        private void BuildUi()
        {
            // Built lazily in EnsureOverlay so Restage can wipe cleanly.
        }

        private void EnsureOverlay()
        {
            if (_overlay != null) return;

            var go = new GameObject("StoryIntroOverlay");
            go.transform.SetParent(transform, false);
            _overlay = go.AddComponent<RectTransform>();
            BattleLayerStack.StretchFull(_overlay);
            BattleLayerStack.ApplyNestedCanvas(go, BattleLayerStack.Cues);

            var bodyGo = new GameObject("StoryBody");
            bodyGo.transform.SetParent(_overlay, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            bodyRt.anchorMin = new Vector2(0.08f, 0.22f);
            bodyRt.anchorMax = new Vector2(0.92f, 0.78f);
            bodyRt.offsetMin = Vector2.zero;
            bodyRt.offsetMax = Vector2.zero;
            _body = bodyGo.AddComponent<TextMeshProUGUI>();
            _body.fontSize = 42;
            _body.color = CyanText;
            _body.alignment = TextAlignmentOptions.TopLeft;
            _body.enableWordWrapping = true;
            _body.richText = true;
            _body.outlineWidth = 0.22f;
            _body.outlineColor = new Color(0f, 0.7f, 1f, 0.75f);
            _body.raycastTarget = false;
            var font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
            if (font != null) _body.font = font;

            var cdGo = new GameObject("Countdown");
            cdGo.transform.SetParent(_overlay, false);
            var cdRt = cdGo.AddComponent<RectTransform>();
            cdRt.anchorMin = cdRt.anchorMax = new Vector2(0.5f, 0.5f);
            cdRt.pivot = new Vector2(0.5f, 0.5f);
            cdRt.sizeDelta = new Vector2(900f, 220f);
            cdRt.anchoredPosition = Vector2.zero;
            _countdownGroup = cdGo.AddComponent<CanvasGroup>();
            _countdown = cdGo.AddComponent<TextMeshProUGUI>();
            _countdown.fontSize = 120;
            _countdown.fontStyle = FontStyles.Bold;
            _countdown.alignment = TextAlignmentOptions.Center;
            _countdown.color = CyanText;
            _countdown.raycastTarget = false;
            _countdown.outlineWidth = 0.3f;
            _countdown.outlineColor = new Color(0f, 0.75f, 1f, 0.85f);
            if (font != null) _countdown.font = font;
            cdGo.SetActive(false);
        }

        private static string BuildFullRich(string[] lines, string[] emphasize)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(ApplyEmphasis(lines[i] ?? "", emphasize));
            }
            return sb.ToString();
        }

        private static string ApplyEmphasis(string plain, string[] emphasize)
        {
            string escaped = EscapeTmp(plain);
            if (emphasize == null) return escaped;
            foreach (var token in emphasize)
            {
                if (string.IsNullOrEmpty(token)) continue;
                string rich =
                    $"<color=#{ColorUtility.ToHtmlStringRGB(MagentaAccent)}><b>{EscapeTmp(token)}</b></color>";
                escaped = ReplaceToken(escaped, EscapeTmp(token), rich);
            }
            return escaped;
        }

        private static string ReplaceToken(string haystack, string token, string replacement)
        {
            int idx = haystack.IndexOf(token, System.StringComparison.Ordinal);
            if (idx < 0) return haystack;
            return haystack.Substring(0, idx) + replacement + haystack.Substring(idx + token.Length);
        }

        private static string EscapeTmp(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private void OnDestroy() => ClearOverlay();
    }
}
