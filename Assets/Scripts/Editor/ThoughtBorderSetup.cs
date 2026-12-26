using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Trailhead > Add Thought Border puts one in the open scene, in the middle of the Scene view: a border where the player stops
// by themselves and thinks something. Turn it so its blue arrow points to where they can't go. The texts, the voice
// recordings and the sizes of all of them are in Assets/Prefabs/Story/ThoughtBorder.prefab; one in a scene can have its own.
public static class ThoughtBorderSetup
{
    private const string PrefabPath = "Assets/Prefabs/Story/ThoughtBorder.prefab";

    // Made once. After that it belongs to whoever changes it.
    internal static GameObject Prefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab != null) return prefab;
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        AssetDatabase.Refresh();
        GameObject made = new GameObject("ThoughtBorder");
        ThoughtBorder border = made.AddComponent<ThoughtBorder>();
        border.lines = new[] { Line("I don't think that's where the hiking trail would be.", "NotWhereTheTrailWouldBe 1"), Line("I don't think that's where the hiking trail would be.", "NotWhereTheTrailWouldBe 2") };
        // Only heard with a line that has no recording.
        border.humphs = AssetDatabase.FindAssets("Humph t:AudioClip", new[] { "Assets/Audio/Thoughts" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        prefab = PrefabUtility.SaveAsPrefabAsset(made, PrefabPath);
        Object.DestroyImmediate(made);
        return prefab;
    }

    internal static AudioClip Recording(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Voice/{name}.wav");
    internal static ThoughtBorder.Line Line(string text, string recording) => new ThoughtBorder.Line { text = text, voice = Recording(recording) };

    // The yawns and the breaths, for every scene. Made once too.
    internal static void MakeVoice()
    {
        const string path = "Assets/Resources/Player Voice.asset";
        if (AssetDatabase.LoadAssetAtPath<PlayerVoice>(path) != null) return;
        PlayerVoice voice = ScriptableObject.CreateInstance<PlayerVoice>();
        voice.yawns = new[] { Recording("Yawn 1"), Recording("Yawn 2") };
        voice.breathIn = new[] { Recording("Breath In 1") };
        voice.breathOut = new[] { Recording("Breath Out 1") };
        voice.jumps = new[] { Recording("Jump 1"), Recording("Jump 2"), Recording("Jump 3"), Recording("Jump 4"), Recording("Jump 5") };
        AssetDatabase.CreateAsset(voice, path);
    }

    [MenuItem("Trailhead/Add Thought Border")]
    private static void Add()
    {
        GameObject border = (GameObject)PrefabUtility.InstantiatePrefab(Prefab());
        Undo.RegisterCreatedObjectUndo(border, "Add Thought Border");
        SceneView view = SceneView.lastActiveSceneView;
        if (view != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(view.camera.transform.forward, Vector3.up);
            border.transform.SetPositionAndRotation(view.pivot, forward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(forward) : Quaternion.identity);
            if (Physics.Raycast(view.pivot + Vector3.up * 20f, Vector3.down, out RaycastHit ground, 60f, LayerMask.GetMask("Ground"))) border.transform.position = ground.point;
        }
        Selection.activeGameObject = border;
    }
}
