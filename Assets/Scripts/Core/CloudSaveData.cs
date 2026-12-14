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
    public int maxUnlocked = 1;       // en yuksek acik level (>= 1)
    public int currentLevel = 1;      // secili / devam edilecek level (>= 1)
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
        if (maxUnlocked < 1) maxUnlocked = 1;
        if (currentLevel < 1) currentLevel = 1;
        if (hintsLeft < 0) hintsLeft = 0;
        if (best == null) best = new int[0];
        for (int i = 0; i < best.Length; i++)
            if (best[i] < 0) best[i] = 0;
    }

    public string ToJson() => JsonUtility.ToJson(this);

    /// <summary>null/bos/bozuk JSON -> null; istisna firlatmaz. Basariliysa Sanitize edilmis doner.</summary>
    public static CloudSaveData FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var data = JsonUtility.FromJson<CloudSaveData>(json);
            if (data == null) return null;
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
    /// Ilerleme (maxUnlocked, best, tutorialDone) birlesim/en iyi kurali ile;
    /// hintsLeft ve currentLevel daha yeni kayittan (esitse local) alinir.
    /// </summary>
    public static CloudSaveData Merge(CloudSaveData local, CloudSaveData remote)
    {
        if (local == null && remote == null) return null;
        if (local == null) { var r = remote.Clone(); r.Sanitize(); return r; }
        if (remote == null) { var l = local.Clone(); l.Sanitize(); return l; }

        var a = local.Clone(); a.Sanitize();
        var b = remote.Clone(); b.Sanitize();

        var result = new CloudSaveData
        {
            version = CurrentVersion,
            maxUnlocked = Math.Max(a.maxUnlocked, b.maxUnlocked),
            tutorialDone = a.tutorialDone || b.tutorialDone,
            savedAtUtcTicks = Math.Max(a.savedAtUtcTicks, b.savedAtUtcTicks),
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

        var newer = b.savedAtUtcTicks > a.savedAtUtcTicks ? b : a; // esitse local kazanir
        result.hintsLeft = newer.hintsLeft;
        result.currentLevel = newer.currentLevel;

        result.Sanitize();
        return result;
    }
}
