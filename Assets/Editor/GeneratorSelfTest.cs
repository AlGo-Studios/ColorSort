using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class GeneratorSelfTest
{
    private const int TestSeed = 12345;
    private const string SettingsPath = "Assets/Levels/GeneratorSettings.asset";
    private const string DumpPath = "Docs/selftest_v2_son.md";

    // v2 ölçüt eşikleri (Docs §11 Ölçütler).
    private const float MinStepRatio = 0.7f, MaxStepRatio = 1.4f;
    private const float MinConsecutiveHueDiff = 30f;
    private const int MaxSameOrientationRun = 2;
    // Eski merkez açıklığı aralığı (Aşama 3a); dışına çıkan level'lar ayrıca raporlanır.
    private const float OldCenterLightnessMin = 0.55f, OldCenterLightnessMax = 0.72f;

    /// <summary>Level başına kural adları (döküm ve özet tablolar).</summary>
    private static readonly string[] Rules = { "gamut", "çamur", "minΔE", "arka plan", "adım oranı", "tek yön" };

    [MenuItem("Tools/ColorSort/Run Generator Self-Test")]
    public static bool Run()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GeneratorSettings>(SettingsPath);
        bool tempSettings = settings == null;
        if (tempSettings) settings = ScriptableObject.CreateInstance<GeneratorSettings>();

        var errors = new List<string>();
        var warnings = new List<string>();
        int adjacentLevels = 0;
        int levelCount = Mathf.Max(1, settings.LevelSpan);
        float worstDE = float.PositiveInfinity;
        int worstLevel = 0;
        int prevFree = -1, prevSize = -1;
        int brokenLines = 0;

        var table = new StringBuilder();
        table.AppendLine("  L | N |  P  K  C |  F | minΔE | yan");

        var dump = new StringBuilder();
        dump.AppendLine("| L | N | P | K | C | F | yönelim | ham ton° | sapma° | son ton° | aşama | merkez L | merkez C | geçmeyen | minΔE | taban | adım oranı | hedef \\|u_h\\| | kullanılan \\|u_h\\| | sığan en büyük \\|u_h\\| |");
        dump.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var infoLines = new List<string>();   // taban üstü ama hedef altı minΔE
        var outsideOld = new List<string>();  // merkez L eski aralığın dışında
        var deBySize = new SortedDictionary<int, List<float>>();
        var rawHist = new int[12];
        var finalHist = new int[12];
        int physicalGamut = 0, searchGamut = 0, muddy = 0;
        var bySize = new SortedDictionary<int, int[]>();
        var byHue = new int[12, Rules.Length + 1]; // son sütun: level sayısı
        int candidateFailLevels = 0, flexLevels = 0;
        var infos = new ColorSortGenerator.ColorInfo[levelCount];
        var sizes = new int[levelCount];

        for (int i = 0; i < levelCount; i++)
        {
            int num = i + 1;
            var a = ScriptableObject.CreateInstance<Level>();
            var b = ScriptableObject.CreateInstance<Level>();
            var saved = AssetDatabase.LoadAssetAtPath<Level>($"Assets/Levels/Level_{num:D3}.asset");
            if (saved != null)
            {
                a.RerollOffset = saved.RerollOffset;
                b.RerollOffset = saved.RerollOffset;
            }
            ColorSortGenerator.Fill(a, i, TestSeed, settings, out var info);
            ColorSortGenerator.Fill(b, i, TestSeed, settings);
            infos[i] = info;
            sizes[i] = a.Row;
            if (info.Phase == 3) candidateFailLevels++;
            if (info.Phase == 2) flexLevels++;

            if (!Same(a, b)) errors.Add($"L{num}: aynı seed farklı sonuç verdi.");
            if (a.Solution == null || a.Solution.Count != a.Row * a.Col)
                errors.Add($"L{num}: Solution.Count {a.Solution?.Count} != {a.Row * a.Col}.");
            else
                for (int r = 0; r < a.Row; r++)
                    for (int c = 0; c < a.Col; c++)
                        if (a.Solution[r * a.Col + c] != Level.GradientColor(a, r, c))
                            errors.Add($"L{num}: Solution[{r},{c}] GradientColor ile uyuşmuyor.");

            float de = ColorSortGenerator.MinPairwiseDeltaE(a);
            float floor = settings.GetMinDeltaEFloor(a.Row);
            if (de < floor)
                errors.Add($"L{num}: minΔE {de:F2} < taban {floor:F2}.");
            else if (de < settings.MinPairwiseDeltaE)
                infoLines.Add($"L{num} ({a.Row}x{a.Row}): minΔE {de:F2} hedefin ({settings.MinPairwiseDeltaE:F2}) altında, " +
                              $"tabanın ({floor:F2}) üstünde.");
            if (de < worstDE) { worstDE = de; worstLevel = num; }
            if (!deBySize.ContainsKey(a.Row)) deBySize[a.Row] = new List<float>();
            deBySize[a.Row].Add(de);
            if (info.CenterL > OldCenterLightnessMax + 1e-4f || info.CenterL < OldCenterLightnessMin - 1e-4f)
                outsideOld.Add($"L{num} ({a.Row}x{a.Row}): merkez L {info.CenterL:F3}, ton {info.Hue:F1}°");

            int free = a.Row * a.Col - a.LockedCells.Count;
            if (free < 2) errors.Add($"L{num}: serbest hücre {free} < 2.");
            if (prevFree >= 0 && free < prevFree)
                errors.Add($"L{num}: F {prevFree} → {free} azaldı ({(a.Row == prevSize ? "bant içi" : "bant geçişi")}).");
            prevFree = free;
            prevSize = a.Row;

            var plan = ColorSortGenerator.GetLockPlan(num, settings);
            CheckLocks(a, num, settings, plan, errors);
            CheckSavedAssetLocks(saved, num, settings, plan, errors);
            CheckOrientationRules(a, num, info, settings, errors);
            int adjacent = CountAdjacentCritical(a, num, settings, warnings);
            if (adjacent > 0) adjacentLevels++;

            // v2 ölçütleri (bütün hücreler).
            int mud = 0;
            float bgDE = float.PositiveInfinity;
            Vector3 bgLab = Oklab.FromSrgb(a.BackGroundColor);
            for (int r = 0; r < a.Row; r++)
                for (int c = 0; c < a.Col; c++)
                {
                    Color cell = Level.GradientColor(a, r, c);
                    if (ColorSortGenerator.IsMud(cell, settings)) mud++;
                    bgDE = Mathf.Min(bgDE, (Oklab.FromSrgb(cell) - bgLab).magnitude * 100f);
                }
            float ratio = StepRatio(a);
            var lines = ScanLines(a);

            var failed = new bool[Rules.Length];
            failed[0] = info.OutOfGamut;
            failed[1] = mud > 0;
            failed[2] = de < floor;
            failed[3] = bgDE < settings.MinBackgroundDeltaE;
            failed[4] = ratio < MinStepRatio || ratio > MaxStepRatio;
            failed[5] = lines.Count > 0;

            if (failed[0]) errors.Add($"L{num}: gamut dışı hücre var ({info.Fails}).");
            if (failed[1]) errors.Add($"L{num}: çamur hücre {mud}.");
            if (failed[3]) errors.Add($"L{num}: arka plan ΔE {bgDE:F2} < {settings.MinBackgroundDeltaE:F2}.");
            if (failed[4]) errors.Add($"L{num}: yatay/dikey adım oranı {ratio:F2} ({MinStepRatio}–{MaxStepRatio} dışı).");
            foreach (string line in lines)
            {
                errors.Add($"L{num}: {line}");
                brokenLines++;
            }

            if (!bySize.ContainsKey(a.Row)) bySize[a.Row] = new int[Rules.Length + 1];
            int bin = Mathf.Clamp((int)(info.Hue / 30f), 0, 11);
            var names = new List<string>();
            for (int k = 0; k < Rules.Length; k++)
            {
                if (!failed[k]) continue;
                names.Add(Rules[k]);
                bySize[a.Row][k]++;
                byHue[bin, k]++;
            }
            bySize[a.Row][Rules.Length]++;
            byHue[bin, Rules.Length]++;

            float maxFit = MaxFittingHueVector(a.Row, info.Diagonal, info.Hue, settings);
            if (failed[0]) { if (maxFit < info.TargetHueVector) physicalGamut++; else searchGamut++; }
            if (failed[1]) muddy++;
            rawHist[Mathf.Clamp((int)(info.RawHue / 30f), 0, 11)]++;
            finalHist[bin]++;
            string phase = info.Phase == 0 ? "seeded" : info.Phase == 1 ? "±30°" : info.Phase == 2 ? "esnek" : "aday yok";
            dump.AppendLine($"| {num} | {a.Row} | {plan.Fixed} | {plan.CornerNeighbors} | {plan.Critical} | {free} | {Orientation(info)} | {info.RawHue:F1} | {info.Jitter:+0.0;−0.0} | {info.Hue:F1} | {phase} | " +
                            $"{info.CenterL:F3} | {info.CenterC:F3} | " +
                            $"{(names.Count == 0 ? "—" : string.Join(", ", names))} | {de:F2} | {floor:F2} | {ratio:F2} | " +
                            $"{info.TargetHueVector:F3} | {info.HueVector:F3} | {maxFit:F3} |");

            table.AppendLine($"{num,3} | {a.Row} | {plan.Fixed,2} {plan.CornerNeighbors,2} {plan.Critical,2} | {free,2} | {de,5:F2} | {adjacent,3}");

            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        CheckDefaultSpec(errors);
        if (!tempSettings) CheckSettingsAssetLockRules(settings, errors);

        // Ardışık level çeşitliliği: ton farkı ve yönelim tekrarı (3x3 yönelimi kural gereği sabit, hariç).
        var diversity = new List<string>();
        int run = 1;
        for (int i = 1; i < levelCount; i++)
        {
            float dh = Mathf.Abs(Mathf.DeltaAngle(infos[i - 1].Hue, infos[i].Hue));
            if (dh < MinConsecutiveHueDiff)
                diversity.Add($"L{i}→L{i + 1}: ton farkı {dh:F1}° < {MinConsecutiveHueDiff}°.");
            bool same = sizes[i] > 3 && sizes[i - 1] > 3 && Orientation(infos[i]) == Orientation(infos[i - 1]);
            run = same ? run + 1 : 1;
            if (run > MaxSameOrientationRun)
                diversity.Add($"L{i + 2 - run}–L{i + 1}: aynı yönelim ({Orientation(infos[i])}) {run} level üst üste.");
        }
        errors.AddRange(diversity);

        string diagonalCurve = CheckDiagonalCurve(infos, settings);
        if (diagonalCurve.StartsWith("HATA")) errors.Add(diagonalCurve);

        // L10 reroll'u L9 ve L11'i değiştirmemeli.
        string rerollIsolation = CheckRerollIsolation(settings);
        if (rerollIsolation != null) errors.Add(rerollIsolation);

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

        Debug.Log("[GeneratorSelfTest] Level tablosu (P sabit, K köşe yakını, C kritik, F serbest, " +
                  "yan: başka kilide yatay/dikey komşu kritik kilit)\n" + table);
        if (warnings.Count > 0)
            Debug.LogWarning($"[GeneratorSelfTest] Komşuluk uyarıları ({adjacentLevels} level, {warnings.Count} kilit)\n" +
                             string.Join("\n", warnings));

        string summary = $"{levelCount} level, seed {TestSeed}, en düşük minΔE {worstDE:F2} (L{worstLevel}), " +
                         $"bozuk satır/sütun {brokenLines}, komşuluk uyarılı level {adjacentLevels}, " +
                         $"esnek minΔE level {flexLevels}, aday bulamayan level {candidateFailLevels} " +
                         $"(gamut: fiziksel {physicalGamut}, arama {searchGamut}; çamur {muddy}), " +
                         $"hedef altı taban üstü {infoLines.Count}, eski merkez L aralığı dışı {outsideOld.Count}" +
                         (tempSettings ? ", varsayılan ayarlar" : "");

        var deTable = new StringBuilder();
        deTable.AppendLine("## Grid boyutuna göre minΔE");
        deTable.AppendLine();
        deTable.AppendLine("| N | taban | en düşük | ortalama | hedef altı taban üstü |");
        deTable.AppendLine("|---|---|---|---|---|");
        foreach (var kv in deBySize)
        {
            float fl = settings.GetMinDeltaEFloor(kv.Key);
            int below = kv.Value.Count(v => v >= fl && v < settings.MinPairwiseDeltaE);
            deTable.AppendLine($"| {kv.Key}x{kv.Key} | {fl:F2} | {kv.Value.Min():F2} | {kv.Value.Average():F2} | {below} |");
        }
        string tables = SummaryTables(bySize, byHue) + "\n" + deTable;
        if (infoLines.Count > 0)
            Debug.Log($"[GeneratorSelfTest] Bilgi: hedef altı, taban üstü minΔE ({infoLines.Count} level)\n" + string.Join("\n", infoLines));
        Debug.Log("[GeneratorSelfTest] Level başına döküm\n" + dump + "\n" + tables);
        var md = new StringBuilder();
        md.AppendLine("# Self-test — Renk v2, son durum (eşitlikte chroma en yüksek; esnek ±45°, chroma 0.065–0.14)");
        md.AppendLine();
        md.AppendLine($"`Tools/ColorSort/Run Generator Self-Test` çıktısı. {summary}. " +
                      $"Hata: {errors.Count}. Bu dosya her çalıştırmada yeniden yazılır.");
        md.AppendLine();
        md.AppendLine("- **hedef |u_h|** = max(kontrast eğrisi, eşik × (N−1) / w). **sığan en büyük |u_h|**: o ton ve yönelimde, merkez " +
                      "L/C aralığı ince ızgarada taranarak bütün hücrelerin sRGB içinde kaldığı en büyük |u_h| (yalnızca gamut). " +
                      "Gamut hatası **fiziksel**: sığan < hedef; **arama**: sığan ≥ hedef ama seçilen aday gamut dışı.");
        md.AppendLine("- **aşama**: seeded = ham ton + seeded sapmada geçen aday; ±30° = genişlemede geçen aday; esnek = hiç aday geçmedi, " +
                      "ham ton ±FlexHueWindow, merkez chroma FlexChromaMin–üst sınır; |u_h| gamut/çamur/arka plan geçene kadar küçültüldü ve minΔE tabanın üstünde; aday yok = taban da sağlanamadı (en iyi aday).");
        md.AppendLine($"- **minΔE**: hata tabana göre (N ≤ 5: {settings.MinPairwiseDeltaE:F2}, 8x8: {settings.MinDeltaEFloorLarge:F2}, arada doğrusal); " +
                      $"hedef ({settings.MinPairwiseDeltaE:F2}) altında ama taban üstünde kalanlar hata değil, aşağıda bilgi satırı. " +
                      "**hedef |u_h|** formülden, **kullanılan |u_h|** esnek aşamada küçültülmüş değer.");
        md.AppendLine("- **P / K / C / F**: sabit, köşe yakını, kritik kilit (kilit planı), serbest hücre (üretilen level).");
        md.AppendLine($"- Ölçüt eşikleri: adım oranı {MinStepRatio}–{MaxStepRatio}; ardışık ton farkı ≥ {MinConsecutiveHueDiff}°; " +
                      $"aynı yönelim en fazla {MaxSameOrientationRun} level üst üste (3x3 hariç).");
        md.AppendLine();
        md.AppendLine(tables);
        md.AppendLine("## Ton histogramı (30° dilim)");
        md.AppendLine();
        md.AppendLine("| dilim | " + string.Join(" | ", System.Linq.Enumerable.Range(0, 12).Select(k => $"{k * 30}–{k * 30 + 30}°")) + " |");
        md.AppendLine("|---|" + string.Concat(System.Linq.Enumerable.Repeat("---|", 12)));
        md.AppendLine("| ham ton | " + string.Join(" | ", rawHist) + " |");
        md.AppendLine("| son ton | " + string.Join(" | ", finalHist) + " |");
        md.AppendLine();
        md.AppendLine("## Bilgi: hedef altı, taban üstü minΔE");
        md.AppendLine();
        if (infoLines.Count == 0) md.AppendLine("- Yok.");
        foreach (var l in infoLines) md.AppendLine("- " + l);
        md.AppendLine();
        md.AppendLine($"## Merkez açıklığı eski aralığın ({OldCenterLightnessMin}–{OldCenterLightnessMax}) dışında: {outsideOld.Count} level");
        md.AppendLine();
        if (outsideOld.Count == 0) md.AppendLine("- Yok.");
        foreach (var l in outsideOld) md.AppendLine("- " + l);
        md.AppendLine();
        md.AppendLine("## Çapraz oranı");
        md.AppendLine();
        md.AppendLine("- " + diagonalCurve);
        md.AppendLine();
        md.AppendLine("## Çeşitlilik ve reroll");
        md.AppendLine();
        if (diversity.Count == 0) md.AppendLine("- Çeşitlilik: ihlal yok.");
        foreach (var d in diversity) md.AppendLine("- " + d);
        md.AppendLine("- L10 reroll: " + (rerollIsolation ?? "L9 ve L11 değişmedi, L10 değişti."));
        md.AppendLine();
        md.AppendLine("## Level başına döküm");
        md.AppendLine();
        md.Append(dump);
        File.WriteAllText(DumpPath, md.ToString());
        if (errors.Count == 0)
        {
            Debug.Log($"[GeneratorSelfTest] GEÇTİ — {summary}");
            return true;
        }
        Debug.LogError($"[GeneratorSelfTest] BAŞARISIZ ({errors.Count} hata) — {summary}\n" +
                       string.Join("\n", errors));
        return false;
    }

    /// <summary>Yatay komşu adımların ortalama Oklab ΔE'si / dikey komşu adımların ortalaması.</summary>
    private static float StepRatio(Level l)
    {
        float h = 0f, v = 0f;
        int hn = 0, vn = 0;
        for (int r = 0; r < l.Row; r++)
            for (int c = 0; c < l.Col; c++)
            {
                Vector3 p = Oklab.FromSrgb(Level.GradientColor(l, r, c));
                if (c + 1 < l.Col) { h += (Oklab.FromSrgb(Level.GradientColor(l, r, c + 1)) - p).magnitude; hn++; }
                if (r + 1 < l.Row) { v += (Oklab.FromSrgb(Level.GradientColor(l, r + 1, c)) - p).magnitude; vn++; }
            }
        return vn == 0 || v <= 0f ? 0f : (h / Mathf.Max(1, hn)) / (v / vn);
    }

    /// <summary>"düz L↕" (açıklık dikey), "düz L↔" ya da "çapraz", işaretlerle.</summary>
    private static string Orientation(ColorSortGenerator.ColorInfo i)
    {
        string kind = i.Diagonal ? "çapraz" : (i.Swap ? "düz L↔" : "düz L↕");
        return $"{kind}{(i.Swap && i.Diagonal ? "'" : "")} {(i.SignL > 0 ? "+" : "−")}L{(i.SignH > 0 ? "+" : "−")}h";
    }

    /// <summary>
    /// Bu ton ve yönelimde, merkez L/C aralığı taranarak bütün hücrelerin sRGB içinde kaldığı en büyük |u_h| (yalnızca gamut).
    /// İşaret ve yatay/dikey değişimi hücre kümesini değiştirmediği için yalnızca düz/çapraz ayrımı önemli.
    /// </summary>
    private static float MaxFittingHueVector(int size, bool diagonal, float hueDeg, GeneratorSettings s)
    {
        float hr = hueDeg * Mathf.Deg2Rad, w = s.LightnessWeight, best = 0f;
        for (int li = 0; li <= 14; li++)
            for (int ci = 0; ci <= 8; ci++)
            {
                float L = Mathf.Lerp(s.CenterLightness.x, s.CenterLightness.y, li / 14f);
                float C = Mathf.Lerp(s.CenterChroma.x, s.CenterChroma.y, ci / 8f);
                var center = new Vector3(L, C * Mathf.Cos(hr), C * Mathf.Sin(hr));
                if (!Fits(center, 0f)) continue;
                float lo = 0f, hi = 0.5f;
                for (int it = 0; it < 16; it++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Fits(center, mid)) lo = mid; else hi = mid;
                }
                best = Mathf.Max(best, lo);
            }
        return best;

        bool Fits(Vector3 center, float uh)
        {
            var vL = new Vector3(w * uh, 0f, 0f);
            var vH = new Vector3(0f, -Mathf.Sin(hr), Mathf.Cos(hr)) * uh;
            Vector3 a = diagonal ? (vL + vH) / Mathf.Sqrt(2f) : vH;
            Vector3 b = diagonal ? (vL - vH) / Mathf.Sqrt(2f) : vL;
            float d = Mathf.Max(1, size - 1);
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (!Oklab.InGamut(center + (c / d - 0.5f) * a + (r / d - 0.5f) * b)) return false;
            return true;
        }
    }

    /// <summary>(1) grid boyutuna, (2) 30°'lik ton dilimlerine göre kural başına hata sayısı (markdown).</summary>
    private static string SummaryTables(SortedDictionary<int, int[]> bySize, int[,] byHue)
    {
        var sb = new StringBuilder();
        string header = "| " + string.Join(" | ", Rules) + " | level |";
        string sep = "|---|" + string.Concat(System.Linq.Enumerable.Repeat("---|", Rules.Length + 1));
        sb.AppendLine("## Grid boyutuna göre kural başına hata");
        sb.AppendLine();
        sb.AppendLine("| N " + header);
        sb.AppendLine(sep);
        foreach (var kv in bySize)
            sb.AppendLine($"| {kv.Key}x{kv.Key} | " + string.Join(" | ", kv.Value) + " |");
        sb.AppendLine();
        sb.AppendLine("## Ton dilimine (30°, son ton) göre kural başına hata");
        sb.AppendLine();
        sb.AppendLine("| ton " + header);
        sb.AppendLine(sep);
        for (int bin = 0; bin < 12; bin++)
        {
            var row = new int[Rules.Length + 1];
            for (int k = 0; k <= Rules.Length; k++) row[k] = byHue[bin, k];
            sb.AppendLine($"| {bin * 30}–{bin * 30 + 30}° | " + string.Join(" | ", row) + " |");
        }
        return sb.ToString();
    }

    /// <summary>3x3 kuralı (düz, açıklık dikey, alt koyu üst açık, en yüksek kontrast) ve 3x3/4x4 hep düz.</summary>
    private static void CheckOrientationRules(Level a, int num, ColorSortGenerator.ColorInfo info, GeneratorSettings s, List<string> errors)
    {
        if (a.Row <= 4 && info.Diagonal) errors.Add($"L{num}: {a.Row}x{a.Row} çapraz (hep düz olmalı).");
        if (a.Row != 3) return;
        if (info.Swap || info.SignL < 0) errors.Add($"L{num}: 3x3 açıklığı dikey ve aşağı koyu olmalı ({Orientation(info)}).");
        if (info.HueVector < s.HueVectorEasy - 1e-4f)
            errors.Add($"L{num}: 3x3 kontrastı en yüksek değil (|u_h| {info.HueVector:F3} < {s.HueVectorEasy:F3}).");
        float top = 0f, bottom = 0f;
        for (int c = 0; c < a.Col; c++)
        {
            top += Oklab.FromSrgb(Level.GradientColor(a, a.Row - 1, c)).x;
            bottom += Oklab.FromSrgb(Level.GradientColor(a, 0, c)).x;
        }
        if (top <= bottom) errors.Add($"L{num}: 3x3 üst satır alt satırdan açık değil.");
    }

    /// <summary>
    /// Çapraz oranı eğriye yakın mı: DiagonalFromLevel'dan itibaren iki yarıda gözlenen çapraz sayısı beklenenin (Σp) ±2σ içinde
    /// (σ² = Σp(1−p)). Açıklama döner; ihlalde "HATA" ile başlar.
    /// </summary>
    private static string CheckDiagonalCurve(ColorSortGenerator.ColorInfo[] infos, GeneratorSettings s)
    {
        int from = Mathf.Max(1, s.DiagonalFromLevel), to = infos.Length;
        int mid = (from + to) / 2;
        var parts = new List<string>();
        bool bad = false;
        foreach (var (lo, hi) in new[] { (from, mid), (mid + 1, to) })
        {
            double exp = 0, variance = 0;
            int obs = 0;
            for (int lv = lo; lv <= hi; lv++)
            {
                double p = s.GetDiagonalChance(lv);
                exp += p; variance += p * (1 - p);
                if (infos[lv - 1].Diagonal) obs++;
            }
            double sd = System.Math.Sqrt(variance);
            bool ok = System.Math.Abs(obs - exp) <= 2 * sd;
            bad |= !ok;
            parts.Add($"L{lo}–{hi}: çapraz {obs}, beklenen {exp:F1} ± {2 * sd:F1}{(ok ? "" : " (dışında)")}");
        }
        return (bad ? "HATA: çapraz oranı eğriden uzak — " : "") + string.Join("; ", parts);
    }

    /// <summary>L10'un RerollOffset'i değişince L9 ve L11 aynı kalmalı, L10 değişmeli. Hata yoksa null.</summary>
    private static string CheckRerollIsolation(GeneratorSettings s)
    {
        var before = new Level[3];
        var after = new Level[3];
        for (int k = 0; k < 3; k++)
        {
            before[k] = ScriptableObject.CreateInstance<Level>();
            after[k] = ScriptableObject.CreateInstance<Level>();
            if (k == 1) after[k].RerollOffset = 1;
            ColorSortGenerator.Fill(before[k], 8 + k, TestSeed, s);
            ColorSortGenerator.Fill(after[k], 8 + k, TestSeed, s);
        }
        string err = null;
        if (!Same(before[0], after[0]) || !Same(before[2], after[2])) err = "L10 reroll'u L9 ya da L11'i değiştirdi.";
        else if (Same(before[1], after[1])) err = "L10 reroll'u L10'u değiştirmedi.";
        for (int k = 0; k < 3; k++) { Object.DestroyImmediate(before[k]); Object.DestroyImmediate(after[k]); }
        return err;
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
        if (plan.Critical % 2 != 0) errors.Add($"L{num}: kritik tek sayı ({plan.Critical}).");

        var pattern = ColorSortGenerator.PatternCells(size, num, s);
        if (pattern.Count != plan.Fixed + plan.CornerNeighbors)
            errors.Add($"L{num}: desen {pattern.Count} != P+K {plan.Fixed + plan.CornerNeighbors}.");
        // K tekse (tek sayı kuralı) tam bir köşe yakını hücresi eşsiz kalabilir.
        int unpaired = 0;
        foreach (var p in pattern)
        {
            if (!locked.Contains(p)) errors.Add($"L{num}: desen hücresi {p} kilitli değil.");
            if (!pattern.Contains(new Vector2Int(last - p.x, last - p.y))) unpaired++;
        }
        if (unpaired != plan.CornerNeighbors % 2)
            errors.Add($"L{num}: desen 180° simetrik değil ({unpaired} eşsiz hücre, beklenen {plan.CornerNeighbors % 2}).");

        // Kritik kilitler (LockedCells − desen) 180° simetrik çiftler olmalı.
        foreach (var p in locked)
            if (!pattern.Contains(p) && (!locked.Contains(new Vector2Int(last - p.x, last - p.y)) ||
                                         pattern.Contains(new Vector2Int(last - p.x, last - p.y))))
                errors.Add($"L{num}: kritik kilit {p} 180° simetrik eşsiz.");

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

    /// <summary>
    /// Kritik kilitler (LockedCells − desen) arasında başka bir kilide yatay/dikey komşu olanları sayar ve uyarı olarak ekler.
    /// </summary>
    private static int CountAdjacentCritical(Level a, int num, GeneratorSettings s, List<string> warnings)
    {
        var locked = new HashSet<Vector2Int>(a.LockedCells);
        var pattern = ColorSortGenerator.PatternCells(a.Row, num, s);
        int count = 0;
        foreach (var p in a.LockedCells)
        {
            if (pattern.Contains(p) || !ColorSortGenerator.TouchesLock(p, locked)) continue;
            count++;
            warnings.Add($"L{num} ({a.Row}x{a.Row}): kritik kilit {p} başka bir kilide yatay/dikey komşu.");
        }
        return count;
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

        // level, sabit, köşe yakını, kritik, serbest
        int[,] spec =
        {
            { 1, 0, 0, 0, 9 },   { 5, 0, 0, 0, 9 },
            { 6, 2, 0, 0, 14 },  { 10, 2, 0, 0, 14 }, { 20, 2, 0, 0, 14 },
            { 21, 2, 0, 0, 23 }, { 45, 2, 0, 0, 23 },
            { 46, 4, 4, 4, 24 }, { 65, 4, 0, 0, 32 },
            { 66, 5, 7, 4, 33 }, { 85, 5, 0, 0, 44 },
            { 86, 6, 8, 6, 44 }, { 100, 6, 0, 0, 58 },
        };
        for (int i = 0; i < spec.GetLength(0); i++)
        {
            int lv = spec[i, 0];
            var p = ColorSortGenerator.GetLockPlan(lv, d);
            if (p.Fixed != spec[i, 1] || p.CornerNeighbors != spec[i, 2] || p.Critical != spec[i, 3] || p.Free != spec[i, 4])
                errors.Add($"Spec L{lv}: sabit {p.Fixed} köşe yakını {p.CornerNeighbors} kritik {p.Critical} serbest {p.Free} != " +
                           $"sabit {spec[i, 1]} köşe yakını {spec[i, 2]} kritik {spec[i, 3]} serbest {spec[i, 4]}.");
        }

        // Her 4x4 level (L6–L20): sabit 2, köşe yakını 0, kritik 0, serbest 14; yalnızca (3,0) ve (0,3) kilitli.
        var topLeft4 = new Vector2Int(3, 0);
        var bottomRight4 = new Vector2Int(0, 3);
        for (int lv = 6; lv <= 20; lv++)
        {
            var plan4 = ColorSortGenerator.GetLockPlan(lv, d);
            if (plan4.Fixed != 2 || plan4.CornerNeighbors != 0 || plan4.Critical != 0 || plan4.Free != 14)
                errors.Add($"Spec 4x4 L{lv}: sabit {plan4.Fixed}, köşe yakını {plan4.CornerNeighbors}, kritik {plan4.Critical}, serbest {plan4.Free} != sabit 2, köşe yakını 0, kritik 0, serbest 14.");

            var locked4 = ColorSortGenerator.PickLockedCells(4, lv, d);
            if (locked4.Count != 2 || !locked4.Contains(topLeft4) || !locked4.Contains(bottomRight4))
                errors.Add($"Spec 4x4 L{lv}: yalnızca (3,0) ve (0,3) kilitli olmalı. Bulunan=[{string.Join(", ", locked4)}].");
        }

        // Her 5x5 level (L21–L45): sabit 2, köşe yakını 0, kritik 0, serbest 23; yalnızca (4,0) ve (0,4) kilitli.
        var topLeft5 = new Vector2Int(4, 0);
        var bottomRight5 = new Vector2Int(0, 4);
        var bottomLeft5 = new Vector2Int(0, 0);
        var topRight5 = new Vector2Int(4, 4);
        var center5 = new Vector2Int(2, 2);
        for (int lv = 21; lv <= 45; lv++)
        {
            var plan5 = ColorSortGenerator.GetLockPlan(lv, d);
            if (plan5.Fixed != 2 || plan5.CornerNeighbors != 0 || plan5.Critical != 0 || plan5.Free != 23)
                errors.Add($"Spec 5x5 L{lv}: sabit {plan5.Fixed}, köşe yakını {plan5.CornerNeighbors}, kritik {plan5.Critical}, serbest {plan5.Free} != sabit 2, köşe yakını 0, kritik 0, serbest 23.");

            var locked5 = ColorSortGenerator.PickLockedCells(5, lv, d);
            if (locked5.Count != 2 || !locked5.Contains(topLeft5) || !locked5.Contains(bottomRight5)
                || locked5.Contains(bottomLeft5) || locked5.Contains(topRight5) || locked5.Contains(center5))
                errors.Add($"Spec 5x5 L{lv}: yalnızca (4,0) ve (0,4) kilitli olmalı; (0,0), (4,4) ve orta (2,2) kilitli olmamalı. Bulunan=[{string.Join(", ", locked5)}].");
        }

        var p8 = ColorSortGenerator.PatternCells(8, 100, d);
        if (!p8.Contains(new Vector2Int(3, 3)) || !p8.Contains(new Vector2Int(4, 4)) ||
            p8.Contains(new Vector2Int(3, 4)) || p8.Contains(new Vector2Int(4, 3)))
            errors.Add("Spec 8x8: orta çapraz (3,3)+(4,4) olmalı.");
        if (!ColorSortGenerator.PatternCells(7, 85, d).Contains(new Vector2Int(3, 3))) errors.Add("Spec 7x7: orta hücre yok.");
        Object.DestroyImmediate(d);
    }

    /// <summary>Diskteki Level_*.asset dosyasının boyut ve LockedCells listesi güncel kilit planı (GetLockPlan / PickLockedCells) ile birebir uyuşuyor mu.</summary>
    private static void CheckSavedAssetLocks(Level saved, int num, GeneratorSettings s, ColorSortGenerator.LockPlan plan, List<string> errors)
    {
        if (saved == null) return;
        if (saved.Row != plan.Size || saved.Col != plan.Size)
        {
            errors.Add($"Disk asset Level_{num:D3}: boyut {saved.Row}x{saved.Col} != beklenen {plan.Size}x{plan.Size}.");
            return;
        }
        var expected = ColorSortGenerator.PickLockedCells(plan.Size, num, s);
        if (saved.LockedCells == null)
        {
            errors.Add($"Disk asset Level_{num:D3}: LockedCells null (beklenen {expected.Count} kilit).");
            return;
        }
        bool match = saved.LockedCells.Count == expected.Count;
        if (match)
        {
            for (int k = 0; k < expected.Count; k++)
            {
                if (saved.LockedCells[k] != expected[k]) { match = false; break; }
            }
        }
        if (!match)
        {
            errors.Add(
                $"Disk asset Level_{num:D3}: LockedCells ({saved.LockedCells.Count}) güncel kilit planıyla ({expected.Count}) uyuşmuyor. " +
                $"Asset=[{string.Join(", ", saved.LockedCells)}], Beklenen=[{string.Join(", ", expected)}].");
        }
    }

    /// <summary>Diskteki GeneratorSettings.asset kilit kurallarının güncel kod varsayılanlarıyla uyuştuğunu doğrular.</summary>
    private static void CheckSettingsAssetLockRules(GeneratorSettings assetSettings, List<string> errors)
    {
        var defaults = ScriptableObject.CreateInstance<GeneratorSettings>();
        foreach (var expectedRule in defaults.LockRules)
        {
            var actualRule = assetSettings.GetLockRule(expectedRule.Size);
            if (actualRule.Pattern != expectedRule.Pattern
                || actualRule.NeighborKind != expectedRule.NeighborKind
                || actualRule.MaxCornerNeighbors != expectedRule.MaxCornerNeighbors
                || actualRule.UseEquation != expectedRule.UseEquation
                || actualRule.CriticalStart != expectedRule.CriticalStart
                || actualRule.CriticalEnd != expectedRule.CriticalEnd)
            {
                errors.Add(
                    $"GeneratorSettings.asset boyut {expectedRule.Size}x{expectedRule.Size} kilit kuralı güncel varsayılanla uyuşmuyor " +
                    $"(asset: {actualRule.Pattern}, köşe yakını üst sınırı {actualRule.MaxCornerNeighbors}, denklem {actualRule.UseEquation}, kritik {actualRule.CriticalStart}->{actualRule.CriticalEnd}; " +
                    $"beklenen: {expectedRule.Pattern}, köşe yakını üst sınırı {expectedRule.MaxCornerNeighbors}, denklem {expectedRule.UseEquation}, kritik {expectedRule.CriticalStart}->{expectedRule.CriticalEnd}).");
            }
        }
        Object.DestroyImmediate(defaults);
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
