using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts squirrels in the hollow oaks of the open scene. Safe to run again: it keeps your settings. Only
// for the day scene; the night of the story stays quiet.
public static class SquirrelSetup
{
    private const string ModelPath = "Assets/Models/Animals/SM_Squirrel_A.fbx", Folder = "Assets/Prefabs/Animals", PrefabPath = Folder + "/Squirrel.prefab";

    [MenuItem("Trailhead/Setup Squirrels")]
    public static void Setup()
    {
        BigOaks oaks = Object.FindAnyObjectByType<BigOaks>();
        if (EditorApplication.isPlaying || oaks == null || oaks.hollowOaks.Count == 0 || Object.FindAnyObjectByType<NightMood>() != null)
        {
            Debug.LogError("[Squirrels] Stop Play mode first, and open the day scene with the big oaks (Trailhead > Setup Big Oaks). The night scene has no squirrels.");
            return;
        }
        Squirrel prefab = MakePrefab();
        if (prefab == null) return;
        Squirrels squirrels = Object.FindAnyObjectByType<Squirrels>(FindObjectsInactive.Include);
        if (squirrels == null)
        {
            squirrels = new GameObject("Squirrels").AddComponent<Squirrels>();
            Undo.RegisterCreatedObjectUndo(squirrels.gameObject, "Setup Squirrels");
        }
        Undo.RecordObject(squirrels, "Setup Squirrels");
        squirrels.prefab = prefab;
        EditorUtility.SetDirty(squirrels);
        EditorSceneManager.MarkSceneDirty(squirrels.gameObject.scene);
        Debug.Log($"[Squirrels] {squirrels.perOak} squirrels in each of {oaks.hollowOaks.Count} oaks. Save the scene to keep them.");
    }

    [MenuItem("Trailhead/Remove Squirrels")]
    public static void Remove()
    {
        Squirrels squirrels = Object.FindAnyObjectByType<Squirrels>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || squirrels == null) return;
        EditorSceneManager.MarkSceneDirty(squirrels.gameObject.scene);
        Undo.DestroyObjectImmediate(squirrels.gameObject);
    }

    // The model comes in loose parts. Here the head and front legs are hung on the body, so they turn
    // along with it, and the tip on the tail.
    private static Squirrel MakePrefab()
    {
        if (!(AssetImporter.GetAtPath(ModelPath) is ModelImporter importer))
        {
            Debug.LogError($"[Squirrels] {ModelPath} is missing.");
            return null;
        }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }

        GameObject root = new GameObject("Squirrel");
        GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), root.transform);
        model.name = "Model";
        Transform Part(string name) => model.GetComponentsInChildren<Transform>().First(t => t.name == name);
        Squirrel squirrel = root.AddComponent<Squirrel>();
        squirrel.visual = model.transform;
        (squirrel.body, squirrel.head, squirrel.tail, squirrel.tailTip) = (Part("Body"), Part("Head"), Part("Tail"), Part("TailTip"));
        (squirrel.frontLeft, squirrel.frontRight, squirrel.backLeft, squirrel.backRight) = (Part("FrontL"), Part("FrontR"), Part("BackL"), Part("BackR"));
        foreach (Transform part in new[] { squirrel.head, squirrel.frontLeft, squirrel.frontRight }) part.SetParent(squirrel.body, true);
        squirrel.tailTip.SetParent(squirrel.tail, true);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;

        KitPrefabBuilder.EnsureFolderExists(Folder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<Squirrel>();
    }
}
