using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Three very big oaks: two beside the main trail and one beside the back path, on the same places in
// the day and the night scene. Two of them have a hollow that looks at the path. The trees and plants
// that stood in their place are switched off, not deleted. Safe to run again: it replaces only the
// oaks. Afterwards run Grow Grass and Setup Insects.
public static class BigOakSetup
{
    internal const string GroupName = "BigOaks";
    private const string Plain = "SM_OakBig_A", Hollow = "SM_OakBig_B";

    // Where they stand (x, z). The hollow looks at the point of the path that the player passes a bit
    // before the tree, so it is seen on the way up.
    private static readonly (string model, Vector2 place, bool backPath, float turn)[] Oaks =
    {
        (Hollow, new Vector2(-39f, 70.8f), false, 0f),
        (Hollow, new Vector2(8f, 69.5f), false, 0f),
        (Plain, new Vector2(-49f, -23.5f), true, 0f),
    };
    private const int LookBack = 7; // points of the path, about 0.8 m apart

    private const float TrunkRoom = 2.6f, CrownRadius = 7.2f, CrownBottom = 4f; // meters

    [MenuItem("Trailhead/Setup Big Oaks")]
    public static void Setup()
    {
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        if (EditorApplication.isPlaying || trail == null || forest == null)
        {
            Debug.LogError("[Oaks] Stop Play mode first, and open a scene with the trail and the start forest.");
            return;
        }
        if (!PrepareModels()) return;

        Remove();
        BigOaks oaks = new GameObject(GroupName).AddComponent<BigOaks>();
        Undo.RegisterCreatedObjectUndo(oaks.gameObject, "Setup Big Oaks");
        Physics.SyncTransforms();
        foreach (var oak in Oaks)
        {
            if (!Physics.Raycast(new Vector3(oak.place.x, 400f, oak.place.y), Vector3.down, out RaycastHit ground, 800f, LayerMask.GetMask("Ground"))) continue;
            List<Vector3> path = oak.backPath ? forest.backPath : trail.route;
            int nearest = Enumerable.Range(0, path.Count).OrderBy(i => (Flat(path[i]) - oak.place).sqrMagnitude).First();
            Vector2 look = Flat(path[Mathf.Max(nearest - LookBack, 0)]) - oak.place;
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(oak.model)), oaks.transform);
            tree.transform.SetPositionAndRotation(ground.point - Vector3.up * 0.1f, Quaternion.LookRotation(new Vector3(look.x, 0f, look.y)) * Quaternion.Euler(0f, oak.turn, 0f));
            if (oak.model == Hollow) oaks.hollowOaks.Add(tree.transform);
        }
        Physics.SyncTransforms();
        MakeRoom();
        EditorSceneManager.MarkSceneDirty(oaks.gameObject.scene);
        Debug.Log($"[Oaks] {oaks.transform.childCount} big oaks. Switched off to make room: {oaks.hiddenProps.Count} ({string.Join(", ", oaks.hiddenProps.Select(p => $"{p.name} {p.transform.position:F1}"))}). Now run Trailhead > Grow Grass and Setup Insects, and save the scene.");
    }

    [MenuItem("Trailhead/Remove Big Oaks")]
    public static void Remove()
    {
        if (EditorApplication.isPlaying) return;
        foreach (BigOaks old in Object.FindObjectsByType<BigOaks>(FindObjectsInactive.Include))
        {
            ShowHidden(old);
            EditorSceneManager.MarkSceneDirty(old.gameObject.scene);
            Undo.DestroyObjectImmediate(old.gameObject);
        }
    }

    internal static bool IsHollow(string objectName) => objectName.StartsWith(Hollow);

    // Switches off what stands in or right against an oak. The scatterers and the start forest call this
    // too, because they put new trees everywhere.
    internal static void MakeRoom()
    {
        BigOaks oaks = Object.FindAnyObjectByType<BigOaks>();
        if (oaks == null) return;
        ShowHidden(oaks);
        Undo.RecordObject(oaks, "Setup Big Oaks");
        IEnumerable<Transform> props = Object.FindObjectsByType<NatureScatterer>().SelectMany(s => s.container != null ? new[] { s.transform, s.container } : new[] { s.transform })
            .Concat(Object.FindObjectsByType<StartForestOutput>().Select(f => f.transform)).SelectMany(group => group.GetComponentsInChildren<Transform>()).Distinct();
        foreach (Transform prop in props.ToList())
        {
            if (!prop.name.StartsWith("SM_") || prop.parent.name.StartsWith("SM_")) continue;
            Renderer renderer = prop.GetComponentInChildren<Renderer>();
            if (renderer == null || !oaks.transform.Cast<Transform>().Any(oak => InTheWay(renderer.bounds, prop.position, oak.position) || HidesHollow(renderer.bounds, oak))) continue;
            Undo.RecordObject(prop.gameObject, "Setup Big Oaks");
            prop.gameObject.SetActive(false);
            oaks.hiddenProps.Add(prop.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(oaks.gameObject.scene);
    }

    private static bool InTheWay(Bounds prop, Vector3 foot, Vector3 oak)
    {
        float distance = Vector2.Distance(Flat(foot), Flat(oak)), wide = Mathf.Min(prop.extents.x, prop.extents.z);
        if (distance < TrunkRoom + wide * 0.6f) return true;
        return prop.max.y > oak.y + CrownBottom && distance < CrownRadius + wide * 0.7f;
    }

    // Whether something stands between the path and the hollow.
    private static bool HidesHollow(Bounds prop, Transform oak)
    {
        if (!IsHollow(oak.name)) return false;
        prop.Expand(new Vector3(-0.4f, 0f, -0.4f));
        Vector3 hole = oak.TransformPoint(OakTrunk.Hole);
        return prop.IntersectRay(new Ray(hole, oak.forward + Vector3.down * 0.06f), out float distance) && distance < 11f;
    }

    private static void ShowHidden(BigOaks oaks)
    {
        Undo.RecordObject(oaks, "Setup Big Oaks");
        foreach (GameObject prop in oaks.hiddenProps.Where(p => p != null))
        {
            Undo.RecordObject(prop, "Setup Big Oaks");
            prop.SetActive(true);
        }
        oaks.hiddenProps.Clear();
    }

    // Prefabs that are solid, sway in the wind and shake under the knife, like the other trees.
    private static bool PrepareModels()
    {
        foreach (string name in new[] { Plain, Hollow })
        {
            if (!(AssetImporter.GetAtPath($"{KitPrefabBuilder.KitModelsFolder}/{name}.fbx") is ModelImporter importer))
            {
                Debug.LogError($"[Oaks] {name}.fbx is missing in {KitPrefabBuilder.KitModelsFolder}.");
                return false;
            }
            if (importer.materialImportMode == ModelImporterMaterialImportMode.None && importer.isReadable) continue;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(Hollow)) == null || AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(Plain)) == null)
        {
            KitPrefabBuilder.BuildPrefabs();
            KitPrefabBuilder.EnsureColliders();
        }
        WindSetup.UseTreeMaterial(Plain);
        WindSetup.UseTreeMaterial(Hollow);
        ItemActionSetup.SetupWood();
        return true;
    }

    private static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
}
