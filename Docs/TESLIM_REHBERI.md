# ColorSort — UI Güncelleme ve Google Play Test Teslim Rehberi

**Stüdyo:** AlgoStudioGames (`algostudiogames@gmail.com`)  
**Paket Adı:** `com.algostudiogames.colorsort`  
**Unity Sürümü:** `6000.6.7f1` (URP 2D Renderer, Gamma, IL2CPP, ARM64, Min API 26 / Target API 36)  
**GitHub Repo:** `AlGo-Studios/ColorSort` (`main` branch)  
**Web & Gizlilik Politikası:** `https://algo-studios.github.io/` · `https://algo-studios.github.io/privacy-policy.html`

---

## 1. Teslim Alınacak Dosya ve Bilgiler
1. **GitHub erişimi:** `AlGo-Studios/ColorSort` (kod) ve `AlGo-Studios/algo-studios.github.io` (site / `privacy-policy.html` / `app-ads.txt`).
2. **Upload Keystore (Git'te YOK — güvenli kanaldan teslim edilir):**
   - Dosya: `colorsort.keystore`
   - Alias: `colorsort-upload`
   - Şifreler: Keystore şifresi + Alias şifresi *(asla Git'e eklenmez)*
   - Upload Key SHA-1: `BE:4B:E5:2E:55:2A:8E:0A:DB:1B:DC:0D:09:44:FA:3D:A6:40:8A:AE`
3. **AdMob ID'leri (projede `Assets/Resources/AdsConfig.asset` içinde zaten tanımlı):**
   - App ID: `ca-app-pub-9186966381580995~4534764383`
   - Ödüllü Reklam Birimi (`Rewarded_Hint`): `ca-app-pub-9186966381580995/7962185148`
   - `app-ads.txt` satırı: `google.com, pub-9186966381580995, DIRECT, f08c47fec0942fa0`

---

## 2. UI Değiştirilirken Dikkat Edilecek Kritik Kurallar
Yeni UI giydirilirken aşağıdaki teknik bağların bozulmaması gerekir:

- **Sahneler:** Yalnızca `Assets/Scenes/Menu.unity` ve `Assets/Scenes/Gameplay.unity` düzenlenir.
- **Nesneleri silip yeniden oluşturmayın (GUID & referans koruması):** Mevcut buton, panel ve metin nesnelerinin üzerinde sprite, renk, font ve yerleşim güncelleyin. Özellikle `GameManager`, `MainMenuController`, `SettingsPanelUI`, `LevelSelectPanel` ve `BackButtonRouter` referanslarını koruyun.
- **Koşullu / gizli UI elemanlarını silmeyin:**
  - `Menu.unity` → Ayarlar içindeki **`GOOGLE PLAY: SIGN IN`** (Play Games XML girilene kadar çalışma anında gizlidir) ve **`PRIVACY OPTIONS`** (yalnızca AEA/UK/İsviçre gibi GDPR bölgelerinde görünür).
  - `Gameplay.unity` → **`HintButton`** (L1 öğreticide gizlidir; ipucu 0 olunca rozette `▶` görünür ve basınca **`+1 HINT` reklam onay paneli** açılır) ve **`WinPanel`** (`CanvasGroup` ile 0→1 fade açılır; ~0,93 sn kazanma dalgası + konfetiden sonra görünür).
- **SafeArea ve ekran oranları:** Canvas `1080×2160` referansındadır. Tüm buton ve HUD elemanları `SafeArea` içinde kalmalı, hem `9:16` telefon hem `3:4` tablet oranında kontrol edilmelidir.
- **URP ve renk koruması:** Kameralarda Post-Processing / Tonemapping **kapalı**, renk uzayı **Gamma** kalmalıdır (Oklab renk gradyanları bozulmamalıdır). `GridParent/WinConfetti` materyali URP uyumlu `Sprite-Unlit-Default` kalmalıdır.
- **Mağaza ve uygulama ikonları:**
  - Uygulama ikonu: Android **Adaptive Icon** katmanları (`Project Settings → Player → Android → Icon`).
  - Play Store görselleri: `512×512` PNG ikon (`StoreAssets/icon_512.png`), `1024×500` öne çıkan grafik (*Feature Graphic*) ve telefon/tablet ekran görüntüleri.

---

## 3. UI Sonrası Build Almadan Önce Unity Kontrolleri
Yeni bilgisayarda projeyi **`Unity 6000.6.7f1`** ile açtıktan sonra:

1. **Konsol & Testler:**
   - Unity Console'da **0 hata** olmalı.
   - `Window → General → Test Runner → EditMode` → tüm testler geçmeli (`168/168`).
2. **Keystore tanımlama (`Edit → Project Settings → Player → Android → Publishing Settings`):**
   - **Custom Keystore** işaretlenir, `colorsort.keystore` seçilir, alias **`colorsort-upload`** ve şifreler girilir.
3. **Build ayarları *(yerel ayardır, başka PC'de yeniden işaretlenmelidir)*:**
   - **Build App Bundle (Google Play / `.aab`)** → **AÇIK**
   - **Development Build** → **KAPALI** *(Kapalıyken `AdsBuildGuard` gerçek AdMob ID'sini otomatik işler; açık bırakılırsa test ID kullanılır.)*
   - **Create symbols.zip** → **Public** *(çökme analizleri için)*
   - **Bundle Version Code** (`Project Settings → Player → Android → Other Settings`) → Play Console'a her yeni yüklemede **+1 artırılır** (1, 2, 3…).
4. **Çıktıyı al:** `Build` ile imzalı `.aab` + `IL2CPP.symbols.zip` dosyasını repo dışına üretin.

---

## 4. Google Play Console Test Yükleme Adımları

### A. İlk Yükleme (Dahili Test / Internal Testing)
1. [Google Play Console](https://play.google.com/console/) üzerinde `ColorSort` uygulamasını oluşturun (**Oyun**, **Ücretsiz**, varsayılan dil **İngilizce ABD**).
2. **Test ve yayınlama → Test → Dahili test → Yeni sürüm oluştur**:
   - **Play Uygulama İmzalama (Play App Signing)** onayını açın.
   - İmzalı `.aab` dosyasını ve (`⋮` menüsünden) `IL2CPP.symbols.zip` dosyasını yükleyip Dahili test'e sunun.
   - **Test kullanıcıları** sekmesine test cihazlarının Google e-postalarını ekleyip kaydedin.
3. **Kurulum → Uygulama bütünlüğü → Play Uygulama İmzalama** sayfasından **App Signing SHA-1** değerini kopyalayın.

### B. Google Play Games Services (Bulut Kayıt) Aktivasyonu
*(İlk `.aab` yüklendikten sonra tek seferlik yapılır.)*
1. Play Console → **Play Games Services → Kurulum ve yönetim → Yapılandırma**:
   - `com.algostudiogames.colorsort` için **iki adet Android OAuth 2.0 kimliği** ekleyin:
     1. Play Console'dan alınan **App Signing SHA-1**
     2. Upload Key SHA-1: `BE:4B:E5:2E:55:2A:8E:0A:DB:1B:DC:0D:09:44:FA:3D:A6:40:8A:AE`
   - **Kayıtlı Oyunlar (Saved Games)** özelliğini etkinleştirin.
   - **Test kullanıcıları** bölümüne test hesaplarını ekleyin.
   - **Kaynakları al (Get resources)** → **Android Resources XML** çıktısını kopyalayın.
2. Unity'de: **`Window → Google Play Games → Setup → Android Setup`** penceresine XML'i yapıştırıp **Setup** deyin. *(Bununla birlikte Ayarlar menüsündeki Google Play giriş butonu ve bulut kayıt aktif olur.)*
3. **Bundle Version Code** değerini `+1` artırıp yeni Release `.aab` alın ve Play Console'a yükleyin.

### C. Politika, Mağaza ve Kapalı Test (Closed Testing)
- **Gizlilik Politikası:** `https://algo-studios.github.io/privacy-policy.html`
- **Geliştirici Web Sitesi:** `https://algo-studios.github.io/`
- **Veri Güvenliği (Data Safety):** AdMob (Reklam Kimliği, tanılama, reklam etkileşimi) ve Play Games Services (oyun ilerlemesi / kullanıcı kimliği) beyan edilir.
- **İçerik ve Hedef Kitle:** IARC yaş anketi doldurulur, Hedef Kitle **13+**, Reklamlar **Evet (reklam içerir)** seçilir.
- **AdMob Eşleme:** Uygulama Play Store'da listelendiğinde AdMob → Uygulama Ayarları üzerinden mağaza ile bağlanır ve `app-ads.txt` doğrulanır.
- **Kapalı Test Kuralı:** Bireysel hesaplarda Üretim'e (Production) geçmeden önce **en az 12 test kullanıcısının 14 gün kesintisiz** Kapalı Test'te kalması gerekir.

---

## 5. Yayın Öncesi Cihaz Kontrol Listesi
- Yeni UI'da 9:16 ve 3:4 ekran uyumu, taşma/üst üste binme yok.
- Level kazanma kutlaması (~0,9 sn dalga + konfeti + WinPanel yumuşak açılış).
- İpucu 0 olunca `▶` → `+1 HINT` paneli → ödüllü reklam sonrası `+1` ipucu ve günlük 3 reklam sınırı.
- Google Play Games girişi ve uygulamayı silip yeniden yükleyince bulut kaydın geri gelmesi.
- Android geri tuşu / geri jesti (menü panelleri, pause, reklam paneli, çıkış).
