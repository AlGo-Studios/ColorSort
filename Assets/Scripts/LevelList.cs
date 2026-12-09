using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "LevelList", menuName = "ColorSort/Level List")]
public class LevelList : ScriptableObject
{
    // GEÇİCİ: Son level'dan sonra başa dön. Yeni level'lar eklenince burayı değiştir.
    public const bool WrapAfterLast = true;

    public List<Level> Levels = new List<Level>();

    /// <summary>1 tabanlı level numarasına karşılık gelen level. Liste boşsa null.</summary>
    public Level GetLevel(int levelNum)
    {
        if (Levels == null || Levels.Count == 0) return null;
        if (levelNum < 1) levelNum = 1;

        int index = levelNum - 1;
        if (index >= Levels.Count)
        {
#pragma warning disable CS0162 // WrapAfterLast sabit; dallardan biri erişilemez
            index = WrapAfterLast ? index % Levels.Count : Levels.Count - 1;
#pragma warning restore CS0162
        }
        return Levels[index];
    }
}
