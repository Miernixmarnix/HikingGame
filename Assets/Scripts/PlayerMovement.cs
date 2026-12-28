using UnityEngine;
// The new Input System lives in this namespace. You need the com.unity.inputsystem
// package installed (Package Manager → Input System) for this line to compile.
using UnityEngine.InputSystem;

// Attach this script to your player GameObject.
// Also make sure the GameObject has a Rigidbody component added to it.
public class PlayerMovement : MonoBehaviour
{
    // Meters per second. The same in every scene: they are set in Assets/Resources/Player Body.
    public float WalkSpeed => PlayerSettings.Current.walkSpeed;
    public float SprintSpeed => PlayerSettings.Current.sprintSpeed;

    // The footstep sounds and the bobbing view were tuned at a walk of 5 meters per second, and go slower or faster with it.
    public float Tempo => WalkSpeed / 5f * SpeedFactor * heldBack * (IsSprinting ? Steps(SprintSpeed) / Steps(FullSprint) : 1f);

    // The speed at which everything that runs looks and sounds like a real sprint. Slower is a jog.
    public const float FullSprint = 7.56f;

    // How much of a real sprint his running is: 0 = walking, 1 = sprinting.
    public float Sprinting => SprintingPart;
    public static float SprintingPart => Mathf.InverseLerp(PlayerSettings.Current.walkSpeed, FullSprint, PlayerSettings.Current.sprintSpeed);

    // Meters from one step of a foot until the next one of the same foot, and how many of those go in a second.
    public float Stride(float speed) => StrideAt(speed);
    public static float StrideAt(float speed) => Mathf.Clamp(0.9f + 1.45f * speed / PlayerSettings.Current.walkSpeed, 1f, 3.6f);
    private float Steps(float speed) => speed / Stride(speed);

    [Header("Jump")]
    // How much upward speed is applied the instant the player jumps.
    // Bigger number = higher jump.
    public float jumpForce = 5f;

    // Extra distance (in meters) the ground ray checks BELOW the collider's actual bottom.
    // Kept small — it's just a safety margin, not the full ray length. The full ray length
    // is calculated from the player's real collider size every frame (see FixedUpdate), so
    // resizing/changing the collider (e.g. swapping a Box Collider for a Capsule Collider,
    // or changing player height) can't silently break the ground check the way a hardcoded
    // ray length can.
    public float groundCheckBuffer = 0.15f;

    [Header("Stamina")]
    // The maximum amount of stamina the player can have.
    public float maxStamina = 100f;

    // How long it lasts and how quickly it comes back is the same in every scene: Assets/Resources/Player Body.
    private float DrainRate => maxStamina / PlayerSettings.Current.runSeconds;
    private float RestRate => maxStamina / PlayerSettings.Current.restSeconds;

    // Once stamina hits 0, sprinting is locked out until it regenerates back above
    // this amount — this stops the player from "flickering" between sprint/walk
    // the instant stamina ticks up from exactly 0.
    public float staminaResumeThreshold = 10f;

    // Current stamina, readable by other scripts (e.g. StaminaUI) but only changeable from here.
    public float CurrentStamina { get; private set; }

    // For walking on in the next scene just as tired.
    public void SetStamina(float amount)
    {
        CurrentStamina = Mathf.Clamp(amount, 0f, maxStamina);
        isExhausted = CurrentStamina <= 0f;
    }

    // True on any physics step where the player is actually moving at sprint speed.
    // CameraController reads this to intensify head bob while sprinting.
    public bool IsSprinting { get; private set; }

    // True whenever there's movement input at all (regardless of walk/sprint/airborne).
    // FootstepSystem and BreathingSystem read this so "what counts as moving" is defined
    // in exactly one place instead of every script re-deriving it from Rigidbody velocity.
    public bool IsMoving { get; private set; }

    // True once stamina has been fully drained, until it regenerates past staminaResumeThreshold.
    private bool isExhausted;

    // True when the ground raycast hit something this physics step.
    // Read this from other scripts (e.g. CameraController) if you need to know if the player is grounded.
    public bool IsGrounded { get; private set; }

    // Called the moment the stamina is completely gone. BreathingSystem uses it.
    public event System.Action RanOut;

    // Called the moment the player really takes off, not when Space does nothing. JumpSounds uses it.
    public event System.Action Jumped;

    // 1 = normal control, 0 = the player can't move or jump. Story moments turn it down.
    public float ControlFactor { get; set; } = 1f;

    // Only makes walking and sprinting slower, everything else stays possible. ClimbEffects uses it on
    // the mountain.
    public float SpeedFactor { get; set; } = 1f;

    // 1 = the player stands still and can't jump, but keeps what is in their hands. SignLook uses it.
    public float Halt { get; set; }

    // A ThoughtBorder says every physics step how much of the speed is left, so the steps and the view slow down too.
    public void HoldBack(float left)
    {
        heldBack = Mathf.Max(left, 0.2f);
        if (left < 0.6f) IsSprinting = false;
        if (left < 0.12f) IsMoving = false;
    }

    private float heldBack = 1f;

    // We cache the Rigidbody reference here so we don't look it up every frame.
    private Rigidbody rb;

    // Cached reference to whatever Collider is on this GameObject (Box, Capsule, etc.).
    // Used to measure the player's actual height for the ground check — see FixedUpdate.
    private Collider col;

    // Set to true the moment Space is pressed, then consumed (and reset) in FixedUpdate.
    // We detect the press in Update because Input System "was pressed this frame" checks
    // can be missed if we only ever look for them inside FixedUpdate.
    private bool jumpRequested;

    // Awake is called once when the script first loads, before the game starts.
    // It's the right place to grab references to other components on the same GameObject.
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();

        // Warn the developer if no Rigidbody was found, since movement won't work without it.
        if (rb == null)
        {
            Debug.LogError("PlayerMovement requires a Rigidbody component on the same GameObject.");
        }

        // Warn the developer if no Collider was found, since the ground check needs one to
        // measure the player's height.
        if (col == null)
        {
            Debug.LogError("PlayerMovement requires a Collider (Box, Capsule, etc.) on the same GameObject.");
        }

        // Start at full stamina.
        CurrentStamina = maxStamina;

        // The hiker of the HIXZ logo: what the player sees when looking down, and the shadow.
        PlayerBody.AddTo(this);
    }

    // Update runs once per rendered frame. We only use it to catch the jump key press
    // reliably (see the comment on jumpRequested above).
    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.spaceKey.wasPressedThisFrame && !PauseMenu.IsPaused && !CoopChat.IsTyping)
        {
            jumpRequested = true;
        }
    }

    // FixedUpdate runs on a fixed physics timestep (default: 50 times per second).
    // Always move Rigidbodies here — not in Update — so physics stays stable.
    private void FixedUpdate()
    {
        heldBack = 1f;
        // --- Ground check ---
        // Fire a ray straight down from the player's position. The ray needs to travel at
        // least as far as the distance from the player's center to the BOTTOM of their
        // collider, plus a small buffer, or it will never reach the ground.
        //
        // We read col.bounds.extents.y (half the collider's current world-space height)
        // every step instead of using a fixed number, so this keeps working correctly if the
        // collider is ever resized or swapped for a different shape.
        float distanceToColliderBottom = col != null ? col.bounds.extents.y : 0.5f;
        float groundCheckDistance = distanceToColliderBottom + groundCheckBuffer;
        IsGrounded = Physics.Raycast(transform.position, Vector3.down, groundCheckDistance);
        bool onSteepTrail = IsOnSteepTrail(out Vector3 slope);
        if (onSteepTrail) IsGrounded = true;

        // --- Read movement input ---
        // Keyboard.current gives you the currently active keyboard device.
        // It returns null if no keyboard is connected, so we bail out early to avoid a crash.
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // Each key on Keyboard.current exposes a .isPressed bool — true as long as the key is held.
        // We convert each held key into a +1 or -1 contribution using the ternary-like if statements.
        //
        // Horizontal axis: D or RightArrow = +1 (strafe right), A or LeftArrow = -1 (strafe left)
        float horizontal = 0f;
        bool walks = !PauseMenu.IsPaused && !CoopChat.IsTyping; // time goes on behind the Escape menu when a friend is there
        if (walks && (kb.dKey.isPressed        || kb.rightArrowKey.isPressed)) horizontal += 1f;
        if (walks && (kb.aKey.isPressed        || kb.leftArrowKey.isPressed))  horizontal -= 1f;

        // Vertical axis: W or UpArrow = +1 (move forward), S or DownArrow = -1 (move backward)
        float vertical = 0f;
        if (walks && (kb.wKey.isPressed        || kb.upArrowKey.isPressed))    vertical += 1f;
        if (walks && (kb.sKey.isPressed        || kb.downArrowKey.isPressed))  vertical -= 1f;

        // --- Build movement relative to where the player is facing ---
        // transform.forward / transform.right point along the player's own local axes (in world space),
        // so "forward" always means "the way the player is looking", not world +Z.
        Vector3 moveInput = transform.right * horizontal + transform.forward * vertical;

        // Flatten out any Y component that could sneak in if the player is tilted, then clamp
        // the magnitude to 1 so diagonal movement (e.g. W+D) isn't faster than axis-aligned movement.
        moveInput.y = 0f;
        moveInput = Vector3.ClampMagnitude(moveInput, 1f) * (ControlFactor * (1f - Halt));

        // True as long as there's any movement input at all, regardless of speed.
        bool isMoving = moveInput.sqrMagnitude > 0.0001f;
        IsMoving = isMoving;

        // --- Sprint + stamina ---
        // Left Shift held, actually moving, and not currently locked out from exhaustion.
        bool shiftHeld = kb.leftShiftKey.isPressed;
        bool wantsToSprint = shiftHeld && isMoving && !isExhausted && ControlFactor >= 1f && Halt < 0.4f;
        IsSprinting = wantsToSprint;

        if (wantsToSprint)
        {
            // Only drain stamina while genuinely sprinting (moving + shift + not exhausted).
            CurrentStamina -= DrainRate * Time.fixedDeltaTime;

            if (CurrentStamina <= 0f)
            {
                // Ran out mid-step: clamp to zero, lock out sprinting, and fall back to walk speed
                // immediately rather than waiting a frame.
                CurrentStamina = 0f;
                isExhausted = true;
                IsSprinting = false;
                RanOut?.Invoke();
            }
        }
        else
        {
            // Regenerate whenever we're not actively sprinting — includes standing still,
            // walking, or being exhausted.
            CurrentStamina += RestRate * Time.fixedDeltaTime;
            if (CurrentStamina > maxStamina) CurrentStamina = maxStamina;
        }

        // Lift the exhaustion lockout once stamina has recovered past the threshold.
        if (isExhausted && CurrentStamina >= staminaResumeThreshold)
        {
            isExhausted = false;
        }

        // --- Apply movement ---
        float currentSpeed = (IsSprinting ? SprintSpeed : WalkSpeed) * SpeedFactor;
        Vector3 velocity = moveInput * currentSpeed;

        // Apply movement by setting the Rigidbody's velocity directly.
        // We preserve the current Y velocity so gravity (and jumping) still work normally.
        float upward = rb.linearVelocity.y;
        if (isMoving && upward < StepSpeed && IsAtTrailStep(moveInput.normalized)) upward = StepSpeed;

        // Walk up along a steep part of the trail instead of pushing into it, and don't fly off at the top of it.
        float climb = onSteepTrail ? -(slope.x * velocity.x + slope.z * velocity.z) / slope.y : 0f;
        if (climb > 0f) upward = Mathf.Max(upward, climb);
        else if (wasClimbing) upward = Mathf.Min(upward, 0.5f);
        wasClimbing = climb > 0f;
        rb.linearVelocity = new Vector3(velocity.x, upward, velocity.z);

        // --- Jump ---
        // Only jump if a press was recorded since the last physics step AND the player is grounded.
        if (jumpRequested && IsGrounded && ControlFactor >= 1f && Halt <= 0f)
        {
            // ForceMode.Impulse applies an instant change in velocity, ignoring mass-over-time —
            // exactly what you want for a snappy jump.
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            wasClimbing = false;
            Jumped?.Invoke();
        }

        // Always clear the request after this physics step, whether or not the jump happened,
        // so holding Space doesn't cause repeated jumps every step you're grounded.
        jumpRequested = false;
    }

    // True from the step the player walks up a steep part of the trail until the step after it.
    private bool wasClimbing;

    // True when the feet are on a part of the trail of about 37 to 60 degrees. There the player's round bottom touches the
    // slope sideways, so the ground check above misses it, and friction can hold the player still.
    private bool IsOnSteepTrail(out Vector3 normal)
    {
        normal = Vector3.up;
        if (col == null) return false;
        Vector3 size = col.bounds.extents;
        if (!Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, size.y + size.x + groundCheckBuffer)) return false;
        normal = hit.normal;
        if (normal.y > 0.8f || normal.y < 0.5f || !IsTrail(hit)) return false;
        return hit.distance <= size.y - size.x + size.x / normal.y + groundCheckBuffer;
    }

    private const float StepHeight = 1.05f, StepSpeed = 3f;

    // True when an edge in the trail, up to about a meter high, is in the way. Without this the player hangs on it, with the
    // feet just off the ground, and can't even jump. Rocks and logs next to the trail still need a jump.
    private bool IsAtTrailStep(Vector3 direction)
    {
        if (col == null) return false;
        Bounds bounds = col.bounds;
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        float reach = bounds.extents.x + 0.2f;

        // Something steep right in front of the feet...
        if (!Physics.Raycast(feet + Vector3.up * 0.2f, direction, out RaycastHit wall, reach) || wall.normal.y > 0.6f || !IsTrail(wall)) return false;

        // ...with a flat top that is low enough.
        return Physics.Raycast(feet + direction * (reach + 0.1f) + Vector3.up * StepHeight, Vector3.down, out RaycastHit top, StepHeight - 0.1f)
            && top.normal.y > 0.7f;
    }

    private static bool IsTrail(RaycastHit hit) => hit.collider.GetComponentInParent<TrailOutput>() != null;
}
