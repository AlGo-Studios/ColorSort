# ColorSort: Claude Çalışma Kuralları

Unity 6000.6.7f1 bulmaca oyunu. Bağlayıcı kurallar: `Docs/genel-kurallar.md` (her göreve başlamadan önce oku). Durum: `Docs/durum.md`.

## Çoklu-ajan düzeni ve model matrisi

`agy` = Antigravity CLI, `~/.local/bin/agy` (PATH'te yoksa tam yolu kullan). Her `agy` çağrısı ilgili worktree içinden (`cd`) yapılır.

| # | İş | Kim / model | Mod ve parametreler |
|---|---|---|---|
| 1 | Orkestrasyon, görev bölme, merge, Unity MCP, `.asset`/`.prefab`/`.unity` (GUID), commit | Claude Code ana oturum: Sonnet; büyük mimari kararlarda Opus | — |
| 2 | Çekirdek mantık ve çok-dosyalı refactor (`GameManager`, `Level`, `Cell`, `LevelProgress`) | Claude alt-ajanı, `isolation: "worktree"`: Sonnet; karmaşık/kritik işte Opus | yazma |
| 3 | Algoritma ve matematik (`ColorSortGenerator`, `Oklab`, zorluk/reroll) | Claude (Opus) + `agy` çapraz çalışma | `agy --model gemini-4-neon-high --print-timeout 480s` (çok karmaşık analizde `gemini-4-neon-xhigh`) |
| 4 | Çapraz peer review ve bug avı (Claude'un yazdığı kritik kod) | `agy` | `--model gemini-4-neon-high --mode=plan --output-format json --print-timeout 480s`; çekirdek/generator'da `gemini-4-neon-xhigh` |
| 5 | Bağımsız UI ve yardımcı modüller (`SettingsPanelUI`, `LevelSelect*`, `TutorialGuide`, `SafeArea`, `SoundFeedback`, `SceneLoader`) | `agy` | `--model gemini-4-neon-medium --mode=accept-edits --print-timeout 300s`; basit işte `gemini-4-carbon-medium`. Ayrı worktree + dar dosya sahipliği |
| 6 | EditMode testleri (`Assets/Tests/EditMode/`) | `agy` | `--model gemini-4-neon-medium --mode=accept-edits --print-timeout 300s`; kritik generator edge-case testlerinde `gemini-4-neon-high` |
| 7 | Geniş kod tarama, bağımlılık haritası, `Docs/` ve log özetleri | `agy` | `--model gemini-4-carbon-low --mode=plan --output-format json --print-timeout 300s`; detay gerekirse `gemini-4-carbon-medium` |

- Aynı anda en fazla 2–3 ağır `agy` ajanı. Salt-okuma görevleri serbestçe paralel.
- Her `agy` prompt'u şunları içerir: net kapsam, **dokunabileceği dosya listesi**, dokunmaması gerekenler, beklenen çıktı biçimi.

### `agy` kullanım notları (2026-12-14 duman testinden)
- `--mode=plan` Bash'i ve MCP araçlarını reddeder. Salt-okuma prompt'larına **"Terminal/Bash kullanma; yalnızca dosya listeleme ve okuma araçlarını kullan"** yaz. Bu yazılmazsa ajan Bash'i dener, reddedilir ve hiçbir şey üretmeden `SUCCESS` döner.
- `status: "SUCCESS"`, işin yapıldığını göstermez. Her zaman `response` alanını ve `denied_actions` listesini kontrol et.
- Prompt'ta istenen JSON biçimini açıkça şablonla ver. Gerekirse `--json-schema` kullan.
- Tüm `Assets/Scripts` taraması `gemini-4-carbon-low` ile yaklaşık 165 sn sürdü; bu yüzden tarama sınırı 300 sn. Daha geniş taramaları böl.
- Efor ayrıca `--effort` ile de verilebilir. Bu projede efor model adıyla seçilir (`-low/-medium/-high/-xhigh`).
- Prompt'u kabukta tek tırnak içinde verme: Türkçe ek kesmeleri (`level'ı`) tırnağı kapatır ve `agy` hiç çalışmaz (`parse error`). Prompt'u heredoc ile bir dosyaya yaz, `-p "$(cat dosya)"` ile ver.
- Zaman aşımında (`status: "ERROR"`, `DEADLINE_EXCEEDED`, boş `response`) baştan başlatma. Aynı konuşmayı `--conversation <conversation_id>` ile sürdür ve "Yeni dosya okuma, yalnızca JSON döndür" de. 2026-12-14'te neon-high kod review'ü 480 sn'yi aştı, sürdürülünce sonuç verdi.

## İzolasyon (Unity'ye özgü)
- Her yazma ajanı ayrı worktree kullanır: `git worktree add ../ColorSort-wt/<görev> -b agent/<görev>`. Proje klasörünün içinde (özellikle `Assets/` altında) worktree açılmaz.
- Merge öncesinde `git diff --name-only main...agent/<görev>` çıktısı sahiplik listesiyle karşılaştırılır. Liste dışında kalan değişiklik reddedilir.
- Worktree'de Unity açılmaz. Derleme ve Play doğrulaması yalnızca ana checkout'ta, merge sonrasında yapılır.
- Ajanlar `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.csproj`, `ProjectSettings/` ve `*.meta` dosyalarına dokunmaz. Yeni `.cs` dosyalarının `.meta`'sını Unity üretir; ana oturum commit eder.
- `.asset`/`.unity`/`.prefab` değişiklikleri paralel yapılmaz. Bunları yalnızca ana oturum yapar (Unity MCP üzerinden), GUID korunur (`EditorUtility.CopySerialized`; silip yeniden oluşturma yok).
- Merge sırası: çekirdek, sonra bağımlı modüller, sonra testler. İşi biten worktree'ler diff'e bakıldıktan sonra `git worktree remove` ile kaldırılır ve branch'leri silinir.

## Doğrulama
- Her merge'den sonra Unity MCP `GetConsoleLogs` ile 0 derleme hatası beklenir. Generator'a dokunulduysa `GeneratorSelfTest` çalıştırılır ve sonuç `Docs/selftest_v2_son.md` dosyasına yazılır.
- Test ve review ajanına beklenen değer verilmez. Ajan yalnızca okuduğunu raporlar, okuyamadığını "kontrol edilemedi" diye yazar, kısaltma kullanmaz. Doğrulama ajanlarına kayıt/reset araçları yasaktır; iş bitince `git status` ile kontrol edilir.
- Alata font asset'indeki dinamik atlas diff'leri geri alınmaz, commit'e girer.
- Unity MCP `RunCommand` içinde `System.Reflection` yasaktır. Private alanlara `SerializedObject(...).FindProperty(...)` ile ulaş; serileştirilmemiş alanları sahnede görünen nesnelerden (aktif nesneler, sibling sırası) çıkar. Eskimiş `FindFirstObjectByType` yerine `FindAnyObjectByType` kullan.
- Unity Editor arka plandayken Play döngüsü ilerlemez (`Time.frameCount` takılı kalır, `Start` çalışmaz). Doğrudan metot çağrıları (ör. menü tuşları) test edilebilir, ama sahne yükleme sonrası oyun içi kontrol yapılamaz. Bunu "kontrol edilemedi" diye raporla ve kullanıcıdan Unity'ye odaklanıp elle oynamasını iste.
- Player script derlemesi build almadan `PlayerBuildInterface.CompilePlayerScripts` ile Android, iOS ve WebGL için ayrı ayrı kontrol edilebilir (platform `#if` blokları için).
- Commit ve push yalnızca kullanıcı onayıyla yapılır.
