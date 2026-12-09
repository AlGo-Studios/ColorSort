using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "GeneratorSettings", menuName = "ColorSort/Generator Settings")]
public class GeneratorSettings : ScriptableObject
{
    [Serializable]
    public struct SizeBand
    {
        [Tooltip("Bu bandın başladığı level numarası (1 tabanlı).")]
        public int FromLevel;
        [Tooltip("Kare grid kenar uzunluğu (3..8).")]
        public int Size;

        public SizeBand(int fromLevel, int size) { FromLevel = fromLevel; Size = size; }
    }

    [Header("Boyut tablosu (FromLevel artan sırada)")]
    public List<SizeBand> SizeTable = new List<SizeBand>
    {
        new SizeBand(1, 3),
        new SizeBand(2, 4),
        new SizeBand(11, 5),
        new SizeBand(26, 6),
        new SizeBand(46, 7),
        new SizeBand(71, 8),
    };

    [Tooltip("Kontrast eğrisi ve son bandın uzunluğu için toplam level sayısı.")]
    public int LevelSpan = 100;

    [Header("Kilit oranı (bant içinde, köşeler dahil)")]
    [Range(0f, 1f)] public float LockRatioStart = 0.5f;
    [Range(0f, 1f)] public float LockRatioEnd = 0.15f;

    [Header("Köşe kontrastı (tüm level'lar boyunca, 1 = kolay)")]
    [Range(0f, 1f)] public float ContrastStart = 1f;
    [Range(0f, 1f)] public float ContrastEnd = 0.3f;

    [Header("Doğrulama")]
    [Tooltip("Herhangi iki hücre arasındaki minimum Oklab ΔE (x100). JND ≈ 2. 8x8'de ~3.5 üstü gamut nedeniyle zor.")]
    public float MinPairwiseDeltaE = 3f;
    public int MaxAttempts = 200;

    [Header("Arka plan (açık nötr, OkLCh)")]
    public Vector2 BackgroundLightness = new Vector2(0.93f, 0.98f);
    public float BackgroundMaxChroma = 0.012f;

    /// <summary>levelNumber 1 tabanlı.</summary>
    public int GetSize(int levelNumber)
    {
        int size = 3;
        GetBand(levelNumber, out int bandIndex, out _, out _);
        if (bandIndex >= 0) size = SizeTable[bandIndex].Size;
        return Mathf.Clamp(size, 3, 8);
    }

    /// <summary>Level'ın kendi boyut bandı içindeki ilerlemesi (0..1).</summary>
    public float GetBandProgress(int levelNumber)
    {
        GetBand(levelNumber, out int bandIndex, out int from, out int to);
        if (bandIndex < 0 || to <= from) return 0f;
        return Mathf.Clamp01((float)(levelNumber - from) / (to - from));
    }

    public float GetLockRatio(int levelNumber)
        => Mathf.Lerp(LockRatioStart, LockRatioEnd, GetBandProgress(levelNumber));

    public float GetContrast(int levelNumber)
    {
        float t = LevelSpan > 1 ? Mathf.Clamp01((float)(levelNumber - 1) / (LevelSpan - 1)) : 0f;
        return Mathf.Lerp(ContrastStart, ContrastEnd, t);
    }

    private void GetBand(int levelNumber, out int bandIndex, out int from, out int to)
    {
        bandIndex = -1;
        from = 1;
        to = 1;
        if (SizeTable == null) return;
        for (int i = 0; i < SizeTable.Count; i++)
        {
            if (SizeTable[i].FromLevel <= levelNumber) bandIndex = i;
        }
        if (bandIndex < 0) return;
        from = SizeTable[bandIndex].FromLevel;
        to = bandIndex + 1 < SizeTable.Count
            ? SizeTable[bandIndex + 1].FromLevel - 1
            : Mathf.Max(from, LevelSpan);
    }
}
