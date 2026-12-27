using System;
using System.IO;
using UnityEngine;

// A second copy of the game on the same computer, like the test bot, gets its own save and options, so it never touches the
// real ones: start it with "-copy name". Everything that remembers options goes through here instead of PlayerPrefs.
public static class GameCopy
{
    // "" = the normal game.
    public static readonly string Name = Clean(Argument("-copy"));

    // The test bot makes no sound.
    public static readonly bool IsSilent = Array.IndexOf(Environment.GetCommandLineArgs(), "-silent") >= 0;

    public static string SaveFolder
    {
        get
        {
            if (Name == "") return Application.persistentDataPath;
            string folder = Path.Combine(Application.persistentDataPath, "Copies", Name);
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    private static string Key(string key) => Name == "" ? key : $"Copies.{Name}.{key}";

    public static float GetFloat(string key, float otherwise) => PlayerPrefs.GetFloat(Key(key), otherwise);
    public static string GetString(string key, string otherwise) => PlayerPrefs.GetString(Key(key), otherwise);
    public static void SetFloat(string key, float value) => PlayerPrefs.SetFloat(Key(key), value);
    public static void SetString(string key, string value) => PlayerPrefs.SetString(Key(key), value);
    public static void DeleteKey(string key) => PlayerPrefs.DeleteKey(Key(key));

    // What comes after 'name' on the command line, or "".
    public static string Argument(string name)
    {
        string[] all = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(all, name);
        return at >= 0 && at + 1 < all.Length ? all[at + 1] : "";
    }

    private static string Clean(string name) => string.Concat(Array.FindAll(name.ToCharArray(), char.IsLetterOrDigit));
}
