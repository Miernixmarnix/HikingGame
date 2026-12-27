using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// The save of a hike together: a file of its own next to the save of the hike alone, on the computer of the host. It has
// everything of the host, like a normal save, and of every friend who ever joined this hike what he has and where he stood.
[Serializable]
public class CoopSave
{
    [Serializable]
    public class Friend
    {
        // From the anonymous sign-in, so the same friend gets his own things back.
        public string playerId = "";
        // Tells his own stick and knife apart from those of the others: "...#1".
        public int number;
        // Save ids of what he carries now, and of what he had to leave behind when he left. That comes back to him
        // when he joins again, unless somebody took it.
        public List<string> has = new List<string>();
        public List<string> left = new List<string>();
        // Like a normal save, but without what lies in the world. An empty scene = he was never in the hike.
        public SaveData data = new SaveData();
    }

    public int version = 1;
    public SaveData host = new SaveData();
    public List<Friend> friends = new List<Friend>();

    // Of the hike that is going on now. Null on the computer of the one who joined.
    public static CoopSave Current { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = null;

    public static string FilePath => Path.Combine(GameCopy.SaveFolder, "save.together.json");
    private static string PreviousPath => Path.Combine(GameCopy.SaveFolder, "save.together.previous.json");

    public static bool Exists => Read() != null;

    public Friend Find(string playerId)
    {
        Friend known = friends.Find(one => one.playerId == playerId);
        if (known != null) return known;
        known = new Friend { playerId = playerId, number = friends.Count + 1 };
        friends.Add(known);
        return known;
    }

    // Null when there is none, or when it can't be used.
    public static CoopSave Read()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            CoopSave save = JsonUtility.FromJson<CoopSave>(File.ReadAllText(FilePath));
            return save != null && !string.IsNullOrEmpty(save.host.scene) && Application.CanStreamedLevelBeLoaded(save.host.scene) ? save : null;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            Debug.LogWarning($"CoopSave: could not read '{FilePath}': {e.Message}");
            return null;
        }
    }

    public void Write()
    {
        try
        {
            // Written next to the real file first, so a crash halfway never damages the save.
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(this, true));
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
            else File.Move(temporary, FilePath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"CoopSave: could not write '{FilePath}': {e.Message}");
        }
    }

    // For a new hike together. The one before is kept until the next new one.
    public static void PutAside()
    {
        if (!File.Exists(FilePath)) return;
        try
        {
            File.Copy(FilePath, PreviousPath, true);
            File.Delete(FilePath);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Debug.LogError($"CoopSave: could not put the old save away: {e.Message}");
        }
    }
}
