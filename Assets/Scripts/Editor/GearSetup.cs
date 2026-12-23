using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Adds the backpack, the inventory screen, the walking stick, the big pine cone and a few pine cone
// trees around the start. Safe to run again: whatever already exists stays exactly where and how it
// is, so things moved by hand are kept. Delete an object first to have it placed again.
//
// Run in the night scene, it only adds the inventory screen and the throwing, and places nothing.
//
// The trees stand in their own group instead of under a scatterer, so Scatter, Build Trail and Fix
// Clipping Props never move them.
public static class GearSetup
{
    private const string ModelFolder = "Assets/Models/Gear";
    private const string PrefabFolder = "Assets/Prefabs/Gear";
    private const string ConeTreeName = "SM_PineCones_A";
    private const string TreeGroupName = "PineConeTrees";
    private const string ImpactFolder = "Assets/Audio/Footsteps/Later/Jump/Dirt";

    private const float MaxTreeSlope = 24f;
    private const float TreeTrailClearance = 4.5f; // from the middle of the path to the trunk
    private const float TreeSpawnClearance = 7f;
    private const float SearchRadius = 12f;

    // Where things go, seen from the player's starting spot: x = to the right, y = ahead.
    private static readonly Vector2 BackpackSpot = new Vector2(0.4f, 12.8f);
    private static readonly Vector2 StickSpot = new Vector2(-1.3f, 13.4f);
    private static readonly Vector2 ConeSpot = new Vector2(2.5f, 13.6f);
    private static readonly Vector3[] TreeSpots = // z = size
    {
        new Vector3(5.5f, 15f, 1f), new Vector3(-7f, 15f, 1.12f), new Vector3(10f, 9f, 0.92f), new Vector3(-13f, 9f, 1.05f),
        new Vector3(9f, 23f, 1.15f), new Vector3(-20f, 1f, 1.1f), new Vector3(-22f, -10f, 0.95f), new Vector3(-9f, -13f, 1.05f),
    };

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
        Undo.RecordObject(interaction, "Setup Gear");
        interaction.itemHolder = holder;

        InventoryUI screen = Object.FindAnyObjectByType<InventoryUI>();
        if (screen == null) screen = BuildScreen();
        Undo.RecordObject(screen, "Setup Gear");
        screen.inventory = inventory;
        screen.player = player;
        screen.cameraController = camera;
        InteractionUI prompts = screen.GetComponent<InteractionUI>();
        Undo.RecordObject(prompts, "Setup Gear");
        prompts.interaction = interaction;
        prompts.holder = holder;

        if (Object.FindAnyObjectByType<WakeUpSequence>() == null) PlaceEverything(player.transform);

        PickupSaveIds.AssignIds(player.gameObject.scene);
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[Gear] Backpack, inventory and items are ready. Save the scene to keep them.");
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
        CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
        capsule.radius = 0.07f;
        capsule.height = 2.2f;
        capsule.center = Vector3.zero;
        capsule.sharedMaterial = BounceMaterial("PM_WalkingStick", 0.3f, 0.6f);

        ThrowableItem item = AddThrowable(root, 0.7f, 0.4f);
        item.itemName = "walking stick";
        item.holdPosition = new Vector3(0.7f, -0.5f, 1.3f);
        item.pointDistance = 1.1f;
        item.holdAngles = new Vector3(14f, 0f, 6f);
        item.throwSpeed = new Vector2(6f, 20f);
        item.spin = 620f;
        item.sticksInGround = true;
        item.startsStuck = true;
    });

    private static GameObject ConePrefab() => GetOrCreatePrefab("PineCone_Big", "SM_PineCone_Big", root =>
    {
        MeshCollider hull = root.AddComponent<MeshCollider>();
        hull.sharedMesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
        hull.convex = true;
        hull.sharedMaterial = BounceMaterial("PM_PineCone", 0.6f, 0.5f);

        ThrowableItem item = AddThrowable(root, 0.6f, 0.15f);
        item.itemName = "giant pine cone";
        item.holdPosition = new Vector3(0.55f, -0.5f, 1.15f);
        item.holdAngles = new Vector3(-20f, 0f, -15f);
        item.throwSpeed = new Vector2(5f, 17f);
        item.spin = 420f;
        item.wildness = 0.16f;
    });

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

    // Keeps Unity from making a separate material for the model.
    private static void UseSharedMaterial(string modelPath)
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
        if (material != null) return material;
        material = new PhysicsMaterial(name)
        {
            bounciness = bounce, dynamicFriction = friction, staticFriction = friction, bounceCombine = PhysicsMaterialCombine.Maximum,
        };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ------------------------------------------------------------------
    // Placing
    // ------------------------------------------------------------------
    private static void PlaceEverything(Transform player)
    {
        GameObject backpackPrefab = BackpackPrefab(), stickPrefab = StickPrefab(), conePrefab = ConePrefab();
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
        if (!items.Any(i => PrefabUtility.GetCorrespondingObjectFromSource(i.gameObject) == conePrefab))
        {
            PlaceItem(conePrefab, player, ConeSpot, 0.36f, out _).rotation = Quaternion.Euler(75f, player.eulerAngles.y + 40f, 0f);
        }

        if (GameObject.Find(TreeGroupName) == null) PlaceTrees(player);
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

    private static void PlaceTrees(Transform player)
    {
        UseSharedMaterial($"{KitPrefabBuilder.KitModelsFolder}/{ConeTreeName}.fbx");
        KitPrefabBuilder.BuildPrefabs();
        KitPrefabBuilder.EnsureColliders();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPrefabBuilder.GetPrefabPath(ConeTreeName));

        GameObject group = new GameObject(TreeGroupName);
        Undo.RegisterCreatedObjectUndo(group, "Setup Gear");
        int placed = 0;
        foreach (Vector3 wish in TreeSpots)
        {
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            tree.transform.localScale = Vector3.one * wish.z;
            tree.transform.rotation = Quaternion.Euler(0f, placed * 137f, 0f);
            if (MoveToFreeSpot(tree, FromPlayer(player, wish), player.position)) placed++;
            else Object.DestroyImmediate(tree);
        }
        Debug.Log($"[Gear] Placed {placed} of {TreeSpots.Length} pine cone trees.");
    }

    // Rings around the wished spot, nearest first.
    private static bool MoveToFreeSpot(GameObject tree, Vector3 wish, Vector3 start)
    {
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        Bounds[] others = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)
            .Where(r => !r.transform.IsChildOf(tree.transform) && r.gameObject.layer != LayerMask.NameToLayer("Ground"))
            .Where(r => r.name != "Path" && r.GetComponent<DistantScenery>() == null)
            .Select(r => r.bounds).ToArray();

        for (float radius = 0f; radius <= SearchRadius; radius += 1f)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(radius * 4f));
            for (int s = 0; s < steps; s++)
            {
                float angle = s * Mathf.PI * 2f / steps;
                Vector3 spot = wish + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!Ground(spot, out RaycastHit hit) || Vector3.Angle(hit.normal, Vector3.up) > MaxTreeSlope) continue;
                if (Flat(hit.point, start) < TreeSpawnClearance) continue;
                if (trail != null && trail.route.Any(p => Flat(p, hit.point) < TreeTrailClearance)) continue;

                tree.transform.position = hit.point - Vector3.up * 0.1f;
                Bounds bounds = tree.GetComponentInChildren<MeshRenderer>().bounds;
                if (!others.Any(bounds.Intersects)) return true;
            }
        }
        return false;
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
    // Screen, in the same style as the pause menu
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
        InteractionUI prompts = canvasObject.AddComponent<InteractionUI>();

        prompts.prompt = PauseMenuSetup.MakeText("Prompt", canvasObject.transform, "", 34, FontStyle.Bold, TextAnchor.MiddleCenter);
        prompts.prompt.rectTransform.sizeDelta = new Vector2(900f, 50f);
        prompts.prompt.rectTransform.anchoredPosition = new Vector2(0f, -110f);
        Shadow shadow = prompts.prompt.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(2f, -2f);

        Image bar = PauseMenuSetup.MakeImage("ThrowCharge", canvasObject.transform, PauseMenuSetup.PanelEdge);
        bar.rectTransform.sizeDelta = new Vector2(220f, 18f);
        bar.rectTransform.anchoredPosition = new Vector2(0f, -60f);
        Image fill = PauseMenuSetup.MakeImage("Fill", bar.transform, PauseMenuSetup.Orange);
        PauseMenuSetup.Stretch(fill.rectTransform);
        prompts.chargeBar = bar.gameObject;
        prompts.chargeFill = fill.rectTransform;
        bar.gameObject.SetActive(false);

        screen.message = BuildMessage(canvasObject.transform);
        screen.panel = BuildPanel(canvasObject.transform);
        return screen;
    }

    private static RectTransform BuildMessage(Transform parent)
    {
        Image box = PauseMenuSetup.MakeImage("OpenInventoryMessage", parent, PauseMenuSetup.PanelColor);
        RectTransform rect = box.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(36f, 32f);
        rect.sizeDelta = new Vector2(760f, 116f);
        PauseMenuSetup.AddEdge(box, PauseMenuSetup.PanelEdge, 8f);

        Text press = PauseMenuSetup.MakeText("Press", rect, "Press", 46, FontStyle.Bold, TextAnchor.MiddleLeft);
        PlaceFromLeft(press.rectTransform, 28f, 140f);

        Image key = PauseMenuSetup.MakeImage("Key", rect, PauseMenuSetup.Orange);
        PlaceFromLeft(key.rectTransform, 172f, 130f);
        key.rectTransform.sizeDelta = new Vector2(130f, 76f);
        PauseMenuSetup.AddEdge(key, PauseMenuSetup.OrangeEdge, 8f);
        Text keyLabel = PauseMenuSetup.MakeText("Label", key.transform, "TAB", 46, FontStyle.Bold, TextAnchor.MiddleCenter);
        keyLabel.color = PauseMenuSetup.DarkText;
        PauseMenuSetup.Stretch(keyLabel.rectTransform);

        Text rest = PauseMenuSetup.MakeText("Rest", rect, "to open inventory", 46, FontStyle.Bold, TextAnchor.MiddleLeft);
        PlaceFromLeft(rest.rectTransform, 326f, 430f);

        box.gameObject.SetActive(false);
        return rect;
    }

    private static GameObject BuildPanel(Transform parent)
    {
        const int columns = 6, rows = 4;
        const float slot = 120f, gap = 16f, margin = 48f, top = 140f;
        float width = columns * slot + (columns - 1) * gap + margin * 2f;
        float height = top + rows * slot + (rows - 1) * gap + 84f;

        Image panel = PauseMenuSetup.MakeImage("Panel", parent, PauseMenuSetup.PanelColor);
        panel.rectTransform.sizeDelta = new Vector2(width, height);
        PauseMenuSetup.AddEdge(panel, PauseMenuSetup.PanelEdge, 10f);

        Text title = PauseMenuSetup.MakeText("Title", panel.transform, "BACKPACK", 60, FontStyle.Bold, TextAnchor.MiddleCenter);
        PauseMenuSetup.PlaceFromTop(title.rectTransform, 32f, width, 80f);

        for (int i = 0; i < columns * rows; i++)
        {
            Image image = PauseMenuSetup.MakeImage($"Slot ({i + 1})", panel.transform, PauseMenuSetup.PanelEdge);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(slot, slot);
            rect.anchoredPosition = new Vector2(margin + i % columns * (slot + gap), -top - i / columns * (slot + gap));
            PauseMenuSetup.AddEdge(image, PauseMenuSetup.MossEdge, 6f);
        }

        Text close = PauseMenuSetup.MakeText("Close", panel.transform, "Tab to close", 30, FontStyle.Normal, TextAnchor.MiddleCenter);
        PauseMenuSetup.PlaceFromTop(close.rectTransform, height - 68f, width, 44f);

        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    private static void PlaceFromLeft(RectTransform rect, float left, float width)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(left, 3f);
        rect.sizeDelta = new Vector2(width, 80f);
    }
}
