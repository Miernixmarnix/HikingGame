using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Gives the night scene its look: hardly any color, trees that turn into silhouettes, and thick fog
// that drifts by and swallows everything further away. Safe to run again; it then sets every value
// back to the ones below. Restore Old Night Look puts everything back as it was.
//
// The day scene is never touched: the color grading, the fog and the sky are separate files.
public static class NightMoodSetup
{
    private const string ObjectName = "NightMood";
    private const string ProfilePath = "Assets/Settings/NightMoodProfile.asset";
    private const string FogMaterialPath = "Assets/Materials/M_NightFog.mat";
    private const string FogMeshPath = "Assets/Models/ScreenTriangle.asset";
    private const string NoisePath = "Assets/Textures/T_FogNoise.asset";
    private const int NoiseSize = 32;

    [MenuItem("Trailhead/Setup Night Mood")]
    public static void Setup()
    {
        if (!FindParts(out Light moon, out DistantScenery scenery, out Volume volume)) return;

        NightMood mood = Object.FindAnyObjectByType<NightMood>(FindObjectsInactive.Include);
        if (mood == null)
        {
            GameObject created = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(created, "Setup Night Mood");
            mood = created.AddComponent<NightMood>();
            mood.oldLook = DayMoodSetup.Capture(moon, scenery, volume);
            mood.oldStars = scenery.stars;
        }

        Undo.RecordObjects(new Object[] { moon, moon.transform, scenery, volume }, "Setup Night Mood");
        moon.useColorTemperature = false;
        moon.color = new Color(0.72f, 0.8f, 0.84f);
        moon.intensity = 1f;
        RenderSettings.ambientIntensity = 1.2f;

        // An overcast sky in the color of the fog, a little lighter than the trees in front of it.
        scenery.fogColor = new Color(0.355f, 0.378f, 0.37f);
        scenery.fogAmount = 0.014f;
        scenery.valleyFogAmount = 0.028f;
        scenery.skyTopColor = new Color(0.165f, 0.18f, 0.19f);
        scenery.skyHorizonColor = new Color(0.365f, 0.388f, 0.38f);
        scenery.horizonGlowHeight = 0.4f;
        scenery.sunColor = new Color(0.3f, 0.32f, 0.32f);
        scenery.mountainColor = new Color(0.23f, 0.248f, 0.248f);
        scenery.stars = 0f;
        scenery.Apply();

        volume.sharedProfile = BuildProfile();
        BuildFog(mood.gameObject);

        DayMoodSetup.Finish(moon, scenery, volume);
        Debug.Log("[Mood] The foggy night look is ready. Save the scene to keep it.");
    }

    [MenuItem("Trailhead/Restore Old Night Look")]
    public static void Restore()
    {
        if (!FindParts(out Light moon, out DistantScenery scenery, out Volume volume)) return;

        NightMood mood = Object.FindAnyObjectByType<NightMood>(FindObjectsInactive.Include);
        if (mood == null)
        {
            Debug.Log("[Mood] This scene already has its old look.");
            return;
        }

        Undo.RecordObjects(new Object[] { moon, moon.transform, scenery, volume }, "Restore Old Night Look");
        scenery.stars = mood.oldStars;
        DayMoodSetup.PutBack(mood.oldLook, moon, scenery, volume);
        Undo.DestroyObjectImmediate(mood.gameObject);
        DayMoodSetup.Finish(moon, scenery, volume);
        Debug.Log("[Mood] The old night look is back. Save the scene to keep it.");
    }

    private static bool FindParts(out Light moon, out DistantScenery scenery, out Volume volume)
    {
        moon = RenderSettings.sun;
        scenery = Object.FindAnyObjectByType<DistantScenery>();
        volume = Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude).Where(v => v.isGlobal).OrderBy(v => v.priority).FirstOrDefault();

        string problem = null;
        if (EditorApplication.isPlaying) problem = "Stop Play mode first.";
        else if (Object.FindAnyObjectByType<WakeUpSequence>() == null) problem = "This is only for the night scene. Open NightHikingScene first.";
        else if (moon == null || scenery == null || volume == null) problem = "Needs a Directional Light, a DistantScenery and a global Volume in the scene.";
        if (problem != null) Debug.LogError($"[Mood] {problem}");
        return problem == null;
    }

    private static VolumeProfile BuildProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        DayMoodSetup.Effect<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);

        Bloom bloom = DayMoodSetup.Effect<Bloom>(profile);
        bloom.threshold.Override(0.8f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.75f);

        Vignette vignette = DayMoodSetup.Effect<Vignette>(profile);
        vignette.intensity.Override(0.4f);
        vignette.smoothness.Override(0.5f);
        vignette.color.Override(Color.black);

        ColorAdjustments colors = DayMoodSetup.Effect<ColorAdjustments>(profile);
        colors.postExposure.Override(0.3f);
        colors.contrast.Override(28f);
        colors.saturation.Override(-45f);
        colors.colorFilter.Override(new Color(1f, 0.99f, 0.94f));

        // To turn the grain off, untick Film Grain in the NightMoodProfile file.
        FilmGrain grain = DayMoodSetup.Effect<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium1);
        grain.intensity.Override(0.3f);
        grain.response.Override(0.7f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
        return profile;
    }

    // ------------------------------------------------------------------
    // The drifting fog
    // ------------------------------------------------------------------
    private static void BuildFog(GameObject holder)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(FogMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Trailhead/Night Fog"));
            AssetDatabase.CreateAsset(material, FogMaterialPath);
        }
        material.SetTexture("_Noise", BuildNoise());
        material.SetFloat("_Density", 0.042f);
        material.SetFloat("_Patchiness", 0.7f);
        material.SetFloat("_PatchSize", 26f);
        material.SetFloat("_Ceiling", 14f);
        material.SetFloat("_Moonlight", 0.25f);
        material.SetFloat("_Bands", 22f);
        material.SetFloat("_Reach", 70f);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);

        MeshFilter filter = holder.GetComponent<MeshFilter>();
        if (filter == null) filter = holder.AddComponent<MeshFilter>();
        filter.sharedMesh = BuildTriangle();
        MeshRenderer renderer = holder.GetComponent<MeshRenderer>();
        if (renderer == null) renderer = holder.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // Covers the whole screen; the huge bounds keep it from ever being skipped.
    private static Mesh BuildTriangle()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(FogMeshPath);
        if (mesh != null) return mesh;
        mesh = new Mesh
        {
            name = "ScreenTriangle",
            vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 3f), new Vector3(3f, -1f) },
            triangles = new[] { 0, 1, 2 },
            bounds = new Bounds(Vector3.zero, Vector3.one * 10000f),
        };
        AssetDatabase.CreateAsset(mesh, FogMeshPath);
        return mesh;
    }

    // Soft random blobs that repeat without a seam.
    private static Texture3D BuildNoise()
    {
        Texture3D noise = AssetDatabase.LoadAssetAtPath<Texture3D>(NoisePath);
        if (noise != null) return noise;

        const int Cells = 8;
        System.Random random = new System.Random(4);
        float[,,] corners = new float[Cells, Cells, Cells];
        for (int x = 0; x < Cells; x++) for (int y = 0; y < Cells; y++) for (int z = 0; z < Cells; z++) corners[x, y, z] = (float)random.NextDouble();

        byte[] values = new byte[NoiseSize * NoiseSize * NoiseSize];
        for (int i = 0; i < values.Length; i++)
        {
            Vector3 p = new Vector3(i % NoiseSize, i / NoiseSize % NoiseSize, i / (NoiseSize * NoiseSize)) * ((float)Cells / NoiseSize);
            Vector3Int cell = Vector3Int.FloorToInt(p);
            Vector3 t = p - cell;
            float sum = 0f;
            for (int c = 0; c < 8; c++)
            {
                int dx = c & 1, dy = c >> 1 & 1, dz = c >> 2;
                float weight = Mathf.SmoothStep(0f, 1f, dx == 1 ? t.x : 1f - t.x) * Mathf.SmoothStep(0f, 1f, dy == 1 ? t.y : 1f - t.y) * Mathf.SmoothStep(0f, 1f, dz == 1 ? t.z : 1f - t.z);
                sum += weight * corners[(cell.x + dx) % Cells, (cell.y + dy) % Cells, (cell.z + dz) % Cells];
            }
            values[i] = (byte)(sum * 255f);
        }
        noise = new Texture3D(NoiseSize, NoiseSize, NoiseSize, TextureFormat.R8, false) { name = "T_FogNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
        noise.SetPixelData(values, 0);
        noise.Apply(false);
        AssetDatabase.CreateAsset(noise, NoisePath);
        return noise;
    }
}
