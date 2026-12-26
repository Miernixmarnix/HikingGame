using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A small lizard that lies in the sun. When the player comes close it shoots away in short bursts and is gone under a
// bush. Much later it lies there again.
public class Lizard : MonoBehaviour
{
    public AnimalPlaces places;

    [Tooltip("From where it lies in the sun to under the bush.")]
    public Vector3[] route = new Vector3[0];
    [Tooltip("Up to this point of the route it is on a stone, and not on the ground.")]
    public int onStone;

    [Tooltip("Meters. Closer than this is too close.")]
    public float shy = 3.3f;
    public float speed = 3.4f;
    [Tooltip("Seconds before it may come out again.")]
    public Vector2 staysAway = new Vector2(45f, 90f);

    [Header("Parts of the model")]
    public Transform chest;
    public Transform head, tail, tailMiddle, tailEnd;
    public Transform[] legs;

    private Renderer[] renderers;
    private Quaternion turn;
    private float phase, wiggle, lift, liftGoal, nextLift, look, lookGoal;
    private bool running;

    private void Start()
    {
        renderers = GetComponentsInChildren<Renderer>();
        turn = transform.rotation;
        StartCoroutine(Live());
    }

    private IEnumerator Live()
    {
        while (true)
        {
            while (places.Daylight > 0.35f && places.Closeness(transform.position) > shy && !places.IsThreatened(transform.position, 1.6f)) yield return null;
            yield return Hide();
            foreach (Renderer one in renderers) one.enabled = false;
            yield return new WaitForSeconds(Random.Range(staysAway.x, staysAway.y));
            while (places.Daylight < 0.6f || places.PlayerDistance(route[0]) < 14f || places.InSight(route[0]) && places.PlayerDistance(route[0]) < 40f) yield return new WaitForSeconds(1f);
            transform.SetPositionAndRotation(route[0], turn);
            foreach (Renderer one in renderers) one.enabled = true;
        }
    }

    private IEnumerator Hide()
    {
        float burst = Random.Range(0.25f, 0.5f);
        for (int i = 1; i < route.Length; i++)
        {
            while (true)
            {
                Vector3 to = route[i] - transform.position;
                if (i > onStone) to.y = 0f;
                float step = speed * Time.deltaTime;
                if (to.magnitude <= step) break;
                burst -= Time.deltaTime;
                if (burst < 0f)
                {
                    // It stops dead and listens, but not when the player is right behind it.
                    running = false;
                    float still = places.Closeness(transform.position) < 1.8f ? 0.05f : Random.Range(0.15f, 0.5f);
                    yield return new WaitForSeconds(still);
                    burst = Random.Range(0.22f, 0.5f);
                }
                running = true;
                Vector3 at = transform.position + to.normalized * step, up = Vector3.up;
                if (i > onStone && AnimalPlaces.FindGround(at, out RaycastHit hit)) (at.y, up) = (hit.point.y, hit.normal);
                Quaternion ahead = Quaternion.LookRotation(Vector3.ProjectOnPlane(i > onStone ? to : to.normalized, up), i > onStone ? up : Vector3.up);
                transform.SetPositionAndRotation(at, Quaternion.Slerp(transform.rotation, ahead, 1f - Mathf.Exp(-16f * Time.deltaTime)));
                yield return null;
            }
        }
        running = false;
    }

    private void LateUpdate()
    {
        if (!renderers[0].enabled) return;
        wiggle = Mathf.MoveTowards(wiggle, running ? 1f : 0f, Time.deltaTime * 8f);
        phase += Time.deltaTime * (running ? 34f : 0f);
        if (Time.time > nextLift)
        {
            // Now and then it lifts itself up and looks around.
            liftGoal = Random.value < 0.45f ? 1f : 0f;
            lookGoal = Random.Range(-35f, 35f);
            nextLift = Time.time + Random.Range(0.6f, 3.5f);
        }
        lift = Mathf.Lerp(lift, running ? 0.4f : liftGoal, 1f - Mathf.Exp(-9f * Time.deltaTime));
        look = Mathf.Lerp(look, running ? 0f : lookGoal, 1f - Mathf.Exp(-9f * Time.deltaTime));

        float swing = Mathf.Sin(phase) * wiggle, idle = Mathf.Sin(Time.time * 0.9f + route[0].x) * (1f - wiggle);
        chest.localRotation = Quaternion.Euler(-9f * lift, 9f * swing, 0f);
        head.localRotation = Quaternion.Euler(-10f * lift, look - 9f * swing, 0f);
        tail.localRotation = Quaternion.Euler(0f, 16f * Mathf.Sin(phase - 1f) * wiggle + 7f * idle, 0f);
        tailMiddle.localRotation = Quaternion.Euler(0f, 24f * Mathf.Sin(phase - 2f) * wiggle + 11f * idle, 0f);
        tailEnd.localRotation = Quaternion.Euler(0f, 30f * Mathf.Sin(phase - 3f) * wiggle + 16f * idle, 0f);
        for (int i = 0; i < legs.Length; i++) legs[i].localRotation = Quaternion.Euler(0f, 38f * Mathf.Sin(phase + (i == 0 || i == 3 ? 0f : Mathf.PI)) * wiggle, 0f);
    }
}
