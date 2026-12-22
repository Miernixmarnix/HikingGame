using System.Collections.Generic;
using UnityEngine;

// A trigger volume that forces a specific exposure value on AmbienceDirector while the player
// is standing inside it — e.g. force fully sheltered inside a cave that happens to sit at
// ridge altitude, or force fully exposed on an open cliff edge. Not placed anywhere yet —
// this is the escape hatch for hand-authored exceptions to the pure altitude-based ambience.
[RequireComponent(typeof(BoxCollider))]
public class AmbienceZone : MonoBehaviour
{
    [Tooltip("Exposure value this zone forces while the player is inside it (0 = fully sheltered, 1 = fully exposed).")]
    [Range(0f, 1f)]
    public float exposureOverride = 0f;

    [Tooltip("How long AmbienceDirector takes to blend into (and, when this zone is the one active, out of) this value.")]
    public float blendTime = 2f;

    [Tooltip("When the player is inside multiple overlapping zones, the highest priority one wins.")]
    public int priority = 0;

    // Every zone the player is CURRENTLY standing inside, scene-wide. This is static (shared
    // across all zones) so any single zone can work out which one currently has the highest
    // priority without AmbienceDirector needing to know zones or priorities exist at all —
    // it only ever sees a single SetExposureOverride/ClearExposureOverride call.
    private static readonly List<AmbienceZone> activeZones = new List<AmbienceZone>();

    private AmbienceDirector director;

    // Reset runs once when this component is first added in the Editor — a convenient place
    // to turn the required BoxCollider into a trigger automatically instead of making you
    // remember to check the box by hand.
    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            box.isTrigger = true;
        }
    }

    private void Awake()
    {
        director = FindFirstObjectByType<AmbienceDirector>();
        if (director == null)
        {
            Debug.LogWarning($"AmbienceZone '{name}': no AmbienceDirector found in the scene — this zone will have no effect.");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        activeZones.Add(this);
        ApplyHighestPriorityZone();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        activeZones.Remove(this);

        if (activeZones.Count == 0)
        {
            // Nothing else is overriding anymore — hand control back to the altitude
            // calculation, blending out at THIS zone's own blend time.
            if (director != null) director.ClearExposureOverride(blendTime);
            return;
        }

        ApplyHighestPriorityZone();
    }

    // Re-evaluates which currently-overlapping zone should be in control and tells its
    // director accordingly. Called whenever the set of overlapping zones changes.
    private static void ApplyHighestPriorityZone()
    {
        if (activeZones.Count == 0) return;

        AmbienceZone winner = activeZones[0];
        for (int i = 1; i < activeZones.Count; i++)
        {
            if (activeZones[i].priority > winner.priority)
            {
                winner = activeZones[i];
            }
        }

        if (winner.director != null)
        {
            winner.director.SetExposureOverride(winner.exposureOverride, winner.blendTime);
        }
    }

    // Draws a translucent box (blue at exposure 0, fading to white at exposure 1) plus a wire
    // outline, so zones are visible in the Scene view without needing to select each one.
    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Color tint = Color.Lerp(Color.blue, Color.white, exposureOverride);

        // Gizmos.matrix lets DrawCube/DrawWireCube treat box.center/box.size (which are in
        // the collider's LOCAL space) as if drawn in world space, so the gizmo correctly
        // follows this object's rotation and scale instead of only ever axis-aligned to world.
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Gizmos.color = new Color(tint.r, tint.g, tint.b, 0.25f);
        Gizmos.DrawCube(box.center, box.size);

        Gizmos.color = new Color(tint.r, tint.g, tint.b, 1f);
        Gizmos.DrawWireCube(box.center, box.size);

        Gizmos.matrix = previousMatrix;
    }
}
