using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// İpucu seçici. İpucu, seçilen hücreyi hedefine taşır (takas) ve hedef hücre ardından kilitlenir.
/// Tamamen deterministiktir: aynı tahta, aynı çözüm ve aynı kilitler her zaman aynı sonucu verir.
/// </summary>
public static class HintSolver
{
    private const float TieEps = 1e-4f;

    /// <summary>
    /// İpucu hamlesi seçer. board ve correct [row, col]; isLocked(row, col): level kilitleri + çalışma zamanı ipucu kilitleri.
    /// Başarılıysa from = taşınacak hücrenin şu anki (row, col), to = gideceği (row, col) (x = row, y = col).
    /// <para>Yönelim: tahta-farkında geçerli yönelimler (bkz. BoardSymmetry.ValidOrientationsForBoard) içinden
    /// şu an en çok hücresi doğru olan; eşitlikte listede önce gelen (Identity önce). Beklenen ızgara
    /// E[r, c] = correct[Map(s, r, c)].</para>
    /// <para>Adaylar U: kilitsiz ve board != E olan hücreler. p ∈ U için hedef t: U içinde E[t] == board[p] olan konum
    /// (kilitli ya da zaten doğru hücreler asla hedef olmaz).</para>
    /// <para>Zorluk: confusion(p) = U içindeki diğer q'lar için min ΔE(board[p], board[q]). En küçük confusion seçilir;
    /// eşitlikte (|fark| ≤ 1e-4) daha büyük Manhattan |p − t|, sonra küçük t.x, küçük t.y, küçük p.x, küçük p.y.</para>
    /// Kenar durumlar:
    /// <list type="bullet">
    /// <item>2'li döngü (p ve t birbirinin yerinde): takas sonrası ikisi de doğru olur; normal sonuç döner.</item>
    /// <item>Son iki yanlış hücre: ipucu takası tahtayı çözer; yine de bu ikisi döndürülür.</item>
    /// <item>Tahta herhangi bir geçerli yönelimde çözülmüşse (seçilen yönelimde U boş) false.</item>
    /// <item>|U| == 1 permütasyonda imkansızdır; savunma amaçlı false.</item>
    /// <item>Yinelenen renkler: p için birden çok t uyarsa önce board[t] == E[p] olan (2'li döngü), yoksa en küçük
    /// (row, col) seçilir. Hiç t yoksa (bozuk veri) p atlanır; hiç aday kalmazsa false.</item>
    /// <item>Hiçbir yönelim kilitlerle uyuşmuyorsa (bozuk veri) false.</item>
    /// </list>
    /// </summary>
    public static bool TryPick(Color[,] board, Color[,] correct, Func<int, int, bool> isLocked,
        out Vector2Int from, out Vector2Int to)
    {
        from = default;
        to = default;
        if (board == null || correct == null) return false;
        int rows = correct.GetLength(0), cols = correct.GetLength(1);
        if (board.GetLength(0) != rows || board.GetLength(1) != cols) return false;

        // 1) Yönelim seçimi.
        var orientations = BoardSymmetry.ValidOrientationsForBoard(board, correct, isLocked);
        if (orientations.Count == 0) return false;
        BoardSym best = orientations[0];
        int bestCount = -1;
        for (int i = 0; i < orientations.Count; i++)
        {
            int n = BoardSymmetry.CountCorrect(orientations[i], board, correct);
            if (n > bestCount) { bestCount = n; best = orientations[i]; }
        }
        if (bestCount == rows * cols) return false; // çözülmüş

        // 2) Beklenen ızgara ve adaylar (row-major sıra: deterministik).
        var expected = new Color[rows, cols];
        var cand = new List<Vector2Int>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                Vector2Int m = BoardSymmetry.Map(best, r, c, rows, cols);
                expected[r, c] = correct[m.x, m.y];
                bool locked = isLocked != null && isLocked(r, c);
                if (!locked && board[r, c] != expected[r, c]) cand.Add(new Vector2Int(r, c));
            }
        if (cand.Count < 2) return false;

        var labs = new Vector3[cand.Count];
        for (int i = 0; i < cand.Count; i++) labs[i] = Oklab.FromSrgb(board[cand[i].x, cand[i].y]);

        // 3) En zor hücre.
        bool found = false;
        float bestConf = 0f;
        int bestDist = 0;
        Vector2Int bestP = default, bestT = default;
        for (int i = 0; i < cand.Count; i++)
        {
            Vector2Int p = cand[i];
            if (!FindTarget(p, cand, board, expected, out Vector2Int t)) continue;

            float minSq = float.PositiveInfinity;
            for (int j = 0; j < cand.Count; j++)
            {
                if (j == i) continue;
                float d = (labs[i] - labs[j]).sqrMagnitude;
                if (d < minSq) minSq = d;
            }
            float conf = Mathf.Sqrt(minSq) * 100f;
            int dist = Mathf.Abs(p.x - t.x) + Mathf.Abs(p.y - t.y);

            if (!found || Better(conf, dist, p, t, bestConf, bestDist, bestP, bestT))
            {
                found = true;
                bestConf = conf; bestDist = dist; bestP = p; bestT = t;
            }
        }
        if (!found) return false;

        from = bestP;
        to = bestT;
        return true;
    }

    /// <summary>Oklab ΔE x100 (ColorSortGenerator.MinPairwiseDeltaE ölçeğiyle aynı: Öklid uzaklığı x100).</summary>
    public static float DeltaE(Color a, Color b)
        => (Oklab.FromSrgb(a) - Oklab.FromSrgb(b)).magnitude * 100f;

    private static bool FindTarget(Vector2Int p, List<Vector2Int> cand, Color[,] board, Color[,] expected,
        out Vector2Int target)
    {
        target = default;
        bool any = false;
        Color col = board[p.x, p.y];
        Color wantAtP = expected[p.x, p.y];
        for (int k = 0; k < cand.Count; k++)
        {
            Vector2Int t = cand[k];
            if (t == p || expected[t.x, t.y] != col) continue;
            if (board[t.x, t.y] == wantAtP) { target = t; return true; } // 2'li döngü tercih edilir
            if (!any) { target = t; any = true; }                       // yoksa ilk (en küçük row, col)
        }
        return any;
    }

    private static bool Better(float conf, int dist, Vector2Int p, Vector2Int t,
        float bConf, int bDist, Vector2Int bP, Vector2Int bT)
    {
        if (Mathf.Abs(conf - bConf) > TieEps) return conf < bConf;
        if (dist != bDist) return dist > bDist;
        if (t.x != bT.x) return t.x < bT.x;
        if (t.y != bT.y) return t.y < bT.y;
        if (p.x != bP.x) return p.x < bP.x;
        return p.y < bP.y;
    }
}
