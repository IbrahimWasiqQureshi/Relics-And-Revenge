using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
// GameSettings  =  every option of the Settings screen, saved and applied
//
// Saved as JSON in PlayerPrefs ("Settings.v2"), applied when the game
// starts and whenever you press Apply. Other scripts read:
//   GameSettings.LookSensitivity / InvertY   (camera)
//   GameSettings.CameraShake                 (CameraShake)
//   GameSettings.Subtitles                   (AncientVoice)
// =====================================================================

[Serializable]
public class SettingsData
{
    // graphics
    public int displayMode = 0;          // 0 fullscreen, 1 borderless, 2 windowed
    public int resolutionW = 0, resolutionH = 0;   // 0 = desktop resolution
    public int quality = -1;             // -1 = project default
    public int brightness = 50;          // 0..100, 50 = unchanged
    public int antiAliasing = 2;         // 0, 2, 4, 8
    public bool vsync = true;
    public int frameLimit = 60;          // 30, 60, 120, 144, 0 = unlimited

    // audio
    public int masterVolume = 100;
    public bool audioInBackground = false;

    // controls
    public int mouseSensitivity = 100;   // %
    public int padSensitivity = 100;     // %
    public bool invertY = false;

    // gameplay
    public int cameraShake = 100;        // %
    public bool subtitles = true;

    public SettingsData Clone() { return (SettingsData)MemberwiseClone(); }

    public bool SameAs(SettingsData o) { return JsonUtility.ToJson(this) == JsonUtility.ToJson(o); }
}

public static class GameSettings
{
    private const string Key = "Settings.v2";
    private static SettingsData current;
    private static bool focused = true;

    public static SettingsData Current
    {
        get
        {
            if (current == null) Load();
            return current;
        }
    }

    public static SettingsData Defaults()
    {
        SettingsData d = new SettingsData();
        d.quality = QualitySettings.names.Length - 1 >= 0 ? DefaultQuality() : 0;
        return d;
    }

    // read by gameplay scripts
    public static float LookSensitivity { get { return Current.mouseSensitivity / 100f; } }
    public static float PadSensitivity { get { return Current.padSensitivity / 100f; } }
    public static bool InvertY { get { return Current.invertY; } }
    public static float CameraShake { get { return Current.cameraShake / 100f; } }
    public static bool Subtitles { get { return Current.subtitles; } }
    public static float Brightness { get { return Current.brightness / 100f; } }

    public static void Save(SettingsData d)
    {
        current = d.Clone();
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(current));
        PlayerPrefs.Save();
        ApplyAll();
    }

    private static void Load()
    {
        current = null;
        string json = PlayerPrefs.GetString(Key, "");
        if (!string.IsNullOrEmpty(json))
        {
            try { current = JsonUtility.FromJson<SettingsData>(json); } catch { current = null; }
        }
        if (current == null) current = Defaults();
        if (current.quality < 0) current.quality = DefaultQuality();
    }

    private static int DefaultQuality()
    {
        return QualitySettings.GetQualityLevel();
    }

    // ---------------------------------------------------------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { current = null; focused = true; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Load();
        ApplyAll();
        SceneManager.sceneLoaded += (s, m) => BrightnessEffect.Attach();
        Application.focusChanged += f => { focused = f; ApplyAudio(); };
    }

    public static void ApplyAll()
    {
        SettingsData d = Current;

        if (d.quality >= 0 && d.quality < QualitySettings.names.Length && d.quality != QualitySettings.GetQualityLevel())
            QualitySettings.SetQualityLevel(d.quality, true);
        QualitySettings.antiAliasing = d.antiAliasing;
        QualitySettings.vSyncCount = d.vsync ? 1 : 0;
        Application.targetFrameRate = d.vsync || d.frameLimit <= 0 ? -1 : d.frameLimit;

        if (!Application.isEditor)
        {
            FullScreenMode mode = d.displayMode == 0 ? FullScreenMode.ExclusiveFullScreen
                                : d.displayMode == 1 ? FullScreenMode.FullScreenWindow
                                : FullScreenMode.Windowed;
            int w = d.resolutionW > 0 ? d.resolutionW : Screen.currentResolution.width;
            int h = d.resolutionH > 0 ? d.resolutionH : Screen.currentResolution.height;
            Screen.SetResolution(w, h, mode);
        }

        ApplyAudio();
        BrightnessEffect.Attach();
    }

    private static void ApplyAudio()
    {
        SettingsData d = Current;
        AudioListener.volume = (focused || d.audioInBackground) ? d.masterVolume / 100f : 0f;
    }
}
