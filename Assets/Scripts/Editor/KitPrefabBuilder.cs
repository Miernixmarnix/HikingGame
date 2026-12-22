using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds a prefab for every FBX model in Assets/Models/Kit, with the shared world material
// assigned to every MeshRenderer. Safe to run repeatedly — existing prefabs are always left
// alone, so any colliders or other changes you've made to them by hand are never lost.
//
// Also used by TrailheadWorldSetup (via BuildPrefabs()/GetPrefabPath()), so both scripts
// agree on exactly the same prefab folder and naming convention.
public static class KitPrefabBuilder
{
    public const string KitModelsFolder = "Assets/Models/Kit";
    public const string PrefabFolder = "Assets/Prefabs/Nature";
    public const string MaterialPath = "Assets/Materials/M_TrailheadWorld.mat";

    // How the player bumps into a kit model.
    private enum ColliderShape
    {
        Trunk, // upright capsule around the trunk only, so you can walk under the branches
        Solid  // simplified (convex) version of the whole mesh, for rocks, logs and stumps
    }

    // Every kit model and the collider it should have. Trunk radius is in meters at scale 1.
    // Surface is what FootstepSystem plays when the player stands on it; null = leave unset.
    private static readonly (string name, ColliderShape shape, float trunkRadius, SurfaceType.Surface? surface)[] KitColliders =
    {
        ("SM_Pine_A", ColliderShape.Trunk, 0.3f, null),
        ("SM_Pine_B", ColliderShape.Trunk, 0.4f, null),
        ("SM_Pine_C", ColliderShape.Trunk, 0.4f, null),
        ("SM_TreeRound_A", ColliderShape.Trunk, 0.3f, null),
        ("SM_TreeRound_B", ColliderShape.Trunk, 0.4f, null),
        ("SM_TreeDead_A", ColliderShape.Trunk, 0.3f, null),
        ("SM_Sapling_A", ColliderShape.Trunk, 0.15f, null),
        ("SM_Boulder_A", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Boulder_B", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Boulder_C", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Rock_A", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Rock_B", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Cairn_A", ColliderShape.Solid, 0f, SurfaceType.Surface.Rock),
        ("SM_Log_A", ColliderShape.Solid, 0f, SurfaceType.Surface.Soil),
        ("SM_Log_B", ColliderShape.Solid, 0f, SurfaceType.Surface.Soil),
        ("SM_Stump_A", ColliderShape.Solid, 0f, SurfaceType.Surface.Soil),
    };

    [MenuItem("Trailhead/Build Nature Prefabs")]
    public static void BuildPrefabsMenuItem()
    {
        BuildPrefabs();
        EnsureColliders();
    }

    // Makes every kit prefab solid. Placed copies in the scene are linked to these prefabs, so
    // they all update at once. A prefab that already has any collider is left alone, so
    // hand-tuned colliders are never overwritten. Returns the names that were changed.
    [MenuItem("Trailhead/Add Nature Colliders")]
    public static List<string> EnsureColliders()
    {
        List<string> changed = new List<string>();

        foreach (var entry in KitColliders)
        {
            string prefabPath = GetPrefabPath(entry.name);
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null)
            {
                Debug.LogWarning($"KitPrefabBuilder: prefab not found at '{prefabPath}' — no collider added.");
                continue;
            }

            if (asset.GetComponentInChildren<Collider>() != null) continue;

            // EditPrefabContentsScope opens the prefab ASSET for editing and saves it when the
            // 'using' block ends.
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                GameObject root = scope.prefabContentsRoot;
                MeshFilter meshFilter = root.GetComponentInChildren<MeshFilter>();
                if (meshFilter == null || meshFilter.sharedMesh == null)
                {
                    Debug.LogWarning($"KitPrefabBuilder: '{entry.name}' has no mesh — no collider added.");
                    continue;
                }

                GameObject target = meshFilter.gameObject;
                if (entry.shape == ColliderShape.Trunk)
                {
                    Bounds bounds = meshFilter.sharedMesh.bounds;
                    CapsuleCollider capsule = target.AddComponent<CapsuleCollider>();
                    capsule.radius = entry.trunkRadius;
                    capsule.height = bounds.size.y;
                    // X/Z stay at 0 because the trunk grows from the model's origin, while the
                    // bounds center can be shifted sideways by a lopsided canopy.
                    capsule.center = new Vector3(0f, bounds.center.y, 0f);
                }
                else
                {
                    MeshCollider meshCollider = target.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = meshFilter.sharedMesh;
                    meshCollider.convex = true;
                }

                if (entry.surface.HasValue && target.GetComponent<SurfaceType>() == null)
                {
                    target.AddComponent<SurfaceType>().surface = entry.surface.Value;
                }
            }

            changed.Add(entry.name);
        }

        Debug.Log($"KitPrefabBuilder: added colliders to {changed.Count} prefab(s){(changed.Count > 0 ? ": " + string.Join(", ", changed) : " (all were already solid)")}.");
        return changed;
    }

    // Returns the asset path a kit model's prefab should live at, whether or not it exists
    // yet. Centralizing this in one place means TrailheadWorldSetup never has to guess or
    // duplicate the naming convention.
    public static string GetPrefabPath(string modelName)
    {
        return $"{PrefabFolder}/{modelName}.prefab";
    }

    // Creates a prefab for every .fbx in Assets/Models/Kit that doesn't already have one.
    // Returns the asset path of every kit prefab that exists afterward (newly built AND
    // pre-existing), so callers can look up specific prefabs without re-deriving paths.
    public static List<string> BuildPrefabs()
    {
        List<string> allPrefabPaths = new List<string>();
        List<string> created = new List<string>();
        List<string> skipped = new List<string>();

        if (!AssetDatabase.IsValidFolder(KitModelsFolder))
        {
            Debug.LogWarning($"KitPrefabBuilder: model folder not found at '{KitModelsFolder}' — nothing to build.");
            return allPrefabPaths;
        }

        EnsureFolderExists(PrefabFolder);

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            Debug.LogWarning($"KitPrefabBuilder: material not found at '{MaterialPath}' — prefabs will keep whatever material each FBX imported with.");
        }

        string absoluteKitFolder = Path.GetFullPath(KitModelsFolder);
        string[] fbxFiles = Directory.Exists(absoluteKitFolder)
            ? Directory.GetFiles(absoluteKitFolder, "*.fbx", SearchOption.TopDirectoryOnly)
            : new string[0];

        foreach (string absolutePath in fbxFiles)
        {
            string modelName = Path.GetFileNameWithoutExtension(absolutePath);
            string modelPath = $"{KitModelsFolder}/{modelName}.fbx";
            string prefabPath = GetPrefabPath(modelName);

            allPrefabPaths.Add(prefabPath);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
            {
                skipped.Add(modelName);
                continue;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogWarning($"KitPrefabBuilder: couldn't load model at '{modelPath}' — skipping.");
                continue;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = modelName;

            if (material != null)
            {
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterial = material;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);

            created.Add(modelName);
        }

        if (skipped.Count > 0)
        {
            Debug.Log($"KitPrefabBuilder: skipped {skipped.Count} existing prefab(s): {string.Join(", ", skipped)}");
        }

        string createdSummary = created.Count > 0 ? ": " + string.Join(", ", created) : "";
        Debug.Log($"KitPrefabBuilder: created {created.Count} new prefab(s){createdSummary}. {allPrefabPaths.Count} kit prefab(s) available in total.");

        return allPrefabPaths;
    }

    // Creates a folder (and any missing parent folders along the way) if it doesn't exist yet.
    public static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0]; // "Assets"

        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
