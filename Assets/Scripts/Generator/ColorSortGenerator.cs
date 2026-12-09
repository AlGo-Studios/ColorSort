using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Saf C# level üretici. MonoBehaviour / AssetDatabase kullanmaz.
/// Aynı (baseSeed, levelIndex, RerollOffset, settings) = aynı level.
/// Renkler: Color sRGB kabul edilir (proje Gamma). Oklab yalnızca örnekleme ve ΔE için.
/// </summary>
public static class ColorSortGenerator
{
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
        float lockRatio = s.GetLockRatio(levelNumber);

        target.Seed = seed;
        target.Row = size;
        target.Col = size;
        target.BackGroundColor = SampleBackground(rng, s);

        // Köşe renkleri: eşiği geçen ilk aday, yoksa en iyi aday.
        Color[] best = null;
        float bestDE = float.NegativeInfinity;
        int attempts = Mathf.Max(1, s.MaxAttempts);
        for (int i = 0; i < attempts; i++)
        {
            Color[] corners = SampleCorners(rng, contrast);
            ApplyCorners(target, corners);
            float de = MinPairwiseDeltaE(target);
            if (de > bestDE)
            {
                bestDE = de;
                best = corners;
            }
            if (de >= s.MinPairwiseDeltaE) break;
        }
        ApplyCorners(target, best);
        if (bestDE < s.MinPairwiseDeltaE)
        {
            Debug.LogWarning(
                $"[ColorSortGenerator] Level {levelNumber}: {attempts} denemede eşik sağlanamadı " +
                $"(minΔE {bestDE:F2} < {s.MinPairwiseDeltaE:F2}). En iyi aday kullanıldı.");
        }

        target.LockedCells = PickLockedCells(rng, size, lockRatio);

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
                labs[row * l.Col + col] = ToOklab(Level.GradientColor(l, row, col));

        float minSq = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                float d = (labs[i] - labs[j]).sqrMagnitude;
                if (d < minSq) minSq = d;
            }
        return Mathf.Sqrt(minSq) * 100f;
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

    /// <summary>Sıra: TL, TR, BL, BR.</summary>
    private static Color[] SampleCorners(System.Random rng, float contrast)
    {
        double c = contrast;
        double h0 = rng.NextDouble() * 360.0;
        double hueSpan = Lerp(90.0, 200.0, c);
        double hx = hueSpan * Lerp(0.6, 1.0, rng.NextDouble()) * Sign(rng);
        double hy = hueSpan * Lerp(0.6, 1.0, rng.NextDouble()) * Sign(rng);

        double l0 = Lerp(0.58, 0.72, rng.NextDouble());
        double lSpan = Lerp(0.22, 0.42, c);
        double lx = lSpan * Lerp(0.5, 1.0, rng.NextDouble()) * Sign(rng);
        double ly = lSpan * Lerp(0.5, 1.0, rng.NextDouble()) * Sign(rng);

        double chroma = Lerp(0.10, 0.16, c) * Lerp(0.9, 1.1, rng.NextDouble());

        return new[]
        {
            Corner(-1, +1), // TL
            Corner(+1, +1), // TR
            Corner(-1, -1), // BL
            Corner(+1, -1), // BR
        };

        Color Corner(int sx, int sy)
        {
            double L = Math.Min(0.93, Math.Max(0.35, l0 + sx * lx * 0.5 + sy * ly * 0.5));
            double h = h0 + sx * hx * 0.5 + sy * hy * 0.5;
            return OklchToSrgbInGamut(L, chroma, h);
        }
    }

    private static Color SampleBackground(System.Random rng, GeneratorSettings s)
    {
        double L = Lerp(s.BackgroundLightness.x, s.BackgroundLightness.y, rng.NextDouble());
        double C = s.BackgroundMaxChroma * rng.NextDouble();
        double h = rng.NextDouble() * 360.0;
        return OklchToSrgbInGamut(L, C, h);
    }

    private static void ApplyCorners(Level l, Color[] c)
    {
        l.TopLeftColor = c[0];
        l.TopRightColor = c[1];
        l.BottomLeftColor = c[2];
        l.BottomRightColor = c[3];
    }

    // ---------------------------------------------------------------- kilitler

    /// <summary>4 köşe + seeded simetrik/rastgele ek. En az 2 serbest hücre. Vector2Int(row, col).</summary>
    private static List<Vector2Int> PickLockedCells(System.Random rng, int size, float lockRatio)
    {
        int n = size * size;
        int last = size - 1;
        var locked = new HashSet<Vector2Int>
        {
            new Vector2Int(0, 0), new Vector2Int(0, last),
            new Vector2Int(last, 0), new Vector2Int(last, last),
        };

        int target = Mathf.Clamp((int)Math.Floor(lockRatio * n + 0.5), locked.Count, n - 2);
        bool symmetric = rng.NextDouble() < 0.5;

        var candidates = new List<Vector2Int>(n);
        for (int r = 0; r < size; r++)
            for (int c = 0; c < size; c++)
            {
                var p = new Vector2Int(r, c);
                if (!locked.Contains(p)) candidates.Add(p);
            }
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        foreach (var p in candidates)
        {
            if (locked.Count >= target) break;
            if (locked.Contains(p)) continue;
            if (symmetric)
            {
                var mirror = new Vector2Int(last - p.x, last - p.y); // 180° dönme simetrisi
                int add = mirror == p ? 1 : 2;
                if (locked.Count + add > target) continue;
                locked.Add(p);
                locked.Add(mirror);
            }
            else
            {
                locked.Add(p);
            }
        }

        var result = new List<Vector2Int>(locked);
        result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return result;
    }

    // ---------------------------------------------------------------- Oklab

    public static Vector3 ToOklab(Color srgb)
    {
        double r = ToLinear(srgb.r), g = ToLinear(srgb.g), b = ToLinear(srgb.b);
        double l = Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return new Vector3(
            (float)(0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s),
            (float)(1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s),
            (float)(0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s));
    }

    /// <summary>OkLCh → sRGB; gamut dışındaysa chroma ikili aramayla düşürülür.</summary>
    private static Color OklchToSrgbInGamut(double L, double C, double hDeg)
    {
        double hr = hDeg * Math.PI / 180.0;
        double cos = Math.Cos(hr), sin = Math.Sin(hr);

        if (OklabToLinear(L, C * cos, C * sin, out var rgb)) return Encode(rgb);

        double lo = 0, hi = C;
        for (int i = 0; i < 24; i++)
        {
            double mid = (lo + hi) * 0.5;
            if (OklabToLinear(L, mid * cos, mid * sin, out _)) lo = mid; else hi = mid;
        }
        OklabToLinear(L, lo * cos, lo * sin, out rgb);
        return Encode(rgb);
    }

    private static bool OklabToLinear(double L, double a, double b, out (double r, double g, double b) rgb)
    {
        double l = L + 0.3963377774 * a + 0.2158037573 * b;
        double m = L - 0.1055613458 * a - 0.0638541728 * b;
        double s = L - 0.0894841775 * a - 1.2914855480 * b;
        l = l * l * l; m = m * m * m; s = s * s * s;
        rgb = (
            +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
            -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
            -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
        const double eps = 1e-6;
        return rgb.r >= -eps && rgb.r <= 1 + eps
            && rgb.g >= -eps && rgb.g <= 1 + eps
            && rgb.b >= -eps && rgb.b <= 1 + eps;
    }

    private static Color Encode((double r, double g, double b) lin)
        => new Color(ToSrgb(lin.r), ToSrgb(lin.g), ToSrgb(lin.b), 1f);

    private static double ToLinear(float c)
        => c <= 0.04045f ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

    private static float ToSrgb(double c)
    {
        c = Math.Min(1.0, Math.Max(0.0, c));
        return (float)(c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055);
    }

    private static double Cbrt(double x) => x < 0 ? -Math.Pow(-x, 1.0 / 3.0) : Math.Pow(x, 1.0 / 3.0);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static int Sign(System.Random rng) => rng.NextDouble() < 0.5 ? -1 : 1;
}
