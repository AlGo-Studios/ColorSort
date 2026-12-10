using System;
using UnityEngine;

/// <summary>
/// sRGB ↔ Oklab / OkLCh dönüşümleri. Proje Gamma: Color sRGB kabul edilir.
/// Oklab vektörü: (L, a, b). OkLCh: (L, C, h derece 0..360).
/// </summary>
public static class Oklab
{
    public static Vector3 FromSrgb(Color srgb)
        => FromLinearRgb(ToLinear(srgb.r), ToLinear(srgb.g), ToLinear(srgb.b));

    /// <summary>Oklab noktası sRGB gamutu içinde mi (kırpmasız).</summary>
    public static bool InGamut(Vector3 lab) => ToLinearRgb(lab.x, lab.y, lab.z, out _);

    /// <summary>Gamut payı: doğrusal RGB kanallarının [0,1] sınırlarına en küçük uzaklığı; gamut dışındaysa negatif.</summary>
    public static float GamutMargin(Vector3 lab)
    {
        ToLinearRgb(lab.x, lab.y, lab.z, out var c);
        double m = Math.Min(Math.Min(c.r, c.g), c.b);
        m = Math.Min(m, 1.0 - Math.Max(Math.Max(c.r, c.g), c.b));
        return (float)m;
    }

    private static Vector3 FromLinearRgb(double r, double g, double b)
    {
        double l = Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return new Vector3(
            (float)(0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s),
            (float)(1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s),
            (float)(0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s));
    }

    /// <summary>Oklab → sRGB. Gamut dışı kanallar [0,1]'e kırpılır.</summary>
    public static Color ToSrgb(Vector3 lab, float alpha = 1f)
    {
        ToLinearRgb(lab.x, lab.y, lab.z, out var rgb);
        return new Color(Encode(rgb.r), Encode(rgb.g), Encode(rgb.b), alpha);
    }

    /// <summary>sRGB → OkLCh (L, C, h derece).</summary>
    public static Vector3 ToOklch(Color srgb)
    {
        Vector3 lab = FromSrgb(srgb);
        float c = Mathf.Sqrt(lab.y * lab.y + lab.z * lab.z);
        float h = Mathf.Atan2(lab.z, lab.y) * Mathf.Rad2Deg;
        if (h < 0f) h += 360f;
        return new Vector3(lab.x, c, h);
    }

    /// <summary>OkLCh → sRGB; gamut dışındaysa chroma ikili aramayla düşürülür (L ve ton korunur).</summary>
    public static Color FromOklchInGamut(double L, double C, double hDeg)
    {
        double hr = hDeg * Math.PI / 180.0;
        double cos = Math.Cos(hr), sin = Math.Sin(hr);

        if (ToLinearRgb(L, C * cos, C * sin, out var rgb))
            return new Color(Encode(rgb.r), Encode(rgb.g), Encode(rgb.b), 1f);

        double lo = 0, hi = C;
        for (int i = 0; i < 24; i++)
        {
            double mid = (lo + hi) * 0.5;
            if (ToLinearRgb(L, mid * cos, mid * sin, out _)) lo = mid; else hi = mid;
        }
        ToLinearRgb(L, lo * cos, lo * sin, out rgb);
        return new Color(Encode(rgb.r), Encode(rgb.g), Encode(rgb.b), 1f);
    }

    /// <returns>Sonuç sRGB gamutu içindeyse true.</returns>
    private static bool ToLinearRgb(double L, double a, double b, out (double r, double g, double b) rgb)
    {
        double l = L + 0.3963377774 * a + 0.2158037573 * b;
        double m = L - 0.1055613458 * a - 0.0638541728 * b;
        double s = L - 0.0894841775 * a - 1.2914855480 * b;
        l = l * l * l; m = m * m * m; s = s * s * s;
        rgb = (
            +4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
            -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
            -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
        const double eps = 1e-6;
        return rgb.r >= -eps && rgb.r <= 1 + eps
            && rgb.g >= -eps && rgb.g <= 1 + eps
            && rgb.b >= -eps && rgb.b <= 1 + eps;
    }

    private static double ToLinear(float c)
        => c <= 0.04045f ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

    private static float Encode(double c)
    {
        c = Math.Min(1.0, Math.Max(0.0, c));
        return (float)(c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055);
    }

    private static double Cbrt(double x) => x < 0 ? -Math.Pow(-x, 1.0 / 3.0) : Math.Pow(x, 1.0 / 3.0);
}
