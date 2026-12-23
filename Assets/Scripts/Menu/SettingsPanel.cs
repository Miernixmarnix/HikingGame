using UnityEngine;
using UnityEngine.UI;

// Connects the sliders on the Settings page to GameSettings. Changes apply immediately.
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

    private void Awake()
    {
        // Ranges go in before the listeners, because changing one can move the slider.
        SetRange(volumeSlider, 0f, 1f);
        SetRange(sensitivitySlider, GameSettings.MinSensitivity, GameSettings.MaxSensitivity);
        SetRange(fieldOfViewSlider, GameSettings.MinFieldOfView, GameSettings.MaxFieldOfView);
        fieldOfViewSlider.wholeNumbers = true;

        volumeSlider.onValueChanged.AddListener(value => { GameSettings.MasterVolume = value; RefreshLabels(); });
        sensitivitySlider.onValueChanged.AddListener(value => { GameSettings.MouseSensitivity = value; RefreshLabels(); });
        fieldOfViewSlider.onValueChanged.AddListener(value => { GameSettings.FieldOfView = value; RefreshLabels(); });
        fullscreenToggle.onValueChanged.AddListener(GameSettings.SetFullscreen);
    }

    // Reads the current values each time the page opens. Alt+Enter can change fullscreen outside
    // this menu, for example.
    private void OnEnable()
    {
        volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        fieldOfViewSlider.SetValueWithoutNotify(GameSettings.FieldOfView);
        fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
        RefreshLabels();
    }

    private void RefreshLabels()
    {
        volumeValue.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
        sensitivityValue.text = $"{GameSettings.MouseSensitivity:0.0}x";
        fieldOfViewValue.text = $"{Mathf.RoundToInt(GameSettings.FieldOfView)}°";
    }

    private static void SetRange(Slider slider, float min, float max)
    {
        slider.minValue = min;
        slider.maxValue = max;
    }
}
