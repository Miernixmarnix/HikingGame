using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Looks after the Item Grip on every item prefab: how it is held, and the shape that keeps it out of the world.
// How to add a new item is in "Assets/Scripts/Items/How To Add An Item.md".
public static class ItemGripSetup
{
    private const string CheckPath = "Trailhead/Items/Check Items In Hand", GivePath = "Trailhead/Items/Give Items A Grip";
    private const float Reach = 0.75f; // from the eyes to the farthest place where an arm still gets

    [MenuItem(CheckPath)]
    public static void Check()
    {
        int wrong = 0;
        List<ThrowableItem> all = Items().ToList();
        foreach (ThrowableItem item in all)
        {
            string problem = !item.TryGetComponent(out ItemGrip grip) ? $"it has no Item Grip. Use {GivePath.Replace("/", " > ")}"
                : grip.Problem() ?? (Far(item, grip) > Reach ? $"the hand would be {Far(item, grip):0.00} m from the eyes, and an arm only reaches about {Reach} m. Bring 'Hold Position' closer" : null);
            if (problem == null) continue;
            wrong++;
            Debug.LogWarning($"[Items] {item.name}: {problem}.", item);
        }
        if (wrong == 0) Debug.Log($"[Items] All {all.Count} items can be held: {string.Join(", ", all.Select(i => i.name))}.");
    }

    private static float Far(ThrowableItem item, ItemGrip grip) => (item.holdPosition + Quaternion.Euler(item.holdAngles) * (grip.grip * grip.size)).magnitude;

    [MenuItem(GivePath)]
    public static void Give()
    {
        foreach (ThrowableItem item in Items().ToList())
        {
            if (item.TryGetComponent(out ItemGrip _)) continue;
            string path = AssetDatabase.GetAssetPath(item);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            root.AddComponent<ItemGrip>().Fit();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[Items] {item.name} has an Item Grip now, a first guess from its collider. Open the prefab to put the hand in the right place.", item);
        }
        Check();
    }

    private static IEnumerable<ThrowableItem> Items() => AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
        .Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id)))
        .Where(prefab => prefab != null && prefab.TryGetComponent(out ThrowableItem _)).Select(prefab => prefab.GetComponent<ThrowableItem>());
}
