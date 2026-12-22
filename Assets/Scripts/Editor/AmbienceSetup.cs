using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-time (but safe to re-run) setup for the altitude-based ambience system. Creates the
// AmbienceSystem GameObject with AmbienceDirector + WindGustPlayer, wires up clips and the
// player reference wherever it can find them, and leaves clear warnings for anything it can't
// — it never throws and aborts partway through.
public static class AmbienceSetup
{
    // The midnight forest recording is the track the game's original AmbienceAudio object played.
    private const string ShelteredBedPath = "Assets/Audio/Ambience/Forest/MidnightWind.mp3";
    private const string ExposedBedPath = "Assets/Audio/Ambience/Wind/OtherWind/soundreality-wind-lake-sfx-522908.mp3";

    // Only recordings that fade in and out, so a gust never starts or stops with a click.
    private static readonly string[] GustPaths =
    {
        "Assets/Audio/Ambience/Wind/HarderWind/HarshWind.mp3",
        "Assets/Audio/Ambience/Wind/HarderWind/BlizzardWind.mp3",
        "Assets/Audio/Ambience/Wind/HarderWind/CementeryWind.mp3",
        "Assets/Audio/Ambience/Wind/OtherWind/dragon-studio-winter-wind-402331.mp3",
    };

    [MenuItem("Trailhead/Setup Ambience")]
    public static void RunSetup()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Ambience");
        int undoGroup = Undo.GetCurrentGroup();

        GameObject ambienceSystem = FindOrCreateAmbienceSystem();
        AmbienceDirector director = FindOrAddDirector(ambienceSystem);
        WindGustPlayer gustPlayer = FindOrAddGustPlayer(ambienceSystem);

        AssignClips(director, gustPlayer);
        AssignPlayer(director);
        RemoveBrokenOldAmbience();

        EditorUtility.SetDirty(director);
        EditorUtility.SetDirty(gustPlayer);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Undo.CollapseUndoOperations(undoGroup);

        PrintSummary(director, gustPlayer);
    }

    private static GameObject FindOrCreateAmbienceSystem()
    {
        GameObject existing = GameObject.Find("AmbienceSystem");
        if (existing != null)
        {
            Debug.Log("[Ambience Setup] 'AmbienceSystem' already exists in the scene.");
            return existing;
        }

        GameObject created = new GameObject("AmbienceSystem");
        Undo.RegisterCreatedObjectUndo(created, "Create AmbienceSystem");
        Debug.Log("[Ambience Setup] Created 'AmbienceSystem'.");
        return created;
    }

    private static AmbienceDirector FindOrAddDirector(GameObject ambienceSystem)
    {
        AmbienceDirector director = ambienceSystem.GetComponent<AmbienceDirector>();
        if (director != null)
        {
            Debug.Log("[Ambience Setup] AmbienceDirector already present.");
            return director;
        }

        director = Undo.AddComponent<AmbienceDirector>(ambienceSystem);
        director.shelteredMaxVolume = 0.24f; // same loudness the original AmbienceAudio used
        Debug.Log("[Ambience Setup] Added AmbienceDirector.");
        return director;
    }

    private static WindGustPlayer FindOrAddGustPlayer(GameObject ambienceSystem)
    {
        WindGustPlayer gustPlayer = ambienceSystem.GetComponent<WindGustPlayer>();
        if (gustPlayer != null)
        {
            Debug.Log("[Ambience Setup] WindGustPlayer already present.");
            return gustPlayer;
        }

        gustPlayer = Undo.AddComponent<WindGustPlayer>(ambienceSystem);
        // The gust recordings run 13-19 seconds, so leave longer gaps than the component's
        // defaults or they would overlap into one constant roar on the ridges.
        gustPlayer.intervalAtCalm = new Vector2(30f, 50f);
        gustPlayer.intervalAtExposed = new Vector2(18f, 32f);
        gustPlayer.volumeAtExposed = 0.3f;
        Debug.Log("[Ambience Setup] Added WindGustPlayer.");
        return gustPlayer;
    }

    private static void AssignClips(AmbienceDirector director, WindGustPlayer gustPlayer)
    {
        Undo.RecordObject(director, "Assign Ambience Clips");
        Undo.RecordObject(gustPlayer, "Assign Ambience Clips");

        AudioClip shelteredClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ShelteredBedPath);
        if (shelteredClip != null)
        {
            director.shelteredBed = shelteredClip;
            Debug.Log($"[Ambience Setup] Assigned sheltered bed clip from '{ShelteredBedPath}'.");
        }
        else
        {
            Debug.LogWarning($"[Ambience Setup] Sheltered bed clip not found at '{ShelteredBedPath}' — assign 'Sheltered Bed' by hand.");
        }

        AudioClip exposedClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ExposedBedPath);
        if (exposedClip != null)
        {
            director.exposedBed = exposedClip;
            Debug.Log($"[Ambience Setup] Assigned exposed bed clip from '{ExposedBedPath}'.");
        }
        else
        {
            Debug.LogWarning($"[Ambience Setup] Exposed bed clip not found at '{ExposedBedPath}' — assign 'Exposed Bed' by hand.");
        }

        List<AudioClip> gustClips = new List<AudioClip>();
        foreach (string path in GustPaths)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) gustClips.Add(clip);
            else Debug.LogWarning($"[Ambience Setup] Gust clip not found at '{path}' — skipped.");
        }

        if (gustClips.Count > 0)
        {
            gustPlayer.gustClips = gustClips.ToArray();
            Debug.Log($"[Ambience Setup] Assigned {gustClips.Count} gust clip(s).");
        }
    }

    private static void AssignPlayer(AmbienceDirector director)
    {
        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogWarning("[Ambience Setup] No 'Player' object found in the scene — assign the Player field on AmbienceDirector by hand.");
            return;
        }

        Undo.RecordObject(director, "Assign Player");
        director.player = player.transform;
        Debug.Log("[Ambience Setup] Assigned 'Player' to AmbienceDirector.");

        // AmbienceDirector's runtime auto-find, and AmbienceZone's trigger check, both look
        // for the 'Player' TAG rather than the object's name — so make sure whatever is named
        // "Player" also wears that tag, in case it never got tagged by hand.
        if (!player.CompareTag("Player"))
        {
            try
            {
                Undo.RecordObject(player, "Tag Player");
                player.tag = "Player";
                Debug.Log("[Ambience Setup] Tagged the 'Player' object with the 'Player' tag (needed for AmbienceDirector's auto-find and for AmbienceZone triggers to recognize it).");
            }
            catch (UnityException)
            {
                // Thrown if the 'Player' tag doesn't exist in the project at all — one of
                // Unity's built-in tags, so extremely unlikely, but guarded rather than
                // letting it abort the rest of setup.
                Debug.LogWarning("[Ambience Setup] Couldn't tag the Player object — the 'Player' tag doesn't exist in this project (Project Settings > Tags and Layers). AmbienceDirector's auto-find and AmbienceZone triggers won't recognize the player until it's tagged.");
            }
        }
    }

    // The original AmbienceAudio object looped a single track. Its clip was lost when the audio
    // folders were reorganized, and AmbienceDirector now plays that same recording, so an
    // AmbienceAudio with no clip is just a leftover. One that DOES have a clip is left alone.
    private static void RemoveBrokenOldAmbience()
    {
        GameObject oldAmbience = GameObject.Find("AmbienceAudio");
        if (oldAmbience == null) return;

        AudioSource source = oldAmbience.GetComponent<AudioSource>();
        if (source != null && source.clip == null)
        {
            Undo.DestroyObjectImmediate(oldAmbience);
            Debug.Log("[Ambience Setup] Removed the old 'AmbienceAudio' object (its clip was missing).");
            return;
        }

        Debug.LogWarning("[Ambience Setup] An 'AmbienceAudio' object with a clip is still in the scene and will play on top of AmbienceSystem — check whether you still want it.");
    }

    private static void PrintSummary(AmbienceDirector director, WindGustPlayer gustPlayer)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("===== Ambience Setup — Summary =====");
        sb.AppendLine($"Sheltered bed: {(director.shelteredBed != null ? director.shelteredBed.name : "NOT ASSIGNED")}");
        sb.AppendLine($"Exposed bed: {(director.exposedBed != null ? director.exposedBed.name : "NOT ASSIGNED")}");
        sb.AppendLine($"Gust clips: {(gustPlayer.gustClips != null ? gustPlayer.gustClips.Length : 0)}");
        sb.AppendLine($"Player: {(director.player != null ? director.player.name : "NOT ASSIGNED")}");
        Debug.Log(sb.ToString());
    }
}
