using NeonRecall.Core;
using NeonRecall.Game.Config;
using NeonRecall.Game.Run;
using NeonRecall.Utilities;
using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Controls visibility and behavior of the PowerUp panel (buttons) based on game state.
    /// Shows panel during gameplay, hides it in menu.
    /// The panel displays power-up buttons that show inventory count and allow activation.
    /// </summary>
    public class PowerUpPanelController : MonoBehaviour
    {
        [Header("Panel Reference")]
        [Tooltip("The PowerUp panel GameObject containing power-up buttons.")]
        [SerializeField] private GameObject _powerUpPanel;
        [SerializeField] private GameplayFeatureFlags _featureFlags;

        [Header("Panel Settings")]
        [Tooltip("If true, only shows buttons for power-ups that are in inventory. If false, shows all buttons but disables ones not in inventory.")]
        [SerializeField] private bool _onlyShowAvailablePowerUps = false;

        [Tooltip("Recommended panel width in pixels (for auto-sizing). Set to 0 to use manual sizing.")]
        [SerializeField] private float _recommendedPanelWidth = 600f;

        [Tooltip("Recommended button size in pixels (width and height). Buttons larger than this will be resized.")]
        [SerializeField] private float _recommendedButtonSize = 70f;

        private void Awake()
        {
            // Auto-find panel if not assigned
            if (_powerUpPanel == null)
            {
                _powerUpPanel = GameObject.Find("PowerUpPanel");
                if (_powerUpPanel == null)
                {
                    // Try alternative names
                    _powerUpPanel = GameObject.Find("PowerUpButtons");
                    if (_powerUpPanel == null)
                    {
                        Debug.LogWarning("[PowerUpPanelController] PowerUpPanel not found! Make sure it exists in the scene.");
                    }
                }
            }

            // Diagnostic logging for panel state
            if (_powerUpPanel != null)
            {
                RectTransform rectTransform = _powerUpPanel.GetComponent<RectTransform>();
                int childCount = _powerUpPanel.transform.childCount;
                CanvasGroup panelCanvasGroup = _powerUpPanel.GetComponent<CanvasGroup>();
                
                // Check for Horizontal Layout Group (needed for proper button spacing)
                HorizontalLayoutGroup layoutGroup = _powerUpPanel.GetComponent<HorizontalLayoutGroup>();
                if (layoutGroup == null)
                {
                    Debug.LogWarning("[PowerUpPanelController] PowerUpPanel is missing a Horizontal Layout Group component! Buttons will be stacked. Please add one in the Unity Editor.");
                }
                else
                {
                    Debug.Log($"[PowerUpPanelController] Horizontal Layout Group found - Spacing: {layoutGroup.spacing}, Child Alignment: {layoutGroup.childAlignment}");
                }
                
                Debug.Log($"[PowerUpPanelController] ===== AWAKE DIAGNOSTICS =====");
                Debug.Log($"[PowerUpPanelController] Panel GameObject: {_powerUpPanel.name}");
                Debug.Log($"[PowerUpPanelController] Panel ActiveSelf: {_powerUpPanel.activeSelf}, ActiveInHierarchy: {_powerUpPanel.activeInHierarchy}");
                Debug.Log($"[PowerUpPanelController] Panel Child Count: {childCount}");
                
                if (panelCanvasGroup != null)
                {
                    Debug.Log($"[PowerUpPanelController] Panel CanvasGroup - Alpha: {panelCanvasGroup.alpha}, Interactable: {panelCanvasGroup.interactable}, BlocksRaycasts: {panelCanvasGroup.blocksRaycasts}");
                }
                
                if (rectTransform != null)
                {
                    Debug.Log($"[PowerUpPanelController] Panel Position: {rectTransform.anchoredPosition}, Size: {rectTransform.sizeDelta}");
                    Debug.Log($"[PowerUpPanelController] Panel Anchor: Min={rectTransform.anchorMin}, Max={rectTransform.anchorMax}");
                    Debug.Log($"[PowerUpPanelController] Panel Scale: {rectTransform.localScale}");
                }
                else
                {
                    Debug.LogWarning("[PowerUpPanelController] Panel has no RectTransform component!");
                }

                // Check for Image component (needed for visibility)
                Image panelImage = _powerUpPanel.GetComponent<Image>();
                if (panelImage == null)
                {
                    Debug.LogWarning("[PowerUpPanelController] Panel has no Image component - this may cause visibility issues!");
                }
                else
                {
                    Debug.Log($"[PowerUpPanelController] Panel Image: Enabled={panelImage.enabled}, Color={panelImage.color}, Sprite={(panelImage.sprite != null ? panelImage.sprite.name : "NULL")}");
                }

                // Log child button states
                for (int i = 0; i < childCount; i++)
                {
                    Transform child = _powerUpPanel.transform.GetChild(i);
                    PowerUpButtonController buttonController = child.GetComponent<PowerUpButtonController>();
                    Debug.Log($"[PowerUpPanelController] Child {i}: {child.name}, Active: {child.gameObject.activeSelf}, HasButtonController: {buttonController != null}");
                }
                
                Debug.Log($"[PowerUpPanelController] ===== END AWAKE DIAGNOSTICS =====");
            }

            // Ensure all child buttons are active and have proper scale (they may have been manually deactivated in Editor)
            // Only do this when power-ups are enabled; otherwise we want the panel to stay hidden/parked.
            if (_powerUpPanel != null && ArePowerUpsEnabled())
            {
                int childCount = _powerUpPanel.transform.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    Transform child = _powerUpPanel.transform.GetChild(i);

                    // Retired power-ups stay hidden
                    if (IsRetiredPowerUpButton(child.name))
                    {
                        child.gameObject.SetActive(false);
                        continue;
                    }

                    if (!child.gameObject.activeSelf)
                    {
                        child.gameObject.SetActive(true);
                        Debug.Log($"[PowerUpPanelController] Activated child button in Awake: {child.name}");
                    }
                    
                    // CRITICAL FIX: Ensure child buttons have proper scale (1,1,1)
                    // Unity may set scale to (0,0,0) in some cases, making buttons invisible
                    RectTransform childRect = child.GetComponent<RectTransform>();
                    if (childRect != null && childRect.localScale != Vector3.one)
                    {
                        childRect.localScale = Vector3.one;
                        Debug.Log($"[PowerUpPanelController] Fixed scale for child button in Awake: {child.name} (was {childRect.localScale}, now {Vector3.one})");
                    }
                }
            }

            // Fix panel and button sizing if needed
            FixPanelSizing();
            FixButtonSizing();

            // Initially hide panel (menu state)
            if (_powerUpPanel != null)
            {
                _powerUpPanel.SetActive(false);
                Debug.Log("[PowerUpPanelController] Panel initially hidden (menu state)");
            }
        }

        private bool ArePowerUpsEnabled()
        {
            return _featureFlags == null || _featureFlags.powerUpsEnabled;
        }

        /// <summary>
        /// Undo and Predict are retired from the trimmed 4-power-up loadout - their
        /// HUD buttons must never be shown (the prefabs stay in the scene untouched).
        /// </summary>
        private static bool IsRetiredPowerUpButton(string buttonName)
        {
            string lower = buttonName.ToLowerInvariant();
            return lower.Contains("undo") || lower.Contains("predict");
        }

        /// <summary>
        /// Fixes the panel size if it's too large (common setup issue).
        /// Also fixes stretch anchors that cause sizeDelta to be (0,0).
        /// </summary>
        private void FixPanelSizing()
        {
            if (_powerUpPanel == null) return;

            RectTransform rectTransform = _powerUpPanel.GetComponent<RectTransform>();
            if (rectTransform == null) return;

            // CRITICAL FIX: Check if anchors are stretched (anchorMin != anchorMax)
            // When anchors are stretched, sizeDelta represents padding, not size
            // This causes buttons to fill the entire screen
            bool anchorsAreStretched = rectTransform.anchorMin != rectTransform.anchorMax;
            
            if (anchorsAreStretched)
            {
                Debug.LogWarning($"[PowerUpPanelController] Panel has STRETCH ANCHORS (anchorMin={rectTransform.anchorMin}, anchorMax={rectTransform.anchorMax}). This causes buttons to fill the screen! Fixing to fixed anchors...");
                
                // Set to top-left fixed anchor (most common for power-up panels)
                rectTransform.anchorMin = new Vector2(0f, 1f); // Top-left
                rectTransform.anchorMax = new Vector2(0f, 1f); // Top-left (same = fixed anchor)
                rectTransform.pivot = new Vector2(0f, 1f); // Top-left pivot
                
                // Now set a reasonable size
                float panelWidth = _recommendedPanelWidth > 0f ? _recommendedPanelWidth : 600f;
                float panelHeight = 80f; // Standard height for horizontal button bar
                rectTransform.sizeDelta = new Vector2(panelWidth, panelHeight);
                
                Debug.Log($"[PowerUpPanelController] ✓ Fixed panel anchors to top-left fixed anchor. Set size to ({panelWidth}, {panelHeight})");
            }

            // Check if panel is unreasonably large (common mistake: using screen width instead of button width)
            if (!anchorsAreStretched && rectTransform.sizeDelta.x > 1000f)
            {
                Debug.LogWarning($"[PowerUpPanelController] Panel width is very large ({rectTransform.sizeDelta.x}px). Recommended: 400-600px. Fixing...");
                
                // Set reasonable default size (will be adjusted by Content Size Fitter if present)
                if (_recommendedPanelWidth > 0f)
                {
                    rectTransform.sizeDelta = new Vector2(_recommendedPanelWidth, rectTransform.sizeDelta.y);
                    Debug.Log($"[PowerUpPanelController] Set panel width to {_recommendedPanelWidth}px");
                }
                else
                {
                    // Auto-calculate based on button count (assuming ~80px per button + spacing)
                    int buttonCount = _powerUpPanel.transform.childCount;
                    float calculatedWidth = Mathf.Min(buttonCount * 100f + 40f, 600f); // Max 600px
                    rectTransform.sizeDelta = new Vector2(calculatedWidth, rectTransform.sizeDelta.y);
                    Debug.Log($"[PowerUpPanelController] Auto-calculated panel width: {calculatedWidth}px (based on {buttonCount} buttons)");
                }
            }

            // Ensure panel scale is reasonable (should be 1,1,1)
            if (rectTransform.localScale != Vector3.one)
            {
                Debug.LogWarning($"[PowerUpPanelController] Panel scale is not (1,1,1): {rectTransform.localScale}. Fixing...");
                rectTransform.localScale = Vector3.one;
            }

            // Recommend adding Content Size Fitter if not present
            if (_powerUpPanel.GetComponent<ContentSizeFitter>() == null)
            {
                Debug.Log("[PowerUpPanelController] Consider adding a Content Size Fitter component to PowerUpPanel for automatic sizing.");
            }
        }

        /// <summary>
        /// Fixes button sizes if they're too large (common setup issue).
        /// Also fixes stretch anchors that cause buttons to fill the panel.
        /// </summary>
        private void FixButtonSizing()
        {
            if (_powerUpPanel == null) return;

            int childCount = _powerUpPanel.transform.childCount;
            int fixedCount = 0;
            int anchorFixedCount = 0;

            for (int i = 0; i < childCount; i++)
            {
                Transform child = _powerUpPanel.transform.GetChild(i);
                RectTransform childRect = child.GetComponent<RectTransform>();
                
                if (childRect == null) continue;

                // CRITICAL FIX: Check if button has stretch anchors (causes sizeDelta to be 0,0)
                bool anchorsAreStretched = childRect.anchorMin != childRect.anchorMax;
                
                if (anchorsAreStretched)
                {
                    Debug.LogWarning($"[PowerUpPanelController] Button '{child.name}' has STRETCH ANCHORS. Fixing to fixed center anchor...");
                    
                    // Set to center fixed anchor (most common for buttons)
                    childRect.anchorMin = new Vector2(0.5f, 0.5f); // Center
                    childRect.anchorMax = new Vector2(0.5f, 0.5f); // Center (same = fixed anchor)
                    childRect.pivot = new Vector2(0.5f, 0.5f); // Center pivot
                    
                    // Now set a reasonable size
                    float buttonSize = _recommendedButtonSize > 0f ? _recommendedButtonSize : 70f;
                    childRect.sizeDelta = new Vector2(buttonSize, buttonSize);
                    
                    anchorFixedCount++;
                    Debug.Log($"[PowerUpPanelController] ✓ Fixed button '{child.name}' anchors to center fixed anchor. Set size to ({buttonSize}, {buttonSize})");
                }

                // Check if button is unreasonably large (common mistake: buttons fill entire panel)
                bool needsFix = false;
                Vector2 newSize = childRect.sizeDelta;

                // Fix width if too large (only if not already fixed by anchor fix above)
                if (!anchorsAreStretched && childRect.sizeDelta.x > 150f)
                {
                    newSize.x = _recommendedButtonSize > 0f ? _recommendedButtonSize : 70f;
                    needsFix = true;
                }

                // Fix height if too large (only if not already fixed by anchor fix above)
                if (!anchorsAreStretched && childRect.sizeDelta.y > 150f)
                {
                    newSize.y = _recommendedButtonSize > 0f ? _recommendedButtonSize : 70f;
                    needsFix = true;
                }

                if (needsFix)
                {
                    Vector2 oldSize = childRect.sizeDelta;
                    childRect.sizeDelta = newSize;
                    fixedCount++;
                    Debug.LogWarning($"[PowerUpPanelController] Fixed button '{child.name}' size: {oldSize} → {newSize}");
                }

                // Ensure button scale is (1,1,1)
                if (childRect.localScale != Vector3.one)
                {
                    childRect.localScale = Vector3.one;
                    Debug.Log($"[PowerUpPanelController] Fixed button '{child.name}' scale to (1,1,1)");
                }

                // Ensure button has Layout Element for size control (if Horizontal Layout Group is present)
                HorizontalLayoutGroup layoutGroup = _powerUpPanel.GetComponent<HorizontalLayoutGroup>();
                if (layoutGroup != null && layoutGroup.childControlWidth && layoutGroup.childControlHeight)
                {
                    // Layout Group will control size, but ensure preferred size is set
                    LayoutElement layoutElement = child.GetComponent<LayoutElement>();
                    if (layoutElement == null)
                    {
                        layoutElement = child.gameObject.AddComponent<LayoutElement>();
                    }
                    
                    if (_recommendedButtonSize > 0f)
                    {
                        layoutElement.preferredWidth = _recommendedButtonSize;
                        layoutElement.preferredHeight = _recommendedButtonSize;
                    }
                    else
                    {
                        layoutElement.preferredWidth = 70f;
                        layoutElement.preferredHeight = 70f;
                    }
                }
            }

            if (anchorFixedCount > 0)
            {
                Debug.LogWarning($"[PowerUpPanelController] Fixed {anchorFixedCount} button(s) with stretch anchors. This was likely causing the 'huge buttons' issue!");
            }
            
            if (fixedCount > 0)
            {
                Debug.LogWarning($"[PowerUpPanelController] Fixed {fixedCount} button(s) that were too large. Recommended button size: {(_recommendedButtonSize > 0f ? _recommendedButtonSize : 70f)}px");
            }
        }

        private GameStateManager _gameStateManager;

        private void OnEnable()
        {
            if (!ArePowerUpsEnabled())
            {
                HidePanel();
                return;
            }

            // Subscribe to run events
            EventBus.OnRunStarted += OnRunStarted;
            EventBus.OnRunCompleted += OnRunCompleted;
            EventBus.OnRunFailed += OnRunFailed;
            
            // Subscribe to game state changes to disable buttons when paused
            EventBus.OnStateChanged += OnGameStateChanged;
            EventBus.OnGamePaused += OnGamePaused;
            EventBus.OnGameResumed += OnGameResumed;
            
            // Find GameStateManager
            if (_gameStateManager == null)
                _gameStateManager = FindObjectOfType<GameStateManager>();
        }

        private void OnDisable()
        {
            // Unsubscribe from run events
            EventBus.OnRunStarted -= OnRunStarted;
            EventBus.OnRunCompleted -= OnRunCompleted;
            EventBus.OnRunFailed -= OnRunFailed;
            
            // Unsubscribe from game state events
            EventBus.OnStateChanged -= OnGameStateChanged;
            EventBus.OnGamePaused -= OnGamePaused;
            EventBus.OnGameResumed -= OnGameResumed;
        }
        
        private void OnGameStateChanged(GameState newState)
        {
            UpdateButtonsInteractability(newState);
        }
        
        private void OnGamePaused()
        {
            UpdateButtonsInteractability(GameState.Paused);
        }
        
        private void OnGameResumed()
        {
            UpdateButtonsInteractability(GameState.Playing);
        }
        
        /// <summary>
        /// Updates button interactability based on game state.
        /// Buttons should be disabled when game is paused.
        /// </summary>
        private void UpdateButtonsInteractability(GameState gameState)
        {
            if (_powerUpPanel == null) return;
            
            bool shouldBeInteractable = (gameState == GameState.Playing);
            
            // Disable all buttons in the panel when paused
            Button[] buttons = _powerUpPanel.GetComponentsInChildren<Button>(true);
            foreach (Button button in buttons)
            {
                if (button != null)
                {
                    button.interactable = shouldBeInteractable;
                }
            }
            
            // Also disable via CanvasGroup if present
            CanvasGroup canvasGroup = _powerUpPanel.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.interactable = shouldBeInteractable;
            }
            
            Debug.Log($"[PowerUpPanelController] Updated button interactability: {shouldBeInteractable} (GameState: {gameState})");
        }

        /// <summary>
        /// Shows the PowerUp panel when gameplay starts.
        /// </summary>
        private void OnRunStarted(RunController run)
        {
            if (!ArePowerUpsEnabled())
            {
                HidePanel();
                return;
            }

            if (_powerUpPanel != null)
            {
                // Fix sizing before showing (in case it was changed in editor)
                FixPanelSizing();
                FixButtonSizing();
                
                _powerUpPanel.SetActive(true);
                
                // CRITICAL FIX: Ensure all child buttons are active
                // Unity doesn't automatically restore child active states when parent is reactivated
                int childCount = _powerUpPanel.transform.childCount;
                
                for (int i = 0; i < childCount; i++)
                {
                    Transform child = _powerUpPanel.transform.GetChild(i);

                    // Retired power-ups stay hidden
                    if (IsRetiredPowerUpButton(child.name))
                    {
                        child.gameObject.SetActive(false);
                        continue;
                    }

                    bool wasActive = child.gameObject.activeSelf;
                    
                    if (!wasActive)
                    {
                        child.gameObject.SetActive(true);
                        Debug.Log($"[PowerUpPanelController] Activated child button: {child.name}");
                        
                    }
                    
                    // CRITICAL FIX: Ensure child buttons have proper scale (1,1,1)
                    // Unity may set scale to (0,0,0) in some cases, making buttons invisible
                    RectTransform childRect = child.GetComponent<RectTransform>();
                    if (childRect != null)
                    {
                        Vector3 oldScale = childRect.localScale;
                        if (oldScale != Vector3.one)
                        {
                            childRect.localScale = Vector3.one;
                            Debug.Log($"[PowerUpPanelController] ✓ FIXED SCALE for child button: {child.name} (was {oldScale}, now {Vector3.one})");
                            
                        }
                    }
                }
                
                // Enhanced diagnostic logging
                RectTransform rectTransform = _powerUpPanel.GetComponent<RectTransform>();
                
                Debug.Log($"[PowerUpPanelController] ===== OnRunStarted - SHOWING PANEL =====");
                Debug.Log($"[PowerUpPanelController] Panel ActiveSelf: {_powerUpPanel.activeSelf}, ActiveInHierarchy: {_powerUpPanel.activeInHierarchy}");
                
                if (rectTransform != null)
                {
                    Debug.Log($"[PowerUpPanelController] Panel Position: {rectTransform.anchoredPosition}, Size: {rectTransform.sizeDelta}");
                    Debug.Log($"[PowerUpPanelController] Panel World Position: {rectTransform.position}");
                    Debug.Log($"[PowerUpPanelController] Panel Scale: {rectTransform.localScale}");
                }
                
                Debug.Log($"[PowerUpPanelController] Panel Child Count: {childCount}");
                
                // Check Canvas parent
                Canvas parentCanvas = _powerUpPanel.GetComponentInParent<Canvas>();
                if (parentCanvas != null)
                {
                    Debug.Log($"[PowerUpPanelController] Parent Canvas: {parentCanvas.name}, Enabled: {parentCanvas.enabled}, RenderMode: {parentCanvas.renderMode}");
                }
                else
                {
                    Debug.LogWarning("[PowerUpPanelController] Panel is not under a Canvas! This will cause rendering issues.");
                }
                
                // Log child button visibility (after activation) with comprehensive diagnostics
                for (int i = 0; i < childCount; i++)
                {
                    Transform child = _powerUpPanel.transform.GetChild(i);
                    GameObject childObj = child.gameObject;
                    
                    RectTransform childRect = child.GetComponent<RectTransform>();
                    Image childImage = child.GetComponent<Image>();
                    Button childButton = child.GetComponent<Button>();
                    CanvasGroup childCanvasGroup = child.GetComponent<CanvasGroup>();
                    CanvasGroup panelCanvasGroup = _powerUpPanel.GetComponent<CanvasGroup>();
                    
                    Debug.Log($"[PowerUpPanelController] Child {i}: {child.name}");
                    Debug.Log($"  ActiveSelf: {childObj.activeSelf}, ActiveInHierarchy: {childObj.activeInHierarchy}");
                    
                    if (childRect != null)
                    {
                        Debug.Log($"  RectTransform - Position: {childRect.anchoredPosition}, Size: {childRect.sizeDelta}, Scale: {childRect.localScale}");
                        Debug.Log($"  RectTransform - World Position: {childRect.position}");
                        Debug.Log($"  RectTransform - Anchor: Min={childRect.anchorMin}, Max={childRect.anchorMax}");
                    }
                    else
                    {
                        Debug.LogWarning($"  [PowerUpPanelController] Child {i} has NO RectTransform!");
                    }
                    
                    if (childImage != null)
                    {
                        Debug.Log($"  Image - Enabled: {childImage.enabled}, Color: {childImage.color}, Sprite: {(childImage.sprite != null ? childImage.sprite.name : "NULL")}");
                    }
                    else
                    {
                        Debug.LogWarning($"  [PowerUpPanelController] Child {i} has NO Image component!");
                    }
                    
                    if (childButton != null)
                    {
                        Debug.Log($"  Button - Enabled: {childButton.enabled}, Interactable: {childButton.interactable}");
                    }
                    else
                    {
                        Debug.LogWarning($"  [PowerUpPanelController] Child {i} has NO Button component!");
                    }
                    
                    if (childCanvasGroup != null)
                    {
                        Debug.Log($"  CanvasGroup (child) - Alpha: {childCanvasGroup.alpha}, Interactable: {childCanvasGroup.interactable}, BlocksRaycasts: {childCanvasGroup.blocksRaycasts}");
                    }
                    
                    if (panelCanvasGroup != null)
                    {
                        Debug.Log($"  CanvasGroup (panel) - Alpha: {panelCanvasGroup.alpha}, Interactable: {panelCanvasGroup.interactable}, BlocksRaycasts: {panelCanvasGroup.blocksRaycasts}");
                    }
                    
                    // Check parent Canvas
                    Canvas childParentCanvas = childObj.GetComponentInParent<Canvas>();
                    if (childParentCanvas != null)
                    {
                        Debug.Log($"  Parent Canvas: {childParentCanvas.name}, Enabled: {childParentCanvas.enabled}, SortingOrder: {childParentCanvas.sortingOrder}");
                    }
                }
                
                Debug.Log($"[PowerUpPanelController] ===== END OnRunStarted =====");
            }
            else
            {
                Debug.LogError("[PowerUpPanelController] Cannot show panel - _powerUpPanel is NULL!");
            }
        }

        /// <summary>
        /// Hides the PowerUp panel when run completes (returns to menu).
        /// </summary>
        private void OnRunCompleted(RunController run)
        {
            HidePanel();
        }

        /// <summary>
        /// Hides the PowerUp panel when run fails (returns to menu).
        /// </summary>
        private void OnRunFailed(RunController run)
        {
            HidePanel();
        }

        /// <summary>
        /// Hides the PowerUp panel.
        /// </summary>
        private void HidePanel()
        {
            if (_powerUpPanel != null)
            {
                _powerUpPanel.SetActive(false);
                Debug.Log("[PowerUpPanelController] PowerUp panel hidden - returned to menu.");
            }
        }
    }
}

