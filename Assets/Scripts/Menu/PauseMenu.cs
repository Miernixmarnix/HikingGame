using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The Escape menu: Resume, Settings, Main Menu and Quit. The start menu uses the same Settings page. Lives on its own Canvas, which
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
    public Button mainMenuButton;
    public Button quitButton;
    public Button settingsBackButton;

    [Header("Game")]
    public CameraController cameraController;
    public SaveSystem saveSystem;
    [Tooltip("The scene with the start menu.")]
    public string startScene = "MainHikingScene";

    private Action settingsClosed;  // only while the start menu has the Settings page open
    private bool leaving;

    private void Awake()
    {
        IsPaused = false;
        menuRoot.SetActive(false);
        GameSettings.ApplyVolume();

        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(() => ShowSettings(true));
        settingsBackButton.onClick.AddListener(LeaveSettings);
        mainMenuButton.onClick.AddListener(() => { if (!leaving) StartCoroutine(GoToStartMenu()); });
        quitButton.onClick.AddListener(QuitGame);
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

        if (leaving) return;
        if (StartMenu.IsOpen)
        {
            if (settingsClosed != null) LeaveSettings();
            return;
        }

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

    // For the start menu: only the Settings page, and 'closed' is called when the player leaves it.
    public void OpenSettings(Action closed)
    {
        settingsClosed = closed;
        menuRoot.SetActive(true);
        ShowSettings(true);
    }

    private void LeaveSettings()
    {
        if (settingsClosed == null)
        {
            ShowSettings(false);
            return;
        }
        PlayerPrefs.Save();
        menuRoot.SetActive(false);
        Action closed = settingsClosed;
        settingsClosed = null;
        closed();
    }

    // Saves, fades to black, and opens the scene again from the beginning.
    private IEnumerator GoToStartMenu()
    {
        leaving = true;
        saveSystem.Save();
        PlayerPrefs.Save();
        mainPanel.SetActive(false);
        Image backdrop = menuRoot.GetComponent<Image>();
        Color from = backdrop.color;
        float volume = AudioListener.volume;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f)
        {
            backdrop.color = Color.Lerp(from, Color.black, t);
            AudioListener.volume = volume * (1f - t);
            yield return null;
        }
        StartMenu.WasAskedFor = true;
        SceneManager.LoadScene(startScene); // OnDestroy starts the time again
    }

    // SaveSystem saves on its own when the application quits.
    public static void QuitGame()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
