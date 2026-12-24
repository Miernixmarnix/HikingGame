using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The Escape menu: Resume, Settings and Quit. Lives on its own Canvas, which
// Trailhead > Setup Pause Menu creates and wires. Escape opens it, steps back out of Settings,
// and closes it again.
public class PauseMenu : MonoBehaviour
{
    // Gameplay scripts check this before reacting to key presses.
    public static bool IsPaused { get; private set; }

    [Header("Panels")]
    [Tooltip("Everything that is only visible while paused, including the dark backdrop.")]
    public GameObject menuRoot;
    public GameObject mainPanel;
    public GameObject settingsPanel;

    [Header("Buttons")]
    public Button resumeButton;
    public Button settingsButton;
    public Button quitButton;
    public Button settingsBackButton;

    [Header("Game")]
    public CameraController cameraController;
    public SaveSystem saveSystem;

    private void Awake()
    {
        IsPaused = false;
        menuRoot.SetActive(false);
        GameSettings.ApplyVolume();

        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(() => ShowSettings(true));
        settingsBackButton.onClick.AddListener(() => ShowSettings(false));
        quitButton.onClick.AddListener(Quit);
    }

    private void OnDestroy()
    {
        // Never leave time frozen behind when the scene goes away mid-pause.
        if (IsPaused) Time.timeScale = 1f;
        IsPaused = false;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame || KeyRow.IsListening) return;

        // The first Escape only closes the inventory.
        if (InventoryUI.IsOpen) InventoryUI.Current.Close();
        else if (!IsPaused) Pause();
        else if (settingsPanel.activeSelf) ShowSettings(false);
        else Resume();
    }

    // Freezes the game but leaves the ambience playing, so the volume slider can be heard.
    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        menuRoot.SetActive(true);
        ShowSettings(false);
        cameraController.SetCursorLocked(false);
        saveSystem.Save();
    }

    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        menuRoot.SetActive(false);
        cameraController.SetCursorLocked(true);
        PlayerPrefs.Save();
    }

    private void ShowSettings(bool show)
    {
        mainPanel.SetActive(!show);
        settingsPanel.SetActive(show);
    }

    // SaveSystem saves on its own when the application quits.
    private void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
