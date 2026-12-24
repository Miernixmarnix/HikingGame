using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Lets the trees, bushes and ferns sway. Their prefabs get a material that looks the same as the
// normal one but bends in the wind, so both scenes change at once. A scene also needs a Wind object,
// and its plants may not be static, because Unity then melts them together into one mesh that can no
// longer sway per tree. So run Setup Moving Trees once in each scene. Safe to run again.
//
// Colliders stay where they are; the lowest part of every trunk doesn't move.
public static class WindSetup
{
    private const string TreeMaterialPath = "Assets/Materials/M_TrailheadTrees.mat";
    private const string PlantMaterialPath = "Assets/Materials/M_TrailheadPlants.mat";

    private static readonly string[] Trees =
    {
        "SM_Birch_A", "SM_Fir_A", "SM_FirYoung_A", "SM_Oak_A", "SM_OakBig_A", "SM_OakBig_B", "SM_PineCones_A", "SM_Pine_A", "SM_Pine_B", "SM_Pine_C",
        "SM_Sapling_A", "SM_Spruce_A", "SM_TreeDead_A", "SM_TreeRound_A", "SM_TreeRound_B",
    };
    private static readonly string[] Plants = { "SM_Bush_A", "SM_Bush_B", "SM_Fern_A" };

    [MenuItem("Trailhead/Setup Moving Trees")]
    public static void Setup()
    {
        if (!CanRun()) return;
        Material trees = WindMaterial(TreeMaterialPath, false), plants = WindMaterial(PlantMaterialPath, true);
        foreach (string name in Trees) SetPrefabMaterial(name, trees);
        foreach (string name in Plants) SetPrefabMaterial(name, plants);

        int count = 0;
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (!Sways(renderer)) continue;
            count++;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
            if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
        }
        GrassSetup.AddWind();
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[Wind] {count} trees and plants sway in the wind here. Save the scene to keep it.");
    }

    [MenuItem("Trailhead/Stop Moving Trees")]
    public static void Stop()
    {
        if (!CanRun()) return;
        Material still = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        foreach (string name in Trees.Concat(Plants)) SetPrefabMaterial(name, still);
        Debug.Log("[Wind] The trees and plants stand still again, in both scenes.");
    }

    internal static bool Sways(Renderer renderer)
    {
        string path = AssetDatabase.GetAssetPath(renderer.sharedMaterial);
        return path == TreeMaterialPath || path == PlantMaterialPath;
    }

    internal static void UseTreeMaterial(string model) => SetPrefabMaterial(model, WindMaterial(TreeMaterialPath, false));

    internal static bool IsTree(string objectName) => Trees.Any(objectName.StartsWith);

    private static bool CanRun()
    {
        if (!EditorApplication.isPlaying) return true;
        Debug.LogError("[Wind] Stop Play mode first.");
        return false;
    }

    private static Material WindMaterial(string path, bool small)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath)) { shader = Shader.Find("Trailhead/Wind Lit") };
        material.SetFloat("_SmallPlant", small ? 1f : 0f);
        if (small) material.EnableKeyword("_SMALL_PLANT");
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void SetPrefabMaterial(string name, Material material)
    {
        string path = KitPrefabBuilder.GetPrefabPath(name);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null || prefab.GetComponentsInChildren<MeshRenderer>().All(r => r.sharedMaterial == material)) return;
        using PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(path);
        foreach (MeshRenderer renderer in scope.prefabContentsRoot.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
    }
}
