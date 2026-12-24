using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Gives the day scene its warm, late-afternoon look: a low golden sun, soft fog in the forest, light
// shafts between the trees and color grading. Safe to run again; it then sets every value back to
// the ones below. Restore Old Day Look puts everything back as it was before the first run.
//
// The night scene is never touched: the color grading is a separate profile, and the sun, sky and
// fog belong to the scene itself.
public static class DayMoodSetup
{
    private const string ObjectName = "DayMood";
    private const string ProfilePath = "Assets/Settings/DayMoodProfile.asset";
    private const string ShaftMaterialPath = "Assets/Materials/M_LightShaft.mat";
    private const string ShaftMeshPath = "Assets/Models/Trail/LightShafts.asset";

    // Sun. It stands in the south-west, so it lights the trail from behind the hiker.
    private const float SunAzimuth = 226f, SunHeight = 17f, SunIntensity = 4.6f;
    private static readonly Color SunLight = new Color(1f, 0.78f, 0.52f);
    private const float Ambient = 1.3f;

    // Light shafts
    private const int Seed = 11;
    private const float ShaftTilt = 34f;      // steeper than the sun itself, or they lie almost flat
    private const float ShaftSpacing = 6f;
    private const float TreeDistance = 8f;
    private const int TreesNeeded = 3;

    [MenuItem("Trailhead/Setup Day Mood")]
    public static void Setup()
    {
        if (!FindParts(out Light sun, out DistantScenery scenery, out Volume volume)) return;

        DayMood mood = Object.FindAnyObjectByType<DayMood>(FindObjectsInactive.Include);
        if (mood == null)
        {
            GameObject created = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(created, "Setup Day Mood");
            mood = created.AddComponent<DayMood>();
            mood.oldLook = Capture(sun, scenery, volume);
        }

        Undo.RecordObjects(new Object[] { sun, sun.transform, scenery, volume }, "Setup Day Mood");
        sun.transform.rotation = Quaternion.Euler(SunHeight, SunAzimuth - 180f, 0f);
        sun.useColorTemperature = false;
        sun.color = SunLight;
        sun.intensity = SunIntensity;
        RenderSettings.ambientIntensity = Ambient;

        scenery.fogColor = new Color(0.66f, 0.55f, 0.56f);
        scenery.fogAmount = 0.0024f;
        scenery.valleyFogAmount = 0.009f;
        scenery.skyTopColor = new Color(0.36f, 0.5f, 0.66f);
        scenery.skyHorizonColor = new Color(1f, 0.68f, 0.4f);
        scenery.horizonGlowHeight = 0.2f;
        scenery.sunColor = new Color(1f, 0.8f, 0.55f);
        scenery.mountainColor = new Color(0.38f, 0.36f, 0.5f);
        scenery.Apply();

        volume.sharedProfile = BuildProfile();
        int shafts = BuildShafts(mood.transform);

        Finish(sun, scenery, volume);
        Debug.Log($"[Mood] The warm day look is ready, with {shafts} light shafts. Save the scene to keep it.");
    }

    [MenuItem("Trailhead/Restore Old Day Look")]
    public static void Restore()
    {
        if (!FindParts(out Light sun, out DistantScenery scenery, out Volume volume)) return;

        DayMood mood = Object.FindAnyObjectByType<DayMood>(FindObjectsInactive.Include);
        if (mood == null)
        {
            Debug.Log("[Mood] This scene already has its old look.");
            return;
        }

        Undo.RecordObjects(new Object[] { sun, sun.transform, scenery, volume }, "Restore Old Day Look");
        PutBack(mood.oldLook, sun, scenery, volume);
        Undo.DestroyObjectImmediate(mood.gameObject);
        Finish(sun, scenery, volume);
        Debug.Log("[Mood] The old day look is back. Save the scene to keep it.");
    }

    internal static void PutBack(DayMood.Look old, Light sun, DistantScenery scenery, Volume volume)
    {
        sun.transform.rotation = old.sunRotation;
        sun.color = old.sunLight;
        sun.useColorTemperature = old.usesTemperature;
        sun.colorTemperature = old.temperature;
        sun.intensity = old.sunIntensity;
        RenderSettings.ambientIntensity = old.ambientIntensity;

        scenery.fogColor = old.fogColor;
        scenery.fogAmount = old.fogAmount;
        scenery.valleyFogAmount = old.valleyFogAmount;
        scenery.skyTopColor = old.skyTop;
        scenery.skyHorizonColor = old.skyHorizon;
        scenery.sunColor = old.skySun;
        scenery.mountainColor = old.mountains;
        scenery.horizonGlowHeight = old.horizonGlowHeight;
        scenery.Apply();

        volume.sharedProfile = old.profile;
    }

    internal static bool FindParts(out Light sun, out DistantScenery scenery, out Volume volume)
    {
        sun = RenderSettings.sun;
        scenery = Object.FindAnyObjectByType<DistantScenery>();
        volume = Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude).Where(v => v.isGlobal).OrderBy(v => v.priority).FirstOrDefault();

        string problem = null;
        if (EditorApplication.isPlaying) problem = "Stop Play mode first.";
        else if (Object.FindAnyObjectByType<WakeUpSequence>() != null) problem = "This is the night scene. The day look is only for the day scene.";
        else if (sun == null || scenery == null || volume == null) problem = "Needs a Directional Light, a DistantScenery and a global Volume in the scene.";
        if (problem != null) Debug.LogError($"[Mood] {problem}");
        return problem == null;
    }

    internal static DayMood.Look Capture(Light sun, DistantScenery scenery, Volume volume) => new DayMood.Look
    {
        sunRotation = sun.transform.rotation, sunLight = sun.color, usesTemperature = sun.useColorTemperature,
        temperature = sun.colorTemperature, sunIntensity = sun.intensity, ambientIntensity = RenderSettings.ambientIntensity,
        fogColor = scenery.fogColor, fogAmount = scenery.fogAmount, valleyFogAmount = scenery.valleyFogAmount,
        skyTop = scenery.skyTopColor, skyHorizon = scenery.skyHorizonColor, skySun = scenery.sunColor,
        mountains = scenery.mountainColor, horizonGlowHeight = scenery.horizonGlowHeight, profile = volume.sharedProfile,
    };

    internal static void Finish(Light sun, DistantScenery scenery, Volume volume)
    {
        foreach (Object changed in new Object[] { sun, sun.transform, scenery, volume }) PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
        EditorUtility.SetDirty(scenery.skyMaterial);
        AssetDatabase.SaveAssetIfDirty(scenery.skyMaterial);
        EditorSceneManager.MarkSceneDirty(scenery.gameObject.scene);
    }

    // ------------------------------------------------------------------
    // Color grading
    // ------------------------------------------------------------------
    private static VolumeProfile BuildProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        Effect<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);

        Bloom bloom = Effect<Bloom>(profile);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.45f);
        bloom.scatter.Override(0.68f);
        bloom.tint.Override(new Color(1f, 0.88f, 0.74f));

        Vignette vignette = Effect<Vignette>(profile);
        vignette.intensity.Override(0.25f);
        vignette.smoothness.Override(0.45f);
        vignette.color.Override(new Color(0.12f, 0.06f, 0.08f));

        ColorAdjustments colors = Effect<ColorAdjustments>(profile);
        colors.postExposure.Override(0.35f);
        colors.contrast.Override(10f);
        colors.saturation.Override(6f);
        colors.colorFilter.Override(new Color(1f, 0.97f, 0.93f));

        // Cool shadows against warm light.
        SplitToning split = Effect<SplitToning>(profile);
        split.shadows.Override(new Color(0.42f, 0.46f, 0.6f));
        split.highlights.Override(new Color(0.62f, 0.53f, 0.43f));
        split.balance.Override(0f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
        return profile;
    }

    internal static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T effect)) return effect;
        effect = profile.Add<T>();
        effect.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(effect, profile);
        return effect;
    }

    // ------------------------------------------------------------------
    // Light shafts, in the forest along both paths and around the start
    // ------------------------------------------------------------------
    private static int BuildShafts(Transform parent)
    {
        Transform old = parent.Find("Light Shafts");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        List<Vector3> places = FindShaftPlaces();
        System.Random random = new System.Random(Seed);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        List<Vector3> points = new List<Vector3>(), axes = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>(), extras = new List<Vector2>();
        List<int> triangles = new List<int>();
        Vector3 axis = Quaternion.Euler(-ShaftTilt, SunAzimuth, 0f) * Vector3.forward;
        foreach (Vector3 place in places)
        {
            // Two or three narrow beams next to each other look more natural than a wide one.
            int beams = random.Next(2, 4);
            for (int b = 0; b < beams; b++)
            {
                Vector3 foot = place + new Vector3(Range(-1.6f, 1.6f), -0.6f, Range(-1.6f, 1.6f));
                Vector3 top = foot + axis * Range(11f, 16f);
                Vector2 extra = new Vector2(Range(0.25f, 0.85f), (float)random.NextDouble());
                int first = points.Count;
                for (int i = 0; i < 4; i++)
                {
                    points.Add(i < 2 ? foot : top);
                    axes.Add(axis);
                    uvs.Add(new Vector2(i % 2, i / 2));
                    extras.Add(extra);
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ShaftMeshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = "LightShafts" };
            AssetDatabase.CreateAsset(mesh, ShaftMeshPath);
        }
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetNormals(axes);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, extras);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);

        Material material = AssetDatabase.LoadAssetAtPath<Material>(ShaftMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Trailhead/Light Shaft"));
            AssetDatabase.CreateAsset(material, ShaftMaterialPath);
        }

        GameObject shafts = new GameObject("Light Shafts", typeof(MeshFilter), typeof(MeshRenderer));
        shafts.transform.SetParent(parent, false);
        shafts.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shafts.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return places.Count;
    }

    private static List<Vector3> FindShaftPlaces()
    {
        List<Vector3> trees = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
            .Where(r => r.name.StartsWith("SM_") && r.bounds.size.y > 4.5f).Select(r => r.transform.position).ToList();

        List<Vector3> paths = new List<Vector3>();
        TrailOutput trail = Object.FindAnyObjectByType<TrailOutput>();
        if (trail != null) paths.AddRange(trail.route);
        StartForestOutput forest = Object.FindAnyObjectByType<StartForestOutput>();
        if (forest != null) paths.AddRange(forest.backPath);
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        if (player != null) for (int i = 0; i < 40; i++) paths.Add(player.transform.position);

        System.Random random = new System.Random(Seed);
        List<Vector3> places = new List<Vector3>();
        Physics.SyncTransforms();
        foreach (Vector3 near in paths)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f, distance = 3f + (float)random.NextDouble() * 17f;
            Vector3 p = near + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            if (!Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out RaycastHit hit, 400f, LayerMask.GetMask("Ground"))) continue;
            if (places.Any(o => (o - hit.point).sqrMagnitude < ShaftSpacing * ShaftSpacing)) continue;
            if (trees.Count(t => (t - hit.point).sqrMagnitude < TreeDistance * TreeDistance) >= TreesNeeded) places.Add(hit.point);
        }
        return places;
    }
}
