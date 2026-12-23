using UnityEngine;

// A log that rolls or shifts when the player walks into it. The player's own push does the work;
// this only keeps it from ever flying off, and lets it lie still until something touches it.
// How heavy it feels is the Mass on the Rigidbody. Its place is not saved.
// Trailhead > Setup Physics Logs adds this to logs on the map.
[RequireComponent(typeof(Rigidbody))]
public class PushableLog : MonoBehaviour
{
    [Tooltip("Meters per second. The log never moves faster than this, however hard it is pushed.")]
    public float maxSpeed = 3f;

    [Tooltip("Radians per second. The log never rolls faster than this.")]
    public float maxRoll = 5f;

    [Tooltip("Falling this far below where it started puts it back, for a log pushed off a cliff.")]
    public float fallLimit = 60f;

    // Where the log lay before it was made pushable, so Remove Physics Logs can put it back.
    [HideInInspector] public bool wasStatic;
    [HideInInspector] public Vector3 staticPosition;

    private const float RestCheckTime = 1f;
    private const float RestDistance = 0.05f;

    private Rigidbody body;
    private Vector3 checkedPosition;
    private float nextRestCheck;
    private Vector3 homePosition;
    private Quaternion homeRotation;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.maxLinearVelocity = maxSpeed;
        body.maxAngularVelocity = maxRoll;
        body.maxDepenetrationVelocity = 1f; // no sudden jump when something overlaps it
        homePosition = transform.position;
        homeRotation = transform.rotation;
        body.Sleep();
    }

    private void FixedUpdate()
    {
        if (body.IsSleeping()) return;

        if (body.position.y < homePosition.y - fallLimit)
        {
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.position = homePosition;
            body.rotation = homeRotation;
        }

        // On bumpy ground a log can keep rocking forever, so it is put to rest once it stays in place.
        if (Time.time < nextRestCheck) return;
        nextRestCheck = Time.time + RestCheckTime;
        if (Vector3.Distance(body.position, checkedPosition) < RestDistance) body.Sleep();
        checkedPosition = body.position;
    }
}
