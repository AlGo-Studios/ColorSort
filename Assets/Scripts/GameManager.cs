using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class GameManager : MonoBehaviour
{
    public const string LevelKey = "Level";

    public static int Rows;
    public static int Cols;

    [SerializeField] private LevelList _levelList;
    [Tooltip("Yedek: _levelList boş/atanmamışsa kullanılır.")]
    [SerializeField] private Level _currentlevelData;
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _movesText;
    [SerializeField] private TMP_Text _bestText;
    [SerializeField] private Transform _playButtonTransform;
    [SerializeField] private Transform _gridParent;
    [SerializeField] private Transform _nextButtonTransform;
    [SerializeField] private Cell _cellPrefab;
    [Tooltip("Grid'in sığdırılacağı UI alanı (SafeArea altında). Boşsa GridParent'ın sahnedeki konum/ölçeği kullanılır.")]
    [SerializeField] private RectTransform _gridArea;
    [SerializeField, Range(0f, 0.5f)] private float _padding = 0.05f;
    [SerializeField] private GameObject _pausePanel;
    [SerializeField] private GameObject _losePanel;
    [SerializeField] private GameObject _winPanel;
    [SerializeField, Tooltip("WinPanel üzerindeki CanvasGroup")] private CanvasGroup _winPanelGroup;
    [SerializeField] private WinConfetti _winConfetti;
    [SerializeField] private TMP_Text _winMovesText;
    [SerializeField] private TMP_Text _winBestText;
    [SerializeField] private GameObject _pauseButton;
    [SerializeField] private GameObject _tutorialHint;
    [SerializeField] private TMP_Text _tutorialBannerText;
    [SerializeField] private TutorialGuide _tutorialGuide;
    [Tooltip("Ipucu butonu (kuruluma sonra baglanir; bos olabilir).")]
    [SerializeField] private UnityEngine.UI.Button _hintButton;
    [SerializeField] private TMP_Text _hintCountText;
    [SerializeField] private GameObject _adOfferPanel;
    [SerializeField] private TMP_Text _adOfferStatusText;
    [SerializeField] private UnityEngine.UI.Button _adOfferWatchButton;
    [SerializeField] private GameObject _hintAdBadge;


    private int levelNum;
    private int moveNum;
    private int bestNum;

    private bool hasGameStarted;
    private bool hasGameFinished;
    private bool isPaused;
    private bool isCelebrating; // kazanma kutlaması sürüyor: Back ve butonlar yutulur
    private Sequence winSequence;
    private Tween winPanelFade;
    private bool winPanelOpened; // OpenWinPanel/OpenWinPanelNow bir kez çalışır
    private bool isLeaving; // sahneden ayrılma başladı (PrepareToLeave): Back tuşu yutulur
    private bool canMove;
    private bool canStartClicking;
    private bool tutorialActive;
    private bool isTutorialLevel;
    private bool adOfferOpen;

    private Tween playStartTween;
    private Tween playNextTween;

    private Cell[,] cells;
    private Color[,] correctColors;

    // Calisma zamani ipucu kilitleri (row, col); Level asset'ine yazilmaz, sahne yeniden yuklenince sifirlanir.
    private readonly HashSet<Vector2Int> hintLocked = new HashSet<Vector2Int>();

    private Cell selectedCell;
    private Cell movedCell;
    private Vector2 startPos;
    private int activeFingerId = -1; // -1: fare yolu / aktif parmak yok
    private Vector2 lastPointerScreenPos;

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void Awake()
    {
#if UNITY_ANDROID || UNITY_IOS
        Application.targetFrameRate = 60;
#endif
        hasGameFinished = false;
        isPaused = false;
        adOfferOpen = false;
        canMove = false;
        canStartClicking = false;
        hasGameStarted = false;
    }

    private void OnEnable()
    {
        LevelProgress.HintsChanged += RefreshHintUI;
        RewardedAdService.StateChanged += RefreshHintUI;
    }

    private void OnDisable()
    {
        LevelProgress.HintsChanged -= RefreshHintUI;
        RewardedAdService.StateChanged -= RefreshHintUI;
    }

    private void Start()
    {
        LevelProgress.Normalize(TotalLevels); // eski kayıttaki 101 vb. kalıcı düzeltilir
        levelNum = LevelProgress.WrapLevel(LevelProgress.CurrentLevel, TotalLevels);
        isTutorialLevel = levelNum == 1 && !LevelProgress.IsTutorialDone;

        Level listLevel = _levelList != null ? _levelList.GetLevel(levelNum) : null;
        if (listLevel != null) _currentlevelData = listLevel;

        Rows = _currentlevelData.Row;
        Cols = _currentlevelData.Col;

        moveNum = 0;
        bestNum = isTutorialLevel ? 0 : PlayerPrefs.GetInt("Best" + levelNum.ToString(), 0);
        _levelText.text = isTutorialLevel ? "TUT" : levelNum.ToString();
        _movesText.text = moveNum.ToString();
        _bestText.text = bestNum.ToString();

        DOTween.defaultAutoPlay = AutoPlay.None;

        playStartTween = _playButtonTransform
            .DOScale(_playButtonTransform.localScale * 1.1f, 1f)
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
        playStartTween.Play();

        if (_pausePanel != null) _pausePanel.SetActive(false);
        if (_losePanel != null) _losePanel.SetActive(false);
        if (_winPanel != null) _winPanel.SetActive(false);
        if (_adOfferPanel != null) _adOfferPanel.SetActive(false);
        if (_pauseButton != null) _pauseButton.SetActive(true);
        if (_tutorialGuide != null) _tutorialGuide.SetVisible(false);
        if (_tutorialHint != null)
        {
            _tutorialHint.SetActive(isTutorialLevel);
            if (isTutorialLevel && _tutorialBannerText != null)
                _tutorialBannerText.text = "TAP PLAY TO START";
        }

        RefreshHintUI();
        LayoutGrid();
        SpawnCells();
    }

    /// <summary>Grid'i _gridArea'ya sığdırıp ortalar; hücreler GridParent'ın local uzayında (col, row) konumunda kalır.</summary>
    private void LayoutGrid()
    {
        lastSafeArea = Screen.safeArea;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);

        if (_gridArea == null) return; // geri uyum: sahnedeki sabit konum/ölçek

        // Canvas Screen Space – Camera ve aynı ortografik kamera: köşeler doğrudan dünya koordinatı.
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        _gridArea.GetWorldCorners(corners); // 0 = sol alt, 2 = sağ üst
        Vector3 center = (corners[0] + corners[2]) * 0.5f;
        float w = corners[2].x - corners[0].x;
        float h = corners[2].y - corners[0].y;
        if (w <= 0f || h <= 0f) return;

        float cellSize = Mathf.Min(w / Cols, h / Rows) * (1f - _padding);
        _gridParent.localScale = Vector3.one * cellSize;
        _gridParent.position = new Vector3(
            center.x - (Cols - 1) * 0.5f * cellSize,
            center.y - (Rows - 1) * 0.5f * cellSize,
            _gridParent.position.z);
    }

    private void LateUpdate()
    {
        if (_tutorialGuide != null)
            _tutorialGuide.SetVisible(tutorialActive && canMove && selectedCell == null
                                      && !isPaused && !hasGameFinished && !adOfferOpen);

        // Ekran / safe area değişince yeniden yerleşim; sürükleme sırasında ertelenir.
        if (selectedCell != null) return;
        if (Screen.safeArea != lastSafeArea
            || Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y)
            LayoutGrid();
    }

    private void SpawnCells()
    {
        hintLocked.Clear();
        cells = new Cell[_currentlevelData.Row, _currentlevelData.Col];
        correctColors = new Color[_currentlevelData.Row, _currentlevelData.Col];

        Camera.main.backgroundColor = _currentlevelData.BackGroundColor;

        for (int x = 0; x < Rows; x++)
        {
            for (int y = 0; y < Cols; y++)
            {
                Color currentColor = Level.GradientColor(_currentlevelData, x, y);
                correctColors[x, y] = currentColor;
                cells[x, y] = Instantiate(_cellPrefab, _gridParent);
                bool isLocked = IsLocked(x, y);
                cells[x, y].Init(currentColor, y, x, isLocked);
            }
        }
    }

    public void ClickedPlayButton()
    {
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (cells[i, j].IsStartTweenPlaying) return;
            }
        }

        playStartTween.Kill();
        playStartTween = null;

        if (isTutorialLevel)
        {
            // Öğretici level'da yalnızca merkezdeki iki komşu karoyu değiştir (tek hamlede çözülür).
            SwapCells(1, 1, 1, 2);
        }
        else
        {
            int shuffleAttempts = 0;
            do
            {
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Cols; j++)
                {
                    if (IsLocked(i, j))
                    {
                        continue;
                    }

                    int swapX, swapY;
                    do
                    {
                        swapX = Random.Range(0, Rows);
                        swapY = Random.Range(0, Cols);
                    } while (IsLocked(swapX, swapY));
                    SwapCells(i, j, swapX, swapY);
                }
            }
            shuffleAttempts++;
            } while (IsSolved() && shuffleAttempts < 100);
        }

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                cells[i, j].AnimateStartPosition();
            }
        }

        hasGameStarted = true;
        _playButtonTransform.gameObject.SetActive(false);
        RefreshHintUI();
    }

    private void Update()
    {
        if (isPaused || hasGameFinished || adOfferOpen) return;

        if (!hasGameStarted) return;

        if (!canStartClicking)
        {
            for (int i = 0; i < Rows; i++)
            {
                for (int j = 0; j < Cols; j++)
                {
                    if (cells[i, j].IsStartMovePlaying)
                        return;
                }
            }
            canStartClicking = true;
            canMove = true;
            TryStartTutorial();
        }

        if (!canMove)
        {
            if (selectedCell.hasSelectedMoveFinished && movedCell.hasMoveFinished)
            {
                selectedCell = null;
                movedCell = null;
                canMove = true;
                CheckWin();
            }
            return;
        }

        // Girdi: dokunma varsa tek aktif parmak, yoksa fare (editor/masaüstü/WebGL).
        bool down = false, held = false, up = false;
        Vector2 screenPos = lastPointerScreenPos;
        int pendingFinger = -1;
        bool touchMode = selectedCell != null ? activeFingerId != -1 : Input.touchCount > 0;
        if (touchMode)
        {
            if (selectedCell == null)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.phase != TouchPhase.Began) continue;
                    down = true;
                    screenPos = t.position;
                    pendingFinger = t.fingerId;
                    break;
                }
            }
            else
            {
                bool found = false, canceled = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.fingerId != activeFingerId) continue;
                    found = true;
                    screenPos = t.position;
                    if (t.phase == TouchPhase.Canceled) canceled = true;
                    else if (t.phase == TouchPhase.Ended) up = true;
                    else held = true;
                    break;
                }
                // Sistem dokunmayı iptal ettiyse ya da parmak kaybolduysa: hamle sayma, hücreyi yerine bırak.
                if (canceled || !found)
                {
                    CancelActiveDrag();
                    activeFingerId = -1;
                    return;
                }
            }
        }
        else
        {
            screenPos = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            up = Input.GetMouseButtonUp(0);
        }
        lastPointerScreenPos = screenPos;

        if (down)
        {
            // Fare bırakması kaçırıldıysa (pencere dışında bırakma) önceki hücre havada kalmasın.
            if (selectedCell != null)
            {
                CancelActiveDrag();
                return;
            }

            bool overUI = EventSystem.current != null
                && (touchMode
                    ? EventSystem.current.IsPointerOverGameObject(pendingFinger)
                    : EventSystem.current.IsPointerOverGameObject());
            if (overUI) return;

            Vector3 mousePos = Camera.main.ScreenToWorldPoint(screenPos);
            Vector2 mousePos2D = new Vector2(mousePos.x, mousePos.y);
            RaycastHit2D hit = Physics2D.Raycast(mousePos2D, Vector2.zero);
            if (hit && hit.collider.TryGetComponent(out selectedCell))
            {
                if (IsLocked(selectedCell.Position.y, selectedCell.Position.x))
                {
                    selectedCell = null;
                    return;
                }
                if (touchMode) activeFingerId = pendingFinger;
                startPos = mousePos2D;
                selectedCell.SelectedMoveStart();
                SoundFeedback.PlayPickup();
            }
        }
        else if (held)
        {
            if (selectedCell == null) return;
            Vector3 mousePos = Camera.main.ScreenToWorldPoint(screenPos);
            Vector2 mousePos2D = new Vector2(mousePos.x, mousePos.y);
            Vector2 offset = mousePos2D - startPos;
            // Offset dünya biriminde; hücre GridParent'ın local uzayında hareket eder.
            selectedCell.SelectedMove(offset / _gridParent.localScale.x);
        }

        if (up)
        {
            activeFingerId = -1;
            if (selectedCell == null) return;

            // Bırakma karesindeki son konumu uygula (hızlı sürüklemede bir önceki karede kalmasın).
            Vector3 upWorld = Camera.main.ScreenToWorldPoint(screenPos);
            selectedCell.SelectedMove((new Vector2(upWorld.x, upWorld.y) - startPos) / _gridParent.localScale.x);

            canMove = false;
            Vector2 pos = (Vector2)selectedCell.gameObject.transform.localPosition +
                new Vector2(0.5f, 0.5f);
            int row = Mathf.Clamp((int)pos.y, 0, Rows - 1);
            int col = Mathf.Clamp((int)pos.x, 0, Cols - 1);
            movedCell = cells[row, col];
            if (IsLocked(row, col)
                || movedCell == selectedCell)
            {
                selectedCell.SelectedMoveEnd();
                return;
            }

            PerformSwap(selectedCell, movedCell, true);
        }
    }

    /// <summary>
    /// a ve b hucrelerinin Position/cells[,] takasini yapar ve animasyonlari baslatir. selectedCell/movedCell
    /// ayarlanmis ve canMove=false olmalidir; Update'in ustundeki durum makinesi iki animasyonu bekleyip CheckWin cagirir.
    /// </summary>
    private void PerformSwap(Cell a, Cell b, bool countMove)
    {
        Vector2Int tempPos = a.Position;
        a.Position = b.Position;
        b.Position = tempPos;

        cells[a.Position.y, a.Position.x] = a;
        cells[b.Position.y, b.Position.x] = b;

        a.SelectedMoveEnd();
        b.MoveEnd();
        SoundFeedback.PlaySwap();

        if (!countMove) return;

        moveNum++;
        _movesText.text = moveNum.ToString();
        tutorialActive = false;
        if (_tutorialHint != null && _tutorialHint.activeSelf) _tutorialHint.SetActive(false);
    }

    public void ClickedHintButton()
    {
        // canMove false: swap animasyonu calisiyor; selectedCell dolu: surukleme var.
        if (!hasGameStarted || !canStartClicking || !canMove || selectedCell != null
            || isPaused || hasGameFinished || isTutorialLevel || adOfferOpen
            || cells == null)
            return;

        if (LevelProgress.HintsLeft <= 0)
        {
            var ads = RewardedAdService.Instance;
            if (ads != null && ads.IsSupported && _adOfferPanel != null)
                OpenAdOffer();
            return;
        }

        if (!HintSolver.TryPick(BuildBoardColors(), correctColors, IsLocked, out Vector2Int from, out Vector2Int to))
            return;
        Cell a = cells[from.x, from.y]; // from/to = (row, col)
        Cell b = cells[to.x, to.y];
        if (a == null || b == null || a == b) return;
        if (!LevelProgress.TryConsumeHint()) return; // tuketim: durum bos + TryPick basarili olduktan sonra

        // SelectedMoveEnd normalde SelectedMoveStart'tan sonra cagrilir (on siraya al + 1.2 olcek, bitince geri alir);
        // ipucunda da ayni gorunum icin once SelectedMoveStart cagrilir. b icin MoveEnd zaten kendi sirasini ayarlar.
        a.SelectedMoveStart();
        selectedCell = a;
        movedCell = b;
        canMove = false;
        PerformSwap(a, b, false); // hamle sayilmaz

        hintLocked.Add(to);
        a.SetHintLocked();
        a.PlayHintHighlight();
        RefreshHintUI();
    }

    private void OpenAdOffer()
    {
        if (_adOfferPanel == null) return;
        adOfferOpen = true;
        _adOfferPanel.SetActive(true);
        var ads = RewardedAdService.Instance;
        if (ads != null) ads.EnsureLoaded();
        RefreshAdOffer();
    }

    private void RefreshAdOffer()
    {
        if (!adOfferOpen) return;

        string status;
        bool canWatch = false;
        var ads = RewardedAdService.Instance;
        if (ads == null || !ads.IsSupported)
        {
            status = "ADS ARE NOT AVAILABLE";
        }
        else if (ads.RemainingToday <= 0)
        {
            status = "NO MORE ADS TODAY";
        }
        else if (ads.IsShowing)
        {
            status = "LOADING AD...";
        }
        else if (!ads.IsReady)
        {
            status = "AD NOT READY - TRY AGAIN SOON";
        }
        else
        {
            status = "WATCH A SHORT AD  (" + ads.RemainingToday + "/" + ads.MaxPerDay + " LEFT TODAY)";
            canWatch = true;
        }

        if (_adOfferStatusText != null) _adOfferStatusText.text = status;
        if (_adOfferWatchButton != null) _adOfferWatchButton.interactable = canWatch;
    }

    public void ClickedWatchAd()
    {
        if (!adOfferOpen) return;
        var ads = RewardedAdService.Instance;
        if (ads == null) return;

        bool finished = false;
        if (!ads.TryShow(rewarded =>
        {
            if (finished || this == null) return;
            finished = true;
            CloseAdOffer();
            RefreshHintUI();
        }))
        {
            RefreshAdOffer();
        }
    }

    public void ClickedCloseAdOffer()
    {
        var ads = RewardedAdService.Instance;
        if (ads != null && ads.IsShowing) return; // reklam ekrandayken panel kapanmaz; geri cagri kapatir
        CloseAdOffer();
    }

    private void CloseAdOffer()
    {
        adOfferOpen = false;
        if (_adOfferPanel != null) _adOfferPanel.SetActive(false);
        RefreshHintUI();
    }

    private void RefreshHintUI()
    {
        bool show = hasGameStarted && !hasGameFinished && !isTutorialLevel;
        int left = LevelProgress.HintsLeft;
        var ads = RewardedAdService.Instance;
        bool adSupported = ads != null && ads.IsSupported && _adOfferPanel != null; // panel bagli degilse eski davranis
        bool showAdBadge = left <= 0 && adSupported && ads.RemainingToday > 0;
        bool canClick = left > 0 || adSupported;
        float alpha = (left > 0 || showAdBadge) ? 1f : 0.45f;

        if (_hintButton != null)
        {
            if (_hintButton.gameObject.activeSelf != show) _hintButton.gameObject.SetActive(show);
            _hintButton.interactable = canClick;
            // Hak bitince ampul ve rozet birlikte soluklaşır.
            var group = _hintButton.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = alpha;
        }
        if (_hintAdBadge != null) _hintAdBadge.SetActive(showAdBadge);
        if (_hintCountText != null)
        {
            bool showCount = !showAdBadge || _hintAdBadge == null;
            if (_hintCountText.gameObject.activeSelf != showCount)
                _hintCountText.gameObject.SetActive(showCount);
            _hintCountText.text = left.ToString();
        }
        if (adOfferOpen) RefreshAdOffer();
    }

    private Color[,] BuildBoardColors()
    {
        var board = new Color[Rows, Cols];
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++)
                board[r, c] = cells[r, c].Color;
        return board;
    }

    private bool IsSolved() => BoardSymmetry.IsSolvedAny(BuildBoardColors(), correctColors, IsLocked);

    private void CheckWin()
    {
        if (!IsSolved()) return;

        hasGameFinished = true;
        if (adOfferOpen) CloseAdOffer();
        RefreshHintUI();
        if (isTutorialLevel)
        {
            LevelProgress.CompleteTutorial();
        }
        else
        {
            LevelProgress.RecordBestMoves(levelNum, moveNum); // yalnizca ipucuyla cozulse de tamamlandi sayilir
            bestNum = LevelProgress.GetBestMoves(levelNum);
            _bestText.text = bestNum.ToString();
            LevelProgress.CompleteLevel(levelNum, TotalLevels);
        }

        if (_pauseButton != null) _pauseButton.SetActive(false);
        if (_tutorialHint != null) _tutorialHint.SetActive(false);
        tutorialActive = false;
        SoundFeedback.PlayWin();

        isCelebrating = true;
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                cells[i, j].HideLockDot(WinCelebrationTiming.LockDotFade);
                cells[i, j].PlayWinWave(WinCelebrationTiming.WaveStart
                    + WinCelebrationTiming.CellDelay(i, j, Rows, Cols));
            }
        }

        winPanelOpened = false;
        winSequence?.Kill();
        winSequence = DOTween.Sequence();
        winSequence.InsertCallback(WinCelebrationTiming.ConfettiAt, PlayWinConfetti);
        winSequence.InsertCallback(WinCelebrationTiming.PanelFadeStart, OpenWinPanel);
        winSequence.SetLink(gameObject);
        winSequence.OnKill(OnWinSequenceKilled);
        winSequence.Play();
    }

    private void PlayWinConfetti()
    {
        if (_winConfetti == null || _currentlevelData == null) return;
        _winConfetti.Burst(
            new Vector3((Cols - 1) * 0.5f, (Rows - 1) * 0.5f, 0f),
            new Vector2(Cols, Rows),
            _currentlevelData.TopLeftColor, _currentlevelData.TopRightColor,
            _currentlevelData.BottomLeftColor, _currentlevelData.BottomRightColor);
    }

    private void SetWinTexts()
    {
        if (_winMovesText != null) _winMovesText.text = isTutorialLevel ? "TUTORIAL COMPLETE" : $"MOVES: {moveNum}";
        if (_winBestText != null) _winBestText.text = isTutorialLevel ? "READY FOR LEVEL 1" : $"BEST: {bestNum}";
    }

    private void OpenWinPanel()
    {
        if (winPanelOpened) return;
        winPanelOpened = true;

        if (_winPanel != null)
        {
            SetWinTexts();

            if (_winPanelGroup != null)
            {
                // Önce şeffaf yap, sonra aç: tek karelik parlama olmasın.
                _winPanelGroup.alpha = 0f;
                _winPanelGroup.interactable = false;
                _winPanelGroup.blocksRaycasts = false;
                _winPanel.SetActive(true);
                winPanelFade = _winPanelGroup.DOFade(1f, WinCelebrationTiming.PanelFadeDuration)
                    .SetLink(gameObject)
                    .OnComplete(FinishCelebration)
                    .OnKill(FinishCelebration);
                winPanelFade.Play();
            }
            else
            {
                _winPanel.SetActive(true);
                isCelebrating = false;
            }
        }
        else
        {
            if (_nextButtonTransform != null)
            {
                _nextButtonTransform.gameObject.SetActive(true);
                playNextTween = _nextButtonTransform
                    .DOScale(1.1f, 1f)
                    .SetEase(Ease.Linear)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetLink(gameObject);
                playNextTween.Play();
            }
            isCelebrating = false;
        }
    }

    // Fade bitti veya öldürüldü: panel tam görünür ve etkileşimli olur. Birden çok çağrı güvenli.
    private void FinishCelebration()
    {
        if (isLeaving) return;
        isCelebrating = false;
        if (_winPanelGroup != null && _winPanel != null && _winPanel.activeSelf)
        {
            _winPanelGroup.alpha = 1f;
            _winPanelGroup.interactable = true;
            _winPanelGroup.blocksRaycasts = true;
        }
    }

    // Dizi panel açılmadan öldürüldüyse paneli fadesiz aç. Normal tamamlanmada panel açıktır, fade kendi kapanışını yapar.
    private void OnWinSequenceKilled()
    {
        if (isLeaving || winPanelOpened) return;
        winPanelOpened = true;
        if (_winPanel != null)
        {
            SetWinTexts();
            _winPanel.SetActive(true);
        }
        else if (_nextButtonTransform != null)
        {
            _nextButtonTransform.gameObject.SetActive(true);
        }
        FinishCelebration();
    }

    public void ClickedNextButton()
    {
        if (isCelebrating) return;
        if (IsAnyCellStartTweenPlaying()) return;

        PrepareToLeave();
        SceneLoader.LoadGameplay();
    }

    public void ReplayAfterWin()
    {
        if (isCelebrating) return;
        if (IsAnyCellStartTweenPlaying()) return;

        LevelProgress.SelectLevel(levelNum);
        PrepareToLeave();
        SceneLoader.LoadGameplay();
    }

    private bool IsAnyCellStartTweenPlaying()
    {
        for (int i = 0; i < Rows; i++)
            for (int j = 0; j < Cols; j++)
                if (cells[i, j].IsStartTweenPlaying)
                    return true;
        return false;
    }

    public void Pause()
    {
        if (isPaused || hasGameFinished) return;

        if (adOfferOpen) CloseAdOffer();
        CancelActiveDrag();
        isPaused = true;
        if (_pausePanel != null) _pausePanel.SetActive(true);
    }

    private void SwapCells(int ax, int ay, int bx, int by)
    {
        Cell temp = cells[ax, ay];
        cells[ax, ay] = cells[bx, by];
        Vector2Int swappedPosition = cells[bx, by].Position;
        cells[ax, ay].Position = temp.Position;
        cells[bx, by] = temp;
        temp.Position = swappedPosition;
    }

    private void TryStartTutorial()
    {
        if (!isTutorialLevel || _tutorialGuide == null || moveNum > 0) return;

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (cells[r, c].Color == correctColors[r, c]) continue;
                for (int tr = 0; tr < Rows; tr++)
                {
                    for (int tc = 0; tc < Cols; tc++)
                    {
                        if (correctColors[tr, tc] != cells[r, c].Color
                            || cells[tr, tc].Color == correctColors[tr, tc]) continue;

                        _tutorialGuide.Setup(new Vector2Int(c, r), new Vector2Int(tc, tr));
                        tutorialActive = true;
                        if (_tutorialHint != null) _tutorialHint.SetActive(true);
                        if (_tutorialBannerText != null)
                            _tutorialBannerText.text = "DRAG TO SWAP";
                        return;
                    }
                }
            }
        }
    }

    private bool IsLocked(int x, int y) =>
        hintLocked.Contains(new Vector2Int(x, y))
        || (_currentlevelData != null && _currentlevelData.LockedCells != null
            && _currentlevelData.LockedCells.Contains(new Vector2Int(x, y)));

    private int TotalLevels =>
        _levelList != null && _levelList.Levels != null && _levelList.Levels.Count > 0
            ? _levelList.Levels.Count
            : LevelProgress.DefaultTotalLevels;

    private void OnApplicationPause(bool paused)
    {
        if (paused) CancelActiveDrag();
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus) CancelActiveDrag();
    }

    private void CancelActiveDrag()
    {
        // Sürükleme ortasında panel açılırsa / uygulama arka plana giderse hücreyi hamle saymadan yerine bırak.
        if (canMove && selectedCell != null)
        {
            activeFingerId = -1;
            movedCell = selectedCell;
            canMove = false;
            selectedCell.SelectedMoveEnd();
        }
    }

    /// <summary>Android Geri tuşu. true = tuş tüketildi.</summary>
    public bool TryHandleBack()
    {
        if (isLeaving) return true; // sahne geçişi sürüyor: yeni bir geçiş başlatma
        if (isCelebrating) return true; // kutlama sürüyor: Back yutulur

        if (adOfferOpen)
        {
            var ads = RewardedAdService.Instance;
            if (ads != null && ads.IsShowing) return true;
            CloseAdOffer();
            return true;
        }

        if (_winPanel != null && _winPanel.activeSelf) { ReturnToMenu(); return true; }
        if (_losePanel != null && _losePanel.activeSelf) { ReturnToMenu(); return true; }
        if (_pausePanel != null && _pausePanel.activeSelf) { Resume(); return true; }

        // Biten oyun (panelsiz) veya sahneden ayrılma / başka duraklama: yut.
        if (hasGameFinished) { ReturnToMenu(); return true; }
        if (isPaused) return true;

        // Oyun başlamadan önceki önizleme.
        if (!hasGameStarted) { ReturnToMenu(); return true; }

        // Başlangıç / takas / ipucu animasyonu sürüyor: yut. Aktif sürükleme (canMove && selectedCell) Pause içinde iptal edilir.
        if (!canStartClicking || !canMove && selectedCell != null) return true;

        Pause();
        return true;
    }

    public void Resume()
    {
        isPaused = false;
        if (_pausePanel != null) _pausePanel.SetActive(false);
    }

    public void RestartLevel()
    {
        if (hasGameFinished) return;
        PrepareToLeave();
        SceneLoader.LoadGameplay();
    }

    public void GiveUp()
    {
        if (hasGameFinished) return;
        if (adOfferOpen) CloseAdOffer();
        if (_losePanel != null)
        {
            isPaused = true;
            if (_hintButton != null) _hintButton.gameObject.SetActive(false);
            if (_pausePanel != null) _pausePanel.SetActive(false);
            _losePanel.SetActive(true);
            return;
        }
        ReturnToMenu();
    }

    public void ReturnToMenu()
    {
        if (isCelebrating) return;
        PrepareToLeave();
        SceneLoader.LoadMenu();
    }

    private void PrepareToLeave()
    {
        if (adOfferOpen) CloseAdOffer();
        isLeaving = true;
        isPaused = true;
        isCelebrating = false;
        if (_winConfetti != null) _winConfetti.Clear();
        DOTween.KillAll();
    }
}
