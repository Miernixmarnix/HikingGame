using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The Escape menu: Resume, Settings, Main Menu and Quit, as letters on the screen. Lives on its own Canvas, which
// Trailhead > Setup Pause Menu creates and wires. Escape opens it, steps back out of Settings,
// and closes it again.
public class PauseMenu : MonoBehaviour
{
    // Gameplay scripts check this before reacting to key presses.
    public static bool IsPaused { get; private set; }

    [Header("Look")]
    [Tooltip("Seconds for the menu to appear or disappear.")]
    [Range(0.05f, 1f)] public float fade = 0.16f;

    [Header("Parts")]
    [Tooltip("Everything that is only visible while paused, including the dimming.")]
    public CanvasGroup menu;
    public CanvasGroup lines, settingsPage;
    public Image black;
    public Selectable firstSetting;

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

    private readonly List<CanvasGroup> hud = new List<CanvasGroup>();
    private CanvasGroup page;
    private float shown;
    private bool leaving;

    private void Awake()
    {
        IsPaused = false;
        menu.gameObject.SetActive(false);
        GameSettings.ApplyVolume();
        ColorRow.Make(lines, resumeButton.GetComponent<MenuLine>().label, 96f, 776f);

        resumeButton.onClick.AddListener(Resume);
        settingsButton.onClick.AddListener(() => Open(settingsPage, MenuSound.Press));
        settingsBackButton.onClick.AddListener(() => Open(lines, MenuSound.Back));
        mainMenuButton.onClick.AddListener(() => { if (leaving) return; MenuSounds.Play(MenuSound.Press); StartCoroutine(GoToStartMenu()); });
        quitButton.onClick.AddListener(() => { if (!leaving) StartCoroutine(Quit(() => leaving = true)); });
    }

    private void Start()
    {
        // The stamina bar, hotbar, hints and objectives go away while paused.
        foreach (Component part in new Component[] { FindAnyObjectByType<StaminaUI>(), FindAnyObjectByType<InventoryUI>() })
        {
            Canvas canvas = part != null ? part.GetComponentInParent<Canvas>() : null;
            if (canvas == null) continue;
            if (!canvas.TryGetComponent(out CanvasGroup group)) group = canvas.gameObject.AddComponent<CanvasGroup>();
            hud.Add(group);
        }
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

        if (leaving || StartMenu.IsOpen) return;

        // The first Escape only closes the inventory.
        if (InventoryUI.IsOpen) InventoryUI.Current.Close();
        else if (!IsPaused) Pause();
        else if (page == settingsPage) Open(lines, MenuSound.Back);
        else Resume();
    }

    // Freezes the game but leaves the ambience playing, so the volume slider can be heard.
    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        Open(lines);
        lines.alpha = 1f; // it appears together with the rest
        settingsPage.alpha = 0f;
        cameraController.SetCursorLocked(false);
        saveSystem.Save();
    }

    public void Resume()
    {
        if (!IsPaused) return;
        MenuSounds.Play(MenuSound.Back);
        IsPaused = false;
        Time.timeScale = 1f;
        ChooseNothing();
        cameraController.SetCursorLocked(true);
        PlayerPrefs.Save();
    }

    private void Open(CanvasGroup next, MenuSound sound)
    {
        if (page != next) MenuSounds.Play(sound);
        Open(next);
    }

    // Null = no page at all.
    private void Open(CanvasGroup next)
    {
        page = next;
        ChooseNothing();
    }

    private static void ChooseNothing()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    // Time stands still while paused, so this uses the real time. Everything can turn around halfway.
    private void LateUpdate()
    {
        if (IsPaused && !leaving) MenuLine.ChooseWithKeys(page == settingsPage ? firstSetting : resumeButton);
        if (!IsPaused && !menu.gameObject.activeSelf) return;

        float step = Mathf.Min(Time.unscaledDeltaTime, 0.05f) / fade;
        shown = Mathf.MoveTowards(shown, IsPaused ? 1f : 0f, step);
        menu.alpha = Mathf.SmoothStep(0f, 1f, shown);
        menu.blocksRaycasts = IsPaused && !leaving;
        foreach (CanvasGroup part in hud) if (part != null) part.alpha = 1f - menu.alpha;
        ShowPage(lines, settingsPage, step);
        ShowPage(settingsPage, lines, step);
        menu.gameObject.SetActive(IsPaused || shown > 0f);
    }

    // The old page goes first.
    private void ShowPage(CanvasGroup one, CanvasGroup other, float step)
    {
        one.alpha = Mathf.MoveTowards(one.alpha, one == page && other.alpha <= 0f ? 1f : 0f, step);
        one.blocksRaycasts = one == page;
        one.gameObject.SetActive(one == page || one.alpha > 0f);
    }

    // Saves, fades to black, and opens the scene again from the beginning.
    private IEnumerator GoToStartMenu()
    {
        leaving = true;
        saveSystem.Save();
        PlayerPrefs.Save();
        Open(null);
        float volume = AudioListener.volume;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f)
        {
            black.color = HixzStyle.Fade(Color.black, t);
            AudioListener.volume = volume * (1f - t);
            yield return null;
        }
        black.color = Color.black;
        StartMenu.WasAskedFor = true;
        SceneManager.LoadScene(startScene); // OnDestroy starts the time again
    }

    // A moment later, so the press of the button is still heard.
    public static IEnumerator Quit(System.Action begin)
    {
        begin();
        MenuSounds.Play(MenuSound.Press);
        yield return new WaitForSecondsRealtime(0.25f);
        QuitGame();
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
