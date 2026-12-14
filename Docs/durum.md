# ColorSort — Güncel Durum

Son güncelleme: 14 Aralık 2026 · Ayrıntılı teknik kaynak: `Docs/LevelGenerator.md` · Genel kurallar: `Docs/genel-kurallar.md`

## Oyun
- 2D renk gradyanı bulmacası. Level açılınca grid **çözülmüş** halde görünür, **Play** ile kilitsiz hücreler karışır, oyuncu sürükle-bırak ile iki hücrenin yerini değiştirerek gradyanı yeniden kurar.
- Unity 6000.6.7f1 (Unity 6.6), Built-in RP, eski Input Manager, DOTween, TMP.
- Platformlar: **Android, iOS, Web**. Dikey (Portrait) ekran.
- Kod: `GameManager.cs`, `Cell.cs`, `Level.cs` (ScriptableObject), `LevelList.cs`, `SafeArea.cs`, `Oklab.cs`, `Scripts/Generator/`.

## ▶ Buradan devam (Gerçek Cihaz Testi & Mağaza Hazırlığı)
- **İkinci paralel dalga (14.12.2026): 5×5 iki çapraz köşe kilidi + ipucu sistemi merge edildi; manuel test bekliyor.** Unity MCP ile yapılanlar: editör derlemesi temiz; Android, iOS ve WebGL player script'leri derlendi; `HintSelfTest` hepsi PASS; `GeneratorSelfTest` hata 0; L21–45 yeniden üretildi (yalnızca `LockedCells` ve `Difficulty` değişti, GUID korundu).
- **Dalga 2 manuel test listesi:**
  - [ ] **İpucu:** L21+ bir level'da `HINT · 5` görünmeli (öğreticide görünmemeli); basınca hücre hedefe otomatik gider, kilit noktası belirir, hamle sayısı artmaz, sayaç 4'e düşer; ipucu hücresi bir daha sürüklenemez.
  - [ ] **Son iki yanlış hücrede ipucu** kazanma ekranını açmalı; Best en az 1 yazılmalı.
  - [ ] **REPLAY / yeniden başlatma:** ipucu kilitleri kalkmalı, harcanan hak geri gelmemeli. Hak 0'da tuş pasif olmalı (`Tools/ColorSort/Give 5 Hints` ile doldurulur). `RESET PROGRESS` hakkı 5'e döndürmeli.
  - [ ] **5×5 simetri:** L21'de tahtayı sol üst–sağ alt köşegenine göre ayna çözümüyle bitirince de kazanma tetiklenmeli.
  - [ ] **Çizim sırası:** sürüklenen hücre başka bir hücrenin kilit noktasının üstünden geçmeli (nokta hücrenin üstünde görünmemeli).
- **İlk paralel dalga (14.12.2026) merge edildi; manuel test bekliyor.** Unity MCP ile yapılanlar: editör derlemesi temiz; Android, iOS ve WebGL için player script'leri derlendi; `HapticBridge.mm` yalnızca iOS'a atandı; ilerleme mantığı 6 senaryoda doğrulandı; menü ve level seçme ekranı Play modunda doğrulandı. Unity arka planda olduğu için oyun sahnesi çalıştırılamadı.
- **Manuel test listesi:**
  - [ ] **Oyun sahnesi (editörde, Unity odaktayken):** bir level oyna. Sürükle-bırak, takas, hamle sayısı, kazanma ekranı tuşları (`NEXT LEVEL`, `REPLAY`, `MAIN MENU`), duraklat paneli.
  - [ ] **Öğretici:** ilk açılışta `TUT` ve Level 1 akışı; öğreticide yanlış takas.
  - [ ] **Arayüz yalıtımı:** grid'in üstüne gelen bir tuşa (duraklat vb.) basınca alttaki hücre seçilmemeli.
  - [ ] **Level seçme kaydırması:** ilerleme L40 civarındayken panel 5×5 sekmesinde açılıp L40'ı görünür/ortalı göstermeli; tek koyu kart L40 olmalı. (L30 testinde liste en üstte kaldı; ikinci satır için doğru olabilir, gözle bakılmadı.)
  - [ ] **L100 sonrası:** `Tools/ColorSort/Unlock All Levels` → L100'ü bitir → menüde `CONTINUE · 1`, sonra L1 bitince `CONTINUE · 2`.
  - [ ] **Android titreşim izni:** ilk Android build'inde üretilen manifest'te `android.permission.VIBRATE` olmalı. İzin yoksa titreşim sessizce kapanır (hata görünmez). Yoksa Custom Main Manifest ile izin açıkça eklenmeli.
  - [ ] **Android cihaz:** hafif titreşim (API ≥ 26 ve < 26), çoklu dokunmada ikinci parmağın sürüklemeyi bozmaması, sürükleme sırasında bildirim çekmecesi / uygulamadan çıkış → hamle sayılmamalı.
  - [ ] **iOS cihaz:** `HapticBridge.mm` Xcode'da derlenmeli, hafif titreşim hissedilmeli.
  - [ ] **Ses:** kazanma akorunda çıtırtı olmamalı; ses kapalıyken diğer işlevler çalışmalı.
- **Paket 4+ (UI Yenileme & İnteraktif Öğretici) tamamlandı:**
  - `Menu.unity`: "Warm Gallery Paper" (`#F6F2EB` / `#FCF9F4` / `#1C1B18` / `#DDD5C7`) tasarımı, üst bar `?` (`HelpPanel` menüye taşındı) ve `Settings`, canlı 3×3 hero renk matı, `PLAY` + çerçeveli `LEVELS (N / 100)` satırı.
  - `LevelSelectPanel` & `LevelSelectItem`: `_levelList` / `_itemPrefab` referans hatası düzeltildi; 3×3–8×8 boyut sekmeleri ve her boyuta özel renk ayrımı + `AccentBar` + `scrollSensitivity = 45` + `Scrollbar` eklendi.
  - Sıfırlama araçları: Editör menüsü `Tools/ColorSort/Reset Progress (Level 1)` & `Unlock All Levels (100)` (`ProgressDebugTools.cs`) ve oyun içi `SettingsPanel` altında çift dokunuşlu `RESET PROGRESS` eklendi.
  - `Gameplay.unity`: `?` butonu menüye taşındığı için kaldırıldı; `TutorialGuide.cs` (L1'de ilk takası gösteren hayalet imleç + hedef halkaları) ve kenar bırakma clamp koruması eklendi.
2. **Sıradaki (Cihaz Testi & Mağaza):**
   - Unity'de Play + Device Simulator ile 9:16, iPad 3:4 ve çentikli ekran kontrolü.
   - Mağaza hazırlığı: şirket adı, package name, bundle ID, keystore, ikon/splash, WebGL template ölçekleme.

## Yol haritası (öncelik sırasıyla)
Kural: renk/level tarafında artık ince ayar yapılmaz; yalnızca oyunu bozan sorun çıkarsa dönülür. Odak oyunun geri kalanı.

**A. Renk v2'yi kapat**
1. ✅ 100 asset doğrulandı, commit + push (`cc9a148`, `41dd237`).
2. ⏳ Gameplay'de L1 / L21 / L66 / L90 kısa kontrol.

**B. Oyunu oynanabilir bir ürün yapmak (yayın için şart)**
3. ✅ **Ana menü + Duraklat / Yeniden Başlat / Pes Et** (`Menu.unity`, `SceneLoader.cs`, `MainMenuController.cs`, `Gameplay.unity` içinde `PauseButton`, `PausePanel`, `LosePanel`).
4. ✅ **Level seçme ekranı** (`LevelProgress.cs`, `LevelSelectItem.cs`, `LevelSelectPanel.cs`, `LevelSelectItem.prefab`, `Menu.unity` içinde 100 level'lık grid + kilitli/açık/tamamlandı durumu).
5. ✅ **Level bitiş (Kazanma) ekranı** (`Gameplay.unity` içinde `WinPanel` — `MOVES`, `BEST`, `NEXT LEVEL`, `REPLAY`, `MAIN MENU`).
6. ✅ **L1 öğretici ipucu** (`Gameplay.unity` içinde `TutorialHint` — L1'de ilk hamleye kadar sürükle-bırak yönlendirmesi).
7. ✅ **Ayarlar & ses/titreşim geri bildirimi** (`GameSettings.cs`, `SettingsPanelUI.cs`, `SoundFeedback.cs` — `SOUND: ON/OFF`, `HAPTICS: ON/OFF`).
8. Gerçek cihaz testi: dokunma girdisi, ekran oranları (iPad, 9:16, çentikli), performans. ← sıradaki. Dokunma girdisi kod tarafında sağlamlaştırıldı (14.12.2026: tek parmak, arayüz yalıtımı, pause/iptal); cihazda doğrulanmadı.

**C. Mağazaya hazırlık**
10. Şirket adı, package name, bundle ID (sonradan değişmez). Keystore (Batuhan, git dışı).
11. Uygulama ikonu, splash, mağaza görselleri, açıklama, gizlilik politikası.
12. Gelir modeli kararı (reklam / tek seferlik / ücretsiz).
13. Web template ölçekleme.

**D. Sonra / isteğe bağlı**
- İpucu sistemi (doğru hücreyi göster / çözüme göz at) — tasarım kararı bekliyor.
- Editörde test kısayolları (Set Level, otomatik çöz, doğru hücreleri göster).
- ~~Self-test RerollOffset'leri 0 kabul ediyor~~ → ✅ **Çözüldü (Paket 3).**
- ~~`DefaultLevel.asset` → `Assets/Data/`~~ → ✅ **Taşındı (Paket 3).**
- ~~DOTween `SetLink` uyarısı~~ → ✅ **Eklendi (Paket 1).**
- Teşhis sütunu düzeltmesi; `overview_after.png` (isteğe bağlı).
- `GeneratorSettings.asset`'e v2 alanlarını yazmak (şu an varsayılanlar koddan).
- L100 sonrası ne olacak — ürün kararı bekliyor. Geçici başa dönme sürüyor (`LevelList.WrapAfterLast`, tek yer `LevelProgress.WrapLevel`); 101'e taşma ve `Best101` kalıntısı 14.12.2026'da düzeltildi.
- Genel (çok oyunlu) level generator altyapısı → `level-generator/genel-taslak.md`.

## Tamamlananlar
- İlk inceleme raporu (23 madde) ve düzeltmeler; git temizliği; build ayarları (Android IL2CPP+ARM64+API 36, iOS, Web Brotli, Portrait, 60 FPS); Safe Area; paket temizliği, DOTween.
- **Level generator** (a, b, c). (`d38b150`)
- **Renk v2:** Docs planı (`0f7d5ca`) · Aşama 0 genel bakış (`7d9debb`) · Aşama 1+2 model ve kurallar (`b5067f4`) · 3a deterministik tarama (`c0c4b72`) · 3b merkez açıklığı + esnek minΔE (`86805c8`) · 3c chroma seçim kuralları + deney ve bağımsız test raporları (`3f5cffd`) · Genel Bakış çerçevesi self-test ölçütüne bağlandı (`cc9a148`) · **100 level v2 ile yeniden üretildi ve kaydedildi** (`41dd237`, GitHub'da).
- **Kayıt doğrulaması (salt okuma, diskteki asset'ler):** kırmızı 0 · sarı 29 (L87 dahil, 2.54) · RerollOffset ≠ 0 yalnızca L87 = 9 · L21 P5 K3 C2 F15 · L66 P5 K7 C4 F33 · gamut dışı hücre 0 · çamur/arka plan 0 · Solution = GradientColor ve kilit sayısı = plan 100/100 · bellekte Generate All ile 100/100 birebir aynı.

## Level sistemi kararları (özet)
- **Boyut tablosu:** 3×3 L1–5 · 4×4 L6–20 · 5×5 L21–45 · 6×6 L46–65 · 7×7 L66–85 · 8×8 L86–100.
- **Sabit kilit desenleri:** 3×3 kilitsiz · 4×4 4 köşe · 5×5 yalnızca 2 çapraz köşe (görsel sol üst + sağ alt; 14.12.2026) · 6×6 köşeler · 7×7 köşeler + orta · 8×8 köşeler + (3,3)+(4,4).
- **Köşe yakını kilitler** zorlukla azalır (5×5/6×6 çapraz komşu, en fazla 4; 7×7/8×8 yatay+dikey, en fazla 8; 180° simetrik, K tek olabilir).
- **Kilit denklemi (6×6+; 5×5 artık P2 F23 sabit):** `A = N² − P`, `F = round(A·(s + (1−s)·t))`, `E = A − F`, `C = round(E·k)`, `K = E − C`; `s = 0.75`, `k = 0.4`. F hiç azalmaz.
- Bant başı: 5×5 L21–45 **P2 K0 C0 F23** (eskiden L21 P5 K3 C2 F15) · 7×7 L66 **P5 K7 C4 F33**. **4×4:** kritik `round(lerp(2, 0, t))`, köşe yakını yok; L10–16 C0.
- En az 2 serbest hücre. Shuffle rastgele. Best skoru level numarasına göre. Arka plan açık nötr (seed'e göre hafif ton).
- Seed: hash(baseSeed, levelIndex, RerollOffset). Save: Level_001..100 (`Assets/Levels`), GUID korunur. RerollOffset: yalnızca L87 = 9.
- **CONTINUE ve level seçmedeki koyu kart** tek kaynaktan gelir: `LevelProgress.GetContinueLevel` = en yüksek açık level; son level de tamamlanmışsa (sarma sonrası) `CurrentLevel`. (14.12.2026 kararı)
- **Kazanma simetrileri:** tahta kilitli hücrelerle (level + ipucu kilitleri) uyumlu 8 kare simetrisinden herhangi birinde çözülmüşse kazanılır (`BoardSymmetry`); satır ≠ sütunsa 90° dönmeler ve köşegen yansımaları kapalı.
- **İpucu:** global ve kalıcı hak (`HintsLeft`, başlangıç 5, `AddHints` ileride ödül için); yanlış yerdeki en zor kilitsiz hücre (diğer yanlış hücrelere en küçük Oklab ΔE) hedefe otomatik taşınır ve o konum çalışma zamanında kilitlenir; hamle sayılmaz; hak yalnızca oyun boştayken ve seçim başarılıysa harcanır; Best = max(1, hamle). Öğreticide tuş gizli.
- **Fallback level:** `Assets/Data/DefaultLevel.asset` — `GameManager._currentlevelData`, sadece `GetLevel(n)` null dönerse.

## Renk sistemi v2 — son hali (kapandı)
- Model: merkez + Oklab'da dik iki vektör (açıklık + ton), ton vektörü ab düzlemine teğet. Asset biçimi, `GradientColor`, `GameManager` değişmedi.
- 3×3 ve 4×4 hep düz; L21'den çapraz olasılığı `lerp(0.10, 0.50, (L−21)/79)`. 3×3: açıklık dikey, alt koyu.
- Ton: altın açı + ±15° seeded sapma; normal geniş pencere ±30°, esnek pencere ±45°.
- Kontrast L1 1 → L100 0.3; `|u_h| = max(kontrast eğrisi, 3.0×(N−1)/w) × 1.01`.
- Merkez: açıklık 0.45–0.85; chroma 0.10–0.14 (esnek aşamada 0.065–0.14).
- Seçim: hedef tona en yakın → en yüksek chroma → gamut payı; esnek aşamada tabana ulaşanlardan en yüksek chroma → hedef tona en yakın → en yüksek minΔE.
- Gamut, çamur, arka plan kesin; minΔE taban N≤5 3.0 → 6×6 2.83 → 7×7 2.67 → 8×8 2.5; hedef 3.0. `LightnessWeight` 0.8. Renk körlüğü yok.
- Kritik kilit sadece geometriye bakar.
- Kayıttaki durum: hata 0, 29 level hedef altı / taban üstü (bilerek, büyük grid'ler daha zor).
- Görsel inceleme: palet canlı ve çeşitli; zeytin/haki tonlar (ör. L58) biraz donuk ama kabul.

## Açık sorunlar
- 5×5 zorluk sıçraması: L20 (4×4) 12 serbest hücre → L21–45 23 (L46 24). Bilinçli karar, oyun testinde değerlendirilecek.

## Değişiklik günlüğü
Yeni satır en üste. Biçim: `tarih · ne oldu · (kaynak)`.

- 14.12.2026 · **İkinci paralel dalga merge edildi:** S (Claude Opus): `BoardSymmetry` (8 simetri, kilit uyumlu yönelim), `HintSolver` (Oklab ΔE ile en zor hücre), `HintSelfTest`. V (`agy` neon-medium): `Cell` ipucu vurgusu ve ipucu kilidi görseli. L (`agy` neon-high): `FixedLockPattern.DiagonalCorners`, 5×5 kuralı, self-test asset kontrolleri. G (Claude Sonnet): `GameManager` ipucu akışı, simetri kabul eden kazanma kontrolü, `LevelProgress` ipucu hakları, `Give 5 Hints` menüsü. Ana oturum: `GeneratorSettings.asset` 5×5 kuralı, L21–45 yeniden üretimi, `Gameplay.unity` `HintButton`, kilit noktası çizim sırası (`Cell.SetSortingOrder`). Çapraz review: S + G → `agy` neon-xhigh, L + V → Claude Sonnet. (Claude Code orkestratör + Claude alt-ajanları + Antigravity)
- 14.12.2026 · **İlk paralel dalga (A + B + C) merge edildi** (`8be4da3`, `861be70`, `8ed5c7d`, `0d78b88`, `aad2148`). A (Claude Sonnet): dokunmada tek parmak, arayüz üstünde hücre seçilmemesi, pause/odak kaybı/iptal edilen dokunmada sürükleme hamle sayılmadan geri alınır; `Cell.cs` tween'lerine `SetLink` + eski tween `Kill`; L100 → 101 taşması, `ResetAll` kalıntısı ve eski kayıt normalizasyonu. B (`agy` neon-medium): level seçmede 25 kartlık havuz, mevcut level sekmesi ve kaydırma, tek koyu kart, Play çift tıklama koruması, Ayarlar/Yardım paneli kapatır. C (`agy` neon-medium): Android JNI (18 ms) ve iOS `HapticBridge.mm` hafif titreşim, kazanma akoru çıtırtısı, ses kapalıyken kaynak oluşturulmaz. Çapraz review: A → `agy` neon-high, B + C → Claude Sonnet; CONTINUE hedefi kullanıcı kararıyla `GetContinueLevel`'a bağlandı. (Claude Code orkestratör + Claude alt-ajanları + Antigravity)
- 14.12.2026 · `CLAUDE.md` eklendi: çoklu-ajan düzeni, model matrisi, Unity izolasyon kuralları (`af34483`). (Claude Code)
- 13.12.2026 · **Ayrı Öğretici Level (`TUT`) + Tıklayan El İmleci:** İlk açılışta Level 1 öncesi tek takaslı özel öğretici (`TutorialDone` anahtarı; bitince `TUTORIAL COMPLETE` → Level 1), küçültülmüş hedef halkaları (`0.26f`) ve özel çizilmiş tıklayan el sprite'ı (`Assets/Sprites/TutorialHand.png`) eklendi; ipucu yazısı sadeleştirildi. (Antigravity + Unity MCP)
- 13.12.2026 · **Levels düzeltmesi + Boyut Sekmeleri + Sıfırlama araçları:** `LevelSelectPanel` içindeki null `_levelList`/`_itemPrefab` referansı düzeltildi; 3×3–8×8 ayrı renkli boyut sekmeleri eklendi; `ProgressDebugTools.cs` (`Tools/ColorSort/Reset Progress`) ve `SettingsPanel` içi `RESET PROGRESS` eklendi. (Antigravity + Unity MCP)
- 13.12.2026 · **UI Yenileme + İnteraktif L1 Öğretici + Scroll Düzeltmesi:** `Menu.unity` Warm Gallery Paper estetiğiyle yeniden tasarlandı, `?` How to Play menüye taşındı, `LevelSelectPanel` scroll (`scrollSensitivity = 45`, `Scrollbar`, `LayoutRebuilder`) ve 2 tonlu renk swatch'ları eklendi, `TutorialGuide.cs` ile L1 hayalet el öğreticisi ve drop clamp koruması eklendi. (Gemini Pro UI + Claude Opus + Antigravity Unity MCP)
- 13.12.2026 · **Paket 4 (Oyun içi cilalama) tamamlandı:** `GameSettings.cs`, `SoundFeedback.cs` (prosedürel ses + titreşim), `SettingsPanelUI.cs` (`Menu.unity` SettingsPanel) ve L1 için `TutorialHint` (`Gameplay.unity`) eklendi. (Antigravity + Unity MCP)
- 13.12.2026 · **Paket 3 tamamlandı:** `Gameplay.unity` içinde `WinPanel` (`LEVEL COMPLETE`, `MOVES`, `BEST`, `NEXT LEVEL`, `REPLAY`, `MAIN MENU`) ve `ReplayAfterWin()` eklendi; `DefaultLevel.asset` `Assets/Data/` altına taşındı; `GeneratorSelfTest.cs` kayıtlı `RerollOffset` değerlerini okuyacak şekilde güncellendi. (Antigravity + Unity MCP)
- 13.12.2026 · **Paket 2 tamamlandı:** `LevelProgress.cs` (`MaxUnlockedLevel` koruması, eski `Level` kaydıyla geriye uyumlu), `LevelSelectItem.cs`, `LevelSelectPanel.cs`, `LevelSelectItem.prefab` ve `Menu.unity` içinde `LevelSelectPanel` (100 level grid + `Best` gösterimi) kuruldu. (Claude Opus + Gemini UI + Antigravity Unity MCP)
- 13.12.2026 · **Paket 1.5 tamamlandı:** Kilitli hücreler için `Cell.prefab` / `Cell.cs` üzerinde kontrastlı `LockDot` göstergesi ve `Gameplay.unity` sol üstte `?` (`HelpButton` + `HelpPanel`) eklendi. (Antigravity + Unity MCP)
- 13.12.2026 · **Paket 1 tamamlandı:** `Menu.unity` (Build Index 0), `SceneLoader.cs`, `MainMenuController.cs`, `Gameplay.unity` (Build Index 1) içinde `PauseButton`, `PausePanel` (`Resume`, `Restart`, `Give Up`, `Main Menu`), `LosePanel` (`Try Again`, `Main Menu`) ve DOTween `SetLink` eklendi. (Claude Opus/Sonnet + Antigravity Unity MCP)
- 11.12.2026 · Docs temizlendi: 7 eski aşama/deney/kopya dosyası silindi; yeniden kullanılabilir kurallar `Docs/genel-kurallar.md`'ye alındı. (sohbet)
- 10.12.2026 · Gün sonu. Ana menü kararları soruldu, yarına kaldı (öneriler "Yarın buradan devam" bölümünde). (sohbet)
- 10.12.2026 · **Renk v2 kapandı.** Diskteki 100 asset salt okumayla doğrulandı (kırmızı 0, L87 2.54, bellekle 100/100 aynı); commit `cc9a148` (çerçeve) + `41dd237` (asset'ler), push edildi. (Claude Code)
- 10.12.2026 · Yol haritası eklendi; renk tarafında ince ayar durduruldu, odak ana menü ve oyunun geri kalanı. (Batuhan'ın isteği)
- 10.12.2026 · Level'lar kaydedildi (Batuhan): Reset → L87 9 reroll → Save; GUID'ler korundu. (git status)
- 10.12.2026 · Genel Bakış çerçevesi self-test ölçütüne bağlandı. (Claude Code özeti)
- 10.12.2026 · Görsel inceleme: palet canlı; esnek sıralama kalıyor; L87 reroll. (sohbette karar)
- 10.12.2026 · Aşama 3c (`3f5cffd`): hata 21 → 1, C = 0.10 85 → 27. (Claude Code)
- 10.12.2026 · Bağımsız test (Ollama qwen3 + Unity MCP): 3b sayıları birebir; bulgular C = 0.10 yığılması, DefaultLevel. (lokal test)
- 10.12.2026 · Ayar deneyi (V0–V4). (Claude Code özeti)
- 10.12.2026 · Aşama 3b (`86805c8`), 3a (`c0c4b72`), 1+2 (`b5067f4`); CVD kaldırıldı; tek kritik kilit kuralı. (Claude Code + sohbette karar)
- 10.12.2026 · Docs ↔ karar karşılaştırması; takip kuralı getirildi. (sohbette karar)
- ≤ 09.12.2026 · Renk v2 Aşama 0 tamamlandı. (Claude Code)
