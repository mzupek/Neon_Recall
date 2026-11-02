using System.Collections;
using UnityEngine;
using NeonRecall.Game.Pattern;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Adventure Mode: Auto-scrolling side-scroller with pattern-based encounters.
    /// The character walks automatically, stops at encounters, solves them with pattern recall.
    /// </summary>
    public class AdventureMode : MonoBehaviour
    {
        [Header("Hero")]
        [SerializeField] private GameObject _heroPrefab;
        [SerializeField] private float _walkSpeed = 2f;
        
        [Header("Encounters")]
        [SerializeField] private EncounterController _encounterController;
        
        [Header("References")]
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private Camera _mainCamera;
        
        private GameObject _heroInstance;
        private Animator _heroAnimator;
        private bool _isWalking;
        private Vector3 _targetPosition;
        
        private void Awake()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }
            
            if (_patternManager == null)
            {
                _patternManager = FindObjectOfType<PatternManager>();
            }
        }
        
        public void StartAdventure()
        {
            // Spawn hero at start position
            if (_heroPrefab != null && _heroInstance == null)
            {
                _heroInstance = Instantiate(_heroPrefab, new Vector3(-8f, 0f, 0f), Quaternion.identity);
                _heroAnimator = _heroInstance.GetComponent<Animator>();
            }
            
            // Start walking to first encounter
            StartWalkingToNextEncounter();
        }
        
        public void StartWalkingToNextEncounter()
        {
            _isWalking = true;
            if (_heroAnimator != null)
            {
                _heroAnimator.speed = 1f;
            }
        }
        
        public void StopWalking()
        {
            _isWalking = false;
            if (_heroAnimator != null)
            {
                _heroAnimator.speed = 0f;
            }
        }
        
        private void Update()
        {
            if (_isWalking && _heroInstance != null)
            {
                // Move hero to the right
                _heroInstance.transform.position += Vector3.right * _walkSpeed * Time.deltaTime;
                
                // Move camera to follow
                if (_mainCamera != null)
                {
                    Vector3 camPos = _mainCamera.transform.position;
                    camPos.x = _heroInstance.transform.position.x;
                    _mainCamera.transform.position = camPos;
                }
            }
        }
    }
}
