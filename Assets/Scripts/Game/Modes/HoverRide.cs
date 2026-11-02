using UnityEngine;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Visual effects for hover board riding: idle bob, movement lean, glow, and trail.
    /// Attach to the rider sprite GameObject.
    /// </summary>
    public class HoverRide : MonoBehaviour
    {
        [Header("Idle Bob")]
        [SerializeField] private float _bobAmplitude = 0.1f;
        [SerializeField] private float _bobFrequency = 2f;
        
        [Header("Movement Lean")]
        [SerializeField] private float _leanAngle = 8f;
        [SerializeField] private float _leanSpeed = 3f;
        
        [Header("Squash")]
        [SerializeField] private bool _enableSquash = true;
        [SerializeField] private float _squashAmount = 0.05f;
        
        [Header("Glow & Trail")]
        [SerializeField] private GameObject _glowObject;
        [SerializeField] private TrailRenderer _trail;
        
        private Vector3 _startPosition;
        private float _bobTime;
        private float _currentLean;
        private float _targetLean;
        private bool _isMoving;
        private SpriteRenderer _glowRenderer;
        private float _glowPulseTime;
        
        private void Start()
        {
            _startPosition = transform.localPosition;
            
            // Set up glow if it exists
            if (_glowObject != null)
            {
                _glowRenderer = _glowObject.GetComponent<SpriteRenderer>();
            }
            
            // Disable trail initially
            if (_trail != null)
            {
                _trail.enabled = false;
            }
        }
        
        private void Update()
        {
            // Idle bob (sine wave)
            _bobTime += Time.deltaTime * _bobFrequency;
            float bobOffset = Mathf.Sin(_bobTime) * _bobAmplitude;
            
            Vector3 pos = _startPosition;
            pos.y += bobOffset;
            transform.localPosition = pos;
            
            // Lean rotation
            _currentLean = Mathf.Lerp(_currentLean, _targetLean, Time.deltaTime * _leanSpeed);
            Quaternion rotation = Quaternion.Euler(0, 0, _currentLean);
            
            // Optional squash based on speed
            Vector3 scale = Vector3.one;
            if (_enableSquash && _isMoving)
            {
                float squash = 1f - _squashAmount;
                float stretch = 1f + _squashAmount * 0.5f;
                scale = new Vector3(stretch, squash, 1f);
            }
            
            transform.localRotation = rotation;
            transform.localScale = scale;
            
            // Glow pulse
            if (_glowRenderer != null)
            {
                _glowPulseTime += Time.deltaTime * 3f;
                float alpha = 0.3f + 0.2f * Mathf.Sin(_glowPulseTime);
                Color c = _glowRenderer.color;
                c.a = alpha;
                _glowRenderer.color = c;
            }
        }
        
        /// <summary>
        /// Call when movement starts
        /// </summary>
        public void SetMoving(bool moving)
        {
            _isMoving = moving;
            _targetLean = moving ? _leanAngle : 0f;
            
            if (_trail != null)
            {
                _trail.enabled = moving;
            }
        }
    }
}
