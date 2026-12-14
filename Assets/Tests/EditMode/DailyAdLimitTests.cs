using System;
using NUnit.Framework;

[TestFixture]
public class DailyAdLimitTests
{
    // --- Construction, defaults & sanitization ---

    [Test]
    public void DefaultConstructor_SetsExpectedDefaultsAndInitialAvailability()
    {
        Assert.AreEqual(3, DailyAdLimit.DefaultMaxPerDay);

        DailyAdLimit limit = new DailyAdLimit();
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(3, limit.MaxPerDay);
        Assert.AreEqual(0, limit.DayKey);
        Assert.AreEqual(0, limit.Count);
        Assert.AreEqual(3, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));
    }

    [TestCase(0)]
    [TestCase(-5)]
    public void Constructor_InvalidMaxPerDay_ClampedToOne(int invalidMaxPerDay)
    {
        DailyAdLimit limit = new DailyAdLimit(invalidMaxPerDay);
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(1, limit.MaxPerDay);
        Assert.AreEqual(0, limit.DayKey);
        Assert.AreEqual(0, limit.Count);
        Assert.AreEqual(1, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));
    }

    [TestCase(-1)]
    [TestCase(-20261214)]
    public void Constructor_NegativeDayKey_ClampedToZero(int negativeDayKey)
    {
        DailyAdLimit limit = new DailyAdLimit(3, negativeDayKey, 0);

        Assert.AreEqual(0, limit.DayKey);
    }

    [TestCase(-1)]
    [TestCase(-2)]
    public void Constructor_NegativeCount_ClampedToZero(int negativeCount)
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261214, negativeCount);
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(0, limit.Count);
        Assert.AreEqual(3, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));
    }

    [Test]
    public void Constructor_CountExceedingMaxPerDay_ClampedToMaxPerDay()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261214, 99);
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(3, limit.MaxPerDay);
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));
    }

    [Test]
    public void Constructor_InvalidMaxPerDayAndHighCount_ClampsBothToOne()
    {
        DailyAdLimit limit = new DailyAdLimit(0, 20261214, 5);
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(1, limit.MaxPerDay);
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));
    }

    [Test]
    public void Constructor_RestoredState_ResumesRemainingForSameDay()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261214, 2);
        DateTime day = new DateTime(2026, 12, 14, 14, 30, 0);

        Assert.AreEqual(3, limit.MaxPerDay);
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(2, limit.Count);
        Assert.AreEqual(1, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));

        Assert.IsTrue(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));

        Assert.IsFalse(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
    }

    // --- ToDayKey ---

    [TestCase(2026, 12, 14, 20261214)]
    [TestCase(2026, 2, 28, 20260228)]
    [TestCase(2026, 3, 1, 20260301)]
    [TestCase(2026, 12, 31, 20261231)]
    [TestCase(2027, 1, 1, 20270101)]
    public void ToDayKey_FormatsDateAsYyyyMmDd(int year, int month, int day, int expectedKey)
    {
        DateTime date = new DateTime(year, month, day, 12, 0, 0);

        Assert.AreEqual(expectedKey, DailyAdLimit.ToDayKey(date));
    }

    [TestCase(0, 0)]
    [TestCase(9, 15)]
    [TestCase(16, 43)]
    [TestCase(23, 59)]
    public void ToDayKey_IgnoresTimeOfDay(int hour, int minute)
    {
        DateTime date = new DateTime(2026, 12, 14, hour, minute, 0);

        Assert.AreEqual(20261214, DailyAdLimit.ToDayKey(date));
    }

    [TestCase(DateTimeKind.Utc)]
    [TestCase(DateTimeKind.Local)]
    [TestCase(DateTimeKind.Unspecified)]
    public void ToDayKey_IgnoresDateTimeKind(DateTimeKind kind)
    {
        DateTime date = new DateTime(2026, 12, 14, 18, 30, 0, kind);

        Assert.AreEqual(20261214, DailyAdLimit.ToDayKey(date));
    }

    // --- Same-day recording & daily cap ---

    [Test]
    public void TryRecord_SameDayUpToDefaultLimit_AllowsThreeThenBlocksFourth()
    {
        DailyAdLimit limit = new DailyAdLimit();
        DateTime day = new DateTime(2026, 12, 14, 11, 0, 0);

        Assert.IsTrue(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(2, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));

        Assert.IsTrue(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(2, limit.Count);
        Assert.AreEqual(1, limit.RemainingToday(day));
        Assert.IsTrue(limit.CanWatch(day));

        Assert.IsTrue(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));

        Assert.IsFalse(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));
    }

    [Test]
    public void TryRecord_DifferentHoursOnSameDay_SharesSingleDailyQuota()
    {
        DailyAdLimit limit = new DailyAdLimit();
        DateTime morning = new DateTime(2026, 12, 14, 0, 0, 0);
        DateTime noon = new DateTime(2026, 12, 14, 12, 30, 0);
        DateTime lateNight = new DateTime(2026, 12, 14, 23, 59, 0);

        Assert.IsTrue(limit.TryRecord(morning));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(1, limit.Count);

        Assert.IsTrue(limit.TryRecord(noon));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(2, limit.Count);

        Assert.IsTrue(limit.TryRecord(lateNight));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);

        Assert.AreEqual(0, limit.RemainingToday(lateNight));
        Assert.IsFalse(limit.CanWatch(lateNight));
        Assert.IsFalse(limit.TryRecord(lateNight));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
    }

    [TestCase(1)]
    [TestCase(5)]
    public void TryRecord_CustomMaxPerDay_EnforcesConfiguredCap(int maxPerDay)
    {
        DailyAdLimit limit = new DailyAdLimit(maxPerDay);
        DateTime day = new DateTime(2026, 12, 14, 10, 0, 0);

        Assert.AreEqual(maxPerDay, limit.MaxPerDay);

        for (int i = 1; i <= maxPerDay; i++)
        {
            Assert.IsTrue(limit.CanWatch(day));
            Assert.AreEqual(maxPerDay - (i - 1), limit.RemainingToday(day));
            Assert.IsTrue(limit.TryRecord(day));
            Assert.AreEqual(20261214, limit.DayKey);
            Assert.AreEqual(i, limit.Count);
        }

        Assert.AreEqual(0, limit.RemainingToday(day));
        Assert.IsFalse(limit.CanWatch(day));
        Assert.IsFalse(limit.TryRecord(day));
        Assert.AreEqual(20261214, limit.DayKey);
        Assert.AreEqual(maxPerDay, limit.Count);
    }

    // --- Day rollover, midnight, month & year boundaries ---

    [Test]
    public void NextDay_ResetsRemainingAndTryRecordStartsNewDayAtCountOne()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261214, 3);
        DateTime nextDay = new DateTime(2026, 12, 15, 9, 0, 0);

        Assert.AreEqual(3, limit.RemainingToday(nextDay));
        Assert.IsTrue(limit.CanWatch(nextDay));

        Assert.IsTrue(limit.TryRecord(nextDay));
        Assert.AreEqual(20261215, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(2, limit.RemainingToday(nextDay));
        Assert.IsTrue(limit.CanWatch(nextDay));
    }

    [Test]
    public void MidnightBoundary_2359To0000_TreatedAsNewDay()
    {
        DailyAdLimit limit = new DailyAdLimit();
        DateTime beforeMidnight = new DateTime(2026, 12, 14, 23, 59, 0);
        DateTime atMidnight = new DateTime(2026, 12, 15, 0, 0, 0);

        Assert.IsTrue(limit.TryRecord(beforeMidnight));
        Assert.IsTrue(limit.TryRecord(beforeMidnight));
        Assert.IsTrue(limit.TryRecord(beforeMidnight));
        Assert.AreEqual(0, limit.RemainingToday(beforeMidnight));
        Assert.IsFalse(limit.CanWatch(beforeMidnight));

        Assert.AreEqual(3, limit.RemainingToday(atMidnight));
        Assert.IsTrue(limit.CanWatch(atMidnight));
        Assert.IsTrue(limit.TryRecord(atMidnight));
        Assert.AreEqual(20261215, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(2, limit.RemainingToday(atMidnight));
    }

    [Test]
    public void YearTransition_Dec31ToJan1_TreatedAsNewDay()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261231, 3);
        DateTime newYear = new DateTime(2027, 1, 1, 0, 0, 0);

        Assert.AreEqual(3, limit.RemainingToday(newYear));
        Assert.IsTrue(limit.CanWatch(newYear));

        Assert.IsTrue(limit.TryRecord(newYear));
        Assert.AreEqual(20270101, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(2, limit.RemainingToday(newYear));
    }

    [Test]
    public void MonthTransition_Feb28ToMar1_TreatedAsNewDay()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20260228, 3);
        DateTime marchFirst = new DateTime(2026, 3, 1, 0, 0, 0);

        Assert.AreEqual(3, limit.RemainingToday(marchFirst));
        Assert.IsTrue(limit.CanWatch(marchFirst));

        Assert.IsTrue(limit.TryRecord(marchFirst));
        Assert.AreEqual(20260301, limit.DayKey);
        Assert.AreEqual(1, limit.Count);
        Assert.AreEqual(2, limit.RemainingToday(marchFirst));
    }

    // --- Clock rollback protection ---

    [Test]
    public void ClockRollback_WhenLimitExhausted_RemainsBlockedWithoutStateChange()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261215, 3);
        DateTime earlierDay = new DateTime(2026, 12, 14, 15, 0, 0);

        Assert.AreEqual(0, limit.RemainingToday(earlierDay));
        Assert.IsFalse(limit.CanWatch(earlierDay));

        Assert.IsFalse(limit.TryRecord(earlierDay));
        Assert.AreEqual(20261215, limit.DayKey);
        Assert.AreEqual(3, limit.Count);
    }

    [Test]
    public void ClockRollback_WhenLimitNotExhausted_IncrementsCountAndPreservesFutureDayKey()
    {
        DailyAdLimit limit = new DailyAdLimit(3, 20261215, 1);
        DateTime earlierDay = new DateTime(2026, 12, 14, 15, 0, 0);

        Assert.AreEqual(2, limit.RemainingToday(earlierDay));
        Assert.IsTrue(limit.CanWatch(earlierDay));

        Assert.IsTrue(limit.TryRecord(earlierDay));
        Assert.AreEqual(2, limit.Count);
        Assert.AreEqual(20261215, limit.DayKey);
        Assert.AreEqual(1, limit.RemainingToday(earlierDay));
        Assert.IsTrue(limit.CanWatch(earlierDay));
    }

    // --- Purity of query methods ---

    [Test]
    public void RemainingTodayAndCanWatch_DoNotMutateState_OnNewSameNextAndPastDays()
    {
        DailyAdLimit fresh = new DailyAdLimit();
        DateTime dec14 = new DateTime(2026, 12, 14, 10, 0, 0);
        Assert.AreEqual(3, fresh.RemainingToday(dec14));
        Assert.IsTrue(fresh.CanWatch(dec14));
        Assert.AreEqual(0, fresh.DayKey);
        Assert.AreEqual(0, fresh.Count);

        DailyAdLimit sameDay = new DailyAdLimit(3, 20261214, 2);
        Assert.AreEqual(1, sameDay.RemainingToday(new DateTime(2026, 12, 14, 20, 0, 0)));
        Assert.IsTrue(sameDay.CanWatch(new DateTime(2026, 12, 14, 20, 0, 0)));
        Assert.AreEqual(20261214, sameDay.DayKey);
        Assert.AreEqual(2, sameDay.Count);

        DailyAdLimit nextDay = new DailyAdLimit(3, 20261214, 3);
        DateTime dec15 = new DateTime(2026, 12, 15, 8, 0, 0);
        Assert.AreEqual(3, nextDay.RemainingToday(dec15));
        Assert.IsTrue(nextDay.CanWatch(dec15));
        Assert.AreEqual(20261214, nextDay.DayKey);
        Assert.AreEqual(3, nextDay.Count);

        DailyAdLimit pastDay = new DailyAdLimit(3, 20261215, 1);
        Assert.AreEqual(2, pastDay.RemainingToday(dec14));
        Assert.IsTrue(pastDay.CanWatch(dec14));
        Assert.AreEqual(20261215, pastDay.DayKey);
        Assert.AreEqual(1, pastDay.Count);
    }
}
