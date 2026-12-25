using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Sets up the story moment on the summit and the night scene that follows it.
//   Setup Summit Ending - run it in the day scene. Safe to run again: keeps values from the Inspector.
//   Create Night Scene  - makes a night copy of the day scene, once. It never replaces an existing
//                         night scene, so nothing built there by hand can get lost.
public static class StorySetup
{
    private const string NightScenePath = "Assets/Scenes/NightHikingScene.unity";
    private const string NightSkyPath = "Assets/Materials/SkyMountainsNight.mat";
    private const string PanicClipPath = "Assets/Audio/Breathing/Heavy/ribhavagrawal-heavy-breathing-sound-effect-type-02-294195.mp3";
    private const string NightForestPath = "Assets/Audio/Ambience/Forest/MidnightWind.mp3";

    [MenuItem("Trailhead/Setup Summit Ending")]
    public static void SetupSummitEnding()
    {
        if (!FindParts(out PlayerMovement player, out CameraController camera, out SaveSystem save)) return;
        if (Object.FindAnyObjectByType<TrailOutput>() == null || Object.FindAnyObjectByType<WakeUpSequence>() != null)
        {
            Debug.LogError("[Story] Run this in the day scene, after Trailhead > Build Trail.");
            return;
        }

        SummitSequence ending = Object.FindAnyObjectByType<SummitSequence>();
        if (ending == null)
        {
            ending = new GameObject("SummitEnding").AddComponent<SummitSequence>();
            ending.panicBreathing = AssetDatabase.LoadAssetAtPath<AudioClip>(PanicClipPath);
            Undo.RegisterCreatedObjectUndo(ending.gameObject, "Setup Summit Ending");
        }

        Undo.RecordObject(ending, "Setup Summit Ending");
        ending.player = player;
        ending.cameraController = camera;
        ending.breathing = player.GetComponent<BreathingSystem>();
        ending.saveSystem = save;
        ending.hud = FindHud();
        if (ending.vision == null) ending.vision = MakeVision(ending.transform);

        ClimbEffects climb = ending.GetComponent<ClimbEffects>();
        if (climb == null) climb = Undo.AddComponent<ClimbEffects>(ending.gameObject);
        Undo.RecordObject(climb, "Setup Summit Ending");
        climb.player = player;
        climb.cameraController = camera;
        climb.breathing = ending.breathing;
        climb.eyelids = ending.vision;
        if (climb.haloImage == null) climb.haloImage = MakeClimbVision(ending.transform);
        ending.climb = climb;
        EditorUtility.SetDirty(climb);
        EditorUtility.SetDirty(ending);

        EditorSceneManager.MarkSceneDirty(ending.gameObject.scene);
        Debug.Log("[Story] The summit ending is ready. Save the scene to keep it.", ending);
    }

    [MenuItem("Trailhead/Create Night Scene")]
    public static void CreateNightScene()
    {
        Scene day = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || day.isDirty || Object.FindAnyObjectByType<SummitSequence>() == null)
        {
            Debug.LogError("[Story] Stop Play mode, open the day scene, run Setup Summit Ending and save it first.");
            return;
        }
        if (File.Exists(NightScenePath))
        {
            Debug.LogError($"[Story] '{NightScenePath}' already exists and is left alone. Delete it first to start over.");
            return;
        }

        string dayPath = day.path;
        if (!AssetDatabase.CopyAsset(dayPath, NightScenePath)) return;
        Scene night = EditorSceneManager.OpenScene(NightScenePath);

        Object.DestroyImmediate(Object.FindAnyObjectByType<SummitSequence>().gameObject);
        MakeNight();

        if (FindParts(out PlayerMovement player, out CameraController camera, out SaveSystem save))
        {
            WakeUpSequence wakeUp = new GameObject("WakeUp").AddComponent<WakeUpSequence>();
            wakeUp.player = player;
            wakeUp.cameraController = camera;
            wakeUp.saveSystem = save;
            wakeUp.hud = FindHud();
            wakeUp.vision = MakeVision(wakeUp.transform);
        }

        EditorSceneManager.SaveScene(night);
        AddToBuild(NightScenePath);
        EditorSceneManager.OpenScene(dayPath);
        Debug.Log($"[Story] Created '{NightScenePath}'. From now on it is its own scene: changes to the day scene don't carry over.");
    }

    private static void MakeNight()
    {
        // The same light that was the sun is now the moon.
        Light moon = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
        moon.transform.rotation = Quaternion.Euler(38f, 215f, 0f);
        moon.useColorTemperature = false;
        moon.color = new Color(0.55f, 0.68f, 1f);
        moon.intensity = 0.55f;

        DistantScenery scenery = Object.FindAnyObjectByType<DistantScenery>();
        if (scenery != null)
        {
            // Its own sky, because the scenery writes its colors into the material.
            if (AssetDatabase.LoadAssetAtPath<Material>(NightSkyPath) == null) AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(scenery.skyMaterial), NightSkyPath);
            scenery.skyMaterial = AssetDatabase.LoadAssetAtPath<Material>(NightSkyPath);
            scenery.skyTopColor = new Color(0.035f, 0.055f, 0.13f);
            scenery.skyHorizonColor = new Color(0.12f, 0.17f, 0.3f);
            scenery.horizonGlowHeight = 0.25f;
            scenery.sunColor = new Color(0.75f, 0.82f, 0.95f);
            scenery.mountainColor = new Color(0.05f, 0.07f, 0.13f);
            scenery.fogColor = new Color(0.08f, 0.11f, 0.2f);
            scenery.fogAmount = 0.006f;
            scenery.stars = 1f;
            scenery.Apply();
            EditorUtility.SetDirty(scenery.skyMaterial);
            AssetDatabase.SaveAssetIfDirty(scenery.skyMaterial);
        }

        AmbienceDirector ambience = Object.FindAnyObjectByType<AmbienceDirector>();
        AudioClip nightForest = AssetDatabase.LoadAssetAtPath<AudioClip>(NightForestPath);
        if (ambience != null && nightForest != null) ambience.shelteredBed = nightForest;
    }

    private static bool FindParts(out PlayerMovement player, out CameraController camera, out SaveSystem save)
    {
        player = Object.FindAnyObjectByType<PlayerMovement>();
        camera = player != null ? player.GetComponentInChildren<CameraController>() : null;
        save = Object.FindAnyObjectByType<SaveSystem>();
        if (camera != null && save != null) return true;
        Debug.LogError("[Story] Needs a player with a camera and a SaveSystem. Run Trailhead > Setup Pause Menu first.");
        return false;
    }

    private static Canvas FindHud()
    {
        StaminaUI stamina = Object.FindAnyObjectByType<StaminaUI>();
        return stamina != null ? stamina.GetComponentInParent<Canvas>() : null;
    }

    private static ClimbVision MakeClimbVision(Transform parent)
    {
        // Behind the crosshair, the stamina bar and the hotbar, so those stay easy to read.
        Canvas canvas = new GameObject("ClimbCanvas", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(parent, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;

        ClimbVision vision = new GameObject("ClimbVision", typeof(RectTransform)).AddComponent<ClimbVision>();
        vision.transform.SetParent(canvas.transform, false);
        UIBuilder.Stretch(vision.rectTransform);
        vision.color = new Color(0.02f, 0.02f, 0.03f);
        vision.raycastTarget = false;
        return vision;
    }

    private static VisionMask MakeVision(Transform parent)
    {
        GameObject canvasObject = new GameObject("VisionCanvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(parent, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // above the crosshair and stamina bar, below the pause menu

        GameObject maskObject = new GameObject("VisionMask", typeof(RectTransform));
        maskObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = (RectTransform)maskObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        VisionMask mask = maskObject.AddComponent<VisionMask>();
        mask.color = Color.black;
        mask.raycastTarget = false;
        return mask;
    }

    private static void AddToBuild(string path)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
