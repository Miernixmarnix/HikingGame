using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds light rain showers to the day scene. Safe to run again: it keeps the settings on the Rain
// object. The story night stays dry, because that scene has no day and night cycle.
public static class RainSetup
{
    private const string ObjectName = "Rain", MaterialPath = "Assets/Materials/M_Rain.mat", ShaderName = "Trailhead/Rain";
    private const string SoundPath = "Assets/Audio/Ambience/Rain/SoftRain.wav";

    [MenuItem("Trailhead/Setup Rain")]
    public static void Setup()
    {
        DayNightCycle cycle = Object.FindAnyObjectByType<DayNightCycle>(FindObjectsInactive.Include);
        Shader shader = Shader.Find(ShaderName);
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath);
        if (EditorApplication.isPlaying || cycle == null || shader == null || clip == null)
        {
            Debug.LogError($"[Rain] Stop Play mode first, and open the day scene with the day and night cycle (Trailhead > Setup Day Night Cycle). Also needs '{SoundPath}'.");
            return;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        Rain rain = Object.FindAnyObjectByType<Rain>(FindObjectsInactive.Include);
        if (rain == null)
        {
            rain = new GameObject(ObjectName).AddComponent<Rain>();
            Undo.RegisterCreatedObjectUndo(rain.gameObject, "Setup Rain");
        }
        AudioSource sound = rain.GetComponent<AudioSource>();
        if (sound == null) sound = Undo.AddComponent<AudioSource>(rain.gameObject);
        Undo.RecordObject(sound, "Setup Rain");
        sound.clip = clip;
        sound.loop = true;
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        sound.volume = 0f;

        Undo.RecordObject(rain, "Setup Rain");
        rain.dayNight = cycle;
        rain.sound = sound;
        rain.material = material;
        EditorSceneManager.MarkSceneDirty(rain.gameObject.scene);
        Debug.Log("[Rain] Ready. To test it, press Play, select the Rain object and click Start Shower Now. Save the scene to keep it.");
    }

    [MenuItem("Trailhead/Remove Rain")]
    public static void Remove()
    {
        Rain rain = Object.FindAnyObjectByType<Rain>(FindObjectsInactive.Include);
        if (EditorApplication.isPlaying || rain == null)
        {
            Debug.LogError("[Rain] Stop Play mode first, and open a scene that has rain.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(rain.gameObject.scene);
        Undo.DestroyObjectImmediate(rain.gameObject);
    }
}

[CustomEditor(typeof(Rain))]
public class RainEditor : Editor
{
    public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        Rain rain = (Rain)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
        {
            if (GUILayout.Button("Start Shower Now")) rain.StartShower();
            if (GUILayout.Button("Stop Rain")) rain.StopNow();
        }
        EditorGUILayout.HelpBox(EditorApplication.isPlaying ? $"Rain now: {rain.Amount:P0}" : "Press Play to test a shower.", MessageType.None);
    }
}
