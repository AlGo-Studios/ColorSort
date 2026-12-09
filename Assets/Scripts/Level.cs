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
    /// Hücrenin doğru rengi: köşelerden bilinear interpolasyon, Oklab'da (algısal olarak düzgün adımlar).
    /// Row veya Col = 1 ise ilgili eksende lerp 0 kullanılır (NaN koruması).
    /// </summary>
    public static Color GradientColor(Level l, int row, int col)
    {
        float xLerp = l.Col > 1 ? (float)col / (l.Col - 1) : 0f;
        float yLerp = l.Row > 1 ? (float)row / (l.Row - 1) : 0f;
        Vector3 left = Vector3.Lerp(Oklab.FromSrgb(l.BottomLeftColor), Oklab.FromSrgb(l.TopLeftColor), yLerp);
        Vector3 right = Vector3.Lerp(Oklab.FromSrgb(l.BottomRightColor), Oklab.FromSrgb(l.TopRightColor), yLerp);
        float leftA = Mathf.Lerp(l.BottomLeftColor.a, l.TopLeftColor.a, yLerp);
        float rightA = Mathf.Lerp(l.BottomRightColor.a, l.TopRightColor.a, yLerp);
        return Oklab.ToSrgb(Vector3.Lerp(left, right, xLerp), Mathf.Lerp(leftA, rightA, xLerp));
    }
}
