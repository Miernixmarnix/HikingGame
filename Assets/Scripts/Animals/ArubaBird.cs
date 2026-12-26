using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What the shoco and the ground dove have in common: a body whose parts move by code, folded or beating wings, and
// flying along a planned way. The feet are at the origin and the bird looks to its own +Z.
public abstract class ArubaBird : MonoBehaviour
{
    public AnimalPlaces places;
    public AudioSource voice;

    [Header("Parts of the model")]
    public Transform body;
    public Transform head, leftWing, rightWing, legs, eyelids;

    [Tooltip("Where the folded right wing points: down for who stands upright, back for who doesn't.")]
    public Vector3 foldedWing = Vector3.back;

    // The wing then lies flat against the side.
    public Quaternion Folded => Quaternion.LookRotation(Vector3.Cross(foldedWing.normalized, Vector3.right), Vector3.right);

    protected readonly List<Vector3> way = new List<Vector3>();
    protected Quaternion bodyTurn, headTurn;
    protected Vector3 bodyPlace;
    private Renderer[] renderers;
    private float spread, beat, nextBlink;

    public bool Flying { get; private set; }
    public bool Shown { get; private set; } = true;

    protected virtual void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        voice.SetKind(SoundKind.Birds);
        bodyTurn = body.localRotation;
        bodyPlace = body.localPosition;
        headTurn = head.localRotation;
        nextBlink = Time.time + Random.Range(0.5f, 5f);
        PoseWings();
    }

    protected void Show(bool on)
    {
        Shown = on;
        foreach (Renderer one in renderers) one.enabled = on;
    }

    protected IEnumerator Fly(float speed, float beats, float glide)
    {
        Flying = true;
        float all = 0f, gone = 0f;
        for (int i = 1; i < way.Count; i++) all += Vector3.Distance(way[i], way[i - 1]);
        Quaternion turn = transform.rotation;
        int part = 1;
        float start = 0f;
        while (gone < all)
        {
            float left = all - gone, pace = speed * Mathf.Min(Mathf.Lerp(0.35f, 1f, gone / 1.6f), Mathf.Lerp(0.3f, 1f, left / 1.8f));
            gone += pace * Time.deltaTime;
            float length = Vector3.Distance(way[part], way[part - 1]);
            while (part < way.Count - 1 && gone > start + length)
            {
                start += length;
                part++;
                length = Vector3.Distance(way[part], way[part - 1]);
            }
            Vector3 to = way[part] - way[part - 1], flat = new Vector3(to.x, to.y * 0.5f, to.z);
            transform.position = Vector3.Lerp(way[part - 1], way[part], (gone - start) / Mathf.Max(length, 0.001f));
            if (flat.sqrMagnitude > 1e-6f) turn = Quaternion.Slerp(turn, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-9f * Time.deltaTime));
            transform.rotation = turn;
            // It beats hard going up, and glides a little now and then on the way down.
            bool gliding = to.y < 0f && left > 2.5f && Mathf.Repeat(gone, 7f) < glide * 7f;
            spread = Mathf.MoveTowards(spread, 1f, Time.deltaTime * 9f);
            beat = gliding ? Mathf.MoveTowardsAngle(beat, 0f, Time.deltaTime * 400f) : beat + Time.deltaTime * beats * 360f;
            PoseWings();
            legs.localScale = new Vector3(1f, Mathf.MoveTowards(legs.localScale.y, left < 1f ? 1f : 0.25f, Time.deltaTime * 6f), 1f);
            body.localRotation = bodyTurn * Quaternion.Euler(left < 1.2f ? -25f : 18f * spread, 0f, 0f);
            head.localRotation = headTurn;
            yield return null;
        }
        Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        transform.SetPositionAndRotation(way[way.Count - 1], Quaternion.LookRotation(ahead));
        Flying = false;
        while (spread > 0f && !Flying)
        {
            spread = Mathf.MoveTowards(spread, 0f, Time.deltaTime * 6f);
            PoseWings();
            yield return null;
        }
    }

    protected void Fold()
    {
        spread = 0f;
        Flying = false;
        legs.localScale = Vector3.one;
        body.localRotation = bodyTurn;
        PoseWings();
    }

    // The right wing lies along its own +X; the left one is its mirror image.
    private void PoseWings()
    {
        Quaternion open = Quaternion.Euler(0f, 0f, 12f + 52f * Mathf.Sin(beat * Mathf.Deg2Rad)), right = Quaternion.Slerp(Folded, open, spread);
        rightWing.localRotation = right;
        leftWing.localRotation = new Quaternion(right.x, -right.y, -right.z, right.w);
        rightWing.localScale = leftWing.localScale = new Vector3(Mathf.Lerp(0.72f, 1f, spread), 1f, Mathf.Lerp(0.8f, 1f, spread));
    }

    // Shut for a moment now and then.
    protected void Blink()
    {
        if (eyelids == null) return;
        if (Time.time > nextBlink + 0.13f) nextBlink = Time.time + Random.Range(1.6f, 6.5f);
        eyelids.gameObject.SetActive(Shown && Time.time > nextBlink);
    }

    protected void Say(AudioClip[] clips, float volume, float low = 0.93f, float high = 1.07f)
    {
        if (clips == null || clips.Length == 0) return;
        voice.pitch = Random.Range(low, high);
        voice.PlayOneShot(clips[Random.Range(0, clips.Length)], volume);
    }
}
