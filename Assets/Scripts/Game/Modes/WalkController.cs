using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Manages hero riding to checkpoints in Adventure_Walk scene.
    /// Parallax layers scroll as hero rides.
    /// Stops at checkpoint and triggers next encounter.
    /// </summary>
    public class WalkController : MonoBehaviour
    {
        [SerializeField] private GameObject _riderPrefab;
        [SerializeField] private float _rideSpeed = 2f;
        [SerializeField] private float _groundY = -2f;
        [SerializeField] private float _checkpointDistance = 10f;
        
        private GameObject _riderInstance;
        private HoverRide _hoverRide;
        private bool _isRiding = false;
        private float _targetX;
        private Camera _mainCamera;
        
        private void Start()
        {
            _mainCamera = Camera.main;
            
            if (_mainCamera == null)
            {
                Debug.LogError("[WalkController] No main camera found! Cannot proceed.");
                enabled = false;
                return;
            }
            
            // Validate and spawn rider
            if (_riderPrefab == null)
            {
                Debug.LogWarning("[WalkController] _riderPrefab not assigned, attempting to load from Resources...");
                
                // Try to load from Resources
                _riderPrefab = Resources.Load<GameObject>("Adventure/HoverRider");
                
                if (_riderPrefab == null)
                {
                    Debug.LogWarning("[WalkController] HoverRider prefab not found in Resources, creating dynamically...");
                    _riderPrefab = CreateRiderAtRuntime();
                }
                
                if (_riderPrefab == null)
                {
                    Debug.LogError("[WalkController] Failed to create rider! Cannot proceed.");
                    enabled = false;
                    return;
                }
                
                Debug.Log("[WalkController] ✓ Rider loaded/created successfully at runtime");
            }
            
            Vector3 startPos = new Vector3(-5f, _groundY, 0f);
            
            // Resume from current encounter index
            var flow = GameFlowManager.Instance;
            if (flow != null)
            {
                startPos.x = -5f + (flow.CurrentEncounterIndex * _checkpointDistance);
            }
            
            _riderInstance = Instantiate(_riderPrefab, startPos, Quaternion.identity);
            
            if (_riderInstance == null)
            {
                Debug.LogError("[WalkController] Failed to instantiate rider prefab!");
                enabled = false;
                return;
            }
            
            _hoverRide = _riderInstance.GetComponent<HoverRide>();
            
            // Scale rider to ~1/3 screen height
            ScaleRider();
            
            // Position camera
            Vector3 camPos = _mainCamera.transform.position;
            camPos.x = _riderInstance.transform.position.x;
            _mainCamera.transform.position = camPos;
            
            // Calculate target checkpoint
            _targetX = _riderInstance.transform.position.x + _checkpointDistance;
            _isRiding = true;
            
            if (_hoverRide != null)
            {
                _hoverRide.SetMoving(true);
            }
            
            Debug.Log($"[WalkController] Hero riding to checkpoint at x={_targetX:F1}");
        }
        
        private void ScaleRider()
        {
            if (_riderInstance == null || _mainCamera == null) return;
            
            SpriteRenderer sr = _riderInstance.GetComponentInChildren<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;
            
            // Get sprite bounds in world space
            Bounds spriteBounds = sr.bounds;
            
            float screenHeight = _mainCamera.orthographicSize * 2f;
            float targetWorldHeight = screenHeight * 0.33f; // ~1/3 screen height
            float scale = targetWorldHeight / spriteBounds.size.y;
            
            _riderInstance.transform.localScale = Vector3.one * scale;
        }
        
        private void Update()
        {
            if (!_isRiding || _riderInstance == null) return;
            
            // Move rider
            Vector3 pos = _riderInstance.transform.position;
            pos.x += _rideSpeed * Time.deltaTime;
            _riderInstance.transform.position = pos;
            
            // Move camera
            if (_mainCamera != null)
            {
                Vector3 camPos = _mainCamera.transform.position;
                camPos.x = Mathf.Lerp(camPos.x, pos.x, Time.deltaTime * 3f);
                _mainCamera.transform.position = camPos;
            }
            
            // Check if reached checkpoint
            if (pos.x >= _targetX)
            {
                _isRiding = false;
                
                if (_hoverRide != null)
                {
                    _hoverRide.SetMoving(false);
                }
                
                Debug.Log("[WalkController] Reached checkpoint, starting next encounter");
                
                // Trigger next encounter after short delay
                Invoke(nameof(TriggerEncounter), 0.5f);
            }
        }
        
        private void TriggerEncounter()
        {
            GameFlowManager.Instance.StartNextEncounter();
        }
        
        /// <summary>
        /// Runtime fallback: Create rider GameObject from sprite if prefab not available
        /// </summary>
        private GameObject CreateRiderAtRuntime()
        {
            // Try to load hero_ride sprite from Resources
            Sprite riderSprite = Resources.Load<Sprite>("hero_ride");
            
            if (riderSprite == null)
            {
                // Try to find it in Assets
                #if UNITY_EDITOR
                riderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/hero_ride.png");
                #endif
            }
            
            if (riderSprite == null)
            {
                Debug.LogError("[WalkController] hero_ride sprite not found!");
                return null;
            }
            
            // Create rider GameObject
            var riderObj = new GameObject("RuntimeHoverRider");
            
            // Sprite renderer
            var spriteObj = new GameObject("RiderSprite");
            spriteObj.transform.SetParent(riderObj.transform);
            var sr = spriteObj.AddComponent<SpriteRenderer>();
            sr.sprite = riderSprite;
            sr.sortingOrder = 30;
            
            // Add HoverRide script
            var hoverRide = spriteObj.AddComponent<HoverRide>();
            
            // Create simple glow
            var glowObj = new GameObject("Glow");
            glowObj.transform.SetParent(riderObj.transform);
            glowObj.transform.localPosition = new Vector3(0, -0.5f, 0);
            glowObj.transform.localScale = new Vector3(1.5f, 0.5f, 1f);
            
            var glowSr = glowObj.AddComponent<SpriteRenderer>();
            glowSr.color = new Color(0, 1, 1, 0.4f);
            glowSr.sortingOrder = 5;
            
            // Create simple circle sprite for glow
            Texture2D glowTex = new Texture2D(64, 64);
            Color[] pixels = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(32, 32));
                    float alpha = Mathf.Clamp01(1f - (dist / 32f));
                    alpha = Mathf.Pow(alpha, 2f);
                    pixels[y * 64 + x] = new Color(1, 1, 1, alpha);
                }
            }
            glowTex.SetPixels(pixels);
            glowTex.Apply();
            
            glowSr.sprite = Sprite.Create(glowTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            
            // Add trail
            var trail = spriteObj.AddComponent<TrailRenderer>();
            trail.time = 0.3f;
            trail.startWidth = 0.3f;
            trail.endWidth = 0.05f;
            trail.startColor = new Color(0, 1, 1, 0.6f);
            trail.endColor = new Color(0, 0.5f, 1, 0);
            trail.enabled = false;
            
            Debug.Log("[WalkController] ✓ Created rider at runtime from hero_ride sprite");
            
            return riderObj;
        }
    }
}
