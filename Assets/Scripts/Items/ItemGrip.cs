using UnityEngine;

// How an item is held: where the hand closes around it, how the hand lies, and what shape it has, so it never goes through
// the world. Every item with a ThrowableItem needs one, on the same object. The rest works by itself: the arm of the player
// (PlayerBody), the shadow, and staying out of the ground, rocks and trees (HeldShape).
//
// Trailhead > Items > Check Items In Hand lists what is missing, and Give Items A Grip adds a first guess to work from.
// How to add a new item is in "How To Add An Item.md" next to this file.
// All places are as seen from the item itself, at the size it has when it lies on the ground.
[DisallowMultipleComponent]
[RequireComponent(typeof(ThrowableItem))]
public class ItemGrip : MonoBehaviour
{
    [Header("Hand")]
    [Tooltip("The middle of the place where the hand closes around it.")]
    public Vector3 grip;
    [Tooltip("The direction that goes through the fist, like the shaft of a stick.")]
    public Vector3 along = Vector3.up;
    [Tooltip("From the item to the palm of the hand. Zero = the hand is on the right of it.")]
    public Vector3 palm;
    [Tooltip("How thick it is there, from the middle to the outside.")]
    public float thickness = 0.04f;

    [Header("In view")]
    [Tooltip("How large it is in the hand. On the ground it is larger, so it can be seen in the grass; it grows while it flies.")]
    [Range(0.2f, 1f)] public float size = 0.45f;
    [Tooltip("How far the hand goes along when the player looks up, and when he looks down. 0 = stays, 1 = completely.")]
    public Vector2 handFollows = Vector2.one;
    [Tooltip("The same for how the item is turned. 0 = it stays upright, like a hiking stick.")]
    public Vector2 turnFollows = Vector2.one;

    [Header("Shape")]
    [Tooltip("It is kept out of the world as a rod with round ends, from here to there.")]
    public Vector3 from;
    public Vector3 to;
    public float radius = 0.04f;

    // What is wrong with it, or null.
    public string Problem()
    {
        if (along.sqrMagnitude < 0.01f) return "'Along' is zero: the hand doesn't know how to close around it";
        if (thickness <= 0f) return "'Thickness' is zero";
        if (radius <= 0f) return "it has no shape: 'Radius' is zero, so it goes through rocks";
        if (GetComponentInChildren<Collider>() == null) return "it has no Collider, so it falls through the ground";
        return null;
    }

    // A first guess, from the collider: held at the middle, with the hand around the longest side.
    public void Fit()
    {
        if (!TryGetBounds(out Bounds bounds)) return;
        Vector3 half = bounds.extents;
        int longest = half.x >= half.y && half.x >= half.z ? 0 : half.y >= half.z ? 1 : 2;
        float wide = 0f;
        for (int i = 0; i < 3; i++) if (i != longest) wide = Mathf.Max(wide, half[i]);
        along = Vector3.zero;
        along[longest] = 1f;
        grip = bounds.center;
        thickness = radius = wide;
        float ends = Mathf.Max(0f, half[longest] - wide);
        from = bounds.center - along * ends;
        to = bounds.center + along * ends;
    }

    private bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Collider part in GetComponentsInChildren<Collider>(true))
        {
            if (part.isTrigger) continue;
            Bounds own;
            if (part is BoxCollider box) own = new Bounds(box.center, box.size);
            else if (part is SphereCollider ball) own = new Bounds(ball.center, Vector3.one * (ball.radius * 2f));
            else if (part is CapsuleCollider rod)
            {
                Vector3 full = Vector3.one * (rod.radius * 2f);
                full[rod.direction] = Mathf.Max(rod.height, rod.radius * 2f);
                own = new Bounds(rod.center, full);
            }
            else if (part is MeshCollider mesh && mesh.sharedMesh != null) own = mesh.sharedMesh.bounds;
            else continue;
            Matrix4x4 toMe = transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = toMe.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (any) bounds.Encapsulate(corner);
                else bounds = new Bounds(corner, Vector3.zero);
                any = true;
            }
        }
        return any;
    }

    private void Reset() => Fit();

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.37f, 0.65f, 0.43f);
        Gizmos.DrawWireSphere(from, radius);
        Gizmos.DrawWireSphere(to, radius);
        Gizmos.DrawLine(from, to);
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(grip, thickness);
        Gizmos.DrawRay(grip - along.normalized * 0.15f, along.normalized * 0.3f);
        Gizmos.DrawRay(grip, palm.normalized * 0.15f);
    }
}
