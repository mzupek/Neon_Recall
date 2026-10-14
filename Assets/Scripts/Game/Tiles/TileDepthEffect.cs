using System.Collections;
using NeonRecall.Game.Config;
using UnityEngine;

namespace NeonRecall.Game.Tiles
{
    /// <summary>
    /// Adds depth effect to tiles: darker edge/bottom and drop shadow.
    /// Creates child SpriteRenderers for shadow and edge layers.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class TileDepthEffect : MonoBehaviour
    {
        private BoardTransitionConfig _config;
        private SpriteRenderer _mainRenderer;
        private SpriteRenderer _shadowRenderer;
        private SpriteRenderer _edgeRenderer;
        private Color _originalColor;
        private Vector3 _originalPosition;
        private bool _isPressed = false;

        public void Initialize(Color tileColor)
        {
            LoadConfig();
            
            if (!_config.enableTileDepth)
                return;

            _mainRenderer = GetComponent<SpriteRenderer>();
            if (_mainRenderer == null) return;

            _originalColor = tileColor;
            _originalPosition = transform.localPosition;

            CreateDepthLayers();
        }

        private void LoadConfig()
        {
            if (_config == null)
            {
                _config = Resources.Load<BoardTransitionConfig>("BoardTransitionConfig_Default");
                if (_config == null)
                {
                    _config = ScriptableObject.CreateInstance<BoardTransitionConfig>();
                }
            }
        }

        private void CreateDepthLayers()
        {
            if (_mainRenderer == null || _mainRenderer.sprite == null)
                return;

            // Create shadow layer (behind tile)
            GameObject shadowObj = new GameObject("TileShadow");
            shadowObj.transform.SetParent(transform, false);
            shadowObj.transform.localPosition = new Vector3(_config.shadowOffset.x, _config.shadowOffset.y, 0.01f);
            
            _shadowRenderer = shadowObj.AddComponent<SpriteRenderer>();
            _shadowRenderer.sprite = _mainRenderer.sprite;
            _shadowRenderer.color = _config.shadowTint;
            _shadowRenderer.sortingLayerID = _mainRenderer.sortingLayerID;
            _shadowRenderer.sortingOrder = _mainRenderer.sortingOrder - 2;
            _shadowRenderer.material = _mainRenderer.material;

            // Create edge layer (behind tile, above shadow)
            GameObject edgeObj = new GameObject("TileEdge");
            edgeObj.transform.SetParent(transform, false);
            edgeObj.transform.localPosition = new Vector3(_config.edgeOffset.x, _config.edgeOffset.y, 0.005f);
            
            _edgeRenderer = edgeObj.AddComponent<SpriteRenderer>();
            _edgeRenderer.sprite = _mainRenderer.sprite;
            
            // Darken the tile color for edge
            Color edgeColor = _originalColor * _config.edgeDarkenAmount;
            edgeColor.a = _originalColor.a;
            _edgeRenderer.color = edgeColor;
            _edgeRenderer.sortingLayerID = _mainRenderer.sortingLayerID;
            _edgeRenderer.sortingOrder = _mainRenderer.sortingOrder - 1;
            _edgeRenderer.material = _mainRenderer.material;
        }

        /// <summary>
        /// Presses the tile down toward its shadow.
        /// </summary>
        public void PressDown()
        {
            if (!_config.enableTileDepth || _isPressed)
                return;

            StartCoroutine(PressCoroutine());
        }

        private IEnumerator PressCoroutine()
        {
            _isPressed = true;

            Vector3 pressOffset = new Vector3(
                _config.shadowOffset.x * _config.pressDepth,
                _config.shadowOffset.y * _config.pressDepth,
                0f
            );

            Vector3 startPos = transform.localPosition;
            Vector3 targetPos = _originalPosition + pressOffset;

            // Press down
            float elapsed = 0f;
            float halfDuration = _config.pressDuration * 0.5f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / halfDuration;
                transform.localPosition = Vector3.Lerp(startPos, targetPos, t);
                
                // Shrink edge slightly
                if (_edgeRenderer != null)
                {
                    float edgeScale = Mathf.Lerp(1f, 0.7f, t);
                    _edgeRenderer.transform.localScale = Vector3.one * edgeScale;
                }
                
                yield return null;
            }

            // Spring back
            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / halfDuration;
                // Ease out elastic
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                transform.localPosition = Vector3.Lerp(targetPos, _originalPosition, ease);
                
                if (_edgeRenderer != null)
                {
                    float edgeScale = Mathf.Lerp(0.7f, 1f, ease);
                    _edgeRenderer.transform.localScale = Vector3.one * edgeScale;
                }
                
                yield return null;
            }

            transform.localPosition = _originalPosition;
            if (_edgeRenderer != null)
            {
                _edgeRenderer.transform.localScale = Vector3.one;
            }

            _isPressed = false;
        }

        /// <summary>
        /// Updates colors when tile color changes.
        /// </summary>
        public void UpdateColor(Color newColor)
        {
            _originalColor = newColor;
            
            if (_edgeRenderer != null)
            {
                Color edgeColor = newColor * _config.edgeDarkenAmount;
                edgeColor.a = newColor.a;
                _edgeRenderer.color = edgeColor;
            }
        }

        private void OnDestroy()
        {
            // Child renderers will be destroyed automatically
        }
    }
}
