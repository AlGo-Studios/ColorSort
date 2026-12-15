using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// BoardSymmetry ve HintSolver için editör self-testi. PlayerPrefs ve asset yazmaz; yalnızca Console'a log basar.
/// </summary>
public static class HintSelfTest
{
    private const int ShuffleSeed = 4242;

    private static int _pass, _fail;

    [MenuItem("Tools/ColorSort/Run Hint Self-Test")]
    public static bool Run()
    {
        _pass = 0;
        _fail = 0;

        try
        {
            Test3x3AllSymmetries();
            Test4x4TwoCorners();
            Test5x5TwoCorners();
            Test5x5ExtraLock();
            TestRectangular();
            TestTwoMisplaced();
            Test8x8FullRun();
            TestSolvedBoard();
        }
        catch (Exception e)
        {
            Fail("istisna", e.ToString());
        }

        string summary = $"[HintSelfTest] Özet: {_pass} PASS, {_fail} FAIL";
        if (_fail == 0) Debug.Log(summary); else Debug.LogError(summary);
        return _fail == 0;
    }

    // ---------- Testler ----------

    private static void Test3x3AllSymmetries()
    {
        var correct = LoadCorrect(1, out _);
        if (correct == null) return;
        Check("1 3x3 identity çözülmüş", BoardSymmetry.IsSolvedAny(Copy(correct), correct, NoLocks), "");
        foreach (BoardSym s in Enum.GetValues(typeof(BoardSym)))
        {
            var board = Apply(s, correct);
            Check($"1 3x3 {s} çözülmüş sayılır", BoardSymmetry.IsSolvedAny(board, correct, NoLocks), "");
        }
        Check("1 3x3 kilitsiz 8 yönelim", BoardSymmetry.ValidOrientations(correct, NoLocks).Count == 8,
            $"bulunan {BoardSymmetry.ValidOrientations(correct, NoLocks).Count}");
    }

    private static void Test4x4TwoCorners()
    {
        var correct = LoadCorrect(6, out Level level6);
        if (correct == null) return;
        var locks = new HashSet<Vector2Int> { new Vector2Int(3, 0), new Vector2Int(0, 3) };
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        // Diskteki asset de aynı iki köşeyi taşımalı.
        bool assetLocks = level6.LockedCells != null && level6.LockedCells.Count == 2
            && level6.LockedCells.Contains(new Vector2Int(3, 0)) && level6.LockedCells.Contains(new Vector2Int(0, 3));
        Check("2b 4x4 Level_006 LockedCells = {(3,0), (0,3)}", assetLocks,
            "bulunan " + (level6.LockedCells == null ? "null" : string.Join(",", level6.LockedCells)));

        var valid = BoardSymmetry.ValidOrientations(correct, isLocked);
        Check("2b 4x4 geçerli yönelimler {Identity, AntiTranspose}",
            valid.Count == 2 && valid[0] == BoardSym.Identity && valid[1] == BoardSym.AntiTranspose,
            "bulunan " + string.Join(",", valid));
        Check("2b 4x4 identity çözülmüş", BoardSymmetry.IsSolvedAny(Copy(correct), correct, isLocked), "");
        Check("2b 4x4 AntiTranspose çözülmüş",
            BoardSymmetry.IsSolvedAny(Apply(BoardSym.AntiTranspose, correct), correct, isLocked), "");
        Check("2b 4x4 Transpose çözülmemiş",
            !BoardSymmetry.IsSolvedAny(ApplyKeepingLocks(BoardSym.Transpose, correct, isLocked), correct, isLocked), "");
        Check("2b 4x4 Rot180 çözülmemiş",
            !BoardSymmetry.IsSolvedAny(ApplyKeepingLocks(BoardSym.Rot180, correct, isLocked), correct, isLocked), "");
    }

    private static void Test5x5TwoCorners()
    {
        var correct = LoadCorrect(21, out _);
        if (correct == null) return;
        var locks = new HashSet<Vector2Int> { new Vector2Int(4, 0), new Vector2Int(0, 4) };
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        var valid = BoardSymmetry.ValidOrientations(correct, isLocked);
        Check("2 5x5 geçerli yönelimler {Identity, AntiTranspose}",
            valid.Count == 2 && valid[0] == BoardSym.Identity && valid[1] == BoardSym.AntiTranspose,
            "bulunan " + string.Join(",", valid));
        Check("2 5x5 identity çözülmüş", BoardSymmetry.IsSolvedAny(Copy(correct), correct, isLocked), "");
        Check("2 5x5 AntiTranspose çözülmüş",
            BoardSymmetry.IsSolvedAny(Apply(BoardSym.AntiTranspose, correct), correct, isLocked), "");
        // Oyunda level kilitleri hiç hareket etmez: kilitli hücreler kendi rengini korur (ApplyKeepingLocks).
        Check("2 5x5 Transpose çözülmemiş",
            !BoardSymmetry.IsSolvedAny(ApplyKeepingLocks(BoardSym.Transpose, correct, isLocked), correct, isLocked), "");
        Check("2 5x5 Rot180 çözülmemiş",
            !BoardSymmetry.IsSolvedAny(ApplyKeepingLocks(BoardSym.Rot180, correct, isLocked), correct, isLocked), "");
    }

    private static void Test5x5ExtraLock()
    {
        var correct = LoadCorrect(21, out _);
        if (correct == null) return;
        // (0,0) anti-köşegen dışında: AntiTranspose onu (4,4)'e eşler.
        var locks = new HashSet<Vector2Int> { new Vector2Int(4, 0), new Vector2Int(0, 4), new Vector2Int(0, 0) };
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        var valid = BoardSymmetry.ValidOrientations(correct, isLocked);
        Check("3 5x5 ek kilitle AntiTranspose düşer", !valid.Contains(BoardSym.AntiTranspose) && valid[0] == BoardSym.Identity,
            "bulunan " + string.Join(",", valid));
        Check("3 5x5 ek kilitle anti-transpoze tahta çözülmemiş",
            !BoardSymmetry.IsSolvedAny(ApplyKeepingLocks(BoardSym.AntiTranspose, correct, isLocked), correct, isLocked), "");
    }

    private static void TestRectangular()
    {
        const int rows = 3, cols = 4;
        var correct = new Color[rows, cols];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                correct[r, c] = new Color(r / 2f, c / 3f, (r * cols + c) / 11f, 1f);

        Check("4 3x4 Rot90 kapalı", !BoardSymmetry.IsAllowed(BoardSym.Rot90, rows, cols), "");
        Check("4 3x4 Rot270 kapalı", !BoardSymmetry.IsAllowed(BoardSym.Rot270, rows, cols), "");
        Check("4 3x4 Transpose kapalı", !BoardSymmetry.IsAllowed(BoardSym.Transpose, rows, cols), "");
        Check("4 3x4 AntiTranspose kapalı", !BoardSymmetry.IsAllowed(BoardSym.AntiTranspose, rows, cols), "");
        Check("4 3x4 Rot180/FlipH/FlipV açık",
            BoardSymmetry.IsAllowed(BoardSym.Rot180, rows, cols) && BoardSymmetry.IsAllowed(BoardSym.FlipH, rows, cols)
            && BoardSymmetry.IsAllowed(BoardSym.FlipV, rows, cols), "");

        var valid = BoardSymmetry.ValidOrientations(correct, NoLocks);
        Check("4 3x4 kilitsiz yönelimler {Identity, Rot180, FlipH, FlipV}",
            valid.Count == 4 && valid[0] == BoardSym.Identity && valid.Contains(BoardSym.Rot180)
            && valid.Contains(BoardSym.FlipH) && valid.Contains(BoardSym.FlipV),
            "bulunan " + string.Join(",", valid));
        Check("4 3x4 FlipH tahta çözülmüş", BoardSymmetry.IsSolvedAny(Apply(BoardSym.FlipH, correct), correct, NoLocks), "");
        Check("4 3x4 bozuk tahta çözülmemiş", !BoardSymmetry.IsSolvedAny(Swapped(correct, new Vector2Int(0, 0), new Vector2Int(1, 2)), correct, NoLocks), "");
    }

    private static void TestTwoMisplaced()
    {
        var correct = LoadCorrect(21, out _);
        if (correct == null) return;
        var locks = new HashSet<Vector2Int> { new Vector2Int(4, 0), new Vector2Int(0, 4) };
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        var a = new Vector2Int(1, 2);
        var b = new Vector2Int(3, 1);
        var board = Swapped(correct, a, b);
        bool ok = HintSolver.TryPick(board, correct, isLocked, out var from, out var to);
        bool pair = ok && ((from == a && to == b) || (from == b && to == a));
        Check("5 iki yanlış hücre döndürülür", pair, $"ok={ok} from={from} to={to}");
        if (ok)
        {
            Swap(board, from, to);
            Check("5 takas sonrası çözülmüş", BoardSymmetry.IsSolvedAny(board, correct, isLocked), "");
        }
    }

    private static void Test8x8FullRun()
    {
        var correct = LoadCorrect(90, out var level);
        if (correct == null) return;
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        var locks = new HashSet<Vector2Int>();
        if (level.LockedCells != null) foreach (var v in level.LockedCells) locks.Add(v);
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        // Kilitsiz hücreleri sabit seed'le karıştır (Fisher-Yates).
        var board = Copy(correct);
        var free = new List<Vector2Int>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                if (!isLocked(r, c)) free.Add(new Vector2Int(r, c));
        var rng = new System.Random(ShuffleSeed);
        for (int i = free.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            Swap(board, free[i], free[j]);
        }
        Check("6 8x8 karışık tahta çözülmemiş", !BoardSymmetry.IsSolvedAny(board, correct, isLocked), "");

        // Determinizm: aynı tahtada iki çağrı aynı sonuç.
        bool ok1 = HintSolver.TryPick(board, correct, isLocked, out var f1, out var t1);
        bool ok2 = HintSolver.TryPick(board, correct, isLocked, out var f2, out var t2);
        Check("6 8x8 determinizm", ok1 == ok2 && f1 == f2 && t1 == t2, $"{ok1}:{f1}->{t1} / {ok2}:{f2}->{t2}");

        int maxIter = rows * cols;
        int iter = 0;
        bool lockedPick = false, lockedTarget = false, notPlaced = false;
        string detail = "";
        while (!BoardSymmetry.IsSolvedAny(board, correct, isLocked) && iter < maxIter)
        {
            if (!HintSolver.TryPick(board, correct, isLocked, out var from, out var to))
            {
                detail = $"iterasyon {iter}: çözülmemiş tahtada TryPick false";
                break;
            }
            if (isLocked(from.x, from.y)) { lockedPick = true; detail += $" kilitli from {from};"; }
            if (isLocked(to.x, to.y)) { lockedTarget = true; detail += $" kilitli to {to};"; }
            if (from == to) { notPlaced = true; detail += $" from == to {from};"; }
            Swap(board, from, to);
            locks.Add(to);
            iter++;
        }
        bool solved = BoardSymmetry.IsSolvedAny(board, correct, isLocked);
        Check("6 8x8 ipucu zinciri çözer", solved, $"iterasyon {iter}/{maxIter} {detail}");
        Check("6 8x8 kilitli hücre seçilmez", !lockedPick, detail);
        Check("6 8x8 kilitli hücre hedeflenmez", !lockedTarget, detail);
        Check("6 8x8 from != to", !notPlaced, detail);
        Check("6 8x8 iterasyon sınırı", iter <= maxIter, $"{iter}");
        Debug.Log($"[HintSelfTest] 6 8x8: {free.Count} kilitsiz hücre, {iter} ipucuyla çözüldü.");
    }

    private static void TestSolvedBoard()
    {
        var correct = LoadCorrect(21, out _);
        if (correct == null) return;
        var locks = new HashSet<Vector2Int> { new Vector2Int(4, 0), new Vector2Int(0, 4) };
        Func<int, int, bool> isLocked = (r, c) => locks.Contains(new Vector2Int(r, c));

        Check("7 çözülmüş tahtada TryPick false",
            !HintSolver.TryPick(Copy(correct), correct, isLocked, out _, out _), "");
        Check("7 AntiTranspose çözülmüş tahtada TryPick false",
            !HintSolver.TryPick(Apply(BoardSym.AntiTranspose, correct), correct, isLocked, out _, out _), "");
    }

    // ---------- Yardımcılar ----------

    private static bool NoLocks(int r, int c) => false;

    private static Color[,] LoadCorrect(int levelNumber, out Level level)
    {
        string path = $"Assets/Levels/Level_{levelNumber:D3}.asset";
        level = AssetDatabase.LoadAssetAtPath<Level>(path);
        if (level == null)
        {
            Fail("asset", $"{path} yüklenemedi");
            return null;
        }
        var correct = new Color[level.Row, level.Col];
        for (int r = 0; r < level.Row; r++)
            for (int c = 0; c < level.Col; c++)
                correct[r, c] = Level.GradientColor(level, r, c);
        return correct;
    }

    /// <summary>s yönelimindeki çözüm tahtası: board[r, c] = correct[Map(s, r, c)].</summary>
    /// <summary>Simetriyi uygular ama kilitli hücreleri kendi (Identity) renginde bırakır: oyunda erişilebilen durum.</summary>
    private static Color[,] ApplyKeepingLocks(BoardSym s, Color[,] correct, Func<int, int, bool> isLocked)
    {
        var board = Apply(s, correct);
        for (int r = 0; r < board.GetLength(0); r++)
            for (int c = 0; c < board.GetLength(1); c++)
                if (isLocked(r, c)) board[r, c] = correct[r, c];
        return board;
    }

    private static Color[,] Apply(BoardSym s, Color[,] correct)
    {
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        var board = new Color[rows, cols];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                Vector2Int m = BoardSymmetry.Map(s, r, c, rows, cols);
                board[r, c] = correct[m.x, m.y];
            }
        return board;
    }

    private static Color[,] Copy(Color[,] src) => (Color[,])src.Clone();

    private static Color[,] Swapped(Color[,] src, Vector2Int a, Vector2Int b)
    {
        var board = Copy(src);
        Swap(board, a, b);
        return board;
    }

    private static void Swap(Color[,] board, Vector2Int a, Vector2Int b)
    {
        Color tmp = board[a.x, a.y];
        board[a.x, a.y] = board[b.x, b.y];
        board[b.x, b.y] = tmp;
    }

    private static void Check(string name, bool ok, string detail)
    {
        if (ok) { _pass++; Debug.Log($"[HintSelfTest] PASS {name}"); }
        else Fail(name, detail);
    }

    private static void Fail(string name, string detail)
    {
        _fail++;
        Debug.LogError($"[HintSelfTest] FAIL {name} {detail}");
    }
}
