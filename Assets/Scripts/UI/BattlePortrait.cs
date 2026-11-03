using UnityEngine;
using UnityEngine.UI;
using TMPro;
using NeonRecall.Data;

namespace NeonRecall.UI
{
    /// <summary>
    /// Battle portrait showing character sprite, HP bar, and name.
    /// Auto-creates UI elements at runtime for robustness.
    /// </summary>
    public class BattlePortrait : MonoBehaviour
    {
        [Header("Character")]
        [SerializeField] private CharacterData _characterData;
        [SerializeField] private bool _isHero = true;
        
        [Header("Stats")]
        [SerializeField] private int _currentHP = 100;
        [SerializeField] private int _maxHP = 100;
        
        [Header("UI References (auto-created)")]
        [SerializeField] private PoseSwapper _poseSwapper;
        [SerializeField] private Image _portraitImage;
        [SerializeField] private Image _hpBarFill;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _hpText;
        
        private RectTransform _rectTransform;
        
        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            SetupUI();
        }
        
        /// <summary>
        /// Auto-find or create all UI elements.
        /// </summary>
        private void SetupUI()
        {
            // Find or create portrait image
            if (_portraitImage == null)
            {
                Transform portraitTransform = transform.Find("Portrait");
                if (portraitTransform != null)
                {
                    _portraitImage = portraitTransform.GetComponent<Image>();
                }
            }
            
            if (_portraitImage == null)
            {
                GameObject portraitObj = new GameObject("Portrait");
                portraitObj.transform.SetParent(transform, false);
                
                RectTransform rt = portraitObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0, 20);
                rt.sizeDelta = new Vector2(200, 300);
                
                _portraitImage = portraitObj.AddComponent<Image>();
                _portraitImage.preserveAspect = true;
                _portraitImage.raycastTarget = false;
            }
            
            // Find or create PoseSwapper
            if (_poseSwapper == null)
            {
                _poseSwapper = _portraitImage.GetComponent<PoseSwapper>();
                if (_poseSwapper == null)
                {
                    _poseSwapper = _portraitImage.gameObject.AddComponent<PoseSwapper>();
                }
            }
            
            // Find or create name text
            if (_nameText == null)
            {
                Transform nameTransform = transform.Find("NameText");
                if (nameTransform != null)
                {
                    _nameText = nameTransform.GetComponent<TextMeshProUGUI>();
                }
            }
            
            if (_nameText == null)
            {
                GameObject nameObj = new GameObject("NameText");
                nameObj.transform.SetParent(transform, false);
                
                RectTransform rt = nameObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0);
                rt.anchorMax = new Vector2(0.5f, 0);
                rt.anchoredPosition = new Vector2(0, -120);
                rt.sizeDelta = new Vector2(220, 30);
                
                _nameText = nameObj.AddComponent<TextMeshProUGUI>();
                _nameText.fontSize = 20;
                _nameText.color = Color.white;
                _nameText.alignment = TextAlignmentOptions.Center;
                _nameText.fontStyle = FontStyles.Bold;
                
                // Try to load font
                TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/LegacyRuntime SDF");
                if (font != null)
                {
                    _nameText.font = font;
                }
            }
            
            // Find or create HP bar background
            Transform hpBarBgTransform = transform.Find("HPBar");
            GameObject hpBarBg = hpBarBgTransform != null ? hpBarBgTransform.gameObject : null;
            
            if (hpBarBg == null)
            {
                hpBarBg = new GameObject("HPBar");
                hpBarBg.transform.SetParent(transform, false);
                
                RectTransform rt = hpBarBg.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0);
                rt.anchorMax = new Vector2(0.5f, 0);
                rt.anchoredPosition = new Vector2(0, -160);
                rt.sizeDelta = new Vector2(200, 20);
                
                Image bgImage = hpBarBg.AddComponent<Image>();
                bgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
                bgImage.raycastTarget = false;
            }
            
            // Find or create HP bar fill
            if (_hpBarFill == null)
            {
                Transform fillTransform = hpBarBg.transform.Find("Fill");
                if (fillTransform != null)
                {
                    _hpBarFill = fillTransform.GetComponent<Image>();
                }
            }
            
            if (_hpBarFill == null)
            {
                GameObject fillObj = new GameObject("Fill");
                fillObj.transform.SetParent(hpBarBg.transform, false);
                
                RectTransform rt = fillObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0, 0);
                rt.anchorMax = new Vector2(1, 1);
                rt.offsetMin = new Vector2(2, 2);
                rt.offsetMax = new Vector2(-2, -2);
                
                _hpBarFill = fillObj.AddComponent<Image>();
                _hpBarFill.color = _isHero ? Color.green : Color.red;
                _hpBarFill.type = Image.Type.Filled;
                _hpBarFill.fillMethod = Image.FillMethod.Horizontal;
                _hpBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
                _hpBarFill.raycastTarget = false;
            }
            
            // Find or create HP text
            if (_hpText == null)
            {
                Transform hpTextTransform = hpBarBg.transform.Find("HPText");
                if (hpTextTransform != null)
                {
                    _hpText = hpTextTransform.GetComponent<TextMeshProUGUI>();
                }
            }
            
            if (_hpText == null)
            {
                GameObject hpTextObj = new GameObject("HPText");
                hpTextObj.transform.SetParent(hpBarBg.transform, false);
                
                RectTransform rt = hpTextObj.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                
                _hpText = hpTextObj.AddComponent<TextMeshProUGUI>();
                _hpText.fontSize = 14;
                _hpText.color = Color.white;
                _hpText.alignment = TextAlignmentOptions.Center;
                _hpText.fontStyle = FontStyles.Bold;
            }
            
            Debug.Log($"[BattlePortrait] UI setup complete for {(_isHero ? "Hero" : "Enemy")}");
        }
        
        /// <summary>
        /// Initialize portrait with character data.
        /// </summary>
        public void Initialize(CharacterData characterData, int maxHP, bool isHero)
        {
            _characterData = characterData;
            _maxHP = maxHP;
            _currentHP = maxHP;
            _isHero = isHero;
            
            if (_characterData != null)
            {
                // Set character in PoseSwapper
                if (_poseSwapper != null)
                {
                    _poseSwapper.SetCharacter(_characterData);
                }
                
                // Set name
                if (_nameText != null)
                {
                    _nameText.text = _characterData.displayName.ToUpper();
                }
                
                // Update HP bar color
                if (_hpBarFill != null)
                {
                    _hpBarFill.color = _isHero ? Color.green : Color.red;
                }
            }
            
            UpdateHP(_currentHP);
            
            Debug.Log($"[BattlePortrait] Initialized: {(_characterData != null ? _characterData.displayName : "Unknown")} ({maxHP} HP)");
        }
        
        /// <summary>
        /// Update HP display.
        /// </summary>
        public void UpdateHP(int newHP)
        {
            _currentHP = Mathf.Clamp(newHP, 0, _maxHP);
            
            if (_hpBarFill != null)
            {
                float fillAmount = _maxHP > 0 ? (float)_currentHP / _maxHP : 0f;
                _hpBarFill.fillAmount = fillAmount;
                
                // Color based on HP percentage
                if (fillAmount > 0.5f)
                {
                    _hpBarFill.color = _isHero ? Color.green : Color.red;
                }
                else if (fillAmount > 0.25f)
                {
                    _hpBarFill.color = Color.yellow;
                }
                else
                {
                    _hpBarFill.color = new Color(1f, 0.5f, 0f); // Orange
                }
            }
            
            if (_hpText != null)
            {
                _hpText.text = $"{_currentHP} / {_maxHP}";
            }
        }
        
        /// <summary>
        /// Set character pose with animation.
        /// </summary>
        public void SetPose(string poseKey, bool animated = true)
        {
            if (_poseSwapper != null)
            {
                _poseSwapper.SetPose(poseKey, animated);
            }
        }
        
        /// <summary>
        /// Get current pose.
        /// </summary>
        public string GetCurrentPose()
        {
            return _poseSwapper != null ? _poseSwapper.GetCurrentPose() : "ready";
        }
    }
}
