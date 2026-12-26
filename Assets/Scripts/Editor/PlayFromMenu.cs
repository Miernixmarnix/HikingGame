using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

// Play in the Editor begins in the start menu, whichever scene of the game is open, just like the finished game. After
// Play the scene you were working on is open again. Trailhead > Play Straight In The Open Scene skips the menu and stays
// in the open scene, for quick tests; it only counts on this computer.
[InitializeOnLoad]
public static class PlayFromMenu
{
    private const string SwitchPath = "Trailhead/Play Straight In The Open Scene", MenuScene = "Assets/Scenes/MainHikingScene.unity";

    static PlayFromMenu()
    {
        EditorApplication.delayCall += Choose;
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => Choose();
        EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingEditMode) Choose(); };
    }

    // A scene that isn't part of the game just plays itself.
    private static void Choose()
    {
        bool fromMenu = !EditorPrefs.GetBool(StartMenu.SkipKey) && SceneUtility.GetBuildIndexByScenePath(SceneManager.GetActiveScene().path) >= 0;
        EditorSceneManager.playModeStartScene = fromMenu ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene) : null;
    }

    [MenuItem(SwitchPath)]
    private static void Switch()
    {
        EditorPrefs.SetBool(StartMenu.SkipKey, !EditorPrefs.GetBool(StartMenu.SkipKey));
        Choose();
    }

    [MenuItem(SwitchPath, true)]
    private static bool ShowSwitch()
    {
        Menu.SetChecked(SwitchPath, EditorPrefs.GetBool(StartMenu.SkipKey));
        return true;
    }
}
