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
- Zorluk = grid boyutu (L1 3x3 öğretici → 8x8) + kilitli hücre sayısı + komşu renk kontrastı.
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
| Köşeler | 4 köşe **her level'da kilitli** |
| Eşikler | `GeneratorSettings` ScriptableObject asset'i (`Assets/Levels/GeneratorSettings.asset`), Inspector'dan ayarlanır |
| Shuffle | Her oynayışta rastgele; **mevcut kod değişmez** |
| Best | Oynanan level numarası başına (`"Best"+levelNum`); **değişmez** |
| L1 ipucu | **Ayrı iş**, bu plana dahil değil. L1 yalnızca kolay bir 3x3 |
| Solution | Asset'e kaydedilir. Oyun rengi `Level.GradientColor` ile hesaplar; Validate ikisini karşılaştırır |
| Arka plan | Yalnızca **açık nötr**; HUD'a dokunulmaz |
| Reroll | `Level.RerollOffset` alanında saklanır; Generate All mevcut offset'leri okur |
| Grid şekli | Hep **kare** (3x3 … 8x8) |
| Zorluk | **Sade:** boyut tablosu + kilit oranı eğrisi + tek kontrast parametresi. Testere dişi yok. 2 kilit deseni: köşeler + simetrik/rastgele ek. Difficulty yalnızca bilgi olarak kaydedilir |
| Üretici yeri | `Assets/Scripts/Generator/` (runtime assembly) — sahnedeki script çekirdeği çağırabilsin diye. AssetDatabase kodu `#if UNITY_EDITOR` içinde |
| (b) biçimi | Editör penceresi yerine **generator sahnesi**: `Assets/Scenes/LevelGenerator.unity`, Build Settings'e eklenmez |
| DefaultLevel | **Yedek** olarak kalır; `_levelList` boşsa `_currentlevelData` kullanılır |

---

## 6. Uygulama adımları

### Adım (a) — Veri + üretici çekirdeği → **sonra dur**   [Zorluk: Orta]
1. **`Assets/Scripts/Level.cs`** (yalnızca alan/metot ekleme; dosya ve sınıf adı değişmez → DefaultLevel'ın script GUID'i korunur)
   - Yeni alanlar: `int Seed; int RerollOffset; float Difficulty; List<Color> Solution;` (row-major, row 0 = alt, Row*Col).
   - `public static Color GradientColor(Level l, int row, int col)` — `SpawnCells`'teki formülün birebir aynısı; Row veya Col = 1 ise bölme yerine lerp 0 (NaN koruması). Oyun ve üretici aynı fonksiyonu kullanır.
2. **`Assets/Scripts/LevelList.cs`** (yeni) — `ScriptableObject { List<Level> Levels; }`
   - **Level seçimi tek yerde:** `public Level GetLevel(int levelNum)`; boş liste → `null`.
   - **L100 sonrası başa dönme yalnızca burada**, açıkça işaretli:
     ```csharp
     // GEÇİCİ: Son level'dan sonra başa dön. Yeni level'lar eklenince burayı değiştir.
     public const bool WrapAfterLast = true;
     ```
     `levelNum > Levels.Count` → `WrapAfterLast` ise `((levelNum - 1) % Count)`, değilse son level.
3. **`Assets/Scripts/Generator/GeneratorSettings.cs`** (yeni ScriptableObject)
   - Boyut tablosu (varsayılan: L1 3x3, L2–10 4x4, L11–25 5x5, L26–45 6x6, L46–70 7x7, L71–100 8x8).
   - `lockRatioStart/End` (bant içinde, ör. %50 → %15), `contrastStart/End` (100 level boyunca köşe kontrastı), `minPairwiseDeltaE`, `maxAttempts` (200), açık BG aralığı.
4. **`Assets/Scripts/Generator/ColorSortGenerator.cs`** (yeni, saf C# static sınıf; MonoBehaviour ve AssetDatabase yok)
   - `void Fill(Level target, int levelIndex, int baseSeed, GeneratorSettings s)` — `RerollOffset` target'tan okunur.
   - Seed: deterministik integer hash(baseSeed, levelIndex, rerollOffset) (`string.GetHashCode` değil) → `new System.Random(seed)`; kullanılan seed `Level.Seed`'e yazılır. Aynı girdi = aynı level.
   - **Köşe renkleri:** OkLCh'de seeded örnekleme, açıklığı kontrast parametresine göre. Gamma proje → `Color` sRGB kabul edilir. Oklab yalnızca ΔE için.
   - **Doğrulama döngüsü:** `minPairwiseΔE ≥ eşik` (hiçbir iki hücre aynı görünmez). Başarısızsa deneme artar; `maxAttempts` aşılırsa en iyi aday + Console uyarısı.
   - **Kilitli hücreler:** 4 köşe her zaman + seeded ek desen (simetrik veya rastgele), hedef `lockRatio`'ya kadar. **En az 2 serbest hücre** garantisi. `LockedCells` = Vector2Int(**row, col**).
   - **Background:** açık nötr (seeded hafif ton).
   - `Solution` = `GradientColor` ile doldurulur. `Difficulty` = serbest hücre sayısı ve minΔE'den normalize, yalnızca bilgi.
   - `public static float MinPairwiseDeltaE(Level l)` — sahne bilgi metni ve Validate için.
5. **`Assets/Editor/GeneratorSelfTest.cs`** — menü `Tools/ColorSort/Run Generator Self-Test`: seed 12345 iki kez aynı sonuç; `Solution.Count == Row*Col`; eşik ihlali yok.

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
- **Validate:** her level için `Solution` == `GradientColor` ve minΔE eşik kontrolü; sonuç ekrana ve Console'a.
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
- **(b) sonrası:** LevelGenerator sahnesi Play modunda önizleme Gameplay'deki hücrelerle aynı görünüyor, kilitli hücreler işaretli; bilgi metni doğru; Build Settings'te yalnızca Gameplay var; Generate All iki kez → aynı sonuç; L1 = 3x3, L100 = 8x8; reroll yapılan level'lar Generate All tekrar çalışınca korunuyor; Save → `Assets/Levels/Level_001..100.asset` + `LevelList` dolu; ikinci Save'de `.meta` (GUID) değişikliği yok.
- **(c) sonrası:** Play mode, farklı en-boy oranlarında (Game view: 9:16, 9:19.5, iPad 3:4) ve Device Simulator'da çentikli cihazla:
  - `PlayerPrefs` "Level"=1 → 3x3 ortalı ve dengeli; "Level"=80 → 8x8 Safe Area içinde, HUD/butonla çakışmıyor.
  - Sürükleme her boyutta parmağı takip ediyor; kilitli hücreler sürüklenemiyor.
  - Kazanınca sonraki level yükleniyor; "Level"=101 → Level 1 içeriği (`LevelList.WrapAfterLast`).
  - `_levelList` boşken DefaultLevel ile eski davranış.
