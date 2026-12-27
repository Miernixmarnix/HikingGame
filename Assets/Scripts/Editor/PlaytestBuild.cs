using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Trailhead > Make Playtest Build: the game as a zip in Builds, to send to a friend. It gets a new number every time and leaves
// the older ones alone. It is called Trailhead there, so it has its own save, apart from the one of the Editor.
public static class PlaytestBuild
{
    private const string Name = "Trailhead-Playtest-Coop-";

    [MenuItem("Trailhead/Make Playtest Build")]
    private static void MakeNext()
    {
        int number = 1;
        while (Directory.Exists($"Builds/{Name}{number}") || File.Exists($"Builds/{Name}{number}.zip")) number++;
        Make($"Builds/{Name}{number}", true);
    }

    // Extra: for tests, the same build with the orders of CoopOrders in it.
    public static bool Make(string folder, bool zip, params string[] extra)
    {
        string before = UnityEditor.PlayerSettings.productName;
        BuildReport report;
        try
        {
            UnityEditor.PlayerSettings.productName = "Trailhead";
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = folder + "/Trailhead.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
                extraScriptingDefines = extra,
            });
        }
        finally
        {
            UnityEditor.PlayerSettings.productName = before;
            AssetDatabase.SaveAssets();
        }
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogWarning($"[Playtest] That didn't work: {report.summary.result}, {report.summary.totalErrors} errors.");
            return false;
        }
        if (zip) Zip(folder);
        Debug.Log($"[Playtest] Ready: {folder}{(zip ? ".zip" : "")}");
        return true;
    }

    private static void Zip(string folder)
    {
        string name = Path.GetFileName(folder);
        using ZipArchive made = ZipFile.Open(folder + ".zip", ZipArchiveMode.Create);
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            string inside = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (!inside.Contains("DoNotShip") && !inside.Contains("BackUpThisFolder")) made.CreateEntryFromFile(file, $"{name}/{inside}");
        }
    }
}
