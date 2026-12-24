using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the jump and landing sounds to the player, in the day and the night scene. Safe to run again:
// it keeps every setting, and it never replaces sounds that are already in the lists.
public static class JumpSoundSetup
{
    private const string ObjectName = "Jump Sounds";
    private const string VoiceFolder = "Assets/Audio/Jump/Oomph", ThudFolder = "Assets/Audio/Jump/Thud", StepFolder = "Assets/Audio/Footsteps";

    [MenuItem("Trailhead/Setup Jump Sounds")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        FootstepSystem footsteps = player != null ? player.GetComponent<FootstepSystem>() : null;
        if (EditorApplication.isPlaying || footsteps == null)
        {
            Debug.LogError("[Jump Sounds] Stop Play mode first, and open a scene with a player that has a FootstepSystem.");
            return;
        }

        JumpSounds sounds = player.GetComponentInChildren<JumpSounds>(true);
        if (sounds == null)
        {
            GameObject go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Setup Jump Sounds");
            go.transform.SetParent(player.transform, false);
            sounds = go.AddComponent<JumpSounds>();
        }
        Undo.RecordObject(sounds, "Setup Jump Sounds");
        sounds.player = player;
        sounds.footsteps = footsteps;
        if (sounds.voiceSource == null) sounds.voiceSource = NewSource(sounds.gameObject);
        if (sounds.landingSource == null) sounds.landingSource = NewSource(sounds.gameObject);

        if (IsEmpty(sounds.jumpVoices)) sounds.jumpVoices = Load(VoiceFolder);
        if (IsEmpty(sounds.thuds)) sounds.thuds = Load(ThudFolder);
        if (sounds.landings == null || sounds.landings.Length == 0)
        {
            AudioClip[] grass = Load(StepFolder + "/Later/Jump/Grass", "Post"), soil = Load(StepFolder + "/Later/Jump/Dirt", "Post");
            sounds.landings = new[]
            {
                NewSet(SurfaceType.Surface.Default, grass, 1f),
                NewSet(SurfaceType.Surface.Grass, grass, 1f),
                NewSet(SurfaceType.Surface.Soil, soil, 1f),
                // There are no recordings of landing on stone, so these are the stone steps. They are much louder than the rest.
                NewSet(SurfaceType.Surface.Rock, Load(StepFolder + "/Walk/Rock"), 0.4f),
            };
        }
        EditorSceneManager.MarkSceneDirty(sounds.gameObject.scene);
        Debug.Log($"[Jump Sounds] {sounds.jumpVoices.Length} oomphs, {sounds.thuds.Length} thuds, landings: {string.Join(", ", sounds.landings.Select(l => $"{l.surface} {l.clips.Length}"))}. For your own voice, drag recordings into Jump Voices on Player > {ObjectName}. Save the scene to keep it.");
    }

    private static bool IsEmpty(AudioClip[] clips) => clips == null || clips.All(c => c == null);

    private static JumpSounds.LandingSet NewSet(SurfaceType.Surface surface, AudioClip[] clips, float volume) => new JumpSounds.LandingSet { surface = surface, clips = clips, volume = volume };

    private static AudioClip[] Load(string folder, string word = "")
    {
        return AssetDatabase.FindAssets("t:AudioClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c.name.Contains(word)).ToArray();
    }

    private static AudioSource NewSource(GameObject go)
    {
        AudioSource source = Undo.AddComponent<AudioSource>(go);
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        return source;
    }
}
