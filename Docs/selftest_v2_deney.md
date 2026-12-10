# Deney — GeneratorSettings varsayılanları (Renk v2, Aşama 3b sonrası)

Kod mantığı değişmedi; yalnızca `GeneratorSettings.cs` varsayılanları her varyant için değiştirildi, derlendi ve `Tools/ColorSort/Run Generator Self-Test` (seed 12345) çalıştırıldı. Sonra bütün varsayılanlar 3b değerlerine geri döndürüldü. Asset kaydedilmedi (`GeneratorSettings.asset` v2 alanlarını içermediği için değerler koddan gelir; yüklü asset her varyantta `Resources.UnloadAsset` ile bellekten atılıp diskten yeniden okundu, dirty değildi). Save/Reset çalıştırılmadı. `Docs/LevelGenerator.md` değişmedi; karar verilince güncellenecek.

| | **V0** | **V1** | **V2** | **V3** | **V4** |
|---|---|---|---|---|---|
| değişiklik | bugünkü (3b) | CenterChroma 0.06–0.14 | HueJitterWide 45 | V1 + V2 | V3 + MinDeltaEFloorLarge 2.3 |
| toplam hata | 21 | 25 | 18 | 23 | 23 |
| taban altı 6x6 / 7x7 / 8x8 | 1 / 11 / 9 | 0 / 0 / 3 | 0 / 9 / 9 | 0 / 0 / 0 | 0 / 0 / 0 |
| çamur hatası (level) | 0 | 22 | 0 | 23 | 23 |
| aşama: seeded / ±pencere / esnek / aday yok | 39 / 30 / 10 / 21 | 69 / 14 / 14 / 3 | 39 / 37 / 6 / 18 | 69 / 21 / 10 / 0 | 69 / 21 / 10 / 0 |
| minΔE 6x6 en düşük / ortalama | 2.77 / 3.10 | 3.03 / 3.12 | 3.00 / 3.12 | 3.03 / 3.13 | 3.03 / 3.13 |
| minΔE 7x7 en düşük / ortalama | 2.48 / 2.80 | 2.70 / 3.06 | 2.50 / 2.91 | 2.72 / 3.12 | 2.72 / 3.12 |
| minΔE 8x8 en düşük / ortalama | 1.93 / 2.61 | 2.17 / 2.92 | 2.18 / 2.69 | 2.60 / 3.04 | 2.60 / 3.04 |
| merkez C < 0.10: level (en düşük) | 0 | 88 (0.06) | 0 | 87 (0.06) | 87 (0.06) |
| merkez L <0.55 / 0.55–0.72 / >0.72 | 0 / 49 / 51 | 0 / 39 / 61 | 0 / 53 / 47 | 0 / 42 / 58 | 0 / 42 / 58 |
| 3x3–5x5 değişen level (V0'a göre) | yok | hepsi (45) | L7 | hepsi (45) | hepsi (45) |
| 6x6–8x8 değişen level | 0 | 48 | 17 | 50 | 50 |

## Son ton histogramı (30° dilim)

| | 0–30° | 30–60° | 60–90° | 90–120° | 120–150° | 150–180° | 180–210° | 210–240° | 240–270° | 270–300° | 300–330° | 330–360° |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| ham ton | 8 | 8 | 9 | 8 | 9 | 8 | 8 | 8 | 8 | 10 | 8 | 8 |
| V0 | 9 | 7 | 4 | 13 | 9 | 3 | 17 | 1 | 6 | 10 | 10 | 11 |
| V1 | 7 | 11 | 4 | 8 | 8 | 8 | 11 | 10 | 5 | 7 | 10 | 11 |
| V2 | 9 | 5 | 4 | 12 | 10 | 3 | 19 | 1 | 5 | 8 | 11 | 13 |
| V3 | 7 | 13 | 4 | 5 | 6 | 9 | 12 | 11 | 5 | 6 | 10 | 12 |
| V4 | 7 | 13 | 4 | 5 | 6 | 9 | 12 | 11 | 5 | 6 | 10 | 12 |

## Bulgular

- **V2 (pencere ±45°)** taban altını 21 → 18 azaltıyor (6x6: 1 → 0); 7x7/8x8 hâlâ 9 + 9. Küçük gridlerde yalnızca L7 (4x4)
  değişti: hedef ton 231.2° (ham 242.5° − 11.3°); seeded tonda aday geçmiyor, ±30° penceredeki en yakın geçen ton 267.5° (hedefe
  36.3°); ±45° pencerede ham − 40° = 202.5° açılıyor ve hedefe daha yakın (28.7°). Seçim kuralının beklenen sonucu, hata değil.
- **V1 / V3 (chroma 0.06–0.14)** taban altını kaldırıyor (V3: 0; 8x8 en düşük minΔE 1.93 → 2.60) ve son ton histogramını düzleştiriyor, ama **bütün 45 küçük level değişti**: chroma ızgarası 0.06/0.08/0.10/0.12/0.14 oluyor ve geçen adaylar arasında eşitlik (aynı ton) gamut payıyla çözüldüğü için en düşük chroma neredeyse her zaman kazanıyor (V1'de 88, V3'te 87 level merkez C = 0.06). Yani renkler genel olarak soluklaşıyor, yalnızca zor level'larda değil.
- **V1/V3 çamur hataları sınır etkisi:** çamur hatası olan 22–23 level'ın hepsinde merkez C = 0.06 = `MinCellChroma`. Generator Oklab'da hücre chroma'sını tam 0.06 görüp geçiriyor; sRGB'ye yazıp `GradientColor` ile geri okununca merkez çizgisindeki hücreler 0.0599… oluyor ve self-test çamur sayıyor (örnek L2, L5, L21, L28, L54, L75, L93: çamur hücrelerinin hepsi 0.059–0.060 arasında). Görsel olarak gerçek çamur değil, ama chroma alt sınırı `MinCellChroma`'nın altına inmemeli (ör. 0.065) ya da karar buna göre verilmeli.
- **V4 = V3:** `MinDeltaEFloorLarge` yalnızca etiketi değiştirir, seçimi değil (esnek aşama en yüksek minΔE'yi zaten seçer); V3'te taban altı level kalmadığı için 2.3 hiçbir şeyi değiştirmedi.
- Merkez açıklığı hiçbir varyantta 0.55'in altına inmedi; 0.72 üstü 47–61 level.
