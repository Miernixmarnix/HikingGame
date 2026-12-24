using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Adds the backpack, the inventory screen with its hotbar, the walking stick, the big pine cone, the
// lighter, the pocket knife and a few pine cone trees around the start. Safe to run again: whatever
// already exists stays exactly where and how it is, so things moved by hand are kept. Delete an
// object first to have it placed again.
//
// It also removes the three pink test boxes that used to be there.
//
// Run it in the day scene and in the night scene. Every item has the same save id in both, so what
// the player carries comes along, and what they left behind lies at its usual place again.
//
// The pine cone trees have their own tool, ConeTreeSetup, which this runs when there are none yet.
// They don't stand under a scatterer, so Scatter, Build Trail and Fix Clipping Props never move them.
public static class GearSetup
{
    internal const string ModelFolder = "Assets/Models/Gear";
    private const string PrefabFolder = "Assets/Prefabs/Gear";
    internal const string IconFolder = "Assets/Textures/Icons";
    private const string LighterMaterialPath = "Assets/Materials/M_Lighter.mat";
    private const string ImpactFolder = "Assets/Audio/Footsteps/Later/Jump/Dirt";


    // Where things go, seen from the player's starting spot: x = to the right, y = ahead.
    private static readonly Vector2 BackpackSpot = new Vector2(0.4f, 12.8f);
    private static readonly Vector2 StickSpot = new Vector2(-1.3f, 13.4f);
    private static readonly Vector2 ConeSpot = new Vector2(2.5f, 13.6f);

    private static readonly Color SlotColor = new Color32(118, 82, 63, 255);
    private static readonly Color SelectedSlotColor = new Color32(74, 48, 40, 255);
    private static readonly Vector2 MessagePosition = new Vector2(26f, 122f); // above the stamina bar and the hotbar

    // The knife lies on a log in front of the player, just left of the way to the trail. The lighter is only in the night scene, a
    // short walk away, where its glow shows through the fog.
    private const string KnifeLogName = "KnifeLog";
    private static readonly Vector2 KnifeLogSpot = new Vector2(-1.5f, 3.3f);
    private static readonly Vector2 LighterSpot = new Vector2(4.5f, 11.5f);
    private static readonly Vector2 OldLighterSpot = new Vector2(1.52f, -10.8f); // in world space (x, z)
    private const string KnifeMaterialPath = "Assets/Materials/M_PocketKnife.mat";

    [MenuItem("Trailhead/Setup Backpack And Items")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Gear] Stop Play mode first.");
            return;
        }

        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
        PlayerInteraction interaction = player != null ? player.GetComponentInChildren<PlayerInteraction>() : null;
        CameraController camera = player != null ? player.GetComponentInChildren<CameraController>() : null;
        if (inventory == null || interaction == null || camera == null || LayerMask.GetMask("Ground") == 0)
        {
            Debug.LogError("[Gear] Needs the 'Ground' layer and a player with an Inventory, a CameraController and a PlayerInteraction.");
            return;
        }

        ItemHolder holder = interaction.GetComponent<ItemHolder>();
        if (holder == null) holder = Undo.AddComponent<ItemHolder>(interaction.gameObject);
        Undo.RecordObject(holder, "Setup Gear");
        holder.player = player;
        holder.inventory = inventory;
        Undo.RecordObject(interaction, "Setup Gear");
        interaction.itemHolder = holder;

        InventoryUI screen = Object.FindAnyObjectByType<InventoryUI>();
        if (screen == null) screen = BuildScreen();
        Undo.RecordObject(screen, "Setup Gear");
        if (screen.slots == null || screen.slots.Length != Inventory.SlotCount || screen.slots[0].count == null) BuildParts(screen);
        screen.inventory = inventory;
        screen.player = player;
        screen.cameraController = camera;
        InteractionUI prompts = screen.GetComponent<InteractionUI>();
        Undo.RecordObject(prompts, "Setup Gear");
        prompts.interaction = interaction;
        prompts.holder = holder;

        RemoveTestBoxes();
        PlaceEverything(player.transform);

        SaveSystem save = Object.FindAnyObjectByType<SaveSystem>();
        if (save != null)
        {
            Undo.RecordObject(save, "Setup Gear");
            save.itemPrefabs = SaveIds.Keys.Select(LoadPrefab).Select(p => p.GetComponent<ThrowableItem>()).Where(i => i != null).ToArray();
        }

        PickupSaveIds.AssignIds(player.gameObject.scene);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[Gear] Backpack, inventory and items are ready. Save the scene to keep them.");
    }

    // The same in every scene and never to be changed, because saves refer to them.
    private static readonly Dictionary<string, string> SaveIds = new Dictionary<string, string>
    {
        ["Backpack_A"] = "c5ea04a68eb8f4d4ca9350c90cd78ae6", ["WalkingStick_A"] = "905780b019496ae46a57678c2972a0bd",
        ["PineCone_Big"] = "7a2224c1780e7044f8ee93f1d99379f9", ["Lighter_A"] = "d1144d362ae19ce48812e8183aec4c37",
        ["PocketKnife_A"] = "dc167693793fa224f815421c054e32bb",
    };

    private static GameObject LoadPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{name}.prefab");

    private static void GiveSaveId(string name)
    {
        GameObject prefab = LoadPrefab(name);
        ThrowableItem item = prefab.GetComponent<ThrowableItem>();
        Pickup pickup = prefab.GetComponent<Pickup>();
        if ((item != null ? item.saveId : pickup.saveId) == SaveIds[name]) return;
        ChangePrefab(name, root =>
        {
            if (item != null) root.GetComponent<ThrowableItem>().saveId = SaveIds[name];
            else root.GetComponent<Pickup>().saveId = SaveIds[name];
        });
    }

    // ------------------------------------------------------------------
    // Prefabs. Made once from the models and never overwritten.
    // ------------------------------------------------------------------
    private static GameObject BackpackPrefab() => GetOrCreatePrefab("Backpack_A", "SM_Backpack_A", root =>
    {
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.39f, 0f);
        box.size = new Vector3(0.6f, 0.78f, 0.45f);
        root.AddComponent<BackpackPickup>().itemName = "Backpack";
    });

    private static GameObject StickPrefab() => GetOrCreatePrefab("WalkingStick_A", "SM_WalkingStick_A", root =>
    {
        root.AddComponent<BoxCollider>();
        ThrowableItem item = AddThrowable(root, 0.7f, 0.4f);
        item.itemName = "walking stick";
        item.holdPosition = new Vector3(0.7f, -0.5f, 1.3f);
        item.pointDistance = 1.1f;
        item.holdAngles = new Vector3(14f, 0f, 6f);
        item.throwSpeed = new Vector2(6f, 20f);
        item.startsStuck = true;
        SetStickPhysics(root);
    });

    private static GameObject ConePrefab() => GetOrCreatePrefab("PineCone_Big", "SM_PineCone_Big", root =>
    {
        MeshCollider hull = root.AddComponent<MeshCollider>();
        hull.sharedMesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
        hull.convex = true;

        ThrowableItem item = AddThrowable(root, 0.6f, 0.15f);
        item.itemName = "giant pine cone";
        item.holdPosition = new Vector3(0.55f, -0.5f, 1.15f);
        item.holdAngles = new Vector3(-20f, 0f, -15f);
        item.throwSpeed = new Vector2(5f, 17f);
        SetConePhysics(root);
    });

    // ------------------------------------------------------------------
    // How the stick and the pine cone land
    // ------------------------------------------------------------------

    // Setup Backpack And Items leaves existing prefabs alone, so this is separate.
    [MenuItem("Trailhead/Reset Stick And Pine Cone Physics")]
    public static void ResetPhysics()
    {
        ChangePrefab("WalkingStick_A", SetStickPhysics);
        ChangePrefab("PineCone_Big", SetConePhysics);
        Debug.Log("[Gear] The stick and the pine cone land the way they were tuned again.");
    }

    // A box instead of a capsule: a real stick is never perfectly round, so it doesn't roll forever.
    private static void SetStickPhysics(GameObject root)
    {
        CapsuleCollider old = root.GetComponent<CapsuleCollider>();
        if (old != null) Object.DestroyImmediate(old);
        BoxCollider box = root.GetComponent<BoxCollider>();
        if (box == null) box = root.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(0.12f, 2.2f, 0.12f);
        box.sharedMaterial = BounceMaterial("PM_WalkingStick", 0.03f, 0.7f);

        ThrowableItem item = root.GetComponent<ThrowableItem>();
        item.spin = 200f;
        item.landingDrag = 1.5f;
        item.landingSpinDrag = 3f;
        item.landingSpinLoss = 0.6f;
        item.sticksInGround = false;
    }

    private static void SetConePhysics(GameObject root)
    {
        root.GetComponent<MeshCollider>().sharedMaterial = BounceMaterial("PM_PineCone", 0.05f, 0.8f);
        root.GetComponent<Rigidbody>().mass = 0.35f;

        ThrowableItem item = root.GetComponent<ThrowableItem>();
        item.spin = 300f;
        item.landingDrag = 1.6f;
        item.landingSpinDrag = 3.5f;
        item.landingSpinLoss = 0.7f;
        item.wildness = 0f;
    }

    internal static void ChangePrefab(string name, System.Action<GameObject> change)
    {
        string path = $"{PrefabFolder}/{name}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        change(contents);
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
    }

    private static GameObject LighterPrefab() => GetOrCreatePrefab("Lighter_A", "SM_Lighter_A", root =>
    {
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.18f, 0.256f, 0.096f);

        ThrowableItem item = AddThrowable(root, 0.3f, 0.6f);
        item.itemName = "lighter";
        item.canBeThrown = false;
        item.holdPosition = new Vector3(0.48f, -0.4f, 0.95f);
        item.holdAngles = new Vector3(0f, 15f, -8f);
        item.impactVolume = 0.25f;
        root.GetComponentInChildren<MeshRenderer>().sharedMaterial = LighterMaterial();

        Light light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.62f, 0.28f);
        light.intensity = 4f;
        light.range = 4f;
        root.AddComponent<ItemGlow>().glow = light;
    });

    private static GameObject KnifePrefab() => GetOrCreatePrefab("PocketKnife_A", "SM_PocketKnife_A", root =>
    {
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.49f, 0.086f, 0.064f);

        ThrowableItem item = AddThrowable(root, 0.3f, 0.6f);
        item.itemName = "pocket knife";
        item.canBeThrown = false;
        item.holdPosition = new Vector3(0.42f, -0.32f, 0.85f);
        item.holdAngles = new Vector3(326f, 217f, 217f);
        item.impactVolume = 0.25f;
    });

    // The shared world material, but softly glowing.
    private static Material LighterMaterial() => GlowMaterial(LighterMaterialPath, new Color(0.4f, 0.22f, 0.1f));

    private static Material GlowMaterial(string path, Color glow)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
        material.SetColor("_EmissionColor", glow);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static ThrowableItem AddThrowable(GameObject root, float mass, float spinDamping)
    {
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.mass = mass;
        body.angularDamping = spinDamping;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        AudioSource source = root.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 2f;
        source.maxDistance = 40f;

        ThrowableItem item = root.AddComponent<ThrowableItem>();
        item.impactClips = AssetDatabase.FindAssets("t:AudioClip Post Jump", new[] { ImpactFolder })
            .Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
        return item;
    }

    private static GameObject GetOrCreatePrefab(string name, string modelName, System.Action<GameObject> addParts)
    {
        string path = $"{PrefabFolder}/{name}.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        string modelPath = $"{ModelFolder}/{modelName}.fbx";
        UseSharedMaterial(modelPath);
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        KitPrefabBuilder.EnsureFolderExists(PrefabFolder);

        GameObject root = new GameObject(name);
        GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
        addParts(root);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    // Photographs the prefab for its inventory slot, once.
    private static GameObject WithIcon(GameObject prefab, Vector3 angles, float brightness = 1f)
    {
        if (prefab.GetComponent<ThrowableItem>().icon != null) return prefab;

        KitPrefabBuilder.EnsureFolderExists(IconFolder);
        string path = $"{IconFolder}/{prefab.name}.png";
        File.WriteAllBytes(path, Photograph(prefab, angles, 256, brightness));
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();

        string prefabPath = AssetDatabase.GetAssetPath(prefab);
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        contents.GetComponent<ThrowableItem>().icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
        return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    private static byte[] Photograph(GameObject prefab, Vector3 angles, int size, float brightness)
    {
        PreviewRenderUtility studio = new PreviewRenderUtility();
        GameObject model = new GameObject("Model");
        MeshFilter source = prefab.GetComponentInChildren<MeshFilter>();
        model.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        MeshRenderer renderer = model.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath);
        model.transform.rotation = Quaternion.Euler(angles);
        studio.AddSingleGO(model);

        Bounds bounds = renderer.bounds;
        studio.camera.orthographic = true;
        studio.camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.12f;
        studio.camera.transform.position = bounds.center + Vector3.back * 10f;
        studio.camera.nearClipPlane = 0.1f;
        studio.camera.farClipPlane = 30f;
        studio.lights[0].intensity = 1.3f;
        studio.lights[0].transform.rotation = Quaternion.Euler(35f, 30f, 0f);
        studio.ambientColor = new Color(0.45f, 0.45f, 0.5f);

        // Once on black and once on white: the difference is what is see-through.
        Color[] black = Shoot(studio, Color.black, size), white = Shoot(studio, Color.white, size);
        Texture2D icon = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int i = 0; i < black.Length; i++)
        {
            float alpha = Mathf.Clamp01(1f - (white[i].g - black[i].g));
            Color color = alpha > 0.01f ? black[i] / alpha * brightness : Color.clear;
            color.a = alpha;
            black[i] = color;
        }
        icon.SetPixels(black);
        byte[] png = icon.EncodeToPNG();
        Object.DestroyImmediate(icon);
        studio.Cleanup();
        return png;
    }

    private static Color[] Shoot(PreviewRenderUtility studio, Color background, int size)
    {
        studio.BeginStaticPreview(new Rect(0f, 0f, size, size));
        studio.camera.clearFlags = CameraClearFlags.SolidColor;
        studio.camera.backgroundColor = background;
        studio.Render(true);
        Texture2D shot = studio.EndStaticPreview();
        Color[] pixels = shot.GetPixels();
        Object.DestroyImmediate(shot);
        return pixels;
    }

    // Keeps Unity from making a separate material for the model.
    internal static void UseSharedMaterial(string modelPath)
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        if (importer.materialImportMode == ModelImporterMaterialImportMode.None) return;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = false;
        importer.SaveAndReimport();
    }

    private static PhysicsMaterial BounceMaterial(string name, float bounce, float friction)
    {
        string path = $"Assets/Materials/{name}.physicMaterial";
        PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
        if (material == null)
        {
            material = new PhysicsMaterial(name);
            AssetDatabase.CreateAsset(material, path);
        }
        material.bounciness = bounce;
        material.dynamicFriction = material.staticFriction = friction;
        material.bounceCombine = PhysicsMaterialCombine.Maximum;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    // ------------------------------------------------------------------
    // Placing
    // ------------------------------------------------------------------
    private static void PlaceEverything(Transform player)
    {
        GameObject backpackPrefab = BackpackPrefab();
        GameObject stickPrefab = WithIcon(StickPrefab(), new Vector3(0f, 0f, -45f), 1.6f), conePrefab = WithIcon(ConePrefab(), new Vector3(-15f, 20f, 0f), 1.8f);
        GameObject lighterPrefab = WithIcon(LighterPrefab(), new Vector3(-12f, 25f, -8f)), knifePrefab = WithIcon(KnifePrefab(), new Vector3(0f, 0f, 40f));
        foreach (string name in SaveIds.Keys) GiveSaveId(name);
        ChangePrefab("PocketKnife_A", AddKnifeGlow);
        ChangePrefab("PineCone_Big", root => root.GetComponent<ThrowableItem>().stackable = true);
        ItemActionSetup.Setup();
        Physics.SyncTransforms();

        if (Object.FindAnyObjectByType<BackpackPickup>() == null)
        {
            // Facing the player, tilted with the ground.
            Transform t = PlaceItem(backpackPrefab, player, BackpackSpot, 0f, out Vector3 normal);
            t.rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, player.eulerAngles.y + 200f, 0f);
        }

        ThrowableItem[] items = Object.FindObjectsByType<ThrowableItem>(FindObjectsInactive.Include);
        if (!items.Any(i => PrefabUtility.GetCorrespondingObjectFromSource(i.gameObject) == stickPrefab))
        {
            PlaceItem(stickPrefab, player, StickSpot, 0.9f, out _).rotation = Quaternion.Euler(7f, player.eulerAngles.y, -9f);
        }
        if (!items.Any(i => IsFrom(i, conePrefab) && !i.saveId.Contains('#')))
        {
            PlaceItem(conePrefab, player, ConeSpot, 0.36f, out _).rotation = Quaternion.Euler(75f, player.eulerAngles.y + 40f, 0f);
        }

        bool night = Object.FindAnyObjectByType<WakeUpSequence>() != null;
        PlaceKnife(knifePrefab, items.FirstOrDefault(i => IsFrom(i, knifePrefab)), player);
        PlaceLighter(lighterPrefab, items.FirstOrDefault(i => IsFrom(i, lighterPrefab)), player, night);

        if (GameObject.Find("PineConeTrees") == null && Object.FindAnyObjectByType<StartForestOutput>() != null) ConeTreeSetup.Setup();
    }

    private static bool IsFrom(ThrowableItem item, GameObject prefab) => PrefabUtility.GetCorrespondingObjectFromSource(item.gameObject) == prefab;

    private static void PlaceLighter(GameObject prefab, ThrowableItem lighter, Transform player, bool night)
    {
        if (!night)
        {
            if (lighter != null) Undo.DestroyObjectImmediate(lighter.gameObject);
            return;
        }
        if (lighter != null && Flat(lighter.transform.position, new Vector3(OldLighterSpot.x, 0f, OldLighterSpot.y)) > 1f) return;
        GameObject item = lighter != null ? lighter.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (lighter == null) Undo.RegisterCreatedObjectUndo(item, "Setup Gear");
        else Undo.RecordObject(item.transform, "Setup Gear");
        if (!Ground(FromPlayer(player, LighterSpot), out RaycastHit hit)) Debug.LogWarning("[Gear] There is no ground where the lighter should be.");
        // Standing up a little against the slope, with its front to the player.
        item.transform.position = hit.point + hit.normal * 0.1f;
        item.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, player.eulerAngles.y, 0f) * Quaternion.Euler(62f, 15f, 0f);
    }

    // A solid log, never one that rolls, with the knife fixed on top until the player takes it.
    private static void PlaceKnife(GameObject prefab, ThrowableItem knife, Transform player)
    {
        if (GameObject.Find(KnifeLogName) != null && knife != null) return;
        GameObject log = GameObject.Find(KnifeLogName);
        if (log == null)
        {
            log = new GameObject(KnifeLogName);
            Undo.RegisterCreatedObjectUndo(log, "Setup Gear");
            GameObject wood = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath("SM_Log_A")), log.transform);
            Bounds model = wood.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            bool alongX = model.size.x > model.size.z;
            wood.transform.localScale = Vector3.one * (KnifeLogLength / Mathf.Max(model.size.x, model.size.z));
            wood.transform.rotation = Quaternion.Euler(0f, player.eulerAngles.y + (alongX ? 0f : 90f) + 12f, 0f);
            Vector3 spot = FromPlayer(player, KnifeLogSpot);
            Ground(spot, out RaycastHit floor);
            wood.transform.position = floor.point;
            Bounds bounds = wood.GetComponentInChildren<Renderer>().bounds;
            wood.transform.position += new Vector3(spot.x - bounds.center.x, floor.point.y - 0.02f - bounds.min.y, spot.z - bounds.center.z);
            Physics.SyncTransforms();
        }
        Bounds top = log.GetComponentInChildren<Renderer>().bounds;
        log.GetComponentInChildren<Collider>().Raycast(new Ray(top.center + Vector3.up * 2f, Vector3.down), out RaycastHit hit, 4f);

        GameObject item = knife != null ? knife.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (knife == null) Undo.RegisterCreatedObjectUndo(item, "Setup Gear");
        else Undo.RecordObject(item.transform, "Setup Gear");
        item.transform.position = hit.point + hit.normal * 0.034f;
        item.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, player.eulerAngles.y - 20f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        ThrowableItem settings = item.GetComponent<ThrowableItem>();
        settings.startsStuck = true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(settings);
    }

    // Puts the log and the knife in front of the player again, after the start was moved.
    internal static void MoveKnifeToStart(Transform player)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gear/PocketKnife_A.prefab"), log = GameObject.Find(KnifeLogName);
        ThrowableItem knife = Object.FindObjectsByType<ThrowableItem>().FirstOrDefault(i => IsFrom(i, prefab));
        if (log == null || knife == null)
        {
            Debug.LogWarning("[Gear] There is no knife on a log here to move. Run Trailhead > Setup Backpack And Items first.");
            return;
        }
        Undo.DestroyObjectImmediate(log);
        Physics.SyncTransforms();
        PlaceKnife(prefab, knife, player);
    }

    private const float KnifeLogLength = 1.8f;

    // The knife glows softly until it is picked up for the first time.
    private static void AddKnifeGlow(GameObject root)
    {
        root.GetComponentInChildren<MeshRenderer>().sharedMaterial = GlowMaterial(KnifeMaterialPath, Color.black);
        if (root.GetComponent<ItemGlow>() != null) return;
        Light light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.4f);
        light.intensity = 1.1f;
        light.range = 2.6f;
        ItemGlow glow = root.AddComponent<ItemGlow>();
        glow.glow = light;
        glow.onlyUntilTaken = true;
        glow.shine = new Color(0.75f, 0.5f, 0.26f);
    }

    // The three pink boxes with a floating E and a light. Only those: any other Pickup stays.
    private static void RemoveTestBoxes()
    {
        string[] boxes = { "Pickup", "Pickup (1)", "Pickup (2)" }, signs = { "TestText", "TestText (1)", "TestText (2)" };
        GameObject parent = GameObject.Find("Pickups");
        int removed = 0;
        if (parent != null)
        {
            foreach (Pickup box in parent.GetComponentsInChildren<Pickup>(true))
            {
                if (!boxes.Contains(box.name) || box.GetType() != typeof(Pickup) || box.itemName != "Item") continue;
                Undo.DestroyObjectImmediate(box.gameObject);
                removed++;
            }
            if (parent.transform.childCount == 0) Undo.DestroyObjectImmediate(parent);
        }
        foreach (string name in signs)
        {
            GameObject sign = GameObject.Find(name);
            if (sign == null || sign.GetComponentInChildren<Light>() == null) continue;
            Undo.DestroyObjectImmediate(sign);
            removed++;
        }
        if (removed > 0) Debug.Log($"[Gear] Removed {removed} parts of the pink test boxes.");
    }

    private static Transform PlaceItem(GameObject prefab, Transform player, Vector2 spot, float height, out Vector3 normal)
    {
        if (!Ground(FromPlayer(player, spot), out RaycastHit hit)) Debug.LogWarning($"[Gear] There is no ground where '{prefab.name}' should be.");
        normal = hit.normal;
        GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(item, "Setup Gear");
        item.transform.position = hit.point + Vector3.up * height;
        return item.transform;
    }

    private static Vector3 FromPlayer(Transform player, Vector2 spot)
    {
        return player.position + Quaternion.Euler(0f, player.eulerAngles.y, 0f) * new Vector3(spot.x, 0f, spot.y);
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static bool Ground(Vector3 p, out RaycastHit hit)
    {
        return Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out hit, 400f, LayerMask.GetMask("Ground"));
    }

    // ------------------------------------------------------------------
    // Screen
    // ------------------------------------------------------------------
    private static InventoryUI BuildScreen()
    {
        GameObject canvasObject = new GameObject("InventoryUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Setup Gear");
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // above the crosshair, below the story blackouts and the pause menu
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        InventoryUI screen = canvasObject.AddComponent<InventoryUI>();
        canvasObject.AddComponent<InteractionUI>();
        BuildParts(screen);
        return screen;
    }

    // Throws the inventory screen and the hotbar away and makes them again from the code below.
    [MenuItem("Trailhead/Rebuild Hotbar And Inventory Screen")]
    public static void RebuildSlots()
    {
        InventoryUI screen = Object.FindAnyObjectByType<InventoryUI>();
        if (EditorApplication.isPlaying || screen == null)
        {
            Debug.LogError("[Gear] Stop Play mode first, and open a scene that has the inventory screen.");
            return;
        }
        Undo.RecordObject(screen, "Rebuild Hotbar");
        BuildParts(screen);
        EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
        Debug.Log("[Gear] The hotbar and the inventory screen are new. Save the scene to keep them.");
    }

    // Everything on this canvas: the prompts, the message about Tab, the hotbar and the backpack window.
    // The hotbar is a wooden board with slots sunk into it, where the selected slot is a darker brown;
    // the rest is in the HIXZ style. Replaces the ones from before.
    internal static void BuildParts(InventoryUI screen)
    {
        InteractionUI prompts = screen.GetComponent<InteractionUI>();
        Undo.RecordObject(prompts, "Setup Gear");
        foreach (string old in new[] { "Prompt", "ThrowCharge", "OpenInventoryMessage" })
        {
            Transform part = screen.transform.Find(old);
            if (part != null) Undo.DestroyObjectImmediate(part.gameObject);
        }
        if (screen.panel != null) Undo.DestroyObjectImmediate(screen.panel);
        if (screen.hotbar != null) Undo.DestroyObjectImmediate(screen.hotbar);
        if (screen.dragIcon != null) Undo.DestroyObjectImmediate(screen.dragIcon.gameObject);

        BuildPrompts(prompts);
        screen.message = BuildMessage(screen.transform);
        BuildHotbar(screen);
        BuildPanel(screen);

        screen.dragIcon = UIBuilder.MakeImage("DraggedItem", screen.transform, Color.white);
        screen.dragIcon.rectTransform.sizeDelta = new Vector2(100f, 100f);
        screen.dragIcon.preserveAspect = true;
        screen.dragIcon.gameObject.SetActive(false);
        foreach (GameObject made in new[] { prompts.card.gameObject, prompts.chargeBar, screen.message.gameObject, screen.hotbar, screen.panel, screen.dragIcon.gameObject }) Undo.RegisterCreatedObjectUndo(made, "Setup Gear");
        EditorUtility.SetDirty(prompts);
    }

    // InteractionUI places the pieces next to each other and makes the card as wide as they need.
    private static void BuildPrompts(InteractionUI prompts)
    {
        Image card = UIBuilder.MakeCard("Prompt", prompts.transform, 0.66f, 27);
        card.rectTransform.sizeDelta = new Vector2(300f, 54f);
        card.rectTransform.anchoredPosition = new Vector2(0f, -112f);
        prompts.card = card.rectTransform;
        prompts.help = UIBuilder.MakeText("Help", card.transform, "", 26, FontStyle.Normal, TextAnchor.MiddleLeft);
        prompts.key = UIBuilder.MakeKey("Key", card.transform, "E", 36f, 36, 22);
        prompts.prompt = UIBuilder.MakeText("Text", card.transform, "", 26, FontStyle.Bold, TextAnchor.MiddleLeft);
        foreach (RectTransform part in new[] { prompts.help.rectTransform, prompts.prompt.rectTransform }) UIBuilder.PlaceFromLeft(part, 0f, 0f, 54f);
        UIBuilder.PlaceFromLeft(prompts.key, 0f, 36f, 36f);
        card.gameObject.SetActive(false);

        const int height = 14;
        Image bar = UIBuilder.MakeCard("ThrowCharge", prompts.transform, 0.75f, height / 2);
        bar.rectTransform.sizeDelta = new Vector2(220f, height);
        bar.rectTransform.anchoredPosition = new Vector2(0f, -60f);
        RectTransform room = UIBuilder.MakeRect("Room", bar.transform);
        UIBuilder.Stretch(room);
        room.offsetMin = Vector2.one * 3f;
        room.offsetMax = -Vector2.one * 3f;
        Image fill = UIBuilder.MakeRounded("Fill", room, HixzStyle.TrailGreen, height / 2 - 3);
        UIBuilder.Stretch(fill.rectTransform);
        prompts.chargeBar = bar.gameObject;
        prompts.chargeFill = fill.rectTransform;
        bar.gameObject.SetActive(false);
    }

    private static void BuildHotbar(InventoryUI screen)
    {
        const float slot = 84f, gap = 6f, edge = 7f;
        Image board = UIBuilder.MakeImage("Hotbar", screen.transform, Color.white);
        board.sprite = WoodSprite("HotbarBoard", 80, 10f, false);
        board.type = Image.Type.Sliced;
        RectTransform bar = board.rectTransform;
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 14f);
        bar.sizeDelta = new Vector2(Inventory.HotbarSize * (slot + gap) - gap + edge * 2f, slot + edge * 2f);

        screen.hotbar = bar.gameObject;
        screen.hotbarSlots = new ItemSlotUI[Inventory.HotbarSize];
        for (int i = 0; i < Inventory.HotbarSize; i++) screen.hotbarSlots[i] = BuildSlot(bar, i, edge + i * (slot + gap), edge, slot);
        bar.gameObject.SetActive(false);
    }

    // Drawn here instead of in an image editor: a rounded wooden board, or a slot sunk into it with
    // a shadow along its edge. The slot is nearly white, so the UI can tint it.
    internal static Sprite WoodSprite(string name, int size, float radius, bool sunken)
    {
        string path = $"{IconFolder}/{name}.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return AssetDatabase.LoadAssetAtPath<Sprite>(path);

        const int Sharpness = 2; // pixels per unit on a 1080p screen
        int pixels = size * Sharpness;
        Color wood = new Color32(160, 109, 83, 255);
        Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
        for (int x = 0; x < pixels; x++)
        {
            for (int y = 0; y < pixels; y++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / Sharpness - Vector2.one * (size / 2f);
                Vector2 corner = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - Vector2.one * (size / 2f - radius);
                float inside = radius - Vector2.Max(corner, Vector2.zero).magnitude - Mathf.Min(Mathf.Max(corner.x, corner.y), 0f);

                float grain = 0.96f + 0.06f * Mathf.PerlinNoise(x * 0.012f + 3f, y * 0.09f + 7f);
                if (sunken)
                {
                    // A few short dark flecks in the grain, and a shadow that is deepest at the top.
                    float fleck = Mathf.InverseLerp(0.76f, 0.86f, Mathf.PerlinNoise(x * 0.07f + 40f, y * 0.2f + 11f));
                    grain *= 1f - 0.22f * fleck;
                    float depth = Mathf.Lerp(7f, 11f, Mathf.InverseLerp(-size / 2f, size / 2f, p.y));
                    grain *= Mathf.SmoothStep(0.08f, 1f, inside / depth);
                }
                Color color = (sunken ? Color.white : wood) * grain;
                color.a = Mathf.Clamp01(inside * Sharpness + 0.5f);
                texture.SetPixel(x, y, color);
            }
        }

        KitPrefabBuilder.EnsureFolderExists(IconFolder);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f * Sharpness;
        importer.spriteBorder = Vector4.one * (radius * Sharpness * 1.5f);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static ItemSlotUI BuildSlot(Transform parent, int index, float left, float top, float size)
    {
        bool wooden = index < Inventory.HotbarSize;
        string name = wooden ? $"Hotbar Slot ({index + 1})" : $"Slot ({index - Inventory.HotbarSize + 1})";
        Color color = wooden ? SlotColor : HixzStyle.Fade(HixzStyle.DeepGreen, 0.75f);
        Image image = wooden ? UIBuilder.MakeImage(name, parent, color) : UIBuilder.MakeRounded(name, parent, color, 14);
        if (wooden) image.sprite = WoodSprite("InventorySlot", 84, 9f, true);
        Image border = wooden ? null : UIBuilder.AddBorder(image, HixzStyle.Border, 14);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(left, -top);

        Image icon = UIBuilder.MakeImage("Icon", rect, Color.white);
        UIBuilder.Stretch(icon.rectTransform);
        icon.rectTransform.offsetMin = Vector2.one * (size * 0.07f);
        icon.rectTransform.offsetMax = -Vector2.one * (size * 0.07f);
        icon.preserveAspect = true;
        icon.enabled = false;

        Text count = UIBuilder.MakeText("Count", rect, "", Mathf.RoundToInt(size * 0.29f), FontStyle.Bold, TextAnchor.LowerRight);
        UIBuilder.Stretch(count.rectTransform);
        count.rectTransform.offsetMax = new Vector2(-size * 0.11f, 0f);
        count.rectTransform.offsetMin = new Vector2(0f, size * 0.06f);
        Shadow shadow = count.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        ItemSlotUI ui = image.gameObject.AddComponent<ItemSlotUI>();
        ui.count = count;
        ui.background = image;
        ui.icon = icon;
        ui.border = border;
        ui.normalColor = color;
        ui.selectedColor = wooden ? SelectedSlotColor : color;
        return ui;
    }

    private static RectTransform BuildMessage(Transform parent)
    {
        Image box = UIBuilder.MakeCard("OpenInventoryMessage", parent, 0.78f, 24);
        RectTransform rect = box.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = MessagePosition;

        Text press = UIBuilder.MakeText("Press", rect, "Press", 40, FontStyle.Bold, TextAnchor.MiddleLeft);
        float left = 36f;
        UIBuilder.PlaceFromLeft(press.rectTransform, left, press.preferredWidth, 80f);
        left += press.preferredWidth + 22f;

        RectTransform key = UIBuilder.MakeKey("Key", rect, "TAB", 118f, 60, 32);
        UIBuilder.PlaceFromLeft(key, left, 118f, 60f);
        left += 118f + 22f;

        Text rest = UIBuilder.MakeText("Rest", rect, "to open inventory", 40, FontStyle.Bold, TextAnchor.MiddleLeft);
        UIBuilder.PlaceFromLeft(rest.rectTransform, left, rest.preferredWidth, 80f);
        rect.sizeDelta = new Vector2(left + rest.preferredWidth + 38f, 104f);

        box.gameObject.SetActive(false);
        return rect;
    }

    private static void BuildPanel(InventoryUI screen)
    {
        const int columns = 6, rows = 4;
        const float slot = 114f, gap = 10f, margin = 52f, top = 142f, nameHeight = 62f, boardEdge = 8f;
        float width = columns * slot + (columns - 1) * gap + margin * 2f;
        float hotbarTop = top + rows * (slot + gap) + nameHeight;
        float height = hotbarTop + slot + 86f;

        Image panel = UIBuilder.MakeCard("Panel", screen.transform, 0.9f, 24);
        panel.rectTransform.sizeDelta = new Vector2(width, height);
        UIBuilder.PlaceFromTop(UIBuilder.MakeTitle("Title", panel.transform, "Backpack", 48).rectTransform, 42f, width, 70f);

        screen.slots = new ItemSlotUI[Inventory.SlotCount];
        for (int i = 0; i < columns * rows; i++)
        {
            int index = Inventory.HotbarSize + i;
            screen.slots[index] = BuildSlot(panel.transform, index, margin + i % columns * (slot + gap), top + i / columns * (slot + gap), slot);
        }

        screen.itemLabel = UIBuilder.MakeText("ItemName", panel.transform, "", 28, FontStyle.Bold, TextAnchor.MiddleCenter);
        screen.itemLabel.color = HixzStyle.LightGreen;
        UIBuilder.PlaceFromTop(screen.itemLabel.rectTransform, hotbarTop - nameHeight - 9f, width, nameHeight);

        // The hotbar, on the same wooden board as on screen.
        float barWidth = Inventory.HotbarSize * (slot + gap) - gap + boardEdge * 2f;
        Image board = UIBuilder.MakeImage("Hotbar", panel.transform, Color.white);
        board.sprite = WoodSprite("HotbarBoard", 80, 10f, false);
        board.type = Image.Type.Sliced;
        UIBuilder.PlaceFromTop(board.rectTransform, hotbarTop - boardEdge, barWidth, slot + boardEdge * 2f);
        for (int i = 0; i < Inventory.HotbarSize; i++) screen.slots[i] = BuildSlot(board.transform, i, boardEdge + i * (slot + gap), boardEdge, slot);

        Text close = UIBuilder.MakeText("Close", panel.transform, "<color=#8DD49D>TAB</color>  to close", 22, FontStyle.Bold, TextAnchor.MiddleCenter);
        close.color = HixzStyle.MutedText;
        UIBuilder.PlaceFromTop(close.rectTransform, height - 62f, width, 44f);

        panel.gameObject.SetActive(false);
        screen.panel = panel.gameObject;
    }
}
