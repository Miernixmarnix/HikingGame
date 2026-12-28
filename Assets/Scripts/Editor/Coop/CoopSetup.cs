using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Trailhead > Co-op. "Set Up Files" makes what hiking together needs in Assets/Resources, and leaves alone what is there
// already. "Hike With A Test Bot" starts the game with a friend who isn't a person, see CoopBot.
[InitializeOnLoad]
public static class CoopSetup
{
    internal const string BotFolder = "Builds/TestBot", BotFile = BotFolder + "/TrailheadBot.exe";
    private const string BotMenu = "Trailhead/Co-op/Hike With A Test Bot", WantedKey = "Trailhead.BotIsWanted", ProcessKey = "Trailhead.BotProcess", CodeKey = "Trailhead.BotCode";

    [MenuItem("Trailhead/Co-op/Set Up Files")]
    public static void SetUpFiles()
    {
        const string voice = "Assets/Resources/Second Voice.asset";
        if (AssetDatabase.LoadAssetAtPath<VoiceLines>(voice) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<VoiceLines>(), voice);

        PlayerSettings settings = PlayerSettings.Current;
        PlayerSettings fresh = ScriptableObject.CreateInstance<PlayerSettings>();
        PlayerSettings.FigureColor yellow = Array.Find(fresh.colors, one => one.name == "Yellow");
        if (!settings.colors.Any(one => one.name == yellow.name))
        {
            settings.colors = settings.colors.Append(yellow).ToArray();
            EditorUtility.SetDirty(settings);
        }
        if (settings.backpack == null)
        {
            settings.backpack = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gear/Backpack_A.prefab");
            EditorUtility.SetDirty(settings);
        }
        UnityEngine.Object.DestroyImmediate(fresh);
        WinSetup.SetUpFiles();
        AssetDatabase.SaveAssets();
        Debug.Log("[Co-op] Second Voice, Hiking Together and the yellow color are ready.");
    }

    // ---- The test bot ----

    static CoopSetup()
    {
        EditorApplication.update += Watch;
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingPlayMode) StopBot(); };
        EditorApplication.quitting += StopBot;
    }

    // Outside Play mode it makes the bot when the game changed, which takes a few minutes the first time, and presses Play.
    // Then: HIKE TOGETHER, HOST A HIKE, and the bot joins by itself. During Play it works too, and a second click stops the bot.
    [MenuItem(BotMenu)]
    private static void HikeWithBot()
    {
        if (Application.isPlaying)
        {
            bool wanted = !SessionState.GetBool(WantedKey, false);
            SessionState.SetBool(WantedKey, wanted);
            if (!wanted) StopBot();
            else if (!File.Exists(BotFile))
            {
                SessionState.SetBool(WantedKey, false);
                Debug.LogWarning("[Co-op] The bot has to be made first. Stop Play and choose Hike With A Test Bot again.");
            }
            else Debug.Log("[Co-op] The bot joins as soon as you host a hike.");
            return;
        }
        if (IsOutdated() && !MakeBot()) return;
        SessionState.SetBool(WantedKey, true);
        Debug.Log("[Co-op] Choose HIKE TOGETHER and HOST A HIKE. The bot joins by itself.");
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(BotMenu, true)]
    private static bool ShowBot()
    {
        Menu.SetChecked(BotMenu, Application.isPlaying && SessionState.GetBool(WantedKey, false));
        return !EditorApplication.isCompiling;
    }

    private static bool IsOutdated()
    {
        if (!File.Exists(BotFile)) return true;
        DateTime made = File.GetLastWriteTimeUtc(BotFolder + "/made.txt");
        return new[] { "Assets/Scripts", "Assets/Scenes", "Assets/Resources", "Assets/Prefabs", "Packages" }.SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)).Any(file => File.GetLastWriteTimeUtc(file) > made);
    }

    // Only the start menu, the parking lot and the trail, with the bot in it. Changes nothing in the project.
    public static bool MakeBot()
    {
        Directory.CreateDirectory(BotFolder);
        DateTime begun = DateTime.UtcNow;
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/MainHikingScene.unity", $"Assets/Scenes/{CoopGame.Lot}.unity", $"Assets/Scenes/{CoopGame.Trail}.unity" },
            locationPathName = BotFile, target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development,
        });
        bool good = report.summary.result == BuildResult.Succeeded;
        if (good)
        {
            File.WriteAllText(BotFolder + "/made.txt", "The test bot of Trailhead > Co-op. It can be deleted, and is made again when it is needed.");
            File.SetLastWriteTimeUtc(BotFolder + "/made.txt", begun);
        }
        else Debug.LogWarning($"[Co-op] The bot could not be made: {report.summary.result}, {report.summary.totalErrors} errors.");
        return good;
    }

    private static void Watch()
    {
        if (!Application.isPlaying || !SessionState.GetBool(WantedKey, false) || CoopGame.Now != CoopGame.Phase.Open || SessionState.GetString(CodeKey, "") == CoopGame.Code) return;
        StopProcess();
        SessionState.SetString(CodeKey, CoopGame.Code); // one bot for every hike
        Process bot = Process.Start(new ProcessStartInfo
        {
            FileName = Path.GetFullPath(BotFile), WorkingDirectory = Path.GetFullPath(BotFolder), UseShellExecute = false, CreateNoWindow = true,
            Arguments = $"-batchmode -nographics -silent -copy bot -bot {CoopGame.Code} -parent {Process.GetCurrentProcess().Id} -logFile bot.log",
        });
        SessionState.SetInt(ProcessKey, bot.Id);
        Debug.Log("[Co-op] The bot is on its way. It needs about ten seconds.");
    }

    private static void StopBot()
    {
        SessionState.SetBool(WantedKey, false);
        SessionState.SetString(CodeKey, "");
        StopProcess();
    }

    // Only the one that was started here.
    private static void StopProcess()
    {
        int id = SessionState.GetInt(ProcessKey, 0);
        SessionState.SetInt(ProcessKey, 0);
        if (id == 0) return;
        try
        {
            Process bot = Process.GetProcessById(id);
            if (bot.ProcessName == Path.GetFileNameWithoutExtension(BotFile)) bot.Kill();
        }
        catch (Exception gone) when (gone is ArgumentException || gone is InvalidOperationException) { }
    }
}
