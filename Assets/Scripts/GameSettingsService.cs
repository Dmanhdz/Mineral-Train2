using UnityEngine;

public static class GameSettingsService
{
    public const string MusicEnabledKey = "MusicEnabled";
    public const string SoundEnabledKey = "SoundEnabled";
    public const string HapticsEnabledKey = "HapticsEnabled";
    public const string LanguageIndexKey = "LanguageIndex";

    public static bool MusicEnabled
    {
        get => PlayerPrefs.GetInt(MusicEnabledKey, 1) != 0;
        set => SetMusicEnabled(value);
    }

    public static bool SoundEnabled
    {
        get => PlayerPrefs.GetInt(SoundEnabledKey, 1) != 0;
        set => SetSoundEnabled(value);
    }

    public static bool HapticsEnabled
    {
        get => PlayerPrefs.GetInt(HapticsEnabledKey, 1) != 0;
        set => SetHapticsEnabled(value);
    }

    public static int LanguageIndex
    {
        get => Mathf.Max(0, PlayerPrefs.GetInt(LanguageIndexKey, 0));
        set => SetLanguageIndex(value);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        ApplySoundSetting();
    }

    public static void SetMusicEnabled(bool value)
    {
        PlayerPrefs.SetInt(MusicEnabledKey, value ? 1 : 0);
        PlayerPrefs.Save();
        ApplySoundSetting();
    }

    public static void SetSoundEnabled(bool value)
    {
        PlayerPrefs.SetInt(SoundEnabledKey, value ? 1 : 0);
        PlayerPrefs.Save();
        ApplySoundSetting();
    }

    public static void SetHapticsEnabled(bool value)
    {
        PlayerPrefs.SetInt(HapticsEnabledKey, value ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void SetLanguageIndex(int value)
    {
        PlayerPrefs.SetInt(LanguageIndexKey, Mathf.Max(0, value));
        PlayerPrefs.Save();
    }

    public static void ApplySoundSetting()
    {
        AudioListener.volume = (MusicEnabled || SoundEnabled) ? 1f : 0f;
        AudioManager.RefreshSettings();
    }
}
