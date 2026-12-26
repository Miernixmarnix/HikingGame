using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Two to four ground doves that look for seeds together. When the player comes too close they burst away with whirring
// wings and land further on. At night they are gone.
public class DoveFlock : MonoBehaviour
{
    public AnimalPlaces places;
    public GroundDove[] doves;

    [Tooltip("Meters. Closer than this is too close. Running is noticed from further away.")]
    public float shy = 4.6f;
    [Tooltip("Meters to where they land again.")]
    public Vector2 flight = new Vector2(11f, 40f);

    public Vector3 Spot { get; private set; }

    private void Start()
    {
        Spot = transform.position;
        foreach (GroundDove dove in doves) dove.Join(this);
        StartCoroutine(Live());
    }

    private bool IsDay => places.Daylight > 0.3f;

    private IEnumerator Live()
    {
        while (true)
        {
            if (!IsDay)
            {
                // To their sleeping tree.
                yield return Leave(null);
                while (places.Daylight < 0.45f) yield return new WaitForSeconds(1f);
                yield return ComeBack();
                continue;
            }
            bool scared = false;
            foreach (GroundDove dove in doves) scared |= places.Closeness(dove.transform.position) < shy || places.IsThreatened(dove.transform.position);
            if (!scared) { yield return null; continue; }

            Vector3? next = FindSpot();
            yield return Leave(next);
            if (next == null)
            {
                yield return new WaitForSeconds(45f);
                yield return ComeBack();
            }
        }
    }

    private Vector3? FindSpot()
    {
        List<Vector3> good = new List<Vector3>(), way = new List<Vector3>();
        foreach (Vector3 spot in places.landings)
        {
            float far = Vector3.Distance(spot, Spot);
            if (far < flight.x || far > flight.y || places.PlayerDistance(spot) < flight.x) continue;
            if (IsTaken(spot) || !places.PlanFlight(Spot, spot, far * 0.12f, true, way)) continue;
            good.Add(spot);
        }
        return good.Count > 0 ? good[Random.Range(0, good.Count)] : (Vector3?)null;
    }

    private bool IsTaken(Vector3 spot)
    {
        foreach (DoveFlock other in transform.parent.GetComponentsInChildren<DoveFlock>()) if (other != this && Vector3.Distance(other.Spot, spot) < 6f) return true;
        return false;
    }

    private IEnumerator Leave(Vector3? next)
    {
        Vector3 away = Vector3.ProjectOnPlane(Spot - places.Player, Vector3.up).normalized;
        Vector3 to = next ?? Spot + Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * away * 34f;
        Spot = to;
        foreach (GroundDove dove in doves) if (dove.Shown) dove.Leave(to, next != null);
        yield return null;
        foreach (GroundDove dove in doves) while (dove.IsAway) yield return null;
    }

    // At a place where nobody sees them arrive.
    private IEnumerator ComeBack()
    {
        while (true)
        {
            Vector3 spot = places.landings[Random.Range(0, places.landings.Length)];
            if (IsDay && places.PlayerDistance(spot) > 24f && !places.InSight(spot) && !IsTaken(spot))
            {
                Spot = spot;
                foreach (GroundDove dove in doves) dove.Appear();
                yield break;
            }
            yield return new WaitForSeconds(0.5f);
        }
    }
}
