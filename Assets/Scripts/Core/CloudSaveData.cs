using System;
using System.Text;
using UnityEngine;

/// <summary>
/// Bulut kaydi icin ilerleme anlik goruntusu. Saf veri + saf birlestirme;
/// Assembly-CSharp tiplerine (LevelProgress, GameManager, LevelList) referans vermez.
/// </summary>
[Serializable]
public sealed class CloudSaveData
{
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
    public long savedAtUtcTicks;      // son yerel degisikligin zamani (DateTime.UtcNow.Ticks)
    public long hintsSavedAtUtcTicks; // ipucu hakkinin son degistigi an
    public long resetAtUtcTicks;      // son "ilerlemeyi sifirla" ani (reset epoch); 0 = hic sifirlanmadi
    public int maxUnlocked = 1;       // en yuksek acik level (>= 1)
    public int currentLevel = 1;      // secili / devam edilecek level (1..maxUnlocked)
    public int[] best = new int[0];   // best[i] = level (i+1) icin en iyi hamle; 0 = tamamlanmadi
    public bool tutorialDone;
    public int hintsLeft;             // >= 0

    public bool IsFromNewerApp => version > CurrentVersion;

    /// <summary>Derin kopya (best dizisi kopyalanir).</summary>
    public CloudSaveData Clone()
    {
        var c = (CloudSaveData)MemberwiseClone();
        c.best = best != null ? (int[])best.Clone() : new int[0];
        return c;
    }

    /// <summary>Gecersiz alanlari guvenli degerlere ceker.</summary>
    public void Sanitize()
    {
        if (version < 1) version = 1;
        if (savedAtUtcTicks < 0) savedAtUtcTicks = 0;
        if (hintsSavedAtUtcTicks < 0) hintsSavedAtUtcTicks = 0;
        if (resetAtUtcTicks < 0) resetAtUtcTicks = 0;
        if (maxUnlocked < 1) maxUnlocked = 1;
        if (currentLevel < 1) currentLevel = 1;
        if (currentLevel > maxUnlocked) currentLevel = maxUnlocked;
        if (maxUnlocked > 1) tutorialDone = true;
        if (hintsLeft < 0) hintsLeft = 0;
        if (best == null) best = new int[0];
        for (int i = 0; i < best.Length; i++)
            if (best[i] < 0) best[i] = 0;
    }

    public string ToJson() => JsonUtility.ToJson(this);

    /// <summary>
    /// null/bos/bozuk/alakasiz JSON ('{}', '{"foo":1}', 'null') -> null; istisna firlatmaz.
    /// version=0 ile baslayan nesneye yazilir; version gelmezse kayit reddedilir. Basariliysa Sanitize edilmis doner.
    /// </summary>
    public static CloudSaveData FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var data = new CloudSaveData { version = 0 };
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.version < 1) return null;
            data.Sanitize();
            return data;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public byte[] ToBytes() => Encoding.UTF8.GetBytes(ToJson());

    /// <summary>null/bos/bozuk -> null; istisna firlatmaz.</summary>
    public static CloudSaveData FromBytes(byte[] data)
    {
        if (data == null || data.Length == 0) return null;
        try
        {
            return FromJson(Encoding.UTF8.GetString(data));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Saf, yan etkisiz birlestirme; girdileri degistirmez, her zaman yeni nesne doner.
    /// Once reset epoch (eski sifirlamadan kalan kayit yok sayilir); sonra ilerleme birlesim/en iyi kurali ile,
    /// hintsLeft hintsSavedAtUtcTicks'e, currentLevel savedAtUtcTicks'e gore daha yeni kayittan (esitse local).
    /// </summary>
    public static CloudSaveData Merge(CloudSaveData local, CloudSaveData remote)
    {
        // 1. null durumlari (kendi version'i korunur)
        if (local == null && remote == null) return null;
        if (local == null) { var r = remote.Clone(); r.Sanitize(); return r; }
        if (remote == null) { var l = local.Clone(); l.Sanitize(); return l; }

        var a = local.Clone(); a.Sanitize();
        var b = remote.Clone(); b.Sanitize();

        // 8. version = max(CurrentVersion, a, b): IsFromNewerApp bilgisi korunur
        int mergedVersion = Math.Max(CurrentVersion, Math.Max(a.version, b.version));

        // 2. reset epoch: daha eski sifirlamaya ait kayit tamamen yok sayilir
        if (a.resetAtUtcTicks != b.resetAtUtcTicks)
        {
            var winner = a.resetAtUtcTicks > b.resetAtUtcTicks ? a : b;
            winner.version = mergedVersion;
            winner.Sanitize();
            return winner; // zaten kopya; girdiler degismez
        }

        var result = new CloudSaveData
        {
            version = mergedVersion,
            // 3.
            maxUnlocked = Math.Max(a.maxUnlocked, b.maxUnlocked),
            tutorialDone = a.tutorialDone || b.tutorialDone,
            // 6.
            resetAtUtcTicks = a.resetAtUtcTicks,
        };

        int len = Math.Max(a.best.Length, b.best.Length);
        var merged = new int[len];
        for (int i = 0; i < len; i++)
        {
            int x = i < a.best.Length ? a.best[i] : 0;
            int y = i < b.best.Length ? b.best[i] : 0;
            if (x > 0 && y > 0) merged[i] = Math.Min(x, y);
            else merged[i] = x > 0 ? x : y; // ikisi de 0 ise 0
        }
        result.best = merged;

        // 4. ipucu: kendi damgasina gore (esitse local)
        result.hintsLeft = b.hintsSavedAtUtcTicks > a.hintsSavedAtUtcTicks ? b.hintsLeft : a.hintsLeft;
        result.hintsSavedAtUtcTicks = Math.Max(a.hintsSavedAtUtcTicks, b.hintsSavedAtUtcTicks);

        // 5. currentLevel: genel damgaya gore (esitse local)
        result.currentLevel = b.savedAtUtcTicks > a.savedAtUtcTicks ? b.currentLevel : a.currentLevel;
        result.savedAtUtcTicks = Math.Max(a.savedAtUtcTicks, b.savedAtUtcTicks);

        // 9.
        result.Sanitize();
        return result;
    }
}
