using System.Collections.Generic;
using UnityEngine;

// On a pine cone that hangs in a tree. It stays there until the player picks it, or until a hit on the
// tree shakes it loose. Trailhead > Setup Pine Cone Trees places them.
[RequireComponent(typeof(ThrowableItem))]
public class HangingCone : MonoBehaviour
{
    public Choppable tree;

    private const float LooseChance = 0.35f; // per hit, for one cone of the tree

    private static readonly List<HangingCone> all = new List<HangingCone>();

    private ThrowableItem item;
    private Vector3 home;

    private void Awake()
    {
        item = GetComponent<ThrowableItem>();
        home = transform.position;
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    // Along with the wood of the tree while it shakes.
    private void LateUpdate()
    {
        if (item.IsFixed) transform.position = home + WoodShake.OffsetAt(home);
    }

    public static void OnHit(Choppable tree)
    {
        if (Random.value > LooseChance) return;
        List<HangingCone> cones = all.FindAll(c => c.tree == tree && c.item.IsFixed);
        if (cones.Count > 0) cones[Random.Range(0, cones.Count)].item.Loosen();
    }
}
