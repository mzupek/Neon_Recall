using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Seamlessly tiled parallax layer that fills the camera view at any aspect ratio.
    /// Automatically scales to camera height and tiles horizontally.
    /// </summary>
    public class ParallaxLayer : MonoBehaviour
    {
        [SerializeField] private float _scrollSpeed = 0.1f;
        [SerializeField] private int _sortingOrder = 0;
        
        private Camera _mainCamera;
        private SpriteRenderer[] _tileRenderers;
        private float _spriteWidth;
        private Vector3 _startPosition;
        
        private void Start()
        {
            _mainCamera = Camera.main;
            
            if (_mainCamera == null)
            {
                Debug.LogError($"[ParallaxLayer] {gameObject.name}: No main camera found!");
                enabled = false;
                return;
            }
            
            _startPosition = transform.position;
            SetupTiles();
        }
        
        private void SetupTiles()
        {
            _tileRenderers = GetComponentsInChildren<SpriteRenderer>();
            
            if (_tileRenderers.Length == 0)
            {
                Debug.LogError($"[ParallaxLayer] {gameObject.name}: No SpriteRenderers found in children!");
                return;
            }
            
            // Get sprite dimensions
            SpriteRenderer firstRenderer = _tileRenderers[0];
            if (firstRenderer.sprite == null)
            {
                Debug.LogError($"[ParallaxLayer] {gameObject.name}: First tile has no sprite assigned!");
                return;
            }
            
            _spriteWidth = firstRenderer.sprite.bounds.size.x;
            
            // Set sorting order for all tiles
            foreach (var sr in _tileRenderers)
            {
                sr.sortingOrder = _sortingOrder;
            }
            
            // Scale to fit camera height
            float cameraHeight = _mainCamera.orthographicSize * 2f;
            float spriteHeight = firstRenderer.sprite.bounds.size.y;
            float scale = cameraHeight / spriteHeight;
            transform.localScale = new Vector3(scale, scale, 1f);
            
            _spriteWidth *= scale;
            
            Debug.Log($"[ParallaxLayer] {gameObject.name}: Scaled to {scale:F2}x, sprite width = {_spriteWidth:F2}");
        }
        
        private void Update()
        {
            if (_mainCamera == null || _tileRenderers == null || _tileRenderers.Length == 0)
                return;
            
            // Parallax scrolling relative to camera movement
            float cameraX = _mainCamera.transform.position.x;
            float parallaxOffset = cameraX * _scrollSpeed;
            
            Vector3 newPos = _startPosition;
            newPos.x -= parallaxOffset;
            transform.position = newPos;
            
            // Wrap tiles seamlessly
            float cameraMinX = cameraX - _mainCamera.orthographicSize * _mainCamera.aspect - _spriteWidth;
            float cameraMaxX = cameraX + _mainCamera.orthographicSize * _mainCamera.aspect + _spriteWidth;
            
            foreach (var tileRenderer in _tileRenderers)
            {
                Vector3 tileWorldPos = tileRenderer.transform.position;
                
                // Wrap left
                if (tileWorldPos.x < cameraMinX)
                {
                    tileWorldPos.x += _spriteWidth * _tileRenderers.Length;
                    tileRenderer.transform.position = tileWorldPos;
                }
                // Wrap right
                else if (tileWorldPos.x > cameraMaxX)
                {
                    tileWorldPos.x -= _spriteWidth * _tileRenderers.Length;
                    tileRenderer.transform.position = tileWorldPos;
                }
            }
        }
    }
}
