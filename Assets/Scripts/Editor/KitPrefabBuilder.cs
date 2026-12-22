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

    [MenuItem("Trailhead/Build Nature Prefabs")]
    public static void BuildPrefabsMenuItem()
    {
        BuildPrefabs();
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
