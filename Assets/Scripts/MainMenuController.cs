using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private TMP_Text _playButtonText;
    [SerializeField] private TMP_Text _levelsCountText;
    [SerializeField] private LevelList _levelList;
    [SerializeField] private Button _levelSelectButton;
    [SerializeField] private LevelSelectPanel _levelSelectPanel;
    [SerializeField] private GameObject _settingsPanel;
    [SerializeField] private GameObject _helpPanel;
    [SerializeField] private GameObject _quitButton;
    [SerializeField] private RectTransform _logoTileA;
    [SerializeField] private RectTransform _logoTileB;

    private Sequence logoSeq;
    private bool isLoading;

    private int TotalLevels =>
        _levelList != null && _levelList.Levels != null && _levelList.Levels.Count > 0
            ? _levelList.Levels.Count
            : LevelProgress.DefaultTotalLevels;

    private void OnEnable()
    {
        LevelProgress.SnapshotApplied += RefreshUI; // bulut verisi gelince menu guncellenir
    }

    private void OnDisable()
    {
        LevelProgress.SnapshotApplied -= RefreshUI;
    }

    private void Awake()
    {
#if UNITY_ANDROID || UNITY_IOS
        Application.targetFrameRate = 60;
#endif
    }

    private void Start()
    {
        isLoading = false;
        LevelProgress.Normalize(TotalLevels); // eski kayıttaki 101 vb. kalıcı düzeltilir
        RefreshUI();

        if (_levelSelectButton != null)
            _levelSelectButton.interactable = _levelSelectPanel != null;

        if (_levelSelectPanel != null) _levelSelectPanel.Close();
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_helpPanel != null) _helpPanel.SetActive(false);

        if (_quitButton != null)
            _quitButton.SetActive(Application.platform == RuntimePlatform.Android);

        StartLogoMotion();
    }

    public void RefreshUI()
    {
        int max = LevelProgress.MaxUnlockedLevel;
        int total = TotalLevels;

        if (_playButtonText != null)
            _playButtonText.text = max > 1 ? $"CONTINUE · {LevelProgress.GetContinueLevel(total)}" : "PLAY";

        if (_levelsCountText != null)
            _levelsCountText.text = $"{Mathf.Min(max, total)} / {total}";
    }

    private void StartLogoMotion()
    {
        if (_logoTileA == null || _logoTileB == null) return;
        Vector2 posA = _logoTileA.anchoredPosition;
        Vector2 posB = _logoTileB.anchoredPosition;

        logoSeq = DOTween.Sequence()
            .AppendInterval(2.4f)
            .Append(_logoTileA.DOAnchorPos(posB, 0.55f).SetEase(Ease.InOutCubic))
            .Join(_logoTileB.DOAnchorPos(posA, 0.55f).SetEase(Ease.InOutCubic))
            .AppendInterval(1.2f)
            .Append(_logoTileA.DOAnchorPos(posA, 0.55f).SetEase(Ease.InOutCubic))
            .Join(_logoTileB.DOAnchorPos(posB, 0.55f).SetEase(Ease.InOutCubic))
            .SetLoops(-1, LoopType.Restart)
            .SetLink(gameObject);
        logoSeq.Play();
    }

    public void ClickedPlay()
    {
        if (isLoading) return;
        isLoading = true;
        LevelProgress.SelectLevel(LevelProgress.GetContinueLevel(TotalLevels));
        SceneLoader.LoadGameplay();
    }

    public void ClickedLevelSelect()
    {
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_helpPanel != null) _helpPanel.SetActive(false);
        if (_levelSelectPanel != null) _levelSelectPanel.Open();
    }

    public void ClickedSettings()
    {
        if (_levelSelectPanel != null) _levelSelectPanel.Close();
        if (_helpPanel != null) _helpPanel.SetActive(false);
        if (_settingsPanel != null) _settingsPanel.SetActive(!_settingsPanel.activeSelf);
    }

    public void ClickedHelp()
    {
        if (_levelSelectPanel != null) _levelSelectPanel.Close();
        if (_settingsPanel != null) _settingsPanel.SetActive(false);
        if (_helpPanel != null) _helpPanel.SetActive(!_helpPanel.activeSelf);
    }

    public void ClickedQuit() => Application.Quit();

    /// <summary>Android Geri tuşu. true = tuş tüketildi.</summary>
    public bool TryHandleBack()
    {
        // Sahne yükleniyor (menüden veya level seçme panelinden): yut.
        if (isLoading || (_levelSelectPanel != null && _levelSelectPanel.IsLoading)) return true;

        if (_settingsPanel != null && _settingsPanel.activeSelf)
        {
            var settingsUI = _settingsPanel.GetComponent<SettingsPanelUI>();
            if (settingsUI == null || !settingsUI.TryHandleBack())
                _settingsPanel.SetActive(false);
            return true;
        }

        if (_helpPanel != null && _helpPanel.activeSelf)
        {
            _helpPanel.SetActive(false);
            return true;
        }

        if (_levelSelectPanel != null && _levelSelectPanel.IsOpen)
        {
            _levelSelectPanel.Close();
            return true;
        }

        if (Application.platform == RuntimePlatform.Android)
        {
            Application.Quit();
            return true;
        }
        return false;
    }
}
