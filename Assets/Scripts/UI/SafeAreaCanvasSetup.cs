using UnityEngine;
using UnityEngine.UI;

namespace NeonRecall.UI
{
    /// <summary>
    /// Ensures Canvas has proper CanvasScaler for mobile landscape safe areas (16:9 to 19.5:9).
    /// Attaches at runtime if missing, ensuring main menu fits iPhone notches/rounded corners.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class SafeAreaCanvasSetup : MonoBehaviour
    {
        [Header("Reference Resolution")]
        [SerializeField] private Vector2 _referenceResolution = new Vector2(1920, 1080);
        [SerializeField] [Range(0f, 1f)] private float _matchWidthOrHeight = 0.5f;
        
        private void Awake()
        {
            EnsureCanvasScaler();
        }
        
        private void EnsureCanvasScaler()
        {
            Canvas canvas = GetComponent<Canvas>();
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
                Debug.Log("[SafeAreaCanvasSetup] Added CanvasScaler");
            }
            
            // Configure for ScaleWithScreenSize
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = _referenceResolution;
            scaler.matchWidthOrHeight = _matchWidthOrHeight;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            
            Debug.Log($"[SafeAreaCanvasSetup] Configured CanvasScaler: {_referenceResolution} @ {_matchWidthOrHeight} match");
        }
        
        /// <summary>
        /// Add this component to a canvas at runtime if it doesn't have SafeAreaCanvasSetup.
        /// </summary>
        public static void EnsureOnCanvas(Canvas canvas)
        {
            if (canvas == null) return;
            
            var existing = canvas.GetComponent<SafeAreaCanvasSetup>();
            if (existing == null)
            {
                canvas.gameObject.AddComponent<SafeAreaCanvasSetup>();
            }
        }
    }
}
