using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Saf C# level üretici. MonoBehaviour / AssetDatabase kullanmaz.
/// Aynı (baseSeed, levelIndex, RerollOffset, settings) = aynı level.
/// Renkler: Color sRGB kabul edilir (proje Gamma). Model (v2): merkez + Oklab'da dik iki vektör (açıklık u_L, ton u_h);
/// köşeler paralelkenar → Level.GradientColor'ın Oklab bilinear karışımı tam doğrusal.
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

    /// <summary>Seçilen renk adayının bilgisi. Yalnızca ölçüm (self-test) için; asset'e yazılmaz.</summary>
    public struct ColorInfo
    {
        public bool Diagonal, Swap;
        public int SignL, SignH;
        /// <summary>Altın açı ham tonu (sapmasız), seeded sapma ve son ton (derece, 0..360).</summary>
        public float RawHue, Jitter, Hue;
        /// <summary>
        /// Adayın bulunduğu aşama: 0 seeded sapma, 1 ±HueJitterWide genişleme, 2 esnek minΔE (|u_h| küçültüldü, taban üstü),
        /// 3 taban altı / geçen aday yok (en iyi aday + uyarı).
        /// </summary>
        public int Phase;
        /// <summary>Merkez OkLCh açıklığı (arka plan kaydırması dahil) ve chroma.</summary>
        public float CenterL, CenterC;
        /// <summary>Kullanılan |u_h| (esnek minΔE'de küçültülmüş).</summary>
        public float HueVector;
        /// <summary>Hedef |u_h| = max(kontrast eğrisi, eşik × (N−1) / w).</summary>
        public float TargetHueVector;
        public bool OutOfGamut;
        /// <summary>null: bütün kurallar geçti; değilse ihlal açıklaması.</summary>
        public string Fails;
    }

    /// <param name="levelIndex">0 tabanlı (Level 1 = 0).</param>
    public static void Fill(Level target, int levelIndex, int baseSeed, GeneratorSettings s)
        => Fill(target, levelIndex, baseSeed, s, out _);

    public static void Fill(Level target, int levelIndex, int baseSeed, GeneratorSettings s, out ColorInfo info)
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

        Vector3 bgLab = Oklab.FromSrgb(target.BackGroundColor);
        Vector3[] best = PickCorners(rng, levelNumber, size, contrast, bgLab, s, out info);
        ApplyCorners(target, best);
        if (info.Fails != null)
        {
            Debug.LogWarning(
                $"[ColorSortGenerator] Level {levelNumber}: taramada bütün kurallara uyan aday " +
                $"bulunamadı, esnek minΔE tabanı da sağlanamadı ({info.Fails}). En iyi aday kullanıldı.");
        }

        target.LockedCells = PickLockedCells(target, levelNumber, s);

        target.Solution = new List<Color>(size * size);
        for (int row = 0; row < size; row++)
            for (int col = 0; col < size; col++)
                target.Solution.Add(Level.GradientColor(target, row, col));

        // Yalnızca bilgi: serbest hücre çokluğu + renk yakınlığı.
        int free = size * size - target.LockedCells.Count;
        float freeNorm = Mathf.Clamp01(free / 64f);
        float bestDE = MinPairwiseDeltaE(target);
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

    /// <summary>Çamur kontrolü: orta tonda düşük chroma ya da kahverengi/zeytin bölgesi.</summary>
    public static bool IsMud(Color c, GeneratorSettings s) => IsMudLch(Oklab.ToOklch(c), s);

    private static bool IsMudLch(Vector3 lch, GeneratorSettings s)
    {
        if (lch.x < s.MidToneMaxLightness && lch.y < s.MinCellChroma) return true;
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

    private const double GoldenAngle = 137.5;

    // Deterministik tarama ızgarası: merkez açıklığı adımı (eski 0.55–0.72 / 8 adım ≈ 0.024), chroma adım sayısı, genişlemede ton adımı.
    private const double CenterLightnessStep = 0.025;
    private const int CenterChromaSteps = 5;
    private const double WideHueStep = 5.0;
    // Esnek minΔE: merkez chroma adımı (FlexChromaMin–CenterChroma.y; 0.065–0.14 → 6 değer), |u_h| ölçeğinin ikili
    // aramasında en küçük ölçek ve adım sayısı.
    private const double FlexChromaStep = 0.015;
    private const double MinShrinkScale = 0.05;
    private const int ShrinkIterations = 12;

    /// <summary>
    /// Köşeler (Oklab), sıra: TL, TR, BL, BR. Seed yalnızca yönelimi ve ton sapmasını belirler; merkez sabit ızgarada taranır.
    /// Aşama 0: hedef ton (ham ton + seeded sapma), merkez L × C ızgarası. Geçen aday yoksa aşama 1: ham ton ± HueJitterWide
    /// (WideHueStep adımlarla) × aynı ızgara. Bir aşamada bütün kuralları geçen adaylar arasından hedef tona en yakın olan seçilir
    /// (eşitlikte merkez chroma en yüksek, o da eşitse gamut payı en büyük, sonra ilk). Hiç geçen yoksa aşama 2 (esnek minΔE):
    /// ham ton ± FlexHueWindow penceresinin her tonu ve merkezi (chroma FlexChromaMin–CenterChroma.y) için |u_h| (ve |u_L|)
    /// gamut, çamur ve arka plan geçene kadar küçültülür; minΔE'si tabana (GetMinDeltaEFloor) ulaşanlardan merkez chroma'sı en
    /// yüksek seçilir (eşitlikte hedef tona en yakın, sonra minΔE en yüksek). Hiçbiri ulaşamazsa minΔE'si en yüksek aday
    /// (eşitlikte hedef tona en yakın) seçilir: aşama 3, aday + ihlal açıklaması.
    /// Gamut ve çamur ihlal eden aday yalnızca küçültmeyle de hiç geçen bulunamazsa (son çare) döner.
    /// </summary>
    private static Vector3[] PickCorners(System.Random rng, int levelNumber, int size, float contrast, Vector3 bgLab,
        GeneratorSettings s, out ColorInfo info)
    {
        double w = s.LightnessWeight;
        // Alt sınır; ×1.01 pay: sRGB'ye yazıp geri okumadaki float yuvarlaması eşiğin tam altına düşürmesin.
        double need = s.MinPairwiseDeltaE / 100.0 * Math.Max(1, size - 1) / Math.Max(1e-4, w) * 1.01;
        double curve = Lerp(s.HueVectorHard, s.HueVectorEasy, size == 3 ? 1.0 : contrast);
        double uh = Math.Max(curve, need);
        double ul = w * uh;

        // Yönelim. a: yatay (col), b: dikey (row, row 0 = alt).
        bool diagonal = rng.NextDouble() < s.GetDiagonalChance(levelNumber);
        int signL = Sign(rng), signH = Sign(rng);
        bool swap = rng.NextDouble() < 0.5;
        if (size == 3) { diagonal = false; signL = 1; swap = false; } // 3x3: düz, açıklık dikey, alt koyu üst açık

        double rawHue = Wrap360(s.HueOrigin + levelNumber * GoldenAngle);
        double jitter = (rng.NextDouble() * 2.0 - 1.0) * s.HueJitter;

        var wide = new List<double>();
        for (double d = -s.HueJitterWide; d <= s.HueJitterWide + 1e-6; d += WideHueStep) wide.Add(d);
        var phases = new[] { new List<double> { jitter }, wide };
        var window = new List<double> { jitter };
        for (double d = -s.FlexHueWindow; d <= s.FlexHueWindow + 1e-6; d += WideHueStep) window.Add(d);
        int flexChromaSteps = Math.Max(2, GeneratorSettings.RoundHalfUp((s.CenterChroma.y - s.FlexChromaMin) / FlexChromaStep) + 1);

        int lightnessSteps = Math.Max(2, GeneratorSettings.RoundHalfUp((s.CenterLightness.y - s.CenterLightness.x) / CenterLightnessStep) + 1);
        float floor = s.GetMinDeltaEFloor(size);

        Vector3[] best = null, bestPass = null;
        int bestFails = int.MaxValue, bestOut = int.MaxValue;
        float bestDE = float.NegativeInfinity, bestMargin = float.NegativeInfinity;
        double bestHueDist = double.PositiveInfinity, bestC = double.NegativeInfinity;
        info = new ColorInfo
        {
            Diagonal = diagonal, Swap = swap, SignL = signL, SignH = signH, HueVector = (float)uh, TargetHueVector = (float)uh,
            RawHue = (float)rawHue, Jitter = (float)jitter, Phase = 3,
        };
        ColorInfo passInfo = info;

        for (int phase = 0; phase < phases.Length && bestPass == null; phase++)
        {
            foreach (double offset in phases[phase])
            {
                double h = (rawHue + offset) * Math.PI / 180.0;
                double hueDist = Math.Abs(offset - jitter);
                Axes(h, 1.0, out Vector3 a, out Vector3 b);

                for (int li = 0; li < lightnessSteps; li++)
                    for (int ci = 0; ci < CenterChromaSteps; ci++)
                    {
                        double centerL = Lerp(s.CenterLightness.x, s.CenterLightness.y, li / (double)(lightnessSteps - 1));
                        double centerC = Lerp(s.CenterChroma.x, s.CenterChroma.y, ci / (double)(CenterChromaSteps - 1));
                        Evaluate(h, centerL, centerC, a, b, out var cells, out double L, out float bgDE, out int outCount,
                            out int mud, out float margin);
                        float de = MinPairwise(cells);

                        var why = new List<string>();
                        if (outCount > 0) why.Add($"gamut dışı hücre {outCount}");
                        if (mud > 0) why.Add($"çamur hücre {mud}");
                        if (de < s.MinPairwiseDeltaE) why.Add($"minΔE {de:F2} < {s.MinPairwiseDeltaE:F2}");
                        if (bgDE < s.MinBackgroundDeltaE) why.Add($"arka plan ΔE {bgDE:F2} < {s.MinBackgroundDeltaE:F2}");

                        if (why.Count == 0)
                        {
                            bool closer = hueDist < bestHueDist - 1e-9
                                || (Math.Abs(hueDist - bestHueDist) <= 1e-9 && (centerC > bestC + 1e-9
                                    || (Math.Abs(centerC - bestC) <= 1e-9 && margin > bestMargin)));
                            if (closer)
                            {
                                bestHueDist = hueDist;
                                bestC = centerC;
                                bestMargin = margin;
                                bestPass = Corners(cells);
                                passInfo.Fails = null;
                                passInfo.OutOfGamut = false;
                                passInfo.Hue = (float)Wrap360(h * 180.0 / Math.PI);
                                passInfo.CenterL = (float)L;
                                passInfo.CenterC = (float)centerC;
                                passInfo.Phase = phase;
                            }
                            continue;
                        }

                        bool better = why.Count < bestFails
                            || (why.Count == bestFails && (outCount < bestOut || (outCount == bestOut && de > bestDE)));
                        if (better)
                        {
                            bestFails = why.Count;
                            bestOut = outCount;
                            bestDE = de;
                            best = Corners(cells);
                            info.Fails = string.Join(", ", why);
                            info.OutOfGamut = outCount > 0;
                            info.Hue = (float)Wrap360(h * 180.0 / Math.PI);
                            info.CenterL = (float)L;
                            info.CenterC = (float)centerC;
                        }
                    }
            }
        }

        if (bestPass != null)
        {
            info = passInfo;
            return bestPass;
        }

        // Esnek minΔE: gamut, çamur ve arka plan kesin; |u_h| bunlar geçene kadar küçültülür (ikili arama).
        // Hücre farkları merkezden bağımsız ve ölçekle doğrusal: minΔE = minΔE(ölçek 1) × ölçek.
        // Tabana ulaşanlardan merkez chroma en yüksek (eşitlikte hedef tona en yakın, sonra minΔE en yüksek); hiçbiri
        // ulaşamazsa minΔE en yüksek (eşitlikte hedef tona en yakın).
        Vector3[] flex = null;
        float flexDE = float.NegativeInfinity;
        double flexHueDist = double.PositiveInfinity, flexC = double.NegativeInfinity;
        bool flexReached = false;
        ColorInfo flexInfo = info;
        foreach (double offset in window)
        {
            double h = (rawHue + offset) * Math.PI / 180.0;
            double hueDist = Math.Abs(offset - jitter);
            Axes(h, 1.0, out Vector3 a1, out Vector3 b1);
            float de1 = MinPairwise(Cells(Vector3.zero, a1, b1, size));
            if (de1 < floor && (flexReached || de1 < flexDE - 1e-4f)) continue;

            for (int li = 0; li < lightnessSteps; li++)
                for (int ci = 0; ci < flexChromaSteps; ci++)
                {
                    double centerL = Lerp(s.CenterLightness.x, s.CenterLightness.y, li / (double)(lightnessSteps - 1));
                    double centerC = Lerp(s.FlexChromaMin, s.CenterChroma.y, ci / (double)(flexChromaSteps - 1));
                    if (!Strict(h, centerL, centerC, MinShrinkScale)) continue;
                    double lo = MinShrinkScale, hi = 1.0;
                    for (int it = 0; it < ShrinkIterations; it++)
                    {
                        double mid = (lo + hi) * 0.5;
                        if (Strict(h, centerL, centerC, mid)) lo = mid; else hi = mid;
                    }

                    float de = de1 * (float)lo;
                    bool reached = de >= floor;
                    bool better;
                    if (reached != flexReached) better = reached;
                    else if (reached)
                        better = centerC > flexC + 1e-9
                            || (Math.Abs(centerC - flexC) <= 1e-9 && (hueDist < flexHueDist - 1e-9
                                || (Math.Abs(hueDist - flexHueDist) <= 1e-9 && de > flexDE + 1e-4f)));
                    else
                        better = de > flexDE + 1e-4f || (Math.Abs(de - flexDE) <= 1e-4f && hueDist < flexHueDist - 1e-9);
                    if (!better) continue;
                    Axes(h, lo, out Vector3 a, out Vector3 b);
                    Evaluate(h, centerL, centerC, a, b, out var cells, out double L, out _, out _, out _, out _);
                    flexReached = reached;
                    flexDE = de;
                    flexC = centerC;
                    flexHueDist = hueDist;
                    flex = Corners(cells);
                    flexInfo.Hue = (float)Wrap360(h * 180.0 / Math.PI);
                    flexInfo.CenterL = (float)L;
                    flexInfo.CenterC = (float)centerC;
                    flexInfo.HueVector = (float)(uh * lo);
                    flexInfo.OutOfGamut = false;
                    flexInfo.Phase = de >= floor ? 2 : 3;
                    flexInfo.Fails = de >= floor ? null : $"minΔE {de:F2} < taban {floor:F2}";
                }
        }

        if (flex != null)
        {
            info = flexInfo;
            return flex;
        }
        return best;

        // a, b: yönelime göre vektörler; |u_h| = uh·ölçek, |u_L| = w·|u_h|.
        void Axes(double h, double scale, out Vector3 a, out Vector3 b)
        {
            var hueDir = new Vector3(0f, (float)-Math.Sin(h), (float)Math.Cos(h)); // ab düzlemine teğet
            Vector3 vL = new Vector3((float)(signL * ul * scale), 0f, 0f);
            Vector3 vH = hueDir * (float)(signH * uh * scale);
            if (diagonal) { a = (vL + vH) / Mathf.Sqrt(2f); b = (vL - vH) / Mathf.Sqrt(2f); }
            else { a = vH; b = vL; }
            if (swap) (a, b) = (b, a);
        }

        // Hücreler; arka plana yakın hücre varsa merkez açıklığı aşağı kaydırılır.
        void Evaluate(double h, double centerL, double centerC, Vector3 a, Vector3 b, out Vector3[] cells, out double L,
            out float bgDE, out int outCount, out int mud, out float margin)
        {
            L = centerL;
            cells = null;
            bgDE = 0f;
            for (int shift = 0; shift < 4; shift++)
            {
                var center = new Vector3((float)L, (float)(centerC * Math.Cos(h)), (float)(centerC * Math.Sin(h)));
                cells = Cells(center, a, b, size);
                bgDE = MinDeltaETo(cells, bgLab);
                if (bgDE >= s.MinBackgroundDeltaE) break;
                L -= (s.MinBackgroundDeltaE - bgDE) / 100.0 + 0.005;
            }

            outCount = 0;
            mud = 0;
            margin = float.PositiveInfinity;
            foreach (var c in cells)
            {
                margin = Mathf.Min(margin, Oklab.GamutMargin(c));
                if (!Oklab.InGamut(c)) outCount++;
                float C = Mathf.Sqrt(c.y * c.y + c.z * c.z);
                float hd = Mathf.Atan2(c.z, c.y) * Mathf.Rad2Deg;
                if (hd < 0f) hd += 360f;
                if (IsMudLch(new Vector3(c.x, C, hd), s)) mud++;
            }
        }

        // Kesin kurallar (gamut, çamur, arka plan) bu ölçekte geçiyor mu.
        bool Strict(double h, double centerL, double centerC, double scale)
        {
            Axes(h, scale, out Vector3 a, out Vector3 b);
            Evaluate(h, centerL, centerC, a, b, out _, out _, out float bgDE, out int outCount, out int mud, out _);
            return outCount == 0 && mud == 0 && bgDE >= s.MinBackgroundDeltaE;
        }

        Vector3[] Corners(Vector3[] cells) => new[] { Corner(cells, size, 0, size - 1), Corner(cells, size, size - 1, size - 1),
                                                      Corner(cells, size, 0, 0), Corner(cells, size, size - 1, 0) };
    }

    /// <summary>Hücre Oklab değerleri, row-major (row 0 = alt): merkez + (x−½)·a + (y−½)·b.</summary>
    private static Vector3[] Cells(Vector3 center, Vector3 a, Vector3 b, int size)
    {
        var cells = new Vector3[size * size];
        float d = Mathf.Max(1, size - 1);
        for (int row = 0; row < size; row++)
            for (int col = 0; col < size; col++)
                cells[row * size + col] = center + (col / d - 0.5f) * a + (row / d - 0.5f) * b;
        return cells;
    }

    private static Vector3 Corner(Vector3[] cells, int size, int col, int row) => cells[row * size + col];

    private static float MinPairwise(Vector3[] labs)
    {
        float minSq = float.PositiveInfinity;
        for (int i = 0; i < labs.Length; i++)
            for (int j = i + 1; j < labs.Length; j++)
                minSq = Mathf.Min(minSq, (labs[i] - labs[j]).sqrMagnitude);
        return Mathf.Sqrt(minSq) * 100f;
    }

    private static float MinDeltaETo(Vector3[] labs, Vector3 target)
    {
        float minSq = float.PositiveInfinity;
        foreach (var c in labs) minSq = Mathf.Min(minSq, (c - target).sqrMagnitude);
        return Mathf.Sqrt(minSq) * 100f;
    }

    private static Color SampleBackground(System.Random rng, GeneratorSettings s)
    {
        double L = Lerp(s.BackgroundLightness.x, s.BackgroundLightness.y, rng.NextDouble());
        double C = s.BackgroundMaxChroma * rng.NextDouble();
        double h = rng.NextDouble() * 360.0;
        return Oklab.FromOklchInGamut(L, C, h);
    }

    private static void ApplyCorners(Level l, Vector3[] c)
    {
        l.TopLeftColor = Oklab.ToSrgb(c[0]);
        l.TopRightColor = Oklab.ToSrgb(c[1]);
        l.BottomLeftColor = Oklab.ToSrgb(c[2]);
        l.BottomRightColor = Oklab.ToSrgb(c[3]);
    }

    // ---------------------------------------------------------------- kilitler

    /// <summary>
    /// Kilit sayıları. Denklemli boyutlarda (UseEquation = true; varsayılan 6x6+):
    /// A = N² − P, F = round(A·(s + (1−s)·t)), E = A − F, C = round(E·k),
    /// K = E − C (maksimuma ve çift sayıya indirilir, artan C'ye). Diğerlerinde: P + eski kritik sayısı.
    /// Tek sayı kuralı (en son): C tekse son kritik kilit köşe yakınına (K + 1); kapasite doluysa serbest (F + 1).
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
        int maxK = Mathf.Min(rule.MaxCornerNeighbors, CornerNeighborOrder(size, rule.NeighborKind).Count);

        if (rule.UseEquation)
        {
            double t = s.GetBandProgress(levelNumber);
            double fs = s.FreeRatioStart;
            int f = Mathf.Clamp(GeneratorSettings.RoundHalfUp(a * (fs + (1.0 - fs) * t)), 0, a);
            int e = a - f;
            c = GeneratorSettings.RoundHalfUp(e * (double)s.CriticalShare);
            k = e - c;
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

        // Tek sayı kuralı: kritik kilitler hep 180° simetrik çift.
        if (c % 2 == 1)
        {
            c--;
            if (k < maxK) k++;
        }

        return new LockPlan { Size = size, Fixed = p, CornerNeighbors = k, Critical = c, Free = n - p - k - c };
    }

    /// <summary>Renkten bağımsız kilitler: sabit desen + köşe yakını (180° simetrik çiftler; K tekse son hücre eşsiz).</summary>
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
        if (rule.Pattern == GeneratorSettings.FixedLockPattern.DiagonalCorners)
        {
            cells.Add(new Vector2Int(last, 0)); // görsel sol üst (row = size - 1, col = 0)
            cells.Add(new Vector2Int(0, last)); // görsel sağ alt (row = 0, col = size - 1)
            return cells;
        }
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

    /// <summary>Desen + kritik kilitler. Vector2Int(row, col), sıralı.</summary>
    public static List<Vector2Int> PickLockedCells(int size, int levelNumber, GeneratorSettings s)
    {
        LockPlan plan = GetLockPlan(levelNumber, s);
        var locked = PatternCells(size, levelNumber, s);
        if (plan.Critical > 0) AddCriticalCells(size, locked, plan.Critical);

        var result = new List<Vector2Int>(locked);
        result.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return result;
    }

    private static List<Vector2Int> PickLockedCells(Level l, int levelNumber, GeneratorSettings s)
        => PickLockedCells(l.Row, levelNumber, s);

    /// <summary>
    /// Çiftler halinde: 180° simetrik eşi de serbest olan hücreler arasından mevcut kilitlere en uzak olanı (en yakın kilide
    /// Öklid mesafesi en büyük) eşiyle birlikte kilitle, tekrarla. Hücre ve eşi hiçbir kilide yatay/dikey komşu olamaz;
    /// böyle aday yoksa kural gözetilmeden en uzak aday seçilir (self-test uyarır). Eşitlikte row-major ilk hücre.
    /// </summary>
    private static void AddCriticalCells(int size, HashSet<Vector2Int> locked, int count)
    {
        int last = size - 1;
        for (int added = 0; added < count; added += 2)
        {
            Vector2Int bestFree = new Vector2Int(-1, -1), bestAny = bestFree;
            int bestFreeD = -1, bestAnyD = -1;
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                {
                    var p = new Vector2Int(row, col);
                    var q = new Vector2Int(last - row, last - col);
                    if (p == q || locked.Contains(p) || locked.Contains(q)) continue;
                    int d = NearestLockSq(p, locked);
                    if (d > bestAnyD) { bestAnyD = d; bestAny = p; }
                    if (d > bestFreeD && !TouchesLock(p, locked) && !TouchesLock(q, locked) && !Orthogonal(p, q))
                    {
                        bestFreeD = d;
                        bestFree = p;
                    }
                }
            Vector2Int pick = bestFreeD >= 0 ? bestFree : bestAny;
            if (bestAnyD < 0) break;
            locked.Add(pick);
            if (added + 1 < count) locked.Add(new Vector2Int(last - pick.x, last - pick.y));
        }
    }

    private static int NearestLockSq(Vector2Int p, HashSet<Vector2Int> locked)
    {
        int best = int.MaxValue;
        foreach (var l in locked)
        {
            int dx = l.x - p.x, dy = l.y - p.y;
            best = Math.Min(best, dx * dx + dy * dy);
        }
        return best;
    }

    /// <summary>p'nin yatay/dikey komşularından biri kilitli mi.</summary>
    public static bool TouchesLock(Vector2Int p, HashSet<Vector2Int> locked)
        => locked.Contains(p + Vector2Int.up) || locked.Contains(p + Vector2Int.down)
        || locked.Contains(p + Vector2Int.left) || locked.Contains(p + Vector2Int.right);

    private static bool Orthogonal(Vector2Int p, Vector2Int q) => Math.Abs(p.x - q.x) + Math.Abs(p.y - q.y) == 1;

    // ---------------------------------------------------------------- yardımcılar

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double Wrap360(double h) => ((h % 360.0) + 360.0) % 360.0;
    private static int Sign(System.Random rng) => rng.NextDouble() < 0.5 ? -1 : 1;
}
