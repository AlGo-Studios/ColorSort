using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class GeneratorSelfTest
{
    private const int TestSeed = 12345;
    private const string SettingsPath = "Assets/Levels/GeneratorSettings.asset";

    [MenuItem("Tools/ColorSort/Run Generator Self-Test")]
    public static bool Run()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GeneratorSettings>(SettingsPath);
        bool tempSettings = settings == null;
        if (tempSettings) settings = ScriptableObject.CreateInstance<GeneratorSettings>();

        var errors = new List<string>();
        int levelCount = Mathf.Max(1, settings.LevelSpan);
        float worstDE = float.PositiveInfinity;
        int worstLevel = 0;
        int prevFree = -1, prevSize = -1;
        int brokenLines = 0;

        var table = new StringBuilder();
        table.AppendLine("  L | N |  P  K  C |  F | minΔE");

        for (int i = 0; i < levelCount; i++)
        {
            var a = ScriptableObject.CreateInstance<Level>();
            var b = ScriptableObject.CreateInstance<Level>();
            ColorSortGenerator.Fill(a, i, TestSeed, settings);
            ColorSortGenerator.Fill(b, i, TestSeed, settings);
            int num = i + 1;

            if (!Same(a, b)) errors.Add($"L{num}: aynı seed farklı sonuç verdi.");
            if (a.Solution == null || a.Solution.Count != a.Row * a.Col)
                errors.Add($"L{num}: Solution.Count {a.Solution?.Count} != {a.Row * a.Col}.");
            else
                for (int r = 0; r < a.Row; r++)
                    for (int c = 0; c < a.Col; c++)
                        if (a.Solution[r * a.Col + c] != Level.GradientColor(a, r, c))
                            errors.Add($"L{num}: Solution[{r},{c}] GradientColor ile uyuşmuyor.");

            float de = ColorSortGenerator.MinPairwiseDeltaE(a);
            if (de < settings.MinPairwiseDeltaE)
                errors.Add($"L{num}: minΔE {de:F2} < eşik {settings.MinPairwiseDeltaE:F2}.");
            if (de < worstDE) { worstDE = de; worstLevel = num; }

            int free = a.Row * a.Col - a.LockedCells.Count;
            if (free < 2) errors.Add($"L{num}: serbest hücre {free} < 2.");
            if (prevFree >= 0 && free < prevFree)
                errors.Add($"L{num}: F {prevFree} → {free} azaldı ({(a.Row == prevSize ? "bant içi" : "bant geçişi")}).");
            prevFree = free;
            prevSize = a.Row;

            var plan = ColorSortGenerator.GetLockPlan(num, settings);
            CheckLocks(a, num, settings, plan, errors);

            foreach (var corner in new[] { a.TopLeftColor, a.TopRightColor, a.BottomLeftColor, a.BottomRightColor })
                if (ColorSortGenerator.IsMudCorner(corner, settings))
                    errors.Add($"L{num}: çamur köşe #{ColorUtility.ToHtmlStringRGB(corner)}.");

            foreach (string line in ScanLines(a))
            {
                errors.Add($"L{num}: {line}");
                brokenLines++;
            }

            table.AppendLine($"{num,3} | {a.Row} | {plan.Fixed,2} {plan.CornerNeighbors,2} {plan.Critical,2} | {free,2} | {de,5:F2}");

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        CheckDefaultSpec(errors);

        // Reroll farklı seed vermeli.
        var r0 = ScriptableObject.CreateInstance<Level>();
        var r1 = ScriptableObject.CreateInstance<Level>();
        r1.RerollOffset = 1;
        ColorSortGenerator.Fill(r0, 0, TestSeed, settings);
        ColorSortGenerator.Fill(r1, 0, TestSeed, settings);
        if (r0.Seed == r1.Seed) errors.Add("Reroll seed'i değiştirmedi.");
        Object.DestroyImmediate(r0);
        Object.DestroyImmediate(r1);

        if (tempSettings) Object.DestroyImmediate(settings);

        Debug.Log("[GeneratorSelfTest] Level tablosu (P sabit, K köşe yakını, C kritik, F serbest)\n" + table);

        string summary = $"{levelCount} level, seed {TestSeed}, en düşük minΔE {worstDE:F2} (L{worstLevel}), " +
                         $"bozuk satır/sütun {brokenLines}" + (tempSettings ? ", varsayılan ayarlar" : "");
        if (errors.Count == 0)
        {
            Debug.Log($"[GeneratorSelfTest] GEÇTİ — {summary}");
            return true;
        }
        Debug.LogError($"[GeneratorSelfTest] BAŞARISIZ ({errors.Count} hata) — {summary}\n" +
                       string.Join("\n", errors));
        return false;
    }

    /// <summary>
    /// Her satır ve sütunda OkLCh açıklık ve ton tek yönde mi değişiyor. Bozuk satır/sütunların açıklaması döner.
    /// Çok düşük chroma'da (C &lt; 0.02) ton anlamsız olduğu için atlanır.
    /// </summary>
    public static List<string> ScanLines(Level l)
    {
        var broken = new List<string>();
        for (int r = 0; r < l.Row; r++)
        {
            var line = new List<Vector3>();
            for (int c = 0; c < l.Col; c++) line.Add(Oklab.ToOklch(Level.GradientColor(l, r, c)));
            string why = CheckLine(line);
            if (why != null) broken.Add($"satır {r} {why}");
        }
        for (int c = 0; c < l.Col; c++)
        {
            var line = new List<Vector3>();
            for (int r = 0; r < l.Row; r++) line.Add(Oklab.ToOklch(Level.GradientColor(l, r, c)));
            string why = CheckLine(line);
            if (why != null) broken.Add($"sütun {c} {why}");
        }
        return broken;
    }

    private static string CheckLine(List<Vector3> lch)
    {
        const float epsL = 0.003f, epsH = 1f, minChroma = 0.02f;
        bool lUp = false, lDown = false, hUp = false, hDown = false;
        for (int i = 1; i < lch.Count; i++)
        {
            float dl = lch[i].x - lch[i - 1].x;
            if (dl > epsL) lUp = true;
            if (dl < -epsL) lDown = true;

            if (lch[i].y < minChroma || lch[i - 1].y < minChroma) continue;
            float dh = Mathf.DeltaAngle(lch[i - 1].z, lch[i].z);
            if (dh > epsH) hUp = true;
            if (dh < -epsH) hDown = true;
        }
        if (lUp && lDown && hUp && hDown) return "açıklık ve ton yön değiştiriyor";
        if (lUp && lDown) return "açıklık yön değiştiriyor";
        if (hUp && hDown) return "ton yön değiştiriyor";
        return null;
    }

    /// <summary>Kilitler: 3x3 kilitsiz, desen 180° simetrik, P/K/C sayıları plana eşit.</summary>
    private static void CheckLocks(Level a, int num, GeneratorSettings s, ColorSortGenerator.LockPlan plan, List<string> errors)
    {
        int size = a.Row, last = size - 1;
        var locked = new HashSet<Vector2Int>(a.LockedCells);
        if (locked.Count != a.LockedCells.Count) errors.Add($"L{num}: LockedCells tekrar eden hücre içeriyor.");
        foreach (var p in locked)
            if (p.x < 0 || p.x > last || p.y < 0 || p.y > last) errors.Add($"L{num}: grid dışı kilit {p}.");

        if (size == 3 && locked.Count != 0) errors.Add($"L{num}: 3x3'te kilit olmamalı ({locked.Count}).");
        if (locked.Count != plan.Locked) errors.Add($"L{num}: kilit {locked.Count} != plan {plan.Locked}.");
        if (plan.CornerNeighbors % 2 != 0) errors.Add($"L{num}: köşe yakını tek sayı ({plan.CornerNeighbors}).");

        var pattern = ColorSortGenerator.PatternCells(size, num, s);
        if (pattern.Count != plan.Fixed + plan.CornerNeighbors)
            errors.Add($"L{num}: desen {pattern.Count} != P+K {plan.Fixed + plan.CornerNeighbors}.");
        foreach (var p in pattern)
        {
            if (!locked.Contains(p)) errors.Add($"L{num}: desen hücresi {p} kilitli değil.");
            if (!pattern.Contains(new Vector2Int(last - p.x, last - p.y)))
                errors.Add($"L{num}: desen 180° simetrik değil ({p}).");
        }

        // K 4'ün katıysa iki eksende de ayna simetrik olmalı.
        if (plan.CornerNeighbors % 4 == 0)
        {
            foreach (var p in pattern)
            {
                bool isCorner = (p.x == 0 || p.x == last) && (p.y == 0 || p.y == last);
                int dr = Mathf.Min(p.x, last - p.x), dc = Mathf.Min(p.y, last - p.y);
                bool near = !isCorner && dr <= 1 && dc <= 1 && size >= 6;
                if (near && (!pattern.Contains(new Vector2Int(p.x, last - p.y)) || !pattern.Contains(new Vector2Int(last - p.x, p.y))))
                    errors.Add($"L{num}: köşe yakını kilitleri ayna simetrik değil ({p}).");
            }
        }
    }

    /// <summary>Varsayılan ayarlar spesifikasyonla aynı mı (boyut bantları + bant başı/sonu kilit sayıları).</summary>
    private static void CheckDefaultSpec(List<string> errors)
    {
        var d = ScriptableObject.CreateInstance<GeneratorSettings>();
        // size, ilk level, son level
        int[,] bands = { { 3, 1, 5 }, { 4, 6, 20 }, { 5, 21, 45 }, { 6, 46, 65 }, { 7, 66, 85 }, { 8, 86, 100 } };
        for (int i = 0; i < bands.GetLength(0); i++)
            for (int lv = bands[i, 1]; lv <= bands[i, 2]; lv++)
                if (d.GetSize(lv) != bands[i, 0]) errors.Add($"Spec: L{lv} boyutu {d.GetSize(lv)} != {bands[i, 0]}.");

        // level, P, K, C, F
        int[,] spec =
        {
            { 1, 0, 0, 0, 9 },   { 5, 0, 0, 0, 9 },
            { 6, 4, 0, 2, 10 },  { 20, 4, 0, 0, 12 },
            { 21, 5, 2, 3, 15 }, { 32, 5, 2, 1, 17 }, { 33, 5, 0, 2, 18 }, { 45, 5, 0, 0, 20 },
            { 46, 4, 4, 4, 24 }, { 65, 4, 0, 0, 32 },
            { 66, 5, 6, 5, 33 }, { 85, 5, 0, 0, 44 },
            { 86, 6, 8, 6, 44 }, { 100, 6, 0, 0, 58 },
        };
        for (int i = 0; i < spec.GetLength(0); i++)
        {
            int lv = spec[i, 0];
            var p = ColorSortGenerator.GetLockPlan(lv, d);
            if (p.Fixed != spec[i, 1] || p.CornerNeighbors != spec[i, 2] || p.Critical != spec[i, 3] || p.Free != spec[i, 4])
                errors.Add($"Spec L{lv}: P{p.Fixed} K{p.CornerNeighbors} C{p.Critical} F{p.Free} != " +
                           $"P{spec[i, 1]} K{spec[i, 2]} C{spec[i, 3]} F{spec[i, 4]}.");
        }

        var p8 = ColorSortGenerator.PatternCells(8, 100, d);
        if (!p8.Contains(new Vector2Int(3, 3)) || !p8.Contains(new Vector2Int(4, 4)) ||
            p8.Contains(new Vector2Int(3, 4)) || p8.Contains(new Vector2Int(4, 3)))
            errors.Add("Spec 8x8: orta çapraz (3,3)+(4,4) olmalı.");
        if (!ColorSortGenerator.PatternCells(5, 45, d).Contains(new Vector2Int(2, 2))) errors.Add("Spec 5x5: orta hücre yok.");
        if (!ColorSortGenerator.PatternCells(7, 85, d).Contains(new Vector2Int(3, 3))) errors.Add("Spec 7x7: orta hücre yok.");
        Object.DestroyImmediate(d);
    }

    private static bool Same(Level a, Level b)
    {
        if (a.Seed != b.Seed || a.Row != b.Row || a.Col != b.Col || a.Difficulty != b.Difficulty) return false;
        if (a.BackGroundColor != b.BackGroundColor || a.TopLeftColor != b.TopLeftColor ||
            a.TopRightColor != b.TopRightColor || a.BottomLeftColor != b.BottomLeftColor ||
            a.BottomRightColor != b.BottomRightColor) return false;
        if (a.LockedCells.Count != b.LockedCells.Count || a.Solution.Count != b.Solution.Count) return false;
        for (int i = 0; i < a.LockedCells.Count; i++) if (a.LockedCells[i] != b.LockedCells[i]) return false;
        for (int i = 0; i < a.Solution.Count; i++) if (a.Solution[i] != b.Solution[i]) return false;
        return true;
    }
}
