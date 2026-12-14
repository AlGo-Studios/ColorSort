using UnityEngine;

public static class LevelProgress
{
    public const string MaxUnlockedKey = "MaxUnlockedLevel";
    public const string TutorialDoneKey = "TutorialDone";
    public const string HintsKey = "HintsLeft";
    /// <summary>Son kalici ilerleme degisikliginin zamani (UTC ticks, string olarak; PlayerPrefs'te long yok).</summary>
    public const string SaveStampKey = "ProgressSavedAtUtc";
    /// <summary>Ipucu hakkinin son degistigi an (UTC ticks, string).</summary>
    public const string HintsStampKey = "HintsSavedAtUtc";
    /// <summary>Son "ilerlemeyi sifirla" ani (reset epoch, UTC ticks, string).</summary>
    public const string ResetStampKey = "ProgressResetAtUtc";
    public const int StartingHints = 5;
    public const int DefaultTotalLevels = 100;
    private const int StaleBestKeyMargin = 50;

    /// <summary>Global, kalici ipucu hakki (level'lar arasi tasinir, iade edilmez).</summary>
    public static int HintsLeft => PlayerPrefs.GetInt(HintsKey, StartingHints);

    /// <summary>Ipucu hakki degisince (harcama, ekleme, sifirlama) tetiklenir; acik UI sayaci guncellesin diye.</summary>
    public static event System.Action HintsChanged;

    /// <summary>Kalici ilerleme yerelde degisince (damga guncellendikten sonra) tetiklenir; bulut yuklemesi icin.</summary>
    public static event System.Action ProgressChanged;

    /// <summary>ApplySnapshot kayitta gercek bir degisiklik yaptiginda tetiklenir (ProgressChanged tetiklenmez: yukleme dongusu olmasin).</summary>
    public static event System.Action SnapshotApplied;

    /// <summary>ResetAll sonrasi tetiklenir (ProgressChanged yerine); servis sifirlanmis durumu yukler.</summary>
    public static event System.Action ProgressReset;

    /// <summary>SaveStampKey'deki UTC ticks; yoksa, negatifse veya okunamazsa 0.</summary>
    public static long SavedAtUtcTicks => ReadTicks(SaveStampKey);

    /// <summary>HintsStampKey'deki UTC ticks; yoksa, negatifse veya okunamazsa 0.</summary>
    public static long HintsSavedAtUtcTicks => ReadTicks(HintsStampKey);

    /// <summary>ResetStampKey'deki UTC ticks; yoksa, negatifse veya okunamazsa 0 (hic sifirlanmadi).</summary>
    public static long ResetAtUtcTicks => ReadTicks(ResetStampKey);

    public static bool TryConsumeHint()
    {
        int left = HintsLeft;
        if (left <= 0) return false;
        PlayerPrefs.SetInt(HintsKey, left - 1);
        StampHints();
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
        StampHints();
        Stamp();
        PlayerPrefs.Save();
        HintsChanged?.Invoke();
        ProgressChanged?.Invoke();
    }

    public static bool IsTutorialDone =>
        PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1 || MaxUnlockedLevel > 1;

    public static void CompleteTutorial()
    {
        if (PlayerPrefs.GetInt(TutorialDoneKey, 0) == 1) return; // zaten kayitli: yazma/damga/olay yok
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

    /// <summary>
    /// En iyi hamleyi kaydeder: moves en az 1 sayilir; kayit yoksa veya daha iyiyse yazar ve true doner.
    /// Kendi basina damga/olay yok (ardindan CompleteLevel gelir).
    /// </summary>
    public static bool RecordBestMoves(int level, int moves)
    {
        moves = Mathf.Max(1, moves);
        int current = GetBestMoves(level);
        if (current != 0 && moves >= current) return false;
        PlayerPrefs.SetInt("Best" + level, moves);
        return true;
    }

    /// <summary>Kilitliyse hiçbir şey yazmaz, false döner.</summary>
    public static bool SelectLevel(int level)
    {
        if (!IsUnlocked(level)) return false;
        // Degisiklik yoksa yazma/damga/olay yok.
        if (level == CurrentLevel && PlayerPrefs.GetInt(MaxUnlockedKey, 1) == MaxUnlockedLevel) return true;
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
    /// Değerler zaten geçerliyse hiçbir şey yazmaz. Yalnızca göç: damga/olay yok.
    /// </summary>
    public static void Normalize(int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        int storedCurrent = PlayerPrefs.GetInt(GameManager.LevelKey, 1);
        int storedMax = PlayerPrefs.GetInt(MaxUnlockedKey, 1);
        if (storedCurrent <= totalLevels && storedMax <= totalLevels) return;
        SetLevelValues(WrapLevel(storedCurrent, totalLevels),
            Mathf.Min(totalLevels, Mathf.Max(storedMax, storedCurrent)));
        PlayerPrefs.Save();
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

    /// <summary>
    /// Ilerlemeyi siler; damga anahtarlari silinmez: reset epoch, genel ve ipucu damgasi "simdi" olur
    /// (StartingHints'li taze durum en yeni gercektir). HintsChanged + ProgressReset tetiklenir, ProgressChanged degil.
    /// </summary>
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
        WriteStamp(ResetStampKey, NextTicks(ResetAtUtcTicks));
        Stamp();
        StampHints();
        PlayerPrefs.Save();
        HintsChanged?.Invoke();
        ProgressReset?.Invoke();
    }

    /// <summary>Yerel ilerlemenin bulut anlik goruntusu (best dizisi totalLevels uzunlugunda, Sanitize edilmis).</summary>
    public static CloudSaveData ToSnapshot(int totalLevels)
    {
        totalLevels = Mathf.Max(1, totalLevels);
        var best = new int[totalLevels];
        for (int i = 0; i < totalLevels; i++)
            best[i] = GetBestMoves(i + 1);
        int max = Mathf.Min(MaxUnlockedLevel, totalLevels);
        var data = new CloudSaveData
        {
            version = CloudSaveData.CurrentVersion,
            savedAtUtcTicks = SavedAtUtcTicks,
            hintsSavedAtUtcTicks = HintsSavedAtUtcTicks,
            resetAtUtcTicks = ResetAtUtcTicks,
            maxUnlocked = max,
            currentLevel = Mathf.Min(WrapLevel(CurrentLevel, totalLevels), max),
            best = best,
            tutorialDone = IsTutorialDone,
            hintsLeft = HintsLeft,
        };
        data.Sanitize();
        return data;
    }

    /// <summary>
    /// Birlestirilmis anlik goruntuyu yerel kayda yazar; damgalar veriden alinir (simdi degil).
    /// Hazirlanan degerler (uc damga dahil) mevcutla ayniysa hicbir sey yazmaz, false doner.
    /// HintsChanged yalnizca ipucu degistiyse, SnapshotApplied yalnizca damga disi bir alan degistiyse tetiklenir;
    /// ProgressChanged tetiklenmez (yukleme kararini servis verir). data null ise false.
    /// </summary>
    public static bool ApplySnapshot(CloudSaveData data, int totalLevels)
    {
        if (data == null) return false;
        totalLevels = Mathf.Max(1, totalLevels);

        var d = data.Clone();
        d.Sanitize();
        int max = Mathf.Clamp(d.maxUnlocked, 1, totalLevels);
        int current = Mathf.Min(WrapLevel(d.currentLevel, totalLevels), max);
        var prepared = new CloudSaveData
        {
            version = CloudSaveData.CurrentVersion,
            savedAtUtcTicks = d.savedAtUtcTicks,
            hintsSavedAtUtcTicks = d.hintsSavedAtUtcTicks,
            resetAtUtcTicks = d.resetAtUtcTicks,
            maxUnlocked = max,
            currentLevel = current,
            best = new int[totalLevels],
            tutorialDone = d.tutorialDone || max > 1,
            hintsLeft = d.hintsLeft,
        };
        for (int i = 0; i < totalLevels; i++)
            prepared.best[i] = i < d.best.Length ? d.best[i] : 0;

        var before = ToSnapshot(totalLevels);
        if (SameIgnoringStamps(before, prepared)
            && before.savedAtUtcTicks == prepared.savedAtUtcTicks
            && before.hintsSavedAtUtcTicks == prepared.hintsSavedAtUtcTicks
            && before.resetAtUtcTicks == prepared.resetAtUtcTicks)
            return false;

        SetLevelValues(current, max);
        for (int i = 0; i < totalLevels; i++)
        {
            int value = prepared.best[i];
            if (value > 0) PlayerPrefs.SetInt("Best" + (i + 1), value);
            else PlayerPrefs.DeleteKey("Best" + (i + 1));
        }
        if (prepared.tutorialDone) PlayerPrefs.SetInt(TutorialDoneKey, 1);
        else PlayerPrefs.DeleteKey(TutorialDoneKey);
        PlayerPrefs.SetInt(HintsKey, prepared.hintsLeft);
        WriteStamp(SaveStampKey, prepared.savedAtUtcTicks);
        WriteStamp(HintsStampKey, prepared.hintsSavedAtUtcTicks);
        WriteStamp(ResetStampKey, prepared.resetAtUtcTicks);
        PlayerPrefs.Save();

        var after = ToSnapshot(totalLevels);
        bool changed = !SameIgnoringStamps(before, after);
        bool hintsChanged = before.hintsLeft != after.hintsLeft;

        if (hintsChanged) HintsChanged?.Invoke();
        if (changed) SnapshotApplied?.Invoke();
        return changed;
    }

    // SelectLevel ve CompleteLevel buradan gecer (damga + olay). Normalize/ApplySnapshot SetLevelValues kullanir.
    private static void Write(int current, int max)
    {
        SetLevelValues(current, max);
        Stamp();
        PlayerPrefs.Save();
        ProgressChanged?.Invoke();
    }

    private static void SetLevelValues(int current, int max)
    {
        PlayerPrefs.SetInt(MaxUnlockedKey, max);
        PlayerPrefs.SetInt(GameManager.LevelKey, current);
    }

    // Monoton damga: saat geri gitse bile onceki degerden buyuk kalir.
    private static long NextTicks(long previous) =>
        System.Math.Max(System.DateTime.UtcNow.Ticks, previous + 1);

    private static void Stamp() => WriteStamp(SaveStampKey, NextTicks(SavedAtUtcTicks));

    private static void StampHints() => WriteStamp(HintsStampKey, NextTicks(HintsSavedAtUtcTicks));

    private static void WriteStamp(string key, long ticks) =>
        PlayerPrefs.SetString(key, ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static long ReadTicks(string key)
    {
        string raw = PlayerPrefs.GetString(key, "");
        return long.TryParse(raw, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out long ticks) && ticks > 0 ? ticks : 0L;
    }

    private static bool SameIgnoringStamps(CloudSaveData a, CloudSaveData b)
    {
        if (a.maxUnlocked != b.maxUnlocked || a.currentLevel != b.currentLevel
            || a.tutorialDone != b.tutorialDone || a.hintsLeft != b.hintsLeft
            || a.best.Length != b.best.Length)
            return false;
        for (int i = 0; i < a.best.Length; i++)
            if (a.best[i] != b.best[i]) return false;
        return true;
    }
}
