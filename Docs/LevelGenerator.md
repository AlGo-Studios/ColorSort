# ColorSort Level Generator — Plan

> Kaynak: Grid-X Level Generator analizi. Bu doküman yalnızca plandır; uygulama aşağıdaki
> adımlarla (a → b → c) yapılacak ve **her adımdan sonra durulup onay beklenecek**.

## Context
Grid-X'teki Level Generator'ın mantığı başka projelere taşınmak isteniyor. İlk hedef **ColorSort**
(Unity 6000.6.7f1): grid tabanlı renk gradyanı bulmacası. Level = Row/Col + 4 köşe rengi + kilitli
hücreler; doğru dizilim köşelerden bilinear interpolasyonla hesaplanıyor.

İstekler:
- Editörde üret → önizle → kaydet, **100 level**.
- **Seed** ile aynı level'ı tekrar üretebilme.
- **Doğru çözüm** de asset'e kaydedilsin.
- Zorluk = grid boyutu (L1–5 3x3 öğretici → 8x8) + kilitli hücre sayısı + komşu renk kontrastı.
- Çıktı: ScriptableObject. **Minimal tut.**

---

## 1. Grid-X Level Generator nasıl çalışıyor (özet)

**Aktif dosyalar:** `Assets/LevelGenerator/Scripts/LevelGenerator.cs`, `LevelGeneratorSingle.cs`
(+ sahnede `GenerateMethod/BubbleRemove.cs`; diğer 5 GenerateMethod sahnede bağlı değil — eski deneme sürümleri).

Akış (`LevelGenerator.unity`, stage=8, canGeneratorOnce=false):
1. `Awake` → `stage+4` boyutunda tahta + `NodeRenderer` hücreleri spawn edilir.
2. Simulate butonu → `GenerateAllLevels()` coroutine, level 1..50 için:
   - `"Level"+stage+level` isimli `LevelData` asset'i bulunur/oluşturulur, `LevelList`'e eklenir.
   - `LevelGeneratorSingle.Generate()` çalışır.
3. **Algoritma (randomize DFS + backtracking):**
   - `GridNode` = arama ağacındaki düğüm; `GridData` = grid kopyası (`int[,]`, -1 boş) + `Edges` (her renk yolunun hücre listesi).
   - Her adımda ya mevcut rengin yolu bir komşuya uzatılır ya da boş bir hücrede yeni renk başlatılır (şans `1/LevelSize`).
   - `GetResultsList` budama yapar: kendine değen yol (`IsNotNeighbour`), izole boş hücre, çözülemeyecek kapalı boş bölge (`FindMinConnectedSet` + `IsSolvable` alt-arama) elenir; yeni renk yalnızca en küçük boş bölgede başlatılır.
   - Bitiş: tüm hücreler dolu ve her renk ≥3 hücre (`IsGridComplete`). 5000 adımı aşarsa baştan başlar.
4. Sonuç `LevelData.edges` olarak SO'ya yazılır; oyun yolların `StartPoint/EndPoint`'ini nokta, tüm yolu ipucu olarak kullanır.

## 2. Başka projeye taşıma — ne taşınır, ne taşınmaz
- **Taşınan "pipeline":** seed → saf C# üretici → doğrulama/metrik → SO asset'ine yaz → `LevelList`'e ekle → editörde önizle.
- **Taşınmayan:** DFS yol algoritması. Nokta-bağlama mekaniğine özel; ColorSort'ta çözüm aranmaz, köşe renklerinden doğrudan hesaplanır. ColorSort'ta asıl iş *iyi renk + kilit seçimi ve doğrulama*.
- Grid-X kodu doğrudan taşınamaz: üretim mantığı MonoBehaviour, TMP, sahne render'ı ve AssetDatabase'e gömülü. Yeni tasarımda çekirdek saf C#, editör kısmı ayrı.

## 3. Grid-X'te tespit edilen iyileştirme noktaları (bilgi amaçlı; uygulanmıyor, Grid-X'e dokunulmuyor)
- İsim çakışması: `"Level"+stage+level` → Stage1-Level11 == Stage11-Level1.
- Tek çözüm garantisi ve zorluk metriği yok.
- Seed yok: her `Shuffle`'da `new System.Random()` + `UnityEngine.Random` karışık → tekrar üretilemez.
- `GridData.LevelSize` static → `IsSolvable` alt-araması ana aramayla paylaşıyor; kırılgan.
- `IsSolvable` >9 hücreli bölgeyi doğrulamadan "çözülebilir" sayıyor.
- Performans: her düğümde grid+edges derin kopyası, O(n²) `IsNotNeighbour`, her adımda `RenderGrid`.
- 1..50 sabit; mevcut level'ları sorgusuz üzerine yazıyor; duplicate kontrolü yok.
- Kullanılmayan 6 GenerateMethod dosyası (~3500 satır) temizlenebilir.

---

## 4. ColorSort mevcut durum
- `Assets/Scripts/Level.cs`: BG rengi, 4 köşe, `Row`, `Col`, `LockedCells` (Vector2Int(**row, col**)).
- `Assets/Scripts/GameManager.cs`: tek `_currentlevelData` (DefaultLevel); doğru renkler `SpawnCells` içinde inline bilinear Lerp; `PlayerPrefs["Level"]` artıyor ama level asset'i değişmiyor; Best zaten level başına (`"Best"+levelNum`).
- `Cell.cs`: `Position` = (col, row); row 0 = alt satır; `localPosition = (col, row)`. Oyunda kilitli hücreler görsel olarak işaretlenmiyor.
- Sahne: `GridParent` sabit `(-3.5, -3.5)` (8x8'e göre), kamera ortografik size 9; Canvas **Screen Space – Camera** (Main Camera, plane 100), referans 1080x2160 (match height); `SafeArea` RectTransform'u mevcut. HUD metinleri koyu (#01161E), Play/Next aynı yerde (alt, y=192).
- Proje renk uzayı **Gamma**.
- Riskler:
  - Row veya Col = 1 → `/(Cols-1)` sıfıra bölme (NaN).
  - Birbirine çok yakın renkler: `CheckWin` hücre kimliğini değil rengi karşılaştırdığı için kazanmayı bozmaz, ama gözle ayırt edilemeyen hücreler oyunu haksız yapar → minΔE kontrolü gerekli.
  - Grid boyutu değişince sabit `GridParent` konumu ve hücre ölçeği yanlış kalır; ölçek değişince sürükleme ofseti de düzeltilmeli.
  - Koyu arka plan koyu HUD metinlerini okunmaz yapar.

---

## 5. Kararlar

| Konu | Karar |
|---|---|
| Köşeler | **3x3'te kilit yok**; 4x4 ve 5x5'te yalnızca 2 çapraz köşe (sol üst + sağ alt), 6x6 ve üstünde 4 köşe her zaman kilitli (bkz. Kilit sistemi) |
| Eşikler | `GeneratorSettings` ScriptableObject asset'i (`Assets/Levels/GeneratorSettings.asset`), Inspector'dan ayarlanır |
| Shuffle | Her oynayışta rastgele; **mevcut kod değişmez** |
| Best | Oynanan level numarası başına (`"Best"+levelNum`); **değişmez** |
| L1 ipucu | **Ayrı iş**, bu plana dahil değil. L1–5 yalnızca kolay, kilitsiz 3x3 |
| Solution | Asset'e kaydedilir. Oyun rengi `Level.GradientColor` ile hesaplar; Validate ikisini karşılaştırır |
| Arka plan | Yalnızca **açık nötr**; HUD'a dokunulmaz |
| Reroll | `Level.RerollOffset` alanında saklanır; Generate All mevcut offset'leri okur |
| Grid şekli | Hep **kare** (3x3 … 8x8) |
| Zorluk | **Sade:** boyut tablosu + kilit sistemi (sabit desen + 6x6 ve üstünde serbest hücre oranı denklemi) + tek kontrast parametresi. Testere dişi yok. Rastgele kilit deseni yok. Difficulty yalnızca bilgi olarak kaydedilir |
| Kilit sistemi | Aşağıdaki **Kilit sistemi** bölümü. `lockRatio` ve rastgele/simetrik ek desen **kaldırıldı** |
| Renk | Aşağıdaki **Renk** bölümü. Karışım **Oklab**'da (`Level.GradientColor`); bir eksen açıklık, diğer eksen sınırlı ton kayması |
| Üretici yeri | `Assets/Scripts/Generator/` (runtime assembly) — sahnedeki script çekirdeği çağırabilsin diye. AssetDatabase kodu `#if UNITY_EDITOR` içinde |
| (b) biçimi | Editör penceresi yerine **generator sahnesi**: `Assets/Scenes/LevelGenerator.unity`, Build Settings'e eklenmez |
| DefaultLevel | **Yedek** olarak kalır; `_levelList` boşsa `_currentlevelData` kullanılır |

### Boyut tablosu (varsayılan)
| Boyut | Level'lar |
|---|---|
| 3x3 | L1–5 |
| 4x4 | L6–20 |
| 5x5 | L21–45 |
| 6x6 | L46–65 |
| 7x7 | L66–85 |
| 8x8 | L86–100 |

### Kilit sistemi
Koordinatlar `(row, col)`, row 0 = alt satır. Bant ilerlemesi `t = (L − bantBaşı) / (bantSonu − bantBaşı)` (0..1);
"A → B" sayıları `round(lerp(A, B, t))` ile hesaplanır (yarım yukarı yuvarlanır). Üç katman sırayla uygulanır:

1. **Sabit desen** (boyuta göre, hep aynı; rastgelelik yok):

   | Boyut | Desen |
   |---|---|
   | 3x3 | kilit yok |
   | 4x4 | yalnızca 2 çapraz köşe: görsel sol üst `(3,0)` + sağ alt `(0,3)` (`DiagonalCorners`; 15.12.2026) |
   | 5x5 | yalnızca 2 çapraz köşe: görsel sol üst `(4,0)` + sağ alt `(0,4)` (`DiagonalCorners`; 14.12.2026) |
   | 6x6 | 4 köşe |
   | 7x7 | 4 köşe + orta hücre |
   | 8x8 | 4 köşe + ortadaki 4 hücreden çapraz 2'si: sol alt `(3,3)` + sağ üst `(4,4)` |

2. **3x3 ve 4x4** (denklem yok, eski kural):
   - 3x3: kilit yok.
   - 4x4 (15.12.2026): yalnızca 2 çapraz köşe kilitli, köşe yakını ve kritik kilit yok (P2 K0 C0 F14, L6–20 sabit).
     5x5 ile aynı anti-transpoze simetrisi geçerlidir. Önceki kural (tarihsel): 4 köşe + kritik kilit 2 → 0 (L6–9 F10, L10–20 F12).

   - 5x5 (14.12.2026): yalnızca 2 çapraz köşe kilitli, denklem kapalı, köşe yakını ve kritik kilit yok (P2 K0 C0 F23, L21–45 sabit).
     Bu iki köşe tahtayı anti-transpoze (sol üst–sağ alt köşegenine göre yansıma) karşı simetrik bıraktığı için ikinci bir görsel çözüm
     vardır; oyun kazanmayı `BoardSymmetry.IsSolvedAny` ile kilitlerle uyumlu bütün simetrilerde kabul eder.

3. **6x6 ve üstü (L46'dan itibaren) — kilit denklemi** (14.12.2026'ya kadar 5x5'i de kapsıyordu; aşağıdaki 5x5 değerleri tarihsel):
   ```
   P = sabit desen sayısı        (5x5: 5, 6x6: 4, 7x7: 5, 8x8: 6)
   A = N² − P                    (desen dışındaki hücreler)
   F = round(A × (s + (1 − s) × t))   serbest hücre, s = 0.75
   E = A − F                     ek kilit
   C = round(E × k)              kritik, k = 0.4
   K = E − C                     köşe yakını
   ```
   - K, boyutun izin verdiği maksimuma (`MaxCornerNeighbors`: 5x5 4, 6x6 4, 7x7 8, 8x8 8) ve **çift sayıya** (simetri) indirilir;
     artan kısım C'ye eklenir.
   - **Tek sayı kuralı** (en son, bütün boyutlarda): C tekse son kritik kilit köşe yakınına eklenir (K + 1, sıradaki köşe yakını
     hücresi); köşe yakını kapasitesi (`MaxCornerNeighbors`) doluysa o hücre serbest kalır (F + 1). Böylece kritik kilitler hep
     180° simetrik çift olur; K tek olabilir (tek bir eşsiz köşe yakını hücresi). Toplam kilit `P + E` (ya da `P + E − 1`).
   - Bant başında (t = 0) F = %75·A, bant sonunda (t = 1) F = A (yalnızca sabit desen kilitli).
   - Bant başı değerleri (varsayılan): 5x5 L21 K3 C2 F15 · 6x6 L46 K4 C4 F24 · 7x7 L66 K7 C4 F33 · 8x8 L86 K8 C6 F44.
     5x5'te K L21–32 boyunca 3, L33–37 0, L38–42 1, L43'ten itibaren 0.
   - F bant içinde ve bant geçişlerinde **hiç azalmaz** (L5 3x3: 9 → L6 4x4: 14 (eskiden 10); L20 4x4: 14 (eskiden 12) → L21: 23 (eskiden 15); L45: 23 (eskiden 20) → L46: 24; L65: 32 → L66: 33; L85: 44 → L86: 44). Self-test kontrol eder.
   - `s` (`FreeRatioStart`) ve `k` (`CriticalShare`) `GeneratorSettings`'ten ayarlanır.

   **Köşe yakını yerleşimi** (K tane, 180° dönme simetrik çiftler halinde, sabit sıra):
   - Çapraz (5x5, 6x6): `(1,1)+(N−2,N−2)`, sonra `(1,N−2)+(N−2,1)`.
   - Yatay+dikey (7x7, 8x8): önce yatay komşular `(0,1)+(N−1,N−2)`, `(0,N−2)+(N−1,1)`, sonra dikey `(1,0)+(N−2,N−1)`, `(1,N−1)+(N−2,0)`.
   - K = 4 ise 4 köşede aynı tip (iki eksende ayna simetrik); K = 2 veya 6 ise 180° simetrik; K tekse son hücre eşsiz.

4. **Kritik kilitler** (renkten bağımsız; v2, bkz. 11): çiftler halinde. Her adımda, 180° simetrik eşi de serbest olan hücreler
   arasından **mevcut kilitlere en uzak** olan (en yakın kilide Öklid mesafesi en büyük) seçilir ve eşiyle birlikte kilitlenir.
   - **Komşuluk kuralı:** kritik kilit başka hiçbir kilide (sabit, köşe yakını, kritik) yatay/dikey komşu olamaz; çapraz komşu olabilir.
     Kuralı sağlayan aday yoksa kural gözetilmeden en uzak hücre seçilir; self-test bunu uyarı olarak raporlar.
   - Eşitlikte row-major sırada ilk hücre.

- Desen tipi, köşe yakını tipi/maksimumu ve denklemsiz boyutların kritik sayıları (şu an hepsi 0) `GeneratorSettings.LockRules` tablosundan (boyut başına bir satır) ayarlanır.
- **En az 2 serbest hücre** garantisi: toplam kilit `Row*Col − 2`'yi aşmaz.

### Renk
- **Karışım Oklab'da:** `Level.GradientColor` 4 köşeyi Oklab'a çevirir, bilinear karıştırır, sRGB'ye döner (gamut dışı kanal kırpılır).
  Oyun ve üretici aynı fonksiyonu kullanır; `Solution` bununla üretilir. Oklab dönüşümleri runtime'da `Assets/Scripts/Oklab.cs`'te.
- **Köşe seçimi (OkLCh):** seeded olarak bir eksen (yatay ya da dikey) **açıklık** ekseni, diğeri **ton** eksenidir.
  - Açıklık ekseni: iki uç arasında L düzenli değişir (aynı uçtaki iki köşe aynı L). Aralık `[0.40, 0.92]` içinde.
  - Ton ekseni: iki uç arasında ton kayar, en fazla `MaxHueSpan` (120°). Aynı uçtaki iki köşe aynı ton.
  - Chroma tek hedef değer (gamut gerektirirse köşe bazında düşürülür).
  - **Çamur yasağı:** orta tonda (`L < 0.80`) chroma `MinCornerChroma`'nın altındaki köşe ve kahverengi/zeytin bölgesindeki
    (ton 40°–115°, `L < 0.65`) köşe reddedilir, aday yeniden örneklenir.
- **Kontrast** (level 1 → 100, 1 → 0.3): açıklık aralığı `lerp(LightnessSpanHard, LightnessSpanEasy, c)` (0.25 → 0.50),
  ton aralığı `lerp(HueSpanHard, HueSpanEasy, c)` (60° → 120°). Kolay level'larda geniş fark ve net sıra, zorlarda dar aralık.
  Grid büyüdükçe komşu adımı eşik altına düşmesin diye aralık, `minPairwiseΔE × (N−1)` kadar gereken minimuma çekilir (üst sınır: ΔL 0.52, Δh 120°).
- **Tarama (self-test):** her satır ve sütunda açıklık ya da ton (OkLCh) tek yönde değişmeli; bozuk satır/sütunlar raporlanır.

---

## 6. Uygulama adımları

### Adım (a) — Veri + üretici çekirdeği → **sonra dur**   [Zorluk: Orta]
1. **`Assets/Scripts/Level.cs`** (yalnızca alan/metot ekleme; dosya ve sınıf adı değişmez → DefaultLevel'ın script GUID'i korunur)
   - Yeni alanlar: `int Seed; int RerollOffset; float Difficulty; List<Color> Solution;` (row-major, row 0 = alt, Row*Col).
   - `public static Color GradientColor(Level l, int row, int col)` — köşelerden bilinear karışım, **Oklab'da** (bkz. 5. Renk); Row veya Col = 1 ise bölme yerine lerp 0 (NaN koruması). Oyun ve üretici aynı fonksiyonu kullanır.
   - **`Assets/Scripts/Oklab.cs`** (yeni, runtime static sınıf): sRGB ↔ Oklab/OkLCh dönüşümleri; `Level` ve üretici kullanır.
2. **`Assets/Scripts/LevelList.cs`** (yeni) — `ScriptableObject { List<Level> Levels; }`
   - **Level seçimi tek yerde:** `public Level GetLevel(int levelNum)`; boş liste → `null`.
   - **L100 sonrası başa dönme yalnızca burada**, açıkça işaretli:
     ```csharp
     // GEÇİCİ: Son level'dan sonra başa dön. Yeni level'lar eklenince burayı değiştir.
     public const bool WrapAfterLast = true;
     ```
     `levelNum > Levels.Count` → `WrapAfterLast` ise `((levelNum - 1) % Count)`, değilse son level.
3. **`Assets/Scripts/Generator/GeneratorSettings.cs`** (yeni ScriptableObject)
   - Boyut tablosu (varsayılan: L1–5 3x3, L6–20 4x4, L21–45 5x5, L46–65 6x6, L66–85 7x7, L86–100 8x8).
   - `LockRules` (boyut başına: sabit desen, köşe yakını tipi + maksimum, denklem kullanımı, denklemsiz boyutlar için kritik start/end; 15.12.2026'dan beri 4x4'te 0 → 0), `FreeRatioStart` (s = 0.75), `CriticalShare` (k = 0.4); bkz. Kilit sistemi.
   - Renk: `contrastStart/End` (100 level boyunca), açıklık/ton aralıkları (kolay/zor), `MaxHueSpan`, chroma, çamur yasağı eşikleri; bkz. Renk.
   - Doğrulama ve arka plan: `minPairwiseDeltaE`, `maxAttempts` (200; v2 Aşama 3a'da kaldırıldı, bkz. 11), açık BG aralığı.
4. **`Assets/Scripts/Generator/ColorSortGenerator.cs`** (yeni, saf C# static sınıf; MonoBehaviour ve AssetDatabase yok)
   - `void Fill(Level target, int levelIndex, int baseSeed, GeneratorSettings s)` — `RerollOffset` target'tan okunur.
   - Seed: deterministik integer hash(baseSeed, levelIndex, rerollOffset) (`string.GetHashCode` değil) → `new System.Random(seed)`; kullanılan seed `Level.Seed`'e yazılır. Aynı girdi = aynı level.
   - **Köşe renkleri:** OkLCh'de seeded örnekleme; bir eksen açıklık, diğer eksen ton (bkz. 5. Renk). Gamma proje → `Color` sRGB kabul edilir.
   - **Doğrulama döngüsü:** `minPairwiseΔE ≥ eşik` (hiçbir iki hücre aynı görünmez). Başarısızsa deneme artar; `maxAttempts` aşılırsa en iyi aday + Console uyarısı. (v2: deterministik tarama, bkz. 11 Aşama 3a.)
   - **Kilitli hücreler:** sabit desen + (5x5+ için denklemle) köşe yakını + kritik kilitler (bkz. 5. Kilit sistemi).
   - `public static LockPlan GetLockPlan(int levelNumber, GeneratorSettings s)` — P, K, C, F sayıları (renkten bağımsız). **En az 2 serbest hücre** garantisi. `LockedCells` = Vector2Int(**row, col**), sıralı.
   - `public static HashSet<Vector2Int> PatternCells(int size, int levelNumber, GeneratorSettings s)` — sabit desen + köşe yakını (renkten bağımsız kısım); self-test için.
   - **Background:** açık nötr (seeded hafif ton).
   - `Solution` = `GradientColor` ile doldurulur. `Difficulty` = serbest hücre sayısı ve minΔE'den normalize, yalnızca bilgi.
   - `public static float MinPairwiseDeltaE(Level l)` — sahne bilgi metni ve Validate için.
5. **`Assets/Editor/GeneratorSelfTest.cs`** — menü `Tools/ColorSort/Run Generator Self-Test`: seed 12345 iki kez aynı sonuç; `Solution.Count == Row*Col`; eşik ihlali yok; 3x3'te kilit yok; desen 180° dönme simetrik; kilit sayıları (P, K, C) = plan; F bant içinde ve geçişlerde azalmıyor; varsayılan ayarlarda bant başı/sonu sayıları spesifikasyonla aynı; en az 2 serbest hücre; satır/sütun tek yön taraması; köşelerde çamur yok. Level başına tablo (L, boyut, P, K, C, F, minΔE) Console'a yazılır.

### Adım (b) — Generator sahnesi → **sonra dur**   [Zorluk: Orta]
**Sahne: `Assets/Scenes/LevelGenerator.unity`** (Build Settings'e **eklenmez**)
- Ortografik kamera.
- Canvas ve butonlar: **Generate All**, **◀**, **▶**, **Reroll**, **Validate**, **Save**.
- Bilgi metni (TMP): level no, grid boyutu, kilit sayısı, min ΔE.

**Script: `Assets/Scripts/Generator/LevelGeneratorScene.cs`** (MonoBehaviour, Play modunda çalışır)
- Referanslar: `GeneratorSettings`, `LevelList`, `Cell` prefab, `GridParent`, Base Seed, Level Count (100).
- Yalnızca `ColorSortGenerator.Fill(...)` ve `ColorSortGenerator.MinPairwiseDeltaE(...)` çağırır; kendi içinde üretim mantığı yoktur.
- **Önizleme gerçek Cell prefab'larıyla:**
  - Çözülmüş hal: her hücre `Cell.Init(Level.GradientColor(level, row, col), col, row)` ile oluşturulur; arka plan `Camera.backgroundColor`.
  - Grid kameraya sığacak şekilde ölçeklenip ortalanır.
  - Kilitli hücrelere yalnızca bu sahnede küçük bir nokta sprite'ı (child obje) eklenir; `Cell.prefab` değişmez.
- **Generate All:** bellekte üretir (`ScriptableObject.CreateInstance`); kayıtlı asset'lerdeki `RerollOffset` değerlerini okur.
- **◀ ▶:** önceki/sonraki level.
- **Reroll:** gösterilen level'ın `RerollOffset`'ini 1 artırıp yeniden üretir.
- **Validate:** her level için `Solution` == `GradientColor` ve self-test'le aynı ölçüt (minΔE ≥ taban `GetMinDeltaEFloor(N)`, gamut, çamur, arka plan; bkz. Aşama 0 çerçeve renkleri); sonuç ekrana ve Console'a.
- **Save** (`#if UNITY_EDITOR` içinde, AssetDatabase):
  - `Assets/Levels/Level_001..100.asset` (3 haneli → isim çakışması yok).
  - Dosya varsa önce `EditorUtility.DisplayDialog` ile onay; sonra var olan asset yüklenip `EditorUtility.CopySerialized` ile üzerine yazılır (GUID ve LevelList referansları korunur).
  - `LevelList` güncellenir (`Assets/Levels/LevelList.asset`, yoksa oluşturulur); `SetDirty` + `SaveAssets`.

### Adım (c) — `GameManager` ve grid ölçekleme → **sonra dur**   [Zorluk: Orta-Yüksek]
**`Assets/Scripts/GameManager.cs`** (`Cell.cs` değişmez)
1. **Level yükleme:** `[SerializeField] LevelList _levelList;` → `Start`'ta `_levelList.GetLevel(levelNum)`; liste boş/atanmamışsa `_currentlevelData` (DefaultLevel) yedek. `Rows/Cols` bundan sonra atanır. Wrap mantığı GameManager'da tekrar edilmez.
2. **Çözüm:** `SpawnCells` inline Lerp yerine `Level.GradientColor(...)` (davranış aynı).
3. **Grid ölçekleme (3x3 – 8x8, Safe Area'ya sığan, ortalı):**
   - Sahnede `SafeArea` altına UI `GridArea` RectTransform (stretch; üst ≈ -352 HUD altı, alt ≈ 272 buton üstü, yanlarda ~40). GameManager'a `[SerializeField] RectTransform _gridArea; [SerializeField] float _padding = 0.05f;`.
   - `LayoutGrid()`: `Canvas.ForceUpdateCanvases()` → `_gridArea.GetWorldCorners()` (Canvas Screen Space – Camera, aynı ortografik kamera → doğrudan dünya koordinatı; ekran dönüşümü gerekmez).
   - `cellSize = min(w / Cols, h / Rows) * (1 - _padding)`; `_gridParent.localScale = Vector3.one * cellSize`; `_gridParent.position = center - new Vector3((Cols-1)/2f, (Rows-1)/2f) * cellSize` (z korunur).
   - `_gridArea` atanmamışsa eski sabit konum/ölçek (geri uyum).
   - Ekran / safe area değişince yeniden yerleşim; **sürükleme sırasında ertelenir**.
4. **Sürükleme:** `selectedCell.SelectedMove(offset / _gridParent.localScale.x)` — Cell.cs'e dokunmadan ölçek düzeltmesi. MouseUp'taki `localPosition + 0.5` → (row, col) hesabı local uzayda olduğu için doğru kalır.
5. Sahne değişiklikleri (`GridArea` objesi, `_levelList`/`_gridArea` bağlantıları) YAML elle değil, Unity Editor / MCP üzerinden yapılır.

### Bilinçli olarak yapılmayanlar (minimal)
- Grid-X'e dokunulmuyor; genel çoklu-oyun generator framework'ü yok; runtime üretim yok; JSON yok.
- Shuffle ve Best mantığı değişmiyor; L1 öğretici ipucu ayrı iş; dikdörtgen grid yok; HUD renk mantığı yok.

---

## 7. Doğrulama
- **(a) sonrası:** derleme hatası yok; `Tools/ColorSort/Run Generator Self-Test` geçiyor (seed 12345 → aynı level iki kez; `Solution.Count == Row*Col`; minΔE eşik altında level yok); DefaultLevel Inspector'da bozulmadan açılıyor.
- **(b) sonrası:** LevelGenerator sahnesi Play modunda önizleme Gameplay'deki hücrelerle aynı görünüyor, kilitli hücreler işaretli; bilgi metni doğru; Build Settings'te yalnızca Gameplay var; Generate All iki kez → aynı sonuç; L1–5 = 3x3 kilitsiz, L100 = 8x8; reroll yapılan level'lar Generate All tekrar çalışınca korunuyor; Save → `Assets/Levels/Level_001..100.asset` + `LevelList` dolu; ikinci Save'de `.meta` (GUID) değişikliği yok.
- **(c) sonrası:** Play mode, farklı en-boy oranlarında (Game view: 9:16, 9:19.5, iPad 3:4) ve Device Simulator'da çentikli cihazla:
  - `PlayerPrefs` "Level"=1 → 3x3 ortalı ve dengeli; "Level"=90 → 8x8 Safe Area içinde, HUD/butonla çakışmıyor.
  - Sürükleme her boyutta parmağı takip ediyor; kilitli hücreler sürüklenemiyor.
  - Kazanınca sonraki level yükleniyor; "Level"=101 → Level 1 içeriği (`LevelList.WrapAfterLast`).
  - `_levelList` boşken DefaultLevel ile eski davranış.

---

## 8. Karar gerekçeleri
- **3x3 kilitsiz:** Küçük grid, öğretici aşama; çözüm başta gösterildiği için kilide gerek yok, oyuncu kuralı serbestçe öğrenir.
- **Boyut tablosu (3x3 L1–5, 4x4 L6–20, 5x5 L21–45, 6x6 L46–65, 7x7 L66–85, 8x8 L86–100):** Oyunun başı bilinçli olarak
  kolay ve uzun tutuldu; mobil oyuncuyu ilk level'larda kaybetmemek için zorluk yavaş açılır.
- **Tam lineer değil:** Küçük grid'ler serbest hücre sayısını doğal olarak sınırlar (3x3'te en fazla 9). Hedef, 100 level boyunca
  tek bir doğru değil; her bant içinde düzgün ve **hiç azalmayan** serbest hücre artışı.
- **Kilit denklemi, s = 0.75:** Bant başında desen dışı hücrelerin %75'i serbest; bu değer, bant geçişlerinde serbest hücre
  sayısı azalmasın diye seçildi (L20→21: 12→15, L45→46: 20→24, L65→66: 32→33, L85→86: 44→44; 4x4/5x5 değerleri tarihsel, 4x4 ve 5x5 artık denklemsiz: L20→21 14→23, L45→46 23→24). **k = 0.4:** ek kilitlerin
  %40'ı kritik; kalanı öngörülebilir köşe yakını kilitlere gider.
- **Sabit desenler:** Oyuncu kilitleri öngörebilsin, level'lar rastgele görünmesin; simetri de düzenli görünüm sağlar.
- **Kritik kilit = kilitlere en uzak hücre + 180° simetrik eşi (v2, bkz. 11):** Renk v2'de her hücrenin en yakın komşu ΔE'si
  eşit olduğu için "birbirine en çok benzeyen hücreler" artık ayırt edici değil (eski "en düşük ΔE" kuralı açgözlü seçimde
  kritik kilitleri tek bölgede kümeliyordu, bkz. 9 madde 6). Kritik kilit artık renkten bağımsız: kilitleri grid'e dengeli
  dağıtır, oyuncuya kilitsiz kalan geniş bölgelerde yön gösterir; simetri desenle aynı düzenli görünümü verir. Kritik kilit başka
  kilide yatay/dikey komşu olmaz ki her kilit kendi bölgesinde bilgi versin.
- **Oklab karışımı:** RGB karışımı zıt renkler arasında çamur/gri ara tonlar üretiyordu; Oklab algısal olarak düzgün ve doygun geçiş verir.
- **Köşe yapısı (bir eksen açıklık, bir eksen ton ≤ 120°):** Kolay gradyan, sırası okunabilen gradyandır. Açıklık bir yönde,
  ton diğer yönde tek yönlü değişince her hücrenin yeri tahmin edilebilir; 120° üstü ton kayması sırayı belirsizleştirir.
- **7x7/8x8'de kontrast sınırda:** Komşu hücrelerin minΔE eşiğinin (3.0) üstünde kalması için ton farkı 120° sınırına,
  açıklık farkı ~0.30'a dayanır; renk aralığı daha fazla daraltılamaz. Bu boyutlarda zorluk renkten değil kilit denkleminden
  (serbest hücre sayısı) gelir.

## 9. Bulunan sorunlar ve gözlemler

Her madde: **Görülen** · **Nasıl fark edildi** · **Sebep** · **Durum** · (çözüldüyse) **Çözüm**.

### Çözülenler

**1. 3x3 renkleri kötüydü**
- Görülen: Köşeler birbiriyle uyumsuzdu (soluk pembe, turkuaz, mavi, kahverengi); ortadaki hücreler gri-mavi çamurdu.
- Nasıl fark edildi: Ekran görüntüsüyle.
- Sebep: Renkler RGB'de karıştırılıyordu ve köşeler birbirinden bağımsız, rastgele seçiliyordu.
- Durum: **Çözüldü**.
- Çözüm: Oklab karışımı (`Level.GradientColor`) + köşe kuralları: bir eksen açıklık, bir eksen ton (≤ 120°), çamur reddi (bkz. 5. Renk).

**2. Kilit sayısı bant içinde ani sıçrıyordu**
- Görülen: Kilit oranı bir level'dan diğerine birden değişiyordu (ör. L55 → L56: %28 → %14).
- Nasıl fark edildi: Self-test'in level başına kilit tablosundan.
- Sebep: Köşe yakını kilitler 4'erli gruplar halinde kalkıyordu.
- Durum: **Çözüldü**.
- Çözüm: Kilit denklemi (s = 0.75, k = 0.4); serbest hücre sayısı bant içinde ve geçişlerde azalmıyor (bkz. 5. Kilit sistemi).

**3. Kilitler rastgele yerlerdeydi**
- Görülen: Kilitli hücrelerin yeri bir düzen izlemiyordu; oyuncu neden orada olduklarını anlamlandıramıyordu.
- Nasıl fark edildi: Generator sahnesinde gözle.
- Sebep: Ek kilitler rastgele/simetrik desenle seçiliyordu.
- Durum: **Çözüldü**.
- Çözüm: Boyuta göre sabit desenler + köşe yakını çiftler + en küçük ΔE'ye göre kritik kilitler.

**4. Alata font atlası her çalıştırmada değişiyordu**
- Görülen: Alata font asset'i, her Play'den sonra git'te değişmiş görünüyordu.
- Nasıl fark edildi: `git status` ile.
- Sebep: TMP dinamik atlası, kullanılan karakterleri çalışma anında ekliyordu.
- Durum: **Çözüldü**.
- Çözüm: Kullanılan karakterler atlasa eklendi ve commit'lendi.

### Açık

**5. Gradyan hep soldan sağa görünüyor**
- Görülen: Gradyan tek yönlü (soldan sağa) algılanıyor. Açıklık ekseni baskın; doygunluk düşünce ton ekseni zayıf kalıyor.
- Nasıl fark edildi: Gözle. Self-test ve satır/sütun taraması bunu yakalamadı: ikisi de yalnızca tek yönlü değişimi ve minΔE'yi ölçüyor, eksenler arasındaki dengeyi ölçmüyor.
- Ölçüm (100 kayıtlı level, Oklab ΔE): Açıklık ekseni 46 level'da yatay, 54'ünde dikey; yani her zaman yatay değil. Asıl sorun
  dengesizlik: güçlü eksenin ortalama komşu adımı zayıf eksenin ortanca **2.36 katı**. Oran 100 level'ın tamamında 1.4'ün üstünde
  (L1 2.89, L96 1.45). Köşelerdeki en düşük chroma 0.04–0.07.
- Sebep: Ton ekseni sabit chroma üzerinde bir yay; 120° sınırında bile ΔE'si açıklık ekseninin gerisinde kalıyor.
- Durum: **Açık** → çözümü **11. Renk sistemi v2** planında.
- Planlanan çözüm: Merkez renk + Oklab'da birbirine dik iki yön vektörü (köşeler = merkez ± v1/2 ± v2/2)
  + yönelim çeşitliliği (düz / çapraz). Bu modelde her hücrenin en yakın komşu ΔE'si eşit olur; bu yüzden kritik kilit
  kuralı da değişiyor (bkz. madde 6).

**6. Kritik kilitler renklerin sıkıştığı bölgede kümelenebiliyor**
- Görülen: L86'da 6 kritik kilidin 5'i üst iki satırda (row 6–7). Köşe yakını kilitlerle birlikte sol üst köşede yoğun bir blok oluşuyor.
- Nasıl fark edildi: Generator sahnesinde gözle; asset'teki `LockedCells` ile doğrulandı.
- Sebep: Açgözlü seçim, en küçük ΔE'nin olduğu bölgeyi (ton ekseninin sıkıştığı taraf) art arda seçiyor.
- Durum: **Açık** → 11. Renk sistemi v2'de kural değişiyor: kritik kilit = mevcut kilitlere en uzak serbest hücre + 180° simetrik eşi.

**7. Next ile sahne yeniden yüklenince DOTween uyarıları çıkabilir**
- Görülen: Sahne yeniden yüklenirken DOTween "target destroyed" uyarıları (safe mode yakalıyor).
- Nasıl fark edildi: (c) testinde, Console'da. Uyarılar, Play'e basılmadan sahne yeniden yüklendiğinde (Play butonunun sonsuz tween'i
  açıkken) görüldü; normal Next akışında çıkıp çıkmadığı doğrulanmadı.
- Sebep: Tween'ler hedef objeye `SetLink` ile bağlı değil; obje yok olunca tween yaşamaya devam ediyor.
- Durum: **Açık**. Elle oynanarak doğrulanacak; gerekirse tween'lere `SetLink(gameObject)` eklenecek.

**8. Gerçek girdi ve diğer ekran oranları test edilmedi**
- Görülen: (c) testinde sürükleme ve kazanma, `GameManager`'ın kullandığı aynı çağrı ve hesapla doğrulandı; gerçek parmak/fare girdisi kullanılmadı.
  Yalnızca 1125x2436 ekran oranı denendi.
- Nasıl fark edildi: Test kapsamı gözden geçirilirken.
- Sebep: Unity MCP eski Input API'sine sahte dokunma gönderemiyor.
- Durum: **Açık**. Elle oynanacak; iPad 3:4, 9:16 ve çentikli cihaz (Device Simulator) denenecek.

**9. Oyuncu hangi hücrenin doğru yerde olduğunu göremiyor**
- Görülen: Oyun sırasında doğru yerdeki hücreler belli değil; oyuncu yalnızca bitince anlıyor.
- Nasıl fark edildi: Oynarken gözle.
- Sebep: Mevcut tasarımda doğru hücre geri bildirimi yok.
- Durum: **Açık**. Tasarım kararı bekliyor (ipucu butonu / çözüme göz atma / doğru hücre işareti).

**10. 100 level'ın tekrara düşme riski**
- Görülen: 100 level aynı renk yapısını kullanıyor (bir eksen açıklık, bir eksen ton).
- Nasıl fark edildi: Generator sahnesinde level'lar arasında gezerken.
- Sebep: Tek bir köşe modeli var; ton ailesi ve yönelim için çeşitlilik kuralı yok.
- Durum: **Açık** → 11. Renk sistemi v2: ton ailesi altın açıyla (level numarasından), yönelim seed'den; genel bakış ekranıyla gözle kontrol.

### Bilinen sınırlar

**11. 7x7/8x8'de kontrast parametresi etkisiz**
- Görülen: Kontrast eğrisini değiştirmek büyük gridlerde renkleri değiştirmiyor.
- Sebep: Komşu adım minΔE eşiğinin (3.0) altına düşmesin diye aralık gereken minimuma çekiliyor; renkler zaten eşik sınırında.
- Durum: **Bilinen sınır**. Bu boyutlarda zorluk kilit denkleminden (serbest hücre sayısı) geliyor (bkz. 8. Karar gerekçeleri).

**12. Açık uçta doygunluk düşüyor**
- Görülen: Açık mavi ve pembe köşeler beklenenden soluk.
- Sebep: sRGB gamutu yüksek açıklıkta bu tonlar için yüksek chroma'ya izin vermiyor; `FromOklchInGamut` chroma'yı düşürüyor.
- Durum: **Bilinen sınır**.

**13. 3x3'te kilit yok; oyuncu gradyanı ayna simetriğiyle kurabilir**
- Görülen: Kilit olmadığı için ayna görüntüsü (ör. soldan sağa ters) dizilim de "düzgün gradyan" gibi görünür.
- Sebep: Bilinçli karar (3x3 öğretici, kilitsiz).
- Durum: **Bilinen sınır**. Çözüm başta gösterildiği için risk düşük kabul edildi.

### Genel ders
Sayısal testler (minΔE, satır/sütun taraması) geçse bile görsel sorunlar kalabiliyor; testler yalnızca ölçtükleri şeyi yakalıyor.
Renk kalitesi gözle değerlendirilmeli → 100 level'ı tek ekranda gösteren **genel bakış ekranı** planlandı.

## 10. Yapılacaklar
- [ ] **L1 öğretici ipucu** (ayrı iş; bu plana dahil değil).
- [ ] **Şirket adı / package name / bundle ID** belirlenip Player Settings'e girilecek.
- [ ] **Keystore** (Android imzalama) oluşturulup güvenli yerde saklanacak.
- [ ] **Web template ölçekleme** (WebGL sayfasında oyun alanının doğru ölçeklenmesi).
- [ ] Gelecekte **genel (çok oyunlu) generator altyapısı**: şimdilik bilinçli olarak yok (bkz. Bilinçli olarak yapılmayanlar).
- [ ] **100 level'ın gözle kontrolü:** renk/desen olarak tekrara düşüp düşmediğine bakılacak.

## 11. Renk sistemi v2 — plan (onaylandı 2026-12-09)

Amaç: 9. bölümdeki madde 5 (tek yönlü gradyan), 6 (kritik kilit kümelenmesi) ve 10 (tekrar riski). **Her aşamadan sonra durulup
onay beklenir.** `Level` asset biçimi, `Level.GradientColor` ve oyun (`GameManager`) **değişmez**: köşeler paralelkenar olunca
Oklab bilinear karışımı tam doğrusal olur → `hücre = merkez + (x−½)·a + (y−½)·b`.

### Kararlar
| Konu | Karar |
|---|---|
| Model | Merkez renk + Oklab'da dik iki vektör: açıklık `u_L` (yalnızca L) ve ton `u_h` (merkezde ab düzlemine teğet → gri noktadan geçmez, tek yönlü değişim korunur). Köşeler = merkez ± a/2 ± b/2 |
| Aile | Yalnızca **açıklık + ton** |
| Yönelim | **Düz:** a, b = {u_L, u_h} (hangisi yatay × iki işaret = 8 varyasyon). **Çapraz:** a = (u_L+u_h)/√2, b = (u_L−u_h)/√2. 3x3 ve 4x4 hep düz; çapraz olasılığı L21'den artar: `p = lerp(0.10, 0.50, (L−21)/79)`, seçimi seed yapar |
| 3x3 (L1–5) | Üretilir, sabit kurallı: düz, en yüksek kontrast, açıklık dikey (aşağı koyu, yukarı açık) |
| Ton ailesi | Altın açı: `h = h0 + L·137.5°` + seeded sapma ±15°. Önceki level'a bakılmaz → reroll yalnızca o level'ı değiştirir. Sapma kalır: reroll'un tonu da değiştirebilmesi için (sapma olmasa ton yalnızca level numarasına bağlı olurdu) |
| Algısal denge | `LightnessWeight` w (varsayılan 0.8): `|u_L| = w·|u_h|` (aynı ΔE'de açıklık farkı daha belirgin göründüğü için). Genel bakışta gözle ayarlanır |
| Kontrast | `|u_h| = max(kontrast eğrisi, eşik × (N−1) / w)`; büyük gridlerde alt sınıra yapışır (bilinen sınır, madde 11) |
| Merkez | L 0.45–0.85 (Aşama 3b; önce 0.55–0.72), chroma 0.10–0.14. Izgara adımı eski aralıktaki gibi ≈ 0.025 (17 × 5); tarama her ton için en iyi merkezi kendisi seçer. Gerekçe: sRGB gamut'unun en geniş olduğu açıklık tona göre değişir (sarı/yeşil açıkta, mavi/mor koyuda); dar aralık bazı tonlarda gamut ve çamur (40°–115°'de L < 0.65) yüzünden geçen aday bırakmıyordu |
| Gamut | **Bütün hücreler** sRGB içinde olmalı (kırpma yok; gamut Oklab'da dışbükey değil, yalnızca köşe yetmez). Arama deterministik (Aşama 3a): önce ham ton + seeded sapmada, geçen yoksa ham ton ±30° (5° adım) genişlemede; her tonda merkez açıklığı × chroma sabit ızgarada (8 × 5) taranır. Bütün kuralları geçenlerden **hedef tona (ham ton + seeded sapma) en yakın** olan seçilir; eşitlikte **merkez chroma en yüksek**, o da eşitse **gamut payı** (doğrusal RGB kanallarının [0,1] sınırına en küçük uzaklığı) en büyük (Aşama 3c; 3b'de eşitlikte doğrudan gamut payı, 3a'da yalnızca gamut payı). Gerekçe: gamut payına göre seçim tonu pencerenin ±30° kenarına itiyor, altın açı düzenini bozuyordu (Aşama 3a bulgusu); aynı tondaki L × C adayları arasında gamut payı en büyük olan hep en düşük chroma olduğu için 3b'de 100 level'ın 85'i merkez C = 0.10'a (alt sınır) yığılıyordu, 3x3–5x5'in hepsi (Aşama 3b bağımsız test bulgusu). Chroma aralığını aşağı genişletmek (V1/V3 ayar deneyi) bunu çözmüyor: eşitlik yine en düşük chroma'yı seçtiği için 87–88 level C = 0.06'ya iner, her yer soluklaşır; bu yüzden normal aşamalarda aralık 0.10–0.14 kalır, eşitlik kuralı değişir. Hiç geçen yoksa **esnek minΔE** (aşağıda). Seed yalnızca yönelimi, sapmayı ve arka planı belirler |
| Esnek minΔE | **Gamut ve çamur kesin kural**: ihlal eden aday asla seçilmez (arka plan da kesin). Hiç aday geçmezse ton penceresindeki (hedef ton + ham ton ±`FlexHueWindow` = **±45°**, 5° adım) her ton ve merkez (açıklık normal ızgara, chroma **`FlexChromaMin` = 0.065 – 0.14**, 0.015 adım) için `|u_h|` (ve `|u_L| = w·|u_h|`) gamut, çamur ve arka plan geçene kadar küçültülür (ikili arama). minΔE'si **tabana ulaşanlardan merkez chroma'sı en yüksek** aday seçilir, eşitlikte hedef tona en yakın, sonra minΔE en yüksek (Aşama 3c). Hiçbiri tabana ulaşamazsa minΔE'si en yüksek aday, eşitlikte hedef tona en yakın (3b davranışı). Gerekçe: deney V3 (pencere ±45°, chroma 0.06–0.14) taban altını 21 → 0'a indirdi, ama aynı genişletme her aşamada uygulanınca bütün level'lar soluklaştı; genişletme yalnızca zor (esnek) level'lara verilir ve orada da tabanı sağlayan en canlı aday seçilir, düşük chroma yalnızca gerektiğinde kullanılır. Alt sınır 0.065: tam 0.06 = `MinCellChroma` sRGB'ye yazılıp geri okununca 0.0599 olup çamur sayılıyordu (deney V1/V3). **Taban** grid boyutuna bağlı: N ≤ 5 → 3.0 (`MinPairwiseDeltaE`), 8x8 → 2.5 (`MinDeltaEFloorLarge`), arada doğrusal (6x6 ≈ 2.83, 7x7 ≈ 2.67). Hedef eşik (`|u_h|` formülündeki) 3.0 kalır. Taban da sağlanamazsa en iyi aday uyarıyla alınır, self-test hata verir. Gerekçe: gamut dışı renk kırpılınca gradyan bozulur, çamur oyunu çirkinleştirir; minΔE'deki küçük kayıp (JND ≈ 2) büyük gridlerde kabul edilebilir |
| Çamur | Kurallar (orta tonda düşük chroma, kahverengi/zeytin) köşelere değil **bütün hücrelere** uygulanır |
| Renk körlüğü | Renk körlüğü bu sürümde hesaba katılmıyor; gerekirse ayrı erişilebilirlik konusu. (Aşama 2'de kaldırıldı: `CvdThresholdRatio`, `Oklab.SimulateCvd`, üretimdeki kontrol.) |
| Arka plan | Her hücrenin arka plana ΔE'si ≥ `MinBackgroundDeltaE` (varsayılan 6); değilse merkez açıklığı aşağı kaydırılır |
| Kritik kilit | Sayılar kilit denkleminden. Yer: mevcut kilitlere en uzak serbest hücre (en yakın kilide Öklid mesafesi en büyük) + 180° simetrik eşi. Eşitlikte row-major ilk |
| Komşuluk | Kritik kilit başka hiçbir kilide (sabit, köşe yakını, kritik) **yatay/dikey komşu olamaz**; çapraz komşu olabilir. Sağlanamazsa kural gözetilmeden en uzak hücre seçilir ve self-test uyarı verir |
| Tek sayı | Kritik kilit sayısı tekse son kilit **köşe yakınına** eklenir (K + 1); köşe yakını kapasitesi doluysa serbest kalır (F + 1). **Merkeze yakın hücreye konmaz.** Gerekçe: 5x5/7x7'de merkez sabit kilitli; merkeze yakın bir kilit merkeze yatay/dikey komşu düşer ve komşuluk kuralıyla çatışır. (Eski "merkeze en yakın serbest hücre" kuralı kaldırıldı.) |
| Reroll | Bütün kayıtlı `RerollOffset` değerleri sıfırlanır (tek seferlik menü) |
| Eski ayarlar | `LightnessSpan*`, `HueSpan*`, `MaxHueSpan`, `CornerChroma`, `SpanMargin`, `MinCornerChroma` kaldırılır; artık kullanılmayan `LightnessRange` de kaldırılır (yerine `CenterLightness`). Çamur eşikleri kalır; düşük chroma eşiği bütün hücrelere uygulandığı için `MinCellChroma` adıyla |

### Ölçütler
1. Yatay/dikey ortalama komşu adım ΔE oranı 0.7–1.4.
2. minΔE ≥ taban (`GetMinDeltaEFloor(N)`; hedef `MinPairwiseDeltaE`). Tabanın üstünde ama hedefin altında kalanlar hata değil, bilgi satırı (Aşama 3b).
3. Bütün hücrelerde çamur yok.
4. Bütün hücreler sRGB içinde (kırpma yok).
5. Her satır ve sütunda açıklık ya da ton tek yönde değişiyor.
6. Ardışık level'larda ton ailesi ve yönelim çeşitliliği.
7. Zorluk ayarlanabilir (kontrast eğrisi + çapraz oranı + kilit denklemi).
8. Hücre–arka plan ΔE ≥ eşik (`MinBackgroundDeltaE`).

### Aşamalar
**Aşama 0 — Genel bakış ekranı** (renk koduna dokunulmaz) — ✅ tamamlandı (2026-12-09): 100 level'ın hepsi eşik içinde; "önce" görüntüsü `Docs/images/overview_before.png`
- `LevelGeneratorScene`'e "Genel Bakış" düğmesi: 100 level 10×10 küçük resim (level başına point-filter Texture2D + RawImage),
  kilitli hücreler nokta olarak işaretli.
- Küçük resme tıklayınca o level normal önizlemede açılır.
- Çerçeve (Validate ile aynı kontrol, ölçüt self-test'le aynı; 2026-12-10'dan beri):
  - **kırmızı** = self-test hatası: minΔE < taban (`GetMinDeltaEFloor(N)`), gamut dışı hücre, çamur hücre ya da arka plan ΔE < `MinBackgroundDeltaE`;
  - **sarı** = bilgi, hata değil: taban ≤ minΔE < hedef (`MinPairwiseDeltaE`);
  - **çerçevesiz** = hedef ve üstü.
  - Önceden kırmızı sabit hedefe (3.0) bakıyordu; bu yüzden ~30 level kırmızı görünürken self-test 1 hata veriyordu.
  - Gamut bilgisi `Fill`'den gelir (asset'e yazılmaz): Generate All/Reroll ile üretilenlerde bilinir, kayıttan yüklenen level'larda gamut kontrol edilmez (çamur, arka plan ve minΔE renklerden hesaplanır).
  - Üst yazı: kırmızı ve sarı sayıları; level listeleri Console'a yazılır.
- Kaynak: Generate All yapıldıysa bellekteki level'lar, yapılmadıysa `LevelList` (kopyaları belleğe alınır).
- "Önce" ekran görüntüsü: `Docs/images/overview_before.png` (Aşama 3'te `overview_after.png` ile yan yana).

**Aşama 1 — Renk modeli ve kritik kilitler**
- `Oklab.cs`: gamut kontrolü (protan/deutan simülasyonu da eklenmişti; Aşama 2'de kaldırıldı). `GeneratorSettings.cs`: yeni alanlar, eskiler kaldırılır.
- `ColorSortGenerator.cs`: `SampleCorners` → merkez + vektör modeli, bütün hücre kontrolleri; `AddCriticalCells` → en uzak + simetrik çift.
- `Tools/ColorSort/Reset Reroll Offsets` (tek seferlik). Asset'ler bu aşamada kaydedilmez.

**Aşama 2 — Ölçütler ve self-test** — ✅ tamamlandı (2026-12-10); yalnızca ölçüm, `GeneratorSettings` değerleri değişmedi
- Renk körlüğü kuralı kaldırıldı (bkz. Kararlar).
- Self-test'e eklenen ölçütler (her ihlal hata sayılır):
  - **Adım oranı:** yatay komşu adımların ortalama Oklab ΔE'si / dikey ortalaması, 0.7–1.4.
  - **Tek yön:** her satır ve sütunda açıklık ya da ton tek yönde (mevcut tarama).
  - **Çamur ve arka plan:** köşelerde değil bütün hücrelerde; arka plan ΔE ≥ `MinBackgroundDeltaE`.
  - **Gamut:** generator'ın seçtiği adayda gamut dışı hücre (kırpmadan önce) var mı.
  - **Çeşitlilik:** ardışık level'larda son ton farkı ≥ 30°; aynı yönelim (düz/çapraz, yatay/dikey, işaretler) en fazla
    2 level üst üste (3x3 hariç, yönelimi kural gereği sabit).
  - **Reroll yalıtımı:** L10'un `RerollOffset`'i değişince L9 ve L11 aynı, L10 farklı.
- Generator, seçtiği adayın bilgisini (`ColorSortGenerator.ColorInfo`: yönelim, son ton, merkez L/C, |u_h|, ihlaller)
  `Fill(..., out info)` ile verir; asset'e yazılmaz.
- **Level başına döküm:** başlangıçta aşama döküm dosyasına, Aşama 3c'den itibaren sabit `Docs/selftest_v2_son.md` dosyasına yazılır (her self-test çalıştırmasında yeniden yazılır; aynısı konsolda).
  Her level için yönelim, son ton, merkez L/C, geçmeyen kurallar, minΔE, adım oranı, hedef |u_h| ve o tonda sığan en büyük
  |u_h|; ayrıca grid boyutuna ve 30°'lik ton dilimlerine göre kural başına hata tabloları.
- Planda olup bu aşamada eklenmeyen ölçütler (3x3 kuralı, 3x3/4x4 düz, çapraz oranı, kritik kilit simetrisi) Aşama 3a'da eklendi.

**Aşama 3a — Ton dağılımı ve arama (hata ayıklama)** — ✅ (2026-12-10); `GeneratorSettings` değerleri değişmedi
- **Ton dağılımı:** Altın açı ham tonu (`HueOrigin + L·137.5°`, sapmasız) 30°'lik dilimlerde düzgün (8–10 level/dilim);
  **hata yok, formül değişmedi.** 137.507764° ile histogram aynı (100 level'da fark < 1°). Son tondaki yığılma
  (ör. 180–210° 20 level, 210–240° 1) aramadan geliyor: (1) genişleme aşamasında geçen adayların çoğu tam ±30° sınırında
  seçiliyor (gamut payı en büyük ton pencerenin dışında kalıyor); (2) geçen aday yoksa "en iyi aday" sıralaması ihlal
  sayısına baktığı için yalnızca çamur ihlali olan tonu (60–90°) gamut + minΔE ihlali olana tercih ediyor. Raporlandı, değiştirilmedi.
- **Arama:** 200 rastgele deneme yerine deterministik tarama (bkz. Kararlar → Gamut). `MaxAttempts` alanı kaldırıldı
  (kullanılmıyor). `Oklab.GamutMargin` eklendi. Merkez L/C artık seed'den gelmiyor; reroll yalıtımı korunuyor (self-test).
- **Eklenen ölçütler:** 3x3 kuralı (düz, açıklık dikey, alt koyu üst açık, |u_h| = `HueVectorEasy`), 3x3/4x4 hep düz,
  çapraz oranı eğriye yakın (`DiagonalFromLevel`'dan itibaren iki yarıda gözlenen çapraz sayısı Σp ± 2σ içinde),
  kritik kilitler 180° simetrik çift.
- Döküm: her level için ham ton, sapma, son ton, aşama (seeded / ±30° / aday yok); ham ve son ton histogramları;
  gamut hataları **fiziksel** (o tonda ince ızgarada sığan en büyük |u_h| < hedef) ve **arama** (sığan ≥ hedef) diye ayrılır.
  Döküm: güncel çıktı `Docs/selftest_v2_son.md` dosyasına yazılır (eski ara aşama dökümü git geçmişinde tutulur).

**Aşama 3b — Merkez aralığı, seçim ve esnek minΔE (tasarım)** — ✅ (2026-12-10)
- Üç karar (gerekçeleri Kararlar tablosunda): `CenterLightness` 0.55–0.72 → **0.45–0.85** (adım ≈ 0.025); geçen adaylardan
  **hedef tona en yakın** (eşitlikte gamut payı); hiç geçen yoksa **esnek minΔE** (gamut/çamur kesin, `|u_h|` küçültülür,
  boyuta bağlı taban; yeni ayar `MinDeltaEFloorLarge` = 2.5).
- `ColorInfo`: `Phase` 2 = esnek (taban üstü), 3 = taban altı; `HueVector` kullanılan, `TargetHueVector` hedef `|u_h|`.
- Self-test: minΔE hatası tabana göre; hedef altı/taban üstü ayrı bilgi satırı; boyuta göre en düşük/ortalama minΔE;
  merkez açıklığı eski aralığın dışına çıkan level'lar.
- Sonuç (seed 12345): gamut 0, çamur 0 (3a: 19, 14); geçen aday 69 level (seeded 39, ±30° 30), esnek 10, taban altı 21
  (hepsi 6x6+). Taban altı level'larda kullanılan `|u_h|` o tonda sığan en büyük `|u_h|`'ye eşit ya da çok yakın →
  sınır fiziksel (sRGB gamut), arama değil. Ayar Aşama 3'te.
- Döküm: güncel çıktı `Docs/selftest_v2_son.md` dosyasına yazılır (eski ara aşama dökümü git geçmişinde tutulur).

**Aşama 3c — Seçim kuralları (chroma)** — ✅ (2026-12-10)
- Normal aşamalarda eşitlikte merkez chroma en yüksek (sonra gamut payı); esnek aşamada pencere ±45° (`FlexHueWindow`),
  chroma 0.065–0.14 (`FlexChromaMin`), tabana ulaşanlardan chroma en yüksek. Gerekçeler Kararlar tablosunda (Gamut, Esnek minΔE).
- Self-test dökümüne level başına P / K / C / F (sabit, köşe yakını, kritik, serbest) eklendi. Döküm artık sabit dosyaya
  yazılır: `Docs/selftest_v2_son.md` (eski ara aşama dökümleri temizlendi, git geçmişinde durur).
- Sonuç (seed 12345): hata 21 → 1 (L87, 8x8, minΔE 2.46 < 2.50); gamut 0, çamur 0; seeded 39, ±30° 30, esnek 30, taban altı 1.
  Merkez C = 0.10: 85 → 27 level; C = 0.14: 4 → 29. Merkez L = 0.725: 27 → 21. Normal aşamada seçilen level'ların tonu değişmez;
  esnek level'larda chroma tona öncelikli olduğu için ton hedeften uzaklaşabilir (24 level'da ton değişti, en çok L87 75°).

**Aşama 3 — Görsel inceleme ve kayıt**
- Generate All → genel bakış; `LightnessWeight` ve eşikler gözle ayarlanır. Save (GUID korunur).
- Gameplay'de L1/L21/L66/L90 kontrolü. Doküman: 5. Renk, 8. gerekçeler (kritik kilidin yeni anlamı), 9. madde 5/6/10 durumu,
  önce/sonra görüntüleri.

### Riskler
- 8x8'de gamut: w = 0.8 ile `|u_h|` ≈ 0.26 gerekir; bazı ton aileleri sığmaz, sapma genişler ve altın açı düzeni biraz bozulur.
  Aşama 3b'den beri gamut kesin, bu yüzden sığmayan tonlarda minΔE düşüyor (8x8'de en düşük 1.93 → Aşama 3c'de 2.46, taban 2.5).
- Kritik kilidin anlamı değişiyor: "renklerin sıkıştığı yer" yerine "kilitlerin dengeli dağılımı".
