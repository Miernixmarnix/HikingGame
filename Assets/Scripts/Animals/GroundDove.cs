using System.Collections;
using UnityEngine;

// One of the doves of a DoveFlock: it walks about with a nodding head, pecks, and looks up now and then.
public class GroundDove : ArubaBird
{
    public AudioClip[] whirrs;

    private const float WalkSpeed = 0.42f, Around = 0.85f, StepLength = 0.1f;

    private DoveFlock flock;
    private Coroutine life;
    private float walked, peck, look, lookGoal, nextLook, moving;
    private Vector3 up = Vector3.up;

    public bool IsAway { get; private set; }

    public void Join(DoveFlock flock)
    {
        this.flock = flock;
        life = StartCoroutine(Live());
    }

    public void Appear()
    {
        Fold();
        if (life != null) StopCoroutine(life);
        Vector2 aside = Random.insideUnitCircle * Around;
        Vector3 at = flock.Spot + new Vector3(aside.x, 0f, aside.y);
        if (AnimalPlaces.FindGround(at, out RaycastHit hit)) at = hit.point;
        transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        Show(true);
        IsAway = false;
        life = StartCoroutine(Live());
    }

    public void Leave(Vector3 to, bool lands)
    {
        StopCoroutine(life);
        IsAway = true;
        life = StartCoroutine(Away(to, lands));
    }

    private IEnumerator Away(Vector3 to, bool lands)
    {
        yield return new WaitForSeconds(Random.Range(0f, 0.22f));
        Say(whirrs, 0.55f);
        peck = 0f;
        Vector2 aside = Random.insideUnitCircle * Around;
        Vector3 end = to + new Vector3(aside.x, 0f, aside.y), from = transform.position;
        if (lands && AnimalPlaces.FindGround(end, out RaycastHit hit)) end = hit.point;
        float bow = Vector3.Distance(from, end) * Random.Range(0.1f, 0.15f);
        // When a leaf is in the way for this one, it goes up more steeply.
        if (!places.PlanFlight(from, end, bow, lands, way))
        {
            way.Clear();
            for (int i = 0; i <= 30; i++)
            {
                float t = i / 30f;
                way.Add(Vector3.Lerp(from, end, t) + Vector3.up * (7f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * (lands ? 1f : 0.6f)))));
            }
        }
        yield return Fly(Random.Range(7.5f, 8.8f), 11f, 0.1f);
        if (!lands) Show(false);
        up = Vector3.up;
        IsAway = false;
        if (lands) life = StartCoroutine(Live());
    }

    private IEnumerator Live()
    {
        yield return new WaitForSeconds(Random.Range(0f, 1f));
        while (true)
        {
            // A few steps...
            Vector2 aside = Random.insideUnitCircle * Around;
            Vector3 goal = flock.Spot + new Vector3(aside.x, 0f, aside.y);
            for (float left = Random.Range(0.8f, 3.5f); left > 0f; left -= Time.deltaTime)
            {
                Vector3 to = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up);
                if (to.magnitude < 0.08f) break;
                Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                ahead = Vector3.RotateTowards(ahead, to.normalized, Time.deltaTime * 4f, 0f);
                bool free = true;
                foreach (GroundDove other in flock.doves) if (other != this && Vector3.Distance(other.transform.position, transform.position + ahead * 0.17f) < 0.24f) free = false;
                moving = Mathf.MoveTowards(moving, free ? 1f : 0f, Time.deltaTime * 6f);
                Step(ahead, WalkSpeed * moving * Time.deltaTime * Mathf.InverseLerp(-0.2f, 0.8f, Vector3.Dot(ahead, to.normalized)));
                yield return null;
            }
            moving = 0f;
            // ...and then some seeds.
            for (int i = Random.Range(0, 5); i > 0; i--)
            {
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.34f)
                {
                    peck = Mathf.Sin(t * Mathf.PI);
                    yield return null;
                }
                peck = 0f;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.4f));
            }
            yield return new WaitForSeconds(Random.Range(0.2f, 1.8f));
        }
    }

    private void Step(Vector3 ahead, float length)
    {
        Vector3 at = transform.position + ahead * length;
        if (AnimalPlaces.FindGround(at, out RaycastHit hit))
        {
            at.y = Mathf.Lerp(transform.position.y, hit.point.y, 0.5f);
            up = Vector3.Slerp(up, hit.normal, Time.deltaTime * 5f);
        }
        walked += length;
        transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, up), up));
    }

    private void LateUpdate()
    {
        if (!Shown || Flying) return;
        if (Time.time > nextLook)
        {
            lookGoal = Random.Range(-60f, 60f);
            nextLook = Time.time + Random.Range(0.4f, 2.2f);
        }
        look = Mathf.Lerp(look, peck > 0f || moving > 0f ? 0f : lookGoal, 1f - Mathf.Exp(-12f * Time.deltaTime));

        // The head stays where it is and then jumps forward, once per step.
        float step = Mathf.Repeat(walked / StepLength, 1f), nod = moving * (step < 0.65f ? 0.5f - step / 0.65f : (step - 0.65f) / 0.35f - 0.5f) * 0.03f;
        body.localPosition = bodyPlace + Vector3.up * (0.004f * Mathf.Abs(Mathf.Sin(walked / StepLength * Mathf.PI)) * moving - 0.014f * peck);
        body.localRotation = bodyTurn * Quaternion.Euler(38f * peck, 0f, 2.5f * moving * Mathf.Sin(walked / StepLength * Mathf.PI));
        head.localRotation = headTurn * Quaternion.Euler(30f * peck, look, 0f);
        head.localPosition = headPlace + Vector3.forward * nod;
        for (int i = 0; i < legs.childCount; i++) legs.GetChild(i).localRotation = Quaternion.Euler(28f * moving * Mathf.Sin(walked / StepLength * Mathf.PI + i * Mathf.PI), 0f, 0f);
    }

    private Vector3 headPlace;

    protected override void Awake()
    {
        base.Awake();
        headPlace = head.localPosition;
    }
}
