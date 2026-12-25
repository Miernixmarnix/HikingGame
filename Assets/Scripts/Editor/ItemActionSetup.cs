using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gives the lighter its lid and flame, the knife its swing, and every tree and log what the knife needs
// to know. It changes prefabs, so both scenes change at once. Solid logs in the open scene also stop
// being static, or they could not shake. Safe to run again: numbers you changed are kept.
public static class ItemActionSetup
{
    private const string SoundFolder = "Assets/Audio/Items";
    private const string BadgeMaterialPath = "Assets/Materials/M_LighterBadge.mat";
    private const uint NotByFlame = 1u << 5; // rendering layer that the light of the flame leaves out

    [MenuItem("Trailhead/Setup Lighter And Knife")]
    public static void Setup()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[Items] Stop Play mode first.");
            return;
        }
        GearSetup.ChangePrefab("Lighter_A", SetupLighter);
        GearSetup.ChangePrefab("PocketKnife_A", SetupKnife);
        int kinds = SetupWood(), logs = FreeLogs();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Items] The lighter and the knife work, in both scenes. The knife can hit {kinds} kinds of trees and logs. {logs} logs here are no longer static.");
    }

    private static void SetupLighter(GameObject root)
    {
        Renderer body = root.GetComponentsInChildren<Renderer>(true).First(r => r.name == "SM_Lighter_A");
        Transform lid = AddModel(root, "SM_LighterLid_A", new Vector3(-0.085f, 0.05f, 0f), body.sharedMaterial);
        Transform badge = AddModel(root, "SM_LighterBadge_A", new Vector3(0f, -0.0475f, 0f), BadgeMaterial(body.sharedMaterial));
        Transform flame = AddModel(root, "SM_Flame_A", new Vector3(0.012f, 0.106f, 0f), FlameMaterial());

        Light light = AddLight(root, "Flame Light");
        Light bodyLight = AddLight(root, "Body Light");
        bodyLight.range = 0.8f;

        // So close to the flame the lighter itself would turn white.
        body.renderingLayerMask = lid.GetComponent<Renderer>().renderingLayerMask = badge.GetComponent<Renderer>().renderingLayerMask = NotByFlame;
        light.renderingLayerMask = 1;
        bodyLight.renderingLayerMask = (int)NotByFlame;
        flame.gameObject.SetActive(false);

        Lighter lighter = root.GetComponent<Lighter>();
        if (lighter == null) lighter = root.AddComponent<Lighter>();
        lighter.lid = lid;
        lighter.flame = flame;
        lighter.flameLight = light;
        lighter.bodyLight = bodyLight;
        lighter.openSound = Sound("Lighter Open");
        lighter.flameSound = Sound("Lighter Flame");
        lighter.closeSound = Sound("Lighter Close");
        root.GetComponent<ThrowableItem>().useHelp = "Click to open or close";
        ItemGlow glow = root.GetComponent<ItemGlow>();
        glow.steady = new[] { badge.GetComponent<Renderer>() };
        if (glow.fogGlow == 0f) glow.fogGlow = 1.2f; // so it can be found in the fog
    }

    private static Light AddLight(GameObject root, string name)
    {
        Transform old = root.transform.Find(name);
        Light light = old != null ? old.GetComponent<Light>() : new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.64f, 0.3f);
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    private static Transform AddModel(GameObject root, string name, Vector3 place, Material material)
    {
        Transform part = root.transform.Find(name);
        if (part == null)
        {
            string path = $"{GearSetup.ModelFolder}/{name}.fbx";
            GearSetup.UseSharedMaterial(path);
            part = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform)).transform;
            part.name = name;
        }
        part.localPosition = place;
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    private static AudioClip Sound(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundFolder}/{name}.wav");

    private static AudioClip[] Sounds(string name) => AssetDatabase.FindAssets($"t:AudioClip {name}", new[] { SoundFolder })
        .Select(id => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id))).ToArray();

    // Like the lighter itself, but with the HIXZ badge on it, and a trace of light of its own so it can be
    // recognized in the dark. It doesn't glow on the ground: that would turn the green orange.
    private static Material BadgeMaterial(Material lighter)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BadgeMaterialPath);
        if (material != null) return material;
        material = new Material(lighter);
        material.SetTexture("_BaseMap", HixzBadge.Texture());
        material.SetTexture("_EmissionMap", HixzBadge.Texture());
        material.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;   // without this URP turns it off
        material.EnableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(material, BadgeMaterialPath);
        return material;
    }

    private static Material FlameMaterial() => MaterialAt("Assets/Materials/M_Flame.mat", "Trailhead/Flame");

    private static Material MaterialAt(string path, string shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // ---- Knife ----

    private const string EffectFolder = "Assets/Prefabs/Effects";
    private const string PalettePath = "Assets/Textures/T_Palette.png";

    private static void SetupKnife(GameObject root)
    {
        Knife knife = root.GetComponent<Knife>();
        if (knife == null) knife = root.AddComponent<Knife>();
        knife.chopClips = Sounds("Knife Chop");
        knife.swingClips = Sounds("Knife Swing");
        knife.tapClips = Sounds("Knife Tap");
        knife.rustleClips = Sounds("Leaves Rustle");
        knife.splatClips = Sounds("Bug Splat");
        knife.markMaterial = MaterialAt("Assets/Materials/M_CutMark.mat", "Trailhead/Cut Mark");
        KitPrefabBuilder.EnsureFolderExists(EffectFolder);
        knife.chips = Pieces("WoodChips", false);
        knife.leaves = Pieces("FallingLeaves", true);
        root.GetComponent<ThrowableItem>().useHelp = "Click to cut";
    }

    // A particle system that throws small low-poly pieces around when the knife asks for it.
    private static ParticleSystem Pieces(string name, bool leaves)
    {
        string path = $"{EffectFolder}/{name}.prefab";
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (old != null) return old.GetComponent<ParticleSystem>();

        GameObject go = new GameObject(name);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = true; // it always runs, but only makes pieces when the knife asks
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
        spin.enabled = spin.separateAxes = true;
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f)));
        if (leaves)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.17f);
            main.gravityModifier = 0.05f;
            shape.shapeType = ParticleSystemShapeType.Box;
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.5f;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
        }
        else
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
            main.gravityModifier = 1.1f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.93f, 0.78f, 0.56f), new Color(0.62f, 0.44f, 0.28f));
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 38f;
            shape.radius = 0.03f;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-14f, 14f);
        }
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = PieceMesh(leaves);
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = PieceMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<ParticleSystem>();
    }

    private static Material PieceMaterial()
    {
        Material material = MaterialAt("Assets/Materials/M_Pieces.mat", "Universal Render Pipeline/Particles/Simple Lit");
        material.SetFloat("_Cull", 0f); // both sides, the leaves are flat
        material.SetFloat("_Smoothness", 0f);
        material.enableInstancing = true;
        return material;
    }

    // A leaf is folded along the middle; a chip is a splinter. Both about one meter long.
    private static Mesh PieceMesh(bool leaf)
    {
        string path = $"{EffectFolder}/{(leaf ? "Leaf" : "Chip")}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        Vector3[] p = leaf
            ? new[] { new Vector3(0f, 0f, -0.5f), new Vector3(-0.27f, 0.09f, 0f), new Vector3(0.27f, 0.09f, 0f), new Vector3(0f, 0f, 0.5f) }
            : new[] { new Vector3(-0.2f, -0.1f, -0.5f), new Vector3(0.24f, -0.08f, -0.35f), new Vector3(0.05f, 0.14f, -0.3f), new Vector3(0.02f, 0f, 0.6f) };
        int[] corners = leaf ? new[] { 0, 1, 3, 0, 3, 2 } : new[] { 0, 2, 1, 0, 1, 3, 1, 2, 3, 2, 0, 3 };
        mesh = new Mesh { vertices = corners.Select(i => p[i]).ToArray(), triangles = Enumerable.Range(0, corners.Length).ToArray() };
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---- Trees and logs ----

    internal static int SetupWood()
    {
        Texture2D palette = new Texture2D(2, 2);
        palette.LoadImage(File.ReadAllBytes(PalettePath));
        int count = 0;
        foreach (string path in Directory.GetFiles(KitPrefabBuilder.PrefabFolder, "*.prefab").Select(p => p.Replace('\\', '/')))
        {
            string name = Path.GetFileNameWithoutExtension(path);
            bool tree = WindSetup.IsTree(name);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!tree && !name.StartsWith("SM_Log") && !name.StartsWith("SM_Stump") || prefab.GetComponentInChildren<Collider>() == null) continue;
            count++;

            Mesh mesh = prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
            ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh));
            if (!importer.isReadable) // the marks are fitted onto the bark while playing
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            using PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(path);
            GameObject target = scope.prefabContentsRoot.GetComponentInChildren<MeshFilter>().gameObject;
            Choppable wood = target.GetComponent<Choppable>();
            if (wood == null) wood = target.AddComponent<Choppable>();
            wood.isTree = tree;
            wood.barkRadius = name.StartsWith("SM_OakBig") ? 2.4f : 0.65f;
            wood.needles = name.Contains("Pine") || name.Contains("Fir") || name.Contains("Spruce");
            if (tree) FindLeaves(target.GetComponent<MeshFilter>().sharedMesh, palette, wood);
        }
        Object.DestroyImmediate(palette);
        return count;
    }

    // Leaves are everything green: the mean color, where they begin and how wide the tree is there.
    private static void FindLeaves(Mesh mesh, Texture2D palette, Choppable wood)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] uv = mesh.uv;
        Dictionary<Color, int> colors = new Dictionary<Color, int>();
        float low = float.MaxValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            Color color = palette.GetPixelBilinear(uv[i].x, uv[i].y);
            Color.RGBToHSV(color, out float hue, out float strong, out _);
            if (hue < 0.16f || hue > 0.55f || strong < 0.15f) continue;
            colors[color] = colors.TryGetValue(color, out int n) ? n + 1 : 1;
            low = Mathf.Min(low, vertices[i].y);
        }
        if (colors.Count == 0)
        {
            wood.leafColor = Color.clear;
            return;
        }
        wood.leafColor = colors.OrderByDescending(c => c.Value).First().Key;
        wood.crownHeight = low;
        wood.crownRadius = Mathf.Min(mesh.bounds.extents.x, 2f);
    }

    private static int FreeLogs()
    {
        int count = 0;
        foreach (Choppable wood in Object.FindObjectsByType<Choppable>(FindObjectsInactive.Include))
        {
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(wood.gameObject);
            if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
            GameObjectUtility.SetStaticEditorFlags(wood.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
            EditorSceneManager.MarkSceneDirty(wood.gameObject.scene);
            count++;
        }
        return count;
    }
}
