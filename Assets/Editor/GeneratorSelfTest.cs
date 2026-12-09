using System.Collections.Generic;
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

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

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

        string summary = $"{levelCount} level, seed {TestSeed}, en düşük minΔE {worstDE:F2} (L{worstLevel})" +
                         (tempSettings ? ", varsayılan ayarlar" : "");
        if (errors.Count == 0)
        {
            Debug.Log($"[GeneratorSelfTest] GEÇTİ — {summary}");
            return true;
        }
        Debug.LogError($"[GeneratorSelfTest] BAŞARISIZ ({errors.Count} hata) — {summary}\n" +
                       string.Join("\n", errors));
        return false;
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
