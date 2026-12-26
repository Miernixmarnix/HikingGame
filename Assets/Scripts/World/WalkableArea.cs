using UnityEngine;

// Where the player can stand in the parking lot and on the spooky trail. When a place was rebuilt since the last save,
// SaveSystem puts the player on the nearest good spot. The tools under Trailhead > Aruba fill it in.
public class WalkableArea : MonoBehaviour
{
    [HideInInspector] public Vector3[] places;  // on the ground
    [HideInInspector] public float[] room;      // meters around each that are free to walk

    private const float FeetToMiddle = 1.03f;

    public Vector3 Nearest(Vector3 saved)
    {
        if (places == null || places.Length == 0) return saved;
        int nearest = 0;
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0; i < places.Length; i++)
        {
            Vector3 way = saved - places[i];
            way.y = 0f;
            float away = way.magnitude;
            inside |= away < room[i];
            if (away >= best) continue;
            best = away;
            nearest = i;
        }
        if (inside && Physics.Raycast(new Vector3(saved.x, places[nearest].y + 6f, saved.z), Vector3.down, out RaycastHit ground, 15f, LayerMask.GetMask("Ground")))
        {
            // Jumping or standing on something is fine, being inside something isn't.
            Vector3 spot = new Vector3(saved.x, Mathf.Clamp(saved.y, ground.point.y + FeetToMiddle, ground.point.y + 4f), saved.z);
            foreach (Collider other in Physics.OverlapCapsule(spot + Vector3.up * 0.6f, spot - Vector3.up * 0.35f, 0.4f, Physics.DefaultRaycastLayers | 1 << 2, QueryTriggerInteraction.Ignore))
            {
                if (other.GetComponentInParent<PlayerMovement>() == null && other.GetComponentInParent<ThrowableItem>() == null) return places[nearest] + Vector3.up * FeetToMiddle;
            }
            return spot;
        }
        return places[nearest] + Vector3.up * FeetToMiddle;
    }
}
