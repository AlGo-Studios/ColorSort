using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "GeneratorSettings", menuName = "ColorSort/Generator Settings")]
public class GeneratorSettings : ScriptableObject
{
    public enum FixedLockPattern
    {
        None,
        Corners,
        /// <summary>4 köşe + orta hücre (tek kenarlı grid).</summary>
        CornersAndCenter,
        /// <summary>4 köşe + ortadaki 4 hücreden sol alt ve sağ üst (çift kenarlı grid).</summary>
        CornersAndCenterDiagonal,
        /// <summary>Yalnızca iki çapraz köşe: görsel sol üst (size-1, 0) ve görsel sağ alt (0, size-1).</summary>
        DiagonalCorners,
    }

    public enum CornerNeighborKind
    {
        /// <summary>Köşe başına 1: çapraz komşu.</summary>
        Diagonal,
        /// <summary>Köşe başına 2: yatay + dikey komşu (1 kalınca yatay).</summary>
        Orthogonal,
    }

    [Serializable]
    public struct LockRule
    {
        [Tooltip("Kare grid kenar uzunluğu.")]
        public int Size;
        public FixedLockPattern Pattern;
        public CornerNeighborKind NeighborKind;
        [Tooltip("Köşe yakını kilit üst sınırı (denklemde K buna ve çift sayıya indirilir).")]
        public int MaxCornerNeighbors;
        [Tooltip("true: kilit denklemi (F/E/C/K). false: yalnızca sabit desen + CriticalStart→End.")]
        public bool UseEquation;
        [Tooltip("Denklem kullanılmıyorsa: kritik kilit sayısı, bant başında.")]
        public int CriticalStart;
        [Tooltip("Denklem kullanılmıyorsa: kritik kilit sayısı, bant sonunda.")]
        public int CriticalEnd;

        public LockRule(int size, FixedLockPattern pattern, CornerNeighborKind kind,
            int maxCornerNeighbors, bool useEquation, int criticalStart, int criticalEnd)
        {
            Size = size; Pattern = pattern; NeighborKind = kind;
            MaxCornerNeighbors = maxCornerNeighbors; UseEquation = useEquation;
            CriticalStart = criticalStart; CriticalEnd = criticalEnd;
        }
    }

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
        new SizeBand(6, 4),
        new SizeBand(21, 5),
        new SizeBand(46, 6),
        new SizeBand(66, 7),
        new SizeBand(86, 8),
    };

    [Tooltip("Kontrast eğrisi ve son bandın uzunluğu için toplam level sayısı.")]
    public int LevelSpan = 100;

    [Header("Kilitler (boyut başına)")]
    public List<LockRule> LockRules = new List<LockRule>
    {
        new LockRule(3, FixedLockPattern.None, CornerNeighborKind.Diagonal, 0, false, 0, 0),
        new LockRule(4, FixedLockPattern.DiagonalCorners, CornerNeighborKind.Diagonal, 0, false, 0, 0),
        new LockRule(5, FixedLockPattern.DiagonalCorners, CornerNeighborKind.Diagonal, 0, false, 0, 0),
        new LockRule(6, FixedLockPattern.Corners, CornerNeighborKind.Diagonal, 4, true, 0, 0),
        new LockRule(7, FixedLockPattern.CornersAndCenter, CornerNeighborKind.Orthogonal, 8, true, 0, 0),
        new LockRule(8, FixedLockPattern.CornersAndCenterDiagonal, CornerNeighborKind.Orthogonal, 8, true, 0, 0),
    };

    [Header("Kilit denklemi (UseEquation): F = round(A·(s + (1−s)·t)), C = round(E·k)")]
    [Tooltip("s: bant başında desen dışı hücrelerin serbest oranı.")]
    [Range(0f, 1f)] public float FreeRatioStart = 0.75f;
    [Tooltip("k: ek kilitlerin kritik payı (kalanı köşe yakını).")]
    [Range(0f, 1f)] public float CriticalShare = 0.4f;

    [Header("Köşe kontrastı (tüm level'lar boyunca, 1 = kolay)")]
    [Range(0f, 1f)] public float ContrastStart = 1f;
    [Range(0f, 1f)] public float ContrastEnd = 0.3f;

    [Header("Renk v2: merkez + Oklab'da dik iki vektör (açıklık u_L, ton u_h)")]
    [Tooltip("Merkez rengin OkLCh açıklık aralığı (tarama her tonda en iyi merkezi seçer).")]
    public Vector2 CenterLightness = new Vector2(0.45f, 0.85f);
    [Tooltip("Merkez rengin OkLCh chroma aralığı.")]
    public Vector2 CenterChroma = new Vector2(0.10f, 0.14f);
    [Tooltip("Ton ailesi: h = HueOrigin + L·137.5° + sapma.")]
    public float HueOrigin = 0f;
    [Tooltip("Seeded ton sapması (derece, ±). Gamut sığmazsa HueJitterWide'a genişler.")]
    public float HueJitter = 15f;
    public float HueJitterWide = 30f;
    [Tooltip("Esnek minΔE aşaması (normal aşamalarda geçen aday yoksa): ham ton ± bu pencere (derece).")]
    public float FlexHueWindow = 45f;
    [Tooltip("Esnek minΔE aşamasında merkez chroma alt sınırı (üst sınır CenterChroma.y). MinCellChroma'nın üstünde kalmalı.")]
    public float FlexChromaMin = 0.065f;
    [Tooltip("|u_L| = w·|u_h|.")]
    public float LightnessWeight = 0.8f;
    [Tooltip("|u_h| (Oklab uzunluğu), kontrast 1 (kolay).")]
    public float HueVectorEasy = 0.16f;
    [Tooltip("|u_h| (Oklab uzunluğu), kontrast 0 (zor). Alt sınır: eşik × (N−1) / w.")]
    public float HueVectorHard = 0.10f;
    [Tooltip("Bu level'dan önce yönelim hep düz.")]
    public int DiagonalFromLevel = 21;
    [Tooltip("Çapraz yönelim olasılığı: DiagonalFromLevel'da x, LevelSpan'de y.")]
    public Vector2 DiagonalChance = new Vector2(0.10f, 0.50f);

    [Header("Çamur yasağı (bütün hücreler)")]
    [Tooltip("Orta tonlarda (L < MidToneMaxLightness) en düşük chroma.")]
    public float MinCellChroma = 0.06f;
    public float MidToneMaxLightness = 0.80f;
    [Tooltip("Kahverengi/zeytin ton aralığı (derece); bu tonlarda L < MudMaxLightness yasak.")]
    public Vector2 MudHueRange = new Vector2(40f, 115f);
    public float MudMaxLightness = 0.65f;

    [Header("Doğrulama")]
    [Tooltip("Herhangi iki hücre arasındaki minimum Oklab ΔE (x100). JND ≈ 2. 8x8'de ~3.5 üstü gamut nedeniyle zor.")]
    public float MinPairwiseDeltaE = 3f;
    [Tooltip("minΔE tabanı 8x8'de (x100). N ≤ 5: MinPairwiseDeltaE; arada doğrusal. Hiç aday geçmezse |u_h| küçültülür, taban altına inilmez.")]
    public float MinDeltaEFloorLarge = 2.5f;
    [Tooltip("Her hücrenin arka plana en düşük Oklab ΔE'si (x100).")]
    public float MinBackgroundDeltaE = 6f;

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

    /// <summary>Boyutun kilit kuralı; tabloda yoksa kilitsiz kural.</summary>
    public LockRule GetLockRule(int size)
    {
        if (LockRules != null)
            foreach (var r in LockRules)
                if (r.Size == size) return r;
        return new LockRule(size, FixedLockPattern.None, CornerNeighborKind.Diagonal, 0, false, 0, 0);
    }

    /// <summary>Denklem kullanmayan boyutlar için kritik kilit sayısı (CriticalStart → End).</summary>
    public int GetLegacyCriticalCount(int levelNumber)
    {
        LockRule r = GetLockRule(GetSize(levelNumber));
        return Mathf.Max(0, RoundHalfUp(Mathf.Lerp(r.CriticalStart, r.CriticalEnd, GetBandProgress(levelNumber))));
    }

    /// <summary>Yarım yukarı yuvarlama (banker's rounding değil).</summary>
    public static int RoundHalfUp(double x) => (int)Math.Floor(x + 0.5 + 1e-9);

    /// <summary>Çapraz yönelim olasılığı; DiagonalFromLevel'dan önce 0.</summary>
    public float GetDiagonalChance(int levelNumber)
    {
        if (levelNumber < DiagonalFromLevel) return 0f;
        int span = Mathf.Max(1, LevelSpan - DiagonalFromLevel);
        return Mathf.Lerp(DiagonalChance.x, DiagonalChance.y, (float)(levelNumber - DiagonalFromLevel) / span);
    }

    /// <summary>minΔE tabanı: N ≤ 5 → MinPairwiseDeltaE, 8x8 → MinDeltaEFloorLarge, arada doğrusal.</summary>
    public float GetMinDeltaEFloor(int size)
        => Mathf.Lerp(MinPairwiseDeltaE, MinDeltaEFloorLarge, Mathf.Clamp01((size - 5) / 3f));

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
