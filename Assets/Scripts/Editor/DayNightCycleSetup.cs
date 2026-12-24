using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Adds the day and night cycle to the day scene. Safe to run again: it repairs missing parts and
// keeps the values set in the Inspector. The golden morning look stays where it was, in the
// Directional Light, DistantScenery and the Global Volume.
//
// The night scene of the story is never touched.
public static class DayNightCycleSetup
{
    private const string ObjectName = "DayNightCycle";
    private const string MiddayPath = "Assets/Settings/DayCycleMiddayProfile.asset";
    private const string NightPath = "Assets/Settings/DayCycleNightProfile.asset";

    [MenuItem("Trailhead/Setup Day Night Cycle")]
    public static void Setup()
    {
        DayNightPreview.Stop();
        if (!DayMoodSetup.FindParts(out Light sun, out DistantScenery scenery, out Volume volume)) return;

        DayNightCycle cycle = Object.FindAnyObjectByType<DayNightCycle>(FindObjectsInactive.Include);
        if (cycle == null)
        {
            GameObject created = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(created, "Setup Day Night Cycle");
            cycle = created.AddComponent<DayNightCycle>();
        }

        Undo.RecordObject(cycle, "Setup Day Night Cycle");
        cycle.sun = sun;
        cycle.scenery = scenery;
        cycle.insects = Object.FindAnyObjectByType<Insects>(FindObjectsInactive.Include);
        DayMood mood = Object.FindAnyObjectByType<DayMood>(FindObjectsInactive.Include);
        Transform shafts = mood != null ? mood.transform.Find("Light Shafts") : null;
        cycle.lightShafts = shafts != null ? shafts.GetComponent<MeshRenderer>() : null;
        cycle.middayGrading = GetGrading(cycle.transform, "Midday Grading", GetMiddayProfile(), volume.priority + 1f);
        cycle.nightGrading = GetGrading(cycle.transform, "Night Grading", GetNightProfile(), volume.priority + 2f);

        EditorUtility.SetDirty(cycle);
        EditorSceneManager.MarkSceneDirty(cycle.gameObject.scene);
        Selection.activeGameObject = cycle.gameObject;
        Debug.Log("[Day and night] Ready. The lengths and looks are in the Inspector, with a slider to look at any hour. Save the scene to keep it.", cycle);
    }

    [MenuItem("Trailhead/Remove Day Night Cycle")]
    public static void Remove()
    {
        DayNightPreview.Stop();
        DayNightCycle cycle = Object.FindAnyObjectByType<DayNightCycle>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || cycle == null)
        {
            Debug.LogError("[Day and night] Stop Play mode first, and open a scene that has the cycle.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(cycle.gameObject.scene);
        Undo.DestroyObjectImmediate(cycle.gameObject);
        Debug.Log("[Day and night] It is always morning again. Save the scene to keep it that way.");
    }

    private static Volume GetGrading(Transform parent, string name, VolumeProfile profile, float priority)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(child.gameObject, "Setup Day Night Cycle");
            child.SetParent(parent, false);
        }
        Volume volume = child.GetComponent<Volume>();
        if (volume == null) volume = Undo.AddComponent<Volume>(child.gameObject);
        Undo.RecordObject(volume, "Setup Day Night Cycle");
        volume.isGlobal = true;
        volume.priority = priority;
        volume.weight = 0f; // the cycle turns it up while playing
        volume.sharedProfile = profile;
        return volume;
    }

    private static VolumeProfile GetMiddayProfile() => GetProfile(MiddayPath, profile =>
    {
        Bloom bloom = DayMoodSetup.Effect<Bloom>(profile);
        bloom.threshold.Override(1f);
        bloom.intensity.Override(0.25f);
        bloom.tint.Override(Color.white);

        DayMoodSetup.Effect<Vignette>(profile).intensity.Override(0.2f);

        ColorAdjustments colors = DayMoodSetup.Effect<ColorAdjustments>(profile);
        colors.postExposure.Override(0.2f);
        colors.contrast.Override(8f);
        colors.saturation.Override(4f);
        colors.colorFilter.Override(Color.white);

        SplitToning split = DayMoodSetup.Effect<SplitToning>(profile);
        split.shadows.Override(new Color(0.48f, 0.5f, 0.54f));
        split.highlights.Override(new Color(0.52f, 0.51f, 0.48f));
    });

    private static VolumeProfile GetNightProfile() => GetProfile(NightPath, profile =>
    {
        Bloom bloom = DayMoodSetup.Effect<Bloom>(profile);
        bloom.threshold.Override(0.8f);
        bloom.intensity.Override(0.35f);
        bloom.tint.Override(new Color(0.8f, 0.88f, 1f));

        Vignette vignette = DayMoodSetup.Effect<Vignette>(profile);
        vignette.intensity.Override(0.24f);
        vignette.color.Override(new Color(0.02f, 0.03f, 0.08f));

        ColorAdjustments colors = DayMoodSetup.Effect<ColorAdjustments>(profile);
        colors.postExposure.Override(0.55f);
        colors.contrast.Override(6f);
        colors.saturation.Override(-14f);
        colors.colorFilter.Override(new Color(0.94f, 0.97f, 1f));

        SplitToning split = DayMoodSetup.Effect<SplitToning>(profile);
        split.shadows.Override(new Color(0.46f, 0.49f, 0.56f));
        split.highlights.Override(new Color(0.5f, 0.5f, 0.5f));
    });

    private static VolumeProfile GetProfile(string path, System.Action<VolumeProfile> fill)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        fill(profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
        return profile;
    }
}

// Shows another hour in the Editor without changing the scene: everything is put back before saving,
// before Play, and when another object is selected.
[InitializeOnLoad]
public static class DayNightPreview
{
    private static DayNightCycle shown;

    static DayNightPreview()
    {
        EditorSceneManager.sceneSaving += (_, _) => Stop();
        EditorSceneManager.sceneClosing += (_, _) => Stop();
        AssemblyReloadEvents.beforeAssemblyReload += Stop;
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingEditMode) Stop(); };
    }

    public static bool IsOn(DayNightCycle cycle) => shown == cycle && shown != null;

    public static void Show(DayNightCycle cycle, float hour)
    {
        if (EditorApplication.isPlaying || cycle.sun == null || cycle.scenery == null) return;
        if (shown != cycle) Stop();
        shown = cycle;
        cycle.StartShowing();
        cycle.Hour = hour;
        cycle.Show();
        SceneView.RepaintAll();
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    public static void Stop()
    {
        if (shown != null && !EditorApplication.isPlaying) shown.StopShowing();
        shown = null;
        SceneView.RepaintAll();
    }
}

[CustomEditor(typeof(DayNightCycle))]
public class DayNightCycleEditor : Editor
{
    private float hour = 12f;

    private void OnDisable()
    {
        if (!EditorApplication.isPlaying) DayNightPreview.Stop();
    }

    public override void OnInspectorGUI()
    {
        DayNightCycle cycle = (DayNightCycle)target;
        EditorGUILayout.LabelField("Time Of Day", EditorStyles.boldLabel);
        if (EditorApplication.isPlaying)
        {
            float now = EditorGUILayout.Slider(new GUIContent("Hour Now", "6 = sunrise, 12 = noon, 18 = sunset, 0 = midnight."), cycle.Hour, 0f, 23.99f);
            if (!Mathf.Approximately(now, cycle.Hour)) cycle.Hour = now;
            Repaint();
        }
        else
        {
            EditorGUI.BeginChangeCheck();
            hour = EditorGUILayout.Slider(new GUIContent("Preview Hour", "Only to look. 6 = sunrise, 12 = noon, 18 = sunset, 0 = midnight."), hour, 0f, 23.99f);
            if (EditorGUI.EndChangeCheck()) DayNightPreview.Show(cycle, hour);
            using (new EditorGUI.DisabledScope(!DayNightPreview.IsOn(cycle)))
            {
                if (GUILayout.Button("Stop Preview")) DayNightPreview.Stop();
            }
        }
        EditorGUILayout.Space();

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        // A changed noon height or look should be visible right away.
        if (EditorGUI.EndChangeCheck() && DayNightPreview.IsOn(cycle))
        {
            DayNightPreview.Stop();
            DayNightPreview.Show(cycle, hour);
        }
    }
}
