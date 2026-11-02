using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NeonRecall.Game.Pattern;
using NeonRecall.Game.Board;

namespace NeonRecall.Game.Modes
{
    /// <summary>
    /// Restructured Adventure Mode: Walk-to-puzzle flow with parallax scrolling,
    /// position-based stops, and full-screen puzzle transitions.
    /// </summary>
    public class AdventureModeRestructured : MonoBehaviour
    {
        [Header("Hero")]
        [SerializeField] private GameObject _heroPrefab;
        [SerializeField] private Transform _heroTransform;
        [SerializeField] private float _walkSpeed = 2f;
        [SerializeField] private float _groundY = -2f; // Ground line at 20-25% from bottom
        
        [Header("Camera")]
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private float _cameraFollowSpeed = 3f;
        
        [Header("Interaction Points")]
        [SerializeField] private List<InteractionPoint> _interactionPoints = new List<InteractionPoint>();
        [SerializeField] private float _interactionDistance = 0.5f;
        
        [Header("Puzzle View")]
        [SerializeField] private Canvas _puzzleCanvas;
        [SerializeField] private BoardSpawner _boardSpawner;
        [SerializeField] private PatternManager _patternManager;
        [SerializeField] private CanvasGroup _walkViewGroup;
        [SerializeField] private CanvasGroup _puzzleViewGroup;
        
        [Header("Encounter Controller")]
        [SerializeField] private EncounterController _encounterController;
        [SerializeField] private UI.AdventureHUD _hud;
        
        private GameObject _heroInstance;
        private Animator _heroAnimator;
        private bool _isWalking;
        private int _currentInteractionIndex = 0;
        private InteractionPoint _currentInteraction;
        private bool _inPuzzleMode;
        
        public Transform HeroTransform => _heroTransform != null ? _heroTransform : (_heroInstance != null ? _heroInstance.transform : null);
        public bool IsWalking => _isWalking;
        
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
            
            if (_boardSpawner == null)
            {
                _boardSpawner = FindObjectOfType<BoardSpawner>();
            }
            
            if (_encounterController == null)
            {
                _encounterController = FindObjectOfType<EncounterController>();
            }
            
            if (_hud == null)
            {
                _hud = FindFirstObjectByType<UI.AdventureHUD>();
            }
            
            // Subscribe to encounter completion
            if (_encounterController != null)
            {
                _encounterController.OnEncounterComplete += OnEncounterFinished;
            }
        }
        
        private void OnDestroy()
        {
            if (_encounterController != null)
            {
                _encounterController.OnEncounterComplete -= OnEncounterFinished;
            }
        }
        
        private void OnEncounterFinished(bool success)
        {
            Debug.Log($"[AdventureMode] Encounter finished: {(success ? "SUCCESS" : "FAILURE")}");
            StartCoroutine(ReturnToWalkView());
        }
        
        private IEnumerator ReturnToWalkView()
        {
            yield return new WaitForSeconds(0.5f);
            
            // Transition back to walk view
            yield return StartCoroutine(TransitionToWalkView());
            
            Debug.Log("[AdventureMode] Returned to walk view, resuming walking");
            
            // Resume walking
            StartWalking();
        }
        
        public void StartAdventure()
        {
            // Spawn hero at start position
            if (_heroPrefab != null && _heroInstance == null)
            {
                Vector3 startPos = new Vector3(-5f, _groundY, 0f);
                _heroInstance = Instantiate(_heroPrefab, startPos, Quaternion.identity);
                _heroTransform = _heroInstance.transform;
                _heroAnimator = _heroInstance.GetComponent<Animator>();
                
                // Scale hero to 35-40% screen height
                ScaleHeroToScreen();
            }
            
            // Position camera
            if (_mainCamera != null && _heroInstance != null)
            {
                Vector3 camPos = _mainCamera.transform.position;
                camPos.x = _heroInstance.transform.position.x;
                _mainCamera.transform.position = camPos;
            }
            
            // Ensure puzzle view is hidden
            ShowWalkView();
            
            // Start walking
            StartWalking();
        }
        
        private void ScaleHeroToScreen()
        {
            if (_heroInstance == null || _mainCamera == null) return;
            
            // Get ALL renderer bounds (rig has multiple sprites)
            Renderer[] renderers = _heroInstance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            
            // Calculate combined bounds
            Bounds combinedBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combinedBounds.Encapsulate(renderers[i].bounds);
            }
            
            // Target: hero should be 35-40% of screen height
            float targetScreenHeight = 0.375f; // 37.5% average
            float screenHeight = _mainCamera.orthographicSize * 2f;
            float targetWorldHeight = screenHeight * targetScreenHeight;
            
            // Calculate scale from COMBINED height
            float currentHeight = combinedBounds.size.y;
            float scale = targetWorldHeight / currentHeight;
            
            _heroInstance.transform.localScale = Vector3.one * scale;
            
            // Adjust position so feet are on ground line
            float heroBottom = combinedBounds.min.y;
            float offsetY = _groundY - (heroBottom * scale);
            Vector3 pos = _heroInstance.transform.position;
            pos.y = offsetY;
            _heroInstance.transform.position = pos;
            
            Debug.Log($"[AdventureMode] Scaled hero to {scale:F2}x (combined height: {currentHeight:F2}, screen: {screenHeight:F2}, target: {targetWorldHeight:F2})");
        }
        
        public void StartWalking()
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
                _heroAnimator.speed = 0f; // Pause on last frame (no idle clip yet)
            }
        }
        
        private void Update()
        {
            if (_inPuzzleMode) return;
            
            // Walking
            if (_isWalking && _heroInstance != null)
            {
                _heroInstance.transform.position += Vector3.right * _walkSpeed * Time.deltaTime;
                
                // Check for interaction points
                CheckInteractionPoints();
            }
            
            // Camera follow
            if (_mainCamera != null && _heroInstance != null)
            {
                Vector3 targetPos = _mainCamera.transform.position;
                targetPos.x = Mathf.Lerp(targetPos.x, _heroInstance.transform.position.x, _cameraFollowSpeed * Time.deltaTime);
                _mainCamera.transform.position = targetPos;
            }
        }
        
        private void CheckInteractionPoints()
        {
            if (_currentInteractionIndex >= _interactionPoints.Count) return;
            
            InteractionPoint nextPoint = _interactionPoints[_currentInteractionIndex];
            if (nextPoint.IsTriggered) return;
            
            // Check distance
            float distance = Mathf.Abs(_heroInstance.transform.position.x - nextPoint.transform.position.x);
            
            if (distance < _interactionDistance)
            {
                // Reached interaction point
                StopWalking();
                _currentInteraction = nextPoint;
                nextPoint.Trigger();
                
                // Start encounter sequence
                StartCoroutine(StartEncounterSequence());
            }
        }
        
        private IEnumerator StartEncounterSequence()
        {
            yield return new WaitForSeconds(0.5f);
            
            // Show prompt
            Debug.Log($"[AdventureMode] Encounter: {_currentInteraction.EncounterName} - {_currentInteraction.PromptText}");
            
            if (_hud != null)
            {
                _hud.ShowEncounterStart(_currentInteraction.EncounterName);
            }
            
            // Auto-dismiss after 1.5s
            yield return new WaitForSeconds(1.5f);
            
            // Transition to puzzle view (board activated, centered, scaled, backgrounds dimmed)
            yield return StartCoroutine(TransitionToPuzzleView());
            
            Debug.Log("[AdventureMode] Puzzle view ready, starting pattern...");
            
            // NOW start the pattern through EncounterController
            if (_encounterController != null)
            {
                _encounterController.StartPattern(_currentInteraction);
            }
        }
        
        private IEnumerator TransitionToPuzzleView()
        {
            _inPuzzleMode = true;
            
            // Fade out walk view, fade in puzzle view
            float duration = 0.5f;
            float elapsed = 0f;
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                
                if (_walkViewGroup != null)
                {
                    _walkViewGroup.alpha = 1f - t;
                }
                
                if (_puzzleViewGroup != null)
                {
                    _puzzleViewGroup.alpha = t;
                }
                
                yield return null;
            }
            
            // Ensure final state
            if (_walkViewGroup != null) _walkViewGroup.alpha = 0f;
            if (_puzzleViewGroup != null) _puzzleViewGroup.alpha = 1f;
            
            ShowPuzzleView();
        }
        
        private IEnumerator TransitionToWalkView()
        {
            float duration = 0.5f;
            float elapsed = 0f;
            
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                
                if (_puzzleViewGroup != null)
                {
                    _puzzleViewGroup.alpha = 1f - t;
                }
                
                if (_walkViewGroup != null)
                {
                    _walkViewGroup.alpha = t;
                }
                
                yield return null;
            }
            
            // Ensure final state
            if (_puzzleViewGroup != null) _puzzleViewGroup.alpha = 0f;
            if (_walkViewGroup != null) _walkViewGroup.alpha = 1f;
            
            ShowWalkView();
            _inPuzzleMode = false;
        }
        
        private void ShowWalkView()
        {
            if (_walkViewGroup != null)
            {
                _walkViewGroup.alpha = 1f;
                _walkViewGroup.blocksRaycasts = true;
            }
            
            if (_puzzleViewGroup != null)
            {
                _puzzleViewGroup.alpha = 0f;
                _puzzleViewGroup.blocksRaycasts = false;
            }
            
            // Hide tile board
            if (_boardSpawner != null)
            {
                _boardSpawner.gameObject.SetActive(false);
            }
            
            // Dim parallax backgrounds (restore)
            SetParallaxAlpha(1f);
        }
        
        private void ShowPuzzleView()
        {
            if (_puzzleViewGroup != null)
            {
                _puzzleViewGroup.alpha = 1f;
                _puzzleViewGroup.blocksRaycasts = true;
            }
            
            if (_walkViewGroup != null)
            {
                _walkViewGroup.alpha = 0f;
                _walkViewGroup.blocksRaycasts = false;
            }
            
            // Show and position board for puzzle
            if (_boardSpawner != null)
            {
                _boardSpawner.gameObject.SetActive(true);
                PositionAndScaleBoardForPuzzle();
            }
            
            // Dim parallax backgrounds during puzzle
            SetParallaxAlpha(0.2f);
        }
        
        private void SetParallaxAlpha(float alpha)
        {
            var parallaxLayers = FindObjectsOfType<ParallaxLayer>();
            foreach (var layer in parallaxLayers)
            {
                var sr = layer.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    Color col = sr.color;
                    col.a = alpha;
                    sr.color = col;
                }
            }
        }
        
        private void PositionAndScaleBoardForPuzzle()
        {
            Debug.Log($"[AdventureMode] PositionAndScaleBoardForPuzzle called. BoardSpawner={(_boardSpawner != null)}, Camera={(_mainCamera != null)}");
            
            if (_boardSpawner == null || _mainCamera == null)
            {
                Debug.LogError($"[AdventureMode] Cannot position board! BoardSpawner={(_boardSpawner != null)}, Camera={(_mainCamera != null)}");
                return;
            }
            
            // Get all tile renderers
            var tiles = _boardSpawner.GetComponentsInChildren<SpriteRenderer>(true); // Include inactive
            if (tiles.Length == 0)
            {
                Debug.LogError("[AdventureMode] No tile renderers found!");
                return;
            }
            
            Debug.Log($"[AdventureMode] Found {tiles.Length} tile renderers");
            
            // Calculate combined bounds
            Bounds boardBounds = tiles[0].bounds;
            for (int i = 1; i < tiles.Length; i++)
            {
                boardBounds.Encapsulate(tiles[i].bounds);
            }
            
            // Target: 80% of screen height
            float screenHeight = _mainCamera.orthographicSize * 2f;
            float screenWidth = screenHeight * _mainCamera.aspect;
            float targetBoardHeight = screenHeight * 0.8f;
            
            // Scale board
            float currentBoardHeight = boardBounds.size.y;
            float scale = targetBoardHeight / currentBoardHeight;
            _boardSpawner.transform.localScale = Vector3.one * scale;
            
            // Position at camera center
            Vector3 cameraCenter = _mainCamera.transform.position;
            cameraCenter.z = 0f; // Board at Z=0
            _boardSpawner.transform.position = cameraCenter;
            
            // Set tile sorting order ABOVE backgrounds
            foreach (var tile in tiles)
            {
                tile.sortingOrder = 100; // High value to render on top
                tile.enabled = true;
            }
            
            // Log detailed info
            Debug.Log($"[AdventureMode] Board positioned:");
            Debug.Log($"  Camera: pos=({cameraCenter.x:F1},{cameraCenter.y:F1}), orthoSize={_mainCamera.orthographicSize:F1}, screen={screenWidth:F1}x{screenHeight:F1}");
            Debug.Log($"  Board: pos=({_boardSpawner.transform.position.x:F1},{_boardSpawner.transform.position.y:F1}), scale={scale:F2}");
            Debug.Log($"  Bounds: center=({boardBounds.center.x:F1},{boardBounds.center.y:F1}), size=({boardBounds.size.x:F1}x{boardBounds.size.y:F1})");
            Debug.Log($"  Tiles: count={tiles.Length}, sortingOrder={tiles[0].sortingOrder}, enabled={tiles[0].enabled}");
        }
        
        public void OnEncounterComplete(bool success)
        {
            StartCoroutine(HandleEncounterComplete(success));
        }
        
        private IEnumerator HandleEncounterComplete(bool success)
        {
            yield return new WaitForSeconds(1f);
            
            // Transition back to walk view
            yield return StartCoroutine(TransitionToWalkView());
            
            // Show outcome
            Debug.Log($"[AdventureMode] Encounter complete: {(success ? "Success" : "Failure")}");
            
            // TODO: Show outcome visual (gate opens, drone explodes, etc.)
            
            yield return new WaitForSeconds(1f);
            
            // Move to next interaction
            _currentInteractionIndex++;
            
            if (_currentInteractionIndex >= _interactionPoints.Count)
            {
                // All encounters complete
                ShowResults(true);
            }
            else
            {
                // Continue walking
                StartWalking();
            }
        }
        
        private void ShowResults(bool victory)
        {
            Debug.Log($"[AdventureMode] Adventure complete! Victory: {victory}");
            // TODO: Show results screen
        }
        
        public void SetupInteractionPoints(List<InteractionPoint> points)
        {
            _interactionPoints = points;
            _currentInteractionIndex = 0;
            
            foreach (var point in _interactionPoints)
            {
                point.Reset();
            }
        }
    }
}
