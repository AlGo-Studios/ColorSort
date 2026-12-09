using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Level", menuName = "ColorSort/Level")]
public class Level : ScriptableObject
{
    public Color BackGroundColor;

    public Color TopLeftColor;
    public Color TopRightColor;
    public Color BottomLeftColor;
    public Color BottomRightColor;

    public int Row;
    public int Col;

    public List<Vector2Int> LockedCells;

    // --- Generator verisi ---
    public int Seed;
    public int RerollOffset;
    public float Difficulty;
    /// <summary>Doğru çözüm. Row-major, row 0 = alt satır, uzunluk Row*Col.</summary>
    public List<Color> Solution;

    /// <summary>
    /// Hücrenin doğru rengi (köşelerden bilinear interpolasyon).
    /// Row veya Col = 1 ise ilgili eksende lerp 0 kullanılır (NaN koruması).
    /// </summary>
    public static Color GradientColor(Level l, int row, int col)
    {
        float xLerp = l.Col > 1 ? (float)col / (l.Col - 1) : 0f;
        float yLerp = l.Row > 1 ? (float)row / (l.Row - 1) : 0f;
        Color leftColor = Color.Lerp(l.BottomLeftColor, l.TopLeftColor, yLerp);
        Color rightColor = Color.Lerp(l.BottomRightColor, l.TopRightColor, yLerp);
        return Color.Lerp(leftColor, rightColor, xLerp);
    }
}
