using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The start menu: a wooden sign in front of the real forest, filmed by the player's own camera from a nice
// place. Until the player chooses something, the hike itself stands still: no clock, rain, saving or
// player sounds. Lives in the day scene only, so it never shows between the summit and the night.
// Trailhead > Setup Start Menu makes it, and Trailhead > Show Start Menu In Editor turns it off for testing.
[DefaultExecutionOrder(-100)] // before everything that asks whether it is open
public class StartMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // Set when the player goes back from the Escape menu; then it always shows.
    public static bool WasAskedFor { get; set; }

    public const string SkipKey = "Trailhead.SkipStartMenu";

    [Header("View")]
    [Tooltip("Where the camera stands, and which way it looks.")]
    public Vector3 viewPosition = new Vector3(-46f, 6.86f, 24f);
    public Vector3 viewAngles = new Vector3(4f, 195f, 0f);
    [Range(20f, 90f)] public float fieldOfView = 60f;

    [Tooltip("How far the camera drifts, in meters and in degrees.")]
    public float drift = 0.7f, turn = 1.5f;
    [Tooltip("Seconds for one slow drift there and back.")]
    public float driftSeconds = 48f;

    [Tooltip("Put a picture here to show that instead of the forest.")]
    public Sprite picture;

    [Header("Fading")]
    public float fadeIn = 1.6f;
    public float fadeOut = 0.8f, fadeIntoGame = 1.4f;

    [Header("References")]
    public PlayerMovement player;
    public CameraController cameraController;
    public SaveSystem saveSystem;
    public PauseMenu pauseMenu;
    public DayNightCycle dayNight;
    public Rain rain;
    public GameObject mist;
    [Tooltip("Hidden while the menu is open.")]
    public Canvas[] hud;

    [Header("Parts")]
    public Canvas canvas;
    public Image pictureImage;
    public RectTransform sign;
    public GameObject confirm;
    public Image black;
    public Button continueButton, newButton, settingsButton, quitButton, startOverButton, keepButton;
    [Tooltip("What moves up when there is no hike to continue.")]
    public RectTransform otherButtons;
    public float buttonStep = 96f;
    public RectTransform[] longRopes;

    private Transform view;
    private Camera cam;
    private Rigidbody body;
    private Renderer playerRenderer;
    private Vector3 startPosition, eyePosition;
    private Quaternion startRotation;
    private float time;
    private bool busy;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsOpen = WasAskedFor = false;

    private void Awake()
    {
        bool skip = false;
#if UNITY_EDITOR
        skip = !WasAskedFor && UnityEditor.EditorPrefs.GetBool(SkipKey);
#endif
        WasAskedFor = false;
        IsOpen = !skip;
        canvas.gameObject.SetActive(IsOpen);
        if (mist != null) mist.SetActive(IsOpen);
        enabled = IsOpen;
        if (!IsOpen) return;

        view = cameraController.transform;
        cam = view.GetComponent<Camera>();
        eyePosition = view.localPosition;
        body = player.GetComponent<Rigidbody>();
        playerRenderer = player.GetComponent<Renderer>();
        startPosition = player.transform.position;
        startRotation = player.transform.rotation;

        // The player waits, out of sight, below the camera, so the insects and the sounds are the ones of this place.
        player.ControlFactor = 0f;
        player.enabled = false;
        body.isKinematic = true;
        Place(viewPosition + Vector3.down * 2.4f, Quaternion.Euler(0f, viewAngles.y, 0f));
        if (playerRenderer != null) playerRenderer.enabled = false;
        SetPlayerSounds(false);
        cameraController.enabled = false;
        foreach (Canvas part in hud) part.enabled = false;
        rain.enabled = false;
        dayNight.StandsStill = true;

        bool hasSave = SaveSystem.SavedScene != null;
        continueButton.gameObject.SetActive(hasSave);
        if (!hasSave)
        {
            otherButtons.anchoredPosition += Vector2.up * buttonStep;
            foreach (RectTransform rope in longRopes) rope.sizeDelta -= Vector2.up * buttonStep;
        }
        continueButton.onClick.AddListener(() => Choose(Continue()));
        newButton.onClick.AddListener(() => { if (hasSave) ShowConfirm(true); else Choose(NewHike()); });
        startOverButton.onClick.AddListener(() => Choose(NewHike()));
        keepButton.onClick.AddListener(() => ShowConfirm(false));
        settingsButton.onClick.AddListener(() =>
        {
            sign.gameObject.SetActive(false);
            pauseMenu.OpenSettings(() => sign.gameObject.SetActive(true));
        });
        quitButton.onClick.AddListener(PauseMenu.QuitGame);

        confirm.SetActive(false);
        pictureImage.gameObject.SetActive(picture != null);
        if (picture != null)
        {
            pictureImage.sprite = picture;
            pictureImage.GetComponent<AspectRatioFitter>().aspectRatio = picture.rect.width / picture.rect.height;
        }
        SetBlack(1f);
    }

    private IEnumerator Start()
    {
        AudioListener.pause = false;
        cameraController.SetCursorLocked(false);
        dayNight.Hour = dayNight.StartHour;
        MoveCamera();
        yield return null; // the first frame of a scene is slow
        yield return null;
        if (!busy) yield return Fade(1f, 0f, fadeIn);
    }

    private void OnDestroy() => IsOpen = false;

    private void LateUpdate()
    {
        if (!IsOpen) return;
        time += Time.deltaTime;
        MoveCamera();
        sign.localRotation = Quaternion.Euler(0f, 0f, 0.35f * Mathf.Sin(time * 0.9f));
        if (confirm.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowConfirm(false);
    }

    private void MoveCamera()
    {
        float swing = Mathf.Sin(time / driftSeconds * Mathf.PI * 2f), slow = Mathf.Sin(time / driftSeconds * Mathf.PI * 1.3f + 1f);
        Quaternion look = Quaternion.Euler(viewAngles + new Vector3(slow * turn * 0.35f, swing * turn, 0f));
        view.SetPositionAndRotation(viewPosition + look * new Vector3(swing * drift, slow * drift * 0.3f, 0f), look);
        cam.fieldOfView = fieldOfView;
    }

    private void ShowConfirm(bool show)
    {
        if (busy) return;
        confirm.SetActive(show);
        sign.gameObject.SetActive(!show);
    }

    private void Choose(IEnumerator what)
    {
        if (busy) return;
        busy = true;
        StopAllCoroutines();
        StartCoroutine(what);
    }

    private IEnumerator Continue()
    {
        yield return Fade(black.color.a, 1f, fadeOut);
        string scene = SaveSystem.SavedScene;
        if (scene != null && scene != SceneManager.GetActiveScene().name && Application.CanStreamedLevelBeLoaded(scene))
        {
            SceneManager.LoadScene(scene);
            yield break;
        }
        yield return Begin();
    }

    private IEnumerator NewHike()
    {
        yield return Fade(black.color.a, 1f, fadeOut);
        SaveSystem.StartOver();
        yield return Begin();
    }

    // Everything back as the scene has it, then the save on top of that, all while the screen is black.
    private IEnumerator Begin()
    {
        Place(startPosition, startRotation);
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        player.enabled = true;
        if (playerRenderer != null) playerRenderer.enabled = true;
        view.localPosition = eyePosition;
        cameraController.enabled = true;
        cameraController.Pitch = 0f;
        rain.enabled = true;
        dayNight.StandsStill = false;
        if (mist != null) mist.SetActive(false);
        pictureImage.gameObject.SetActive(false);
        confirm.SetActive(false);
        sign.gameObject.SetActive(false);
        IsOpen = false;
        saveSystem.Begin();
        yield return new WaitForFixedUpdate(); // so the player stands on the ground
        yield return null;

        SetPlayerSounds(true);
        cameraController.SetCursorLocked(true);
        foreach (Canvas part in hud) part.enabled = true;
        player.ControlFactor = 1f;
        yield return Fade(1f, 0f, fadeIntoGame);
        canvas.gameObject.SetActive(false);
    }

    private void Place(Vector3 position, Quaternion rotation)
    {
        player.transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
    }

    // Breathing fades in by itself afterwards.
    private void SetPlayerSounds(bool on)
    {
        BreathingSystem breathing = player.GetComponent<BreathingSystem>();
        breathing.enabled = on;
        breathing.calmSource.volume = breathing.heavySource.volume = 0f;
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds)
        {
            SetBlack(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)));
            yield return null;
        }
        SetBlack(to);
    }

    // The sound fades along.
    private void SetBlack(float amount)
    {
        black.color = new Color(0f, 0f, 0f, amount);
        black.raycastTarget = busy;
        AudioListener.volume = GameSettings.MasterVolume * GameSettings.MasterVolume * (1f - amount);
    }
}
