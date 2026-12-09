using DG.Tweening;
using TMPro;
using UnityEngine;

public class GameManager : MonoBehaviour
{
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


    private int levelNum;
    private int moveNum;
    private int bestNum;

    private bool hasGameStarted;
    private bool hasGameFinished;
    private bool canMove;
    private bool canStartClicking;

    private Tween playStartTween;
    private Tween playNextTween;

    private Cell[,] cells;
    private Color[,] correctColors;

    private Cell selectedCell;
    private Cell movedCell;
    private Vector2 startPos;

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void Awake()
    {
#if UNITY_ANDROID || UNITY_IOS
        Application.targetFrameRate = 60;
#endif
        hasGameFinished = false;
        canMove = false;
        canStartClicking = false;
        hasGameStarted = false;
    }

    private void Start()
    {
        levelNum = PlayerPrefs.GetInt("Level", 1);

        Level listLevel = _levelList != null ? _levelList.GetLevel(levelNum) : null;
        if (listLevel != null) _currentlevelData = listLevel;

        Rows = _currentlevelData.Row;
        Cols = _currentlevelData.Col;

        moveNum = 0;
        bestNum = PlayerPrefs.GetInt("Best" + levelNum.ToString(), 0);
        _levelText.text = levelNum.ToString();
        _movesText.text = moveNum.ToString();
        _bestText.text = bestNum.ToString();

        DOTween.defaultAutoPlay = AutoPlay.None;

        playStartTween = _playButtonTransform
            .DOScale(_playButtonTransform.localScale * 1.1f, 1f)
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Yoyo);
        playStartTween.Play();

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
        // Ekran / safe area değişince yeniden yerleşim; sürükleme sırasında ertelenir.
        if (selectedCell != null) return;
        if (Screen.safeArea != lastSafeArea
            || Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y)
            LayoutGrid();
    }

    private void SpawnCells()
    {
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
                cells[x, y].Init(currentColor, y, x);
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

        int shuffleAttempts = 0;
        do
        {
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (_currentlevelData.LockedCells.Contains(new Vector2Int(i, j)))
                {
                    continue;
                }

                int swapX, swapY;
                do
                {
                    swapX = Random.Range(0, Rows);
                    swapY = Random.Range(0, Cols);
                } while (_currentlevelData.LockedCells.Contains(new Vector2Int(swapX, swapY)));
                Cell temp = cells[i, j];
                cells[i, j] = cells[swapX, swapY];
                Vector2Int swappedPosition = cells[swapX, swapY].Position;
                cells[i, j].Position = temp.Position;
                cells[swapX, swapY] = temp;
                temp.Position = swappedPosition;
            }
        }
        shuffleAttempts++;
        } while (IsSolved() && shuffleAttempts < 100);

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                cells[i, j].AnimateStartPosition();
            }
        }

        hasGameStarted = true;
        _playButtonTransform.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (hasGameFinished) return;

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

        if (Input.GetMouseButtonDown(0))
        {
            Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2 mousePos2D = new Vector2(mousePos.x, mousePos.y);
            RaycastHit2D hit = Physics2D.Raycast(mousePos2D, Vector2.zero);
            if (hit && hit.collider.TryGetComponent(out selectedCell))
            {
                if (_currentlevelData.LockedCells.Contains(
                    new Vector2Int(selectedCell.Position.y, selectedCell.Position.x)
                    ))
                {
                    selectedCell = null;
                    return;
                }
                startPos = mousePos2D;
                selectedCell.SelectedMoveStart();
            }
        }
        else if (Input.GetMouseButton(0))
        {
            if (selectedCell == null) return;
            Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2 mousePos2D = new Vector2(mousePos.x, mousePos.y);
            Vector2 offset = mousePos2D - startPos;
            // Offset dünya biriminde; hücre GridParent'ın local uzayında hareket eder.
            selectedCell.SelectedMove(offset / _gridParent.localScale.x);
        }

        if (Input.GetMouseButtonUp(0))
        {
            if (selectedCell == null) return;

            canMove = false;
            Vector2 pos = (Vector2)selectedCell.gameObject.transform.localPosition +
                new Vector2(0.5f, 0.5f);
            int row = (int)pos.y;
            int col = (int)pos.x;
            movedCell = cells[row, col];
            if (_currentlevelData.LockedCells.Contains(new Vector2Int(row, col))
                || movedCell == selectedCell)
            {
                selectedCell.SelectedMoveEnd();
                return;
            }

            Vector2Int tempPos = selectedCell.Position;
            selectedCell.Position = movedCell.Position;
            movedCell.Position = tempPos;

            cells[selectedCell.Position.y, selectedCell.Position.x] = selectedCell;
            cells[movedCell.Position.y, movedCell.Position.x] = movedCell;

            selectedCell.SelectedMoveEnd();
            movedCell.MoveEnd();

            moveNum++;
            _movesText.text = moveNum.ToString();
        }
    }

    private bool IsSolved()
    {
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (cells[i, j].Color != correctColors[i, j])
                    return false;
            }
        }
        return true;
    }

    private void CheckWin()
    {
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (cells[i, j].Color != correctColors[i, j])
                    return;
            }
        }

        hasGameFinished = true;
        if (bestNum == 0 || bestNum > moveNum)
        {
            bestNum = moveNum;
        }
        PlayerPrefs.SetInt("Best" + levelNum.ToString(), bestNum);
        _bestText.text = bestNum.ToString();
        PlayerPrefs.SetInt("Level", levelNum + 1);
        PlayerPrefs.Save();

        _nextButtonTransform.gameObject.SetActive(true);
        playNextTween = _nextButtonTransform
            .DOScale(1.1f, 1f)
            .SetEase(Ease.Linear)
            .SetLoops(-1, LoopType.Yoyo);
        playNextTween.Play();

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                cells[i, j].GameFinished();
            }
        }
    }

    public void ClickedNextButton()
    {
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (cells[i, j].IsStartTweenPlaying)
                    return;
            }
        }

        playNextTween.Kill();
        UnityEngine.SceneManagement.SceneManager.LoadScene(0);
    }
}
