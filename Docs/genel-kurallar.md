# Genel Kurallar ve Öğrenilen Dersler

Bu dosya, ColorSort geliştirme ve doğrulama sürecinde tespit edilen sorunlardan çıkarılan kalıcı kuralları içerir.
- **Bu projeyi bağlar mı?** **Evet.** Kalan ColorSort adımlarında (Ana menü, Level seçme, DOTween `SetLink`, `DefaultLevel.asset` taşınması, self-test `RerollOffset` düzeltmesi, manuel/AI testler) doğrudan geçerlidir; aynı zamanda sonraki Unity projelerine taşınabilir bir kontrol listesidir.

---

## 1. Bağımsız / Lokal AI ile Doğrulama Kuralları

1. **Beklenen değeri test ajanına verme:** Test eden modele beklenen sayıları verme; yalnızca araçlardan okuduğunu raporlasın. Karşılaştırmayı ana ajan veya geliştirici yapsın (onay yanlılığını önler).
2. **Halüsinasyon ve tahmin yasağı:** Test ajanı yalnızca çağırdığı aracın döndürdüğü veriyi yazmalı; okuyamadığı ya da aracın görmediği alanı tahmin etmeden *"kontrol edilemedi"* olarak işaretlemelidir.
3. **Kısaltmaları açık yaz:** Prompt ve kontrol listelerinde kısaltma (`K/C` gibi) kullanma; ajan belirsiz terimleri kendi yorumlayıp yanlış veri raporlayabilir.
4. **Araç kör noktalarını baştan ayır:** Örneğin Unity MCP `Camera_Capture` kamera render'ını alır, `Screen Space - Overlay` UI'ı görmez. Overlay UI ve gerçek dokunma/fare girdileri baştan manuel/ekran görüntüsü maddesi olarak ayrılmalıdır.
5. **Salt-okuma testi sınırı:** Doğrulama ajanına `Save`, `Reset` gibi kalıcı yazma araçlarını yasakla; test bitiminde `git status` ile çalışma ağacının değişmediğini doğrula.

---

## 2. Üretim ve Otomatik Test (Self-Test) Tasarımı

6. **Sayısal test ≠ görsel kalite:** Sayısal eşikler (`minΔE`, tek yönlülük vb.) geçse bile eksen dengesizliği veya solukluk gözden kaçabilir. Sayısal testin yanına mutlaka tek bakışta görsel özet (Genel Bakış / küçük resim ızgarası) ekle.
7. **Float → sRGB / disk yuvarlama payı:** Oklab gibi ara uzaylarda tam alt sınırda (`0.06`) geçen değerler sRGB'ye yazılıp geri okunduğunda `0.0599...` olup kural ihlali sayılabilir. Üretim alt sınırına küçük bir güvenlik payı bırak (ör. `0.065`).
8. **Eşitlik bozma (tie-breaker) yan etkisini ölç:** Aday seçiminde eşitliği tek bir metriğe (ör. gamut payı) bağlamak tüm çıktıları sessizce alt sınıra veya pencere kenarına yığabilir. Değişiklik sonrası dağılım/histogram kontrolü yap.
9. **Test kayıtlı durumu da kapsamalı:** Self-test yalnızca varsayılan `RerollOffset = 0` varsayımıyla değil, diskteki kayıtlı offset'ler ve kaydedilmiş asset'lerle de doğrulama yapmalıdır.
10. **Seed izolasyonu:** Bir level'ın üretimi komşu veya önceki level'ın sonucuna bağlı olmamalıdır; `Reroll` yalnızca ilgili level'ı değiştirmelidir.
11. **Tek sabit rapor dosyası:** Ara aşama self-test çıktılarını ayrı dosyalarda biriktirmek yerine sabit tek dosyaya yaz (`Docs/selftest_v2_son.md`); geçmiş aşama çıktıları git geçmişinde kalır.

---

## 3. Unity Proje Hijyeni ve Hata Önleme

12. **`Resources/` disiplini:** Kodda `Resources.Load` ile çağrılmayan fallback veya eski asset'leri (`DefaultLevel.asset` gibi) `Resources/` altında tutma; gereksiz yere build'e girer. `Assets/Data/` gibi bir klasöre taşı.
13. **GUID koruyarak güncelleme:** Var olan `ScriptableObject` asset'lerinin üzerine yazarken asset'i silip yeniden oluşturma; `EditorUtility.CopySerialized` kullan ki sahne ve liste referansları kopmasın.
14. **DOTween sahne güvenliği:** Özellikle döngüsel/sonsuz tween'lere `.SetLink(gameObject)` ekle; sahne yeniden yüklenirken `"target destroyed"` uyarıları oluşmasın.
15. **TMP dinamik font atlası:** Kullanılan karakterleri statik atlasa dahil et; aksi halde her Play sonrasında font `.asset` dosyası git'te değişmiş görünür.
16. **Dinamik grid ölçekleme ve sınır koruması:** Grid boyutu değiştiğinde sürükleme ofsetini parent ölçeğine böl (`offset / scale`); `Cols - 1` gibi bölenlerde tek boyutlu grid ihtimaline karşı sıfıra bölme (NaN) koruması ekle.
17. **İsimlendirme ve geçici mantık izolasyonu:** Asset adlarında sıfır dolgulu biçim (`Level_001`..`Level_100`) kullan; son level sonrası başa dönme (`WrapAfterLast`) gibi geçici davranışları tek yerde tut ve açıkça işaretle.
