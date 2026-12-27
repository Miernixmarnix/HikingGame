using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Connects the sliders on the Settings page to GameSettings. Changes apply immediately.
// The rows for music, sound effects and atmosphere are copies of the volume row, made here when the page first opens,
// so both menus have them in every scene.
public class SettingsPanel : MonoBehaviour
{
    [Header("Volume")]
    public Slider volumeSlider;
    public Text volumeValue;

    [Header("Mouse Sensitivity")]
    public Slider sensitivitySlider;
    public Text sensitivityValue;

    [Header("Field of View")]
    public Slider fieldOfViewSlider;
    public Text fieldOfViewValue;

    [Header("Fullscreen")]
    public Toggle fullscreenToggle;

    // From the top of the page, in units of the canvas (1080 high).
    private const float PageTop = 66f, PageHeight = 940f, FirstRow = 108f, RowStep = 88f, BackTop = 836f;

    private Slider musicSlider, effectsSlider, atmosphereSlider;
    private Text musicValue, effectsValue, atmosphereValue;
    private readonly Dictionary<Slider, int> notches = new Dictionary<Slider, int>();
    private Action example;
    private float changedAt;

    private void Awake()
    {
        MakeVolumeRows();

        // Ranges go in before the listeners, because changing one can move the slider.
        SetRange(volumeSlider, 0f, 1f);
        SetRange(sensitivitySlider, GameSettings.MinSensitivity, GameSettings.MaxSensitivity);
        SetRange(fieldOfViewSlider, GameSettings.MinFieldOfView, GameSettings.MaxFieldOfView);
        fieldOfViewSlider.wholeNumbers = true;

        volumeSlider.onValueChanged.AddListener(value => { GameSettings.MasterVolume = value; RefreshLabels(); });
        musicSlider.onValueChanged.AddListener(value => { GameSettings.MusicVolume = value; RefreshLabels(); });
        effectsSlider.onValueChanged.AddListener(value => { GameSettings.EffectsVolume = value; RefreshLabels(); PlayLater(GameSound.PlayEffectExample); });
        atmosphereSlider.onValueChanged.AddListener(value => { GameSettings.AtmosphereVolume = value; RefreshLabels(); PlayLater(GameSound.PlayAtmosphereExample); });
        sensitivitySlider.onValueChanged.AddListener(value => { GameSettings.MouseSensitivity = value; RefreshLabels(); });
        fieldOfViewSlider.onValueChanged.AddListener(value => { GameSettings.FieldOfView = value; RefreshLabels(); });
        fullscreenToggle.onValueChanged.AddListener(value => { GameSettings.SetFullscreen(value); MenuSounds.Play(MenuSound.Switch); });
        foreach (Slider slider in Sliders) slider.onValueChanged.AddListener(value => Tick(slider));
    }

    // Reads the current values each time the page opens. Alt+Enter can change fullscreen outside
    // this menu, for example.
    private void OnEnable()
    {
        volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        effectsSlider.SetValueWithoutNotify(GameSettings.EffectsVolume);
        atmosphereSlider.SetValueWithoutNotify(GameSettings.AtmosphereVolume);
        example = null;
        sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        fieldOfViewSlider.SetValueWithoutNotify(GameSettings.FieldOfView);
        fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        foreach (Slider slider in Sliders) notches[slider] = NotchOf(slider);
        RefreshLabels();
    }

    private Slider[] Sliders => new[] { volumeSlider, musicSlider, effectsSlider, atmosphereSlider, sensitivitySlider, fieldOfViewSlider };

    private const int NotchCount = 20; // one for every 5%

    private static int NotchOf(Slider slider) => Mathf.RoundToInt(slider.normalizedValue * NotchCount);

    // A whole step away from the last notch, so a slider that trembles on one spot stays silent.
    private void Tick(Slider slider)
    {
        if (Mathf.Abs(slider.normalizedValue * NotchCount - notches[slider]) < 0.99f) return;
        notches[slider] = NotchOf(slider);
        MenuSounds.Tick();
    }

    // An example is heard when the mouse lets go of the slider, or shortly after the last arrow key.
    private void PlayLater(Action play)
    {
        example = play;
        changedAt = Time.unscaledTime;
    }

    private void Update()
    {
        if (example == null || Mouse.current != null && Mouse.current.leftButton.isPressed) return;
        bool dragged = Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
        if (!dragged && Time.unscaledTime < changedAt + 0.3f) return;
        example();
        example = null;
    }

    private void MakeVolumeRows()
    {
        RectTransform page = (RectTransform)transform, volume = RowOf(volumeSlider);
        volumeSlider.GetComponent<MenuLine>().label.text = "Main volume";
        musicSlider = CopyRow("Music", out musicValue);
        effectsSlider = CopyRow("Sound effects", out effectsValue);
        atmosphereSlider = CopyRow("Atmosphere", out atmosphereValue);

        page.anchoredPosition = new Vector2(page.anchoredPosition.x, -PageTop);
        page.sizeDelta = new Vector2(page.sizeDelta.x, PageHeight);
        RectTransform[] rows =
        {
            volume, RowOf(musicSlider), RowOf(effectsSlider), RowOf(atmosphereSlider), RowOf(sensitivitySlider), RowOf(fieldOfViewSlider),
            (RectTransform)GetComponentInChildren<KeyRow>(true).transform, (RectTransform)fullscreenToggle.transform,
        };
        for (int i = 0; i < rows.Length; i++) SetTop(rows[i], FirstRow + RowStep * i);
        SetTop((RectTransform)fullscreenToggle.navigation.selectOnDown.transform, BackTop); // BACK

        // The arrow keys go past the new rows too.
        Selectable[] order = { volumeSlider, musicSlider, effectsSlider, atmosphereSlider, sensitivitySlider };
        for (int i = 0; i < order.Length; i++)
        {
            Navigation navigation = order[i].navigation;
            if (i > 0) navigation.selectOnUp = order[i - 1];
            if (i + 1 < order.Length) navigation.selectOnDown = order[i + 1];
            order[i].navigation = navigation;
        }
    }

    private Slider CopyRow(string content, out Text value)
    {
        RectTransform row = Instantiate(RowOf(volumeSlider), transform);
        row.name = content;
        Slider slider = row.GetComponentInChildren<Slider>(true);
        slider.GetComponent<MenuLine>().label.text = content;
        value = row.Find(volumeValue.name).GetComponent<Text>();
        return slider;
    }

    private static RectTransform RowOf(Slider slider) => (RectTransform)slider.transform.parent;

    private static void SetTop(RectTransform rect, float top) => rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -top);

    private static string Percent(float volume) => $"{Mathf.RoundToInt(volume * 100f)}%";

    private void RefreshLabels()
    {
        volumeValue.text = Percent(GameSettings.MasterVolume);
        musicValue.text = Percent(GameSettings.MusicVolume);
        effectsValue.text = Percent(GameSettings.EffectsVolume);
        atmosphereValue.text = Percent(GameSettings.AtmosphereVolume);
        sensitivityValue.text = $"{GameSettings.MouseSensitivity:0.0}x";
        fieldOfViewValue.text = $"{Mathf.RoundToInt(GameSettings.FieldOfView)}°";
    }

    private static void SetRange(Slider slider, float min, float max)
    {
        slider.minValue = min;
        slider.maxValue = max;
    }
}
