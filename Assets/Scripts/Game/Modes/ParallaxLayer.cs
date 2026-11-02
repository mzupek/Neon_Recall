using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Single parallax scrolling layer with seamless horizontal tiling.
    /// Follows camera movement at a speed factor.
    /// </summary>
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField] private float _scrollSpeed = 0.5f; // 0 = static, 1 = camera speed
        [SerializeField] private float _layerWidth = 10f; // Width before loop
        
        private Transform _cameraTransform;
        private Vector3 _lastCameraPosition;
        private float _startX;
        
        public float ScrollSpeed
        {
            get => _scrollSpeed;
            set => _scrollSpeed = value;
        }
        
        private void Start()
        {
            _cameraTransform = Camera.main.transform;
            _lastCameraPosition = _cameraTransform.position;
            _startX = transform.position.x;
            
            // Calculate layer width from sprite if not set
            if (_layerWidth <= 0f)
            {
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    _layerWidth = sr.sprite.bounds.size.x;
                }
            }
            
            // Scale sprite to camera height for full coverage
            ScaleToCamera();
        }
        
        private void ScaleToCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;
            
            // Calculate camera view size in world units
            float camHeight = cam.orthographicSize * 2f;
            float camWidth = camHeight * cam.aspect;
            
            // Get sprite size in world units (accounting for current scale)
            float spriteWorldHeight = sr.sprite.bounds.size.y;
            float spriteWorldWidth = sr.sprite.bounds.size.x;
            
            // Scale to match camera height (or appropriate portion for this layer)
            float scaleY = camHeight / spriteWorldHeight;
            
            // For foreground/cables, scale down
            if (gameObject.name.Contains("foreground"))
            {
                scaleY *= 0.3f; // Thin foreground layer
            }
            
            transform.localScale = new Vector3(scaleY, scaleY, 1f);
            
            // Update layer width after scaling
            _layerWidth = spriteWorldWidth * scaleY;
            
            Debug.Log($"[ParallaxLayer] {gameObject.name} scaled to {scaleY:F2}x (cam: {camHeight:F1}x{camWidth:F1}, layer width: {_layerWidth:F1})");
        }
        
        private void LateUpdate()
        {
            if (_cameraTransform == null) return;
            
            // Calculate camera movement
            Vector3 deltaMovement = _cameraTransform.position - _lastCameraPosition;
            
            // Move layer at parallax speed
            transform.position += new Vector3(deltaMovement.x * _scrollSpeed, 0, 0);
            
            // Seamless looping
            float cameraX = _cameraTransform.position.x;
            float offsetFromStart = transform.position.x - _startX;
            
            if (offsetFromStart > _layerWidth * 0.5f)
            {
                transform.position = new Vector3(transform.position.x - _layerWidth, transform.position.y, transform.position.z);
                _startX -= _layerWidth;
            }
            else if (offsetFromStart < -_layerWidth * 0.5f)
            {
                transform.position = new Vector3(transform.position.x + _layerWidth, transform.position.y, transform.position.z);
                _startX += _layerWidth;
            }
            
            _lastCameraPosition = _cameraTransform.position;
        }
    }
}
