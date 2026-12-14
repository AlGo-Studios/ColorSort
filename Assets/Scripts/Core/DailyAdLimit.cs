using System;

/// <summary>
/// Gunluk odullu reklam siniri. Saf C# (yalnizca System); kalicilik cagiran tarafta (PlayerPrefs).
/// Saat geri alinsa bile sayac sifirlanmaz: yalnizca "bugun > DayKey" yeni gun sayilir.
/// </summary>
public sealed class DailyAdLimit
{
    public const int DefaultMaxPerDay = 3;

    public int MaxPerDay { get; }
    /// <summary>Son kaydedilen yerel gun (yyyymmdd); 0 = hic kayit yok.</summary>
    public int DayKey { get; private set; }
    /// <summary>DayKey gunu icin izlenen reklam sayisi.</summary>
    public int Count { get; private set; }

    public DailyAdLimit(int maxPerDay = DefaultMaxPerDay, int dayKey = 0, int count = 0)
    {
        MaxPerDay = maxPerDay < 1 ? 1 : maxPerDay;
        DayKey = dayKey < 0 ? 0 : dayKey;
        if (count < 0) count = 0;
        if (count > MaxPerDay) count = MaxPerDay;
        Count = count;
    }

    /// <summary>Yalnizca Year/Month/Day kullanilir (saat ve DateTimeKind yok sayilir).</summary>
    public static int ToDayKey(DateTime localNow)
    {
        return localNow.Year * 10000 + localNow.Month * 100 + localNow.Day;
    }

    public int RemainingToday(DateTime localNow)
    {
        int today = ToDayKey(localNow);
        int effective = today > DayKey ? 0 : Count;
        int remaining = MaxPerDay - effective;
        return remaining < 0 ? 0 : remaining;
    }

    public bool CanWatch(DateTime localNow)
    {
        return RemainingToday(localNow) > 0;
    }

    public bool TryRecord(DateTime localNow)
    {
        if (!CanWatch(localNow)) return false;
        int today = ToDayKey(localNow);
        if (today > DayKey)
        {
            DayKey = today;
            Count = 1;
        }
        else
        {
            Count++;
        }
        return true;
    }
}
