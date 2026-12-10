# Bağımsız Test Raporu — Renk v2 Aşama 3b

Tarih: 10 Aralık 2026 · Test edilen sürüm: HEAD `86805c8` (Aşama 3b)
Test eden: Ollama `qwen3.8:27b`, `ollmcp` üzerinden Unity MCP (relay, 5 araç; AssetGeneration araçları kapalı). Her araç çağrısı elle onaylandı.
Yöntem: Test eden modele beklenen değerler **verilmedi**; okuduğunu raporladı. Karşılaştırma sohbette yapıldı. Görsel ve git maddeleri Batuhan tarafından elle yapıldı.

## Özet

| Madde | Durum |
|---|---|
| 1 commit sırası | ✅ |
| 2 derleme | ✅ |
| 3 kod alanları | ✅ |
| 4 oyun kodu (GameManager, Level) değişmemiş | ✅ |
| 5–8 generator ekranı | ⚪ test eden modelle kontrol edilemedi (araç UI'ı görmüyor) → elle yapılacak |
| 9 reroll yalıtımı (elle) | ⏳ |
| 10 toplam hata 21 | ✅ |
| 11 kural hataları | ✅ |
| 12 taban altı 1/11/9 | ✅ |
| 13 minΔE tablosu | ✅ birebir |
| 14 aday durumu + hedef altı listesi | ✅ birebir |
| 15 ton histogramları | ✅ birebir |
| 16 merkez açıklığı 0/49/51 | ✅ |
| 17 kilit sayıları (P/K/C/F) | ⚪ kontrol edilemedi (dökümde yok) |
| 18 asset'ler değişmemiş | ✅ |
| 19 RerollOffset | ✅ |
| 21 oyun duman testi (elle) | ⏳ |

**Claude Code'un 3b raporlarıyla hiçbir sayısal uyuşmazlık yok.**

## 1. Kod kontrolü (madde 2–3) — ✅
Okuma: File.ReadAllText + Contains.

| İsim | Geçtiği dosya |
|---|---|
| CenterLightness, CenterChroma, HueJitter, HueJitterWide, LightnessWeight, MinCellChroma, MinBackgroundDeltaE, GetMinDeltaEFloor, GetDiagonalChance | GeneratorSettings.cs, ColorSortGenerator.cs |
| MinDeltaEFloorLarge | yalnızca GeneratorSettings.cs |
| InGamut, GamutMargin | Oklab.cs, ColorSortGenerator.cs |
| ColorInfo | yalnızca ColorSortGenerator.cs |
| LightnessSpan, HueSpan, MaxHueSpan, CornerChroma, SpanMargin, MinCornerChroma, LightnessRange, CvdThresholdRatio, MaxAttempts, SimulateCvd | hiç geçmedi |

Varsayılanlar: CenterLightness `(0.45, 0.85)` · CenterChroma `(0.10, 0.14)` · HueJitter `15` · HueJitterWide `30` · LightnessWeight `0.8` · MinCellChroma `0.06` · MinBackgroundDeltaE `6` · MinDeltaEFloorLarge `2.5`.
Derleme hatası: 0.

## 2. Asset kontrolü (madde 19) — ✅ + yeni bulgu
- Level tipli asset: **101** = `Level_001 … Level_100` + `Assets/Resources/Levels/DefaultLevel.asset`.
- RerollOffset ≠ 0: Level_066 = 3, Level_088 = 16. Diğerleri 0.
- 🆕 `DefaultLevel.asset` daha önce hiçbir raporda geçmemişti. `Resources/` altında olduğu için build'e girer.

## 3. Generator sahnesi (madde 5–8) — ⚪
- "100 level üretildi" mesajı konsolda değil, sahnedeki UI yazısında (kontrol listesi hatası, düzeltildi).
- Unity_Camera_Capture kamera render'ını alıyor; generator ekranı Screen Space Overlay UI olduğu için görünmüyor. Görsel kontroller elle yapılacak.

## 4. Self-test (madde 10–17) — ✅ (17 hariç)
`Docs/selftest_v2_asama3b.md` okundu (self-test elle çalıştırıldı, sonra `git restore` ile geri alındı).

| Madde | Beklenen | Okunan |
|---|---|---|
| 10 | 21 hata | 21 ✅ |
| 11 | gamut/çamur/arka plan/adım/tek yön/komşuluk/çeşitlilik 0 | hepsi 0 ✅ |
| 12 | 6×6 1 · 7×7 11 · 8×8 9 | 1 / 11 / 9 ✅ |
| 13 | 6.40/6.40 · 4.05/4.13 · 3.03/3.13 · 2.77/3.10 · 2.48/2.80 · 1.93/2.61 | aynı ✅ |
| 14 | 39 / 30 / 10 / 21; L58, 67, 70, 72, 91 | aynı ✅ |
| 15 | ham 8 8 9 8 9 8 8 8 8 10 8 8 · son 9 7 4 13 9 3 17 1 6 10 10 11 | aynı ✅ |
| 16 | 0 / 49 / 51 | aynı ✅ |
| 17 | L21 K3 C2 · L66 K7 C4 | dökümde kilit sayısı yok ⚪ |

🆕 Yan bulgu: L21 ve L66'nın ikisinde de merkez **C = 0.100** (alt sınır) ve **L = 0.725**.

## 5. Git (madde 1, 4, 18) — ✅
- `git log --oneline -6`: 86805c8, c0c4b72, b5067f4, 7d9debb, 0f7d5ca, d38b150.
- `git log -1 -- GameManager.cs Level.cs`: d38b150 (renk v2 oyun koduna dokunmamış).
- `git status`: temiz (sadece `Docs/selftest_v2_deney.md` izlenmiyor). Test hiçbir şey kaydetmedi.
- ⚠️ `main`, `origin/main`'den 5 commit ileride (push yapılmamış).

## Claude Code'a sorular
1. `Assets/Resources/Levels/DefaultLevel.asset` nedir, kodda nerede kullanılıyor (GameManager fallback mı, eski kalıntı mı)? Kullanılmıyorsa ne yapılmalı? Reset Reroll Offsets ve Save bu asset'e dokunuyor mu?
2. 3b'de merkez chroma dağılımı nedir (kaç level 0.10'da, kaçı 0.14'te)? Normal aşamalardaki "eşitlikte gamut payı en büyük" kuralı chroma'yı sistematik olarak alt sınıra mı itiyor? Öyleyse eşitlikte "en yüksek chroma" seçmek 3×3–5×5'te kaç level'ı değiştirir?
3. Merkez açıklığının 0.725'te yığılması (27 level) aynı eşitlik kuralından mı geliyor?
4. Self-test dökümüne level başına kilit sayıları (P / K / C / F) eklemek kaç satır iş?

## Test eden model hakkında notlar
- Sadece okuma yapan temiz betikler yazdı; git status hiçbir şey kaydetmediğini doğruladı.
- Bir kez okumadığı bir değeri (uyarı sayısı) raporladı; uyarıdan sonra okuyamadığını dürüstçe yazdı.
- Belirsiz terimleri kendi yorumlayabiliyor (K/C → merkez chroma); prompt'larda terimler açık yazılmalı.
- Araç sınırı: Unity_Camera_Capture overlay UI'ı görmüyor.
