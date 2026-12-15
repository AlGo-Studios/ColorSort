/// <summary>
/// Kazanma kutlamasi zamanlamasi. Saf C#; saniye cinsinden sabitler ve hucre dalga gecikmesi.
/// </summary>
public static class WinCelebrationTiming
{
    public const float LockDotFade = 0.2f;
    public const float WaveStart = 0.05f;
    public const float WaveSpan = 0.35f;
    public const float CellPulse = 0.22f;
    public const float ConfettiAt = 0.30f;
    public const float PanelFadeStart = 0.75f;
    public const float PanelFadeDuration = 0.18f;
    public const float TotalDuration = PanelFadeStart + PanelFadeDuration;

    /// <summary>Dalga gecikmesi: sol ustten (0) sag alta (WaveSpan) capraz. Satir 0 = alt satir.</summary>
    public static float CellDelay(int row, int col, int rows, int cols)
    {
        if (rows < 1) rows = 1;
        if (cols < 1) cols = 1;
        if (row < 0) row = 0; else if (row > rows - 1) row = rows - 1;
        if (col < 0) col = 0; else if (col > cols - 1) col = cols - 1;

        int d = col + (rows - 1 - row);
        int maxD = (rows - 1) + (cols - 1);
        return maxD == 0 ? 0f : WaveSpan * d / maxD;
    }
}
