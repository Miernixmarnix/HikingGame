using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Repeatable setup for the player's sounds and the pickup counter. Both menu items are safe to
// re-run.
public static class PlayerSetup
{
    private const string FootstepsFolder = "Assets/Audio/Footsteps";

    // Anything longer than this is a full recording of someone walking, not a single step.
    private const float MaxStepSeconds = 2f;

    // Refills every footstep surface from the audio folders and gives footsteps, pickups and
    // breathing an AudioSource each. Run again after adding or removing footstep files.
    [MenuItem("Trailhead/Setup Player Audio")]
    public static void SetupPlayerAudio()
    {
        GameObject player = GameObject.Find("Player");
        FootstepSystem footsteps = player != null ? player.GetComponent<FootstepSystem>() : null;
        PickupSound pickupSound = player != null ? player.GetComponent<PickupSound>() : null;
        BreathingSystem breathing = player != null ? player.GetComponent<BreathingSystem>() : null;
        if (footsteps == null || pickupSound == null || breathing == null)
        {
            Debug.LogError("[Player Setup] Needs a 'Player' object with FootstepSystem, PickupSound and BreathingSystem.");
            return;
        }

        AudioClip[] grassWalk = LoadSteps("Walk/Grass");
        AudioClip[] grassRun = LoadSteps("Run/Grass");

        Undo.RecordObject(footsteps, "Setup Footsteps");
        footsteps.surfaceSets = new[]
        {
            // Default covers any ground without a SurfaceType, which would otherwise be silent.
            MakeSet(SurfaceType.Surface.Default, grassWalk, grassRun, 1f),
            MakeSet(SurfaceType.Surface.Grass, grassWalk, grassRun, 1f),
            MakeSet(SurfaceType.Surface.Soil, LoadSteps("Walk/Soil"), LoadSteps("Run/Soil"), 1f),
            // No stone run recordings exist yet, so running reuses the walk clips. The stone
            // clips are recorded about four times louder than the rest.
            MakeSet(SurfaceType.Surface.Rock, LoadSteps("Walk/Rock"), LoadSteps("Run/Rock"), 0.25f),
        };

        AudioSource stepSource = footsteps.audioSource;
        if (stepSource == null) stepSource = FindUnclaimedSource(player, pickupSound, breathing);
        ConfigureOneShotSource(stepSource, 1f);
        footsteps.audioSource = stepSource;

        AudioSource pickupSource = pickupSound.audioSource;
        if (pickupSource == null)
        {
            pickupSource = FindUnclaimedSource(player, pickupSound, breathing, stepSource);
            ConfigureOneShotSource(pickupSource, 0.13f);
        }
        Undo.RecordObject(pickupSound, "Setup Pickup Sound");
        pickupSound.audioSource = pickupSource;

        // BreathingSystem only fades volumes, so both of its sources have to loop forever.
        foreach (AudioSource source in new[] { breathing.calmSource, breathing.heavySource })
        {
            if (source == null) continue;
            Undo.RecordObject(source, "Loop Breathing");
            source.loop = true;
            source.playOnAwake = true;
        }

        EditorSceneManager.MarkSceneDirty(player.scene);
        foreach (FootstepSystem.SurfaceFootstepSet set in footsteps.surfaceSets)
        {
            Debug.Log($"[Player Setup] {set.surface}: {set.walkClips.Length} walk, {set.runClips.Length} run clip(s).");
        }
    }

    // Adds the Inventory to the player and an on-screen counter to the Canvas.
    [MenuItem("Trailhead/Setup Pickup Counter")]
    public static void SetupPickupCounter()
    {
        GameObject player = GameObject.Find("Player");
        GameObject canvas = GameObject.Find("Canvas");
        if (player == null || canvas == null)
        {
            Debug.LogError("[Player Setup] Needs both a 'Player' and a 'Canvas' object in the scene.");
            return;
        }

        Inventory inventory = player.GetComponent<Inventory>();
        if (inventory == null) inventory = Undo.AddComponent<Inventory>(player);

        PlayerInteraction interaction = player.GetComponentInChildren<PlayerInteraction>();
        if (interaction != null)
        {
            Undo.RecordObject(interaction, "Assign Inventory");
            interaction.inventory = inventory;
        }

        PickupCounterUI counter = canvas.GetComponentInChildren<PickupCounterUI>(true);
        if (counter == null)
        {
            GameObject go = new GameObject("PickupCounter", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create PickupCounter");
            go.transform.SetParent(canvas.transform, false);

            // Pinned to the top-right corner at any window size.
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-24f, -20f);
            rect.sizeDelta = new Vector2(240f, 36f);

            Text text = go.AddComponent<Text>();
            text.alignment = TextAnchor.UpperRight;
            text.raycastTarget = false;
            text.text = "Items: 0";

            counter = go.AddComponent<PickupCounterUI>();
            counter.label = text;
        }

        Undo.RecordObject(counter, "Assign Inventory");
        counter.inventory = inventory;
        StyleCounter(counter);

        EditorSceneManager.MarkSceneDirty(player.scene);
        Debug.Log("[Player Setup] Pickup counter ready.");
    }

    internal static void StyleCounter(PickupCounterUI counter)
    {
        Text text = counter.label;
        Undo.RecordObject(text, "Style Counter");
        UIBuilder.SetBodyFont(text, true);
        text.fontSize = 22;
        text.color = HixzStyle.White;
        Shadow shadow = text.GetComponent<Shadow>();
        if (shadow == null) shadow = Undo.AddComponent<Shadow>(text.gameObject);
        shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        EditorUtility.SetDirty(text);
    }

    private static FootstepSystem.SurfaceFootstepSet MakeSet(SurfaceType.Surface surface, AudioClip[] walk, AudioClip[] run, float volume)
    {
        return new FootstepSystem.SurfaceFootstepSet { surface = surface, walkClips = walk, runClips = run, volume = volume };
    }

    private static AudioClip[] LoadSteps(string subfolder)
    {
        List<AudioClip> clips = new List<AudioClip>();
        string folder = $"{FootstepsFolder}/{subfolder}";
        if (!AssetDatabase.IsValidFolder(folder)) return clips.ToArray();

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            if (clip.length <= MaxStepSeconds) clips.Add(clip);
            else Debug.Log($"[Player Setup] Skipped '{clip.name}' ({clip.length:F0}s): too long to be a single step.");
        }

        return clips.ToArray();
    }

    // The first AudioSource on the player that no other system is using, adding one if needed.
    private static AudioSource FindUnclaimedSource(GameObject player, PickupSound pickupSound, BreathingSystem breathing, AudioSource alsoTaken = null)
    {
        foreach (AudioSource source in player.GetComponents<AudioSource>())
        {
            if (source != alsoTaken && source != pickupSound.audioSource && source != breathing.calmSource && source != breathing.heavySource)
            {
                return source;
            }
        }

        return Undo.AddComponent<AudioSource>(player);
    }

    private static void ConfigureOneShotSource(AudioSource source, float volume)
    {
        Undo.RecordObject(source, "Configure AudioSource");
        source.clip = null; // clips are handed to it by script, one shot at a time
        source.loop = false;
        source.playOnAwake = false;
        source.volume = volume;
    }
}
