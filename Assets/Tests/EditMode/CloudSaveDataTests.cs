using NUnit.Framework;

[TestFixture]
public class CloudSaveDataTests
{
    private static CloudSaveData CreateSave(
        int version = CloudSaveData.CurrentVersion,
        long savedAtUtcTicks = 1000L,
        long hintsSavedAtUtcTicks = 1000L,
        long resetAtUtcTicks = 0L,
        int maxUnlocked = 1,
        int currentLevel = 1,
        int[] best = null,
        bool tutorialDone = false,
        int hintsLeft = 0)
    {
        return new CloudSaveData
        {
            version = version,
            savedAtUtcTicks = savedAtUtcTicks,
            hintsSavedAtUtcTicks = hintsSavedAtUtcTicks,
            resetAtUtcTicks = resetAtUtcTicks,
            maxUnlocked = maxUnlocked,
            currentLevel = currentLevel,
            best = best ?? new int[0],
            tutorialDone = tutorialDone,
            hintsLeft = hintsLeft
        };
    }

    private static void AssertSavesEqual(CloudSaveData expected, CloudSaveData actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(expected.version, actual.version);
        Assert.AreEqual(expected.savedAtUtcTicks, actual.savedAtUtcTicks);
        Assert.AreEqual(expected.hintsSavedAtUtcTicks, actual.hintsSavedAtUtcTicks);
        Assert.AreEqual(expected.resetAtUtcTicks, actual.resetAtUtcTicks);
        Assert.AreEqual(expected.maxUnlocked, actual.maxUnlocked);
        Assert.AreEqual(expected.currentLevel, actual.currentLevel);
        CollectionAssert.AreEqual(expected.best, actual.best);
        Assert.AreEqual(expected.tutorialDone, actual.tutorialDone);
        Assert.AreEqual(expected.hintsLeft, actual.hintsLeft);
    }

    // --- Merge: null handling ---

    [Test]
    public void Merge_BothNull_ReturnsNull()
    {
        CloudSaveData result = CloudSaveData.Merge(null, null);

        Assert.IsNull(result);
    }

    [Test]
    public void Merge_LocalNull_ReturnsDeepCopyOfRemote()
    {
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5100L,
            resetAtUtcTicks: 1000L,
            maxUnlocked: 8,
            currentLevel: 5,
            best: new[] { 12, 0, 9 },
            tutorialDone: true,
            hintsLeft: 3);

        CloudSaveData result = CloudSaveData.Merge(null, remote);

        Assert.IsNotNull(result);
        Assert.AreNotSame(remote, result);
        Assert.AreNotSame(remote.best, result.best);
        AssertSavesEqual(remote, result);

        result.best[0] = 999;
        Assert.AreEqual(12, remote.best[0]);
    }

    [Test]
    public void Merge_RemoteNull_ReturnsDeepCopyOfLocal()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 4200L,
            hintsSavedAtUtcTicks: 4300L,
            resetAtUtcTicks: 900L,
            maxUnlocked: 6,
            currentLevel: 3,
            best: new[] { 7, 14 },
            tutorialDone: true,
            hintsLeft: 2);

        CloudSaveData result = CloudSaveData.Merge(local, null);

        Assert.IsNotNull(result);
        Assert.AreNotSame(local, result);
        Assert.AreNotSame(local.best, result.best);
        AssertSavesEqual(local, result);

        result.best[0] = 888;
        Assert.AreEqual(7, local.best[0]);
    }

    [Test]
    public void Merge_LocalNull_PreservesRemoteNewerVersion()
    {
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5100L,
            resetAtUtcTicks: 200L,
            maxUnlocked: 5,
            currentLevel: 3,
            best: new[] { 10, 14 },
            tutorialDone: true,
            hintsLeft: 4);

        CloudSaveData result = CloudSaveData.Merge(null, remote);

        Assert.IsNotNull(result);
        Assert.AreNotSame(remote, result);
        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, result.version);
        Assert.IsTrue(result.IsFromNewerApp);
        AssertSavesEqual(remote, result);
    }

    [Test]
    public void Merge_RemoteNull_PreservesLocalNewerVersion()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 6000L,
            hintsSavedAtUtcTicks: 6100L,
            resetAtUtcTicks: 300L,
            maxUnlocked: 7,
            currentLevel: 4,
            best: new[] { 8, 11 },
            tutorialDone: true,
            hintsLeft: 2);

        CloudSaveData result = CloudSaveData.Merge(local, null);

        Assert.IsNotNull(result);
        Assert.AreNotSame(local, result);
        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, result.version);
        Assert.IsTrue(result.IsFromNewerApp);
        AssertSavesEqual(local, result);
    }

    [Test]
    public void Merge_OneNull_SanitizesCopyWithoutMutatingInput()
    {
        CloudSaveData dirty = new CloudSaveData
        {
            version = 0,
            savedAtUtcTicks = -300L,
            hintsSavedAtUtcTicks = -200L,
            resetAtUtcTicks = -100L,
            maxUnlocked = 0,
            currentLevel = -4,
            best = new[] { -3, 11 },
            tutorialDone = false,
            hintsLeft = -2
        };

        CloudSaveData result = CloudSaveData.Merge(dirty, null);

        Assert.IsNotNull(result);
        Assert.AreNotSame(dirty, result);
        Assert.AreNotSame(dirty.best, result.best);
        Assert.AreEqual(1, result.version);
        Assert.AreEqual(0L, result.savedAtUtcTicks);
        Assert.AreEqual(0L, result.hintsSavedAtUtcTicks);
        Assert.AreEqual(0L, result.resetAtUtcTicks);
        Assert.AreEqual(1, result.maxUnlocked);
        Assert.AreEqual(1, result.currentLevel);
        Assert.AreEqual(0, result.hintsLeft);
        CollectionAssert.AreEqual(new[] { 0, 11 }, result.best);

        // Original input remains untouched
        Assert.AreEqual(0, dirty.version);
        Assert.AreEqual(-300L, dirty.savedAtUtcTicks);
        Assert.AreEqual(-200L, dirty.hintsSavedAtUtcTicks);
        Assert.AreEqual(-100L, dirty.resetAtUtcTicks);
        Assert.AreEqual(0, dirty.maxUnlocked);
        Assert.AreEqual(-4, dirty.currentLevel);
        Assert.AreEqual(-2, dirty.hintsLeft);
        CollectionAssert.AreEqual(new[] { -3, 11 }, dirty.best);
    }

    // --- Merge: purity & immutability ---

    [Test]
    public void Merge_DoesNotMutateInputs_AndReturnsIndependentResult()
    {
        CloudSaveData local = new CloudSaveData
        {
            version = 0,
            savedAtUtcTicks = 100L,
            hintsSavedAtUtcTicks = 150L,
            resetAtUtcTicks = 0L,
            maxUnlocked = 0,
            currentLevel = -2,
            best = new[] { -5, 10, 0 },
            tutorialDone = false,
            hintsLeft = -3
        };
        CloudSaveData remote = new CloudSaveData
        {
            version = CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks = 200L,
            hintsSavedAtUtcTicks = 250L,
            resetAtUtcTicks = 0L,
            maxUnlocked = 6,
            currentLevel = 4,
            best = new[] { 8, -1, 12, 7 },
            tutorialDone = true,
            hintsLeft = 2
        };

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.IsNotNull(merged);
        Assert.AreNotSame(local, merged);
        Assert.AreNotSame(remote, merged);
        Assert.AreNotSame(local.best, merged.best);
        Assert.AreNotSame(remote.best, merged.best);

        Assert.AreEqual(0, local.version);
        Assert.AreEqual(100L, local.savedAtUtcTicks);
        Assert.AreEqual(150L, local.hintsSavedAtUtcTicks);
        Assert.AreEqual(0L, local.resetAtUtcTicks);
        Assert.AreEqual(0, local.maxUnlocked);
        Assert.AreEqual(-2, local.currentLevel);
        CollectionAssert.AreEqual(new[] { -5, 10, 0 }, local.best);
        Assert.IsFalse(local.tutorialDone);
        Assert.AreEqual(-3, local.hintsLeft);

        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, remote.version);
        Assert.AreEqual(200L, remote.savedAtUtcTicks);
        Assert.AreEqual(250L, remote.hintsSavedAtUtcTicks);
        Assert.AreEqual(0L, remote.resetAtUtcTicks);
        Assert.AreEqual(6, remote.maxUnlocked);
        Assert.AreEqual(4, remote.currentLevel);
        CollectionAssert.AreEqual(new[] { 8, -1, 12, 7 }, remote.best);
        Assert.IsTrue(remote.tutorialDone);
        Assert.AreEqual(2, remote.hintsLeft);

        merged.best[0] = 999;
        Assert.AreEqual(-5, local.best[0]);
        Assert.AreEqual(8, remote.best[0]);
    }

    // --- Merge: reset epoch ---

    [Test]
    public void Merge_ResetEpoch_LocalNewerReset_IgnoresRemoteAndAppliesVersionRule()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 2100L,
            hintsSavedAtUtcTicks: 2200L,
            resetAtUtcTicks: 2000L,
            maxUnlocked: 1,
            currentLevel: 1,
            best: new int[0],
            tutorialDone: false,
            hintsLeft: 1);
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 9000L,
            hintsSavedAtUtcTicks: 9500L,
            resetAtUtcTicks: 1000L,
            maxUnlocked: 25,
            currentLevel: 20,
            best: new[] { 5, 6, 7 },
            tutorialDone: true,
            hintsLeft: 12);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.IsNotNull(merged);
        Assert.AreNotSame(local, merged);
        Assert.AreNotSame(local.best, merged.best);
        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, merged.version);
        Assert.IsTrue(merged.IsFromNewerApp);
        Assert.AreEqual(2000L, merged.resetAtUtcTicks);
        Assert.AreEqual(2100L, merged.savedAtUtcTicks);
        Assert.AreEqual(2200L, merged.hintsSavedAtUtcTicks);
        Assert.AreEqual(1, merged.maxUnlocked);
        Assert.AreEqual(1, merged.currentLevel);
        CollectionAssert.AreEqual(new int[0], merged.best);
        Assert.IsFalse(merged.tutorialDone);
        Assert.AreEqual(1, merged.hintsLeft);

        // Input remains untouched
        Assert.AreEqual(CloudSaveData.CurrentVersion, local.version);
    }

    [Test]
    public void Merge_ResetEpoch_RemoteNewerReset_IgnoresLocalAndAppliesVersionRule()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 9000L,
            hintsSavedAtUtcTicks: 9500L,
            resetAtUtcTicks: 0L,
            maxUnlocked: 30,
            currentLevel: 18,
            best: new[] { 4, 9 },
            tutorialDone: true,
            hintsLeft: 15);
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 5100L,
            hintsSavedAtUtcTicks: 5200L,
            resetAtUtcTicks: 5000L,
            maxUnlocked: 2,
            currentLevel: 2,
            best: new[] { 11 },
            tutorialDone: true,
            hintsLeft: 3);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.IsNotNull(merged);
        Assert.AreNotSame(remote, merged);
        Assert.AreNotSame(remote.best, merged.best);
        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, merged.version);
        Assert.IsTrue(merged.IsFromNewerApp);
        Assert.AreEqual(5000L, merged.resetAtUtcTicks);
        Assert.AreEqual(5100L, merged.savedAtUtcTicks);
        Assert.AreEqual(5200L, merged.hintsSavedAtUtcTicks);
        Assert.AreEqual(2, merged.maxUnlocked);
        Assert.AreEqual(2, merged.currentLevel);
        CollectionAssert.AreEqual(new[] { 11 }, merged.best);
        Assert.IsTrue(merged.tutorialDone);
        Assert.AreEqual(3, merged.hintsLeft);

        // Input remains untouched
        Assert.AreEqual(CloudSaveData.CurrentVersion, remote.version);
    }

    [Test]
    public void Merge_ResetEpoch_EqualNonZeroEpoch_MergesNormallyAndPreservesResetEpoch()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 3100L,
            hintsSavedAtUtcTicks: 3500L,
            resetAtUtcTicks: 3000L,
            maxUnlocked: 5,
            currentLevel: 4,
            best: new[] { 12, 0 },
            tutorialDone: true,
            hintsLeft: 2);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 3400L,
            hintsSavedAtUtcTicks: 3200L,
            resetAtUtcTicks: 3000L,
            maxUnlocked: 8,
            currentLevel: 6,
            best: new[] { 9, 15, 7 },
            tutorialDone: true,
            hintsLeft: 7);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(3000L, merged.resetAtUtcTicks);
        Assert.AreEqual(8, merged.maxUnlocked);
        Assert.AreEqual(6, merged.currentLevel);
        Assert.AreEqual(3400L, merged.savedAtUtcTicks);
        Assert.AreEqual(2, merged.hintsLeft);
        Assert.AreEqual(3500L, merged.hintsSavedAtUtcTicks);
        CollectionAssert.AreEqual(new[] { 9, 15, 7 }, merged.best);
        Assert.IsTrue(merged.tutorialDone);
    }

    // --- Merge: maxUnlocked ---

    [TestCase(1, 5, 5)]
    [TestCase(9, 3, 9)]
    [TestCase(4, 4, 4)]
    public void Merge_MaxUnlocked_TakesMaximum(int localUnlocked, int remoteUnlocked, int expected)
    {
        CloudSaveData local = CreateSave(maxUnlocked: localUnlocked);
        CloudSaveData remote = CreateSave(maxUnlocked: remoteUnlocked);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(expected, merged.maxUnlocked);
    }

    // --- Merge: best array ---

    [Test]
    public void Merge_Best_LocalLongerThanRemote_UsesMaxLength()
    {
        CloudSaveData local = CreateSave(best: new[] { 10, 20, 30, 40 });
        CloudSaveData remote = CreateSave(best: new[] { 15, 12 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 10, 12, 30, 40 }, merged.best);
    }

    [Test]
    public void Merge_Best_RemoteLongerThanLocal_UsesMaxLength()
    {
        CloudSaveData local = CreateSave(best: new[] { 8 });
        CloudSaveData remote = CreateSave(best: new[] { 12, 0, 17, 6 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 8, 0, 17, 6 }, merged.best);
    }

    [Test]
    public void Merge_Best_ZeroAndPositive_TakesPositive()
    {
        CloudSaveData local = CreateSave(best: new[] { 0, 14 });
        CloudSaveData remote = CreateSave(best: new[] { 9, 0 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 9, 14 }, merged.best);
    }

    [Test]
    public void Merge_Best_TwoPositives_TakesSmaller()
    {
        CloudSaveData local = CreateSave(best: new[] { 18, 5, 11 });
        CloudSaveData remote = CreateSave(best: new[] { 9, 22, 11 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 9, 5, 11 }, merged.best);
    }

    [Test]
    public void Merge_Best_BothZero_ReturnsZero()
    {
        CloudSaveData local = CreateSave(best: new[] { 0, 0 });
        CloudSaveData remote = CreateSave(best: new[] { 0, 0 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 0, 0 }, merged.best);
    }

    [Test]
    public void Merge_Best_NegativeValues_SanitizedToZeroBeforeMerge()
    {
        CloudSaveData local = CreateSave(best: new[] { -10, -3, 12, -1 });
        CloudSaveData remote = CreateSave(best: new[] { 7, -8, -4, 0 });

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        CollectionAssert.AreEqual(new[] { 7, 0, 12, 0 }, merged.best);
    }

    // --- Merge: tutorialDone ---

    [TestCase(false, false, false)]
    [TestCase(false, true, true)]
    [TestCase(true, false, true)]
    [TestCase(true, true, true)]
    public void Merge_TutorialDone_LogicalOr(bool localDone, bool remoteDone, bool expected)
    {
        CloudSaveData local = CreateSave(maxUnlocked: 1, tutorialDone: localDone);
        CloudSaveData remote = CreateSave(maxUnlocked: 1, tutorialDone: remoteDone);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(expected, merged.tutorialDone);
    }

    [Test]
    public void Merge_TutorialDone_MaxUnlockedGreaterThanOne_ForcesTrueEvenWhenBothFalse()
    {
        CloudSaveData local = CreateSave(maxUnlocked: 1, tutorialDone: false);
        CloudSaveData remote = CreateSave(maxUnlocked: 2, tutorialDone: false);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(2, merged.maxUnlocked);
        Assert.IsTrue(merged.tutorialDone);
    }

    // --- Merge: hintsLeft (hintsSavedAtUtcTicks) & currentLevel (savedAtUtcTicks) ---

    [Test]
    public void Merge_RemoteNewer_TakesRemoteHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 1000L,
            hintsSavedAtUtcTicks: 1000L,
            maxUnlocked: 10,
            currentLevel: 3,
            hintsLeft: 1);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 2000L,
            hintsSavedAtUtcTicks: 2500L,
            maxUnlocked: 10,
            currentLevel: 7,
            hintsLeft: 5);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(7, merged.currentLevel);
        Assert.AreEqual(2000L, merged.savedAtUtcTicks);
        Assert.AreEqual(5, merged.hintsLeft);
        Assert.AreEqual(2500L, merged.hintsSavedAtUtcTicks);
    }

    [Test]
    public void Merge_LocalNewer_TakesLocalHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 3000L,
            hintsSavedAtUtcTicks: 3500L,
            maxUnlocked: 10,
            currentLevel: 9,
            hintsLeft: 4);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 1500L,
            hintsSavedAtUtcTicks: 1200L,
            maxUnlocked: 10,
            currentLevel: 2,
            hintsLeft: 8);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(9, merged.currentLevel);
        Assert.AreEqual(3000L, merged.savedAtUtcTicks);
        Assert.AreEqual(4, merged.hintsLeft);
        Assert.AreEqual(3500L, merged.hintsSavedAtUtcTicks);
    }

    [Test]
    public void Merge_EqualTimestamp_LocalWinsForHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5000L,
            maxUnlocked: 10,
            currentLevel: 4,
            hintsLeft: 2);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5000L,
            maxUnlocked: 10,
            currentLevel: 10,
            hintsLeft: 9);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(4, merged.currentLevel);
        Assert.AreEqual(5000L, merged.savedAtUtcTicks);
        Assert.AreEqual(2, merged.hintsLeft);
        Assert.AreEqual(5000L, merged.hintsSavedAtUtcTicks);
    }

    [Test]
    public void Merge_IndependentTimestamps_HintsFromLocalAndCurrentLevelFromRemote()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 1000L,
            hintsSavedAtUtcTicks: 5000L,
            maxUnlocked: 10,
            currentLevel: 3,
            hintsLeft: 2);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 4000L,
            hintsSavedAtUtcTicks: 2000L,
            maxUnlocked: 10,
            currentLevel: 8,
            hintsLeft: 9);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(8, merged.currentLevel);
        Assert.AreEqual(4000L, merged.savedAtUtcTicks);
        Assert.AreEqual(2, merged.hintsLeft);
        Assert.AreEqual(5000L, merged.hintsSavedAtUtcTicks);
    }

    [Test]
    public void Merge_IndependentTimestamps_HintsFromRemoteAndCurrentLevelFromLocal()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 6000L,
            hintsSavedAtUtcTicks: 1000L,
            maxUnlocked: 10,
            currentLevel: 7,
            hintsLeft: 1);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 2000L,
            hintsSavedAtUtcTicks: 8000L,
            maxUnlocked: 10,
            currentLevel: 2,
            hintsLeft: 6);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(7, merged.currentLevel);
        Assert.AreEqual(6000L, merged.savedAtUtcTicks);
        Assert.AreEqual(6, merged.hintsLeft);
        Assert.AreEqual(8000L, merged.hintsSavedAtUtcTicks);
    }

    [Test]
    public void Merge_EqualTimestamps_IsNotCommutative_LocalAlwaysWins()
    {
        CloudSaveData first = CreateSave(
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5000L,
            resetAtUtcTicks: 0L,
            maxUnlocked: 10,
            currentLevel: 3,
            hintsLeft: 2,
            tutorialDone: true);
        CloudSaveData second = CreateSave(
            savedAtUtcTicks: 5000L,
            hintsSavedAtUtcTicks: 5000L,
            resetAtUtcTicks: 0L,
            maxUnlocked: 10,
            currentLevel: 8,
            hintsLeft: 9,
            tutorialDone: true);

        CloudSaveData firstThenSecond = CloudSaveData.Merge(first, second);
        CloudSaveData secondThenFirst = CloudSaveData.Merge(second, first);

        Assert.AreEqual(3, firstThenSecond.currentLevel);
        Assert.AreEqual(8, secondThenFirst.currentLevel);
        Assert.AreNotEqual(firstThenSecond.currentLevel, secondThenFirst.currentLevel);

        Assert.AreEqual(2, firstThenSecond.hintsLeft);
        Assert.AreEqual(9, secondThenFirst.hintsLeft);
        Assert.AreNotEqual(firstThenSecond.hintsLeft, secondThenFirst.hintsLeft);
    }

    [Test]
    public void Merge_CurrentLevelExceedingMaxUnlocked_ClampedToOwnMaxUnlockedBeforeSelection()
    {
        CloudSaveData local = CreateSave(
            savedAtUtcTicks: 2000L,
            maxUnlocked: 3,
            currentLevel: 9);
        CloudSaveData remote = CreateSave(
            savedAtUtcTicks: 1000L,
            maxUnlocked: 7,
            currentLevel: 2);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(7, merged.maxUnlocked);
        Assert.AreEqual(3, merged.currentLevel);
    }

    [TestCase(100L, 500L, 500L)]
    [TestCase(900L, 200L, 900L)]
    [TestCase(638500000000000000L, 638500000000000000L, 638500000000000000L)]
    public void Merge_SavedAtUtcTicks_TakesMaximum(long localTicks, long remoteTicks, long expected)
    {
        CloudSaveData local = CreateSave(savedAtUtcTicks: localTicks);
        CloudSaveData remote = CreateSave(savedAtUtcTicks: remoteTicks);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(expected, merged.savedAtUtcTicks);
    }

    [TestCase(100L, 500L, 500L)]
    [TestCase(900L, 200L, 900L)]
    [TestCase(638500000000000000L, 638500000000000000L, 638500000000000000L)]
    public void Merge_HintsSavedAtUtcTicks_TakesMaximum(long localTicks, long remoteTicks, long expected)
    {
        CloudSaveData local = CreateSave(hintsSavedAtUtcTicks: localTicks);
        CloudSaveData remote = CreateSave(hintsSavedAtUtcTicks: remoteTicks);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(expected, merged.hintsSavedAtUtcTicks);
    }

    // --- Version & IsFromNewerApp ---

    [Test]
    public void IsFromNewerApp_WhenVersionExceedsCurrent_ReturnsTrue()
    {
        CloudSaveData data = CreateSave(version: CloudSaveData.CurrentVersion + 1);

        Assert.IsTrue(data.IsFromNewerApp);
    }

    [TestCase(CloudSaveData.CurrentVersion)]
    [TestCase(0)]
    [TestCase(-1)]
    public void IsFromNewerApp_WhenVersionNotGreaterThanCurrent_ReturnsFalse(int version)
    {
        CloudSaveData data = CreateSave(version: version);

        Assert.IsFalse(data.IsFromNewerApp);
    }

    [Test]
    public void Merge_RemoteFromNewerApp_PreservesMaxVersionAndMergesKnownFields()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 1000L,
            hintsSavedAtUtcTicks: 1000L,
            maxUnlocked: 4,
            currentLevel: 3,
            best: new[] { 15, 20 },
            tutorialDone: false,
            hintsLeft: 1);
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 2500L,
            hintsSavedAtUtcTicks: 2600L,
            maxUnlocked: 9,
            currentLevel: 8,
            best: new[] { 10, 0, 14 },
            tutorialDone: true,
            hintsLeft: 6);

        Assert.IsTrue(remote.IsFromNewerApp);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, merged.version);
        Assert.IsTrue(merged.IsFromNewerApp);
        Assert.AreEqual(2500L, merged.savedAtUtcTicks);
        Assert.AreEqual(2600L, merged.hintsSavedAtUtcTicks);
        Assert.AreEqual(9, merged.maxUnlocked);
        Assert.AreEqual(8, merged.currentLevel);
        CollectionAssert.AreEqual(new[] { 10, 20, 14 }, merged.best);
        Assert.IsTrue(merged.tutorialDone);
        Assert.AreEqual(6, merged.hintsLeft);
    }

    [Test]
    public void Merge_LocalFromNewerApp_PreservesMaxVersion()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 2000L,
            hintsSavedAtUtcTicks: 2000L,
            maxUnlocked: 5,
            currentLevel: 4,
            hintsLeft: 3);
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 1000L,
            hintsSavedAtUtcTicks: 1000L,
            maxUnlocked: 3,
            currentLevel: 2,
            hintsLeft: 1);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, merged.version);
        Assert.IsTrue(merged.IsFromNewerApp);
    }

    // --- Merge: empty save vs populated save ---

    [Test]
    public void Merge_EmptyLocalWithPopulatedRemote_ReturnsPopulatedValues()
    {
        CloudSaveData empty = new CloudSaveData();
        CloudSaveData populated = CreateSave(
            savedAtUtcTicks: 638500000000000000L,
            hintsSavedAtUtcTicks: 638500000000000100L,
            resetAtUtcTicks: 0L,
            maxUnlocked: 12,
            currentLevel: 7,
            best: new[] { 11, 8, 16 },
            tutorialDone: true,
            hintsLeft: 4);

        CloudSaveData merged = CloudSaveData.Merge(empty, populated);

        Assert.AreNotSame(populated, merged);
        Assert.AreNotSame(populated.best, merged.best);
        AssertSavesEqual(populated, merged);
    }

    [Test]
    public void Merge_PopulatedLocalWithEmptyRemote_ReturnsPopulatedValues()
    {
        CloudSaveData populated = CreateSave(
            savedAtUtcTicks: 638500000000000000L,
            hintsSavedAtUtcTicks: 638500000000000100L,
            resetAtUtcTicks: 0L,
            maxUnlocked: 15,
            currentLevel: 10,
            best: new[] { 9, 13, 0, 21 },
            tutorialDone: true,
            hintsLeft: 3);
        CloudSaveData empty = new CloudSaveData();

        CloudSaveData merged = CloudSaveData.Merge(populated, empty);

        Assert.AreNotSame(populated, merged);
        Assert.AreNotSame(populated.best, merged.best);
        AssertSavesEqual(populated, merged);
    }

    // --- Sanitize ---

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-50)]
    public void Sanitize_VersionZeroOrNegative_ClampsToOne(int invalidVersion)
    {
        CloudSaveData data = CreateSave(version: invalidVersion);

        data.Sanitize();

        Assert.AreEqual(1, data.version);
    }

    [Test]
    public void Sanitize_NewerVersion_PreservesVersion()
    {
        CloudSaveData data = CreateSave(version: CloudSaveData.CurrentVersion + 1);

        data.Sanitize();

        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, data.version);
        Assert.IsTrue(data.IsFromNewerApp);
    }

    [Test]
    public void Sanitize_NegativeTimestamps_ClampsAllToZero()
    {
        CloudSaveData data = CreateSave(
            savedAtUtcTicks: -1L,
            hintsSavedAtUtcTicks: -50L,
            resetAtUtcTicks: -999L);

        data.Sanitize();

        Assert.AreEqual(0L, data.savedAtUtcTicks);
        Assert.AreEqual(0L, data.hintsSavedAtUtcTicks);
        Assert.AreEqual(0L, data.resetAtUtcTicks);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-25)]
    public void Sanitize_MaxUnlockedLessThanOne_ClampsToOne(int invalidMaxUnlocked)
    {
        CloudSaveData data = CreateSave(maxUnlocked: invalidMaxUnlocked);

        data.Sanitize();

        Assert.AreEqual(1, data.maxUnlocked);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(-10)]
    public void Sanitize_CurrentLevelLessThanOne_ClampsToOne(int invalidCurrentLevel)
    {
        CloudSaveData data = CreateSave(currentLevel: invalidCurrentLevel);

        data.Sanitize();

        Assert.AreEqual(1, data.currentLevel);
    }

    [TestCase(5, 9, 5)]
    [TestCase(1, 3, 1)]
    [TestCase(0, 4, 1)]
    public void Sanitize_CurrentLevelGreaterThanMaxUnlocked_ClampsToMaxUnlocked(
        int maxUnlocked,
        int currentLevel,
        int expectedCurrentLevel)
    {
        CloudSaveData data = CreateSave(maxUnlocked: maxUnlocked, currentLevel: currentLevel);

        data.Sanitize();

        Assert.AreEqual(expectedCurrentLevel, data.currentLevel);
        Assert.LessOrEqual(data.currentLevel, data.maxUnlocked);
    }

    [Test]
    public void Sanitize_MaxUnlockedGreaterThanOne_SetsTutorialDoneTrue()
    {
        CloudSaveData data = CreateSave(maxUnlocked: 2, currentLevel: 1, tutorialDone: false);

        data.Sanitize();

        Assert.IsTrue(data.tutorialDone);
    }

    [Test]
    public void Sanitize_MaxUnlockedOne_PreservesTutorialDoneFalse()
    {
        CloudSaveData data = CreateSave(maxUnlocked: 1, currentLevel: 1, tutorialDone: false);

        data.Sanitize();

        Assert.IsFalse(data.tutorialDone);
    }

    [TestCase(-1)]
    [TestCase(-100)]
    public void Sanitize_HintsLeftNegative_ClampsToZero(int invalidHintsLeft)
    {
        CloudSaveData data = CreateSave(hintsLeft: invalidHintsLeft);

        data.Sanitize();

        Assert.AreEqual(0, data.hintsLeft);
    }

    [Test]
    public void Sanitize_NullBest_ReplacesWithEmptyArray()
    {
        CloudSaveData data = CreateSave();
        data.best = null;

        data.Sanitize();

        Assert.IsNotNull(data.best);
        Assert.AreEqual(0, data.best.Length);
    }

    [Test]
    public void Sanitize_NegativeBestEntries_ClampsToZeroAndPreservesOthers()
    {
        CloudSaveData data = CreateSave(best: new[] { -5, 0, 12, -1, 7 });

        data.Sanitize();

        CollectionAssert.AreEqual(new[] { 0, 0, 12, 0, 7 }, data.best);
    }

    [Test]
    public void Sanitize_ValidData_LeavesValuesUnchanged()
    {
        CloudSaveData data = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 123456789L,
            hintsSavedAtUtcTicks: 123456999L,
            resetAtUtcTicks: 123400000L,
            maxUnlocked: 10,
            currentLevel: 6,
            best: new[] { 8, 0, 14 },
            tutorialDone: true,
            hintsLeft: 3);

        data.Sanitize();

        Assert.AreEqual(CloudSaveData.CurrentVersion, data.version);
        Assert.AreEqual(123456789L, data.savedAtUtcTicks);
        Assert.AreEqual(123456999L, data.hintsSavedAtUtcTicks);
        Assert.AreEqual(123400000L, data.resetAtUtcTicks);
        Assert.AreEqual(10, data.maxUnlocked);
        Assert.AreEqual(6, data.currentLevel);
        CollectionAssert.AreEqual(new[] { 8, 0, 14 }, data.best);
        Assert.IsTrue(data.tutorialDone);
        Assert.AreEqual(3, data.hintsLeft);
    }

    // --- Serialization: ToJson/FromJson & ToBytes/FromBytes ---

    [Test]
    public void ToJson_FromJson_RoundTrip_PreservesAllFields()
    {
        CloudSaveData original = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 638500123456789012L,
            hintsSavedAtUtcTicks: 638500123456789500L,
            resetAtUtcTicks: 638500000000000000L,
            maxUnlocked: 14,
            currentLevel: 9,
            best: new[] { 12, 0, 21, 7 },
            tutorialDone: true,
            hintsLeft: 5);

        string json = original.ToJson();
        CloudSaveData restored = CloudSaveData.FromJson(json);

        Assert.IsFalse(string.IsNullOrEmpty(json));
        Assert.AreNotSame(original, restored);
        AssertSavesEqual(original, restored);
    }

    [Test]
    public void ToJson_FromJson_NewerVersionRoundTrip_PreservesVersionAndIsFromNewerApp()
    {
        CloudSaveData original = CreateSave(
            version: 2,
            savedAtUtcTicks: 638500111111111111L,
            hintsSavedAtUtcTicks: 638500222222222222L,
            resetAtUtcTicks: 638500000000000000L,
            maxUnlocked: 6,
            currentLevel: 4,
            best: new[] { 10, 12 },
            tutorialDone: true,
            hintsLeft: 3);

        string json = original.ToJson();
        CloudSaveData restored = CloudSaveData.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(2, restored.version);
        Assert.IsTrue(restored.IsFromNewerApp);
        AssertSavesEqual(original, restored);
    }

    [Test]
    public void FromJson_RawNewerVersionJson_PreservesVersionAndIsFromNewerApp()
    {
        const string json =
            "{\"version\":2,\"savedAtUtcTicks\":1234,\"hintsSavedAtUtcTicks\":5678,\"resetAtUtcTicks\":910," +
            "\"maxUnlocked\":4,\"currentLevel\":2,\"best\":[9,11],\"tutorialDone\":true,\"hintsLeft\":5}";

        CloudSaveData restored = CloudSaveData.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(2, restored.version);
        Assert.IsTrue(restored.IsFromNewerApp);
        Assert.AreEqual(1234L, restored.savedAtUtcTicks);
        Assert.AreEqual(5678L, restored.hintsSavedAtUtcTicks);
        Assert.AreEqual(910L, restored.resetAtUtcTicks);
        Assert.AreEqual(4, restored.maxUnlocked);
        Assert.AreEqual(2, restored.currentLevel);
        CollectionAssert.AreEqual(new[] { 9, 11 }, restored.best);
        Assert.IsTrue(restored.tutorialDone);
        Assert.AreEqual(5, restored.hintsLeft);
    }

    [Test]
    public void FromJson_ValidJsonWithOutOfRangeValues_ReturnsSanitizedData()
    {
        const string json =
            "{\"version\":1,\"savedAtUtcTicks\":-5,\"hintsSavedAtUtcTicks\":-10,\"resetAtUtcTicks\":-20," +
            "\"maxUnlocked\":3,\"currentLevel\":9,\"best\":[4,-7,0],\"tutorialDone\":false,\"hintsLeft\":-3}";

        CloudSaveData restored = CloudSaveData.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(1, restored.version);
        Assert.AreEqual(0L, restored.savedAtUtcTicks);
        Assert.AreEqual(0L, restored.hintsSavedAtUtcTicks);
        Assert.AreEqual(0L, restored.resetAtUtcTicks);
        Assert.AreEqual(3, restored.maxUnlocked);
        Assert.AreEqual(3, restored.currentLevel);
        CollectionAssert.AreEqual(new[] { 4, 0, 0 }, restored.best);
        Assert.IsTrue(restored.tutorialDone);
        Assert.AreEqual(0, restored.hintsLeft);
    }

    [Test]
    public void ToBytes_FromBytes_RoundTrip_PreservesAllFields()
    {
        CloudSaveData original = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 638500987654321098L,
            hintsSavedAtUtcTicks: 638500987654321999L,
            resetAtUtcTicks: 638500100000000000L,
            maxUnlocked: 20,
            currentLevel: 11,
            best: new[] { 5, 18, 0, 9, 14 },
            tutorialDone: true,
            hintsLeft: 2);

        byte[] bytes = original.ToBytes();
        CloudSaveData restored = CloudSaveData.FromBytes(bytes);

        Assert.IsNotNull(bytes);
        Assert.Greater(bytes.Length, 0);
        Assert.AreNotSame(original, restored);
        AssertSavesEqual(original, restored);
    }

    [Test]
    public void FromJson_Null_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson(null));
        Assert.IsNull(result);
    }

    [Test]
    public void FromJson_EmptyString_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson(""));
        Assert.IsNull(result);
    }

    [TestCase("   ")]
    [TestCase("\t\r\n")]
    public void FromJson_Whitespace_ReturnsNullWithoutThrowing(string whitespace)
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson(whitespace));
        Assert.IsNull(result);
    }

    [Test]
    public void FromJson_MalformedJson_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson("{bozuk"));
        Assert.IsNull(result);
    }

    [TestCase("{}")]
    [TestCase("{\"foo\":1}")]
    [TestCase("null")]
    [TestCase("{\"savedAtUtcTicks\":100,\"maxUnlocked\":5,\"currentLevel\":3,\"hintsLeft\":2}")]
    [TestCase("{\"version\":0,\"maxUnlocked\":5,\"currentLevel\":3}")]
    [TestCase("{\"version\":-2,\"maxUnlocked\":5,\"currentLevel\":3}")]
    public void FromJson_InvalidOrMissingVersionPayloads_ReturnsNullWithoutThrowing(string json)
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson(json));
        Assert.IsNull(result);
    }

    [Test]
    public void FromBytes_Null_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromBytes(null));
        Assert.IsNull(result);
    }

    [Test]
    public void FromBytes_EmptyArray_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromBytes(new byte[0]));
        Assert.IsNull(result);
    }

    [Test]
    public void FromBytes_RandomBytes_ReturnsNullWithoutThrowing()
    {
        byte[] randomBytes = new byte[] { 0xFF, 0xFE, 0x99, 0xC3, 0x28 };
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromBytes(randomBytes));
        Assert.IsNull(result);
    }

    // --- Clone ---

    [Test]
    public void Clone_ReturnsDeepCopy_WithIndependentBestArray()
    {
        CloudSaveData original = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 987654321L,
            hintsSavedAtUtcTicks: 987654999L,
            resetAtUtcTicks: 123456000L,
            maxUnlocked: 11,
            currentLevel: 6,
            best: new[] { 10, 20, 30 },
            tutorialDone: true,
            hintsLeft: 4);

        CloudSaveData clone = original.Clone();

        Assert.IsNotNull(clone);
        Assert.AreNotSame(original, clone);
        Assert.AreNotSame(original.best, clone.best);
        AssertSavesEqual(original, clone);

        // Mutating clone does not affect original
        clone.version = 99;
        clone.savedAtUtcTicks = 1L;
        clone.hintsSavedAtUtcTicks = 2L;
        clone.resetAtUtcTicks = 3L;
        clone.maxUnlocked = 99;
        clone.currentLevel = 99;
        clone.best[0] = 999;
        clone.tutorialDone = false;
        clone.hintsLeft = 99;

        Assert.AreEqual(CloudSaveData.CurrentVersion, original.version);
        Assert.AreEqual(987654321L, original.savedAtUtcTicks);
        Assert.AreEqual(987654999L, original.hintsSavedAtUtcTicks);
        Assert.AreEqual(123456000L, original.resetAtUtcTicks);
        Assert.AreEqual(11, original.maxUnlocked);
        Assert.AreEqual(6, original.currentLevel);
        CollectionAssert.AreEqual(new[] { 10, 20, 30 }, original.best);
        Assert.IsTrue(original.tutorialDone);
        Assert.AreEqual(4, original.hintsLeft);

        // Mutating original.best does not affect clone.best
        original.best[1] = 555;
        Assert.AreEqual(20, clone.best[1]);
    }

    [Test]
    public void Clone_NullBest_ReturnsEmptyBestArray()
    {
        CloudSaveData original = CreateSave();
        original.best = null;

        CloudSaveData clone = original.Clone();

        Assert.IsNotNull(clone);
        Assert.AreNotSame(original, clone);
        Assert.IsNotNull(clone.best);
        Assert.AreEqual(0, clone.best.Length);
        Assert.IsNull(original.best);
    }
}
