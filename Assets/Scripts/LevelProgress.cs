using UnityEngine;

public static class LevelProgress
{
    public const string MaxUnlockedKey = "MaxUnlockedLevel";
    public const string TutorialDoneKey = "TutorialDone";
    public const string HintsKey = "HintsLeft";
    /// <summary>Son kalici ilerleme degisikliginin zamani (UTC ticks, string olarak; PlayerPrefs'te long yok).</summary>
    public const string SaveStampKey = "ProgressSavedAtUtc";
    public const int StartingHints = 5;
    public const int DefaultTotalLevels = 100;
    private const int StaleBestKeyMargin = 50;

    /// <summary>Global, kalici ipucu hakki (level'lar arasi tasinir, iade edilmez).</summary>
    public static int HintsLeft => PlayerPrefs.GetInt(HintsKey, StartingHints);

    /// <summary>Ipucu hakki degisince (harcama, ekleme, sifirlama) tetiklenir; acik UI sayaci guncellesin diye.</summary>
    public static event System.Action HintsChanged;

    /// <summary>Kalici ilerleme yerelde degisince (damga guncellendikten sonra) tetiklenir; bulut yuklemesi icin.</summary>
    public static event System.Action ProgressChanged;

    /// <summary>ApplySnapshot kaydi yazdiktan sonra tetiklenir (ProgressChanged tetiklenmez: yukleme dongusu olmasin).</summary>
    public static event System.Action SnapshotApplied;

    /// <summary>SaveStampKey'deki UTC ticks; yoksa veya okunamazsa 0.</summary>
    public static long SavedAtUtcTicks
    {
        get
        {
            string raw = PlayerPrefs.GetString(SaveStampKey, "");
            return long.TryParse(raw, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out long ticks) ? ticks : 0L;
        }
    }

    public static bool TryConsumeHint()
    {
        int left = HintsLeft;
        if (left <= 0) return false;
        PlayerPrefs.SetInt(HintsKey, left - 1);
        Stamp();
        PlayerPrefs.Save();
        HintsChanged?.Invoke();
        ProgressChanged?.Invoke();
        return true;
    }

    /// <summary>Ileride odul/reklam icin; amount &lt;= 0 yok sayilir.</summary>
    public static void AddHints(int amount)
    {
        if (amount <= 0) return;
        PlayerPrefs.SetInt(HintsKey, HintsLeft + amount);
        Stamp();
        PlayerPrefs.Save();
        HintsChanged?.Invoke();
        ProgressChanged?.Invoke();
    }

    public static bool IsTutorialDone =>
        PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1 || MaxUnlockedLevel > 1;

    public static void CompleteTutorial()
    {
        PlayerPrefs.SetInt(TutorialDoneKey, 1);
        Stamp();
        PlayerPrefs.Save();
        ProgressChanged?.Invoke();
    }

    public static int CurrentLevel =>
        Mathf.Max(1, PlayerPrefs.GetInt(GameManager.LevelKey, 1));

    // Eski kayıt: MaxUnlockedLevel yoksa Level esas alınır.
    public static int MaxUnlockedLevel =>
        Mathf.Max(PlayerPrefs.GetInt(MaxUnlockedKey, 1), CurrentLevel);

    public static bool IsUnlocked(int level) => level >= 1 && level <= MaxUnlockedLevel;

    public static int GetBestMoves(int level) => PlayerPrefs.GetInt("Best" + level, 0);

    public static bool IsCompleted(int level) => GetBestMoves(level) > 0;

    /// <summary>Kilitliyse hiçbir şey yazmaz, false döner.</summary>
    public static bool SelectLevel(int level)
    {
        if (!IsUnlocked(level)) return false;
        Write(level, MaxUnlockedLevel);
        return true;
    }

    /// <summary>Sonraki level'ı seçer; en yüksek açık level'ı asla düşürmez.</summary>
    public static void CompleteLevel(int level) =>
        CompleteLevel(level, DefaultTotalLevels);

    /// <summary>
    /// Toplam level sayısını bilen sürüm: MaxUnlocked asla totalLevels'ı aşmaz;
    /// son level bitince CurrentLevel sarma kuralını izler (LevelList.WrapAfterLast ? 1 : total).
    /// </summary>
    public static void CompleteLevel(int level, int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        int next = WrapLevel(level + 1, totalLevels);
        int max = Mathf.Min(totalLevels, Mathf.Max(MaxUnlockedLevel, level + 1));
        Write(next, max);
    }

    /// <summary>
    /// Level numarasını 1..totalLevels aralığına getirir; toplamı aşarsa
    /// LevelList.WrapAfterLast kuralını izler (GEÇİCİ sarma davranışı tek yerde).
    /// </summary>
    public static int WrapLevel(int level, int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        if (level < 1) return 1;
        if (level <= totalLevels) return level;
#pragma warning disable CS0162 // WrapAfterLast sabit; dallardan biri erişilemez
        return LevelList.WrapAfterLast ? ((level - 1) % totalLevels) + 1 : totalLevels;
#pragma warning restore CS0162
    }

    /// <summary>
    /// Eski sürüm kayıtlarını (ör. Level=101, MaxUnlocked=101) kalıcı olarak düzeltir.
    /// Değerler zaten geçerliyse hiçbir şey yazmaz.
    /// </summary>
    public static void Normalize(int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        int storedCurrent = PlayerPrefs.GetInt(GameManager.LevelKey, 1);
        int storedMax = PlayerPrefs.GetInt(MaxUnlockedKey, 1);
        if (storedCurrent <= totalLevels && storedMax <= totalLevels) return;
        Write(WrapLevel(storedCurrent, totalLevels),
            Mathf.Min(totalLevels, Mathf.Max(storedMax, storedCurrent)));
    }

    /// <summary>
    /// Ana menü CONTINUE hedefi: en yüksek açık level. Son level de tamamlanmışsa
    /// (sarma sonrası) CurrentLevel izlenir; böylece başa dönme menüden de çalışır.
    /// </summary>
    public static int GetContinueLevel(int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        int max = Mathf.Min(MaxUnlockedLevel, totalLevels);
        if (max >= totalLevels && IsCompleted(totalLevels))
            return WrapLevel(CurrentLevel, totalLevels);
        return max;
    }

    public static void ResetAll(int totalLevels = DefaultTotalLevels)
    {
        // Eski sürümlerde toplamı aşan Best anahtarları oluşmuş olabilir: kayıttaki en yüksek değere kadar sil.
        int upper = Mathf.Max(totalLevels + StaleBestKeyMargin,
            Mathf.Max(PlayerPrefs.GetInt(MaxUnlockedKey, 1), PlayerPrefs.GetInt(GameManager.LevelKey, 1)));
        PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.DeleteKey(HintsKey);
        PlayerPrefs.DeleteKey(MaxUnlockedKey);
        PlayerPrefs.DeleteKey(GameManager.LevelKey);
        for (int i = 1; i <= upper; i++)
            PlayerPrefs.DeleteKey("Best" + i);
        PlayerPrefs.DeleteKey(SaveStampKey);
        PlayerPrefs.Save();
        HintsChanged?.Invoke();
        ProgressChanged?.Invoke();
    }

    // SelectLevel, CompleteLevel ve (gercekten yazdiginda) Normalize buradan gecer.
    private static void Write(int current, int max)
    {
        PlayerPrefs.SetInt(MaxUnlockedKey, max);
        PlayerPrefs.SetInt(GameManager.LevelKey, current);
        Stamp();
        PlayerPrefs.Save();
        ProgressChanged?.Invoke();
    }

    private static void Stamp() => WriteStamp(System.DateTime.UtcNow.Ticks);

    private static void WriteStamp(long ticks) =>
        PlayerPrefs.SetString(SaveStampKey, ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Yerel ilerlemenin bulut anlik goruntusu (best dizisi totalLevels uzunlugunda).</summary>
    public static CloudSaveData ToSnapshot(int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        var best = new int[totalLevels];
        for (int i = 0; i < totalLevels; i++)
            best[i] = GetBestMoves(i + 1);
        return new CloudSaveData
        {
            version = CloudSaveData.CurrentVersion,
            savedAtUtcTicks = SavedAtUtcTicks,
            maxUnlocked = Mathf.Min(MaxUnlockedLevel, totalLevels),
            currentLevel = CurrentLevel,
            best = best,
            tutorialDone = IsTutorialDone,
            hintsLeft = HintsLeft,
        };
    }

    /// <summary>
    /// Birlestirilmis anlik goruntuyu yerel kayda yazar (damga = data.savedAtUtcTicks, simdi degil).
    /// HintsChanged ve SnapshotApplied tetiklenir; ProgressChanged tetiklenmez (yukleme kararini servis verir).
    /// Damga haric herhangi bir alan degistiyse true doner. data null ise false.
    /// </summary>
    public static bool ApplySnapshot(CloudSaveData data, int totalLevels)
    {
        if (data == null) return false;
        totalLevels = Mathf.Max(1, totalLevels);
        var before = ToSnapshot(totalLevels);

        var d = data.Clone();
        d.Sanitize();
        int current = WrapLevel(d.currentLevel, totalLevels);
        int max = Mathf.Max(Mathf.Clamp(d.maxUnlocked, 1, totalLevels), current);

        PlayerPrefs.SetInt(GameManager.LevelKey, current);
        PlayerPrefs.SetInt(MaxUnlockedKey, max);
        for (int i = 0; i < totalLevels; i++)
        {
            int value = i < d.best.Length ? d.best[i] : 0;
            if (value > 0) PlayerPrefs.SetInt("Best" + (i + 1), value);
            else PlayerPrefs.DeleteKey("Best" + (i + 1));
        }
        if (d.tutorialDone) PlayerPrefs.SetInt(TutorialDoneKey, 1);
        else PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.SetInt(HintsKey, d.hintsLeft);
        WriteStamp(d.savedAtUtcTicks);
        PlayerPrefs.Save();

        HintsChanged?.Invoke();
        SnapshotApplied?.Invoke();

        return !SameIgnoringStamp(before, ToSnapshot(totalLevels));
    }

    private static bool SameIgnoringStamp(CloudSaveData a, CloudSaveData b)
    {
        if (a.version != b.version || a.maxUnlocked != b.maxUnlocked || a.currentLevel != b.currentLevel
            || a.tutorialDone != b.tutorialDone || a.hintsLeft != b.hintsLeft
            || a.best.Length != b.best.Length)
            return false;
        for (int i = 0; i < a.best.Length; i++)
            if (a.best[i] != b.best[i]) return false;
        return true;
    }
}
