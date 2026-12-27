using UnityEditor;
using UnityEngine;

// Trailhead > Start Of The Hike shows the settings of the black opening, the car, the yawn and the line to the backpack.
public static class HikeStartSetup
{
    private const string SettingsPath = "Assets/Resources/Start Of The Hike.asset";

    [MenuItem("Trailhead/Start Of The Hike")]
    private static void Open()
    {
        Selection.activeObject = MakeSettings();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    // Made once. After that it belongs to whoever changes it.
    internal static HikeStartSettings MakeSettings()
    {
        HikeStartSettings settings = AssetDatabase.LoadAssetAtPath<HikeStartSettings>(SettingsPath);
        if (settings != null) return settings;
        AudioClip Sound(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Car/{name}.wav");
        settings = ScriptableObject.CreateInstance<HikeStartSettings>();
        settings.engine = Sound("Engine Stops");
        settings.doorOpens = Sound("Door Opens");
        settings.doorCloses = Sound("Door Closes");
        AssetDatabase.CreateAsset(settings, SettingsPath);
        return settings;
    }
}
