using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LevelSelectItem : MonoBehaviour
{
    private static readonly Color CompletedBg = new Color(0.953f, 0.937f, 0.902f, 1f);  // #F3EFE6
    private static readonly Color CurrentBg = new Color(0.110f, 0.106f, 0.094f, 1f);    // #1C1B18
    private static readonly Color LockedBg = new Color(0.929f, 0.906f, 0.863f, 0.55f);  // #EDE7DC8C
    private static readonly Color InkText = new Color(0.110f, 0.106f, 0.094f, 1f);      // #1C1B18
    private static readonly Color StoneText = new Color(0.431f, 0.416f, 0.380f, 1f);    // #6E6A61
    private static readonly Color LockedText = new Color(0.710f, 0.682f, 0.631f, 1f);   // #B5AEA1
    private static readonly Color PaperText = new Color(0.988f, 0.976f, 0.957f, 1f);    // #FCF9F4

    [SerializeField] private Button _button;
    [SerializeField] private Image _background;
    [SerializeField] private Image _accentBar;
    [SerializeField] private TMP_Text _numberText;
    [SerializeField] private TMP_Text _bestText;
    [SerializeField] private GameObject _swatchGroup;
    [SerializeField] private Image _swatchLeft;
    [SerializeField] private Image _swatchRight;
    [SerializeField] private Image _currentDot;

    private int level;
    private Color accentColor;

    public int LevelNumber => level;

    /// <summary>Kartı verilen level verisiyle kurar; havuzdan yeniden kullanım için güvenlidir.</summary>
    public void Init(int levelNum, Level levelData, Color groupAccent, Action<int> onClicked)
    {
        level = levelNum;
        accentColor = groupAccent;
        if (_numberText != null) _numberText.text = levelNum.ToString();

        if (levelData != null)
        {
            if (_swatchLeft != null) _swatchLeft.color = levelData.TopLeftColor;
            if (_swatchRight != null) _swatchRight.color = levelData.BottomRightColor;
        }

        if (_currentDot != null) _currentDot.color = groupAccent;

        if (_button != null)
        {
            _button.onClick.RemoveAllListeners();
            if (onClicked != null)
                _button.onClick.AddListener(() => onClicked(level));
        }
    }

    public void Refresh(int maxUnlocked) =>
        Refresh(maxUnlocked, LevelProgress.GetContinueLevel(LevelProgress.DefaultTotalLevels));

    /// <summary>targetLevel: koyu "aktif" stilde gösterilecek level (ana menü CONTINUE hedefi).</summary>
    public void Refresh(int maxUnlocked, int targetLevel)
    {
        bool unlocked = level <= maxUnlocked;
        int best = unlocked ? LevelProgress.GetBestMoves(level) : 0;
        bool completed = unlocked && best > 0;
        bool isCurrent = unlocked && level == targetLevel;

        if (_button != null) _button.interactable = unlocked;

        if (_background != null)
            _background.color = !unlocked ? LockedBg : (isCurrent ? CurrentBg : CompletedBg);

        if (_accentBar != null)
        {
            Color bar = accentColor;
            bar.a = unlocked ? 1f : 0.3f;
            _accentBar.color = bar;
        }

        if (_numberText != null)
            _numberText.color = !unlocked ? LockedText : (isCurrent ? PaperText : InkText);

        if (_swatchGroup != null)
            _swatchGroup.SetActive(completed);

        if (_currentDot != null)
            _currentDot.gameObject.SetActive(isCurrent);

        if (_bestText != null)
        {
            _bestText.gameObject.SetActive(completed);
            if (completed)
            {
                _bestText.text = best.ToString();
                _bestText.color = isCurrent ? PaperText : StoneText; // koyu zeminde okunur kalsın
            }
        }
    }
}
