using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.IO;
using NeonRecall.Game.Modes;
using NeonRecall.Game.Pattern;

public class CaptureAdventureFlow : MonoBehaviour
{
    private static CaptureAdventureFlow _instance;
    private int _step = 0;
    private string _outputPath;
    private bool _capturing = false;

    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            _outputPath = Path.Combine(Application.dataPath, "../AdventureScreenshots");
            Directory.CreateDirectory(_outputPath);
            Debug.Log($"[CaptureFlow] Screenshot output: {_outputPath}");
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        StartCoroutine(AutoPlayFlow());
    }

    IEnumerator AutoPlayFlow()
    {
        // 1. Title
        Debug.Log("[CaptureFlow] Step 1: Title");
        yield return new WaitForSeconds(1f);
        CaptureScreen("01_title");
        yield return new WaitForEndOfFrame();
        
        // Start Adventure
        var adventureBtn = GameObject.Find("AdventureButton");
        if (adventureBtn)
        {
            adventureBtn.GetComponent<UnityEngine.UI.Button>()?.onClick.Invoke();
        }
        
        yield return new WaitForSeconds(2f);
        
        // 2. Backstory
        Debug.Log("[CaptureFlow] Step 2: Backstory");
        CaptureScreen("02_backstory");
        yield return new WaitForEndOfFrame();
        
        // Skip backstory
        var skipBtn = GameObject.Find("SkipButton");
        if (skipBtn)
        {
            skipBtn.GetComponent<UnityEngine.UI.Button>()?.onClick.Invoke();
        }
        
        yield return new WaitForSeconds(2f);
        
        // 3. Walk
        Debug.Log("[CaptureFlow] Step 3: Walk");
        CaptureScreen("03_walk");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(3f);
        
        // 4. Transition
        Debug.Log("[CaptureFlow] Step 4: Transition");
        CaptureScreen("04_transition");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(3f);
        
        // 5. Gate Puzzle
        Debug.Log("[CaptureFlow] Step 5: Gate Puzzle");
        CaptureScreen("05_gate_puzzle");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(2f);
        
        // Complete puzzle quickly (simulate a pattern match)
        var patternMgr = FindObjectOfType<PatternManager>();
        if (patternMgr)
        {
            Debug.Log("[CaptureFlow] Found PatternManager, simulating win...");
            // Trigger win via GameFlowManager
            var gfm = FindObjectOfType<GameFlowManager>();
            if (gfm)
            {
                gfm.CompleteEncounter(true, 50);
            }
        }
        
        yield return new WaitForSeconds(3f);
        
        // 6. Walk again
        Debug.Log("[CaptureFlow] Step 6: Walk (checkpoint 2)");
        CaptureScreen("06_walk_checkpoint2");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(3f);
        
        // 7. Transition (Drone)
        Debug.Log("[CaptureFlow] Step 7: Transition (Drone)");
        CaptureScreen("07_transition_drone");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(3f);
        
        // 8. Drone Combat Puzzle
        Debug.Log("[CaptureFlow] Step 8: Drone Combat");
        CaptureScreen("08_drone_combat");
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(2f);
        
        // Simulate drone defeat
        var gfm2 = FindObjectOfType<GameFlowManager>();
        if (gfm2)
        {
            gfm2.CompleteEncounter(false, 0);
        }
        
        yield return new WaitForSeconds(3f);
        
        // 9. Results
        Debug.Log("[CaptureFlow] Step 9: Results");
        CaptureScreen("09_results");
        yield return new WaitForEndOfFrame();
        
        Debug.Log($"[CaptureFlow] *** COMPLETE *** All screenshots saved to {_outputPath}");
    }

    void CaptureScreen(string filename)
    {
        if (_capturing) return;
        _capturing = true;
        
        string path = Path.Combine(_outputPath, filename + ".png");
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[CaptureFlow] Captured: {path}");
        
        StartCoroutine(ResetCapturingFlag());
    }

    IEnumerator ResetCapturingFlag()
    {
        yield return new WaitForEndOfFrame();
        _capturing = false;
    }
}
