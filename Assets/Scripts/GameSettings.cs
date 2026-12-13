using UnityEngine;

public static class GameSettings
{
    private const string SoundKey = "Settings_Sound";
    private const string HapticsKey = "Settings_Haptics";

    public static bool SoundEnabled
    {
        get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool HapticsEnabled
    {
        get => PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
