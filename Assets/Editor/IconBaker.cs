using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// UI ikonlarını (ampul, dişli, daire) koddan üretir: her şekil işaretli uzaklık alanı (SDF) olarak tanımlanır,
/// her pikselde 4×4 alt örnekte SDF tabanlı kapsama hesaplanıp ortalanır (kenar yumuşatma). Çıktı beyaz + alfa PNG;
/// renk Image.color ile verilir. Yeniden üretmek için: Tools/ColorSort/Bake Icons.
/// </summary>
public static class IconBaker
{
    private const string Folder = "Assets/Sprites/Icons";
    private const int Size = 256;
    private const int SubSamples = 4;

    [MenuItem("Tools/ColorSort/Bake Icons")]
    public static void BakeAll()
    {
        Directory.CreateDirectory(Folder);
        Bake("IconBulb", Bulb);
        Bake("IconGear", Gear);
        Bake("IconCircle", p => Circle(p, Vector2.zero, 126f));
        Bake("IconPlay", Play);
        AssetDatabase.Refresh();
        foreach (var name in new[] { "IconBulb", "IconGear", "IconCircle", "IconPlay" })
            ConfigureImporter($"{Folder}/{name}.png");
        Debug.Log("[IconBaker] IconBulb, IconGear, IconCircle, IconPlay üretildi: " + Folder);
    }

    // ---- Şekiller (piksel uzayı, merkez 0,0, y yukarı; negatif = içeride) ----

    private static float Bulb(Vector2 p)
    {
        p.y -= 6f; // görsel ağırlık merkezini ortala
        float glass = Circle(p, new Vector2(0f, 30f), 74f);
        float neck = RoundedBox(p, new Vector2(0f, -38f), new Vector2(40f, 24f), 8f);
        float body = SmoothUnion(glass, neck, 14f);
        // Camın içinde ince parlama yayı (kesik): zarif bir detay.
        float highlightRing = Mathf.Abs(Circle(p, new Vector2(0f, 30f), 50f)) - 6f;
        // Halkayı sol üstteki küçük bir dairenin içiyle kesişir: yalnızca kısa bir yay kalır.
        float highlight = Mathf.Max(highlightRing, Circle(p, new Vector2(-36f, 64f), 30f));
        body = Mathf.Max(body, -highlight);
        float base1 = RoundedBox(p, new Vector2(0f, -80f), new Vector2(34f, 8f), 8f);
        float base2 = RoundedBox(p, new Vector2(0f, -104f), new Vector2(22f, 8f), 8f);
        return Mathf.Min(body, Mathf.Min(base1, base2));
    }

    private static float Gear(Vector2 p)
    {
        const int teeth = 8;
        float d = Circle(p, Vector2.zero, 78f);
        for (int i = 0; i < teeth; i++)
        {
            float a = i * Mathf.PI * 2f / teeth;
            Vector2 local = Rotate(p, -a);
            d = SmoothUnion(d, RoundedBox(local, new Vector2(88f, 0f), new Vector2(24f, 19f), 6f), 4f);
        }
        return Mathf.Max(d, -Circle(p, Vector2.zero, 34f));
    }

    // Oynat (reklam) üçgeni: sağa bakan, köşeleri yuvarlatılmış; ağırlık merkezi ortada.
    private static float Play(Vector2 p)
    {
        const float round = 16f;
        p.x += 8f; // görsel denge: ağırlık merkezini ortala
        return Triangle(p, new Vector2(84f, 0f), new Vector2(-50f, 88f), new Vector2(-50f, -88f)) - round;
    }

    // ---- SDF yardımcıları ----

    // İşaretli üçgen uzaklığı (içeride negatif).
    private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        float dx = Mathf.Min(Mathf.Min(pq0.sqrMagnitude, pq1.sqrMagnitude), pq2.sqrMagnitude);
        float dy = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
        return -Mathf.Sqrt(dx) * Mathf.Sign(dy);
    }

    private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    private static float RoundedBox(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - (half - new Vector2(r, r));
        Vector2 qMax = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        return qMax.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static float SmoothUnion(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    private static Vector2 Rotate(Vector2 p, float a)
    {
        float c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
    }

    // ---- Üretim ----

    private static void Bake(string name, Func<Vector2, float> sdf)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var pixels = new Color32[Size * Size];
        float half = Size * 0.5f;
        float step = 1f / SubSamples;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float cover = 0f;
                for (int sy = 0; sy < SubSamples; sy++)
                    for (int sx = 0; sx < SubSamples; sx++)
                    {
                        var p = new Vector2(x + (sx + 0.5f) * step - half, y + (sy + 0.5f) * step - half);
                        // Alt örneğin kendi genişliğinde (step piksel) SDF kapsaması.
                        cover += Mathf.Clamp01(0.5f - sdf(p) / step);
                    }
                cover /= SubSamples * SubSamples;
                pixels[y * Size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes($"{Folder}/{name}.png", tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static void ConfigureImporter(string path)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp == null) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.filterMode = FilterMode.Bilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.maxTextureSize = Size;
        imp.SaveAndReimport();
    }
}
