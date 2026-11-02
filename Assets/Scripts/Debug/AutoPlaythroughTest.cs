using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using System.IO;
using NeonRecall.Game.Modes;

/// <summary>
/// Automatically plays through Adventure mode flow and captures screenshots.
/// Place on any GameObject in Title scene. Will persist across scenes.
/// </summary>
public class AutoPlaythroughTest : MonoBehaviour
{
    private static AutoPlaythroughTest _instance;
    private static bool _hasRun = false;
    private string _outputPath;
    private int _stepCounter = 0;
    
    void Awake()
    {
        if (_instance == null && !_hasRun)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            _outputPath = Path.Combine(Application.dataPath, "../AdventureScreenshots");
            Directory.CreateDirectory(_outputPath);
            Debug.Log($"[AutoPlaythrough] Starting... Screenshots → {_outputPath}");
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }

    void Start()
    {
        if (_instance == this && !_hasRun && SceneManager.GetActiveScene().name == "Title")
        {
            _hasRun = true;
            StartCoroutine(RunPlaythrough());
        }
    }

    IEnumerator RunPlaythrough()
    {
        Debug.Log("[AutoPlaythrough] ==> STEP 1: Title Screen");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("01_Title");
        
        // Click Adventure button
        yield return new WaitForSeconds(0.5f);
        Debug.Log("[AutoPlaythrough] Clicking Adventure button...");
        var startBtn = GameObject.Find("StartButton");
        if (startBtn)
        {
            startBtn.GetComponent<Button>()?.onClick.Invoke();
        }
        else
        {
            Debug.LogError("[AutoPlaythrough] StartButton not found!");
            yield break;
        }
        
        // Wait for Backstory scene
        yield return new WaitForSeconds(2f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 2: Backstory Screen");
        CaptureScreenshot("02_Backstory");
        
        // Click Skip button
        yield return new WaitForSeconds(1f);
        Debug.Log("[AutoPlaythrough] Clicking Skip button...");
        var skipBtn = GameObject.Find("SkipButton");
        if (skipBtn)
        {
            skipBtn.GetComponent<Button>()?.onClick.Invoke();
        }
        else
        {
            Debug.LogWarning("[AutoPlaythrough] SkipButton not found, trying Continue...");
            var continueBtn = GameObject.Find("ContinueButton");
            continueBtn?.GetComponent<Button>()?.onClick.Invoke();
        }
        
        // Wait for Walk scene
        yield return new WaitForSeconds(2f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 3: Walk Scene");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("03_Walk_Start");
        
        // Wait for hero to reach checkpoint
        yield return new WaitForSeconds(4f);
        CaptureScreenshot("03_Walk_Checkpoint");
        
        // Wait for transition
        yield return new WaitForSeconds(2f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 4: Transition Card");
        yield return new WaitForSeconds(0.5f);
        CaptureScreenshot("04_Transition_Gate");
        
        // Wait for puzzle scene
        yield return new WaitForSeconds(3f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 5: Gate Puzzle");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("05_Gate_Puzzle");
        
        // Simulate winning (call GameFlowManager)
        yield return new WaitForSeconds(2f);
        Debug.Log("[AutoPlaythrough] Simulating Gate puzzle win...");
        GameFlowManager.Instance.CompleteEncounter(true, 100);
        
        // Wait for walk scene again
        yield return new WaitForSeconds(3f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 6: Walk Scene (Checkpoint 2)");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("06_Walk_Checkpoint2");
        
        // Wait for hero walk
        yield return new WaitForSeconds(4f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 7: Transition Card (Drone)");
        yield return new WaitForSeconds(0.5f);
        CaptureScreenshot("07_Transition_Drone");
        
        // Wait for combat puzzle
        yield return new WaitForSeconds(3f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 8: Drone Combat Puzzle");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("08_Drone_Combat");
        
        // Simulate losing
        yield return new WaitForSeconds(2f);
        Debug.Log("[AutoPlaythrough] Simulating combat loss...");
        GameFlowManager.Instance.CompleteEncounter(false, 50);
        
        // Wait for results
        yield return new WaitForSeconds(3f);
        
        Debug.Log("[AutoPlaythrough] ==> STEP 9: Results Screen");
        yield return new WaitForSeconds(1f);
        CaptureScreenshot("09_Results");
        
        yield return new WaitForSeconds(2f);
        
        Debug.Log("[AutoPlaythrough] *** PLAYTHROUGH COMPLETE ***");
        Debug.Log($"[AutoPlaythrough] All screenshots saved to: {_outputPath}");
        
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #endif
    }

    void CaptureScreenshot(string name)
    {
        _stepCounter++;
        string filename = $"{name}.png";
        string fullPath = Path.Combine(_outputPath, filename);
        
        // Use ScreenCapture for proper UI capture
        ScreenCapture.CaptureScreenshot(fullPath);
        
        Debug.Log($"[AutoPlaythrough] 📸 Screenshot {_stepCounter}: {filename}");
    }
}
