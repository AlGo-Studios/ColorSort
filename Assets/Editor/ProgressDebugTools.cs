using UnityEditor;
using UnityEngine;

public static class ProgressDebugTools
{
    [MenuItem("Tools/ColorSort/Reset Progress (Level 1)")]
    public static void ResetProgress()
    {
        LevelProgress.ResetAll();
        Debug.Log("ColorSort: İlerleme sıfırlandı (Level 1).");
    }

    [MenuItem("Tools/ColorSort/Give 5 Hints")]
    public static void GiveHints()
    {
        LevelProgress.AddHints(5);
        Debug.Log("ColorSort: 5 ipucu eklendi, toplam: " + LevelProgress.HintsLeft);
    }

    [MenuItem("Tools/ColorSort/Unlock All Levels (100)")]
    public static void UnlockAllLevels()
    {
        PlayerPrefs.SetInt(LevelProgress.MaxUnlockedKey, 100);
        PlayerPrefs.SetInt(GameManager.LevelKey, 1);
        PlayerPrefs.Save();
        Debug.Log("ColorSort: 100 level açıldı (şu an Level 1 seçili).");
    }
}
