using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Makes the start menu in the day scene: a trail sign on ropes, with the forest behind it. Safe to run
// again: the menu is made anew, and the view and the times from the Inspector are kept.
public static class StartMenuSetup
{
    private const int SignWidth = 900, TitleHeight = 176, ButtonWidth = 430, ButtonHeight = 80;
    private const float ButtonStep = 96f, TitleTop = 120f, FirstButton = 392f;
    private const string SwitchPath = "Trailhead/Show Start Menu In Editor", MistPath = "Assets/Materials/M_MenuMist.mat";

    [MenuItem("Trailhead/Setup Start Menu")]
    public static void Setup()
    {
        PlayerMovement player = Object.FindAnyObjectByType<PlayerMovement>();
        PauseMenu pause = Object.FindAnyObjectByType<PauseMenu>();
        DayNightCycle dayNight = Object.FindAnyObjectByType<DayNightCycle>();
        if (EditorApplication.isPlaying || player == null || pause == null || dayNight == null)
        {
            Debug.LogError("[Start Menu] Stop Play mode, open the day scene, and run Trailhead > Setup Pause Menu first.");
            return;
        }

        StartMenu menu = Object.FindAnyObjectByType<StartMenu>(FindObjectsInactive.Include);
        if (menu == null)
        {
            menu = new GameObject("StartMenu").AddComponent<StartMenu>();
            Undo.RegisterCreatedObjectUndo(menu.gameObject, "Setup Start Menu");
        }
        Undo.RecordObject(menu, "Setup Start Menu");
        while (menu.transform.childCount > 0) Undo.DestroyObjectImmediate(menu.transform.GetChild(0).gameObject);

        menu.player = player;
        menu.cameraController = player.GetComponentInChildren<CameraController>();
        menu.saveSystem = Object.FindAnyObjectByType<SaveSystem>();
        menu.dayNight = dayNight;
        menu.rain = Object.FindAnyObjectByType<Rain>();
        menu.hud = new Component[] { Object.FindAnyObjectByType<StaminaUI>(), Object.FindAnyObjectByType<InventoryUI>() }.Where(c => c != null).Select(c => c.GetComponentInParent<Canvas>()).ToArray();
        Connect(pause);
        BuildScreen(menu);
        menu.mist = BuildMist(menu);

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Debug.Log("[Start Menu] The start menu is ready. Save the scene to keep it.", menu);
    }

    // The Escape menu is made anew by its own tool, and then this one has to know about it.
    internal static void Connect(PauseMenu pause)
    {
        StartMenu menu = Object.FindAnyObjectByType<StartMenu>(FindObjectsInactive.Include);
        if (menu == null) return;
        Undo.RecordObject(menu, "Connect Pause Menu");
        menu.pauseMenu = pause;
        EditorUtility.SetDirty(menu);
    }

    // Only for pressing Play in the Editor, and only on this computer. A real game always shows it.
    [MenuItem(SwitchPath)]
    private static void Switch() => EditorPrefs.SetBool(StartMenu.SkipKey, !EditorPrefs.GetBool(StartMenu.SkipKey));

    [MenuItem(SwitchPath, true)]
    private static bool ShowSwitch()
    {
        Menu.SetChecked(SwitchPath, !EditorPrefs.GetBool(StartMenu.SkipKey));
        return true;
    }

    private static void BuildScreen(StartMenu menu)
    {
        Canvas canvas = UIBuilder.MakeCanvas("StartMenuCanvas", 90); // below the Settings page
        canvas.transform.SetParent(menu.transform, false);
        menu.canvas = canvas;
        Transform root = canvas.transform;

        // Fills the screen without stretching. Only used when the menu has a picture.
        menu.pictureImage = UIBuilder.MakeImage("Picture", root, Color.white);
        AspectRatioFitter fitter = menu.pictureImage.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        menu.pictureImage.gameObject.SetActive(false);

        // Hangs from above the screen, at the left, so the view stays open.
        RectTransform sign = UIBuilder.MakeRect("Sign", root);
        sign.anchorMin = sign.anchorMax = new Vector2(0f, 1f);
        sign.pivot = new Vector2(0.5f, 1f);
        sign.anchoredPosition = new Vector2(520f, 0f);
        sign.sizeDelta = new Vector2(SignWidth, 800f);
        menu.sign = sign;

        foreach (int side in new[] { -1, 1 }) UIBuilder.MakeRope(sign, side * 340f, -30f, TitleTop + 60f);
        float ropeTop = TitleTop + TitleHeight - 20f;
        menu.longRopes = new[] { -1, 1 }.Select(side => UIBuilder.MakeRope(sign, side * 150f, ropeTop, FirstButton + 3f * ButtonStep + 30f - ropeTop)).ToArray();
        UIBuilder.PlaceFromTop(UIBuilder.MakeSign("Title", sign, "Trailhead", SignWidth, TitleHeight, 84), TitleTop, SignWidth, TitleHeight);

        Image small = UIBuilder.MakePlank("Maker", sign, HixzStyle.BoardWood, 220, 44, 2);
        UIBuilder.PlaceFromTop(small.rectTransform, TitleTop + TitleHeight + 16f, 220f, 44f);
        Text maker = UIBuilder.MakeText("Text", small.transform, "A HIXZ game", 20, FontStyle.Bold, TextAnchor.MiddleCenter);
        UIBuilder.AddShadow(maker, 0.45f, 1.5f);
        UIBuilder.Stretch(maker.rectTransform);

        menu.buttonStep = ButtonStep;
        menu.continueButton = MakeButton("ContinueButton", sign, "Continue", FirstButton, 0);
        menu.otherButtons = UIBuilder.MakeRect("OtherButtons", sign);
        UIBuilder.PlaceFromTop(menu.otherButtons, FirstButton + ButtonStep, ButtonWidth, ButtonStep * 3f);
        menu.newButton = MakeButton("NewHikeButton", menu.otherButtons, "New hike", 0f, 1);
        menu.settingsButton = MakeButton("SettingsButton", menu.otherButtons, "Settings", ButtonStep, 2);
        menu.quitButton = MakeButton("QuitButton", menu.otherButtons, "Quit", ButtonStep * 2f, 3);

        // Room for a logo: put a picture in this Image and switch the object on.
        Image logo = UIBuilder.MakeImage("LogoSpot", root, Color.white);
        logo.preserveAspect = true;
        logo.rectTransform.anchorMin = logo.rectTransform.anchorMax = logo.rectTransform.pivot = new Vector2(1f, 0f);
        logo.rectTransform.anchoredPosition = new Vector2(-48f, 48f);
        logo.rectTransform.sizeDelta = new Vector2(150f, 150f);
        logo.gameObject.SetActive(false);

        menu.confirm = PauseMenuSetup.MakePanel("Confirm", root, "New hike", 330, out Transform page);
        Text question = UIBuilder.MakeText("Question", page, "This starts over at the beginning.\nYour current hike will be lost.", 26, FontStyle.Bold, TextAnchor.MiddleCenter);
        UIBuilder.AddShadow(question, 0.45f, 1.5f);
        UIBuilder.PlaceFromTop(question.rectTransform, 14f, 520f, 84f);
        menu.startOverButton = PauseMenuSetup.MakeButton("StartOverButton", page, "Start over", 127f, 1);
        menu.keepButton = PauseMenuSetup.MakeButton("KeepButton", page, "Keep my hike", 238f, 2);
        menu.confirm.SetActive(false);

        menu.black = UIBuilder.MakeImage("Black", root, Color.clear);
        UIBuilder.Stretch(menu.black.rectTransform);
    }

    // Its end points the way, like the signs along the trail.
    private static Button MakeButton(string name, Transform parent, string label, float top, int number)
    {
        Button button = UIBuilder.MakeButton(name, parent, label, ButtonWidth, ButtonHeight, 30, number, arrow: true);
        UIBuilder.PlaceFromTop((RectTransform)button.transform, top, ButtonWidth, ButtonHeight);
        return button;
    }

    // Big, very thin clouds that drift between the trees below the camera.
    private static GameObject BuildMist(StartMenu menu)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MistPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SoftParticlesEnabled", 1f);
            material.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 3f, 0f, 0f));
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_SOFTPARTICLES_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetTexture("_BaseMap", HudSetup.DrawSprite("SoftCloud", 64, 0f, p =>
            {
                float out01 = Mathf.Clamp01(1f - p.magnitude / 31f);
                return new Vector2(1f, (out01 * out01 * (3f - 2f * out01) - 0.5f) / HudSetup.Sharpness);
            }).texture);
            AssetDatabase.CreateAsset(material, MistPath);
        }

        GameObject go = new GameObject("Mist", typeof(ParticleSystem));
        Undo.RegisterCreatedObjectUndo(go, "Setup Start Menu");
        go.transform.SetParent(menu.transform, false);
        Quaternion ahead = Quaternion.Euler(0f, menu.viewAngles.y, 0f);
        go.transform.SetPositionAndRotation(menu.viewPosition + ahead * new Vector3(0f, -5.5f, 26f), ahead);

        ParticleSystem mist = go.GetComponent<ParticleSystem>();
        ParticleSystem.MainModule main = mist.main;
        main.loop = main.playOnAwake = main.prewarm = true;
        main.duration = 20f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(9f, 17f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 0.86f, 0.78f, 0.13f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        ParticleSystem.EmissionModule emission = mist.emission;
        emission.rateOverTime = 2.2f;
        ParticleSystem.ShapeModule shape = mist.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(56f, 2.5f, 34f);
        ParticleSystem.VelocityOverLifetimeModule move = mist.velocityOverLifetime;
        move.enabled = true;
        move.space = ParticleSystemSimulationSpace.World;
        move.x = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
        move.y = new ParticleSystem.MinMaxCurve(0f, 0.04f);
        move.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        ParticleSystem.ColorOverLifetimeModule color = mist.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
        ParticleSystemRenderer look = go.GetComponent<ParticleSystemRenderer>();
        look.sharedMaterial = material;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.receiveShadows = false;
        go.SetActive(false);
        return go;
    }
}
