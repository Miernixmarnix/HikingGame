using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Adds the far view (painted mountains, hills around the map, fog) to the scene. Safe to run again:
// it repairs missing parts, keeps the values set in the Inspector, and selects the object.
public static class DistantScenerySetup
{
    private const string SceneName = "DistantScenery";
    private const string SkyMaterialPath = "Assets/Materials/SkyMountains.mat";
    private const string HillMaterialPath = "Assets/Materials/M_DistantHills.mat";

    [MenuItem("Trailhead/Setup Distant Scenery")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Scenery] Stop Play mode first.");
            return;
        }

        Material sky = GetOrCreateMaterial(SkyMaterialPath, "Trailhead/Mountain Sky");
        Material hills = GetOrCreateMaterial(HillMaterialPath, "Universal Render Pipeline/Lit");
        if (sky == null || hills == null) return;

        DistantScenery scenery = Object.FindAnyObjectByType<DistantScenery>(FindObjectsInactive.Include);
        if (scenery == null)
        {
            GameObject created = new GameObject(SceneName);
            scenery = created.AddComponent<DistantScenery>();
            Undo.RegisterCreatedObjectUndo(created, "Setup Distant Scenery");
        }

        MeshRenderer renderer = scenery.GetComponent<MeshRenderer>();
        Undo.RecordObjects(new Object[] { scenery, renderer }, "Setup Distant Scenery");
        scenery.skyMaterial = sky;
        renderer.sharedMaterial = hills;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        CameraRenderDistance view = Object.FindAnyObjectByType<CameraRenderDistance>();
        if (view != null) Undo.RecordObjects(new Object[] { view, view.GetComponent<Camera>() }, "Setup Distant Scenery");
        scenery.Apply();

        EditorUtility.SetDirty(sky);
        AssetDatabase.SaveAssetIfDirty(sky);
        EditorSceneManager.MarkSceneDirty(scenery.gameObject.scene);
        Selection.activeGameObject = scenery.gameObject;
        Debug.Log("[Scenery] Ready. Its settings are in the Inspector.", scenery);
    }

    private static Material GetOrCreateMaterial(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[Scenery] Shader '{shaderName}' not found.");
            return null;
        }

        material = new Material(shader);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
