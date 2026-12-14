using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Android uygulama ikonlarını koddan üretir ve Player Settings'e atar (Tools/ColorSort/Bake App Icons).
/// Tasarım: 3×3 Oklab gradyanı (varyant B "Okyanus", açık zemin), sol-alt ve sağ-üst karoda kilit noktası.
/// Kenarlar SDF + 4×4 alt örnekleme ile yumuşatılır.
///
/// Çıktılar (Assets/Sprites/AppIcon):
///  - AppIcon_Background / AppIcon_Foreground: 432 px adaptive katmanlar (içerik 288 px'lik görünür alanın içinde).
///  Unity 6.6'da Android Round/Legacy ikon türleri kaldırıldı; min API 26 olduğundan adaptive ikon yeterli.
/// Play Store ikonu (512 px, tam kare) proje dışına yazılır: StoreAssets/icon_512.png.
/// </summary>
public static class AppIconBaker
{
    private const string Folder = "Assets/Sprites/AppIcon";
    private const string StoreFolder = "StoreAssets";
    private const int SubSamples = 4;

    // Adaptive katman birimleri: 432 × 432, görünür bölge merkezdeki 288 × 288.
    private const float Layer = 432f;
    private const float Visible = 288f;

    private const float TileSize = 58f, TileGap = 9f, TileRadius = 11f, DotRadius = 9f;

    private static readonly Color TL = Hex("#A8E6CF"), TR = Hex("#3D84A8"), BL = Hex("#FFD3B6"), BR = Hex("#46327E");
    private static readonly Color Background = Hex("#F7F8F7");
    private static readonly Color DotDark = Hex("#1C1B18"), DotLight = Hex("#F7F8F7");

    private enum Mask { None, Circle, RoundedSquare }

    [MenuItem("Tools/ColorSort/Bake App Icons")]
    public static void BakeAndAssign()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(StoreFolder);
        var tiles = TileColors();

        // Adaptive: tam katman (432), görünür bölge kırpılmaz.
        Write($"{Folder}/AppIcon_Background.png", Render(432, Layer, tiles, drawBg: true, drawTiles: false, Mask.None));
        Write($"{Folder}/AppIcon_Foreground.png", Render(432, Layer, tiles, drawBg: false, drawTiles: true, Mask.None));
        // Splash logosu: yalnızca karolar, şeffaf zemin (Sprite olarak içe aktarılır).
        Write($"{Folder}/AppIcon_Splash.png", Render(512, Visible, tiles, drawBg: false, drawTiles: true, Mask.None));
        // Mağaza ikonu: yalnızca görünür bölge, tam kare (maskeyi Play uygular).
        Write($"{StoreFolder}/icon_512.png", Render(512, Visible, tiles, true, true, Mask.None));

        AssetDatabase.Refresh();
        foreach (var n in new[] { "AppIcon_Background", "AppIcon_Foreground" })
            ConfigureImporter($"{Folder}/{n}.png");
        ConfigureImporter($"{Folder}/AppIcon_Splash.png", sprite: true);
        Assign();
        ConfigureSplash();
        Debug.Log("[AppIconBaker] Android ikonları üretildi ve atandı; mağaza ikonu: " + StoreFolder + "/icon_512.png");
    }

    private static void Assign()
    {
        var bg = Load("AppIcon_Background");
        var fg = Load("AppIcon_Foreground");
        var target = NamedBuildTarget.Android;

        var adaptive = PlayerSettings.GetPlatformIcons(target, AndroidPlatformIconKind.Adaptive);
        foreach (var icon in adaptive) icon.SetTextures(bg, fg); // [0] arka plan, [1] ön plan
        PlayerSettings.SetPlatformIcons(target, AndroidPlatformIconKind.Adaptive, adaptive);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Unity splash: açık zemin (#F7F8F7), ortada logo; Unity logosu lisans izin veriyorsa kapalı.</summary>
    private static void ConfigureSplash()
    {
        var logo = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/AppIcon_Splash.png");
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = Background;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.DarkOnLight;
        PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
        PlayerSettings.SplashScreen.overlayOpacity = 0f;
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(1.5f, logo) };
        AssetDatabase.SaveAssets();
    }

    // ---- Çizim ----

    private static Color[] TileColors()
    {
        Vector3 tl = Oklab.FromSrgb(TL), tr = Oklab.FromSrgb(TR), bl = Oklab.FromSrgb(BL), br = Oklab.FromSrgb(BR);
        var tiles = new Color[9];
        for (int row = 0; row < 3; row++) // row 0 = alt
            for (int c = 0; c < 3; c++)
            {
                float u = c / 2f, v = row / 2f;
                tiles[row * 3 + c] = Oklab.ToSrgb(Vector3.Lerp(Vector3.Lerp(bl, br, u), Vector3.Lerp(tl, tr, u), v));
            }
        return tiles;
    }

    /// <param name="span">Çıktının kapsadığı katman birimi (432 = tam katman, 288 = görünür bölge).</param>
    private static Texture2D Render(int size, float span, Color[] tiles, bool drawBg, bool drawTiles, Mask mask)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color32[size * size];
        float unit = span / size;          // birim / piksel
        float sub = unit / SubSamples;     // alt örnek genişliği (birim)
        float half = span * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color premul = Color.clear;
                for (int sy = 0; sy < SubSamples; sy++)
                    for (int sx = 0; sx < SubSamples; sx++)
                    {
                        var p = new Vector2((x + (sx + 0.5f) / SubSamples) * unit - half,
                                            (y + (sy + 0.5f) / SubSamples) * unit - half);
                        Color c = Sample(p, tiles, sub, drawBg, drawTiles);
                        float m = MaskCoverage(mask, p, sub);
                        premul += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a) * m;
                    }
                premul /= SubSamples * SubSamples;
                Color o = premul.a > 0f ? new Color(premul.r / premul.a, premul.g / premul.a, premul.b / premul.a, premul.a) : Color.clear;
                px[y * size + x] = o;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Color Sample(Vector2 p, Color[] tiles, float sub, bool drawBg, bool drawTiles)
    {
        Color col = drawBg ? Background : Color.clear;
        if (!drawTiles) return col;
        for (int row = 0; row < 3; row++)
            for (int c = 0; c < 3; c++)
            {
                var ctr = new Vector2((c - 1) * (TileSize + TileGap), (row - 1) * (TileSize + TileGap));
                float cov = Coverage(RoundedBox(p, ctr, TileSize * 0.5f, TileRadius), sub);
                if (cov <= 0f) continue;
                Color tile = tiles[row * 3 + c];
                bool locked = (c == 0 && row == 0) || (c == 2 && row == 2);
                if (locked)
                {
                    // Koyu karoda açık nokta, açık karoda koyu nokta: her durumda seçilsin.
                    Color dot = Oklab.FromSrgb(tile).x < 0.6f ? DotLight : DotDark;
                    tile = Color.Lerp(tile, dot, Coverage((p - ctr).magnitude - DotRadius, sub));
                }
                col = Over(col, tile, cov);
            }
        return col;
    }

    private static Color Over(Color dst, Color src, float a)
    {
        float outA = a + dst.a * (1f - a);
        if (outA <= 0f) return Color.clear;
        Color rgb = (src * a + dst * dst.a * (1f - a)) / outA;
        return new Color(rgb.r, rgb.g, rgb.b, outA);
    }

    private static float MaskCoverage(Mask mask, Vector2 p, float sub)
    {
        float h = Visible * 0.5f;
        switch (mask)
        {
            case Mask.Circle: return Coverage(p.magnitude - h, sub);
            case Mask.RoundedSquare: return Coverage(RoundedBox(p, Vector2.zero, h, h * 0.28f), sub);
            default: return 1f;
        }
    }

    private static float Coverage(float sdf, float sub) => Mathf.Clamp01(0.5f - sdf / sub);

    private static float RoundedBox(Vector2 p, Vector2 c, float half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - new Vector2(half - r, half - r);
        Vector2 m = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        return m.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    // ---- Dosya / içe aktarma ----

    private static void Write(string path, Texture2D tex)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static Texture2D Load(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}.png");

    private static void ConfigureImporter(string path, bool sprite = false)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp == null) return;
        imp.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (sprite) imp.spriteImportMode = SpriteImportMode.Single;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.filterMode = FilterMode.Bilinear;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
    }

    private static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }
}
