using System.Linq;
using UnityEditor;
using UnityEngine;

// Gives the lighter its lid and flame. It changes prefabs, so both scenes change at once. Safe to run
// again: numbers you changed in the Inspector are kept.
public static class ItemActionSetup
{
    private const string SoundFolder = "Assets/Audio/Items";
    private const string FlameMaterialPath = "Assets/Materials/M_Flame.mat";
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
        Debug.Log("[Items] The lighter works, in both scenes.");
    }

    private static void SetupLighter(GameObject root)
    {
        Renderer body = root.GetComponentsInChildren<Renderer>(true).First(r => r.name == "SM_Lighter_A");
        Transform lid = AddModel(root, "SM_LighterLid_A", new Vector3(-0.085f, 0.05f, 0f), body.sharedMaterial);
        Transform flame = AddModel(root, "SM_Flame_A", new Vector3(0.012f, 0.106f, 0f), FlameMaterial());

        Light light = AddLight(root, "Flame Light");
        Light bodyLight = AddLight(root, "Body Light");
        bodyLight.range = 0.8f;

        // So close to the flame the lighter itself would turn white.
        body.renderingLayerMask = lid.GetComponent<Renderer>().renderingLayerMask = NotByFlame;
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
        root.GetComponent<ThrowableItem>().useHelp = "Left mouse to open or close";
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

    private static Material FlameMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(FlameMaterialPath);
        if (material != null) return material;
        material = new Material(Shader.Find("Trailhead/Flame"));
        AssetDatabase.CreateAsset(material, FlameMaterialPath);
        return material;
    }
}
