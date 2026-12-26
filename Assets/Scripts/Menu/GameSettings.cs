using UnityEngine;

// The player's options, remembered between sessions in PlayerPrefs. SettingsPanel changes them;
// CameraController reads the mouse and view values. Fullscreen is not stored here because Unity
// already remembers the window mode itself.
public static class GameSettings
{
    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 3f;
    public const float MinFieldOfView = 50f;
    public const float MaxFieldOfView = 100f;

    private const string VolumeKey = "Settings.MasterVolume";
    private const string MusicKey = "Settings.MusicVolume";
    private const string EffectsKey = "Settings.EffectsVolume";
    private const string AtmosphereKey = "Settings.AtmosphereVolume";
    private const string SensitivityKey = "Settings.MouseSensitivity";
    private const string FieldOfViewKey = "Settings.FieldOfView";

    // 0 (silent) to 1 (full).
    public static float MasterVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        set
        {
            PlayerPrefs.SetFloat(VolumeKey, value);
            ApplyVolume();
        }
    }

    // The three kinds of sound, 0 to 1 as well. GameSound gives them to the mixer.
    public static float MusicVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        set => PlayerPrefs.SetFloat(MusicKey, value);
    }

    public static float EffectsVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
        set => PlayerPrefs.SetFloat(EffectsKey, value);
    }

    public static float AtmosphereVolume
    {
        get => Mathf.Clamp01(PlayerPrefs.GetFloat(AtmosphereKey, 1f));
        set => PlayerPrefs.SetFloat(AtmosphereKey, value);
    }

    // Multiplies CameraController.mouseSensitivity, so 1 is the speed tuned in the Inspector.
    public static float MouseSensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
        set => PlayerPrefs.SetFloat(SensitivityKey, value);
    }

    // Vertical field of view in degrees.
    public static float FieldOfView
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(FieldOfViewKey, 60f), MinFieldOfView, MaxFieldOfView);
        set => PlayerPrefs.SetFloat(FieldOfViewKey, value);
    }

    // Squared because hearing is not linear: this makes the middle of the slider sound like half.
    public static void ApplyVolume()
    {
        AudioListener.volume = MasterVolume * MasterVolume;
    }

    // Has no visible effect in the Editor's Game view, only in a built game.
    public static void SetFullscreen(bool fullscreen)
    {
        Resolution display = Screen.currentResolution;
        if (fullscreen)
        {
            Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
        }
        else
        {
            Screen.SetResolution(display.width * 3 / 4, display.height * 3 / 4, FullScreenMode.Windowed);
        }
    }
}
