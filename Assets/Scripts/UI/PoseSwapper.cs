using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using NeonRecall.Data;

namespace NeonRecall.UI
{
    /// <summary>
    /// Handles character pose swapping with quick flash and shake effects.
    /// Reusable component for hero and enemy portraits in battle.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class PoseSwapper : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Image _image;
        [SerializeField] private CharacterData _characterData;
        
        [Header("Animation Settings")]
        [SerializeField] private float _flashDuration = 0.1f;
        [SerializeField] private float _shakeMagnitude = 5f;
        [SerializeField] private float _shakeDuration = 0.15f;
        
        private Vector3 _originalPosition;
        private string _currentPose = "ready";
        private Coroutine _flashCoroutine;
        private Coroutine _shakeCoroutine;
        
        private void Awake()
        {
            if (_image == null)
            {
                _image = GetComponent<Image>();
            }
            
            _originalPosition = transform.localPosition;
        }
        
        /// <summary>
        /// Set character data and load initial pose.
        /// </summary>
        public void SetCharacter(CharacterData characterData)
        {
            _characterData = characterData;
            
            if (_characterData != null)
            {
                SetPose("ready", animated: false);
            }
        }
        
        /// <summary>
        /// Switch to a new pose with optional flash and shake.
        /// </summary>
        public void SetPose(string poseKey, bool animated = true)
        {
            if (_characterData == null)
            {
                Debug.LogWarning($"[PoseSwapper] Cannot set pose '{poseKey}': no character data");
                return;
            }
            
            _currentPose = poseKey;
            Sprite newSprite = _characterData.GetPose(poseKey);
            
            if (newSprite != null)
            {
                _image.sprite = newSprite;
                _image.preserveAspect = true;
                
                if (animated)
                {
                    PlayFlash();
                    PlayShake();
                }
                
                Debug.Log($"[PoseSwapper] {_characterData.displayName} → {poseKey}");
            }
            else
            {
                Debug.LogWarning($"[PoseSwapper] Pose '{poseKey}' not found for {_characterData.displayName}");
            }
        }
        
        /// <summary>
        /// Quick white flash effect.
        /// </summary>
        private void PlayFlash()
        {
            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
            }
            
            _flashCoroutine = StartCoroutine(FlashRoutine());
        }
        
        private IEnumerator FlashRoutine()
        {
            Color originalColor = _image.color;
            
            // Flash to white
            _image.color = Color.white;
            yield return new WaitForSeconds(_flashDuration);
            
            // Fade back
            float elapsed = 0f;
            while (elapsed < _flashDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _flashDuration;
                _image.color = Color.Lerp(Color.white, originalColor, t);
                yield return null;
            }
            
            _image.color = originalColor;
            _flashCoroutine = null;
        }
        
        /// <summary>
        /// Small shake effect.
        /// </summary>
        private void PlayShake()
        {
            if (_shakeCoroutine != null)
            {
                StopCoroutine(_shakeCoroutine);
            }
            
            _shakeCoroutine = StartCoroutine(ShakeRoutine());
        }
        
        private IEnumerator ShakeRoutine()
        {
            float elapsed = 0f;
            
            while (elapsed < _shakeDuration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / _shakeDuration;
                
                // Damped shake
                float magnitude = _shakeMagnitude * (1f - t);
                Vector3 offset = new Vector3(
                    Random.Range(-magnitude, magnitude),
                    Random.Range(-magnitude, magnitude),
                    0f
                );
                
                transform.localPosition = _originalPosition + offset;
                yield return null;
            }
            
            // Return to original position
            transform.localPosition = _originalPosition;
            _shakeCoroutine = null;
        }
        
        /// <summary>
        /// Get current pose key.
        /// </summary>
        public string GetCurrentPose()
        {
            return _currentPose;
        }
    }
}
