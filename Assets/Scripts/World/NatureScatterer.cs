using UnityEngine;

// Pure data + gizmo visualization for scattering nature props across an area.
// All the actual scattering logic lives in the Editor-only NatureScattererEditor script,
// NOT here — this script must be safe to compile into a real game build (no UnityEditor
// references allowed), even though scattering itself only ever runs in the Editor.
public class NatureScatterer : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Prefabs to scatter. One is picked at random per placement (weighted by 'Weights' if provided).")]
    public GameObject[] prefabs;

    [Tooltip("Relative pick weight per prefab, same length as Prefabs. If the lengths don't match, every prefab is treated as weight 1 (uniform random pick).")]
    public float[] weights;

    [Header("Area")]
    [Tooltip("Center of the scatter area on the XZ (horizontal) plane, in world space.")]
    public Vector2 areaCenterXZ = Vector2.zero;

    [Tooltip("Width (X) and depth (Z) of the scatter area, in meters.")]
    public Vector2 areaSizeXZ = new Vector2(120, 120);

    [Tooltip("Height above the area each downward raycast starts from. Must be higher than the tallest terrain point in the area, or placements on tall ground will be missed.")]
    public float raycastHeight = 200f;

    [Tooltip("Only ground on these physics layers counts as a valid placement surface.")]
    public LayerMask groundMask = ~0;

    [Header("Placement rules")]
    [Tooltip("How many props to try to place. The actual number placed may be lower if the area is small, crowded, or heavily restricted.")]
    public int targetCount = 300;

    [Tooltip("Minimum distance, in meters, required between any two placed props.")]
    public float minSpacing = 4f;

    [Tooltip("Reject a placement if the ground there is below this world-space Y height.")]
    public float minHeight = 0f;

    [Tooltip("Reject a placement if the ground there is above this world-space Y height.")]
    public float maxHeight = 1000f;

    [Tooltip("Reject a placement if the ground there is steeper than this angle, measured from flat/horizontal.")]
    public float maxSlopeDegrees = 30f;

    [Tooltip("Off = props always stand perfectly upright (good for trees). On = props tilt to match the ground's slope (good for rocks and logs lying on a hillside).")]
    public bool alignToGroundNormal = false;

    [Tooltip("Only used when Align To Ground Normal is on. 0 = stay upright regardless of slope, 1 = fully match the slope.")]
    public float alignBlend = 1f;

    [Tooltip("Sinks each prop slightly into the ground, in meters, to hide any tiny visible gap at its base.")]
    public float sinkIntoGround = 0.05f;

    [Header("Variation")]
    [Tooltip("Each prop gets a random uniform scale picked from this range.")]
    public Vector2 uniformScaleRange = new Vector2(0.85f, 1.25f);

    [Tooltip("On top of the uniform scale, the Y axis alone gets extra random jitter of up to +/- this fraction, so props don't all look identically stretched.")]
    public float extraVerticalScaleJitter = 0.1f;

    [Tooltip("Random seed. The same seed with the same settings always produces the exact same scatter result.")]
    public int seed = 12345;

    [Header("Exclusion")]
    [Tooltip("No props are placed inside these colliders' bounds — e.g. keep the ground around the player spawn point clear.")]
    public Collider[] exclusionZones;

    [Tooltip("Extra margin, in meters, added around each exclusion zone's bounds.")]
    public float exclusionPadding = 1f;

    [Header("Output")]
    [Tooltip("Parent transform placed props are instantiated under. If left empty, one is created automatically as a child of this GameObject.")]
    public Transform container;

    [Tooltip("Name used for the auto-created container if Container is left empty.")]
    public string containerName = "Scatter_Output";

    // Draws the scatter area and exclusion zones as wireframes in the Scene view, so you can
    // see exactly what a Scatter pass will affect before actually running it.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 areaCenter = new Vector3(areaCenterXZ.x, transform.position.y, areaCenterXZ.y);
        Vector3 areaSize = new Vector3(areaSizeXZ.x, 0f, areaSizeXZ.y);
        Gizmos.DrawWireCube(areaCenter, areaSize);

        if (exclusionZones == null) return;

        Gizmos.color = Color.red;
        foreach (Collider zone in exclusionZones)
        {
            if (zone == null) continue;
            Bounds bounds = zone.bounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
