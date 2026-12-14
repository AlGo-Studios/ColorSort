using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kare/dikdörtgen tahtanın 8 simetrisi (dihedral grup D4).
/// Koordinat: (row, col), row 0 = alt satır, col 0 = sol sütun. Görsel düzlemde x = col (sağa), y = row (yukarı).
/// </summary>
public enum BoardSym { Identity, Rot90, Rot180, Rot270, FlipH, FlipV, Transpose, AntiTranspose }

/// <summary>
/// Simetri yardımcıları. Bilinear Oklab gradyanında tahtanın bir simetrisi de kusursuz bir gradyandır;
/// kilitlerle çelişmeyen her yönelim kazanma koşulu olarak kabul edilir.
/// </summary>
public static class BoardSymmetry
{
    private static readonly BoardSym[] All =
        { BoardSym.Identity, BoardSym.Rot90, BoardSym.Rot180, BoardSym.Rot270,
          BoardSym.FlipH, BoardSym.FlipV, BoardSym.Transpose, BoardSym.AntiTranspose };

    /// <summary>
    /// Simetri s altında tahtadaki (row, col) hücresinde bulunması gereken doğru rengin correct[,] içindeki konumu
    /// (dönüş: x = row, y = col). Yani s yönelimindeki çözüm: board[r, c] == correct[Map(s, r, c)].
    /// R = rows, C = cols:
    /// <list type="bullet">
    /// <item>Identity: (r, c)</item>
    /// <item>Rot90: (C-1-c, r). Çözüm görüntüsü saat yönünün tersine 90° döndürülmüş (yalnızca kare).</item>
    /// <item>Rot180: (R-1-r, C-1-c). 180° döndürme.</item>
    /// <item>Rot270: (c, R-1-r). Saat yönünde 90° döndürme (yalnızca kare).</item>
    /// <item>FlipH: (r, C-1-c). Sol-sağ ayna (dikey eksene göre yansıma).</item>
    /// <item>FlipV: (R-1-r, c). Alt-üst ayna (yatay eksene göre yansıma).</item>
    /// <item>Transpose: (c, r). row == col köşegenine göre yansıma: görsel olarak sol-alt ile sağ-üst köşeyi
    /// birleştiren köşegen sabit kalır (yalnızca kare).</item>
    /// <item>AntiTranspose: (C-1-c, R-1-r). Görsel sol-üst (R-1, 0) ile sağ-alt (0, C-1) köşeyi birleştiren
    /// köşegen sabit kalır (yalnızca kare).</item>
    /// </list>
    /// Rot90 ile Rot270 birbirinin tersidir; diğerleri kendi tersidir. Dikdörtgende izinsiz simetriler için
    /// sonuç aralık dışı olabilir; önce <see cref="IsAllowed"/> kontrol edilmelidir.
    /// </summary>
    public static Vector2Int Map(BoardSym s, int row, int col, int rows, int cols)
    {
        switch (s)
        {
            case BoardSym.Rot90: return new Vector2Int(cols - 1 - col, row);
            case BoardSym.Rot180: return new Vector2Int(rows - 1 - row, cols - 1 - col);
            case BoardSym.Rot270: return new Vector2Int(col, rows - 1 - row);
            case BoardSym.FlipH: return new Vector2Int(row, cols - 1 - col);
            case BoardSym.FlipV: return new Vector2Int(rows - 1 - row, col);
            case BoardSym.Transpose: return new Vector2Int(col, row);
            case BoardSym.AntiTranspose: return new Vector2Int(cols - 1 - col, rows - 1 - row);
            default: return new Vector2Int(row, col);
        }
    }

    /// <summary>rows != cols ise Rot90, Rot270, Transpose, AntiTranspose kapalıdır (boyutu değiştirirler).</summary>
    public static bool IsAllowed(BoardSym s, int rows, int cols)
    {
        if (rows == cols) return true;
        return s != BoardSym.Rot90 && s != BoardSym.Rot270
            && s != BoardSym.Transpose && s != BoardSym.AntiTranspose;
    }

    /// <summary>
    /// Kilitlerle uyumlu yönelimler (enum sırasıyla, Identity her zaman ilk ve her zaman dahil): s izinli ve her
    /// kilitli (r, c) için correct[Map(s, r, c)] == correct[r, c].
    /// Not: bu tanım kilitli hücrelerin kendi Identity rengini taşıdığını varsayar (level kilitleri için doğru).
    /// İpucu kilidi Identity dışı bir yönelimde konmuşsa tahtadaki rengi esas almak gerekir; bu yüzden
    /// <see cref="IsSolvedAny"/> ve HintSolver tahta-farkında <see cref="ValidOrientationsForBoard"/> kullanır.
    /// </summary>
    public static List<BoardSym> ValidOrientations(Color[,] correct, Func<int, int, bool> isLocked)
    {
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        var result = new List<BoardSym> { BoardSym.Identity };
        for (int i = 1; i < All.Length; i++)
            if (ConsistentWithLocks(All[i], correct, correct, isLocked, rows, cols))
                result.Add(All[i]);
        return result;
    }

    /// <summary>
    /// Tahta-farkında yönelim listesi (enum sırasıyla): s izinli ve her kilitli (r, c) için
    /// board[r, c] == correct[Map(s, r, c)]. Level kilitleri hiç oynamadığından (board == correct orada) bu,
    /// <see cref="ValidOrientations"/> ile aynı sonucu verir; fark yalnızca Identity dışı yönelimde konmuş ipucu
    /// kilitlerinde ortaya çıkar (o kilit, kendi yönelimini korur). Identity de bu kurala tabidir; hiçbir yönelim
    /// uymuyorsa liste boş olabilir (bozuk veri).
    /// </summary>
    public static List<BoardSym> ValidOrientationsForBoard(Color[,] board, Color[,] correct, Func<int, int, bool> isLocked)
    {
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        var result = new List<BoardSym>();
        for (int i = 0; i < All.Length; i++)
            if (ConsistentWithLocks(All[i], board, correct, isLocked, rows, cols))
                result.Add(All[i]);
        return result;
    }

    /// <summary>
    /// Tahta herhangi bir geçerli yönelimde çözülmüş mü: tüm (r, c) için board[r, c] == correct[Map(s, r, c)].
    /// Tam eşleşme zaten kilitli hücreleri de kapsadığından kilit uyumu ayrıca gerekmez; tahta-farkında liste
    /// kullanılır (bkz. <see cref="ValidOrientationsForBoard"/>).
    /// </summary>
    public static bool IsSolvedAny(Color[,] board, Color[,] correct, Func<int, int, bool> isLocked)
    {
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        if (board.GetLength(0) != rows || board.GetLength(1) != cols) return false;
        var list = ValidOrientationsForBoard(board, correct, isLocked);
        for (int i = 0; i < list.Count; i++)
            if (CountCorrect(list[i], board, correct) == rows * cols) return true;
        return false;
    }

    /// <summary>s yönelimine göre doğru yerde duran hücre sayısı.</summary>
    public static int CountCorrect(BoardSym s, Color[,] board, Color[,] correct)
    {
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        int n = 0;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                Vector2Int m = Map(s, r, c, rows, cols);
                if (board[r, c] == correct[m.x, m.y]) n++;
            }
        return n;
    }

    private static bool ConsistentWithLocks(BoardSym s, Color[,] board, Color[,] correct,
        Func<int, int, bool> isLocked, int rows, int cols)
    {
        if (!IsAllowed(s, rows, cols)) return false;
        if (isLocked == null) return true;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                if (!isLocked(r, c)) continue;
                Vector2Int m = Map(s, r, c, rows, cols);
                if (board[r, c] != correct[m.x, m.y]) return false;
            }
        return true;
    }
}
