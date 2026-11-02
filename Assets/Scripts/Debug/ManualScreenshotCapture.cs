using UnityEngine;
using System.IO;

/// <summary>
/// Press S to capture a screenshot with an auto-incrementing filename.
/// Screenshots saved to project root /AdventureScreenshots/
/// </summary>
public class ManualScreenshotCapture : MonoBehaviour
{
    private static int _screenshotCounter = 0;
    private static string _outputPath;

    void Awake()
    {
        if (_outputPath == null)
        {
            _outputPath = Path.Combine(Application.dataPath, "../AdventureScreenshots");
            Directory.CreateDirectory(_outputPath);
            Debug.Log($"[Screenshot] Output folder: {_outputPath}");
            Debug.Log($"[Screenshot] Press 'S' to capture screenshots");
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.S))
        {
            CaptureScreenshot();
        }
    }

    void CaptureScreenshot()
    {
        _screenshotCounter++;
        string filename = $"shot_{_screenshotCounter:D3}_{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}.png";
        string path = Path.Combine(_outputPath, filename);
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[Screenshot] Captured: {filename}");
    }
}
