using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Saf C# level üretici. MonoBehaviour / AssetDatabase kullanmaz.
/// Aynı (baseSeed, levelIndex, RerollOffset, settings) = aynı level.
/// Renkler: Color sRGB kabul edilir (proje Gamma). Örnekleme OkLCh'de, karışım Oklab'da (Level.GradientColor).
/// </summary>
public static class ColorSortGenerator
{
    /// <summary>Renkten bağımsız kilit sayıları. Fixed + CornerNeighbors + Critical + Free = Size².</summary>
    public struct LockPlan
    {
        public int Size;
        /// <summary>P: sabit desen.</summary>
        public int Fixed;
        /// <summary>K: köşe yakını.</summary>
        public int CornerNeighbors;
        /// <summary>C: kritik.</summary>
        public int Critical;
        /// <summary>F: serbest.</summary>
        public int Free;

        public int Locked => Fixed + CornerNeighbors + Critical;
    }

    /// <param name="levelIndex">0 tabanlı (Level 1 = 0).</param>
    public static void Fill(Level target, int levelIndex, int baseSeed, GeneratorSettings s)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        if (s == null) throw new ArgumentNullException(nameof(s));

        int levelNumber = levelIndex + 1;
        int seed = Hash(baseSeed, levelIndex, target.RerollOffset);
        var rng = new System.Random(seed);

        int size = s.GetSize(levelNumber);
        float contrast = s.GetContrast(levelNumber);

        target.Seed = seed;
        target.Row = size;
        target.Col = size;
        target.BackGroundColor = SampleBackground(rng, s);

        // Köşe renkleri: çamursuz ve eşiği geçen ilk aday; yoksa çamursuzların en iyisi; o da yoksa en iyi aday.
        Color[] best = null;
        float bestDE = float.NegativeInfinity;
        bool bestClean = false;
        int attempts = Mathf.Max(1, s.MaxAttempts);
        for (int i = 0; i < attempts; i++)
        {
            Color[] corners = SampleCorners(rng, contrast, size, s);
            bool clean = IsCleanCorners(corners, s);
            ApplyCorners(target, corners);
            float de = MinPairwiseDeltaE(target);
            if ((clean && !bestClean) || (clean == bestClean && de > bestDE))
            {
                bestDE = de;
                best = corners;
                bestClean = clean;
            }
            if (clean && de >= s.MinPairwiseDeltaE) break;
        }
        ApplyCorners(target, best);
        if (!bestClean || bestDE < s.MinPairwiseDeltaE)
        {
            Debug.LogWarning(
                $"[ColorSortGenerator] Level {levelNumber}: {attempts} denemede uygun köşe bulunamadı " +
                $"(minΔE {bestDE:F2}, eşik {s.MinPairwiseDeltaE:F2}, çamursuz {bestClean}). En iyi aday kullanıldı.");
        }

        target.LockedCells = PickLockedCells(target, levelNumber, s);

        target.Solution = new List<Color>(size * size);
        for (int row = 0; row < size; row++)
            for (int col = 0; col < size; col++)
                target.Solution.Add(Level.GradientColor(target, row, col));

        // Yalnızca bilgi: serbest hücre çokluğu + renk yakınlığı.
        int free = size * size - target.LockedCells.Count;
        float freeNorm = Mathf.Clamp01(free / 64f);
        float closeNorm = Mathf.Clamp01(1f - (bestDE - s.MinPairwiseDeltaE) / Mathf.Max(0.0001f, s.MinPairwiseDeltaE * 3f));
        target.Difficulty = Mathf.Round((0.7f * freeNorm + 0.3f * closeNorm) * 1000f) / 1000f;
    }

    /// <summary>Herhangi iki hücrenin çözüm renkleri arasındaki minimum Oklab ΔE (x100).</summary>
    public static float MinPairwiseDeltaE(Level l)
    {
        int n = l.Row * l.Col;
        if (n < 2) return float.PositiveInfinity;

        var labs = new Vector3[n];
        for (int row = 0; row < l.Row; row++)
            for (int col = 0; col < l.Col; col++)
                labs[row * l.Col + col] = Oklab.FromSrgb(Level.GradientColor(l, row, col));

        float minSq = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float d = (labs[i] - labs[j]).sqrMagnitude;
                if (d < minSq) minSq = d;
            }
        return Mathf.Sqrt(minSq) * 100f;
    }

    /// <summary>Köşe çamur kontrolü: orta tonda düşük chroma ya da kahverengi/zeytin bölgesi.</summary>
    public static bool IsMudCorner(Color c, GeneratorSettings s)
    {
        Vector3 lch = Oklab.ToOklch(c);
        if (lch.x < s.MidToneMaxLightness && lch.y < s.MinCornerChroma) return true;
        if (lch.x < s.MudMaxLightness && lch.z >= s.MudHueRange.x && lch.z <= s.MudHueRange.y) return true;
        return false;
    }

    // ---------------------------------------------------------------- seed

    /// <summary>Deterministik integer hash (platform/runtime bağımsız).</summary>
    public static int Hash(int baseSeed, int levelIndex, int rerollOffset)
    {
        uint h = Mix((uint)baseSeed ^ 0x9E3779B9u);
        h = Mix(h ^ ((uint)levelIndex * 0x85EBCA6Bu));
        h = Mix(h ^ ((uint)rerollOffset * 0xC2B2AE35u));
        return (int)(h & 0x7FFFFFFFu);
    }

    private static uint Mix(uint h)
    {
        h ^= h >> 16;
        h *= 0x7FEB352Du;
        h ^= h >> 15;
        h *= 0x846CA68Bu;
        h ^= h >> 16;
        return h;
    }

    // ---------------------------------------------------------------- renkler

    /// <summary>
    /// Sıra: TL, TR, BL, BR. Bir eksen (seeded) açıklık, diğeri ton ekseni.
    /// Aynı açıklık ucundaki köşeler aynı L, aynı ton ucundakiler aynı ton.
    /// </summary>
    private static Color[] SampleCorners(System.Random rng, float contrast, int size, GeneratorSettings s)
    {
        double c = contrast;
        double need = s.MinPairwiseDeltaE / 100.0 * Math.Max(1, size - 1) * s.SpanMargin;
        double rangeWidth = Math.Max(0.0, s.LightnessRange.y - s.LightnessRange.x);

        // Açıklık ekseni
        double dL = Math.Min(Math.Max(Lerp(s.LightnessSpanHard, s.LightnessSpanEasy, c), need), rangeWidth);
        double lLow = Lerp(s.LightnessRange.x, s.LightnessRange.y - dL, rng.NextDouble());
        double lA = lLow, lB = lLow + dL;
        if (rng.NextDouble() < 0.5) (lA, lB) = (lB, lA);

        // Ton ekseni: kiriş uzunluğu ≈ 2·C·sin(Δh/2) en az "need" olsun (üst sınır MaxHueSpan).
        double chroma = s.CornerChroma * Lerp(0.9, 1.1, rng.NextDouble());
        double hueNeed = 2.0 * Math.Asin(Math.Min(1.0, need / (2.0 * Math.Max(1e-4, chroma)))) * 180.0 / Math.PI;
        double dH = Math.Min(Math.Max(Lerp(s.HueSpanHard, s.HueSpanEasy, c), hueNeed), s.MaxHueSpan);
        double hA = rng.NextDouble() * 360.0;
        double hB = hA + dH * Sign(rng);

        bool lightnessVertical = rng.NextDouble() < 0.5;

        return new[]
        {
            Corner(top: true, right: false),  // TL
            Corner(top: true, right: true),   // TR
            Corner(top: false, right: false), // BL
            Corner(top: false, right: true),  // BR
        };

        Color Corner(bool top, bool right)
        {
            double L = lightnessVertical ? (top ? lB : lA) : (right ? lB : lA);
            double h = lightnessVertical ? (right ? hB : hA) : (top ? hB : hA);
            return Oklab.FromOklchInGamut(L, chroma, Wrap360(h));
        }
    }

    private static bool IsCleanCorners(Color[] corners, GeneratorSettings s)
    {
        foreach (var c in corners)
            if (IsMudCorner(c, s)) return false;
        return true;
    }

    private static Color SampleBackground(System.Random rng, GeneratorSettings s)
    {
        double L = Lerp(s.BackgroundLightness.x, s.BackgroundLightness.y, rng.NextDouble());
        double C = s.BackgroundMaxChroma * rng.NextDouble();
        double h = rng.NextDouble() * 360.0;
        return Oklab.FromOklchInGamut(L, C, h);
    }

    private static void ApplyCorners(Level l, Color[] c)
    {
        l.TopLeftColor = c[0];
        l.TopRightColor = c[1];
        l.BottomLeftColor = c[2];
        l.BottomRightColor = c[3];
    }

    // ---------------------------------------------------------------- kilitler

    /// <summary>
    /// Kilit sayıları. Denklemli boyutlarda (5x5+):
    /// A = N² − P, F = round(A·(s + (1−s)·t)), E = A − F, C = round(E·k),
    /// K = E − C (maksimuma ve çift sayıya indirilir, artan C'ye). Diğerlerinde: P + eski kritik sayısı.
    /// </summary>
    public static LockPlan GetLockPlan(int levelNumber, GeneratorSettings s)
    {
        int size = s.GetSize(levelNumber);
        int n = size * size;
        int maxLocked = Mathf.Max(0, n - 2);
        GeneratorSettings.LockRule rule = s.GetLockRule(size);

        int p = Mathf.Min(FixedCells(size, rule).Count, maxLocked);
        int a = n - p;
        int k = 0, c;

        if (rule.UseEquation)
        {
            double t = s.GetBandProgress(levelNumber);
            double fs = s.FreeRatioStart;
            int f = Mathf.Clamp(GeneratorSettings.RoundHalfUp(a * (fs + (1.0 - fs) * t)), 0, a);
            int e = a - f;
            c = GeneratorSettings.RoundHalfUp(e * (double)s.CriticalShare);
            k = e - c;
            int maxK = Mathf.Min(rule.MaxCornerNeighbors, CornerNeighborOrder(size, rule.NeighborKind).Count);
            k = Mathf.Min(k, maxK);
            k -= k % 2; // simetri: 180° çiftler
            c = e - k;
        }
        else
        {
            c = s.GetLegacyCriticalCount(levelNumber);
        }

        // En az 2 serbest hücre: önce kritik, sonra köşe yakını (çift kalarak) azaltılır.
        int over = p + k + c - maxLocked;
        if (over > 0) { int d = Mathf.Min(over, c); c -= d; over -= d; }
        while (over > 0 && k >= 2) { k -= 2; over -= 2; }

        return new LockPlan { Size = size, Fixed = p, CornerNeighbors = k, Critical = c, Free = n - p - k - c };
    }

    /// <summary>Renkten bağımsız kilitler: sabit desen + köşe yakını (180° simetrik çiftler).</summary>
    public static HashSet<Vector2Int> PatternCells(int size, int levelNumber, GeneratorSettings s)
    {
        LockPlan plan = GetLockPlan(levelNumber, s);
        var rule = s.GetLockRule(size);
        var locked = new HashSet<Vector2Int>();

        foreach (var p in FixedCells(size, rule))
        {
            if (locked.Count >= plan.Fixed) break;
            locked.Add(p);
        }

        int added = 0;
        foreach (var p in CornerNeighborOrder(size, rule.NeighborKind))
        {
            if (added >= plan.CornerNeighbors) break;
            if (locked.Add(p)) added++;
        }
        return locked;
    }

    /// <summary>Sabit desen hücreleri (row, col).</summary>
    private static List<Vector2Int> FixedCells(int size, GeneratorSettings.LockRule rule)
    {
        var cells = new List<Vector2Int>();
        if (size < 2 || rule.Pattern == GeneratorSettings.FixedLockPattern.None) return cells;
        int last = size - 1;
        cells.Add(new Vector2Int(0, 0));
        cells.Add(new Vector2Int(0, last));
        cells.Add(new Vector2Int(last, 0));
        cells.Add(new Vector2Int(last, last));
        if (rule.Pattern == GeneratorSettings.FixedLockPattern.CornersAndCenter && size % 2 == 1)
            cells.Add(new Vector2Int(last / 2, last / 2));
        if (rule.Pattern == GeneratorSettings.FixedLockPattern.CornersAndCenterDiagonal && size % 2 == 0)
        {
            cells.Add(new Vector2Int(size / 2 - 1, size / 2 - 1)); // sol alt
            cells.Add(new Vector2Int(size / 2, size / 2));         // sağ üst
        }
        return cells;
    }

    /// <summary>
    /// Köşe yakını adaylar, 180° dönme simetrik çiftler halinde sabit sırada.
    /// Yatay+dikey: önce 4 yatay komşu (aynı satır), sonra 4 dikey.
    /// </summary>
    private static List<Vector2Int> CornerNeighborOrder(int size, GeneratorSettings.CornerNeighborKind kind)
    {
        int last = size - 1;
        var list = new List<Vector2Int>();
        if (size < 4) return list;
        if (kind == GeneratorSettings.CornerNeighborKind.Diagonal)
        {
            list.Add(new Vector2Int(1, 1)); list.Add(new Vector2Int(last - 1, last - 1));
            list.Add(new Vector2Int(1, last - 1)); list.Add(new Vector2Int(last - 1, 1));
        }
        else
        {
            list.Add(new Vector2Int(0, 1)); list.Add(new Vector2Int(last, last - 1));
            list.Add(new Vector2Int(0, last - 1)); list.Add(new Vector2Int(last, 1));
            list.Add(new Vector2Int(1, 0)); list.Add(new Vector2Int(last - 1, last));
            list.Add(new Vector2Int(1, last)); list.Add(new Vector2Int(last - 1, 0));
        }
        return list;
    }

    /// <summary>Desen + kritik kilitler. Vector2Int(row, col), sıralı. Köşe renkleri atanmış olmalı.</summary>
    private static List<Vector2Int> PickLockedCells(Level l, int levelNumber, GeneratorSettings s)
    {
        LockPlan plan = GetLockPlan(levelNumber, s);
        var locked = PatternCells(l.Row, levelNumber, s);
        if (plan.Critical > 0) AddCriticalCells(l, locked, plan.Critical);

        var result = new List<Vector2Int>(locked);
        result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return result;
    }

    /// <summary>
    /// Açgözlü: serbest hücreler arasında diğer serbest hücrelere en küçük ΔE'ye sahip olanı kilitle, tekrarla.
    /// Eşitlikte row-major sırada ilk hücre.
    /// </summary>
    private static void AddCriticalCells(Level l, HashSet<Vector2Int> locked, int count)
    {
        int rows = l.Row, cols = l.Col, n = rows * cols;
        var labs = new Vector3[n];
        var isLocked = new bool[n];
        for (int row = 0; row < rows; row++)
            for (int col = 0; col < cols; col++)
            {
                int i = row * cols + col;
                labs[i] = Oklab.FromSrgb(Level.GradientColor(l, row, col));
                isLocked[i] = locked.Contains(new Vector2Int(row, col));
            }

        for (int k = 0; k < count; k++)
        {
            int best = -1;
            float bestSq = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                if (isLocked[i]) continue;
                float minSq = float.PositiveInfinity;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || isLocked[j]) continue;
                    float d = (labs[i] - labs[j]).sqrMagnitude;
                    if (d < minSq) minSq = d;
                }
                if (minSq < bestSq) { bestSq = minSq; best = i; }
            }
            if (best < 0) break;
            isLocked[best] = true;
            locked.Add(new Vector2Int(best / cols, best % cols));
        }
    }

    // ---------------------------------------------------------------- yardımcılar

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double Wrap360(double h) => ((h % 360.0) + 360.0) % 360.0;
    private static int Sign(System.Random rng) => rng.NextDouble() < 0.5 ? -1 : 1;
}
