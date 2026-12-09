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

    private readonly List<Level> _levels = new List<Level>();
    private readonly List<Cell> _cells = new List<Cell>();
    private int _index;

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
            ColorSortGenerator.Fill(level, i, _baseSeed, _settings);
        }

        string msg = $"{count} level üretildi (seed {_baseSeed}). Kayıtlı reroll okunan: {fromSaved}.";
        Debug.Log("[LevelGenerator] " + msg);
        SetStatus(msg);
        Show(Mathf.Clamp(_index, 0, count - 1));
    }

    public void Reroll()
    {
        if (!HasLevels()) return;
        Level level = _levels[_index];
        level.RerollOffset++;
        ColorSortGenerator.Fill(level, _index, _baseSeed, _settings);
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
            Level l = _levels[i];
            int num = i + 1;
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
            if (de < worst) { worst = de; worstLevel = num; }
            if (de < _settings.MinPairwiseDeltaE)
                errors.Add($"L{num}: minΔE {de:F2} < {_settings.MinPairwiseDeltaE:F2}");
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

    // ---------------------------------------------------------------- önizleme

    private void Show(int index)
    {
        if (!HasLevels()) return;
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
        ClearCells();
        foreach (Level l in _levels)
            if (l != null) Destroy(l);
        _levels.Clear();
    }
}
