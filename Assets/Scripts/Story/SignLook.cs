using UnityEngine;

// The first time in a hike that the player comes near a sign, they stop, turn to it, look for a moment and say what it is.
// This object stands in the middle of the board, and its blue arrow points out of the back of it.
// Trailhead > Aruba > Build Parking Lot places the one at the trail.
[DefaultExecutionOrder(-50)] // before CameraController, so the view never lags a frame
public class SignLook : MonoBehaviour
{
    public ThoughtBorder.Line line;
    [Range(0f, 1f)] public float volume = 1f;

    [Header("Looking")]
    [Tooltip("Off = the player only says the line, and nothing takes the view.")]
    public bool turnToIt = true;
    [Tooltip("Meters from the sign.")]
    [Range(1.5f, 10f)] public float distance = 4f;
    [Tooltip("Up to double for someone who has to turn all the way around, so it never spins.")]
    [Range(0.2f, 3f)] public float turnSeconds = 0.75f;
    [Tooltip("Seconds that they look before they speak and can move again.")]
    [Range(0f, 5f)] public float lookSeconds = 1f;
    [Tooltip("The save remembers it under this name, so it happens once in a hike.")]
    public string onceAs = "said-trail-name";

    // While it holds the view, and while it is about to. Other lines wait.
    public static bool IsLooking { get; private set; }
    public static bool IsNext { get; private set; }

    private const float WidestAngle = 78f; // degrees beside the front of the board
    private const float RunUp = 4.6f;      // meters before it in which a sprinting player can't jump, or they fly past
    private const float NoJump = 0.001f;

    private PlayerMovement player;
    private CameraController view;
    private ItemHolder holder;
    private SaveSystem save;
    private ArrivalFade arrival;
    private bool looking, ready;
    private float time, turning, fromYaw, fromPitch;

    // Needed because this project keeps static values between Play sessions in the Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsLooking = IsNext = false;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        view = FindAnyObjectByType<CameraController>();
        holder = FindAnyObjectByType<ItemHolder>();
        save = FindAnyObjectByType<SaveSystem>();
        arrival = FindAnyObjectByType<ArrivalFade>();
    }

    private void Update()
    {
        if (player == null || !save.IsLoaded || Time.timeScale == 0f || PauseMenu.IsPaused) return;
        if (!ready)
        {
            ready = true;
            // Someone who comes back from the trail knows where it is.
            if (!string.IsNullOrEmpty(save.Entrance)) save.SetObjectiveDone(onceAs);
        }
        if (IsWaiting)
        {
            Speak();
            return;
        }
        if (looking)
        {
            Look();
            return;
        }
        if (save.IsObjectiveDone(onceAs))
        {
            enabled = false;
            return;
        }
        Vector3 place = transform.InverseTransformPoint(view.transform.position);
        place.y = 0f;
        bool inFront = Vector3.Angle(Vector3.back, place) < WidestAngle;
        IsNext = inFront && place.magnitude < distance;
        player.Halt = inFront && !IsNext && place.magnitude < distance + RunUp && player.IsSprinting ? NoJump : 0f;
        if (IsNext && place.magnitude > 0.5f && CanBegin()) Begin();
    }

    private bool CanBegin()
    {
        if (InventoryUI.IsOpen || !player.IsGrounded || player.ControlFactor < 1f || view.LookLocked || view.Zoom > 1.01f) return false;
        if (holder != null && holder.Charge > 0f || arrival != null && arrival.gameObject.activeSelf || PlayerThoughts.Of(player).IsSpeaking) return false;
        return !Physics.Linecast(view.transform.position, transform.position - transform.forward * 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void Begin()
    {
        if (!turnToIt)
        {
            Speak();
            return;
        }
        looking = IsLooking = true;
        PlayerThoughts.Of(player).Hush(); // no yawn or panting, only the line
        time = 0f;
        fromYaw = player.transform.eulerAngles.y;
        fromPitch = view.Pitch;
        view.LookLocked = true;
        turning = turnSeconds * (1f + Mathf.InverseLerp(60f, 180f, Vector3.Angle(view.transform.forward, transform.position - view.transform.position)));
    }

    private void Look()
    {
        // The backpack can still be opened, and then this waits.
        if (InventoryUI.IsOpen) return;
        time += Time.deltaTime;
        player.Halt = Mathf.SmoothStep(0f, 1f, time / 0.35f);

        // To where the sign is now, because the player still takes a last step.
        Vector3 to = transform.position - view.transform.position;
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        float t = Mathf.Clamp01(time / turning);
        t = t * t * t * (t * (6f * t - 15f) + 10f);
        player.transform.rotation = Quaternion.Euler(0f, fromYaw + Mathf.DeltaAngle(fromYaw, yaw) * t, 0f);
        view.Pitch = Mathf.Lerp(fromPitch, pitch, t);

        if (time < turning + lookSeconds) return;
        LetGo();
        Speak();
    }

    // The friend is saying his line about it, so this one comes after that.
    private bool IsWaiting { get; set; }

    private bool SayIt()
    {
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        return CoopGame.IsGuest ? VoiceLines.Second.sign.SayOrShow(thoughts, volume, 3.6f) : line.Say(thoughts, volume);
    }

    // Only now it is done: who stops the game during the turn gets it again.
    private void Speak()
    {
        bool said = SayIt();
        IsWaiting = !said && CoopGame.IsConnected;
        if (!said) return;
        save.SetObjectiveDone(onceAs);
    }

    private void LetGo()
    {
        IsNext = false;
        if (player != null) player.Halt = 0f;
        if (!looking) return;
        looking = IsLooking = false;
        if (view != null) view.LookLocked = false;
    }

    private void OnDisable() => LetGo();

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, distance);
        Gizmos.DrawRay(transform.position, -transform.forward * distance);
    }
}
