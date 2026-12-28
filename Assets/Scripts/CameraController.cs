using UnityEngine;
// The new Input System lives in this namespace. You need the com.unity.inputsystem
// package installed (Package Manager → Input System) for this line to compile.
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// Attach this script to the Main Camera, once the camera has been made a CHILD of the
// player GameObject (see the setup notes you were given alongside this script).
public class CameraController : MonoBehaviour
{
    [Header("Mouse Look")]
    // How fast the camera/player turn in response to mouse movement.
    // Tune this in the Inspector to taste.
    public float mouseSensitivity = 0.15f;

    // Clamp so the player can't flip the camera all the way over their head or under their feet.
    public float minPitch = -80f;
    public float maxPitch = 80f;

    [Header("Zoom")]
    [Tooltip("How many times closer everything looks while the zoom key is held. The player chooses the key in Settings.")]
    [Range(1f, 4f)] public float zoomStrength = 1.6f;
    [Tooltip("Seconds to zoom in or out.")]
    [Range(0.02f, 1f)] public float zoomSeconds = 0.2f;

    // 1 = normal, 1.6 = everything looks 1.6 times closer.
    public float Zoom { get; private set; } = 1f;
    private float zoomed; // 0 to 1

    [Header("Head Bob")]
    // How fast the head-bob sine wave cycles. Higher = faster bobbing.
    public float bobFrequency = 8f;

    // How far up/down the camera moves while bobbing, in meters.
    public float bobAmplitude = 0.05f;

    // How quickly the camera eases back to its resting height when you stop moving/land.
    public float bobReturnSpeed = 6f;

    [Header("Sprint Head Bob")]
    // While sprinting, bobFrequency/bobAmplitude are multiplied by these to make
    // running feel more intense than walking.
    public float sprintBobFrequencyMultiplier = 1.4f;
    public float sprintBobAmplitudeMultiplier = 1.6f;

    // How quickly the bob intensity eases between its walk and sprint values.
    // Higher = snappier transition, lower = more gradual.
    public float bobIntensitySmoothSpeed = 4f;

    [Header("Player Reference")]
    // Drag the Player GameObject here in the Inspector. If left empty, this script
    // will assume the camera is a direct child of the player and use transform.parent instead.
    public GameObject player;

    // Cached references so we don't call GetComponent every frame.
    private Transform playerTransform;
    private PlayerMovement playerMovement;

    // How far the camera has turned up/down so far, in degrees.
    // We track this separately from the Transform because we need to clamp it.
    private float pitch;

    // Up/down look angle in degrees. SaveSystem sets it to restore where the player was looking.
    public float Pitch
    {
        get => pitch;
        set
        {
            pitch = Mathf.Clamp(value, minPitch, maxPitch);
            ApplyRotation();
        }
    }

    // Extra movement on top of the normal view, used by story moments such as WakeUpSequence.
    // All of it is zero during normal play.
    public Vector3 EffectOffset { get; set; }      // meters
    public Vector3 EffectAngles { get; set; }      // degrees: x = nod, y = shake head, z = tilt
    public float EffectFieldOfView { get; set; }   // degrees added to the player's own setting

    // A quick jolt that springs back, in degrees like EffectAngles. The knife uses it for a hit.
    public void Kick(Vector3 angles) => kickSpeed += angles * (KickSpring * 2.7f);

    private const float KickSpring = 26f;
    private Vector3 kick, kickSpeed;

    private void EaseKick()
    {
        for (float left = Mathf.Min(Time.deltaTime, 0.1f); left > 0f; left -= 0.01f)
        {
            float step = Mathf.Min(left, 0.01f);
            kickSpeed -= (kick * (KickSpring * KickSpring) + kickSpeed * (2f * KickSpring)) * step;
            kick += kickSpeed * step;
        }
    }

    // True while a story moment decides where the player looks.
    public bool LookLocked { get; set; }

    // Where the camera sits on the player, including head bob but without EffectOffset.
    private Vector3 headPosition;

    // The Camera on this object, for the field of view setting.
    private Camera cam;

    // The camera's resting local position (before any head-bob offset is added).
    // Set this by positioning the camera at "eye level" in the Inspector before pressing Play.
    private Vector3 baseLocalPosition;
    public Vector3 RestingEyes => baseLocalPosition;

    // Tracks progress through the head-bob sine wave.
    private float bobTimer;

    // The bob frequency/amplitude actually in use this frame, eased toward the walk or
    // sprint target rather than snapping instantly (see HandleHeadBob).
    private float currentBobFrequency;
    private float currentBobAmplitude;

    // Tracks whether WE want the cursor locked right now (as opposed to Unity's actual
    // Cursor.lockState, which the OS/editor can silently reset out from under us — e.g. on
    // alt-tab, or when the Game view loses focus). This is the source of truth we restore from.
    private bool wantsCursorLocked = true;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        // One pixel that can't be calculated would become a white ball in the bloom. This makes it black instead.
        cam.GetUniversalAdditionalCameraData().stopNaN = true;

        // Resolve the player reference: use the assigned field, or fall back to our parent.
        playerTransform = player != null ? player.transform : transform.parent;

        if (playerTransform == null)
        {
            Debug.LogError("CameraController needs a Player reference (either assign the 'player' field, or parent this camera under the player GameObject).");
            return;
        }

        playerMovement = playerTransform.GetComponent<PlayerMovement>();

        // Remember where the camera starts — this is "eye level", and head bob will
        // oscillate around this point rather than permanently drifting away from it.
        baseLocalPosition = transform.localPosition;
        headPosition = baseLocalPosition;

        // Start the eased bob intensity at the walk values so there's no pop on the first frame.
        currentBobFrequency = bobFrequency;
        currentBobAmplitude = bobAmplitude;

        // Hide and lock the cursor to the center of the screen as soon as the game starts,
        // so mouse movement can be used purely for looking around.
        SetCursorLocked(true);
    }

    private void Update()
    {
        HandleCursorLock();
        EaseZoom();

        // Only rotate the camera from mouse movement while the cursor is actually locked —
        // otherwise, moving the mouse to click a UI element or the editor would also spin the view.
        if (wantsCursorLocked && !LookLocked)
        {
            HandleMouseLook();
        }

        HandleHeadBob();
        EaseKick();
        transform.localPosition = headPosition + EffectOffset;
        ApplyRotation();
    }

    // Also moves on while the game is paused, so it never hangs halfway.
    private void EaseZoom()
    {
        bool free = !PauseMenu.IsPaused && !CoopChat.IsTyping && !InventoryUI.IsOpen && !LookLocked && (playerMovement == null || playerMovement.ControlFactor >= 1f);
        zoomed = Mathf.MoveTowards(zoomed, free && GameKeys.IsHeld(GameKeys.Action.Zoom) ? 1f : 0f, Time.unscaledDeltaTime / zoomSeconds);
        Zoom = Mathf.Lerp(1f, zoomStrength, Mathf.SmoothStep(0f, 1f, zoomed));

        float view = GameSettings.FieldOfView;
        if (zoomed > 0f) view = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(view * 0.5f * Mathf.Deg2Rad) / Zoom);
        cam.fieldOfView = view + EffectFieldOfView;
    }

    private void ApplyRotation()
    {
        transform.localRotation = Quaternion.Euler(pitch, 0f, 0f) * Quaternion.Euler(EffectAngles + kick);
    }

    // --- Cursor lock: PauseMenu frees the cursor while it is open ---
    private void HandleCursorLock()
    {
        // The Editor lets go of the cursor when Escape is pressed, even if the game wants it
        // locked. Clicking in the game window takes it back.
        Mouse mouse = Mouse.current;
        if (wantsCursorLocked && Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            SetCursorLocked(true);
        }
    }

    // Locked: the cursor is hidden and the mouse looks around. Unlocked: it can click on menus.
    public void SetCursorLocked(bool locked)
    {
        wantsCursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    // Unity (and the OS) can silently force the cursor to unlock when the game window/Game view
    // loses focus (e.g. alt-tabbing, clicking another editor panel). When we regain focus, if the
    // pause menu isn't open, re-apply the lock rather than leaving it stuck free.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && wantsCursorLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // --- Mouse look: yaw rotates the player, pitch rotates only the camera ---
    private void HandleMouseLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || playerTransform == null) return;

        // Mouse.current.delta gives how far the mouse moved since the last frame, in pixels.
        // This is already a raw distance, NOT a speed — so we must NOT multiply it by
        // Time.deltaTime. Doing so would make a fast, short mouse flick (small deltaTime)
        // rotate less than the same physical movement made slowly (large deltaTime), which
        // is exactly the "inconsistent sensitivity" feel. Using delta as-is means a given
        // physical mouse movement always produces the same rotation, regardless of frame rate.
        Vector2 delta = mouse.delta.ReadValue();

        // Yaw (left/right look) rotates the PLAYER around the world Y axis, so movement
        // keys (which are relative to the player's facing) turn together with the camera.
        // Zoomed in, the same movement would look faster, so it is slowed down just as much.
        float sensitivity = mouseSensitivity * GameSettings.MouseSensitivity / Zoom;
        float yaw = delta.x * sensitivity;
        playerTransform.Rotate(Vector3.up, yaw, Space.World);

        // Pitch (up/down look) rotates only the CAMERA, around its local X axis.
        // We subtract because moving the mouse up (positive Y delta) should look up (negative pitch).
        Pitch -= delta.y * sensitivity;
    }

    // --- Head bob: bob the camera while walking on the ground, otherwise ease back to rest ---
    private void HandleHeadBob()
    {
        bool isMoving = false;
        bool isGrounded = false;
        bool isSprinting = false;

        if (playerMovement != null)
        {
            isMoving = playerMovement.IsMoving;
            isGrounded = playerMovement.IsGrounded;
            isSprinting = playerMovement.IsSprinting;
        }

        // Pick the target frequency/amplitude for this frame — bigger while sprinting —
        // then smoothly ease our current values toward it instead of snapping, so speeding
        // up/slowing down doesn't cause a jarring jump in the bob motion.
        float targetFrequency = isSprinting ? bobFrequency * sprintBobFrequencyMultiplier : bobFrequency;
        float targetAmplitude = isSprinting ? bobAmplitude * Mathf.Lerp(1f, sprintBobAmplitudeMultiplier, playerMovement.Sprinting) : bobAmplitude;
        currentBobFrequency = Mathf.Lerp(currentBobFrequency, targetFrequency, Time.deltaTime * bobIntensitySmoothSpeed);
        currentBobAmplitude = Mathf.Lerp(currentBobAmplitude, targetAmplitude, Time.deltaTime * bobIntensitySmoothSpeed);

        if (isMoving && isGrounded)
        {
            // Advance the sine wave over time and use it to offset the camera's height.
            bobTimer += Time.deltaTime * currentBobFrequency * playerMovement.Tempo;
            float bobOffset = Mathf.Sin(bobTimer) * currentBobAmplitude;

            Vector3 bobbedPosition = baseLocalPosition;
            bobbedPosition.y += bobOffset;
            headPosition = bobbedPosition;
        }
        else
        {
            // Reset the wave so the next time you start walking, the bob starts smoothly from zero.
            bobTimer = 0f;

            // Smoothly glide back to the resting eye-level position instead of snapping instantly.
            headPosition = Vector3.Lerp(headPosition, baseLocalPosition, Time.deltaTime * bobReturnSpeed);
        }
    }
}
