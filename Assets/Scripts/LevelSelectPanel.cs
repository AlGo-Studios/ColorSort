using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LevelSelectPanel : MonoBehaviour
{
    private static readonly int[] GridSizes = { 3, 4, 5, 6, 7, 8 };
    private static readonly Color[] SizeColors =
    {
        new Color(0.353f, 0.561f, 0.482f, 1f), // 3x3: Warm Sage   #5A8F7B
        new Color(0.227f, 0.490f, 0.549f, 1f), // 4x4: Teal Mist   #3A7D8C
        new Color(0.788f, 0.541f, 0.235f, 1f), // 5x5: Amber Ochre #C98A3C
        new Color(0.769f, 0.365f, 0.278f, 1f), // 6x6: Terracotta  #C45D47
        new Color(0.482f, 0.357f, 0.549f, 1f), // 7x7: Plum        #7B5B8C
        new Color(0.243f, 0.290f, 0.380f, 1f), // 8x8: Indigo      #3E4A61
    };
    private static readonly Color InactiveTabBg = new Color(0.929f, 0.906f, 0.863f, 1f); // #EDE7DC
    private static readonly Color InkText = new Color(0.110f, 0.106f, 0.094f, 1f);       // #1C1B18
    private static readonly Color PaperText = new Color(0.988f, 0.976f, 0.957f, 1f);     // #FCF9F4

    [SerializeField] private LevelList _levelList;
    [SerializeField] private LevelSelectItem _itemPrefab;
    [SerializeField] private ScrollRect _scrollRect;
    [Tooltip("ScrollRect content'i; Constraint = Fixed Column Count olmalı.")]
    [SerializeField] private GridLayoutGroup _grid;
    [SerializeField] private Image[] _tabBackgrounds;
    [SerializeField] private TMP_Text[] _tabLabels;

    private readonly List<LevelSelectItem> itemPool = new List<LevelSelectItem>();
    private int activeItemCount;
    private int selectedSize = 3;
    private bool isLoading;

    public void Open()
    {
        isLoading = false;
        gameObject.SetActive(true);
        int targetLevel = GetTargetLevel();
        int defaultSize = GetSizeForLevel(targetLevel);
        SelectSize(defaultSize);
    }

    public bool IsOpen => gameObject.activeSelf;
    public bool IsLoading => isLoading;

    public void Close() => gameObject.SetActive(false);

    public void SelectSize(int size)
    {
        selectedSize = Mathf.Clamp(size, 3, 8);
        RefreshTabs();
        RebuildItemsForSize(selectedSize);
        ScrollToTopOrCurrent();
    }

    private int GetSizeForLevel(int levelNum)
    {
        if (_levelList == null || _levelList.Levels == null || _levelList.Levels.Count == 0) return 3;
        int idx = Mathf.Clamp(levelNum - 1, 0, _levelList.Levels.Count - 1);
        Level l = _levelList.Levels[idx];
        return l != null ? Mathf.Clamp(l.Row, 3, 8) : 3;
    }

    private Color GetColorForSize(int size)
    {
        for (int i = 0; i < GridSizes.Length; i++)
            if (GridSizes[i] == size) return SizeColors[i];
        return SizeColors[0];
    }

    private void RefreshTabs()
    {
        if (_tabBackgrounds == null || _tabLabels == null) return;
        for (int i = 0; i < GridSizes.Length && i < _tabBackgrounds.Length && i < _tabLabels.Length; i++)
        {
            bool active = GridSizes[i] == selectedSize;
            if (_tabBackgrounds[i] != null)
                _tabBackgrounds[i].color = active ? SizeColors[i] : InactiveTabBg;
            if (_tabLabels[i] != null)
                _tabLabels[i].color = active ? PaperText : InkText;
        }
    }

    private int GetTargetLevel()
    {
        // Ana menü CONTINUE ile aynı kaynak: en yüksek açık level (sarma sonrası CurrentLevel).
        int total = _levelList != null && _levelList.Levels != null && _levelList.Levels.Count > 0
            ? _levelList.Levels.Count
            : LevelProgress.DefaultTotalLevels;
        return LevelProgress.GetContinueLevel(total);
    }

    private void RebuildItemsForSize(int size)
    {
        int usedCount = 0;

        if (_levelList != null && _levelList.Levels != null && _itemPrefab != null && _grid != null)
        {
            int max = LevelProgress.MaxUnlockedLevel;
            int targetLevel = GetTargetLevel();
            Color groupColor = GetColorForSize(size);

            for (int i = 0; i < _levelList.Levels.Count; i++)
            {
                Level lvl = _levelList.Levels[i];
                if (lvl == null || lvl.Row != size) continue;

                LevelSelectItem item;
                if (usedCount < itemPool.Count && itemPool[usedCount] != null)
                {
                    item = itemPool[usedCount];
                    item.gameObject.SetActive(true);
                }
                else
                {
                    item = Instantiate(_itemPrefab, _grid.transform);
                    if (usedCount < itemPool.Count)
                        itemPool[usedCount] = item;
                    else
                        itemPool.Add(item);
                }

                int num = i + 1;
                item.Init(num, lvl, groupColor, OnItemClicked);
                item.Refresh(max, targetLevel);
                usedCount++;
            }
        }

        for (int i = usedCount; i < itemPool.Count; i++)
        {
            if (itemPool[i] != null)
                itemPool[i].gameObject.SetActive(false);
        }

        activeItemCount = usedCount;
    }

    private void ScrollToTopOrCurrent()
    {
        if (_scrollRect == null || _grid == null) return;
        RectTransform contentRt = _scrollRect.content != null
            ? _scrollRect.content
            : _grid.GetComponent<RectTransform>();
        if (contentRt == null) return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        Canvas.ForceUpdateCanvases();
        _scrollRect.StopMovement();

        int targetLevel = GetTargetLevel();
        LevelSelectItem targetItem = null;
        for (int i = 0; i < activeItemCount && i < itemPool.Count; i++)
        {
            if (itemPool[i] != null && itemPool[i].LevelNumber == targetLevel)
            {
                targetItem = itemPool[i];
                break;
            }
        }

        if (targetItem == null)
        {
            _scrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        RectTransform viewportRt = _scrollRect.viewport != null
            ? _scrollRect.viewport
            : _scrollRect.GetComponent<RectTransform>();
        float contentHeight = contentRt.rect.height;
        float viewportHeight = viewportRt != null ? viewportRt.rect.height : 0f;
        float scrollableHeight = contentHeight - viewportHeight;
        if (scrollableHeight <= 0.01f)
        {
            _scrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        RectTransform targetRt = targetItem.GetComponent<RectTransform>();
        if (targetRt == null)
        {
            _scrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        Bounds itemBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(contentRt, targetRt);
        float distFromTop = contentRt.rect.yMax - itemBounds.center.y;
        float desiredScrollFromTop = Mathf.Clamp(distFromTop - viewportHeight * 0.5f, 0f, scrollableHeight);
        _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(1f - desiredScrollFromTop / scrollableHeight);
    }

    private void OnItemClicked(int level)
    {
        if (isLoading || !LevelProgress.SelectLevel(level)) return;
        isLoading = true;
        SceneLoader.LoadGameplay();
    }
}
