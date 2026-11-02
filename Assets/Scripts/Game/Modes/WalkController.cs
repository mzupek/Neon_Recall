using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Manages hero walking to checkpoints in Adventure_Walk scene.
    /// Parallax layers scroll as hero walks.
    /// Stops at checkpoint and triggers next encounter.
    /// </summary>
    public class WalkController : MonoBehaviour
    {
        [SerializeField] private GameObject _heroPrefab;
        [SerializeField] private float _walkSpeed = 2f;
        [SerializeField] private float _groundY = -2f;
        [SerializeField] private float _checkpointDistance = 10f;
        
        private GameObject _heroInstance;
        private Animator _heroAnimator;
        private bool _isWalking = false;
        private float _targetX;
        private Camera _mainCamera;
        
        private void Start()
        {
            _mainCamera = Camera.main;
            
            // Spawn hero
            if (_heroPrefab != null)
            {
                Vector3 startPos = new Vector3(-5f, _groundY, 0f);
                
                // Resume from current encounter index
                var flow = GameFlowManager.Instance;
                startPos.x = -5f + (flow.CurrentEncounterIndex * _checkpointDistance);
                
                _heroInstance = Instantiate(_heroPrefab, startPos, Quaternion.identity);
                _heroAnimator = _heroInstance.GetComponent<Animator>();
                
                // Scale hero to ~35% screen height
                ScaleHero();
            }
            
            // Position camera
            if (_mainCamera != null && _heroInstance != null)
            {
                Vector3 camPos = _mainCamera.transform.position;
                camPos.x = _heroInstance.transform.position.x;
                _mainCamera.transform.position = camPos;
            }
            
            // Calculate target checkpoint
            _targetX = _heroInstance.transform.position.x + _checkpointDistance;
            _isWalking = true;
            
            if (_heroAnimator != null)
            {
                _heroAnimator.SetBool("Walking", true);
            }
            
            Debug.Log($"[WalkController] Hero walking to checkpoint at x={_targetX:F1}");
        }
        
        private void ScaleHero()
        {
            if (_heroInstance == null || _mainCamera == null) return;
            
            Renderer[] renderers = _heroInstance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            
            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }
            
            float screenHeight = _mainCamera.orthographicSize * 2f;
            float targetWorldHeight = screenHeight * 0.35f;
            float scale = targetWorldHeight / combinedBounds.size.y;
            
            _heroInstance.transform.localScale = Vector3.one * scale;
        }
        
        private void Update()
        {
            if (!_isWalking || _heroInstance == null) return;
            
            // Move hero
            Vector3 pos = _heroInstance.transform.position;
            pos.x += _walkSpeed * Time.deltaTime;
            _heroInstance.transform.position = pos;
            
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
                _isWalking = false;
                
                if (_heroAnimator != null)
                {
                    _heroAnimator.SetBool("Walking", false);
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
