using System;
using NUnit.Framework;

[TestFixture]
public class WinCelebrationTimingTests
{
    private const float Epsilon = 1e-5f;

    private static void AssertFiniteInWaveRange(float value)
    {
        Assert.IsFalse(float.IsNaN(value), "Value must not be NaN.");
        Assert.IsFalse(float.IsInfinity(value), "Value must not be Infinity.");
        Assert.GreaterOrEqual(value, -Epsilon);
        Assert.LessOrEqual(value, WinCelebrationTiming.WaveSpan + Epsilon);
    }

    private static void AssertFinite(float value, string name)
    {
        Assert.IsFalse(float.IsNaN(value), name + " must not be NaN.");
        Assert.IsFalse(float.IsInfinity(value), name + " must not be Infinity.");
    }

    // --- Timeline invariants ---

    [Test]
    public void Timeline_ConstantsAreFiniteAndPositiveWhereRequired()
    {
        AssertFinite(WinCelebrationTiming.LockDotFade, nameof(WinCelebrationTiming.LockDotFade));
        AssertFinite(WinCelebrationTiming.WaveStart, nameof(WinCelebrationTiming.WaveStart));
        AssertFinite(WinCelebrationTiming.WaveSpan, nameof(WinCelebrationTiming.WaveSpan));
        AssertFinite(WinCelebrationTiming.CellPulse, nameof(WinCelebrationTiming.CellPulse));
        AssertFinite(WinCelebrationTiming.ConfettiAt, nameof(WinCelebrationTiming.ConfettiAt));
        AssertFinite(WinCelebrationTiming.PanelFadeStart, nameof(WinCelebrationTiming.PanelFadeStart));
        AssertFinite(WinCelebrationTiming.PanelFadeDuration, nameof(WinCelebrationTiming.PanelFadeDuration));
        AssertFinite(WinCelebrationTiming.TotalDuration, nameof(WinCelebrationTiming.TotalDuration));

        Assert.Greater(WinCelebrationTiming.LockDotFade, 0f);
        Assert.GreaterOrEqual(WinCelebrationTiming.WaveStart, 0f);
        Assert.Greater(WinCelebrationTiming.WaveSpan, 0f);
        Assert.Greater(WinCelebrationTiming.PanelFadeDuration, 0f);
    }

    [Test]
    public void Timeline_TotalDuration_EqualsPanelFadeStartPlusDuration_AndWithinTargetRange()
    {
        float expectedTotal = WinCelebrationTiming.PanelFadeStart + WinCelebrationTiming.PanelFadeDuration;

        Assert.AreEqual(expectedTotal, WinCelebrationTiming.TotalDuration, Epsilon);
        Assert.GreaterOrEqual(WinCelebrationTiming.TotalDuration, 0.85f);
        Assert.LessOrEqual(WinCelebrationTiming.TotalDuration, 0.95f);
    }

    [Test]
    public void Timeline_StageOrdering_WaveConfettiAndPanelFitWithinTotalDuration()
    {
        float waveEnd = WinCelebrationTiming.WaveStart
            + WinCelebrationTiming.WaveSpan
            + WinCelebrationTiming.CellPulse;

        Assert.GreaterOrEqual(WinCelebrationTiming.WaveStart, 0f);
        Assert.LessOrEqual(waveEnd, WinCelebrationTiming.TotalDuration + Epsilon);
        Assert.GreaterOrEqual(WinCelebrationTiming.ConfettiAt, WinCelebrationTiming.WaveStart);
        Assert.LessOrEqual(WinCelebrationTiming.ConfettiAt, WinCelebrationTiming.PanelFadeStart);
    }

    // --- CellDelay: typical grids (corners, formula, diagonal ordering) ---

    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 5)]
    [TestCase(6, 6)]
    [TestCase(4, 5)]
    public void CellDelay_TopLeftCell_ReturnsZero(int rows, int cols)
    {
        float delay = WinCelebrationTiming.CellDelay(rows - 1, 0, rows, cols);

        AssertFiniteInWaveRange(delay);
        Assert.AreEqual(0f, delay, Epsilon);
    }

    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 5)]
    [TestCase(6, 6)]
    [TestCase(4, 5)]
    public void CellDelay_BottomRightCell_EqualsWaveSpan(int rows, int cols)
    {
        float delay = WinCelebrationTiming.CellDelay(0, cols - 1, rows, cols);

        AssertFiniteInWaveRange(delay);
        Assert.AreEqual(WinCelebrationTiming.WaveSpan, delay, Epsilon);
    }

    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 5)]
    [TestCase(6, 6)]
    [TestCase(4, 5)]
    public void CellDelay_AllCells_MatchDiagonalFormula(int rows, int cols)
    {
        int maxD = (rows - 1) + (cols - 1);

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                int d = col + (rows - 1 - row);
                float expected = WinCelebrationTiming.WaveSpan * d / maxD;
                float actual = WinCelebrationTiming.CellDelay(row, col, rows, cols);

                AssertFiniteInWaveRange(actual);
                Assert.AreEqual(expected, actual, Epsilon);
            }
        }
    }

    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 5)]
    [TestCase(6, 6)]
    [TestCase(4, 5)]
    public void CellDelay_SameDiagonalEqual_AndStrictlyIncreasesWithDiagonalIndex(int rows, int cols)
    {
        int maxD = (rows - 1) + (cols - 1);
        float[] delayByDiagonal = new float[maxD + 1];
        bool[] seen = new bool[maxD + 1];

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                int d = col + (rows - 1 - row);
                float delay = WinCelebrationTiming.CellDelay(row, col, rows, cols);

                AssertFiniteInWaveRange(delay);

                if (!seen[d])
                {
                    delayByDiagonal[d] = delay;
                    seen[d] = true;
                }
                else
                {
                    Assert.AreEqual(delayByDiagonal[d], delay, Epsilon);
                }
            }
        }

        for (int d = 0; d <= maxD; d++)
        {
            Assert.IsTrue(seen[d]);
            if (d > 0)
            {
                Assert.Greater(delayByDiagonal[d], delayByDiagonal[d - 1]);
            }
        }
    }

    // --- CellDelay: degenerate grids (1x1, 1xN, Nx1) ---

    [Test]
    public void CellDelay_SingleCellGrid_ReturnsZeroAndIsFinite()
    {
        float delay = WinCelebrationTiming.CellDelay(0, 0, 1, 1);

        AssertFiniteInWaveRange(delay);
        Assert.AreEqual(0f, delay, Epsilon);
    }

    [TestCase(2)]
    [TestCase(4)]
    [TestCase(6)]
    public void CellDelay_SingleRowGrid_SpansZeroToWaveSpanWithoutNaNOrInfinity(int cols)
    {
        int maxD = cols - 1;
        float prev = -1f;

        for (int col = 0; col < cols; col++)
        {
            float delay = WinCelebrationTiming.CellDelay(0, col, 1, cols);
            float expected = WinCelebrationTiming.WaveSpan * col / maxD;

            AssertFiniteInWaveRange(delay);
            Assert.AreEqual(expected, delay, Epsilon);

            if (col > 0)
            {
                Assert.Greater(delay, prev);
            }

            prev = delay;
        }

        Assert.AreEqual(0f, WinCelebrationTiming.CellDelay(0, 0, 1, cols), Epsilon);
        Assert.AreEqual(WinCelebrationTiming.WaveSpan, WinCelebrationTiming.CellDelay(0, cols - 1, 1, cols), Epsilon);
    }

    [TestCase(2)]
    [TestCase(4)]
    [TestCase(6)]
    public void CellDelay_SingleColumnGrid_SpansZeroToWaveSpanFromTopToBottom(int rows)
    {
        int maxD = rows - 1;
        float prev = -1f;

        for (int row = rows - 1; row >= 0; row--)
        {
            int d = rows - 1 - row;
            float delay = WinCelebrationTiming.CellDelay(row, 0, rows, 1);
            float expected = WinCelebrationTiming.WaveSpan * d / maxD;

            AssertFiniteInWaveRange(delay);
            Assert.AreEqual(expected, delay, Epsilon);

            if (row < rows - 1)
            {
                Assert.Greater(delay, prev);
            }

            prev = delay;
        }

        Assert.AreEqual(0f, WinCelebrationTiming.CellDelay(rows - 1, 0, rows, 1), Epsilon);
        Assert.AreEqual(WinCelebrationTiming.WaveSpan, WinCelebrationTiming.CellDelay(0, 0, rows, 1), Epsilon);
    }

    // --- CellDelay: invalid inputs & clamping ---

    [TestCase(0, 0, 0, 0)]
    [TestCase(0, 0, -3, -2)]
    [TestCase(2, 3, 0, 4)]
    [TestCase(2, 3, -5, 4)]
    [TestCase(2, 3, 4, 0)]
    [TestCase(2, 3, 4, -5)]
    public void CellDelay_InvalidDimensions_TreatedAsOneAndAlwaysFiniteInRange(int row, int col, int rows, int cols)
    {
        int effectiveRows = Math.Max(1, rows);
        int effectiveCols = Math.Max(1, cols);
        int clampedRow = Math.Max(0, Math.Min(effectiveRows - 1, row));
        int clampedCol = Math.Max(0, Math.Min(effectiveCols - 1, col));

        float actual = WinCelebrationTiming.CellDelay(row, col, rows, cols);
        float expected = WinCelebrationTiming.CellDelay(clampedRow, clampedCol, effectiveRows, effectiveCols);

        AssertFiniteInWaveRange(actual);
        Assert.AreEqual(expected, actual, Epsilon);
    }

    [TestCase(-1, 0, 4, 5, 0, 0)]
    [TestCase(-10, 2, 4, 5, 0, 2)]
    [TestCase(4, 2, 4, 5, 3, 2)]
    [TestCase(99, 2, 4, 5, 3, 2)]
    [TestCase(2, -1, 4, 5, 2, 0)]
    [TestCase(2, -10, 4, 5, 2, 0)]
    [TestCase(2, 5, 4, 5, 2, 4)]
    [TestCase(2, 99, 4, 5, 2, 4)]
    [TestCase(-5, -5, 4, 5, 0, 0)]
    [TestCase(10, 10, 4, 5, 3, 4)]
    [TestCase(10, -5, 4, 5, 3, 0)]
    [TestCase(-5, 10, 4, 5, 0, 4)]
    public void CellDelay_OutOfRangeIndices_ClampedToGridBounds(
        int row,
        int col,
        int rows,
        int cols,
        int clampedRow,
        int clampedCol)
    {
        float actual = WinCelebrationTiming.CellDelay(row, col, rows, cols);
        float expected = WinCelebrationTiming.CellDelay(clampedRow, clampedCol, rows, cols);

        AssertFiniteInWaveRange(actual);
        Assert.AreEqual(expected, actual, Epsilon);
    }
}
