using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-time (but safe to re-run) world setup for the Trailhead scene. Replaces a long list of
// manual Inspector clicks with a single menu command. Every step is written so running it a
// second time changes nothing that's already correct — that's what "idempotent" means here:
// re-running should be a safe no-op wherever the world already matches what this script wants.
//
// Every step logs what it did, and a failure in one step is caught and logged as a warning
// rather than stopping the whole run — later steps still run even if an earlier one hit a
// snag.
public static class TrailheadWorldSetup
{
    // Where each terrain piece should sit, and what it should be named once it's in the scene.
    private static readonly (string name, Vector3 position)[] TerrainPlacements =
    {
        ("Plain_A", new Vector3(0f, -2f, -150f)),
        ("Mountain_B", new Vector3(150f, -1f, 60f)),
        ("Mountain_C", new Vector3(-120f, -1f, -60f)),
    };

    // Kit prefab names that need a walk-through-blocking collider added, since trunks are
    // the one prop type in the kit you actually want to bump into.
    private static readonly string[] PineNamesNeedingColliders = { "SM_Pine_B", "SM_Pine_C" };

    // Collected across the whole run so Step 9 can print one consolidated report at the end.
    private static readonly List<string> completedSteps = new List<string>();
    private static readonly List<string> warnings = new List<string>();

    [MenuItem("Trailhead/Setup World (run once)")]
    public static void RunSetup()
    {
        completedSteps.Clear();
        warnings.Clear();

        // Groups every Undo-recorded change made during this run into a single Ctrl+Z step,
        // instead of forcing you to undo dozens of tiny individual actions one at a time.
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Trailhead World Setup");
        int undoGroup = Undo.GetCurrentGroup();

        RunStep("Step 1 (Texture Import)", Step1_ImportTexture);
        RunStep("Step 2 (Model Import)", Step2_ImportModels);
        RunStep("Step 3 (Material)", Step3_CreateOrRepairMaterial);
        RunStep("Step 4 (Ground Layer)", Step4_EnsureGroundLayer);

        // Steps 5+ depend on the layer and material steps above having (hopefully) succeeded,
        // so their results are looked up once here and passed down instead of re-fetched
        // repeatedly inside every step.
        int groundLayer = LayerMask.NameToLayer("Ground");
        Material worldMaterial = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);

        RunStep("Step 5 (Terrain In Scene)", () => Step5_SetupTerrainInScene(worldMaterial, groundLayer));
        RunStep("Step 6 (Prefabs + Colliders)", Step6_BuildPrefabsAndColliders);
        RunStep("Step 7 (Scatterers)", () => Step7_CreateScatterers(groundLayer));
        RunStep("Step 8 (Player)", Step8_SetupPlayer);
        RunStep("Step 9 (Finalize)", Step9_Finalize);

        Undo.CollapseUndoOperations(undoGroup);

        PrintSummary();
    }

    // Runs one step, catching and logging any unexpected exception instead of letting it
    // abort every step after it.
    private static void RunStep(string label, Action step)
    {
        try
        {
            step();
        }
        catch (Exception e)
        {
            LogWarning($"{label} failed with an unexpected error and was skipped: {e.Message}");
        }
    }

    private static void LogStep(string message)
    {
        Debug.Log($"[Trailhead Setup] {message}");
        completedSteps.Add(message);
    }

    private static void LogWarning(string message)
    {
        Debug.LogWarning($"[Trailhead Setup] {message}");
        warnings.Add(message);
    }

    // ------------------------------------------------------------------
    // Step 1: Texture import settings for the palette atlas.
    // ------------------------------------------------------------------
    private static void Step1_ImportTexture()
    {
        const string path = "Assets/Textures/T_Palette.png";

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            LogWarning($"Step 1: texture not found at '{path}' — skipping texture import settings.");
            return;
        }

        bool changed = false;

        // Point filtering + uncompressed is essential here: this texture is a 16-swatch flat
        // color atlas, not a photo. Any bilinear filtering or DXT-style block compression
        // blends swatch edges together and shifts their colors.
        if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
        if (importer.maxTextureSize != 512) { importer.maxTextureSize = 512; changed = true; }
        if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; changed = true; }
        if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }

        TextureImporterPlatformSettings platformSettings = importer.GetDefaultPlatformTextureSettings();
        if (platformSettings.textureCompression != TextureImporterCompression.Uncompressed)
        {
            platformSettings.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(platformSettings);
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
            LogStep("Step 1: T_Palette.png import settings updated (Point filter, 512 max size, mipmaps on, sRGB on, uncompressed).");
        }
        else
        {
            LogStep("Step 1: T_Palette.png already correctly configured.");
        }
    }

    // ------------------------------------------------------------------
    // Step 2: Model import settings for every kit + terrain FBX.
    // ------------------------------------------------------------------
    private static void Step2_ImportModels()
    {
        string[] folders = { KitPrefabBuilder.KitModelsFolder, "Assets/Models/Terrain" };
        int totalCount = 0;
        int changedCount = 0;

        foreach (string folder in folders)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                LogWarning($"Step 2: folder not found at '{folder}' — skipping.");
                continue;
            }

            foreach (string fbxPath in FindFbxAssetPaths(folder))
            {
                totalCount++;
                try
                {
                    if (UpdateModelImportSettings(fbxPath))
                    {
                        changedCount++;
                    }
                }
                catch (Exception e)
                {
                    LogWarning($"Step 2: failed to update import settings for '{fbxPath}': {e.Message}");
                }
            }
        }

        LogStep($"Step 2: checked {totalCount} model(s), reimported {changedCount} with changed settings.");
    }

    // Returns true if the importer's settings actually needed changing (and were reimported).
    private static bool UpdateModelImportSettings(string fbxPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
        {
            LogWarning($"Step 2: couldn't get a ModelImporter for '{fbxPath}' — skipping.");
            return false;
        }

        bool changed = false;

        // None = don't auto-generate/import materials from the FBX at all; every model
        // shares the one hand-built M_TrailheadWorld material instead.
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            changed = true;
        }

        // Import (rather than Calculate) preserves the flat-shaded look the models were
        // authored with, instead of Unity smoothing normals across faces on import.
        if (importer.importNormals != ModelImporterNormals.Import)
        {
            importer.importNormals = ModelImporterNormals.Import;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }

        return changed;
    }

    // Finds every .fbx directly inside a Unity-relative folder path (e.g. "Assets/Models/Kit")
    // and returns their Unity asset paths (e.g. "Assets/Models/Kit/SM_Pine_A.fbx").
    private static List<string> FindFbxAssetPaths(string unityFolderPath)
    {
        List<string> results = new List<string>();

        string absoluteFolder = Path.GetFullPath(unityFolderPath);
        if (!Directory.Exists(absoluteFolder)) return results;

        foreach (string absolutePath in Directory.GetFiles(absoluteFolder, "*.fbx", SearchOption.TopDirectoryOnly))
        {
            string fileName = Path.GetFileName(absolutePath);
            results.Add($"{unityFolderPath}/{fileName}");
        }

        return results;
    }

    // ------------------------------------------------------------------
    // Step 3: Shared world material.
    // ------------------------------------------------------------------
    private static void Step3_CreateOrRepairMaterial()
    {
        const string texturePath = "Assets/Textures/T_Palette.png";
        string materialPath = KitPrefabBuilder.MaterialPath;

        Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (palette == null)
        {
            LogWarning($"Step 3: texture not found at '{texturePath}' — material will be created/left without a _BaseMap.");
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        bool isNew = material == null;

        if (isNew)
        {
            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLitShader == null)
            {
                LogWarning("Step 3: could not find the 'Universal Render Pipeline/Lit' shader (is URP installed and active?) — skipping material creation.");
                return;
            }

            material = new Material(urpLitShader);
            KitPrefabBuilder.EnsureFolderExists("Assets/Materials");
            AssetDatabase.CreateAsset(material, materialPath);
        }

        bool changed = isNew;

        if (palette != null && material.GetTexture("_BaseMap") != palette)
        {
            material.SetTexture("_BaseMap", palette);
            changed = true;
        }

        if (!Mathf.Approximately(material.GetFloat("_Smoothness"), 0.1f))
        {
            material.SetFloat("_Smoothness", 0.1f);
            changed = true;
        }

        if (!material.enableInstancing)
        {
            material.enableInstancing = true;
            changed = true;
        }

        if (changed)
        {
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }

        LogStep($"Step 3: material '{materialPath}' {(isNew ? "created" : "verified")}.");
    }

    // ------------------------------------------------------------------
    // Step 4: "Ground" physics layer.
    // ------------------------------------------------------------------
    private static void Step4_EnsureGroundLayer()
    {
        const string layerName = "Ground";

        if (LayerMask.NameToLayer(layerName) != -1)
        {
            LogStep($"Step 4: layer '{layerName}' already exists.");
            return;
        }

        // TagManager.asset holds exactly one asset object at index 0 — this is the standard
        // Editor-API way to edit Tags & Layers without touching the YAML file as text.
        UnityEngine.Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagManagerAssets == null || tagManagerAssets.Length == 0)
        {
            LogWarning("Step 4: could not load ProjectSettings/TagManager.asset — skipping layer creation.");
            return;
        }

        SerializedObject tagManager = new SerializedObject(tagManagerAssets[0]);
        SerializedProperty layersProperty = tagManager.FindProperty("layers");

        if (layersProperty == null)
        {
            LogWarning("Step 4: couldn't find the 'layers' property on TagManager — skipping.");
            return;
        }

        // Layers 0-7 are Unity's built-in layers (Default, TransparentFX, etc.) and can't be
        // renamed. User-assignable layer slots start at index 8.
        bool placed = false;
        for (int i = 8; i < layersProperty.arraySize; i++)
        {
            SerializedProperty layerSlot = layersProperty.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(layerSlot.stringValue))
            {
                layerSlot.stringValue = layerName;
                placed = true;
                break;
            }
        }

        if (!placed)
        {
            LogWarning("Step 4: no empty user layer slots available — could not create the 'Ground' layer.");
            return;
        }

        tagManager.ApplyModifiedProperties();
        LogStep($"Step 4: created layer '{layerName}'.");
    }

    // ------------------------------------------------------------------
    // Step 5: Terrain pieces in the scene.
    // ------------------------------------------------------------------
    private static void Step5_SetupTerrainInScene(Material worldMaterial, int groundLayer)
    {
        foreach ((string name, Vector3 position) in TerrainPlacements)
        {
            try
            {
                SetupOneTerrainPiece(name, position, worldMaterial, groundLayer);
            }
            catch (Exception e)
            {
                LogWarning($"Step 5: failed to set up '{name}': {e.Message}");
            }
        }

        try
        {
            SetupExistingMountain(worldMaterial, groundLayer);
        }
        catch (Exception e)
        {
            LogWarning($"Step 5: failed to set up the existing 'Mountain' object: {e.Message}");
        }
    }

    private static void SetupOneTerrainPiece(string name, Vector3 position, Material worldMaterial, int groundLayer)
    {
        if (GameObject.Find(name) != null)
        {
            LogStep($"Step 5: '{name}' already in the scene — leaving it as-is.");
            return;
        }

        string modelPath = $"Assets/Models/Terrain/{name}.fbx";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            LogWarning($"Step 5: model not found at '{modelPath}' — skipping '{name}'.");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(instance, $"Create {name}");
        instance.name = name;
        instance.transform.position = position;

        ApplyMaterialLayerAndCollider(instance, worldMaterial, groundLayer);

        LogStep($"Step 5: created '{name}' at {position}.");
    }

    private static void SetupExistingMountain(Material worldMaterial, int groundLayer)
    {
        GameObject mountain = GameObject.Find("Mountain");
        if (mountain == null)
        {
            LogWarning("Step 5: no 'Mountain' object found in the scene — skipping.");
            return;
        }

        ApplyMaterialLayerAndCollider(mountain, worldMaterial, groundLayer);
        LogStep("Step 5: 'Mountain' verified (material, layer, collider).");
    }

    // Assigns the world material to every MeshRenderer in the hierarchy, sets every
    // GameObject in the hierarchy to groundLayer, and adds a MeshCollider wherever there's a
    // mesh but no collider yet. Checking every child (not just the root) matters because FBX
    // imports sometimes put the actual mesh on a child object rather than directly on the root.
    private static void ApplyMaterialLayerAndCollider(GameObject root, Material worldMaterial, int groundLayer)
    {
        if (worldMaterial != null)
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                Undo.RecordObject(renderer, "Assign Material");
                renderer.sharedMaterial = worldMaterial;
            }
        }
        else
        {
            LogWarning($"Step 5: no world material available — '{root.name}' left with its imported material.");
        }

        if (groundLayer >= 0)
        {
            // The layer has to be set on whichever GameObject ends up holding the collider
            // (for the physics LayerMask to work), so every object in the hierarchy gets it —
            // not just the root — since we don't know in advance where the mesh (and
            // therefore the collider we're about to add) actually lives.
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                Undo.RecordObject(t.gameObject, "Set Layer");
                t.gameObject.layer = groundLayer;
            }
        }
        else
        {
            LogWarning($"Step 5: 'Ground' layer not available — '{root.name}' left on its current layer.");
        }

        foreach (MeshFilter meshFilter in root.GetComponentsInChildren<MeshFilter>())
        {
            GameObject meshGO = meshFilter.gameObject;
            if (meshGO.GetComponent<MeshCollider>() == null)
            {
                Undo.AddComponent<MeshCollider>(meshGO);
            }
        }
    }

    // ------------------------------------------------------------------
    // Step 6: Kit prefabs + trunk colliders on the two pine trees.
    // ------------------------------------------------------------------
    private static void Step6_BuildPrefabsAndColliders()
    {
        KitPrefabBuilder.BuildPrefabs();
        LogStep("Step 6: kit prefabs built (see KitPrefabBuilder log above for details).");

        foreach (string pineName in PineNamesNeedingColliders)
        {
            try
            {
                AddCapsuleColliderIfMissing(pineName);
            }
            catch (Exception e)
            {
                LogWarning($"Step 6: failed to add a collider to '{pineName}': {e.Message}");
            }
        }
    }

    private static void AddCapsuleColliderIfMissing(string prefabName)
    {
        string prefabPath = KitPrefabBuilder.GetPrefabPath(prefabName);
        GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefabAsset == null)
        {
            LogWarning($"Step 6: prefab '{prefabPath}' not found — skipping collider setup for '{prefabName}'.");
            return;
        }

        if (prefabAsset.GetComponentInChildren<Collider>() != null)
        {
            LogStep($"Step 6: '{prefabName}' already has a collider — left alone.");
            return;
        }

        // EditPrefabContentsScope loads the prefab asset into a temporary scene, lets us edit
        // it like any other GameObject, then automatically saves and unloads it when the
        // 'using' block ends — the correct way to add components directly to a prefab ASSET
        // (as opposed to one instance of it in a scene).
        using (PrefabUtility.EditPrefabContentsScope editScope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
        {
            GameObject prefabRoot = editScope.prefabContentsRoot;
            Bounds localBounds = CalculateLocalMeshBounds(prefabRoot);

            CapsuleCollider capsule = prefabRoot.AddComponent<CapsuleCollider>();
            capsule.radius = 0.4f;
            capsule.height = localBounds.size.y;
            capsule.center = localBounds.center;
        }

        LogStep($"Step 6: added a CapsuleCollider to '{prefabName}'.");
    }

    // Computes the combined bounds of every MeshRenderer under 'root', converted into a
    // space local to 'root' (renderer.bounds is always world-space, which isn't directly
    // usable as a collider's local center/size).
    private static Bounds CalculateLocalMeshBounds(GameObject root)
    {
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(Vector3.zero, Vector3.one);
        }

        Bounds worldBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            worldBounds.Encapsulate(renderers[i].bounds);
        }

        Vector3 localCenter = root.transform.InverseTransformPoint(worldBounds.center);
        return new Bounds(localCenter, worldBounds.size);
    }

    // ------------------------------------------------------------------
    // Step 7: Scatterer GameObjects (configured, but not run — you press Scatter yourself).
    // ------------------------------------------------------------------
    private static void Step7_CreateScatterers(int groundLayer)
    {
        LayerMask groundLayerMask;
        if (groundLayer >= 0)
        {
            groundLayerMask = 1 << groundLayer;
        }
        else
        {
            groundLayerMask = ~0;
            LogWarning("Step 7: 'Ground' layer not available — scatterers will default to 'Everything' as their ground mask. Fix the layer, then reassign it on the scatterers by hand.");
        }

        CreateScattererIfMissing(
            "Scatter_Trees",
            new[] { "SM_Pine_A", "SM_Pine_B", "SM_Pine_C", "SM_Sapling_A", "SM_TreeRound_A", "SM_TreeRound_B", "SM_TreeDead_A" },
            new[] { 3f, 3f, 2f, 2f, 1.5f, 1f, 0.4f },
            targetCount: 400,
            minSpacing: 5f,
            maxSlopeDegrees: 30f,
            alignToGroundNormal: false,
            alignBlend: 1f,
            groundLayerMask: groundLayerMask,
            maxHeight: 22f);

        CreateScattererIfMissing(
            "Scatter_Rocks",
            new[] { "SM_Boulder_A", "SM_Boulder_B", "SM_Boulder_C", "SM_Rock_A", "SM_Rock_B", "SM_Log_A", "SM_Log_B", "SM_Stump_A" },
            new[] { 1f, 0.6f, 1f, 2.5f, 2.5f, 0.5f, 0.5f, 0.7f },
            targetCount: 250,
            minSpacing: 3f,
            maxSlopeDegrees: 45f,
            alignToGroundNormal: true,
            alignBlend: 0.7f,
            groundLayerMask: groundLayerMask);
    }

    // maxHeight is optional: when omitted, the scatterer keeps NatureScatterer's own default
    // (1000) rather than this script inventing a number the spec never asked for.
    private static void CreateScattererIfMissing(
        string name,
        string[] prefabNames,
        float[] weights,
        int targetCount,
        float minSpacing,
        float maxSlopeDegrees,
        bool alignToGroundNormal,
        float alignBlend,
        LayerMask groundLayerMask,
        float? maxHeight = null)
    {
        if (GameObject.Find(name) != null)
        {
            LogStep($"Step 7: '{name}' already exists — leaving its current settings alone.");
            return;
        }

        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, $"Create {name}");

        NatureScatterer scatterer = go.AddComponent<NatureScatterer>();

        GameObject[] prefabs = new GameObject[prefabNames.Length];
        for (int i = 0; i < prefabNames.Length; i++)
        {
            string prefabPath = KitPrefabBuilder.GetPrefabPath(prefabNames[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                LogWarning($"Step 7: prefab '{prefabPath}' not found for '{name}' — that slot will be left empty; assign it by hand once the prefab exists.");
            }
            prefabs[i] = prefab;
        }

        scatterer.prefabs = prefabs;
        scatterer.weights = weights;
        scatterer.targetCount = targetCount;
        scatterer.minSpacing = minSpacing;
        scatterer.maxSlopeDegrees = maxSlopeDegrees;
        scatterer.alignToGroundNormal = alignToGroundNormal;
        scatterer.alignBlend = alignBlend;
        scatterer.groundMask = groundLayerMask;

        if (maxHeight.HasValue)
        {
            scatterer.maxHeight = maxHeight.Value;
        }

        LogStep($"Step 7: created '{name}' scatterer ({prefabNames.Length} prefab slots, target {targetCount}). Press its Scatter button yourself when ready.");
    }

    // ------------------------------------------------------------------
    // Step 8: Player.
    // ------------------------------------------------------------------
    private static void Step8_SetupPlayer()
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            LogWarning("Step 8: no 'Player' object found in the scene — skipping.");
            return;
        }

        if (player.GetComponent<PlayerPositionBroadcaster>() != null)
        {
            LogStep("Step 8: 'Player' already has a PlayerPositionBroadcaster.");
            return;
        }

        Undo.AddComponent<PlayerPositionBroadcaster>(player);
        LogStep("Step 8: added PlayerPositionBroadcaster to 'Player'.");
    }

    // ------------------------------------------------------------------
    // Step 9: Mark the scene dirty so Unity knows to prompt a save.
    // ------------------------------------------------------------------
    private static void Step9_Finalize()
    {
        UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        LogStep("Step 9: scene marked dirty.");
    }

    private static void PrintSummary()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== Trailhead World Setup — Summary =====");

        if (completedSteps.Count > 0)
        {
            sb.AppendLine("Completed:");
            foreach (string line in completedSteps)
            {
                sb.AppendLine("  - " + line);
            }
        }

        if (warnings.Count > 0)
        {
            sb.AppendLine("Warnings (please review):");
            foreach (string line in warnings)
            {
                sb.AppendLine("  - " + line);
            }
        }
        else
        {
            sb.AppendLine("No warnings.");
        }

        Debug.Log(sb.ToString());
    }
}
