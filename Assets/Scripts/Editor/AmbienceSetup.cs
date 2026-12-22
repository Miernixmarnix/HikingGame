using System.Collections.Generic;
using System.IO;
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
    private const string ShelteredBedPath = "Assets/Audio/Ambience/Forest/Bed_Sheltered.wav";
    private const string ExposedBedPath = "Assets/Audio/Ambience/Wind/Bed_Exposed.wav";
    private const string GustsFolder = "Assets/Audio/Ambience/Wind/Gusts";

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
        WarnAboutOldAmbienceAudio();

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

        AudioClip[] gustClips = LoadAllWavClips(GustsFolder);
        if (gustClips.Length > 0)
        {
            gustPlayer.gustClips = gustClips;
            Debug.Log($"[Ambience Setup] Assigned {gustClips.Length} gust clip(s) from '{GustsFolder}'.");
        }
        else
        {
            Debug.LogWarning($"[Ambience Setup] No .wav files found in '{GustsFolder}' — assign Gust Clips by hand.");
        }
    }

    // Finds every .wav directly inside a Unity-relative folder path and loads each as an
    // AudioClip, skipping the folder gracefully (returning an empty array) if it doesn't exist.
    private static AudioClip[] LoadAllWavClips(string unityFolderPath)
    {
        if (!AssetDatabase.IsValidFolder(unityFolderPath)) return new AudioClip[0];

        string absoluteFolder = Path.GetFullPath(unityFolderPath);
        if (!Directory.Exists(absoluteFolder)) return new AudioClip[0];

        List<AudioClip> clips = new List<AudioClip>();
        foreach (string absolutePath in Directory.GetFiles(absoluteFolder, "*.wav", SearchOption.TopDirectoryOnly))
        {
            string assetPath = $"{unityFolderPath}/{Path.GetFileName(absolutePath)}";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip != null) clips.Add(clip);
        }

        return clips.ToArray();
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

    private static void WarnAboutOldAmbienceAudio()
    {
        GameObject oldAmbience = GameObject.Find("AmbienceAudio");
        if (oldAmbience == null) return;

        Debug.LogWarning("[Ambience Setup] Found an existing 'AmbienceAudio' GameObject. It has NOT been modified or removed, but the new AmbienceSystem (crossfading beds + gusts) likely makes it redundant — check whether you still want its single looping ambience track playing alongside the new system.");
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
