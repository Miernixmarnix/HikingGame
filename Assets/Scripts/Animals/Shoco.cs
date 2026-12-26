using System.Collections;
using UnityEngine;

// A burrowing owl of Aruba. It stands at its burrow or in a tree and keeps looking at the player, blinks, and bobs up
// and down. Who comes too close makes it fly off in a low bow; young ones duck into the burrow instead. It comes back
// when the player has been far away for a while.
public class Shoco : ArubaBird
{
    [Tooltip("A young one that ducks into the burrow. The others fly off.")]
    public bool ducks;
    [Tooltip("The others at the same burrow. When one is scared, all are.")]
    public Shoco[] family = new Shoco[0];

    [Tooltip("Meters. Closer than this is too close.")]
    public float shy = 5.5f;
    [Tooltip("It watches the player from this many meters.")]
    public float watchesFrom = 26f;
    [Tooltip("Seconds that it stays away, and how far away the player has to be before it dares to come back.")]
    public float staysAway = 70f, backWhenPlayerIs = 34f;

    [Tooltip("Up to where it flies: meters, and degrees from the way it looks.")]
    public Vector2[] escapes = { new Vector2(30f, 150f), new Vector2(30f, -150f), new Vector2(28f, 180f), new Vector2(30f, 110f), new Vector2(30f, -110f) };

    [Header("Sounds")]
    public AudioClip[] calls;
    public AudioClip[] alarms;

    private Vector3 home;
    private Quaternion homeTurn;
    private float yaw, pitch, glanceYaw, nextGlance, bob, nextBob, nextCall, hidden, bodyYaw;
    private bool scared;

    public bool IsScared => scared;

    private void Start()
    {
        home = transform.position;
        homeTurn = transform.rotation;
        nextBob = Time.time + Random.Range(1f, 5f);
        nextCall = Time.time + Random.Range(12f, 35f);
        StartCoroutine(Live());
    }

    private IEnumerator Live()
    {
        while (true)
        {
            while (!IsTooClose()) yield return null;
            scared = true;
            foreach (Shoco other in family) if (!other.scared) other.Alarm();
            if (ducks) yield return Duck();
            else yield return FlyOff();
            scared = false;
        }
    }

    private bool alarmed;
    private void Alarm() => alarmed = true;

    private bool IsTooClose()
    {
        bool now = alarmed || places.Closeness(home) < shy + (ducks ? 0.6f : 0f) || places.IsThreatened(transform.position);
        alarmed = false;
        return now;
    }

    private IEnumerator Duck()
    {
        yield return new WaitForSeconds(Random.Range(0f, 0.35f));
        for (hidden = 0f; hidden < 1f; hidden = Mathf.Min(1f, hidden + Time.deltaTime * 4.5f)) yield return null;
        Show(false);
        yield return new WaitForSeconds(Random.Range(8f, 14f));
        // A careful look first: the young ones are curious.
        while (places.Closeness(home) < shy + 3.5f) yield return new WaitForSeconds(Random.Range(0.8f, 2f));
        Show(true);
        for (; hidden > 0f; hidden = Mathf.Max(0f, hidden - Time.deltaTime * 0.7f)) yield return null;
    }

    private IEnumerator FlyOff()
    {
        Say(alarms, 0.7f);
        yield return new WaitForSeconds(Random.Range(0.1f, 0.25f));

        // Away from the player, and where nothing hangs over it.
        Vector3 from = transform.position, away = Vector3.ProjectOnPlane(from - places.Player, Vector3.up).normalized, best = Vector3.zero;
        float most = float.MinValue;
        foreach (Vector2 escape in escapes)
        {
            Vector3 side = Quaternion.Euler(0f, escape.y, 0f) * (homeTurn * Vector3.forward), to = from + side * escape.x + Vector3.up * 0.5f;
            float good = Vector3.Dot(side, away) + (places.PlanFlight(from, to, 2.2f, false, way) ? 3f : 0f);
            if (good > most) (most, best) = (good, to);
        }
        if (!places.PlanFlight(from, best, 2.2f, false, way)) { way.Clear(); way.Add(from); way.Add(from + Vector3.up * 1.5f + (best - from).normalized * 1.5f); way.Add(best + Vector3.up * 5f); }
        yield return Fly(7.5f, 4.2f, 0.45f);
        Show(false);
        transform.SetPositionAndRotation(home, homeTurn);
        Fold();

        yield return new WaitForSeconds(staysAway);
        while (places.PlayerDistance(home) < backWhenPlayerIs || places.InSight(home) && places.PlayerDistance(home) < 60f) yield return new WaitForSeconds(1f);
        Show(true);
    }

    private void LateUpdate()
    {
        Blink();
        if (!Shown || Flying) return;

        // The head turns to the player, almost all the way around. When that isn't enough the body follows.
        Vector3 to = Quaternion.Inverse(homeTurn) * (places.Eyes - head.position);
        float wantedYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, wantedPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        if (to.magnitude > watchesFrom)
        {
            if (Time.time > nextGlance)
            {
                glanceYaw = Random.Range(-95f, 95f);
                nextGlance = Time.time + Random.Range(1.2f, 5f);
            }
            wantedYaw = glanceYaw;
            wantedPitch = 0f;
        }
        float off = Mathf.DeltaAngle(bodyYaw, wantedYaw);
        if (!ducks && Mathf.Abs(off) > 100f) bodyYaw = Mathf.MoveTowardsAngle(bodyYaw, wantedYaw, Time.deltaTime * 120f);
        transform.rotation = homeTurn * Quaternion.Euler(0f, bodyYaw, 0f);
        yaw = Mathf.Lerp(yaw, Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, wantedYaw), -135f, 135f), 1f - Mathf.Exp(-7f * Time.deltaTime));
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(wantedPitch, -30f, 30f), 1f - Mathf.Exp(-7f * Time.deltaTime));

        // Two quick bows, more often when somebody comes near.
        float near = Mathf.InverseLerp(16f, 6f, to.magnitude);
        if (Time.time > nextBob)
        {
            bob = 1f;
            nextBob = Time.time + Random.Range(3f, 8f) * Mathf.Lerp(1f, 0.45f, near);
        }
        bob = Mathf.MoveTowards(bob, 0f, Time.deltaTime / 0.75f);
        float down = Mathf.Pow(Mathf.Sin(bob * Mathf.PI * 2f), 2f), breathe = 0.002f * Mathf.Sin(Time.time * 2.1f + home.x);
        body.localPosition = bodyPlace + Vector3.up * (breathe - 0.045f * down) + Vector3.forward * (0.02f * down) - new Vector3(0f, 0.2f, 0.28f) * Mathf.SmoothStep(0f, 1f, hidden);
        legs.localScale = new Vector3(1f, 1f - 0.4f * down, 1f);
        body.localRotation = bodyTurn * Quaternion.Euler(14f * down, 0f, 0f);
        head.localRotation = Quaternion.Inverse(body.localRotation) * Quaternion.Euler(pitch, yaw, 0f) * headTurn;

        if (Time.time > nextCall && !ducks)
        {
            nextCall = Time.time + Random.Range(30f, 75f);
            if (to.magnitude < 40f) Say(calls, 0.35f);
        }
    }
}
