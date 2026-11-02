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
                Debug.LogError("[WalkController] _riderPrefab is not assigned! Cannot spawn rider. Please run 'Neon Recall > Build Adventure MVP'.");
                enabled = false;
                return;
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
    }
}
