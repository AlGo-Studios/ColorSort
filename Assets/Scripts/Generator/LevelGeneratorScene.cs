using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// LevelGenerator sahnesi (yalnızca editörde, Play modunda kullanılır).
/// Üretim mantığı yoktur: yalnızca ColorSortGenerator.Fill / MinPairwiseDeltaE çağırır.
/// </summary>
public class LevelGeneratorScene : MonoBehaviour
{
    private const string LevelsFolder = "Assets/Levels";
    private const string LevelListPath = LevelsFolder + "/LevelList.asset";

    [Header("Veri")]
    [SerializeField] private GeneratorSettings _settings;
    [SerializeField] private LevelList _levelList;
    [SerializeField] private int _baseSeed = 12345;
    [SerializeField] private int _levelCount = 100;

    [Header("Önizleme")]
    [SerializeField] private Cell _cellPrefab;
    [SerializeField] private Transform _gridParent;
    [SerializeField] private RectTransform _gridArea;
    [SerializeField, Range(0f, 0.5f)] private float _padding = 0.05f;
    [SerializeField] private Sprite _lockDotSprite;
    [SerializeField] private float _lockDotSize = 0.18f;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI _infoText;
    [SerializeField] private TextMeshProUGUI _statusText;
    [SerializeField] private Button _generateAllButton;
    [SerializeField] private Button _prevButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _rerollButton;
    [SerializeField] private Button _validateButton;
    [SerializeField] private Button _saveButton;
    [SerializeField] private Button _overviewButton;

    [Header("Genel bakış")]
    [SerializeField] private int _overviewColumns = 10;
    [Tooltip("Küçük resimde hücre başına piksel.")]
    [SerializeField] private int _thumbCellPixels = 12;
    [SerializeField] private Color _failFrameColor = new Color(0.9f, 0.1f, 0.1f, 1f);
    [Tooltip("Hata değil, bilgi: taban ≤ minΔE < hedef (self-test'teki bilgi satırı).")]
    [SerializeField] private Color _warnFrameColor = new Color(0.95f, 0.75f, 0.1f, 1f);
    [Tooltip("Çerçeve kalınlığı (canvas birimi).")]
    [SerializeField] private float _frameThickness = 6f;
    [Tooltip("Genel bakışta kamera arka planı (önce/sonra görüntüleri karşılaştırılabilir olsun diye sabit).")]
    [SerializeField] private Color _overviewBackground = new Color(0.94f, 0.94f, 0.94f, 1f);

    private readonly List<Level> _levels = new List<Level>();
    private readonly List<Cell> _cells = new List<Cell>();
    // Generator'ın gamut dışı aday döndürdüğü level'lar (Fill bilgisi; asset'e yazılmaz, kayıttan yüklenenler için bilinmez).
    private readonly HashSet<Level> _outOfGamut = new HashSet<Level>();
    private int _index;

    private RectTransform _overviewRoot;
    private readonly List<Texture2D> _thumbTextures = new List<Texture2D>();
    private bool OverviewOpen => _overviewRoot != null;

    private void Awake()
    {
        if (_settings == null)
        {
            Debug.LogWarning("[LevelGenerator] GeneratorSettings atanmamış; varsayılan değerler kullanılıyor.");
            _settings = ScriptableObject.CreateInstance<GeneratorSettings>();
        }
#if UNITY_EDITOR
        if (_levelList == null) _levelList = AssetDatabase.LoadAssetAtPath<LevelList>(LevelListPath);
#endif
        _generateAllButton.onClick.AddListener(GenerateAll);
        _prevButton.onClick.AddListener(() => Show(_index - 1));
        _nextButton.onClick.AddListener(() => Show(_index + 1));
        _rerollButton.onClick.AddListener(Reroll);
        _validateButton.onClick.AddListener(Validate);
        _saveButton.onClick.AddListener(Save);
        if (_overviewButton != null) _overviewButton.onClick.AddListener(ToggleOverview);
        UpdateInfo();
        SetStatus("Generate All ile başla.");
    }

    // ---------------------------------------------------------------- butonlar

    public void GenerateAll()
    {
        int count = Mathf.Max(1, _levelCount);
        if (_levels.Count > count) _levels.RemoveRange(count, _levels.Count - count);

        int fromSaved = 0;
        for (int i = 0; i < count; i++)
        {
            Level level;
            if (i < _levels.Count)
            {
                level = _levels[i]; // bellekteki reroll'lar korunur
            }
            else
            {
                level = ScriptableObject.CreateInstance<Level>();
                level.name = LevelName(i);
                level.RerollOffset = SavedRerollOffset(i);
                if (level.RerollOffset != 0) fromSaved++;
                _levels.Add(level);
            }
            ColorSortGenerator.Fill(level, i, _baseSeed, _settings, out var info);
            SetGamut(level, info);
        }

        string msg = $"{count} level üretildi (seed {_baseSeed}). Kayıtlı reroll okunan: {fromSaved}.";
        Debug.Log("[LevelGenerator] " + msg);
        SetStatus(msg);
        _index = Mathf.Clamp(_index, 0, count - 1);
        if (OverviewOpen) BuildOverview();
        else Show(_index);
    }

    public void Reroll()
    {
        if (!HasLevels()) return;
        Level level = _levels[_index];
        level.RerollOffset++;
        ColorSortGenerator.Fill(level, _index, _baseSeed, _settings, out var info);
        SetGamut(level, info);
        SetStatus($"Level {_index + 1} reroll → offset {level.RerollOffset}.");
        Show(_index);
    }

    public void Validate()
    {
        if (!HasLevels()) return;
        var errors = new List<string>();
        float worst = float.PositiveInfinity;
        int worstLevel = 0;

        for (int i = 0; i < _levels.Count; i++)
        {
            float de = CheckLevel(_levels[i], i + 1, errors);
            if (de < worst) { worst = de; worstLevel = i + 1; }
        }

        string summary = errors.Count == 0
            ? $"Validate OK: {_levels.Count} level. En düşük minΔE {worst:F2} (L{worstLevel})."
            : $"Validate: {errors.Count} hata / {_levels.Count} level. En düşük minΔE {worst:F2} (L{worstLevel}).";

        if (errors.Count == 0)
        {
            Debug.Log("[LevelGenerator] " + summary);
            SetStatus(summary);
        }
        else
        {
            Debug.LogWarning("[LevelGenerator] " + summary + "\n" + string.Join("\n", errors));
            int shown = Mathf.Min(3, errors.Count);
            SetStatus(summary + "\n" + string.Join("\n", errors.GetRange(0, shown)) + (errors.Count > shown ? "\n…" : ""));
        }
    }

    public void Save()
    {
#if UNITY_EDITOR
        if (!HasLevels()) return;

        int existing = 0;
        for (int i = 0; i < _levels.Count; i++)
            if (AssetDatabase.LoadAssetAtPath<Level>(LevelPath(i)) != null) existing++;

        if (existing > 0 && !EditorUtility.DisplayDialog("Level'ları kaydet",
                $"{existing} level asset'i zaten var ve üzerine yazılacak ({LevelsFolder}). Devam edilsin mi?",
                "Kaydet", "İptal"))
        {
            SetStatus("Save iptal edildi.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(LevelsFolder)) AssetDatabase.CreateFolder("Assets", "Levels");

        LevelList list = AssetDatabase.LoadAssetAtPath<LevelList>(LevelListPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<LevelList>();
            AssetDatabase.CreateAsset(list, LevelListPath);
        }
        list.Levels.Clear();

        for (int i = 0; i < _levels.Count; i++)
        {
            string path = LevelPath(i);
            Level asset = AssetDatabase.LoadAssetAtPath<Level>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<Level>();
                EditorUtility.CopySerialized(_levels[i], asset);
                asset.name = LevelName(i);
                AssetDatabase.CreateAsset(asset, path);
            }
            else
            {
                // GUID ve referanslar korunur.
                EditorUtility.CopySerialized(_levels[i], asset);
                asset.name = LevelName(i);
                EditorUtility.SetDirty(asset);
            }
            list.Levels.Add(asset);
        }

        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        _levelList = list;

        string msg = $"{_levels.Count} level kaydedildi ({existing} üzerine yazıldı) + LevelList.";
        Debug.Log("[LevelGenerator] " + msg);
        SetStatus(msg);
#else
        SetStatus("Save yalnızca editörde çalışır.");
#endif
    }

    /// <summary>
    /// Level başına eşik kontrolü (Validate ve genel bakıştaki çerçeve aynı kontrolü kullanır; ölçüt self-test'le aynı).
    /// Hata (kırmızı): minΔE &lt; taban (GetMinDeltaEFloor), gamut dışı, çamur hücre, arka plan ΔE &lt; eşik.
    /// Bilgi (sarı, hata değil): taban ≤ minΔE &lt; hedef (MinPairwiseDeltaE); <paramref name="infos"/>'a eklenir. minΔE döner.
    /// </summary>
    private float CheckLevel(Level l, int num, List<string> errors, List<string> infos = null)
    {
        if (l.Solution == null || l.Solution.Count != l.Row * l.Col)
        {
            errors.Add($"L{num}: Solution.Count {l.Solution?.Count} != {l.Row * l.Col}");
        }
        else
        {
            int mismatch = 0;
            for (int r = 0; r < l.Row; r++)
                for (int c = 0; c < l.Col; c++)
                    if (l.Solution[r * l.Col + c] != Level.GradientColor(l, r, c)) mismatch++;
            if (mismatch > 0) errors.Add($"L{num}: {mismatch} hücre GradientColor ile uyuşmuyor");
        }

        float de = ColorSortGenerator.MinPairwiseDeltaE(l);
        float floor = _settings.GetMinDeltaEFloor(l.Row);
        if (de < floor)
            errors.Add($"L{num}: minΔE {de:F2} < taban {floor:F2}");
        else if (de < _settings.MinPairwiseDeltaE)
            infos?.Add($"L{num}: minΔE {de:F2} hedefin ({_settings.MinPairwiseDeltaE:F2}) altında, tabanın ({floor:F2}) üstünde");

        if (_outOfGamut.Contains(l)) errors.Add($"L{num}: gamut dışı hücre var");
        int mud = 0;
        float bgDE = float.PositiveInfinity;
        Vector3 bgLab = Oklab.FromSrgb(l.BackGroundColor);
        for (int r = 0; r < l.Row; r++)
            for (int c = 0; c < l.Col; c++)
            {
                Color cell = Level.GradientColor(l, r, c);
                if (ColorSortGenerator.IsMud(cell, _settings)) mud++;
                bgDE = Mathf.Min(bgDE, (Oklab.FromSrgb(cell) - bgLab).magnitude * 100f);
            }
        if (mud > 0) errors.Add($"L{num}: çamur hücre {mud}");
        if (bgDE < _settings.MinBackgroundDeltaE) errors.Add($"L{num}: arka plan ΔE {bgDE:F2} < {_settings.MinBackgroundDeltaE:F2}");
        return de;
    }

    private void SetGamut(Level l, ColorSortGenerator.ColorInfo info)
    {
        if (info.OutOfGamut) _outOfGamut.Add(l);
        else _outOfGamut.Remove(l);
    }

    // ---------------------------------------------------------------- genel bakış

    public void ToggleOverview()
    {
        if (OverviewOpen)
        {
            Show(_index);
            return;
        }
        if (_levels.Count == 0) LoadSavedLevels();
        if (!HasLevels()) return;
        BuildOverview();
    }

    /// <summary>Generate All yapılmadıysa kayıtlı level'ların kopyaları belleğe alınır (asset'lere dokunulmaz).</summary>
    private void LoadSavedLevels()
    {
        int count = Mathf.Max(1, _levelCount);
        for (int i = 0; i < count; i++)
        {
            Level saved = null;
            if (_levelList != null && _levelList.Levels != null && i < _levelList.Levels.Count)
                saved = _levelList.Levels[i];
#if UNITY_EDITOR
            if (saved == null) saved = AssetDatabase.LoadAssetAtPath<Level>(LevelPath(i));
#endif
            if (saved == null) break;
            Level copy = Instantiate(saved);
            copy.name = LevelName(i);
            _levels.Add(copy);
        }
        if (_levels.Count > 0) SetStatus($"{_levels.Count} kayıtlı level yüklendi (bellekte kopya).");
    }

    /// <summary>Tüm level'ları _gridArea içinde küçük resim ızgarası olarak çizer. Tıklama → önizleme.</summary>
    private void BuildOverview()
    {
        DestroyOverview();
        ClearCells();
        _gridParent.gameObject.SetActive(false);
        Camera.main.backgroundColor = _overviewBackground;

        RectTransform area = _gridArea != null ? _gridArea : (RectTransform)_infoText.canvas.transform;
        Canvas.ForceUpdateCanvases();

        int cols = Mathf.Max(1, _overviewColumns);
        int rows = Mathf.CeilToInt(_levels.Count / (float)cols);
        float tile = Mathf.Min(area.rect.width / cols, area.rect.height / rows);

        var rootGo = new GameObject("Overview", typeof(RectTransform));
        _overviewRoot = (RectTransform)rootGo.transform;
        _overviewRoot.SetParent(area, false);
        _overviewRoot.anchorMin = _overviewRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _overviewRoot.sizeDelta = new Vector2(tile * cols, tile * rows);

        var errors = new List<string>();
        var infos = new List<string>();
        var failed = new List<string>();
        var warned = new List<string>();
        for (int i = 0; i < _levels.Count; i++)
        {
            Level l = _levels[i];
            errors.Clear();
            infos.Clear();
            CheckLevel(l, i + 1, errors, infos);
            bool fail = errors.Count > 0;
            bool warn = !fail && infos.Count > 0;
            if (fail) failed.Add($"L{i + 1}");
            if (warn) warned.Add($"L{i + 1}");

            int r = i / cols, c = i % cols;
            RectTransform t = NewUi($"L{i + 1:000}", _overviewRoot);
            t.anchorMin = new Vector2((float)c / cols, 1f - (float)(r + 1) / rows);
            t.anchorMax = new Vector2((float)(c + 1) / cols, 1f - (float)r / rows);
            t.offsetMin = t.offsetMax = Vector2.zero;

            // Çerçeve: hata kırmızı, hedef altı taban üstü sarı, değilse görünmez (tıklama yine de alınır).
            var frame = t.gameObject.AddComponent<Image>();
            frame.color = fail ? _failFrameColor : warn ? _warnFrameColor : new Color(0f, 0f, 0f, 0f);
            int index = i;
            t.gameObject.AddComponent<Button>().onClick.AddListener(() => Show(index));

            RectTransform bg = NewUi("Bg", t);
            Stretch(bg, _frameThickness);
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.color = l.BackGroundColor;
            bgImage.raycastTarget = false;

            RectTransform thumb = NewUi("Thumb", bg);
            Stretch(thumb, tile * 0.05f);
            var raw = thumb.gameObject.AddComponent<RawImage>();
            raw.texture = BuildThumbnail(l);
            raw.raycastTarget = false;
        }

        if (_infoText != null)
            _infoText.text = $"Genel bakış   •   {_levels.Count} level\n" +
                             $"Hata (kırmızı): {failed.Count}   •   Hedef altı, taban üstü (sarı): {warned.Count}\n" +
                             "<size=70%>Küçük resme tıkla → önizleme</size>";
        Debug.Log($"[LevelGenerator] Genel bakış: kırmızı {failed.Count} [{string.Join(", ", failed)}], " +
                  $"sarı {warned.Count} [{string.Join(", ", warned)}]");
        SetOverviewButtonLabel("Önizleme");
    }

    /// <summary>Hücre başına _thumbCellPixels px; kilitli hücrenin ortasında önizlemedeki gibi nokta.</summary>
    private Texture2D BuildThumbnail(Level l)
    {
        int px = Mathf.Max(3, _thumbCellPixels);
        var tex = new Texture2D(l.Col * px, l.Row * px, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        var locked = new HashSet<Vector2Int>(l.LockedCells ?? new List<Vector2Int>());
        var pixels = new Color32[tex.width * tex.height];
        int dot = Mathf.Max(1, Mathf.RoundToInt(px * 0.34f));
        int dotFrom = (px - dot) / 2;

        for (int row = 0; row < l.Row; row++)
            for (int col = 0; col < l.Col; col++)
            {
                Color cell = Level.GradientColor(l, row, col);
                Color dotColor = cell;
                if (locked.Contains(new Vector2Int(row, col)))
                {
                    float luminance = 0.299f * cell.r + 0.587f * cell.g + 0.114f * cell.b;
                    dotColor = luminance > 0.55f
                        ? Color.Lerp(cell, Color.black, 0.6f)
                        : Color.Lerp(cell, Color.white, 0.8f);
                }
                for (int y = 0; y < px; y++)
                    for (int x = 0; x < px; x++)
                    {
                        bool inDot = x >= dotFrom && x < dotFrom + dot && y >= dotFrom && y < dotFrom + dot;
                        pixels[(row * px + y) * tex.width + col * px + x] = inDot ? dotColor : cell;
                    }
            }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        _thumbTextures.Add(tex);
        return tex;
    }

    private void DestroyOverview()
    {
        if (_overviewRoot != null)
        {
            _overviewRoot.gameObject.SetActive(false);
            Destroy(_overviewRoot.gameObject);
            _overviewRoot = null;
        }
        foreach (Texture2D t in _thumbTextures)
            if (t != null) Destroy(t);
        _thumbTextures.Clear();
        if (_gridParent != null) _gridParent.gameObject.SetActive(true);
        SetOverviewButtonLabel("Genel Bakış");
    }

    private void SetOverviewButtonLabel(string label)
    {
        if (_overviewButton == null) return;
        var text = _overviewButton.GetComponentInChildren<TextMeshProUGUI>();
        if (text != null) text.text = label;
    }

    private static RectTransform NewUi(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    // ---------------------------------------------------------------- önizleme

    private void Show(int index)
    {
        if (!HasLevels()) return;
        if (OverviewOpen) DestroyOverview();
        _index = (index % _levels.Count + _levels.Count) % _levels.Count;
        Level level = _levels[_index];

        ClearCells();
        Camera.main.backgroundColor = level.BackGroundColor;

        var locked = new HashSet<Vector2Int>(level.LockedCells ?? new List<Vector2Int>());
        for (int row = 0; row < level.Row; row++)
        {
            for (int col = 0; col < level.Col; col++)
            {
                Color color = Level.GradientColor(level, row, col);
                Cell cell = Instantiate(_cellPrefab, _gridParent);
                cell.Init(color, col, row);
                cell.transform.DOKill();
                cell.transform.localScale = Vector3.one;
                if (locked.Contains(new Vector2Int(row, col))) AddLockDot(cell, color);
                _cells.Add(cell);
            }
        }

        LayoutGrid(level);
        UpdateInfo();
    }

    /// <summary>Yalnızca bu sahnede: kilitli hücreye küçük nokta (Cell.prefab değişmez).</summary>
    private void AddLockDot(Cell cell, Color cellColor)
    {
        var dot = new GameObject("LockDot");
        dot.transform.SetParent(cell.transform, false);
        dot.transform.localScale = Vector3.one * _lockDotSize;
        var sr = dot.AddComponent<SpriteRenderer>();
        sr.sprite = _lockDotSprite;
        sr.sortingOrder = 2;
        float luminance = 0.299f * cellColor.r + 0.587f * cellColor.g + 0.114f * cellColor.b;
        sr.color = luminance > 0.55f ? new Color(0f, 0f, 0f, 0.6f) : new Color(1f, 1f, 1f, 0.8f);
    }

    /// <summary>Grid'i _gridArea'ya (yoksa kamera görünümüne) sığdırıp ortalar.</summary>
    private void LayoutGrid(Level level)
    {
        Vector3 center;
        float w, h;
        if (_gridArea != null)
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            _gridArea.GetWorldCorners(corners); // 0 = sol alt, 2 = sağ üst
            center = (corners[0] + corners[2]) * 0.5f;
            w = corners[2].x - corners[0].x;
            h = corners[2].y - corners[0].y;
        }
        else
        {
            Camera cam = Camera.main;
            center = cam.transform.position;
            h = cam.orthographicSize * 2f;
            w = h * cam.aspect;
        }

        float cellSize = Mathf.Min(w / level.Col, h / level.Row) * (1f - _padding);
        _gridParent.localScale = Vector3.one * cellSize;
        _gridParent.position = new Vector3(
            center.x - (level.Col - 1) * 0.5f * cellSize,
            center.y - (level.Row - 1) * 0.5f * cellSize,
            _gridParent.position.z);
    }

    private void ClearCells()
    {
        foreach (Cell cell in _cells)
        {
            if (cell == null) continue;
            cell.transform.DOKill();
            cell.gameObject.SetActive(false); // Destroy kare sonunda; aynı karede eski hücre görünmesin
            Destroy(cell.gameObject);
        }
        _cells.Clear();
    }

    // ---------------------------------------------------------------- yardımcılar

    private void UpdateInfo()
    {
        if (_infoText == null) return;
        if (_levels.Count == 0)
        {
            _infoText.text = $"Level — / {_levelCount}\nSeed {_baseSeed}";
            return;
        }
        Level l = _levels[_index];
        int lockedCount = l.LockedCells?.Count ?? 0;
        float de = ColorSortGenerator.MinPairwiseDeltaE(l);
        var sb = new StringBuilder();
        sb.Append($"Level {_index + 1} / {_levels.Count}   •   {l.Row}x{l.Col}\n");
        sb.Append($"Kilit {lockedCount}   •   min ΔE {de:F2}\n");
        sb.Append($"<size=70%>Seed {l.Seed}   •   Reroll {l.RerollOffset}   •   Zorluk {l.Difficulty:F2}</size>");
        _infoText.text = sb.ToString();
    }

    private void SetStatus(string msg)
    {
        if (_statusText != null) _statusText.text = msg;
    }

    private bool HasLevels()
    {
        if (_levels.Count > 0) return true;
        SetStatus("Önce Generate All.");
        return false;
    }

    private int SavedRerollOffset(int i)
    {
        if (_levelList != null && _levelList.Levels != null && i < _levelList.Levels.Count && _levelList.Levels[i] != null)
            return _levelList.Levels[i].RerollOffset;
#if UNITY_EDITOR
        Level saved = AssetDatabase.LoadAssetAtPath<Level>(LevelPath(i));
        if (saved != null) return saved.RerollOffset;
#endif
        return 0;
    }

    private static string LevelName(int i) => $"Level_{i + 1:000}";
    private static string LevelPath(int i) => $"{LevelsFolder}/{LevelName(i)}.asset";

    private void OnDestroy()
    {
        DestroyOverview();
        ClearCells();
        foreach (Level l in _levels)
            if (l != null) Destroy(l);
        _levels.Clear();
        _outOfGamut.Clear();
    }
}
