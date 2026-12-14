using UnityEngine;

public static class LevelProgress
{
    public const string MaxUnlockedKey = "MaxUnlockedLevel";
    public const string TutorialDoneKey = "TutorialDone";
    public const int DefaultTotalLevels = 100;
    private const int StaleBestKeyMargin = 50;

    public static bool IsTutorialDone =>
        PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1 || MaxUnlockedLevel > 1;

    public static void CompleteTutorial()
    {
        PlayerPrefs.SetInt(TutorialDoneKey, 1);
        PlayerPrefs.Save();
    }

    public static int CurrentLevel =>
        Mathf.Max(1, PlayerPrefs.GetInt(GameManager.LevelKey, 1));

    // Eski kayıt: MaxUnlockedLevel yoksa Level esas alınır.
    public static int MaxUnlockedLevel =>
        Mathf.Max(PlayerPrefs.GetInt(MaxUnlockedKey, 1), CurrentLevel);

    public static bool IsUnlocked(int level) => level >= 1 && level <= MaxUnlockedLevel;

    public static int GetBestMoves(int level) => PlayerPrefs.GetInt("Best" + level, 0);

    public static bool IsCompleted(int level) => GetBestMoves(level) > 0;

    /// <summary>Kilitliyse hiçbir şey yazmaz, false döner.</summary>
    public static bool SelectLevel(int level)
    {
        if (!IsUnlocked(level)) return false;
        Write(level, MaxUnlockedLevel);
        return true;
    }

    /// <summary>Sonraki level'ı seçer; en yüksek açık level'ı asla düşürmez.</summary>
    public static void CompleteLevel(int level) =>
        CompleteLevel(level, DefaultTotalLevels);

    /// <summary>
    /// Toplam level sayısını bilen sürüm: MaxUnlocked asla totalLevels'ı aşmaz;
    /// son level bitince CurrentLevel sarma kuralını izler (LevelList.WrapAfterLast ? 1 : total).
    /// </summary>
    public static void CompleteLevel(int level, int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        int next = level + 1;
        if (next > totalLevels)
        {
#pragma warning disable CS0162 // WrapAfterLast sabit; dallardan biri erişilemez
            next = LevelList.WrapAfterLast ? 1 : totalLevels;
#pragma warning restore CS0162
        }
        int max = Mathf.Min(totalLevels, Mathf.Max(MaxUnlockedLevel, level + 1));
        Write(next, max);
    }

    public static void ResetAll(int totalLevels = DefaultTotalLevels)
    {
        PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.DeleteKey(MaxUnlockedKey);
        PlayerPrefs.DeleteKey(GameManager.LevelKey);
        for (int i = 1; i <= totalLevels + StaleBestKeyMargin; i++)
            PlayerPrefs.DeleteKey("Best" + i);
        PlayerPrefs.Save();
    }

    private static void Write(int current, int max)
    {
        PlayerPrefs.SetInt(MaxUnlockedKey, max);
        PlayerPrefs.SetInt(GameManager.LevelKey, current);
        PlayerPrefs.Save();
    }
}
