using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// The backpack: its model on the ground, and the bag that opens on screen with a place for every item. GearSetup
// runs all of this. The model is made by Assets/Models/Gear_Backpack.py, in Blender.
//
// The open bag is the prefab BackpackOpen. It is made once and never overwritten, so places that were moved by hand
// stay. Trailhead > Reset Places On Backpack makes it again.
public static class BackpackSetup
{
    private const string OpenPath = "Assets/Prefabs/Gear/BackpackOpen.prefab", MaterialPath = "Assets/Materials/M_Backpack.mat", ItemMaterialPath = "Assets/Materials/M_BagItem.mat", PictureMaterialPath = "Assets/Materials/M_BagPicture.mat";
    private const string TexturePath = "Assets/Textures/T_Backpack.png";
    private static readonly Vector3 LidPlace = new Vector3(0f, 0.915f, -0.16f);     // the hinge, at the back
    private static readonly Vector3 PickupCenter = new Vector3(0f, 0.53f, 0f), PickupSize = new Vector3(0.62f, 1.06f, 0.5f);

    [MenuItem("Trailhead/Reset Places On Backpack")]
    public static void ResetPlaces()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Backpack] Stop Play mode first.");
            return;
        }
        UpdateModels();
        MakeOpenBag();
        Debug.Log("[Backpack] Every item has its first place on the bag again.");
    }

    // The look of the models, the backpack on the ground, and the prefab of the open bag if there is none yet.
    internal static void UpdateModels()
    {
        foreach (string model in new[] { "SM_Backpack_A", "SM_BackpackLid_A", "SM_WalkingStick_A", "SM_PineCone_Big", "SM_Lighter_A", "SM_LighterLid_A", "SM_LighterBadge_A", "SM_PocketKnife_A" }) MakeReadable(model);
        GearSetup.ChangePrefab("Backpack_A", ShapePickup);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OpenPath) == null) MakeOpenBag();
    }

    // The hand feels the shape of the items, so the game has to be able to read them.
    private static void MakeReadable(string model)
    {
        string path = $"{GearSetup.ModelFolder}/{model}.fbx";
        GearSetup.UseSharedMaterial(path);
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (importer.isReadable) return;
        importer.isReadable = true;
        importer.SaveAndReimport();
    }

    private static Mesh LoadMesh(string model) => AssetDatabase.LoadAssetAtPath<GameObject>($"{GearSetup.ModelFolder}/{model}.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;

    // On the ground: closed, with its lid.
    internal static void ShapePickup(GameObject root)
    {
        root.GetComponentsInChildren<MeshFilter>().First(f => f.name != "Lid").GetComponent<MeshRenderer>().sharedMaterial = BagMaterial();
        if (root.transform.Find("Lid") == null) MakePart("Lid", root.transform, "SM_BackpackLid_A", LidPlace);
        if (!root.TryGetComponent(out BoxCollider box)) box = root.AddComponent<BoxCollider>();
        box.center = PickupCenter;
        box.size = PickupSize;
    }

    private static MeshFilter MakePart(string name, Transform parent, string model, Vector3 place)
    {
        GameObject part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = place;
        MeshFilter filter = part.AddComponent<MeshFilter>();
        filter.sharedMesh = LoadMesh(model);
        part.AddComponent<MeshRenderer>().sharedMaterial = BagMaterial();
        return filter;
    }

    // ------------------------------------------------------------------
    // Materials
    // ------------------------------------------------------------------

    // The picture has a column for every color, dark at the bottom. The model uses that for the shade in its corners.
    private static Material BagMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) return material;

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();

        material = new Material(AssetDatabase.LoadAssetAtPath<Material>(KitPrefabBuilder.MaterialPath));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
        material.SetColor("_BaseColor", new Color(0.72f, 0.7f, 0.7f));   // the morning sun shines right on it
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
    }

    private static Material GetMaterial(string path, string shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ------------------------------------------------------------------
    // The places
    // ------------------------------------------------------------------
    private static void MakeOpenBag()
    {
        GameObject root = new GameObject("BackpackOpen");
        BagLayout bag = root.AddComponent<BagLayout>();
        bag.body = MakePart("Body", root.transform, "SM_Backpack_A", Vector3.zero);
        bag.lid = MakePart("Lid", root.transform, "SM_BackpackLid_A", LidPlace);

        // Eight on the floor of the big compartment and two on top, all lying differently.
        BagLayout.Place cones = AddPlace(bag, "Pine cones", "PineCone_Big", 10, "You can only carry 10 pine cones");
        cones.size = 0.125f;
        cones.hoverSize = 0.3f;
        cones.hoverShift = new Vector3(0f, 0.1f, 0.3f);
        cones.carrySize = 0.26f;
        cones.carryAngles = new Vector3(-20f, 0f, -15f);
        cones.light = 1f;
        System.Random random = new System.Random(5);
        float Any(float most) => (float)(random.NextDouble() * 2.0 - 1.0) * most;
        cones.spots = Enumerable.Range(0, 10).Select(i =>
        {
            Vector3 place = i < 8 ? new Vector3(-0.138f + i % 4 * 0.092f, 0.85f, i < 4 ? -0.055f : 0.055f) : new Vector3(i == 8 ? -0.05f : 0.055f, 0.913f, 0f);
            return AddSpot(root.transform, $"Pine cone {i + 1}", place + new Vector3(Any(0.006f), Any(0.005f), Any(0.006f)), new Vector3(70f + Any(22f), Any(180f), Any(25f)));
        }).ToArray();

        BagLayout.Place stick = AddPlace(bag, "Walking stick", "WalkingStick_A", 1, "You can only carry 1 walking stick");
        stick.size = 1.12f;
        stick.hoverSize = 1.3f;
        stick.hoverShift = new Vector3(0.04f, 0.02f, 0.3f);
        stick.carrySize = 0.85f;
        stick.carryAngles = new Vector3(0f, 0f, -14f);
        stick.spots = new[] { AddSpot(root.transform, "Walking stick", new Vector3(0.297f, 0.775f, 0f), new Vector3(0f, 90f, 0f)) };

        BagLayout.Place knife = AddPlace(bag, "Pocket knife", "PocketKnife_A", 1, "You can only carry 1 pocket knife");
        knife.size = 0.34f;
        knife.hoverSize = 0.5f;
        knife.hoverShift = new Vector3(0.03f, 0.08f, 0.35f);
        knife.carrySize = 0.42f;
        knife.carryAngles = new Vector3(0f, 0f, 35f);
        knife.spots = new[] { AddSpot(root.transform, "Pocket knife", new Vector3(-0.275f, 0.57f, 0.01f), new Vector3(0f, 90f, 90f)) };

        BagLayout.Place lighter = AddPlace(bag, "Lighter", "Lighter_A", 1, "You can only carry 1 lighter");
        lighter.size = 0.125f;
        lighter.hoverSize = 0.32f;
        lighter.hoverShift = new Vector3(0f, 0.08f, 0.35f);
        lighter.carrySize = 0.26f;
        lighter.carryAngles = new Vector3(0f, 0f, -8f);
        lighter.spots = new[] { AddSpot(root.transform, "Lighter", new Vector3(0f, 0.262f, 0.258f), Vector3.zero) };

        PrefabUtility.SaveAsPrefabAsset(root, OpenPath);
        Object.DestroyImmediate(root);
        ArubaRocks.GiveThemAPlace();
    }

    // For something new, on the bag that is there already. Nothing happens when it has a place.
    internal static void AddToOpenBag(string name, System.Action<BagLayout> add)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(OpenPath);
        BagLayout bag = root.GetComponent<BagLayout>();
        if (!bag.places.Any(p => p.name == name))
        {
            add(bag);
            PrefabUtility.SaveAsPrefabAsset(root, OpenPath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    internal static BagLayout.Place AddPlace(BagLayout bag, string name, string prefab, int maximum, string fullText)
    {
        ThrowableItem item = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Gear/{prefab}.prefab").GetComponent<ThrowableItem>();
        BagLayout.Place place = new BagLayout.Place { name = name, item = item, maximum = maximum, fullText = fullText };
        bag.places.Add(place);
        return place;
    }

    internal static Transform AddSpot(Transform bag, string name, Vector3 place, Vector3 angles)
    {
        Transform spot = new GameObject($"Spot: {name}").transform;
        spot.SetParent(bag, false);
        spot.localPosition = place;
        spot.localEulerAngles = angles;
        return spot;
    }

    // ------------------------------------------------------------------
    // On screen
    // ------------------------------------------------------------------
    internal static void BuildBehind(InventoryUI screen)
    {
        screen.dim = UIBuilder.MakeImage("Dim", screen.transform, Color.clear);
        UIBuilder.Stretch(screen.dim.rectTransform);
        screen.dim.enabled = false;
    }

    // Over the hotbar, because the hand carries things there.
    internal static void BuildInFront(InventoryUI screen)
    {
        if (!screen.TryGetComponent(out BackpackView view)) view = Undo.AddComponent<BackpackView>(screen.gameObject);
        Undo.RecordObject(view, "Setup Gear");
        screen.view = view;
        view.bagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OpenPath).GetComponent<BagLayout>();
        view.itemMaterial = GetMaterial(ItemMaterialPath, "Trailhead/BagItem");
        view.brightness = Object.FindAnyObjectByType<WakeUpSequence>() != null ? 0.82f : 1f;    // the night scene

        view.picture = UIBuilder.MakeRect("OpenBackpack", screen.transform).gameObject.AddComponent<RawImage>();
        view.picture.material = GetMaterial(PictureMaterialPath, "Trailhead/BagPicture");
        view.picture.raycastTarget = false;
        view.picture.enabled = false;
        UIBuilder.Stretch(view.picture.rectTransform);

        screen.itemLabel = UIBuilder.MakePlainText("ItemName", screen.transform, "", 25, false, TextAnchor.MiddleLeft);
        screen.itemLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
        screen.itemLabel.rectTransform.sizeDelta = new Vector2(0f, 32f);
        CanvasGroup label = screen.itemLabel.gameObject.AddComponent<CanvasGroup>();
        label.blocksRaycasts = label.interactable = false;

        screen.openHand = DrawHand(true);
        screen.closedHand = DrawHand(false);
        screen.hand = UIBuilder.MakeImage("Hand", screen.transform, Color.white);
        screen.hand.sprite = screen.openHand;
        screen.hand.rectTransform.sizeDelta = Vector2.one * 50f;
        screen.hand.enabled = false;
        EditorUtility.SetDirty(view);
    }

    // A plain white hand with a dark edge, like the texts. Open: four fingers and a thumb. Closed: a fist.
    private static Sprite DrawHand(bool open)
    {
        const float edge = 1.7f;
        (Vector2 from, Vector2 to, float half)[] fingers = open
            ? new[] { (new Vector2(-7f, 0f), new Vector2(-9.5f, 16f), 3.5f), (new Vector2(-1f, 1f), new Vector2(-1.5f, 20.5f), 3.6f), (new Vector2(5f, 0f), new Vector2(6.5f, 17.5f), 3.5f), (new Vector2(10f, -4f), new Vector2(14f, 10.5f), 3.1f), (new Vector2(-7f, -13f), new Vector2(-17.5f, -1f), 3.7f) }
            : new[] { (new Vector2(-8.5f, -4f), new Vector2(-8.8f, 5f), 4f), (new Vector2(-1.7f, -4f), new Vector2(-1.8f, 7f), 4f), (new Vector2(5.1f, -4f), new Vector2(5.3f, 6f), 4f), (new Vector2(11.4f, -4f), new Vector2(11.9f, 3.5f), 3.6f), (new Vector2(-12f, -8f), new Vector2(-1f, -5.5f), 3.7f) };
        Vector2 palm = open ? new Vector2(1.5f, -10f) : new Vector2(1.5f, -8f), size = open ? new Vector2(11f, 10.5f) : new Vector2(13f, 9.5f);
        return HudSetup.DrawSprite(open ? "HandOpen" : "HandClosed", 58, 0f, p =>
        {
            const float round = 6f;
            Vector2 corner = new Vector2(Mathf.Abs(p.x - palm.x), Mathf.Abs(p.y - palm.y)) - size + Vector2.one * round;
            float shape = Vector2.Max(corner, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(corner.x, corner.y), 0f) - round;
            float line = 99f;
            for (int i = 0; i < fingers.Length; i++)
            {
                float d = HudSetup.ToLine(p, fingers[i].from, fingers[i].to) - fingers[i].half;
                // A fold between the fingers of the fist, and around its thumb.
                if (!open && i > 0 && i < 4 && p.y > -3f) line = Mathf.Min(line, Mathf.Max(Mathf.Abs(shapeOf(p, i) - shapeOf(p, i - 1)) * 0.5f, 0f));
                if (!open && i == 4) line = d < 0f ? 99f : Mathf.Min(line, d);
                shape = Mathf.Min(shape, d);
            }
            float white = Mathf.Clamp01((-shape - edge) * HudSetup.Sharpness + 0.5f);
            if (!open) white *= Mathf.Clamp01((line - 0.45f) * HudSetup.Sharpness + 0.5f) * 0.75f + 0.25f;
            return new Vector2(Mathf.Lerp(0.13f, 1f, white), -shape);
        }, 0f);

        float shapeOf(Vector2 p, int i) => HudSetup.ToLine(p, fingers[i].from, fingers[i].to) - fingers[i].half;
    }
}
