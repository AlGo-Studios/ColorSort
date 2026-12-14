using NUnit.Framework;

[TestFixture]
public class CloudSaveDataTests
{
    private static CloudSaveData CreateSave(
        int version = CloudSaveData.CurrentVersion,
        long savedAtUtcTicks = 1000L,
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
    public void Merge_OneNull_SanitizesCopyWithoutMutatingInput()
    {
        CloudSaveData dirty = new CloudSaveData
        {
            version = 0,
            savedAtUtcTicks = 300L,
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
        Assert.AreEqual(1, result.maxUnlocked);
        Assert.AreEqual(1, result.currentLevel);
        Assert.AreEqual(0, result.hintsLeft);
        CollectionAssert.AreEqual(new[] { 0, 11 }, result.best);

        // Original input remains untouched
        Assert.AreEqual(0, dirty.version);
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
        Assert.AreEqual(0, local.maxUnlocked);
        Assert.AreEqual(-2, local.currentLevel);
        CollectionAssert.AreEqual(new[] { -5, 10, 0 }, local.best);
        Assert.IsFalse(local.tutorialDone);
        Assert.AreEqual(-3, local.hintsLeft);

        Assert.AreEqual(CloudSaveData.CurrentVersion + 1, remote.version);
        Assert.AreEqual(200L, remote.savedAtUtcTicks);
        Assert.AreEqual(6, remote.maxUnlocked);
        Assert.AreEqual(4, remote.currentLevel);
        CollectionAssert.AreEqual(new[] { 8, -1, 12, 7 }, remote.best);
        Assert.IsTrue(remote.tutorialDone);
        Assert.AreEqual(2, remote.hintsLeft);

        merged.best[0] = 999;
        Assert.AreEqual(-5, local.best[0]);
        Assert.AreEqual(8, remote.best[0]);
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
        CloudSaveData local = CreateSave(tutorialDone: localDone);
        CloudSaveData remote = CreateSave(tutorialDone: remoteDone);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(expected, merged.tutorialDone);
    }

    // --- Merge: hintsLeft, currentLevel, savedAtUtcTicks ---

    [Test]
    public void Merge_RemoteNewer_TakesRemoteHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(savedAtUtcTicks: 1000L, currentLevel: 3, hintsLeft: 1);
        CloudSaveData remote = CreateSave(savedAtUtcTicks: 2000L, currentLevel: 7, hintsLeft: 5);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(7, merged.currentLevel);
        Assert.AreEqual(5, merged.hintsLeft);
        Assert.AreEqual(2000L, merged.savedAtUtcTicks);
    }

    [Test]
    public void Merge_LocalNewer_TakesLocalHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(savedAtUtcTicks: 3000L, currentLevel: 9, hintsLeft: 4);
        CloudSaveData remote = CreateSave(savedAtUtcTicks: 1500L, currentLevel: 2, hintsLeft: 8);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(9, merged.currentLevel);
        Assert.AreEqual(4, merged.hintsLeft);
        Assert.AreEqual(3000L, merged.savedAtUtcTicks);
    }

    [Test]
    public void Merge_EqualTimestamp_LocalWinsForHintsLeftAndCurrentLevel()
    {
        CloudSaveData local = CreateSave(savedAtUtcTicks: 5000L, currentLevel: 4, hintsLeft: 2);
        CloudSaveData remote = CreateSave(savedAtUtcTicks: 5000L, currentLevel: 10, hintsLeft: 9);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(4, merged.currentLevel);
        Assert.AreEqual(2, merged.hintsLeft);
        Assert.AreEqual(5000L, merged.savedAtUtcTicks);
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
    public void Merge_RemoteFromNewerApp_SetsCurrentVersionAndMergesKnownFields()
    {
        CloudSaveData local = CreateSave(
            version: CloudSaveData.CurrentVersion,
            savedAtUtcTicks: 1000L,
            maxUnlocked: 4,
            currentLevel: 3,
            best: new[] { 15, 20 },
            tutorialDone: false,
            hintsLeft: 1);
        CloudSaveData remote = CreateSave(
            version: CloudSaveData.CurrentVersion + 1,
            savedAtUtcTicks: 2500L,
            maxUnlocked: 9,
            currentLevel: 8,
            best: new[] { 10, 0, 14 },
            tutorialDone: true,
            hintsLeft: 6);

        Assert.IsTrue(remote.IsFromNewerApp);

        CloudSaveData merged = CloudSaveData.Merge(local, remote);

        Assert.AreEqual(CloudSaveData.CurrentVersion, merged.version);
        Assert.IsFalse(merged.IsFromNewerApp);
        Assert.AreEqual(2500L, merged.savedAtUtcTicks);
        Assert.AreEqual(9, merged.maxUnlocked);
        Assert.AreEqual(8, merged.currentLevel);
        CollectionAssert.AreEqual(new[] { 10, 20, 14 }, merged.best);
        Assert.IsTrue(merged.tutorialDone);
        Assert.AreEqual(6, merged.hintsLeft);
    }

    // --- Merge: empty save vs populated save ---

    [Test]
    public void Merge_EmptyLocalWithPopulatedRemote_ReturnsPopulatedValues()
    {
        CloudSaveData empty = new CloudSaveData();
        CloudSaveData populated = CreateSave(
            savedAtUtcTicks: 638500000000000000L,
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
            maxUnlocked: 10,
            currentLevel: 6,
            best: new[] { 8, 0, 14 },
            tutorialDone: true,
            hintsLeft: 3);

        data.Sanitize();

        Assert.AreEqual(CloudSaveData.CurrentVersion, data.version);
        Assert.AreEqual(123456789L, data.savedAtUtcTicks);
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
    public void FromJson_ValidJsonWithOutOfRangeValues_ReturnsSanitizedData()
    {
        const string json = "{\"version\":0,\"savedAtUtcTicks\":555,\"maxUnlocked\":0,\"currentLevel\":-2,\"best\":[4,-7,0],\"tutorialDone\":true,\"hintsLeft\":-3}";

        CloudSaveData restored = CloudSaveData.FromJson(json);

        Assert.IsNotNull(restored);
        Assert.AreEqual(1, restored.version);
        Assert.AreEqual(555L, restored.savedAtUtcTicks);
        Assert.AreEqual(1, restored.maxUnlocked);
        Assert.AreEqual(1, restored.currentLevel);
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

    [Test]
    public void FromJson_MalformedJson_ReturnsNullWithoutThrowing()
    {
        CloudSaveData result = new CloudSaveData();

        Assert.DoesNotThrow(() => result = CloudSaveData.FromJson("{bozuk"));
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
        byte[] randomBytes = { 0xFF, 0xFE, 0x00, 0x01, 0x7B, 0x99, 0x42, 0x13 };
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
        clone.maxUnlocked = 99;
        clone.currentLevel = 99;
        clone.best[0] = 999;
        clone.tutorialDone = false;
        clone.hintsLeft = 99;

        Assert.AreEqual(CloudSaveData.CurrentVersion, original.version);
        Assert.AreEqual(987654321L, original.savedAtUtcTicks);
        Assert.AreEqual(11, original.maxUnlocked);
        Assert.AreEqual(6, original.currentLevel);
        CollectionAssert.AreEqual(new[] { 10, 20, 30 }, original.best);
        Assert.IsTrue(original.tutorialDone);
        Assert.AreEqual(4, original.hintsLeft);

        // Mutating original.best does not affect clone.best
        original.best[1] = 555;
        Assert.AreEqual(20, clone.best[1]);
    }
}
